using System;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImpactLab.Editor
{
    public static class ImpactLabProjectSetup
    {
        private const string InputActionsAssetPath = "Assets/InputSystem_Actions.inputactions";
        private const string TmpSettingsAssetPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string EditorBuildSettingsPath = "ProjectSettings/EditorBuildSettings.asset";

        private static readonly SceneDefinition[] ManagedScenes =
        {
            new SceneDefinition(ImpactLabProjectPaths.BootstrapScene, ImpactLabSceneKind.Bootstrap),
            new SceneDefinition(ImpactLabProjectPaths.Polygon17Scene, ImpactLabSceneKind.Polygon17),
            new SceneDefinition(ImpactLabProjectPaths.PerformanceLabScene, ImpactLabSceneKind.PerformanceLab)
        };

        [MenuItem("Tools/Impact Lab/Setup Project", priority = 100)]
        private static void SetupFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EnsureProjectStructure(useUndo: true);
                ValidateProject();
                Debug.Log("[ImpactLab] Project scaffold created and validated.");
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        [MenuItem("Tools/Impact Lab/Open Bootstrap Scene", priority = 101)]
        public static void OpenBootstrapScene()
        {
            TryOpenBootstrapScene();
        }

        private static bool TryOpenBootstrapScene()
        {
            if (!Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            ImpactLabPathGuard.ResolveProjectRelativePath(ImpactLabProjectPaths.BootstrapScene);
            EditorSceneManager.OpenScene(ImpactLabProjectPaths.BootstrapScene, OpenSceneMode.Single);
            return true;
        }

        [MenuItem("Tools/Impact Lab/Run Bootstrap Self-Check", priority = 102)]
        public static void RunBootstrapSelfCheck()
        {
            if (!TryOpenBootstrapScene())
            {
                return;
            }

            EditorApplication.delayCall += EnterPlayMode;
        }

        private static void EnterPlayMode()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = true;
            }
        }

        public static void RunBatch()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EnsureProjectStructure(useUndo: false);
                EnsureProjectStructure(useUndo: false);
                ValidateProject();
                Debug.Log("[ImpactLab] Batch scaffold setup passed two idempotent runs and validation.");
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
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static void EnsureProjectStructureForTests()
        {
            EnsureProjectStructure(useUndo: false);
        }

        public static void ValidateProjectForTests()
        {
            ValidateProject();
        }

        public static bool OpenAndSaveSceneForTests(string scenePath)
        {
            if (!IsManagedScenePath(scenePath))
            {
                throw new ArgumentException($"Not a managed Impact Lab scene: {scenePath}", nameof(scenePath));
            }

            ImpactLabPathGuard.ResolveProjectRelativePath(scenePath);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return SaveSceneChecked(scene, scenePath);
        }

        private static void EnsureProjectStructure(bool useUndo)
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            EnsureTextMeshProResources();

            for (int i = 0; i < ManagedScenes.Length; i++)
            {
                SetupScene(ManagedScenes[i], useUndo);
            }

            ConfigureBuildSettings();
        }

        private static void EnsureTextMeshProResources()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(TmpSettingsAssetPath);
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsAssetPath) == null)
            {
                throw new InvalidOperationException(
                    "TMP Essential Resources are missing. Import the official package before running setup.");
            }
        }

        private static void SetupScene(SceneDefinition definition, bool useUndo)
        {
            ImpactLabPathGuard.EnsureParentDirectory(definition.Path);
            string absolutePath = ImpactLabPathGuard.ResolveProjectRelativePath(definition.Path);
            Scene scene = File.Exists(absolutePath)
                ? EditorSceneManager.OpenScene(definition.Path, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SceneIdentity identity = EnsureSceneIdentity(scene, definition.Kind, useUndo);
            if (definition.Kind == ImpactLabSceneKind.Bootstrap)
            {
                EnsureBootstrapInfrastructure(scene, identity, useUndo);
            }
            else
            {
                EnsureSceneCamera(scene, identity.transform, useUndo);
                if (definition.Kind == ImpactLabSceneKind.PerformanceLab)
                {
                    SimulationClockStatusView clockStatusView =
                        EnsureUniqueSceneComponent<SimulationClockStatusView>(
                        scene,
                        identity.gameObject,
                        useUndo);
                    RecordObjectIfNeeded(
                        clockStatusView,
                        useUndo,
                        "Enable PerformanceLab Clock Status");
                    clockStatusView.enabled = true;
                    EditorUtility.SetDirty(clockStatusView);

                    RecordObjectIfNeeded(
                        identity.gameObject,
                        useUndo,
                        "Activate PerformanceLab Managed Root");
                    identity.gameObject.SetActive(true);
                    EditorUtility.SetDirty(identity.gameObject);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!SaveSceneChecked(scene, definition.Path))
            {
                throw new InvalidOperationException($"Unity could not save scene: {definition.Path}");
            }
        }

        private static SceneIdentity EnsureSceneIdentity(
            Scene scene,
            ImpactLabSceneKind expectedKind,
            bool useUndo)
        {
            List<SceneIdentity> identities = GetComponentsInScene<SceneIdentity>(scene);
            if (identities.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Scene '{scene.path}' contains multiple SceneIdentity components. Resolve manually.");
            }

            SceneIdentity identity;
            if (identities.Count == 0)
            {
                GameObject root = CreateSceneObject(
                    scene,
                    $"__ImpactLab_{expectedKind}",
                    parent: null,
                    useUndo,
                    useRectTransform: false);
                identity = AddComponent<SceneIdentity>(root, useUndo);
            }
            else
            {
                identity = identities[0];
                if (identity.transform.parent != null)
                {
                    throw new InvalidOperationException(
                        $"SceneIdentity must be on a root GameObject in scene '{scene.path}'.");
                }
            }

            if (useUndo)
            {
                Undo.RecordObject(identity, "Configure Impact Lab Scene Identity");
            }

            SerializedObject serializedIdentity = new SerializedObject(identity);
            SerializedProperty kindProperty = serializedIdentity.FindProperty("sceneKind");
            if (kindProperty == null)
            {
                throw new MissingFieldException(nameof(SceneIdentity), "sceneKind");
            }

            kindProperty.enumValueIndex = (int)expectedKind;
            serializedIdentity.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(identity);
            EnsureGameObjectActive(identity.gameObject, useUndo, "Activate Impact Lab Managed Root");
            return identity;
        }

        private static void EnsureBootstrapInfrastructure(
            Scene scene,
            SceneIdentity identity,
            bool useUndo)
        {
            ServiceBootstrap bootstrap =
                EnsureUniqueSceneComponent<ServiceBootstrap>(scene, identity.gameObject, useUndo);
            MeshUpdateBatcher meshUpdateBatcher =
                EnsureUniqueSceneComponent<MeshUpdateBatcher>(scene, identity.gameObject, useUndo);
            ProjectilePool projectilePool =
                EnsureUniqueSceneComponent<ProjectilePool>(scene, identity.gameObject, useUndo);
            BootstrapSceneLoader loader =
                EnsureUniqueSceneComponent<BootstrapSceneLoader>(scene, identity.gameObject, useUndo);
            EnsureBehaviourEnabled(bootstrap, useUndo, "Enable Impact Lab Service Bootstrap");
            EnsureBehaviourEnabled(
                meshUpdateBatcher,
                useUndo,
                "Enable Impact Lab Mesh Update Batcher");
            EnsureBehaviourEnabled(
                projectilePool,
                useUndo,
                "Enable Impact Lab Projectile Pool");
            EnsureBehaviourEnabled(loader, useUndo, "Enable Impact Lab Bootstrap Scene Loader");
            SetSerializedBoolean(
                bootstrap,
                "persistAcrossScenes",
                true,
                useUndo,
                "Enable Persistent Impact Lab Services");
            SetSerializedBoolean(
                loader,
                "loadMainSceneOnStart",
                true,
                useUndo,
                "Enable Impact Lab Main Scene Transition");

            BootstrapStatusView statusView = EnsureBootstrapStatusView(scene, identity.transform, useUndo);
            EnsureGameObjectActive(statusView.gameObject, useUndo, "Activate Impact Lab Status UI");
            EnsureBehaviourEnabled(statusView, useUndo, "Enable Impact Lab Status View");
            ConfigureStatusCanvas(statusView, useUndo);
            EnsureEventSystem(scene, identity.transform, useUndo);
        }

        private static void EnsureSceneCamera(Scene scene, Transform parent, bool useUndo)
        {
            List<FirstPersonPlayerController> players =
                GetComponentsInScene<FirstPersonPlayerController>(scene);
            if (players.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Scene '{scene.path}' contains multiple first-person players.");
            }

            if (players.Count == 1)
            {
                FirstPersonPlayerController player = players[0];
                FirstPersonCameraRig rig = player.GetComponent<FirstPersonCameraRig>();
                List<Camera> playerCameras = GetComponentsInScene<Camera>(scene);
                List<AudioListener> playerListeners =
                    GetComponentsInScene<AudioListener>(scene);
                if (!player.transform.IsChildOf(parent) ||
                    rig == null ||
                    playerCameras.Count != 2 ||
                    playerListeners.Count != 1 ||
                    !playerListeners[0].transform.IsChildOf(player.transform))
                {
                    throw new InvalidOperationException(
                        $"Scene '{scene.path}' contains incomplete Stage 15 player camera infrastructure.");
                }

                EnsureGameObjectActive(
                    player.gameObject,
                    useUndo,
                    "Activate Impact Lab First Person Player");
                EnsureBehaviourEnabled(
                    rig.WorldCamera,
                    useUndo,
                    "Enable Impact Lab World Camera");
                EnsureBehaviourEnabled(
                    rig.WeaponCamera,
                    useUndo,
                    "Enable Impact Lab Weapon Camera");
                EnsureBehaviourEnabled(
                    playerListeners[0],
                    useUndo,
                    "Enable Impact Lab Player Audio Listener");
                return;
            }

            List<Camera> cameras = GetComponentsInScene<Camera>(scene);
            if (cameras.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Scene '{scene.path}' contains multiple Camera components. Resolve manually.");
            }

            Camera sceneCamera;
            if (cameras.Count == 0)
            {
                GameObject cameraObject = CreateSceneObject(
                    scene,
                    "Camera Infrastructure",
                    parent,
                    useUndo,
                    useRectTransform: false);
                sceneCamera = AddComponent<Camera>(cameraObject, useUndo);
                cameraObject.transform.localPosition = new Vector3(0f, 1.6f, -5f);
                cameraObject.transform.localRotation = Quaternion.identity;
            }
            else
            {
                sceneCamera = cameras[0];
            }

            RecordObjectIfNeeded(sceneCamera, useUndo, "Configure Impact Lab Scene Camera");
            EnsureGameObjectActive(
                sceneCamera.gameObject,
                useUndo,
                "Activate Impact Lab Camera Infrastructure");
            EnsureBehaviourEnabled(sceneCamera, useUndo, "Enable Impact Lab Scene Camera");
            sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            sceneCamera.backgroundColor = new Color(0.012f, 0.018f, 0.024f, 1f);
            sceneCamera.fieldOfView = 60f;
            sceneCamera.nearClipPlane = 0.05f;
            sceneCamera.farClipPlane = 500f;
            sceneCamera.allowHDR = true;

            RecordObjectIfNeeded(sceneCamera.gameObject, useUndo, "Configure Impact Lab Camera Object");
            sceneCamera.gameObject.tag = "MainCamera";
            EditorUtility.SetDirty(sceneCamera.gameObject);
            EditorUtility.SetDirty(sceneCamera);

            AudioListener listener =
                EnsureSingleComponent<AudioListener>(sceneCamera.gameObject, useUndo);
            EnsureBehaviourEnabled(listener, useUndo, "Enable Impact Lab Audio Listener");
        }

        private static BootstrapStatusView EnsureBootstrapStatusView(
            Scene scene,
            Transform parent,
            bool useUndo)
        {
            List<BootstrapStatusView> views = GetComponentsInScene<BootstrapStatusView>(scene);
            if (views.Count > 1)
            {
                throw new InvalidOperationException("Bootstrap scene contains multiple BootstrapStatusView components.");
            }

            if (views.Count == 1)
            {
                return views[0];
            }

            GameObject uiRoot = CreateSceneObject(
                scene,
                "UI Infrastructure",
                parent,
                useUndo,
                useRectTransform: true);
            return AddComponent<BootstrapStatusView>(uiRoot, useUndo);
        }

        private static void ConfigureStatusCanvas(BootstrapStatusView statusView, bool useUndo)
        {
            GameObject uiRoot = statusView.gameObject;
            Canvas canvas = EnsureSingleComponent<Canvas>(uiRoot, useUndo);
            CanvasScaler scaler = EnsureSingleComponent<CanvasScaler>(uiRoot, useUndo);
            GraphicRaycaster raycaster = EnsureSingleComponent<GraphicRaycaster>(uiRoot, useUndo);
            EnsureGameObjectActive(uiRoot, useUndo, "Activate Impact Lab Status Canvas");
            EnsureBehaviourEnabled(statusView, useUndo, "Enable Impact Lab Status View");
            EnsureBehaviourEnabled(canvas, useUndo, "Enable Impact Lab Status Canvas");
            EnsureBehaviourEnabled(scaler, useUndo, "Enable Impact Lab Canvas Scaler");
            EnsureBehaviourEnabled(raycaster, useUndo, "Enable Impact Lab Graphic Raycaster");

            RecordObjectIfNeeded(canvas, useUndo, "Configure Impact Lab Canvas");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            EditorUtility.SetDirty(canvas);

            RecordObjectIfNeeded(scaler, useUndo, "Configure Impact Lab Canvas Scaler");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            EditorUtility.SetDirty(scaler);

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0)
            {
                RecordObjectIfNeeded(uiRoot, useUndo, "Configure Impact Lab UI Layer");
                uiRoot.layer = uiLayer;
                EditorUtility.SetDirty(uiRoot);
            }

            TextMeshProUGUI label = statusView.StatusLabel as TextMeshProUGUI;
            if (statusView.StatusLabel != null && label == null)
            {
                throw new InvalidOperationException("BootstrapStatusView must reference a TextMeshProUGUI label.");
            }

            if (label == null)
            {
                GameObject labelObject = CreateSceneObject(
                    uiRoot.scene,
                    "System Status",
                    uiRoot.transform,
                    useUndo,
                    useRectTransform: true);
                label = AddComponent<TextMeshProUGUI>(labelObject, useUndo);
            }

            if (!label.transform.IsChildOf(uiRoot.transform))
            {
                throw new InvalidOperationException("Bootstrap status label must remain under UI Infrastructure.");
            }

            EnsureGameObjectActive(label.gameObject, useUndo, "Activate Impact Lab Status Label");
            EnsureBehaviourEnabled(label, useUndo, "Enable Impact Lab Status Label");
            RecordObjectIfNeeded(label, useUndo, "Configure Impact Lab Status Label");
            label.text = "SYSTEM // INITIALIZING";
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = 28f;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.color = new Color(0.75f, 0.85f, 0.9f, 1f);
            EditorUtility.SetDirty(label);

            RectTransform labelRect = label.rectTransform;
            RecordObjectIfNeeded(labelRect, useUndo, "Layout Impact Lab Status Label");
            labelRect.anchorMin = new Vector2(0.5f, 0.5f);
            labelRect.anchorMax = new Vector2(0.5f, 0.5f);
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(640f, 64f);
            EditorUtility.SetDirty(labelRect);

            RecordObjectIfNeeded(statusView, useUndo, "Bind Impact Lab Status Label");
            SerializedObject serializedView = new SerializedObject(statusView);
            SerializedProperty labelProperty = serializedView.FindProperty("statusLabel");
            if (labelProperty == null)
            {
                throw new MissingFieldException(nameof(BootstrapStatusView), "statusLabel");
            }

            labelProperty.objectReferenceValue = label;
            serializedView.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(statusView);
        }

        private static void EnsureEventSystem(Scene scene, Transform parent, bool useUndo)
        {
            List<EventSystem> eventSystems = GetComponentsInScene<EventSystem>(scene);
            if (eventSystems.Count > 1)
            {
                throw new InvalidOperationException("Bootstrap scene contains multiple EventSystem components.");
            }

            EventSystem eventSystem;
            if (eventSystems.Count == 0)
            {
                GameObject eventObject = CreateSceneObject(
                    scene,
                    "Event System",
                    parent,
                    useUndo,
                    useRectTransform: false);
                eventSystem = AddComponent<EventSystem>(eventObject, useUndo);
            }
            else
            {
                eventSystem = eventSystems[0];
            }

            EnsureGameObjectActive(
                eventSystem.gameObject,
                useUndo,
                "Activate Impact Lab Event System");
            EnsureBehaviourEnabled(eventSystem, useUndo, "Enable Impact Lab Event System");
            InputSystemUIInputModule inputModule = EnsureSingleComponent<InputSystemUIInputModule>(
                eventSystem.gameObject,
                useUndo);
            EnsureBehaviourEnabled(inputModule, useUndo, "Enable Impact Lab Input System UI Module");
            ConfigureInputModule(inputModule, useUndo);
        }

        private static void ConfigureInputModule(InputSystemUIInputModule module, bool useUndo)
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(InputActionsAssetPath);
            InputActionAsset actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsAssetPath);
            if (actionsAsset == null)
            {
                throw new FileNotFoundException("Input actions asset is missing.", InputActionsAssetPath);
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(InputActionsAssetPath);
            RecordObjectIfNeeded(module, useUndo, "Configure Impact Lab UI Input");
            module.actionsAsset = actionsAsset;
            module.point = FindActionReference(actionsAsset, subAssets, "UI/Point", required: true);
            module.move = FindActionReference(actionsAsset, subAssets, "UI/Navigate", required: true);
            module.submit = FindActionReference(actionsAsset, subAssets, "UI/Submit", required: true);
            module.cancel = FindActionReference(actionsAsset, subAssets, "UI/Cancel", required: true);
            module.leftClick = FindActionReference(actionsAsset, subAssets, "UI/Click", required: true);
            module.rightClick = FindActionReference(actionsAsset, subAssets, "UI/RightClick", required: true);
            module.middleClick = FindActionReference(actionsAsset, subAssets, "UI/MiddleClick", required: true);
            module.scrollWheel = FindActionReference(actionsAsset, subAssets, "UI/ScrollWheel", required: true);
            module.trackedDevicePosition = FindActionReference(
                actionsAsset,
                subAssets,
                "UI/TrackedDevicePosition",
                required: true);
            module.trackedDeviceOrientation = FindActionReference(
                actionsAsset,
                subAssets,
                "UI/TrackedDeviceOrientation",
                required: true);
            EditorUtility.SetDirty(module);
        }

        private static InputActionReference FindActionReference(
            InputActionAsset asset,
            UnityEngine.Object[] subAssets,
            string actionPath,
            bool required)
        {
            InputAction action = asset.FindAction(actionPath, throwIfNotFound: false);
            if (action == null)
            {
                if (required)
                {
                    throw new InvalidOperationException($"Input action is missing: {actionPath}");
                }

                return null;
            }

            for (int i = 0; i < subAssets.Length; i++)
            {
                InputActionReference reference = subAssets[i] as InputActionReference;
                if (reference != null && reference.action != null && reference.action.id == action.id)
                {
                    return reference;
                }
            }

            throw new InvalidOperationException($"Persistent InputActionReference is missing: {actionPath}");
        }

        private static T EnsureUniqueSceneComponent<T>(Scene scene, GameObject owner, bool useUndo)
            where T : Component
        {
            List<T> components = GetComponentsInScene<T>(scene);
            if (components.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Scene '{scene.path}' contains multiple {typeof(T).Name} components.");
            }

            return components.Count == 1
                ? components[0]
                : AddComponent<T>(owner, useUndo);
        }

        private static T EnsureSingleComponent<T>(GameObject owner, bool useUndo)
            where T : Component
        {
            T[] components = owner.GetComponents<T>();
            if (components.Length > 1)
            {
                throw new InvalidOperationException(
                    $"GameObject '{owner.name}' contains multiple {typeof(T).Name} components.");
            }

            return components.Length == 1
                ? components[0]
                : AddComponent<T>(owner, useUndo);
        }

        private static T AddComponent<T>(GameObject owner, bool useUndo)
            where T : Component
        {
            return useUndo
                ? Undo.AddComponent<T>(owner)
                : owner.AddComponent<T>();
        }

        private static GameObject CreateSceneObject(
            Scene scene,
            string name,
            Transform parent,
            bool useUndo,
            bool useRectTransform)
        {
            GameObject gameObject = useRectTransform
                ? new GameObject(name, typeof(RectTransform))
                : new GameObject(name);
            SceneManager.MoveGameObjectToScene(gameObject, scene);

            if (useUndo)
            {
                Undo.RegisterCreatedObjectUndo(gameObject, $"Create {name}");
            }

            if (parent != null)
            {
                if (useUndo)
                {
                    Undo.SetTransformParent(gameObject.transform, parent, $"Parent {name}");
                }
                else
                {
                    gameObject.transform.SetParent(parent, worldPositionStays: false);
                }
            }

            return gameObject;
        }

        private static List<T> GetComponentsInScene<T>(Scene scene)
            where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex].GetComponentsInChildren<T>(includeInactive: true);
                for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
                {
                    T component = components[componentIndex];
                    if (component.gameObject.scene == scene)
                    {
                        result.Add(component);
                    }
                }
            }

            return result;
        }

        private static void ConfigureBuildSettings()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(EditorBuildSettingsPath);
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            var configured = new List<EditorBuildSettingsScene>(existing.Length + ManagedScenes.Length);

            for (int i = 0; i < ManagedScenes.Length; i++)
            {
                configured.Add(new EditorBuildSettingsScene(ManagedScenes[i].Path, enabled: true));
            }

            for (int i = 0; i < existing.Length; i++)
            {
                if (!IsManagedScenePath(existing[i].path))
                {
                    configured.Add(existing[i]);
                }
            }

            EditorBuildSettings.scenes = configured.ToArray();
        }

        private static void ValidateProject()
        {
            for (int i = 0; i < ManagedScenes.Length; i++)
            {
                SceneDefinition definition = ManagedScenes[i];
                ImpactLabPathGuard.ResolveProjectRelativePath(definition.Path);
                Scene scene = EditorSceneManager.OpenScene(definition.Path, OpenSceneMode.Single);
                ValidateScene(scene, definition);
            }

            ValidateBuildSettings();
        }

        private static void ValidateScene(Scene scene, SceneDefinition definition)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException($"Scene did not open: {definition.Path}");
            }

            List<SceneIdentity> identities = GetComponentsInScene<SceneIdentity>(scene);
            if (identities.Count != 1 || identities[0].SceneKind != definition.Kind)
            {
                throw new InvalidOperationException($"Scene identity validation failed: {definition.Path}");
            }

            Transform managedRoot = identities[0].transform;
            if (managedRoot.parent != null || !managedRoot.gameObject.activeSelf)
            {
                throw new InvalidOperationException(
                    $"Managed scene root must be active and parentless: {definition.Path}");
            }

            List<ServiceBootstrap> bootstraps = GetComponentsInScene<ServiceBootstrap>(scene);
            List<MeshUpdateBatcher> meshUpdateBatchers = GetComponentsInScene<MeshUpdateBatcher>(scene);
            List<ProjectilePool> projectilePools = GetComponentsInScene<ProjectilePool>(scene);
            List<BootstrapSceneLoader> loaders = GetComponentsInScene<BootstrapSceneLoader>(scene);
            List<SimulationClockStatusView> clockStatusViews =
                GetComponentsInScene<SimulationClockStatusView>(scene);
            if (definition.Kind != ImpactLabSceneKind.Bootstrap)
            {
                if (bootstraps.Count != 0 ||
                    meshUpdateBatchers.Count != 0 ||
                    projectilePools.Count != 0 ||
                    loaders.Count != 0)
                {
                    throw new InvalidOperationException(
                        $"Non-bootstrap scene contains bootstrap services: {definition.Path}");
                }

                List<Camera> cameras = GetComponentsInScene<Camera>(scene);
                List<AudioListener> listeners = GetComponentsInScene<AudioListener>(scene);
                List<FirstPersonPlayerController> players =
                    GetComponentsInScene<FirstPersonPlayerController>(scene);
                int expectedCameraCount = players.Count == 1 ? 2 : 1;
                if (players.Count > 1 ||
                    cameras.Count != expectedCameraCount ||
                    listeners.Count != 1)
                {
                    throw new InvalidOperationException(
                        $"Scene camera infrastructure is incomplete: {definition.Path}");
                }

                for (int cameraIndex = 0; cameraIndex < cameras.Count; cameraIndex++)
                {
                    if (!cameras[cameraIndex].transform.IsChildOf(managedRoot))
                    {
                        throw new InvalidOperationException(
                            $"Scene camera infrastructure is outside the managed root: {definition.Path}");
                    }
                }

                if (!listeners[0].transform.IsChildOf(managedRoot))
                {
                    throw new InvalidOperationException(
                        $"Scene audio infrastructure is outside the managed root: {definition.Path}");
                }

                for (int cameraIndex = 0; cameraIndex < cameras.Count; cameraIndex++)
                {
                    if (!cameras[cameraIndex].isActiveAndEnabled)
                    {
                        throw new InvalidOperationException(
                            $"Scene camera infrastructure must be active and enabled: {definition.Path}");
                    }
                }

                if (!listeners[0].isActiveAndEnabled)
                {
                    throw new InvalidOperationException(
                        $"Scene camera/audio infrastructure must be active and enabled: {definition.Path}");
                }

                int expectedClockStatusViews =
                    definition.Kind == ImpactLabSceneKind.PerformanceLab ? 1 : 0;
                if (clockStatusViews.Count != expectedClockStatusViews)
                {
                    throw new InvalidOperationException(
                        $"Scene '{definition.Path}' must contain exactly {expectedClockStatusViews} " +
                        "development SimulationClock status view(s).");
                }

                if (expectedClockStatusViews == 1 &&
                    clockStatusViews[0].gameObject != managedRoot.gameObject)
                {
                    throw new InvalidOperationException(
                        "PerformanceLab clock status view must remain on the managed scene root.");
                }

                if (expectedClockStatusViews == 1 &&
                    (!managedRoot.gameObject.activeSelf || !clockStatusViews[0].enabled))
                {
                    throw new InvalidOperationException(
                        "PerformanceLab clock status view and managed root must remain enabled.");
                }

                return;
            }

            if (clockStatusViews.Count != 0)
            {
                throw new InvalidOperationException(
                    "Bootstrap must not contain the PerformanceLab development clock display.");
            }

            if (bootstraps.Count != 1 ||
                meshUpdateBatchers.Count != 1 ||
                projectilePools.Count != 1 ||
                loaders.Count != 1)
            {
                throw new InvalidOperationException(
                    "Bootstrap scene must contain exactly one service, mesh batcher, projectile pool and loader.");
            }

            if (bootstraps[0].gameObject != managedRoot.gameObject ||
                meshUpdateBatchers[0].gameObject != managedRoot.gameObject ||
                projectilePools[0].gameObject != managedRoot.gameObject ||
                loaders[0].gameObject != managedRoot.gameObject)
            {
                throw new InvalidOperationException(
                    "Bootstrap service and loader must remain on the managed scene root.");
            }


            if (!bootstraps[0].isActiveAndEnabled ||
                !meshUpdateBatchers[0].isActiveAndEnabled ||
                !projectilePools[0].isActiveAndEnabled ||
                !loaders[0].isActiveAndEnabled ||
                !GetSerializedBoolean(bootstraps[0], "persistAcrossScenes") ||
                !GetSerializedBoolean(loaders[0], "loadMainSceneOnStart"))
            {
                throw new InvalidOperationException(
                    "Bootstrap service/mesh batcher/projectile pool/loader must be enabled with persistence and main-scene loading active.");
            }

            List<BootstrapStatusView> statusViews = GetComponentsInScene<BootstrapStatusView>(scene);
            List<EventSystem> eventSystems = GetComponentsInScene<EventSystem>(scene);
            List<InputSystemUIInputModule> inputModules = GetComponentsInScene<InputSystemUIInputModule>(scene);
            if (statusViews.Count != 1 || statusViews[0].StatusLabel == null)
            {
                throw new InvalidOperationException("Bootstrap status UI is missing or unbound.");
            }


            if (!statusViews[0].isActiveAndEnabled ||
                !statusViews[0].StatusLabel.isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Bootstrap status view and label must be active and enabled.");
            }

            if (statusViews[0].GetComponent<Canvas>() == null ||
                statusViews[0].GetComponent<CanvasScaler>() == null ||
                statusViews[0].GetComponent<GraphicRaycaster>() == null)
            {
                throw new InvalidOperationException("Bootstrap uGUI infrastructure is incomplete.");
            }

            if (eventSystems.Count != 1 || inputModules.Count != 1)
            {
                throw new InvalidOperationException("Bootstrap Input System UI infrastructure is incomplete.");
            }


            if (!eventSystems[0].isActiveAndEnabled || !inputModules[0].isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Bootstrap EventSystem and Input System module must be active and enabled.");
            }

            if (!statusViews[0].transform.IsChildOf(managedRoot) ||
                !eventSystems[0].transform.IsChildOf(managedRoot) ||
                inputModules[0].gameObject != eventSystems[0].gameObject)
            {
                throw new InvalidOperationException(
                    "Bootstrap UI and Input System infrastructure must remain under the managed root.");
            }

            if (statusViews[0].StatusLabel.font == null)
            {
                throw new InvalidOperationException("Bootstrap TextMeshPro status label has no font asset.");
            }
        }

        private static void ValidateBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Length < ManagedScenes.Length)
            {
                throw new InvalidOperationException("Build Settings does not contain all managed scenes.");
            }

            for (int i = 0; i < ManagedScenes.Length; i++)
            {
                if (!scenes[i].enabled || !string.Equals(scenes[i].path, ManagedScenes[i].Path))
                {
                    throw new InvalidOperationException(
                        $"Build Settings index {i} must be enabled scene '{ManagedScenes[i].Path}'.");
                }

                int occurrences = 0;
                for (int sceneIndex = 0; sceneIndex < scenes.Length; sceneIndex++)
                {
                    if (string.Equals(scenes[sceneIndex].path, ManagedScenes[i].Path))
                    {
                        occurrences++;
                    }
                }

                if (occurrences != 1)
                {
                    throw new InvalidOperationException(
                        $"Build Settings contains {occurrences} entries for '{ManagedScenes[i].Path}'.");
                }
            }
        }

        private static bool SaveSceneChecked(Scene scene, string scenePath)
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(scenePath);
            return EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static bool IsManagedScenePath(string path)
        {
            for (int i = 0; i < ManagedScenes.Length; i++)
            {
                if (string.Equals(path, ManagedScenes[i].Path, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void RecordObjectIfNeeded(
            UnityEngine.Object target,
            bool useUndo,
            string operationName)
        {
            if (useUndo)
            {
                Undo.RecordObject(target, operationName);
            }
        }

        private static void EnsureGameObjectActive(
            GameObject target,
            bool useUndo,
            string operationName)
        {
            if (target.activeSelf)
            {
                return;
            }

            RecordObjectIfNeeded(target, useUndo, operationName);
            target.SetActive(true);
            EditorUtility.SetDirty(target);
        }

        private static void EnsureBehaviourEnabled(
            Behaviour target,
            bool useUndo,
            string operationName)
        {
            if (target.enabled)
            {
                return;
            }

            RecordObjectIfNeeded(target, useUndo, operationName);
            target.enabled = true;
            EditorUtility.SetDirty(target);
        }

        private static void SetSerializedBoolean(
            UnityEngine.Object target,
            string propertyName,
            bool expectedValue,
            bool useUndo,
            string operationName)
        {
            var serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null || property.propertyType != SerializedPropertyType.Boolean)
            {
                throw new MissingFieldException(target.GetType().Name, propertyName);
            }

            if (property.boolValue == expectedValue)
            {
                return;
            }

            RecordObjectIfNeeded(target, useUndo, operationName);
            property.boolValue = expectedValue;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static bool GetSerializedBoolean(UnityEngine.Object target, string propertyName)
        {
            var serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null || property.propertyType != SerializedPropertyType.Boolean)
            {
                throw new MissingFieldException(target.GetType().Name, propertyName);
            }

            return property.boolValue;
        }

        private static void RestoreSceneSetup(SceneSetup[] setup)
        {
            if (setup != null && setup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private readonly struct SceneDefinition
        {
            public SceneDefinition(string path, ImpactLabSceneKind kind)
            {
                Path = path;
                Kind = kind;
            }

            public string Path { get; }

            public ImpactLabSceneKind Kind { get; }
        }
    }
}
