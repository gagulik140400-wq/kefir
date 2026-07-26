using System;
using System.Globalization;
using ImpactLab.Deformation;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.UI
{
    /// <summary>
    /// View-only presenter for Polygon17. Buttons dispatch through PlayerInputRouter and every
    /// displayed value is pulled from the owning gallery, inventory, clock or projectile pool.
    /// The presenter never owns a duplicate weapon, target or simulation state machine.
    /// </summary>
    [AddComponentMenu("Impact Lab/UI/Gameplay HUD Presenter")]
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class GameplayHudPresenter : MonoBehaviour
    {
        public const int RequiredTargetButtonCount = 5;
        public const int RequiredWeaponButtonCount = 4;

        [Header("Authoritative Controllers")]
        [SerializeField]
        [Tooltip("Existing player input router used by keyboard and every actionable HUD button.")]
        private PlayerInputRouter inputRouter;

        [SerializeField]
        [Tooltip("Existing scene-owned five-slot Polygon17 target gallery controller.")]
        private Polygon17TargetGalleryController targetGallery;

        [SerializeField]
        [Tooltip("Authoritative four-slot weapon inventory used for selection, ammo and state display.")]
        private WeaponInventory weaponInventory;

        [SerializeField]
        [Tooltip("Authoritative weapon controller used only to read effective aim and scope state.")]
        private WeaponController weaponController;

        [Header("Target Controls")]
        [SerializeField]
        [Tooltip("Previous logical target button. Dispatches the same command as Q.")]
        private Button previousTargetButton;

        [SerializeField]
        [Tooltip("Next logical target button. Dispatches the same command as E.")]
        private Button nextTargetButton;

        [SerializeField]
        [Tooltip("Five direct target buttons ordered T01 through T05.")]
        private Button[] targetButtons = new Button[RequiredTargetButtonCount];

        [Header("Restore Controls")]
        [SerializeField]
        [Tooltip("Restores every mesh shell of the selected logical target. Same command as F.")]
        private Button restoreCurrentButton;

        [SerializeField]
        [Tooltip("Restores only all five gallery logical targets. Same command as Shift+F.")]
        private Button restoreAllButton;

        [SerializeField]
        [Tooltip("Selects immediate restoration for both keyboard and UI commands.")]
        private Button immediateRestoreModeButton;

        [SerializeField]
        [Tooltip("Selects smooth duration-based restoration for both keyboard and UI commands.")]
        private Button smoothRestoreModeButton;

        [Header("Weapon Controls")]
        [SerializeField]
        [Tooltip("Four direct weapon buttons ordered Pistol, Shotgun, Sniper, Grenade Launcher.")]
        private Button[] weaponButtons = new Button[RequiredWeaponButtonCount];

        [Header("Readouts")]
        [SerializeField] private TMP_Text targetNameLabel;
        [SerializeField] private TMP_Text targetProfileLabel;
        [SerializeField] private TMP_Text targetVerticesLabel;
        [SerializeField] private TMP_Text targetColliderLabel;
        [SerializeField] private TMP_Text restoreStatusLabel;
        [SerializeField] private TMP_Text weaponNameLabel;
        [SerializeField] private TMP_Text ammunitionLabel;
        [SerializeField] private TMP_Text weaponStateLabel;
        [SerializeField] private TMP_Text aimStateLabel;
        [SerializeField] private TMP_Text simulationModeLabel;
        [SerializeField] private TMP_Text projectileCountLabel;
        [SerializeField] private TMP_Text inputFocusLabel;

        [Header("Crosshair and Target Pointer")]
        [SerializeField]
        [Tooltip("CanvasGroup for the hip/aim crosshair. Scope mode always forces alpha to zero.")]
        private CanvasGroup crosshairCanvasGroup;

        [SerializeField]
        [Tooltip("Crosshair transform scaled down during non-scope aiming.")]
        private RectTransform crosshairTransform;

        [SerializeField]
        [Tooltip("Selected-target screen pointer animated toward the deployed target without moving the player or camera.")]
        private RectTransform targetPointer;

        [SerializeField]
        [Tooltip("CanvasGroup controlling selected-target pointer visibility.")]
        private CanvasGroup targetPointerCanvasGroup;

        [SerializeField]
        [Tooltip("HUD canvas used to convert selected target screen coordinates.")]
        private Canvas hudCanvas;

        [SerializeField]
        [Tooltip("Player world camera used for selected-target screen projection.")]
        private Camera worldCamera;

        [Header("Controls Legend")]
        [SerializeField] private GameObject controlsLegend;
        [SerializeField] private Button controlsLegendToggleButton;
        [SerializeField] private TMP_Text controlsLegendToggleLabel;

        [Header("Presentation Settings")]
        [SerializeField]
        [Range(0.05f, 0.5f)]
        [Tooltip("Unscaled seconds between authoritative target-stat and service-status refreshes.")]
        private float statusRefreshIntervalSeconds = 0.15f;

        [SerializeField]
        [Tooltip("Tint used by selected target and weapon buttons.")]
        private Color selectedButtonColor = new Color(0.12f, 0.76f, 0.9f, 0.96f);

        [SerializeField]
        [Tooltip("Tint used by unselected target and weapon buttons.")]
        private Color idleButtonColor = new Color(0.075f, 0.105f, 0.13f, 0.92f);

        [SerializeField]
        [Tooltip("Tint used by disabled restore settings and command buttons.")]
        private Color disabledButtonColor = new Color(0.18f, 0.2f, 0.22f, 0.72f);

        private ISimulationClock boundClock;
        private WeaponInventory boundInventory;
        private double nextStatusRefreshUiTime;
        private int lastProjectileCount = -1;
        private bool lastScopeVisible;
        private bool lastAimVisible;
        private bool legendVisible = true;
        private Vector2 pointerVelocity;
        private bool listenersBound;

        public PlayerInputRouter InputRouter => inputRouter;
        public Polygon17TargetGalleryController TargetGallery => targetGallery;
        public WeaponInventory WeaponInventory => weaponInventory;
        public WeaponController WeaponController => weaponController;
        public Button PreviousTargetButton => previousTargetButton;
        public Button NextTargetButton => nextTargetButton;
        public Button[] TargetButtons => targetButtons;
        public Button RestoreCurrentButton => restoreCurrentButton;
        public Button RestoreAllButton => restoreAllButton;
        public Button ImmediateRestoreModeButton => immediateRestoreModeButton;
        public Button SmoothRestoreModeButton => smoothRestoreModeButton;
        public Button[] WeaponButtons => weaponButtons;
        public Canvas HudCanvas => hudCanvas;
        public Camera WorldCamera => worldCamera;
        public CanvasGroup CrosshairCanvasGroup => crosshairCanvasGroup;
        public TMP_Text TargetVerticesLabel => targetVerticesLabel;
        public TMP_Text RestoreStatusLabel => restoreStatusLabel;
        public TMP_Text AmmunitionLabel => ammunitionLabel;
        public TMP_Text SimulationModeLabel => simulationModeLabel;
        public TMP_Text ProjectileCountLabel => projectileCountLabel;
        public bool ControlsLegendVisible => legendVisible;

        private void OnValidate()
        {
            statusRefreshIntervalSeconds = Mathf.Clamp(
                statusRefreshIntervalSeconds,
                0.05f,
                0.5f);
        }

        private void OnEnable()
        {
            if (!HasRequiredReferences())
            {
                Debug.LogError(
                    "[ImpactLab] Gameplay HUD presenter is missing required controller, button or readout references.",
                    this);
                enabled = false;
                return;
            }

            BindButtonListeners();
            targetGallery.SelectionChanged += OnTargetSelectionChanged;
            inputRouter.RestorePresentationChanged += OnRestorePresentationChanged;
            BindAuthoritativeServices();
            nextStatusRefreshUiTime = 0d;
            RefreshNow();
        }

        private void OnDisable()
        {
            UnbindButtonListeners();
            if (targetGallery != null)
            {
                targetGallery.SelectionChanged -= OnTargetSelectionChanged;
            }

            if (inputRouter != null)
            {
                inputRouter.RestorePresentationChanged -= OnRestorePresentationChanged;
            }

            UnbindInventory();
            UnbindClock();
        }

        private void Update()
        {
            BindAuthoritativeServices();
            UpdateCrosshair();
            UpdateTargetPointer();

            double uiTime = ResolveUiTime();
            if (uiTime < nextStatusRefreshUiTime)
            {
                return;
            }

            nextStatusRefreshUiTime = uiTime + statusRefreshIntervalSeconds;
            RefreshTargetHud();
            RefreshWeaponHud();
            RefreshServiceHud();
            RefreshRestoreHud();
            RefreshButtonInteractivity();
        }

        public void RefreshNow()
        {
            BindAuthoritativeServices();
            RefreshTargetHud();
            RefreshWeaponHud();
            RefreshServiceHud();
            RefreshRestoreHud();
            RefreshButtonInteractivity();
            UpdateCrosshair(force: true);
            UpdateTargetPointer(force: true);
        }

        private bool HasRequiredReferences()
        {
            if (inputRouter == null ||
                targetGallery == null ||
                weaponInventory == null ||
                weaponController == null ||
                previousTargetButton == null ||
                nextTargetButton == null ||
                restoreCurrentButton == null ||
                restoreAllButton == null ||
                immediateRestoreModeButton == null ||
                smoothRestoreModeButton == null ||
                targetButtons == null ||
                targetButtons.Length != RequiredTargetButtonCount ||
                weaponButtons == null ||
                weaponButtons.Length != RequiredWeaponButtonCount ||
                targetNameLabel == null ||
                targetProfileLabel == null ||
                targetVerticesLabel == null ||
                targetColliderLabel == null ||
                restoreStatusLabel == null ||
                weaponNameLabel == null ||
                ammunitionLabel == null ||
                weaponStateLabel == null ||
                aimStateLabel == null ||
                simulationModeLabel == null ||
                projectileCountLabel == null ||
                inputFocusLabel == null ||
                crosshairCanvasGroup == null ||
                crosshairTransform == null ||
                targetPointer == null ||
                targetPointerCanvasGroup == null ||
                hudCanvas == null ||
                worldCamera == null ||
                controlsLegend == null ||
                controlsLegendToggleButton == null ||
                controlsLegendToggleLabel == null)
            {
                return false;
            }

            for (int index = 0; index < targetButtons.Length; index++)
            {
                if (targetButtons[index] == null)
                {
                    return false;
                }
            }

            for (int index = 0; index < weaponButtons.Length; index++)
            {
                if (weaponButtons[index] == null)
                {
                    return false;
                }
            }

            return true;
        }

        private void BindButtonListeners()
        {
            if (listenersBound)
            {
                return;
            }

            previousTargetButton.onClick.AddListener(OnPreviousTargetClicked);
            nextTargetButton.onClick.AddListener(OnNextTargetClicked);
            targetButtons[0].onClick.AddListener(OnTargetOneClicked);
            targetButtons[1].onClick.AddListener(OnTargetTwoClicked);
            targetButtons[2].onClick.AddListener(OnTargetThreeClicked);
            targetButtons[3].onClick.AddListener(OnTargetFourClicked);
            targetButtons[4].onClick.AddListener(OnTargetFiveClicked);
            restoreCurrentButton.onClick.AddListener(OnRestoreCurrentClicked);
            restoreAllButton.onClick.AddListener(OnRestoreAllClicked);
            immediateRestoreModeButton.onClick.AddListener(OnImmediateModeClicked);
            smoothRestoreModeButton.onClick.AddListener(OnSmoothModeClicked);
            weaponButtons[0].onClick.AddListener(OnPistolClicked);
            weaponButtons[1].onClick.AddListener(OnShotgunClicked);
            weaponButtons[2].onClick.AddListener(OnSniperClicked);
            weaponButtons[3].onClick.AddListener(OnGrenadeLauncherClicked);
            controlsLegendToggleButton.onClick.AddListener(OnLegendToggleClicked);
            listenersBound = true;
        }

        private void UnbindButtonListeners()
        {
            if (!listenersBound)
            {
                return;
            }

            previousTargetButton.onClick.RemoveListener(OnPreviousTargetClicked);
            nextTargetButton.onClick.RemoveListener(OnNextTargetClicked);
            targetButtons[0].onClick.RemoveListener(OnTargetOneClicked);
            targetButtons[1].onClick.RemoveListener(OnTargetTwoClicked);
            targetButtons[2].onClick.RemoveListener(OnTargetThreeClicked);
            targetButtons[3].onClick.RemoveListener(OnTargetFourClicked);
            targetButtons[4].onClick.RemoveListener(OnTargetFiveClicked);
            restoreCurrentButton.onClick.RemoveListener(OnRestoreCurrentClicked);
            restoreAllButton.onClick.RemoveListener(OnRestoreAllClicked);
            immediateRestoreModeButton.onClick.RemoveListener(OnImmediateModeClicked);
            smoothRestoreModeButton.onClick.RemoveListener(OnSmoothModeClicked);
            weaponButtons[0].onClick.RemoveListener(OnPistolClicked);
            weaponButtons[1].onClick.RemoveListener(OnShotgunClicked);
            weaponButtons[2].onClick.RemoveListener(OnSniperClicked);
            weaponButtons[3].onClick.RemoveListener(OnGrenadeLauncherClicked);
            controlsLegendToggleButton.onClick.RemoveListener(OnLegendToggleClicked);
            listenersBound = false;
        }

        private void BindAuthoritativeServices()
        {
            if (!ReferenceEquals(boundInventory, weaponInventory))
            {
                UnbindInventory();
                boundInventory = weaponInventory;
                if (boundInventory != null)
                {
                    boundInventory.SelectionChanged += OnWeaponSelectionChanged;
                    boundInventory.AmmoChanged += OnWeaponAmmoChanged;
                    boundInventory.StateChanged += OnWeaponStateChanged;
                }
            }

            ISimulationClock candidateClock = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.SimulationClock
                : null;
            if (!ReferenceEquals(candidateClock, boundClock))
            {
                UnbindClock();
                if (candidateClock != null && !candidateClock.IsDisposed)
                {
                    boundClock = candidateClock;
                    boundClock.ModeChanged += OnSimulationModeChanged;
                }
            }
        }

        private void UnbindInventory()
        {
            if (boundInventory == null)
            {
                return;
            }

            boundInventory.SelectionChanged -= OnWeaponSelectionChanged;
            boundInventory.AmmoChanged -= OnWeaponAmmoChanged;
            boundInventory.StateChanged -= OnWeaponStateChanged;
            boundInventory = null;
        }

        private void UnbindClock()
        {
            if (boundClock != null)
            {
                boundClock.ModeChanged -= OnSimulationModeChanged;
                boundClock = null;
            }
        }

        private void OnTargetSelectionChanged(TargetGallerySelection selection)
        {
            RefreshTargetHud();
            RefreshTargetButtonHighlights();
            UpdateTargetPointer(force: true);
        }

        private void OnWeaponSelectionChanged(WeaponSelectionEvent selection)
        {
            RefreshWeaponHud();
        }

        private void OnWeaponAmmoChanged(WeaponAmmoEvent ammoEvent)
        {
            if (weaponInventory != null &&
                ammoEvent.SlotIndex == weaponInventory.SelectedSlotIndex)
            {
                RefreshWeaponHud();
            }
        }

        private void OnWeaponStateChanged(WeaponStateEvent stateEvent)
        {
            if (weaponInventory != null &&
                stateEvent.SlotIndex == weaponInventory.SelectedSlotIndex)
            {
                RefreshWeaponHud();
            }
        }

        private void OnSimulationModeChanged(SimulationModeChanged change)
        {
            RefreshServiceHud();
            RefreshButtonInteractivity();
        }

        private void OnRestorePresentationChanged()
        {
            RefreshRestoreHud();
            RefreshButtonInteractivity();
        }

        private void RefreshTargetHud()
        {
            if (!targetGallery.TryGetSlotMetrics(
                    targetGallery.SelectedSlotIndex,
                    out TargetGallerySlotMetrics metrics))
            {
                targetNameLabel.SetText("TARGET // UNAVAILABLE");
                targetProfileLabel.SetText("PROFILE // UNAVAILABLE");
                targetVerticesLabel.SetText("VERTICES // 0 / 0 // 0.0%");
                targetColliderLabel.SetText("COLLIDER // UNAVAILABLE");
                return;
            }

            targetNameLabel.text = string.Format(
                CultureInfo.InvariantCulture,
                "TARGET {0:00} // {1}",
                metrics.SlotIndex + 1,
                metrics.DisplayName);
            targetProfileLabel.text = "PROFILE // " +
                                      NormalizeDisplayValue(
                                          metrics.MaterialProfileName);
            targetVerticesLabel.text = string.Format(
                CultureInfo.InvariantCulture,
                "VERTICES // {0} / {1} // {2:F1}%",
                metrics.ChangedVertexCount,
                metrics.TotalVertexCount,
                metrics.ChangedVertexPercent);
            targetColliderLabel.text = "COLLIDER // " +
                                       (metrics.HasMixedColliderPolicies
                                           ? "MIXED"
                                           : NormalizeDisplayValue(
                                               metrics.ColliderPolicy.ToString()));
            RefreshTargetButtonHighlights();
        }

        private void RefreshTargetButtonHighlights()
        {
            int selectedSlot = targetGallery.SelectedSlotIndex;
            for (int index = 0; index < targetButtons.Length; index++)
            {
                ApplyButtonTint(targetButtons[index], index == selectedSlot);
            }
        }

        private void RefreshWeaponHud()
        {
            WeaponDefinition definition = weaponInventory.CurrentDefinition;
            if (definition == null)
            {
                weaponNameLabel.SetText("WEAPON // UNAVAILABLE");
                ammunitionLabel.SetText("AMMO // 0 / 0");
                weaponStateLabel.SetText("STATE // UNEQUIPPED");
                aimStateLabel.SetText("AIM // HIP");
                return;
            }

            AmmoSnapshot ammunition = weaponInventory.CurrentAmmunition;
            WeaponState state = weaponInventory.CurrentState;
            weaponNameLabel.text = "WEAPON // " +
                                   NormalizeDisplayValue(definition.DisplayName);
            ammunitionLabel.text = string.Format(
                CultureInfo.InvariantCulture,
                "AMMO // {0} / {1}   RESERVE // {2}",
                ammunition.MagazineRounds,
                ammunition.MagazineCapacity,
                ammunition.ReserveRounds);

            if (state == WeaponState.Reloading)
            {
                float progress = weaponInventory.GetCurrentStateProgress(
                    ResolveSimulationTime());
                weaponStateLabel.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "STATE // RELOADING {0:F0}%",
                    progress * 100f);
            }
            else
            {
                weaponStateLabel.text = "STATE // " +
                                        NormalizeDisplayValue(state.ToString());
            }

            aimStateLabel.text = ResolveAimLabel();
            int selectedSlot = weaponInventory.SelectedSlotIndex;
            for (int index = 0; index < weaponButtons.Length; index++)
            {
                ApplyButtonTint(weaponButtons[index], index == selectedSlot);
            }
        }

        private void RefreshServiceHud()
        {
            SimulationMode mode = boundClock != null && !boundClock.IsDisposed
                ? boundClock.Mode
                : SimulationMode.LiveRecording;
            simulationModeLabel.text = "SIMULATION // " +
                                       NormalizeDisplayValue(mode.ToString());
            ProjectilePool pool = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.ProjectilePool
                : null;
            int activeCount = pool != null ? pool.ActiveCount : 0;
            if (activeCount != lastProjectileCount)
            {
                lastProjectileCount = activeCount;
                projectileCountLabel.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "PROJECTILES // {0}",
                    activeCount);
            }

            bool uiFocused = inputRouter.ExternalUiFocus ||
                             (inputRouter.BlockReasons &
                              PlayerInputBlockReason.UiFocus) != 0;
            inputFocusLabel.SetText(
                uiFocused
                    ? "INPUT // HUD FOCUS // ESC RELEASE"
                    : "INPUT // GAME // TAB HUD");
        }

        private void RefreshRestoreHud()
        {
            restoreStatusLabel.text = NormalizeDisplayValue(
                inputRouter.RestoreFeedback);
            ApplyButtonTint(
                immediateRestoreModeButton,
                inputRouter.SelectedRestoreMode == RestoreMode.Immediate);
            ApplyButtonTint(
                smoothRestoreModeButton,
                inputRouter.SelectedRestoreMode == RestoreMode.Smooth);
        }

        private void RefreshButtonInteractivity()
        {
            bool live = boundClock == null ||
                        boundClock.IsDisposed ||
                        boundClock.Mode == SimulationMode.LiveRecording;
            previousTargetButton.interactable = live;
            nextTargetButton.interactable = live;
            for (int index = 0; index < targetButtons.Length; index++)
            {
                targetButtons[index].interactable = live;
            }

            for (int index = 0; index < weaponButtons.Length; index++)
            {
                weaponButtons[index].interactable = live;
            }

            bool restoreReady = live && !inputRouter.RestoreCommandBusy;
            restoreCurrentButton.interactable = restoreReady;
            restoreAllButton.interactable = restoreReady;
            immediateRestoreModeButton.interactable = restoreReady;
            smoothRestoreModeButton.interactable = restoreReady;
            if (restoreReady)
            {
                ApplyButtonTint(restoreCurrentButton, selected: false);
                ApplyButtonTint(restoreAllButton, selected: false);
            }
            else
            {
                if (restoreCurrentButton.image != null)
                {
                    restoreCurrentButton.image.color = disabledButtonColor;
                }

                if (restoreAllButton.image != null)
                {
                    restoreAllButton.image.color = disabledButtonColor;
                }
            }
        }

        private void UpdateCrosshair(bool force = false)
        {
            bool scopeVisible = weaponController.ScopeOverlay != null &&
                                weaponController.ScopeOverlay.IsVisible;
            bool aiming = weaponController.IsAiming;
            if (!force &&
                scopeVisible == lastScopeVisible &&
                aiming == lastAimVisible)
            {
                return;
            }

            lastScopeVisible = scopeVisible;
            lastAimVisible = aiming;
            crosshairCanvasGroup.alpha = scopeVisible ? 0f : 1f;
            crosshairCanvasGroup.blocksRaycasts = false;
            crosshairCanvasGroup.interactable = false;
            crosshairTransform.localScale = aiming && !scopeVisible
                ? Vector3.one * 0.7f
                : Vector3.one;
            aimStateLabel.text = ResolveAimLabel();
        }

        private string ResolveAimLabel()
        {
            bool scopeVisible = weaponController.ScopeOverlay != null &&
                                weaponController.ScopeOverlay.IsVisible;
            Camera aimCamera = weaponController.CameraRig != null
                ? weaponController.CameraRig.WorldCamera
                : worldCamera;
            float fieldOfView = aimCamera != null
                ? aimCamera.fieldOfView
                : weaponController.HipWorldFieldOfView;
            if (scopeVisible)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "AIM // SCOPE // FOV {0:F0}",
                    fieldOfView);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                weaponController.IsAiming
                    ? "AIM // ADS // FOV {0:F0}"
                    : "AIM // HIP // FOV {0:F0}",
                fieldOfView);
        }

        private void UpdateTargetPointer(bool force = false)
        {
            Transform selectedRoot = targetGallery.SelectedTargetRoot;
            if (selectedRoot == null || worldCamera == null || hudCanvas == null)
            {
                targetPointerCanvasGroup.alpha = 0f;
                return;
            }

            Vector3 worldPoint = selectedRoot.position + Vector3.up * 1.6f;
            Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldPoint);
            if (screenPoint.z <= 0f)
            {
                targetPointerCanvasGroup.alpha = 0f;
                return;
            }

            RectTransform canvasRect = hudCanvas.transform as RectTransform;
            Camera eventCamera = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : hudCanvas.worldCamera;
            if (canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    screenPoint,
                    eventCamera,
                    out Vector2 localPoint))
            {
                targetPointerCanvasGroup.alpha = 0f;
                return;
            }

            Rect safeRect = canvasRect.rect;
            localPoint.x = Mathf.Clamp(
                localPoint.x,
                safeRect.xMin + 36f,
                safeRect.xMax - 36f);
            localPoint.y = Mathf.Clamp(
                localPoint.y,
                safeRect.yMin + 36f,
                safeRect.yMax - 36f);
            targetPointer.anchoredPosition = force
                ? localPoint
                : Vector2.SmoothDamp(
                    targetPointer.anchoredPosition,
                    localPoint,
                    ref pointerVelocity,
                    0.12f,
                    Mathf.Infinity,
                    Time.unscaledDeltaTime);
            targetPointerCanvasGroup.alpha = 1f;
            targetPointerCanvasGroup.blocksRaycasts = false;
            targetPointerCanvasGroup.interactable = false;
        }

        private void ApplyButtonTint(Button button, bool selected)
        {
            if (button != null && button.image != null)
            {
                button.image.color = selected
                    ? selectedButtonColor
                    : idleButtonColor;
            }
        }

        private static string NormalizeDisplayValue(string value)
        {
            return string.IsNullOrEmpty(value)
                ? "UNAVAILABLE"
                : value.Replace('_', ' ').ToUpperInvariant();
        }

        private double ResolveUiTime()
        {
            return boundClock != null && !boundClock.IsDisposed
                ? boundClock.UnscaledUiTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private double ResolveSimulationTime()
        {
            return boundClock != null && !boundClock.IsDisposed
                ? boundClock.SimulationTimeSeconds
                : 0d;
        }

        private void OnPreviousTargetClicked()
        {
            inputRouter.TryIssueUiCommand(PlayerCommandKind.TargetPrevious);
            RefreshNow();
        }

        private void OnNextTargetClicked()
        {
            inputRouter.TryIssueUiCommand(PlayerCommandKind.TargetNext);
            RefreshNow();
        }

        private void OnTargetOneClicked()
        {
            IssueTargetSlot(PlayerCommandKind.TargetSlot1);
        }

        private void OnTargetTwoClicked()
        {
            IssueTargetSlot(PlayerCommandKind.TargetSlot2);
        }

        private void OnTargetThreeClicked()
        {
            IssueTargetSlot(PlayerCommandKind.TargetSlot3);
        }

        private void OnTargetFourClicked()
        {
            IssueTargetSlot(PlayerCommandKind.TargetSlot4);
        }

        private void OnTargetFiveClicked()
        {
            IssueTargetSlot(PlayerCommandKind.TargetSlot5);
        }

        private void IssueTargetSlot(PlayerCommandKind command)
        {
            inputRouter.TryIssueUiCommand(command);
            RefreshNow();
        }

        private void OnRestoreCurrentClicked()
        {
            inputRouter.TryIssueUiCommand(PlayerCommandKind.RestoreCurrent);
            RefreshNow();
        }

        private void OnRestoreAllClicked()
        {
            inputRouter.TryIssueUiCommand(PlayerCommandKind.RestoreAll);
            RefreshNow();
        }

        private void OnImmediateModeClicked()
        {
            inputRouter.TrySetRestoreMode(RestoreMode.Immediate);
            RefreshNow();
        }

        private void OnSmoothModeClicked()
        {
            inputRouter.TrySetRestoreMode(RestoreMode.Smooth);
            RefreshNow();
        }

        private void OnPistolClicked()
        {
            IssueWeaponSlot(PlayerCommandKind.WeaponSlot1);
        }

        private void OnShotgunClicked()
        {
            IssueWeaponSlot(PlayerCommandKind.WeaponSlot2);
        }

        private void OnSniperClicked()
        {
            IssueWeaponSlot(PlayerCommandKind.WeaponSlot3);
        }

        private void OnGrenadeLauncherClicked()
        {
            IssueWeaponSlot(PlayerCommandKind.WeaponSlot4);
        }

        private void IssueWeaponSlot(PlayerCommandKind command)
        {
            inputRouter.TryIssueUiCommand(command);
            RefreshNow();
        }

        private void OnLegendToggleClicked()
        {
            legendVisible = !legendVisible;
            controlsLegend.SetActive(legendVisible);
            controlsLegendToggleLabel.SetText(
                legendVisible ? "HIDE CONTROLS" : "SHOW CONTROLS");
        }
    }
}
