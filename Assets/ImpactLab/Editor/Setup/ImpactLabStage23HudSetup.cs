using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ImpactLab.Player;
using ImpactLab.Targets;
using ImpactLab.UI;
using ImpactLab.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Preservation-safe Stage 23 authoring for the scene-owned Polygon17 gameplay HUD.
    /// The pass only rebuilds its named child below the existing Target Gallery zone and
    /// binds it to the already-authored player, weapons and gallery controllers.
    /// </summary>
    public static class ImpactLabStage23HudSetup
    {
        public const string HudRootName = "Stage 23 Gameplay HUD";
        public const int HudSortingOrder = 250;

        private const string ScenePath = "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string BootstrapScenePath = "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string ProductionRootName = "Stage 22 Polygon17 Production";
        private const string TargetGalleryZoneName = "Target Gallery";
        private const string FontAssetPath =
            "Assets/ImpactLab/Art/FirstParty/Environment/Stage22/Fonts/FA_RajdhaniSemiBold_P17.asset";
        private const string DefaultVisualOutputFolder = "work/stage23/visual";
        private const string VisualOutputArgument = "-impactLabStage23VisualOutput";
        private const int ScopeSortingOrder = 400;

        private static readonly Color PanelColor =
            new Color(0.025f, 0.04f, 0.055f, 0.92f);
        private static readonly Color PanelSecondaryColor =
            new Color(0.045f, 0.07f, 0.09f, 0.94f);
        private static readonly Color IdleButtonColor =
            new Color(0.075f, 0.105f, 0.13f, 0.96f);
        private static readonly Color SelectedColor =
            new Color(0.12f, 0.76f, 0.9f, 0.98f);
        private static readonly Color WarningColor =
            new Color(1f, 0.55f, 0.12f, 0.98f);
        private static readonly Color TextColor =
            new Color(0.9f, 0.96f, 0.98f, 1f);
        private static readonly Color MutedTextColor =
            new Color(0.62f, 0.72f, 0.77f, 1f);

        [MenuItem("Tools/Impact Lab/Stage 23/Build Gameplay HUD")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = RunForTests();
            Debug.Log(
                "[ImpactLab] Stage 23 HUD authoring passed two idempotent passes. SIGNATURE=" +
                signature);
        }

        public static void RunBatch()
        {
            try
            {
                string signature = RunForTests();
                Debug.Log(
                    "[ImpactLab] Stage 23 HUD authoring passed two idempotent passes. SIGNATURE=" +
                    signature);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
        }

        [MenuItem("Tools/Impact Lab/Stage 23/Capture Gameplay HUD Visual Audit")]
        private static void CaptureVisualAuditFromMenu()
        {
            CaptureVisualAudit();
        }

        public static void CaptureVisualAuditBatch()
        {
            try
            {
                CaptureVisualAudit();
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
        }

        /// <summary>
        /// Performs two serialized passes and compares a file-ID-independent semantic signature.
        /// </summary>
        public static string RunForTests()
        {
            GuardPaths();
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string first = BuildValidateAndSavePass();
                string second = BuildValidateAndSavePass();
                Require(
                    string.Equals(first, second, StringComparison.Ordinal),
                    "Stage 23 HUD authoring is not semantically idempotent.");
                ValidateBootstrapInputModule();
                return second;
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static string ValidateForTests()
        {
            GuardPaths();
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(
                    ScenePath,
                    OpenSceneMode.Single);
                string signature = ValidateLoadedScene(scene);
                ValidateBootstrapInputModule();
                return signature;
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        /// <summary>
        /// Called by Stage 22 after it reconstructs the owned production root. This is deliberately
        /// public so Stage 22 never saves a scene in which its Target Gallery rebuild removed the HUD.
        /// </summary>
        public static void ConfigureLoadedScene(Scene scene)
        {
            GuardPaths();
            Require(scene.IsValid() && scene.isLoaded, "Polygon17 scene is not loaded.");
            Require(
                string.Equals(scene.path, ScenePath, StringComparison.Ordinal),
                "Stage 23 HUD may only author Polygon17.unity.");

            GameObject production = FindSceneRoot(scene, ProductionRootName);
            Require(production != null, "Stage 22 production root is missing.");
            Transform galleryZone = production.transform.Find(TargetGalleryZoneName);
            Require(galleryZone != null, "Stage 22 Target Gallery zone is missing.");

            Transform previousHud = galleryZone.Find(HudRootName);
            if (previousHud != null)
            {
                UnityEngine.Object.DestroyImmediate(previousHud.gameObject);
            }

            PlayerInputRouter router = FindExactlyOne<PlayerInputRouter>(scene);
            Polygon17TargetGalleryController gallery =
                FindExactlyOne<Polygon17TargetGalleryController>(scene);
            WeaponController weaponController = FindExactlyOne<WeaponController>(scene);
            WeaponInventory inventory = FindExactlyOne<WeaponInventory>(scene);
            FirstPersonPlayerController player =
                FindExactlyOne<FirstPersonPlayerController>(scene);
            CharacterController safetyCollider =
                player.GetComponent<CharacterController>();
            Require(safetyCollider != null, "Player CharacterController is missing.");
            Require(
                weaponController.Inventory == inventory,
                "WeaponController is not bound to the authoritative inventory.");
            FirstPersonCameraRig cameraRig = weaponController.CameraRig;
            Require(
                cameraRig != null && cameraRig.WorldCamera != null,
                "Player WorldCamera is missing.");

            SerializedObject gallerySerialized = new SerializedObject(gallery);
            SetObject(gallerySerialized, "selectionSafetyCollider", safetyCollider);
            gallerySerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gallery);

            TMP_FontAsset font =
                ImpactLabStage22PolygonSetup.EnsureHudFontAssetForStage23();
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0)
            {
                uiLayer = 0;
            }

            GameObject hudObject = new GameObject(
                HudRootName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(GameplayHudPresenter));
            hudObject.layer = uiLayer;
            hudObject.transform.SetParent(galleryZone, false);
            RectTransform hudRect = (RectTransform)hudObject.transform;
            SetFullStretch(hudRect);

            Canvas canvas = hudObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cameraRig.WorldCamera;
            canvas.planeDistance = 0.5f;
            // This is a root ScreenSpace canvas. Unity owns overrideSorting for root canvases;
            // sortingOrder remains authoritative and is validated against the scope canvas.
            canvas.overrideSorting = false;
            canvas.sortingOrder = HudSortingOrder;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = hudObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            GraphicRaycaster raycaster = hudObject.GetComponent<GraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            HudReferences references = BuildHud(hudRect, font, uiLayer);
            GameplayHudPresenter presenter =
                hudObject.GetComponent<GameplayHudPresenter>();
            ConfigurePresenter(
                presenter,
                router,
                gallery,
                inventory,
                weaponController,
                canvas,
                cameraRig.WorldCamera,
                references);
            EditorUtility.SetDirty(canvas);
            EditorUtility.SetDirty(scaler);
            EditorUtility.SetDirty(raycaster);
            EditorUtility.SetDirty(presenter);
        }

        public static string ValidateLoadedScene(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded, "Polygon17 scene is not loaded.");
            GameObject production = FindSceneRoot(scene, ProductionRootName);
            Require(production != null, "Stage 22 production root is missing.");
            Transform galleryZone = production.transform.Find(TargetGalleryZoneName);
            Require(galleryZone != null, "Target Gallery zone is missing.");
            Transform hudTransform = galleryZone.Find(HudRootName);
            Require(hudTransform != null, "Stage 23 HUD root is missing.");
            Require(
                hudTransform.parent == galleryZone,
                "Stage 23 HUD must be a direct child of Target Gallery.");

            GameplayHudPresenter presenter =
                hudTransform.GetComponent<GameplayHudPresenter>();
            Canvas canvas = hudTransform.GetComponent<Canvas>();
            CanvasScaler scaler = hudTransform.GetComponent<CanvasScaler>();
            GraphicRaycaster raycaster =
                hudTransform.GetComponent<GraphicRaycaster>();
            Require(
                presenter != null && canvas != null && scaler != null && raycaster != null,
                "Stage 23 HUD uGUI infrastructure is incomplete.");
            Require(
                canvas.renderMode == RenderMode.ScreenSpaceCamera &&
                canvas.worldCamera != null &&
                canvas.sortingOrder == HudSortingOrder,
                "HUD must be a WorldCamera-bound ScreenSpaceCamera canvas at sorting order 250.");
            Require(
                (canvas.worldCamera.cullingMask &
                 (1 << hudTransform.gameObject.layer)) != 0,
                "WorldCamera culling mask excludes the HUD layer.");
            Require(
                scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                Approximately(scaler.referenceResolution, new Vector2(1920f, 1080f)) &&
                scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight &&
                Mathf.Approximately(scaler.matchWidthOrHeight, 0.5f),
                "HUD CanvasScaler contract is not 1920x1080 / match 0.5.");
            Require(
                presenter.HudCanvas == canvas &&
                presenter.WorldCamera == canvas.worldCamera &&
                presenter.InputRouter != null &&
                presenter.TargetGallery != null &&
                presenter.WeaponInventory != null &&
                presenter.WeaponController != null,
                "HUD authoritative controller references are incomplete.");
            Require(
                presenter.TargetGallery.SelectionSafetyCollider is CharacterController,
                "Gallery selection safety must use the player's CharacterController collider.");
            Require(
                presenter.TargetButtons != null &&
                presenter.TargetButtons.Length == GameplayHudPresenter.RequiredTargetButtonCount &&
                presenter.WeaponButtons != null &&
                presenter.WeaponButtons.Length == GameplayHudPresenter.RequiredWeaponButtonCount,
                "HUD requires five target and four weapon buttons.");

            var buttons = new List<Button>();
            hudTransform.GetComponentsInChildren(true, buttons);
            Require(buttons.Count == 16, "Stage 23 HUD must contain exactly 16 buttons.");
            for (int index = 0; index < buttons.Count; index++)
            {
                Require(
                    buttons[index].onClick.GetPersistentEventCount() == 0,
                    "HUD buttons may not contain persistent state-changing callbacks: " +
                    buttons[index].name);
            }

            TMP_FontAsset font = LoadRequired<TMP_FontAsset>(FontAssetPath);
            var labels = new List<TMP_Text>();
            hudTransform.GetComponentsInChildren(true, labels);
            Require(labels.Count >= 26, "Stage 23 HUD readout labels are incomplete.");
            for (int index = 0; index < labels.Count; index++)
            {
                Require(
                    labels[index].font == font,
                    "HUD label does not use the static licensed Rajdhani font: " +
                    labels[index].name);
                string labelText = labels[index].text;
                for (int characterIndex = 0;
                     characterIndex < labelText.Length;
                     characterIndex++)
                {
                    char character = labelText[characterIndex];
                    if (character == '\n' || character == '\r' || character == '\t')
                    {
                        continue;
                    }

                    Require(
                        font.HasCharacter(
                            character,
                            searchFallbacks: false,
                            tryAddCharacter: false),
                        "Rajdhani is missing HUD glyph '" + character +
                        "' used by " + labels[index].name + ".");
                }
            }

            EventSystem[] eventSystems = FindComponentsInScene<EventSystem>(scene);
            InputSystemUIInputModule[] modules =
                FindComponentsInScene<InputSystemUIInputModule>(scene);
            Require(
                eventSystems.Length == 0 && modules.Length == 0,
                "Polygon17 must rely on the persistent Bootstrap InputSystemUIInputModule without duplicating an EventSystem.");

            WeaponScopeOverlay scope = FindExactlyOne<WeaponScopeOverlay>(scene);
            Canvas scopeCanvas = scope.GetComponentInParent<Canvas>();
            Require(
                scopeCanvas != null &&
                scopeCanvas.sortingOrder >= ScopeSortingOrder &&
                canvas.sortingOrder < scopeCanvas.sortingOrder,
                "HUD must render below the sniper scope canvas.");

            return BuildSemanticSignature(hudTransform, presenter, scaler);
        }

        private static string BuildValidateAndSavePass()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ConfigureLoadedScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Polygon17 scene could not be saved.");
            AssetDatabase.SaveAssets();
            return ValidateLoadedScene(scene);
        }

        private static HudReferences BuildHud(
            RectTransform canvasRoot,
            TMP_FontAsset font,
            int uiLayer)
        {
            var references = new HudReferences();

            RectTransform telemetry = CreatePanel(
                "Telemetry Header",
                canvasRoot,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -24f),
                new Vector2(760f, 104f),
                PanelColor,
                uiLayer);
            CreateLabel(
                "Lab Title",
                telemetry,
                "IMPACT LAB // POLYGON 17",
                font,
                28f,
                TextAlignmentOptions.Center,
                new Vector2(0f, -12f),
                new Vector2(720f, 34f),
                TextColor,
                uiLayer);
            references.SimulationMode = CreateLabel(
                "Simulation Mode",
                telemetry,
                "SIMULATION // LIVE RECORDING",
                font,
                18f,
                TextAlignmentOptions.Left,
                new Vector2(-232f, -60f),
                new Vector2(255f, 28f),
                SelectedColor,
                uiLayer);
            references.ProjectileCount = CreateLabel(
                "Projectile Count",
                telemetry,
                "PROJECTILES // 0",
                font,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0f, -60f),
                new Vector2(200f, 28f),
                TextColor,
                uiLayer);
            references.InputFocus = CreateLabel(
                "Input Focus",
                telemetry,
                "INPUT // GAME // TAB HUD",
                font,
                18f,
                TextAlignmentOptions.Right,
                new Vector2(232f, -60f),
                new Vector2(255f, 28f),
                MutedTextColor,
                uiLayer);

            RectTransform targetPanel = CreatePanel(
                "Target Control Panel",
                canvasRoot,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -24f),
                new Vector2(510f, 618f),
                PanelColor,
                uiLayer);
            CreateLabel(
                "Target Panel Title",
                targetPanel,
                "TARGET GALLERY // Q / E",
                font,
                24f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -18f),
                new Vector2(462f, 34f),
                SelectedColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.TargetName = CreateLabel(
                "Target Name",
                targetPanel,
                "TARGET 01 // WOODEN GATE",
                font,
                21f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -64f),
                new Vector2(462f, 30f),
                TextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.TargetProfile = CreateLabel(
                "Target Material Profile",
                targetPanel,
                "PROFILE // WOOD",
                font,
                18f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -100f),
                new Vector2(462f, 27f),
                MutedTextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.TargetVertices = CreateLabel(
                "Target Vertex Statistics",
                targetPanel,
                "VERTICES // 0 / 0 // 0.0%",
                font,
                18f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -132f),
                new Vector2(462f, 27f),
                TextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.TargetCollider = CreateLabel(
                "Target Collider Policy",
                targetPanel,
                "COLLIDER // FIXED",
                font,
                18f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -164f),
                new Vector2(462f, 27f),
                MutedTextColor,
                uiLayer,
                new Vector2(0f, 1f));

            references.TargetButtons = new Button[5];
            for (int index = 0; index < references.TargetButtons.Length; index++)
            {
                references.TargetButtons[index] = CreateButton(
                    "Select Target " + (index + 1),
                    targetPanel,
                    "T" + (index + 1).ToString("00", CultureInfo.InvariantCulture),
                    font,
                    new Vector2(63f + index * 96f, -224f),
                    new Vector2(82f, 42f),
                    index == 0 ? SelectedColor : IdleButtonColor,
                    uiLayer,
                    new Vector2(0f, 1f));
            }

            references.PreviousTarget = CreateButton(
                "Previous Target",
                targetPanel,
                "PREVIOUS [Q]",
                font,
                new Vector2(132f, -284f),
                new Vector2(216f, 44f),
                IdleButtonColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.NextTarget = CreateButton(
                "Next Target",
                targetPanel,
                "NEXT [E]",
                font,
                new Vector2(378f, -284f),
                new Vector2(216f, 44f),
                IdleButtonColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.RestoreCurrent = CreateButton(
                "Restore Current Target",
                targetPanel,
                "RESTORE TARGET [F]",
                font,
                new Vector2(132f, -346f),
                new Vector2(216f, 46f),
                WarningColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.RestoreAll = CreateButton(
                "Restore All Targets",
                targetPanel,
                "RESTORE ALL [SHIFT+F]",
                font,
                new Vector2(378f, -346f),
                new Vector2(216f, 46f),
                WarningColor,
                uiLayer,
                new Vector2(0f, 1f));
            CreateLabel(
                "Restore Mode Title",
                targetPanel,
                "RESTORE PRESENTATION",
                font,
                17f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -390f),
                new Vector2(462f, 24f),
                MutedTextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.ImmediateMode = CreateButton(
                "Immediate Restore Mode",
                targetPanel,
                "IMMEDIATE",
                font,
                new Vector2(132f, -438f),
                new Vector2(216f, 42f),
                SelectedColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.SmoothMode = CreateButton(
                "Smooth Restore Mode",
                targetPanel,
                "SMOOTH",
                font,
                new Vector2(378f, -438f),
                new Vector2(216f, 42f),
                IdleButtonColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.RestoreStatus = CreateLabel(
                "Restore Status",
                targetPanel,
                "RESTORE // READY",
                font,
                19f,
                TextAlignmentOptions.Left,
                new Vector2(24f, -490f),
                new Vector2(462f, 82f),
                TextColor,
                uiLayer,
                new Vector2(0f, 1f));

            RectTransform weaponPanel = CreatePanel(
                "Weapon Control Panel",
                canvasRoot,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -24f),
                new Vector2(444f, 544f),
                PanelColor,
                uiLayer);
            CreateLabel(
                "Weapon Panel Title",
                weaponPanel,
                "WEAPON SYSTEM // 1-4 / WHEEL",
                font,
                23f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -18f),
                new Vector2(400f, 34f),
                SelectedColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.WeaponButtons = new Button[4];
            string[] weaponNames =
            {
                "1  PISTOL",
                "2  SHOTGUN",
                "3  SNIPER",
                "4  GRENADE LAUNCHER"
            };
            for (int index = 0; index < references.WeaponButtons.Length; index++)
            {
                references.WeaponButtons[index] = CreateButton(
                    "Select " + weaponNames[index],
                    weaponPanel,
                    weaponNames[index],
                    font,
                    new Vector2(222f, -82f - index * 52f),
                    new Vector2(400f, 42f),
                    index == 0 ? SelectedColor : IdleButtonColor,
                    uiLayer,
                    new Vector2(0f, 1f));
            }

            references.WeaponName = CreateLabel(
                "Weapon Name",
                weaponPanel,
                "WEAPON // PISTOL",
                font,
                21f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -304f),
                new Vector2(400f, 29f),
                TextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.Ammunition = CreateLabel(
                "Ammunition",
                weaponPanel,
                "AMMO // 12 / 12   RESERVE // 72",
                font,
                19f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -342f),
                new Vector2(400f, 28f),
                TextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.WeaponState = CreateLabel(
                "Weapon State",
                weaponPanel,
                "STATE // READY",
                font,
                19f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -378f),
                new Vector2(400f, 28f),
                MutedTextColor,
                uiLayer,
                new Vector2(0f, 1f));
            references.AimState = CreateLabel(
                "Aim State",
                weaponPanel,
                "AIM // HIP",
                font,
                19f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -414f),
                new Vector2(400f, 28f),
                MutedTextColor,
                uiLayer,
                new Vector2(0f, 1f));
            CreateLabel(
                "Scope Hint",
                weaponPanel,
                "SCOPE OVERRIDES CROSSHAIR",
                font,
                16f,
                TextAlignmentOptions.Left,
                new Vector2(22f, -462f),
                new Vector2(400f, 24f),
                WarningColor,
                uiLayer,
                new Vector2(0f, 1f));

            RectTransform crosshair = CreateRect(
                "Crosshair",
                canvasRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(64f, 64f),
                uiLayer);
            references.CrosshairTransform = crosshair;
            references.CrosshairGroup = crosshair.gameObject.AddComponent<CanvasGroup>();
            references.CrosshairGroup.alpha = 1f;
            references.CrosshairGroup.blocksRaycasts = false;
            references.CrosshairGroup.interactable = false;
            CreateCrosshairLine("Crosshair Left", crosshair, new Vector2(-17f, 0f), new Vector2(14f, 2f), uiLayer);
            CreateCrosshairLine("Crosshair Right", crosshair, new Vector2(17f, 0f), new Vector2(14f, 2f), uiLayer);
            CreateCrosshairLine("Crosshair Top", crosshair, new Vector2(0f, 17f), new Vector2(2f, 14f), uiLayer);
            CreateCrosshairLine("Crosshair Bottom", crosshair, new Vector2(0f, -17f), new Vector2(2f, 14f), uiLayer);
            CreateCrosshairLine("Crosshair Dot", crosshair, Vector2.zero, new Vector2(3f, 3f), uiLayer);

            RectTransform pointer = CreatePanel(
                "Selected Target Pointer",
                canvasRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f),
                new Vector2(126f, 32f),
                new Color(0.02f, 0.07f, 0.09f, 0.84f),
                uiLayer);
            references.TargetPointer = pointer;
            references.TargetPointerGroup = pointer.gameObject.AddComponent<CanvasGroup>();
            references.TargetPointerGroup.alpha = 1f;
            references.TargetPointerGroup.blocksRaycasts = false;
            references.TargetPointerGroup.interactable = false;
            CreateLabel(
                "Target Pointer Label",
                pointer,
                "[ SELECTED ]",
                font,
                16f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(118f, 28f),
                SelectedColor,
                uiLayer);

            references.ControlsLegend = CreatePanel(
                "Controls Legend",
                canvasRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(1260f, 78f),
                PanelSecondaryColor,
                uiLayer).gameObject;
            CreateLabel(
                "Controls Legend Text",
                references.ControlsLegend.transform as RectTransform,
                "WASD MOVE | MOUSE LOOK | LMB FIRE | RMB AIM | R RELOAD | 1-4/WHEEL WEAPON | Q/E TARGET | F/SHIFT+F RESET | P PAUSE | TAB UI",
                font,
                16f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(1212f, 62f),
                TextColor,
                uiLayer);
            references.ControlsLegendToggle = CreateButton(
                "Controls Legend Toggle",
                canvasRoot,
                "HIDE CONTROLS",
                font,
                new Vector2(-24f, 24f),
                new Vector2(186f, 42f),
                IdleButtonColor,
                uiLayer,
                new Vector2(1f, 0f));
            RectTransform toggleRect =
                references.ControlsLegendToggle.transform as RectTransform;
            toggleRect.pivot = new Vector2(1f, 0f);
            references.ControlsLegendToggleLabel =
                references.ControlsLegendToggle.GetComponentInChildren<TMP_Text>(true);

            return references;
        }

        private static void ConfigurePresenter(
            GameplayHudPresenter presenter,
            PlayerInputRouter router,
            Polygon17TargetGalleryController gallery,
            WeaponInventory inventory,
            WeaponController weaponController,
            Canvas canvas,
            Camera worldCamera,
            HudReferences references)
        {
            var serialized = new SerializedObject(presenter);
            SetObject(serialized, "inputRouter", router);
            SetObject(serialized, "targetGallery", gallery);
            SetObject(serialized, "weaponInventory", inventory);
            SetObject(serialized, "weaponController", weaponController);
            SetObject(serialized, "previousTargetButton", references.PreviousTarget);
            SetObject(serialized, "nextTargetButton", references.NextTarget);
            SetObjectArray(serialized, "targetButtons", references.TargetButtons);
            SetObject(serialized, "restoreCurrentButton", references.RestoreCurrent);
            SetObject(serialized, "restoreAllButton", references.RestoreAll);
            SetObject(serialized, "immediateRestoreModeButton", references.ImmediateMode);
            SetObject(serialized, "smoothRestoreModeButton", references.SmoothMode);
            SetObjectArray(serialized, "weaponButtons", references.WeaponButtons);
            SetObject(serialized, "targetNameLabel", references.TargetName);
            SetObject(serialized, "targetProfileLabel", references.TargetProfile);
            SetObject(serialized, "targetVerticesLabel", references.TargetVertices);
            SetObject(serialized, "targetColliderLabel", references.TargetCollider);
            SetObject(serialized, "restoreStatusLabel", references.RestoreStatus);
            SetObject(serialized, "weaponNameLabel", references.WeaponName);
            SetObject(serialized, "ammunitionLabel", references.Ammunition);
            SetObject(serialized, "weaponStateLabel", references.WeaponState);
            SetObject(serialized, "aimStateLabel", references.AimState);
            SetObject(serialized, "simulationModeLabel", references.SimulationMode);
            SetObject(serialized, "projectileCountLabel", references.ProjectileCount);
            SetObject(serialized, "inputFocusLabel", references.InputFocus);
            SetObject(serialized, "crosshairCanvasGroup", references.CrosshairGroup);
            SetObject(serialized, "crosshairTransform", references.CrosshairTransform);
            SetObject(serialized, "targetPointer", references.TargetPointer);
            SetObject(serialized, "targetPointerCanvasGroup", references.TargetPointerGroup);
            SetObject(serialized, "hudCanvas", canvas);
            SetObject(serialized, "worldCamera", worldCamera);
            SetObject(serialized, "controlsLegend", references.ControlsLegend);
            SetObject(serialized, "controlsLegendToggleButton", references.ControlsLegendToggle);
            SetObject(serialized, "controlsLegendToggleLabel", references.ControlsLegendToggleLabel);
            SetColor(serialized, "selectedButtonColor", SelectedColor);
            SetColor(serialized, "idleButtonColor", IdleButtonColor);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color,
            int layer)
        {
            RectTransform rect = CreateRect(
                name,
                parent,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                size,
                layer);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text CreateLabel(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float fontSize,
            TextAlignmentOptions alignment,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color,
            int layer,
            Vector2? anchor = null)
        {
            Vector2 resolvedAnchor = anchor ?? new Vector2(0.5f, 0.5f);
            RectTransform rect = CreateRect(
                name,
                parent,
                resolvedAnchor,
                resolvedAnchor,
                resolvedAnchor,
                anchoredPosition,
                size,
                layer);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.text = text;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            string labelText,
            TMP_FontAsset font,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color,
            int layer,
            Vector2? anchor = null)
        {
            Vector2 resolvedAnchor = anchor ?? new Vector2(0.5f, 0.5f);
            RectTransform rect = CreateRect(
                name,
                parent,
                resolvedAnchor,
                resolvedAnchor,
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                size,
                layer);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.68f, 0.78f, 0.82f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            button.navigation = navigation;
            CreateLabel(
                "Label",
                rect,
                labelText,
                font,
                17f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                size - new Vector2(10f, 6f),
                TextColor,
                layer);
            return button;
        }

        private static void CreateCrosshairLine(
            string name,
            RectTransform parent,
            Vector2 anchoredPosition,
            Vector2 size,
            int layer)
        {
            RectTransform line = CreateRect(
                name,
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                size,
                layer);
            Image image = line.gameObject.AddComponent<Image>();
            image.color = SelectedColor;
            image.raycastTarget = false;
        }

        private static RectTransform CreateRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            int layer)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.layer = layer;
            RectTransform rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            return rect;
        }

        private static void SetFullStretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void CaptureVisualAudit()
        {
            GuardPaths();
            string outputFolder = ResolveVisualOutputFolder();
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                ValidateLoadedScene(scene);
                GameplayHudPresenter presenter = FindExactlyOne<GameplayHudPresenter>(scene);
                CanvasScaler scaler = presenter.GetComponent<CanvasScaler>();
                Require(
                    scaler != null &&
                    scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                    Approximately(scaler.referenceResolution, new Vector2(1920f, 1080f)) &&
                    Mathf.Approximately(scaler.matchWidthOrHeight, 0.5f),
                    "HUD scaler changed before visual capture.");
                Camera camera = presenter.WorldCamera;
                Require(
                    camera != null &&
                    presenter.HudCanvas.renderMode == RenderMode.ScreenSpaceCamera &&
                    presenter.HudCanvas.worldCamera == camera,
                    "Visual audit requires the scene WorldCamera and its ScreenSpaceCamera HUD.");

                CaptureResolution(camera, outputFolder, 1920, 1080);
                CaptureResolution(camera, outputFolder, 1600, 900);
                CaptureResolution(camera, outputFolder, 1280, 720);
                Debug.Log(
                    "[ImpactLab] Stage 23 HUD visual audit rendered 1920x1080, 1600x900 and 1280x720 to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void CaptureResolution(
            Camera camera,
            string outputFolder,
            int width,
            int height)
        {
            string outputPath = outputFolder + "/polygon17_hud_" +
                                width.ToString(CultureInfo.InvariantCulture) + "x" +
                                height.ToString(CultureInfo.InvariantCulture) + ".png";
            ImpactLabPathGuard.EnsureParentDirectory(outputPath);
            string absolute = ImpactLabPathGuard.ResolveProjectRelativePath(outputPath);
            var renderTexture = new RenderTexture(
                width,
                height,
                24,
                RenderTextureFormat.ARGB32)
            {
                name = "Stage23_HUD_" + width + "x" + height,
                antiAliasing = 1
            };
            var texture = new Texture2D(
                width,
                height,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            try
            {
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                texture.Apply(false, false);
                File.WriteAllBytes(absolute, texture.EncodeToPNG());
                Require(File.Exists(absolute), "HUD capture was not saved: " + absolute);
                byte[] png = File.ReadAllBytes(absolute);
                Require(png.Length > 1024, "HUD capture is unexpectedly empty: " + absolute);
                var validationTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try
                {
                    Require(
                        validationTexture.LoadImage(png, markNonReadable: false) &&
                        validationTexture.width == width &&
                        validationTexture.height == height,
                        "HUD capture dimensions are invalid: " + absolute);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(validationTexture);
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                renderTexture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }
        }

        private static string ResolveVisualOutputFolder()
        {
            string candidate = DefaultVisualOutputFolder;
            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0; index < arguments.Length - 1; index++)
            {
                if (string.Equals(
                        arguments[index],
                        VisualOutputArgument,
                        StringComparison.Ordinal))
                {
                    candidate = arguments[index + 1];
                    break;
                }
            }

            Require(
                !string.IsNullOrWhiteSpace(candidate),
                "Stage 23 visual output is empty.");
            string projectRoot = ImpactLabPathGuard.ProjectRoot;
            string absolute = Path.IsPathRooted(candidate)
                ? Path.GetFullPath(candidate)
                : ImpactLabPathGuard.ResolveProjectRelativePath(candidate);
            string requiredRoot =
                ImpactLabPathGuard.ResolveProjectRelativePath(DefaultVisualOutputFolder);
            Require(
                string.Equals(absolute, requiredRoot, StringComparison.OrdinalIgnoreCase) ||
                absolute.StartsWith(
                    requiredRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase),
                "Stage 23 visual output must stay under work/stage23/visual.");
            string relative = Path.GetRelativePath(projectRoot, absolute);
            Require(
                !Path.IsPathRooted(relative) &&
                !relative.StartsWith("..", StringComparison.Ordinal),
                "Stage 23 visual output escaped the project root.");
            return relative.Replace('\\', '/').TrimEnd('/');
        }

        private static void ValidateBootstrapInputModule()
        {
            Scene bootstrap = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Additive);
            try
            {
                EventSystem[] eventSystems = FindComponentsInScene<EventSystem>(bootstrap);
                InputSystemUIInputModule[] modules =
                    FindComponentsInScene<InputSystemUIInputModule>(bootstrap);
                Require(
                    eventSystems.Length == 1 && modules.Length == 1 &&
                    modules[0].gameObject == eventSystems[0].gameObject &&
                    eventSystems[0].isActiveAndEnabled &&
                    modules[0].isActiveAndEnabled &&
                    modules[0].actionsAsset != null,
                    "Bootstrap must retain one enabled EventSystem with InputSystemUIInputModule and actions asset.");
            }
            finally
            {
                EditorSceneManager.CloseScene(bootstrap, removeScene: true);
            }
        }

        private static string BuildSemanticSignature(
            Transform hudRoot,
            GameplayHudPresenter presenter,
            CanvasScaler scaler)
        {
            var builder = new StringBuilder(8192);
            builder.Append("STAGE23:")
                .Append(presenter.TargetButtons.Length)
                .Append('/')
                .Append(presenter.WeaponButtons.Length)
                .Append('/')
                .Append((int)presenter.HudCanvas.renderMode)
                .Append('/')
                .Append(presenter.HudCanvas.sortingOrder)
                .Append('/')
                .Append(scaler.referenceResolution.x.ToString("R", CultureInfo.InvariantCulture))
                .Append('x')
                .Append(scaler.referenceResolution.y.ToString("R", CultureInfo.InvariantCulture))
                .Append('/')
                .Append(scaler.matchWidthOrHeight.ToString("R", CultureInfo.InvariantCulture));
            AppendTransformTree(builder, hudRoot);
            return builder.ToString();
        }

        private static void AppendTransformTree(StringBuilder builder, Transform root)
        {
            RectTransform rect = root as RectTransform;
            builder.Append('|').Append(root.name)
                .Append('/').Append(root.gameObject.activeSelf ? '1' : '0')
                .Append('/').Append(root.GetComponents<Component>().Length);
            if (rect != null)
            {
                builder.Append('@')
                    .Append(rect.anchoredPosition.x.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(rect.anchoredPosition.y.ToString("R", CultureInfo.InvariantCulture))
                    .Append(':')
                    .Append(rect.sizeDelta.x.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(rect.sizeDelta.y.ToString("R", CultureInfo.InvariantCulture));
            }

            TMP_Text label = root.GetComponent<TMP_Text>();
            if (label != null)
            {
                builder.Append('#').Append(label.text);
            }

            for (int index = 0; index < root.childCount; index++)
            {
                AppendTransformTree(builder, root.GetChild(index));
            }
        }

        private static void GuardPaths()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            string[] paths =
            {
                ScenePath,
                BootstrapScenePath,
                FontAssetPath,
                DefaultVisualOutputFolder
            };
            for (int index = 0; index < paths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(paths[index]);
            }
        }

        private static GameObject FindSceneRoot(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                if (roots[index].name == name)
                {
                    return roots[index];
                }
            }
            return null;
        }

        private static T FindExactlyOne<T>(Scene scene)
            where T : Component
        {
            T[] components = FindComponentsInScene<T>(scene);
            Require(
                components.Length == 1,
                "Expected exactly one " + typeof(T).Name + " in " + scene.name +
                ", found " + components.Length + ".");
            return components[0];
        }

        private static T[] FindComponentsInScene<T>(Scene scene)
            where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                result.AddRange(roots[index].GetComponentsInChildren<T>(true));
            }
            return result.ToArray();
        }

        private static T LoadRequired<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset != null, "Required asset is missing: " + path);
            return asset;
        }

        private static void RestoreSceneSetup(SceneSetup[] setup)
        {
            if (setup != null && setup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(
                property != null,
                serialized.targetObject.GetType().Name +
                " is missing serialized property " + propertyName + ".");
            return property;
        }

        private static void SetObject(
            SerializedObject serialized,
            string propertyName,
            UnityEngine.Object value)
        {
            RequireProperty(serialized, propertyName).objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(
            SerializedObject serialized,
            string propertyName,
            T[] values)
            where T : UnityEngine.Object
        {
            SerializedProperty property = RequireProperty(serialized, propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }
        }

        private static void SetColor(
            SerializedObject serialized,
            string propertyName,
            Color value)
        {
            RequireProperty(serialized, propertyName).colorValue = value;
        }

        private static bool Approximately(Vector2 left, Vector2 right)
        {
            return Mathf.Approximately(left.x, right.x) &&
                   Mathf.Approximately(left.y, right.y);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private sealed class HudReferences
        {
            internal Button PreviousTarget;
            internal Button NextTarget;
            internal Button[] TargetButtons;
            internal Button RestoreCurrent;
            internal Button RestoreAll;
            internal Button ImmediateMode;
            internal Button SmoothMode;
            internal Button[] WeaponButtons;
            internal TMP_Text TargetName;
            internal TMP_Text TargetProfile;
            internal TMP_Text TargetVertices;
            internal TMP_Text TargetCollider;
            internal TMP_Text RestoreStatus;
            internal TMP_Text WeaponName;
            internal TMP_Text Ammunition;
            internal TMP_Text WeaponState;
            internal TMP_Text AimState;
            internal TMP_Text SimulationMode;
            internal TMP_Text ProjectileCount;
            internal TMP_Text InputFocus;
            internal CanvasGroup CrosshairGroup;
            internal RectTransform CrosshairTransform;
            internal RectTransform TargetPointer;
            internal CanvasGroup TargetPointerGroup;
            internal GameObject ControlsLegend;
            internal Button ControlsLegendToggle;
            internal TMP_Text ControlsLegendToggleLabel;
        }
    }
}
