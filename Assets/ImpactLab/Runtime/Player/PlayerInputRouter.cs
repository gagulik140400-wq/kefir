using System;
using ImpactLab.Deformation;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Player
{
    public enum PlayerCommandKind
    {
        Fire = 0,
        Reload = 1,
        WeaponSlot1 = 2,
        WeaponSlot2 = 3,
        WeaponSlot3 = 4,
        WeaponSlot4 = 5,
        WeaponNext = 6,
        WeaponPrevious = 7,
        TargetNext = 8,
        TargetPrevious = 9,
        RestoreCurrent = 10,
        RestoreAll = 11,
        ToggleReplay = 12,
        TogglePause = 13,
        TargetSlot1 = 14,
        TargetSlot2 = 15,
        TargetSlot3 = 16,
        TargetSlot4 = 17,
        TargetSlot5 = 18
    }

    public readonly struct PlayerCommand
    {
        public PlayerCommand(
            PlayerCommandKind kind,
            int selectedWeaponSlot,
            uint selectedTargetId,
            SimulationMode simulationMode)
        {
            Kind = kind;
            SelectedWeaponSlot = selectedWeaponSlot;
            SelectedTargetId = selectedTargetId;
            SimulationMode = simulationMode;
        }

        public PlayerCommandKind Kind { get; }

        public int SelectedWeaponSlot { get; }

        public uint SelectedTargetId { get; }

        public SimulationMode SimulationMode { get; }
    }

    [AddComponentMenu("Impact Lab/Player/Player Input Router")]
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerInputRouter : MonoBehaviour
    {
        private const string GameplayMapName = "Gameplay";
        private const string UiMapName = "UI";

        [SerializeField]
        [Tooltip("Project-wide Input System actions asset containing Gameplay and UI maps.")]
        private InputActionAsset inputActions;

        [SerializeField]
        [Tooltip("CharacterController-based first-person locomotion target.")]
        private FirstPersonPlayerController playerController;

        [SerializeField]
        [Tooltip("Floating four-slot weapon presentation target.")]
        private PlayerWeaponViewmodel weaponViewmodel;

        [SerializeField]
        [Tooltip("Single gameplay command sink for ballistic fire, reload and inventory selection.")]
        private WeaponController weaponController;

        [SerializeField]
        [Tooltip("Optional scene-owned five-slot Polygon17 gallery. When absent or disabled, target selection falls back to the raw TargetService registry.")]
        private Polygon17TargetGalleryController targetGallery;

        [SerializeField]
        [Tooltip("Lock and hide the cursor whenever live gameplay has no UI focus.")]
        private bool lockCursorDuringGameplay = true;

        [Header("Restore Presentation")]
        [SerializeField]
        [Tooltip("Presentation/debug restore mode shared by keyboard F shortcuts and HUD buttons.")]
        private RestoreMode restoreMode = RestoreMode.Immediate;

        [SerializeField]
        [Range(0.1f, 5f)]
        [Tooltip("Duration of Smooth restoration in simulation seconds.")]
        private float smoothRestoreDurationSeconds = 1.25f;

        [SerializeField]
        [Range(0.05f, 1f)]
        [Tooltip("Minimum unscaled UI-time interval between accepted restore commands, in seconds.")]
        private float restoreCommandCooldownSeconds = 0.2f;

        private InputActionMap gameplayMap;
        private InputActionMap uiMap;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private InputAction fireAction;
        private InputAction aimAction;
        private InputAction reloadAction;
        private InputAction weaponSlot1Action;
        private InputAction weaponSlot2Action;
        private InputAction weaponSlot3Action;
        private InputAction weaponSlot4Action;
        private InputAction weaponNextAction;
        private InputAction weaponPreviousAction;
        private InputAction targetNextAction;
        private InputAction targetPreviousAction;
        private InputAction restoreCurrentAction;
        private InputAction restoreAllAction;
        private InputAction toggleReplayAction;
        private InputAction togglePauseAction;
        private InputAction uiClickAction;
        private InputAction uiCancelAction;
        private ISimulationClock clock;
        private SimulationMode modeBeforePlayerPause = SimulationMode.LiveRecording;
        private PlayerInputBlockReason blockReasons;
        private RestoreCommandResult lastRestoreResult;
        private bool externalUiFocus;
        private bool desiredCursorVisible;
        private CursorLockMode desiredCursorLockMode = CursorLockMode.None;
        private bool actionsResolved;
        private long fireRequestCount;
        private long reloadRequestCount;
        private long acceptedCommandCount;
        private TargetService restoreEventService;
        private SimulationTimestamp activeRestoreTimestamp;
        private double restoreBlockedUntilUiTime;
        private bool restoreCommandPending;
        private bool issuingRestoreCommand;
        private int expectedRestoreTerminalCount;
        private int observedRestoreTerminalCount;
        private int completedRestoreCount;
        private int cancelledRestoreCount;
        private int supersededRestoreCount;
        private SimulationTimestamp synchronousRestoreTimestamp;
        private int synchronousRestoreEventCount;
        private int synchronousCompletedCount;
        private int synchronousCancelledCount;
        private int synchronousSupersededCount;
        private string restoreFeedback = "RESTORE // READY";

        public event Action<PlayerCommand> CommandIssued;

        public event Action RestorePresentationChanged;

        public InputActionAsset InputActions => inputActions;

        public FirstPersonPlayerController PlayerController => playerController;

        public PlayerWeaponViewmodel WeaponViewmodel => weaponViewmodel;

        public WeaponController WeaponController => weaponController;

        public Polygon17TargetGalleryController TargetGallery => targetGallery;

        public PlayerInputBlockReason BlockReasons => blockReasons;

        public bool GameplayInputAllowed => PlayerInputGate.AllowsGameplay(blockReasons);

        public bool ExternalUiFocus => externalUiFocus;

        public bool DesiredCursorVisible => desiredCursorVisible;

        public CursorLockMode DesiredCursorLockMode => desiredCursorLockMode;

        public long FireRequestCount => fireRequestCount;

        public long ReloadRequestCount => reloadRequestCount;

        public long AcceptedCommandCount => acceptedCommandCount;

        public RestoreCommandResult LastRestoreResult => lastRestoreResult;

        public RestoreMode SelectedRestoreMode => restoreMode;

        public float SmoothRestoreDurationSeconds => smoothRestoreDurationSeconds;

        public RestoreOptions CurrentRestoreOptions =>
            restoreMode == RestoreMode.Smooth
                ? RestoreOptions.SmoothForDuration(smoothRestoreDurationSeconds)
                : RestoreOptions.Immediate;

        public bool RestoreCommandPending => restoreCommandPending;

        public bool RestoreCommandBusy =>
            restoreCommandPending ||
            ResolveUiTime() < restoreBlockedUntilUiTime;

        public string RestoreFeedback => restoreFeedback;

        public int ExpectedRestoreTerminalCount => expectedRestoreTerminalCount;

        public int ObservedRestoreTerminalCount => observedRestoreTerminalCount;

        private void OnEnable()
        {
            if (!ResolveActions())
            {
                enabled = false;
                return;
            }

            gameplayMap.Enable();
            // The UI map stays enabled independently of the gameplay gate. This also makes a
            // directly opened lab scene usable before Bootstrap's InputSystemUIInputModule loads.
            uiMap.Enable();
            BindRestoreEventService();
            RefreshBlockReasons(
                ResolveSimulationMode(),
                ResolveUiFocus(),
                ResolveSliderDrag(),
                Application.isFocused);
        }

        private void Update()
        {
            if (!ResolveActions())
            {
                return;
            }

            BindRestoreEventService();
            RefreshRestoreCommandState();

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
            {
                SetUiFocus(!externalUiFocus);
            }

            clock = ResolveClock();
            bool uiFocus = ResolveUiFocus();
            bool sliderDrag = ResolveSliderDrag();

            // UI Cancel consumes the frame: it releases UI focus without also toggling Pause.
            if (uiFocus && uiCancelAction.WasPressedThisFrame())
            {
                ClearUiFocus();
                uiFocus = false;
                sliderDrag = false;
            }
            else
            {
                ProcessTimelineActions(uiFocus, sliderDrag, Application.isFocused);
            }

            SimulationMode mode = ResolveSimulationMode();
            RefreshBlockReasons(mode, uiFocus, sliderDrag, Application.isFocused);
            bool gameplayAllowed = PlayerInputGate.AllowsGameplay(blockReasons);

            Vector2 move = gameplayAllowed
                ? moveAction.ReadValue<Vector2>()
                : Vector2.zero;
            Vector2 rawLook = gameplayAllowed
                ? lookAction.ReadValue<Vector2>()
                : Vector2.zero;
            float lookScale = gameplayAllowed
                ? weaponController.LookSensitivityScale
                : 1f;
            Vector2 look = rawLook * lookScale;
            bool pointerDelta =
                lookAction.activeControl == null ||
                lookAction.activeControl.device is Pointer;
            playerController.ProcessFrame(
                move,
                look,
                gameplayAllowed && jumpAction.WasPressedThisFrame(),
                gameplayAllowed && sprintAction.IsPressed(),
                pointerDelta,
                gameplayAllowed,
                Time.deltaTime);

            bool aiming = gameplayAllowed && aimAction.IsPressed();
            weaponController.SetPresentationInput(
                aiming,
                look,
                gameplayAllowed && fireAction.IsPressed());
            if (gameplayAllowed)
            {
                ProcessGameplayActions();
            }
        }

        private void OnDisable()
        {
            if (gameplayMap != null)
            {
                gameplayMap.Disable();
            }

            UnbindRestoreEventService();

            if (weaponController != null)
            {
                weaponController.SetPresentationInput(
                    wantsAim: false,
                    lookInput: Vector2.zero,
                    wantsFireHeld: false);
            }

            SetCursorState(CursorLockMode.None, visible: true);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            RefreshBlockReasons(
                ResolveSimulationMode(),
                ResolveUiFocus(),
                ResolveSliderDrag(),
                hasFocus);
        }

        private void OnValidate()
        {
            smoothRestoreDurationSeconds = Mathf.Clamp(
                smoothRestoreDurationSeconds,
                0.1f,
                5f);
            restoreCommandCooldownSeconds = Mathf.Clamp(
                restoreCommandCooldownSeconds,
                0.05f,
                1f);
            if (restoreMode != RestoreMode.Immediate &&
                restoreMode != RestoreMode.Smooth)
            {
                restoreMode = RestoreMode.Immediate;
            }
        }

        public void SetUiFocus(bool focused)
        {
            externalUiFocus = focused;
            if (!focused && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            RefreshBlockReasons(
                ResolveSimulationMode(),
                ResolveUiFocus(),
                ResolveSliderDrag(),
                Application.isFocused);
        }

        public void ClearUiFocus()
        {
            externalUiFocus = false;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        public bool TrySetRestoreMode(RestoreMode mode)
        {
            if ((mode != RestoreMode.Immediate && mode != RestoreMode.Smooth) ||
                RestoreCommandBusy)
            {
                return false;
            }

            if (restoreMode == mode)
            {
                return true;
            }

            restoreMode = mode;
            restoreFeedback = mode == RestoreMode.Smooth
                ? "RESTORE // SMOOTH"
                : "RESTORE // IMMEDIATE";
            RestorePresentationChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Intentional HUD callbacks bypass the UI-focus gameplay gate, but only for a small
        /// non-fire command whitelist and only while the authoritative simulation is live.
        /// </summary>
        public bool TryIssueUiCommand(PlayerCommandKind commandKind)
        {
            // A real Button callback can only originate from the focused EventSystem. Do not use
            // Application.isFocused here because headless PlayMode invokes the same callback
            // deterministically without an operating-system window.
            return TryIssueUiCommand(
                commandKind,
                ResolveSimulationMode(),
                applicationFocused: true);
        }

        internal bool TryIssueUiCommandForTests(
            PlayerCommandKind commandKind,
            SimulationMode mode,
            bool applicationFocused)
        {
            return TryIssueUiCommand(commandKind, mode, applicationFocused);
        }

        internal void RefreshBlockReasonsForTests(
            SimulationMode mode,
            bool uiFocus,
            bool sliderDrag,
            bool applicationFocused)
        {
            RefreshBlockReasons(mode, uiFocus, sliderDrag, applicationFocused);
        }

        internal bool TryDispatchCommandForTests(
            PlayerCommandKind commandKind,
            SimulationMode mode,
            bool uiFocus,
            bool sliderDrag,
            bool applicationFocused)
        {
            RefreshBlockReasons(mode, uiFocus, sliderDrag, applicationFocused);
            bool timelineCommand =
                commandKind == PlayerCommandKind.TogglePause ||
                commandKind == PlayerCommandKind.ToggleReplay;
            bool allowed = timelineCommand
                ? PlayerInputGate.AllowsTimelineControls(blockReasons)
                : PlayerInputGate.AllowsGameplay(blockReasons);
            return allowed && DispatchCommand(commandKind);
        }

        private bool ResolveActions()
        {
            if (actionsResolved)
            {
                return true;
            }

            if (inputActions == null ||
                playerController == null ||
                weaponViewmodel == null ||
                weaponController == null)
            {
                Debug.LogError(
                    "[ImpactLab] PlayerInputRouter is missing actions, controller, " +
                    "viewmodel or weapon controller.",
                    this);
                return false;
            }

            try
            {
                gameplayMap = inputActions.FindActionMap(GameplayMapName, throwIfNotFound: true);
                uiMap = inputActions.FindActionMap(UiMapName, throwIfNotFound: true);
                moveAction = RequireAction(gameplayMap, "Move");
                lookAction = RequireAction(gameplayMap, "Look");
                jumpAction = RequireAction(gameplayMap, "Jump");
                sprintAction = RequireAction(gameplayMap, "Sprint");
                fireAction = RequireAction(gameplayMap, "Fire");
                aimAction = RequireAction(gameplayMap, "Aim");
                reloadAction = RequireAction(gameplayMap, "Reload");
                weaponSlot1Action = RequireAction(gameplayMap, "WeaponSlot1");
                weaponSlot2Action = RequireAction(gameplayMap, "WeaponSlot2");
                weaponSlot3Action = RequireAction(gameplayMap, "WeaponSlot3");
                weaponSlot4Action = RequireAction(gameplayMap, "WeaponSlot4");
                weaponNextAction = RequireAction(gameplayMap, "WeaponNext");
                weaponPreviousAction = RequireAction(gameplayMap, "WeaponPrevious");
                targetNextAction = RequireAction(gameplayMap, "TargetNext");
                targetPreviousAction = RequireAction(gameplayMap, "TargetPrevious");
                restoreCurrentAction = RequireAction(gameplayMap, "RestoreCurrent");
                restoreAllAction = RequireAction(gameplayMap, "RestoreAll");
                toggleReplayAction = RequireAction(gameplayMap, "ToggleReplay");
                togglePauseAction = RequireAction(gameplayMap, "TogglePause");
                uiClickAction = RequireAction(uiMap, "Click");
                uiCancelAction = RequireAction(uiMap, "Cancel");
                actionsResolved = true;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
        }

        private bool TryIssueUiCommand(
            PlayerCommandKind commandKind,
            SimulationMode mode,
            bool applicationFocused)
        {
            if (!applicationFocused ||
                mode != SimulationMode.LiveRecording ||
                !IsUiCommandWhitelisted(commandKind))
            {
                return false;
            }

            return DispatchCommand(commandKind);
        }

        private static bool IsUiCommandWhitelisted(PlayerCommandKind commandKind)
        {
            switch (commandKind)
            {
                case PlayerCommandKind.WeaponSlot1:
                case PlayerCommandKind.WeaponSlot2:
                case PlayerCommandKind.WeaponSlot3:
                case PlayerCommandKind.WeaponSlot4:
                case PlayerCommandKind.WeaponNext:
                case PlayerCommandKind.WeaponPrevious:
                case PlayerCommandKind.TargetNext:
                case PlayerCommandKind.TargetPrevious:
                case PlayerCommandKind.TargetSlot1:
                case PlayerCommandKind.TargetSlot2:
                case PlayerCommandKind.TargetSlot3:
                case PlayerCommandKind.TargetSlot4:
                case PlayerCommandKind.TargetSlot5:
                case PlayerCommandKind.RestoreCurrent:
                case PlayerCommandKind.RestoreAll:
                    return true;
                default:
                    return false;
            }
        }

        private void ProcessGameplayActions()
        {
            if (fireAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.Fire);
            }

            if (reloadAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.Reload);
            }

            if (weaponSlot1Action.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponSlot1);
            }

            if (weaponSlot2Action.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponSlot2);
            }

            if (weaponSlot3Action.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponSlot3);
            }

            if (weaponSlot4Action.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponSlot4);
            }

            if (weaponNextAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponNext);
            }

            if (weaponPreviousAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.WeaponPrevious);
            }

            if (targetNextAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.TargetNext);
            }

            if (targetPreviousAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.TargetPrevious);
            }

            // Shift+F also satisfies the standalone F action. The more specific all-target
            // command wins and the frame can never emit both restore requests.
            if (restoreAllAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.RestoreAll);
            }
            else if (restoreCurrentAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.RestoreCurrent);
            }
        }

        private void ProcessTimelineActions(
            bool uiFocus,
            bool sliderDrag,
            bool applicationFocused)
        {
            PlayerInputBlockReason currentReasons = PlayerInputGate.Evaluate(
                ResolveSimulationMode(),
                uiFocus,
                sliderDrag,
                applicationFocused);
            if (!PlayerInputGate.AllowsTimelineControls(currentReasons))
            {
                return;
            }

            if (togglePauseAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.TogglePause);
            }

            if (toggleReplayAction.WasPressedThisFrame())
            {
                DispatchCommand(PlayerCommandKind.ToggleReplay);
            }
        }

        private bool DispatchCommand(PlayerCommandKind kind)
        {
            bool accepted;
            switch (kind)
            {
                case PlayerCommandKind.Fire:
                    accepted = weaponController.TryFire();
                    if (accepted)
                    {
                        fireRequestCount++;
                    }
                    break;
                case PlayerCommandKind.Reload:
                    accepted = weaponController.TryReload();
                    if (accepted)
                    {
                        reloadRequestCount++;
                    }
                    break;
                case PlayerCommandKind.WeaponSlot1:
                    accepted = weaponController.TrySelectSlot(0);
                    break;
                case PlayerCommandKind.WeaponSlot2:
                    accepted = weaponController.TrySelectSlot(1);
                    break;
                case PlayerCommandKind.WeaponSlot3:
                    accepted = weaponController.TrySelectSlot(2);
                    break;
                case PlayerCommandKind.WeaponSlot4:
                    accepted = weaponController.TrySelectSlot(3);
                    break;
                case PlayerCommandKind.WeaponNext:
                    accepted = weaponController.SelectNext();
                    break;
                case PlayerCommandKind.WeaponPrevious:
                    accepted = weaponController.SelectPrevious();
                    break;
                case PlayerCommandKind.TargetNext:
                    accepted = TrySelectTarget(next: true);
                    break;
                case PlayerCommandKind.TargetPrevious:
                    accepted = TrySelectTarget(next: false);
                    break;
                case PlayerCommandKind.TargetSlot1:
                    accepted = TrySelectTargetSlot(0);
                    break;
                case PlayerCommandKind.TargetSlot2:
                    accepted = TrySelectTargetSlot(1);
                    break;
                case PlayerCommandKind.TargetSlot3:
                    accepted = TrySelectTargetSlot(2);
                    break;
                case PlayerCommandKind.TargetSlot4:
                    accepted = TrySelectTargetSlot(3);
                    break;
                case PlayerCommandKind.TargetSlot5:
                    accepted = TrySelectTargetSlot(4);
                    break;
                case PlayerCommandKind.RestoreCurrent:
                    accepted = TryRestoreCurrent();
                    break;
                case PlayerCommandKind.RestoreAll:
                    accepted = TryRestoreAll();
                    break;
                case PlayerCommandKind.ToggleReplay:
                    accepted = TryToggleReplay();
                    break;
                case PlayerCommandKind.TogglePause:
                    accepted = TryTogglePause();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }

            if (!accepted)
            {
                return false;
            }

            acceptedCommandCount++;
            TargetService targetService = ResolveTargetService();
            uint selectedTargetId =
                targetGallery != null &&
                targetGallery.isActiveAndEnabled &&
                targetGallery.SelectedPrimaryTargetId != 0u
                    ? targetGallery.SelectedPrimaryTargetId
                    : targetService != null
                        ? targetService.CurrentTargetId
                        : 0u;
            CommandIssued?.Invoke(new PlayerCommand(
                kind,
                weaponViewmodel.SelectedSlotNumber,
                selectedTargetId,
                ResolveSimulationMode()));
            return true;
        }

        private bool TrySelectTarget(bool next)
        {
            if (targetGallery != null && targetGallery.isActiveAndEnabled)
            {
                return next
                    ? targetGallery.TrySelectNext(out _)
                    : targetGallery.TrySelectPrevious(out _);
            }

            TargetService targetService = ResolveTargetService();
            if (targetService == null)
            {
                return false;
            }

            return next
                ? targetService.TrySelectNextTarget(out _)
                : targetService.TrySelectPreviousTarget(out _);
        }

        private bool TrySelectTargetSlot(int slotIndex)
        {
            return targetGallery != null &&
                   targetGallery.isActiveAndEnabled &&
                   targetGallery.TrySelectSlot(slotIndex);
        }

        private bool TryRestoreCurrent()
        {
            TargetService targetService = ResolveTargetService();
            if (targetService == null ||
                RestoreCommandBusy ||
                ResolveSimulationMode() != SimulationMode.LiveRecording)
            {
                restoreFeedback = targetService == null
                    ? "RESTORE // SERVICE UNAVAILABLE"
                    : RestoreCommandBusy
                        ? "RESTORE // BUSY"
                        : "RESTORE // LIVE MODE REQUIRED";
                RestorePresentationChanged?.Invoke();
                return false;
            }

            RestoreOptions options = CurrentRestoreOptions;
            BeginRestoreIssue();
            lastRestoreResult = targetGallery != null &&
                                targetGallery.isActiveAndEnabled
                ? targetGallery.RestoreSelectedTarget(in options)
                : targetService.RestoreCurrentTarget(in options);
            return FinishRestoreIssue(lastRestoreResult);
        }

        private bool TryRestoreAll()
        {
            TargetService targetService = ResolveTargetService();
            if (targetService == null ||
                RestoreCommandBusy ||
                ResolveSimulationMode() != SimulationMode.LiveRecording)
            {
                restoreFeedback = targetService == null
                    ? "RESTORE // SERVICE UNAVAILABLE"
                    : RestoreCommandBusy
                        ? "RESTORE // BUSY"
                        : "RESTORE // LIVE MODE REQUIRED";
                RestorePresentationChanged?.Invoke();
                return false;
            }

            RestoreOptions options = CurrentRestoreOptions;
            BeginRestoreIssue();
            lastRestoreResult = targetGallery != null &&
                                targetGallery.isActiveAndEnabled
                ? targetGallery.RestoreAllGalleryTargets(in options)
                : targetService.RestoreAllTargets(in options);
            return FinishRestoreIssue(lastRestoreResult);
        }

        private void BeginRestoreIssue()
        {
            BindRestoreEventService();
            issuingRestoreCommand = true;
            synchronousRestoreTimestamp = default;
            synchronousRestoreEventCount = 0;
            synchronousCompletedCount = 0;
            synchronousCancelledCount = 0;
            synchronousSupersededCount = 0;
        }

        private bool FinishRestoreIssue(RestoreCommandResult result)
        {
            issuingRestoreCommand = false;
            if (!result.Accepted)
            {
                restoreCommandPending = false;
                activeRestoreTimestamp = default;
                expectedRestoreTerminalCount = 0;
                observedRestoreTerminalCount = 0;
                completedRestoreCount = 0;
                cancelledRestoreCount = 0;
                supersededRestoreCount = 0;
                restoreFeedback = "RESTORE REJECTED // " + result.Status;
                RestorePresentationChanged?.Invoke();
                return false;
            }

            activeRestoreTimestamp = result.CommandTimestamp;
            expectedRestoreTerminalCount = result.AcceptedTargetCount;
            restoreBlockedUntilUiTime =
                ResolveUiTime() + restoreCommandCooldownSeconds;
            if (synchronousRestoreTimestamp == activeRestoreTimestamp)
            {
                observedRestoreTerminalCount = synchronousRestoreEventCount;
                completedRestoreCount = synchronousCompletedCount;
                cancelledRestoreCount = synchronousCancelledCount;
                supersededRestoreCount = synchronousSupersededCount;
            }
            else
            {
                observedRestoreTerminalCount = 0;
                completedRestoreCount = 0;
                cancelledRestoreCount = 0;
                supersededRestoreCount = 0;
            }

            restoreCommandPending =
                observedRestoreTerminalCount < expectedRestoreTerminalCount;
            UpdateRestoreFeedback();
            RestorePresentationChanged?.Invoke();
            return true;
        }

        private void BindRestoreEventService()
        {
            TargetService candidate = ResolveTargetService();
            if (ReferenceEquals(candidate, restoreEventService))
            {
                return;
            }

            UnbindRestoreEventService();
            if (candidate == null || candidate.IsDisposed)
            {
                return;
            }

            restoreEventService = candidate;
            restoreEventService.RestoreEventRecorded += OnRestoreEventRecorded;
        }

        private void UnbindRestoreEventService()
        {
            if (restoreEventService != null)
            {
                restoreEventService.RestoreEventRecorded -= OnRestoreEventRecorded;
                restoreEventService = null;
            }
        }

        private void OnRestoreEventRecorded(RestoreEvent restoreEvent)
        {
            if (issuingRestoreCommand)
            {
                if (synchronousRestoreEventCount == 0)
                {
                    synchronousRestoreTimestamp = restoreEvent.CommandTimestamp;
                }

                if (restoreEvent.CommandTimestamp == synchronousRestoreTimestamp)
                {
                    synchronousRestoreEventCount++;
                    IncrementRestoreOutcome(
                        restoreEvent.Outcome,
                        ref synchronousCompletedCount,
                        ref synchronousCancelledCount,
                        ref synchronousSupersededCount);
                }

                return;
            }

            if (!restoreCommandPending ||
                restoreEvent.CommandTimestamp != activeRestoreTimestamp)
            {
                return;
            }

            observedRestoreTerminalCount++;
            IncrementRestoreOutcome(
                restoreEvent.Outcome,
                ref completedRestoreCount,
                ref cancelledRestoreCount,
                ref supersededRestoreCount);
            if (observedRestoreTerminalCount >= expectedRestoreTerminalCount)
            {
                restoreCommandPending = false;
            }

            UpdateRestoreFeedback();
            RestorePresentationChanged?.Invoke();
        }

        private void RefreshRestoreCommandState()
        {
            if (!restoreCommandPending)
            {
                return;
            }

            bool active = targetGallery != null && targetGallery.isActiveAndEnabled
                ? targetGallery.IsAnyGalleryRestoreActive()
                : true;
            if (active)
            {
                return;
            }

            restoreCommandPending = false;
            if (observedRestoreTerminalCount < expectedRestoreTerminalCount)
            {
                restoreFeedback = "RESTORE // FINISHED";
            }
            else
            {
                UpdateRestoreFeedback();
            }

            RestorePresentationChanged?.Invoke();
        }

        private void UpdateRestoreFeedback()
        {
            if (restoreCommandPending)
            {
                restoreFeedback = "RESTORE RUNNING // " +
                                  observedRestoreTerminalCount + " OF " +
                                  expectedRestoreTerminalCount;
                return;
            }

            if (cancelledRestoreCount > 0 || supersededRestoreCount > 0)
            {
                restoreFeedback = "RESTORE FINISHED // " +
                                  completedRestoreCount + " COMPLETE " +
                                  cancelledRestoreCount + " CANCELLED";
                return;
            }

            restoreFeedback = "RESTORE COMPLETE // " +
                              completedRestoreCount + " OF " +
                              expectedRestoreTerminalCount;
        }

        private static void IncrementRestoreOutcome(
            RestoreOutcome outcome,
            ref int completed,
            ref int cancelled,
            ref int superseded)
        {
            switch (outcome)
            {
                case RestoreOutcome.Completed:
                    completed++;
                    break;
                case RestoreOutcome.CancelledByImpact:
                    cancelled++;
                    break;
                case RestoreOutcome.SupersededByRestore:
                    superseded++;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(outcome),
                        outcome,
                        null);
            }
        }

        private double ResolveUiTime()
        {
            ISimulationClock currentClock = ResolveClock();
            return currentClock != null && !currentClock.IsDisposed
                ? currentClock.UnscaledUiTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private bool TryTogglePause()
        {
            ReplayController replay =
                ServiceBootstrap.Instance != null
                    ? ServiceBootstrap.Instance.ReplayController
                    : null;
            if (replay != null)
            {
                return replay.TogglePause();
            }

            ISimulationClock currentClock = ResolveClock();
            if (currentClock == null || currentClock.IsDisposed)
            {
                return false;
            }

            if (currentClock.Mode == SimulationMode.Paused)
            {
                SimulationMode resumeMode = modeBeforePlayerPause == SimulationMode.Paused
                    ? SimulationMode.LiveRecording
                    : modeBeforePlayerPause;
                return currentClock.SetMode(resumeMode);
            }

            modeBeforePlayerPause = currentClock.Mode;
            return currentClock.SetMode(SimulationMode.Paused);
        }

        private bool TryToggleReplay()
        {
            ReplayController replay =
                ServiceBootstrap.Instance != null
                    ? ServiceBootstrap.Instance.ReplayController
                    : null;
            if (replay != null)
            {
                return replay.ToggleReplay();
            }

            ISimulationClock currentClock = ResolveClock();
            if (currentClock == null || currentClock.IsDisposed)
            {
                return false;
            }

            SimulationMode targetMode =
                currentClock.Mode == SimulationMode.Playback ||
                currentClock.Mode == SimulationMode.Scrubbing
                    ? SimulationMode.LiveRecording
                    : SimulationMode.Playback;
            return currentClock.SetMode(targetMode);
        }

        private void RefreshBlockReasons(
            SimulationMode mode,
            bool uiFocus,
            bool sliderDrag,
            bool applicationFocused)
        {
            blockReasons = PlayerInputGate.Evaluate(
                mode,
                uiFocus,
                sliderDrag,
                applicationFocused);
            bool shouldLock =
                lockCursorDuringGameplay &&
                PlayerInputGate.AllowsGameplay(blockReasons);
            SetCursorState(
                shouldLock ? CursorLockMode.Locked : CursorLockMode.None,
                visible: !shouldLock);
        }

        private void SetCursorState(CursorLockMode lockMode, bool visible)
        {
            desiredCursorLockMode = lockMode;
            desiredCursorVisible = visible;
            if (Cursor.lockState != lockMode)
            {
                Cursor.lockState = lockMode;
            }

            if (Cursor.visible != visible)
            {
                Cursor.visible = visible;
            }
        }

        private bool ResolveUiFocus()
        {
            if (externalUiFocus)
            {
                return true;
            }

            EventSystem eventSystem = EventSystem.current;
            return eventSystem != null &&
                   eventSystem.currentSelectedGameObject != null &&
                   eventSystem.currentSelectedGameObject.activeInHierarchy;
        }

        private bool ResolveSliderDrag()
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null
                ? eventSystem.currentSelectedGameObject
                : null;
            return selected != null &&
                   selected.GetComponentInParent<Slider>() != null &&
                   uiClickAction != null &&
                   uiClickAction.IsPressed();
        }

        private ISimulationClock ResolveClock()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            clock = bootstrap != null ? bootstrap.SimulationClock : null;
            return clock;
        }

        private TargetService ResolveTargetService()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            return bootstrap != null ? bootstrap.TargetService : null;
        }

        private SimulationMode ResolveSimulationMode()
        {
            ISimulationClock currentClock = ResolveClock();
            return currentClock != null && !currentClock.IsDisposed
                ? currentClock.Mode
                : SimulationMode.LiveRecording;
        }

        private static InputAction RequireAction(InputActionMap map, string actionName)
        {
            return map.FindAction(actionName, throwIfNotFound: true);
        }
    }
}
