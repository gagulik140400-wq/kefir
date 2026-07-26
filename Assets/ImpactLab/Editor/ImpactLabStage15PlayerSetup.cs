using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent Stage 15 authoring pass. It owns only the player prefab, commissioning decks,
    /// PlayerWeapon layer policy and the replacement of the obsolete static scene cameras.
    /// </summary>
    public static class ImpactLabStage15PlayerSetup
    {
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string DeckMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage15/MAT_PlayerCommissioningDeck.mat";
        private const string PolygonScenePath = "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string PerformanceScenePath = "Assets/ImpactLab/Scenes/PerformanceLab.unity";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";
        private const string PhysicsManagerPath = "ProjectSettings/DynamicsManager.asset";

        private const string PlayerName = "Player_FirstPerson";
        private const string DeckName = "Stage15 Player Navigation Deck";
        private const string PolygonLightName = "Stage15 Player Key Light";
        private const string LegacyCameraName = "Camera Infrastructure";

        private static readonly Vector3 ViewmodelHipPosition =
            new Vector3(0.18f, -0.14f, 0.42f);
        private static readonly Vector3 ViewmodelAimPosition =
            new Vector3(0.01f, -0.11f, 0.32f);
        private static readonly Quaternion ViewmodelHipRotation =
            Quaternion.Euler(1.5f, -2.5f, 0f);

        private static readonly string[] WeaponPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Weapons/WPN_Pistol_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_PumpShotgun_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_BoltActionSniper_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_GrenadeLauncher_DonorCandidate.prefab"
        };

        private static readonly string[] RequiredGameplayActions =
        {
            "Move",
            "Look",
            "Jump",
            "Sprint",
            "Fire",
            "Aim",
            "Reload",
            "WeaponSlot1",
            "WeaponSlot2",
            "WeaponSlot3",
            "WeaponSlot4",
            "WeaponNext",
            "WeaponPrevious",
            "TargetNext",
            "TargetPrevious",
            "RestoreCurrent",
            "RestoreAll",
            "ToggleReplay",
            "TogglePause"
        };

        private static readonly Vector3 PolygonSpawnPosition =
            new Vector3(0f, 0.05f, -5f);
        private static readonly Quaternion PolygonSpawnRotation = Quaternion.identity;
        private static readonly Vector3 PolygonDeckPosition =
            new Vector3(0f, -0.25f, 0f);
        private static readonly Vector3 PolygonDeckScale =
            new Vector3(24f, 0.5f, 24f);

        private static readonly Vector3 PerformanceSpawnPosition =
            new Vector3(4f, 0.05f, -4.5f);
        private static readonly Quaternion PerformanceSpawnRotation =
            Quaternion.LookRotation(new Vector3(-4f, 0f, 5.5f), Vector3.up);
        private static readonly Vector3 PerformanceDeckPosition =
            new Vector3(1.5f, -0.25f, -1f);
        private static readonly Vector3 PerformanceDeckScale =
            new Vector3(18f, 0.5f, 18f);

        [MenuItem("Tools/Impact Lab/Stage 15/Build First Person Player")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = ExecuteWithSceneRestore();
            Debug.Log("[ImpactLab] Stage 15 player validated twice. SIGNATURE=" + signature);
        }

        public static void RunBatch()
        {
            try
            {
                string signature = ExecuteWithSceneRestore();
                Debug.Log("[ImpactLab] Stage 15 player validated twice. SIGNATURE=" + signature);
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

        public static void CapturePreviewBatch()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                const string outputPath = "work/stage15/visual/polygon17_player_stage15.png";
                _ = ImpactLabPathGuard.ProjectRoot;
                ImpactLabPathGuard.EnsureParentDirectory(outputPath);
                Scene scene = EditorSceneManager.OpenScene(PolygonScenePath, OpenSceneMode.Single);
                FirstPersonPlayerController player =
                    RequireSingleSceneComponent<FirstPersonPlayerController>(scene);
                FirstPersonCameraRig rig = player.GetComponent<FirstPersonCameraRig>();
                Require(rig != null && rig.ConfigureAndValidate(),
                    "Player camera rig could not be configured for preview.");
                RenderCamera(
                    rig.WorldCamera,
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputPath));
                Debug.Log(
                    "[ImpactLab] Stage 15 preview rendered: " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputPath));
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
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static string RunForTests()
        {
            return ExecuteWithSceneRestore();
        }

        public static void ValidateForTests()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                int playerWeaponLayer = RequirePlayerWeaponLayer();
                ValidateInputActions(
                    LoadRequiredAsset<InputActionAsset>(InputActionsPath));
                ValidatePlayerPrefab(playerWeaponLayer);
                ValidateScene(
                    EditorSceneManager.OpenScene(PolygonScenePath, OpenSceneMode.Single),
                    playerWeaponLayer,
                    PolygonSpawnPosition,
                    PolygonSpawnRotation,
                    PolygonDeckPosition,
                    PolygonDeckScale,
                    expectPolygonLight: true);
                ValidateScene(
                    EditorSceneManager.OpenScene(PerformanceScenePath, OpenSceneMode.Single),
                    playerWeaponLayer,
                    PerformanceSpawnPosition,
                    PerformanceSpawnRotation,
                    PerformanceDeckPosition,
                    PerformanceDeckScale,
                    expectPolygonLight: false);
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static string ExecuteWithSceneRestore()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            ValidateOwnedPaths();
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ConfigureGameplayInputActions();
                int playerWeaponLayer = EnsurePlayerWeaponLayer();
                EnsurePlayerWeaponCollisionPolicy(playerWeaponLayer);
                Material deckMaterial = EnsureDeckMaterial();
                EnsurePlayerPrefab(playerWeaponLayer);

                SetupScene(
                    PolygonScenePath,
                    playerWeaponLayer,
                    deckMaterial,
                    PolygonSpawnPosition,
                    PolygonSpawnRotation,
                    PolygonDeckPosition,
                    PolygonDeckScale,
                    ensurePolygonLight: true);
                SetupScene(
                    PerformanceScenePath,
                    playerWeaponLayer,
                    deckMaterial,
                    PerformanceSpawnPosition,
                    PerformanceSpawnRotation,
                    PerformanceDeckPosition,
                    PerformanceDeckScale,
                    ensurePolygonLight: false);

                // Rebind persistent UI action references after the actions importer has refreshed.
                ImpactLabProjectSetup.EnsureProjectStructureForTests();

                ValidateForTests();
                string firstSignature = BuildSignature(playerWeaponLayer);
                ValidateForTests();
                string secondSignature = BuildSignature(playerWeaponLayer);
                if (!string.Equals(firstSignature, secondSignature, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Stage 15 signature changed across the validation pass.");
                }

                AssetDatabase.SaveAssets();
                return secondSignature;
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void ValidateOwnedPaths()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(InputActionsPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PlayerPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(DeckMaterialPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PolygonScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PerformanceScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(TagManagerPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PhysicsManagerPath);
            for (int index = 0; index < WeaponPrefabPaths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(WeaponPrefabPaths[index]);
            }
        }

        private static void ConfigureGameplayInputActions()
        {
            InputActionAsset asset = LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            InputActionMap gameplay = asset.FindActionMap("Gameplay", throwIfNotFound: false);
            InputActionMap legacyPlayer = asset.FindActionMap("Player", throwIfNotFound: false);
            if (gameplay != null)
            {
                Require(legacyPlayer == null,
                    "Input actions contain both legacy Player and Gameplay maps.");
                ValidateInputActions(asset);
                return;
            }

            Require(legacyPlayer != null,
                "Input actions contain neither the expected legacy Player map nor Gameplay.");
            asset.RemoveActionMap(legacyPlayer);
            gameplay = asset.AddActionMap("Gameplay");

            InputAction move = gameplay.AddAction(
                "Move",
                InputActionType.Value,
                expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            InputAction look = gameplay.AddAction(
                "Look",
                InputActionType.Value,
                expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick");

            AddButton(gameplay, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            AddButton(gameplay, "Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            AddButton(gameplay, "Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            AddButton(gameplay, "Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            AddButton(gameplay, "Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            AddButton(gameplay, "WeaponSlot1", "<Keyboard>/digit1", "<Gamepad>/dpad/up");
            AddButton(gameplay, "WeaponSlot2", "<Keyboard>/digit2", "<Gamepad>/dpad/right");
            AddButton(gameplay, "WeaponSlot3", "<Keyboard>/digit3", "<Gamepad>/dpad/down");
            AddButton(gameplay, "WeaponSlot4", "<Keyboard>/digit4", "<Gamepad>/dpad/left");

            InputAction weaponNext = AddButton(
                gameplay,
                "WeaponNext",
                "<Keyboard>/e",
                "<Gamepad>/rightShoulder");
            weaponNext
                .AddCompositeBinding(
                    "1DAxis",
                    interactions: "press(pressPoint=0.1)")
                .With(
                    "Positive",
                    "<Mouse>/scroll/y",
                    processors: "clamp(min=0,max=1)");

            InputAction weaponPrevious = AddButton(
                gameplay,
                "WeaponPrevious",
                "<Keyboard>/q",
                "<Gamepad>/leftShoulder");
            weaponPrevious
                .AddCompositeBinding(
                    "1DAxis",
                    interactions: "press(pressPoint=0.1)")
                .With(
                    "Positive",
                    "<Mouse>/scroll/y",
                    processors: "clamp(min=-1,max=0)");

            AddButton(gameplay, "TargetNext", "<Keyboard>/pageDown");
            AddButton(gameplay, "TargetPrevious", "<Keyboard>/pageUp");
            AddButton(gameplay, "RestoreCurrent", "<Keyboard>/home");
            AddButton(gameplay, "RestoreAll", "<Keyboard>/end");
            AddButton(gameplay, "ToggleReplay", "<Keyboard>/f9");
            AddButton(
                gameplay,
                "TogglePause",
                "<Keyboard>/escape",
                "<Gamepad>/start");
            gameplay.FindAction("TogglePause", true).AddBinding("<Keyboard>/p");

            string absolutePath =
                ImpactLabPathGuard.ResolveProjectRelativePath(InputActionsPath);
            File.WriteAllText(
                absolutePath,
                asset.ToJson(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            AssetDatabase.ImportAsset(
                InputActionsPath,
                ImportAssetOptions.ForceSynchronousImport |
                ImportAssetOptions.ForceUpdate);
            ValidateInputActions(LoadRequiredAsset<InputActionAsset>(InputActionsPath));
        }

        private static InputAction AddButton(
            InputActionMap map,
            string name,
            string primaryBinding,
            string secondaryBinding = null)
        {
            InputAction action = map.AddAction(
                name,
                InputActionType.Button,
                expectedControlLayout: "Button");
            action.AddBinding(primaryBinding);
            if (!string.IsNullOrEmpty(secondaryBinding))
            {
                action.AddBinding(secondaryBinding);
            }

            return action;
        }

        private static void ValidateInputActions(InputActionAsset asset)
        {
            Require(asset != null, "Input actions asset is missing.");
            InputActionMap gameplay = asset.FindActionMap("Gameplay", throwIfNotFound: false);
            InputActionMap ui = asset.FindActionMap("UI", throwIfNotFound: false);
            Require(gameplay != null && ui != null,
                "Input actions must contain Gameplay and UI maps.");
            Require(asset.FindActionMap("Player", throwIfNotFound: false) == null,
                "Legacy Player map must not remain after Stage 15.");
            Require(asset.actionMaps.Count == 2,
                "Input actions must contain exactly Gameplay and UI maps.");
            Require(gameplay.actions.Count == RequiredGameplayActions.Length,
                "Gameplay action count is unexpected.");

            for (int index = 0; index < RequiredGameplayActions.Length; index++)
            {
                Require(
                    gameplay.FindAction(
                        RequiredGameplayActions[index],
                        throwIfNotFound: false) != null,
                    "Gameplay action is missing: " + RequiredGameplayActions[index]);
            }

            Require(ui.FindAction("Navigate", false) != null &&
                    ui.FindAction("Submit", false) != null &&
                    ui.FindAction("Cancel", false) != null &&
                    ui.FindAction("Point", false) != null &&
                    ui.FindAction("Click", false) != null &&
                    ui.FindAction("ScrollWheel", false) != null,
                "Existing UI action map contract was damaged.");

            Require(HasBinding(gameplay.FindAction("Move"), "<Keyboard>/w") &&
                    HasBinding(gameplay.FindAction("Move"), "<Keyboard>/a") &&
                    HasBinding(gameplay.FindAction("Move"), "<Keyboard>/s") &&
                    HasBinding(gameplay.FindAction("Move"), "<Keyboard>/d") &&
                    HasBinding(gameplay.FindAction("Look"), "<Mouse>/delta") &&
                    HasBinding(gameplay.FindAction("WeaponNext"), "<Mouse>/scroll/y") &&
                    HasBinding(gameplay.FindAction("WeaponPrevious"), "<Mouse>/scroll/y"),
                "Required keyboard, mouse-look or wheel bindings are missing.");
        }

        private static bool HasBinding(InputAction action, string path)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                if (string.Equals(
                        action.bindings[index].path,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static int EnsurePlayerWeaponLayer()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(TagManagerPath);
            Require(assets.Length == 1, "TagManager asset could not be loaded.");
            var serialized = new SerializedObject(assets[0]);
            SerializedProperty layers = serialized.FindProperty("layers");
            Require(layers != null && layers.isArray && layers.arraySize >= 32,
                "TagManager layers property is unavailable.");

            int existingIndex = -1;
            int firstEmptyIndex = -1;
            for (int index = 8; index < 32; index++)
            {
                string layerName = layers.GetArrayElementAtIndex(index).stringValue;
                if (layerName == FirstPersonCameraRig.PlayerWeaponLayerName)
                {
                    existingIndex = index;
                    break;
                }

                if (firstEmptyIndex < 0 && string.IsNullOrEmpty(layerName))
                {
                    firstEmptyIndex = index;
                }
            }

            if (existingIndex >= 0)
            {
                return existingIndex;
            }

            Require(firstEmptyIndex >= 8, "No free user layer is available for PlayerWeapon.");
            layers.GetArrayElementAtIndex(firstEmptyIndex).stringValue =
                FirstPersonCameraRig.PlayerWeaponLayerName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(assets[0]);
            AssetDatabase.SaveAssets();
            return firstEmptyIndex;
        }

        private static int RequirePlayerWeaponLayer()
        {
            int layer = LayerMask.NameToLayer(FirstPersonCameraRig.PlayerWeaponLayerName);
            Require(layer >= 8, "PlayerWeapon user layer is missing.");
            return layer;
        }

        private static void EnsurePlayerWeaponCollisionPolicy(int playerWeaponLayer)
        {
            for (int layer = 0; layer < 32; layer++)
            {
                Physics.IgnoreLayerCollision(playerWeaponLayer, layer, true);
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(PhysicsManagerPath);
            if (assets.Length == 1)
            {
                EditorUtility.SetDirty(assets[0]);
            }

            AssetDatabase.SaveAssets();
            for (int layer = 0; layer < 32; layer++)
            {
                Require(
                    Physics.GetIgnoreLayerCollision(playerWeaponLayer, layer),
                    "PlayerWeapon collision matrix is not disabled for layer " + layer);
            }
        }

        private static Material EnsureDeckMaterial()
        {
            ImpactLabPathGuard.EnsureParentDirectory(DeckMaterialPath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(DeckMaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Require(shader != null, "URP Lit shader is unavailable.");
            if (material == null)
            {
                material = new Material(shader)
                {
                    name = "MAT_PlayerCommissioningDeck"
                };
                AssetDatabase.CreateAsset(material, DeckMaterialPath);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", new Color(0.055f, 0.085f, 0.11f, 1f));
            material.SetFloat("_Metallic", 0.12f);
            material.SetFloat("_Smoothness", 0.32f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        private static void EnsurePlayerPrefab(int playerWeaponLayer)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existing != null)
            {
                EnsureExistingPlayerPrefabAuthoringPose();
                ValidatePlayerPrefab(playerWeaponLayer);
                return;
            }

            ImpactLabPathGuard.EnsureParentDirectory(PlayerPrefabPath);
            InputActionAsset actions = LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            GameObject root = new GameObject(PlayerName);
            try
            {
                CharacterController character = root.AddComponent<CharacterController>();
                character.center = new Vector3(0f, 0.9f, 0f);
                character.height = 1.8f;
                character.radius = 0.32f;
                character.slopeLimit = 48f;
                character.stepOffset = 0.3f;
                character.skinWidth = 0.03f;
                character.minMoveDistance = 0f;

                FirstPersonPlayerController controller =
                    root.AddComponent<FirstPersonPlayerController>();
                FirstPersonCameraRig cameraRig = root.AddComponent<FirstPersonCameraRig>();
                PlayerWeaponViewmodel viewmodel =
                    root.AddComponent<PlayerWeaponViewmodel>();
                PlayerInputRouter router = root.AddComponent<PlayerInputRouter>();

                Transform pitchPivot = NewChild("CameraPivot", root.transform).transform;
                pitchPivot.localPosition = new Vector3(0f, 1.62f, 0f);

                Camera worldCamera = NewChild("WorldCamera", pitchPivot)
                    .AddComponent<Camera>();
                worldCamera.gameObject.tag = "MainCamera";
                worldCamera.clearFlags = CameraClearFlags.SolidColor;
                worldCamera.backgroundColor = new Color(0.018f, 0.026f, 0.038f, 1f);
                worldCamera.fieldOfView = 68f;
                worldCamera.nearClipPlane = 0.05f;
                worldCamera.farClipPlane = 500f;
                worldCamera.allowHDR = true;
                worldCamera.cullingMask = ~(1 << playerWeaponLayer);
                worldCamera.gameObject.AddComponent<AudioListener>();

                Transform motionRoot = NewChild("WeaponMotionRoot", pitchPivot).transform;
                motionRoot.localPosition = ViewmodelHipPosition;
                motionRoot.localRotation = ViewmodelHipRotation;
                var slotRoots = new GameObject[WeaponPrefabPaths.Length];
                for (int index = 0; index < WeaponPrefabPaths.Length; index++)
                {
                    GameObject weaponPrefab =
                        LoadRequiredAsset<GameObject>(WeaponPrefabPaths[index]);
                    GameObject instance =
                        (GameObject)PrefabUtility.InstantiatePrefab(
                            weaponPrefab,
                            root.scene);
                    instance.transform.SetParent(motionRoot, worldPositionStays: false);
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    instance.name = weaponPrefab.name;
                    SetLayerRecursively(instance, playerWeaponLayer);
                    Require(
                        instance.GetComponentsInChildren<Collider>(includeInactive: true).Length == 0,
                        "Render-only weapon candidate contains a collider: " + weaponPrefab.name);
                    instance.SetActive(index == 0);
                    slotRoots[index] = instance;
                }

                Camera weaponCamera = NewChild("WeaponCamera", pitchPivot)
                    .AddComponent<Camera>();
                weaponCamera.gameObject.tag = "Untagged";
                weaponCamera.clearFlags = CameraClearFlags.Nothing;
                weaponCamera.fieldOfView = 52f;
                weaponCamera.nearClipPlane = 0.01f;
                weaponCamera.farClipPlane = 5f;
                weaponCamera.allowHDR = true;
                weaponCamera.cullingMask = 1 << playerWeaponLayer;

                UniversalAdditionalCameraData worldData =
                    worldCamera.GetUniversalAdditionalCameraData();
                UniversalAdditionalCameraData weaponData =
                    weaponCamera.GetUniversalAdditionalCameraData();
                worldData.renderType = CameraRenderType.Base;
                worldData.renderPostProcessing = true;
                weaponData.renderType = CameraRenderType.Overlay;
                weaponData.renderPostProcessing = false;
                worldData.cameraStack.Clear();
                worldData.cameraStack.Add(weaponCamera);

                SetObjectReference(controller, "pitchPivot", pitchPivot);
                SetObjectReference(cameraRig, "worldCamera", worldCamera);
                SetObjectReference(cameraRig, "weaponCamera", weaponCamera);
                SetInteger(cameraRig, "playerWeaponLayer", playerWeaponLayer);
                SetObjectReference(viewmodel, "motionRoot", motionRoot);
                SetObjectArray(viewmodel, "weaponSlots", slotRoots);
                SetObjectReference(router, "inputActions", actions);
                SetObjectReference(router, "playerController", controller);
                SetObjectReference(router, "weaponViewmodel", viewmodel);

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(success, "Unity could not save the first-person player prefab.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            ValidatePlayerPrefab(playerWeaponLayer);
        }

        private static void EnsureExistingPlayerPrefabAuthoringPose()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded for authoring-pose repair.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                Transform motionRoot = viewmodel.MotionRoot;
                Require(motionRoot != null, "Player prefab viewmodel motion root is missing.");
                var serializedViewmodel = new SerializedObject(viewmodel);
                SerializedProperty hipProperty =
                    serializedViewmodel.FindProperty("hipLocalPosition");
                SerializedProperty aimProperty =
                    serializedViewmodel.FindProperty("aimLocalPosition");
                Require(hipProperty != null && aimProperty != null,
                    "Player prefab viewmodel pose properties are missing.");
                bool changed =
                    !Approximately(motionRoot.localPosition, ViewmodelHipPosition) ||
                    !Approximately(motionRoot.localRotation, ViewmodelHipRotation) ||
                    !Approximately(motionRoot.localScale, Vector3.one) ||
                    !Approximately(hipProperty.vector3Value, ViewmodelHipPosition) ||
                    !Approximately(aimProperty.vector3Value, ViewmodelAimPosition);
                if (!changed)
                {
                    return;
                }

                motionRoot.localPosition = ViewmodelHipPosition;
                motionRoot.localRotation = ViewmodelHipRotation;
                motionRoot.localScale = Vector3.one;
                hipProperty.vector3Value = ViewmodelHipPosition;
                aimProperty.vector3Value = ViewmodelAimPosition;
                serializedViewmodel.ApplyModifiedPropertiesWithoutUndo();
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(success, "Unity could not persist the player viewmodel authoring pose.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidatePlayerPrefab(int playerWeaponLayer)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded.");
            try
            {
                ValidatePlayerHierarchy(root, playerWeaponLayer, requirePrefabSource: false);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetupScene(
            string scenePath,
            int playerWeaponLayer,
            Material deckMaterial,
            Vector3 spawnPosition,
            Quaternion spawnRotation,
            Vector3 deckPosition,
            Vector3 deckScale,
            bool ensurePolygonLight)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SceneIdentity identity = RequireSingleSceneComponent<SceneIdentity>(scene);
            Transform managedRoot = identity.transform;

            FirstPersonPlayerController[] players =
                GetSceneComponents<FirstPersonPlayerController>(scene);
            Require(players.Length <= 1, "Scene contains multiple first-person players: " + scenePath);
            GameObject playerObject;
            if (players.Length == 0)
            {
                GameObject playerPrefab =
                    LoadRequiredAsset<GameObject>(PlayerPrefabPath);
                playerObject =
                    (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                playerObject.transform.SetParent(managedRoot, worldPositionStays: false);
            }
            else
            {
                playerObject = players[0].gameObject;
            }

            Require(
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(playerObject) ==
                PlayerPrefabPath,
                "Scene player is not an instance of the managed Player prefab.");
            playerObject.name = PlayerName;
            playerObject.transform.SetParent(managedRoot, worldPositionStays: false);
            playerObject.transform.localPosition = spawnPosition;
            playerObject.transform.localRotation = spawnRotation;
            playerObject.transform.localScale = Vector3.one;
            playerObject.SetActive(true);

            Camera[] cameras = GetSceneComponents<Camera>(scene);
            for (int index = cameras.Length - 1; index >= 0; index--)
            {
                Camera camera = cameras[index];
                if (camera.transform.IsChildOf(playerObject.transform))
                {
                    continue;
                }

                Require(
                    camera.gameObject.name == LegacyCameraName &&
                    camera.transform.parent == managedRoot &&
                    camera.GetComponent<AudioListener>() != null,
                    "Refusing to remove an unknown non-player scene camera.");
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }

            GameObject deck = FindDirectChild(managedRoot, DeckName);
            if (deck == null)
            {
                deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.name = DeckName;
                SceneManager.MoveGameObjectToScene(deck, scene);
                deck.transform.SetParent(managedRoot, worldPositionStays: false);
            }

            deck.transform.localPosition = deckPosition;
            deck.transform.localRotation = Quaternion.identity;
            deck.transform.localScale = deckScale;
            deck.layer = 0;
            deck.SetActive(true);
            MeshRenderer deckRenderer = RequireSingleComponent<MeshRenderer>(deck);
            deckRenderer.sharedMaterial = deckMaterial;
            RequireSingleComponent<MeshFilter>(deck);
            BoxCollider deckCollider = RequireSingleComponent<BoxCollider>(deck);
            deckCollider.enabled = true;
            deckCollider.isTrigger = false;
            GameObjectUtility.SetStaticEditorFlags(
                deck,
                StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.OccluderStatic |
                StaticEditorFlags.OccludeeStatic);

            if (ensurePolygonLight)
            {
                EnsurePolygonLight(scene, managedRoot);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene, scenePath),
                "Unity could not save scene: " + scenePath);
            ValidateScene(
                scene,
                playerWeaponLayer,
                spawnPosition,
                spawnRotation,
                deckPosition,
                deckScale,
                ensurePolygonLight);
        }

        private static void EnsurePolygonLight(Scene scene, Transform managedRoot)
        {
            GameObject lightObject = FindDirectChild(managedRoot, PolygonLightName);
            if (lightObject == null)
            {
                lightObject = new GameObject(PolygonLightName);
                SceneManager.MoveGameObjectToScene(lightObject, scene);
                lightObject.transform.SetParent(managedRoot, worldPositionStays: false);
            }

            lightObject.transform.localPosition = new Vector3(0f, 4f, -2f);
            lightObject.transform.localRotation = Quaternion.Euler(45f, -30f, 0f);
            lightObject.transform.localScale = Vector3.one;
            Light light = lightObject.GetComponent<Light>();
            if (light == null)
            {
                light = lightObject.AddComponent<Light>();
            }

            light.type = LightType.Directional;
            light.intensity = 1.65f;
            light.color = new Color(0.83f, 0.9f, 1f, 1f);
            light.shadows = LightShadows.Soft;
            light.enabled = true;
        }

        private static void ValidateScene(
            Scene scene,
            int playerWeaponLayer,
            Vector3 expectedSpawnPosition,
            Quaternion expectedSpawnRotation,
            Vector3 expectedDeckPosition,
            Vector3 expectedDeckScale,
            bool expectPolygonLight)
        {
            SceneIdentity identity = RequireSingleSceneComponent<SceneIdentity>(scene);
            FirstPersonPlayerController player =
                RequireSingleSceneComponent<FirstPersonPlayerController>(scene);
            Require(player.transform.parent == identity.transform,
                "Player must be a direct child of the managed scene root.");
            Require(
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player.gameObject) ==
                PlayerPrefabPath,
                "Scene player prefab path is unexpected.");
            Require(Approximately(player.transform.localPosition, expectedSpawnPosition) &&
                    Approximately(player.transform.localRotation, expectedSpawnRotation) &&
                    Approximately(player.transform.localScale, Vector3.one),
                "Player authored spawn transform is unexpected.");
            ValidatePlayerHierarchy(player.gameObject, playerWeaponLayer, requirePrefabSource: true);

            Camera[] cameras = GetSceneComponents<Camera>(scene);
            AudioListener[] listeners = GetSceneComponents<AudioListener>(scene);
            Require(cameras.Length == 2,
                "Scene must contain exactly the Base and Overlay player cameras.");
            Require(listeners.Length == 1 &&
                    listeners[0].transform.IsChildOf(player.transform),
                "Scene must contain exactly one player AudioListener.");

            GameObject deck = FindDirectChild(identity.transform, DeckName);
            Require(deck != null &&
                    Approximately(deck.transform.localPosition, expectedDeckPosition) &&
                    Approximately(deck.transform.localRotation, Quaternion.identity) &&
                    Approximately(deck.transform.localScale, expectedDeckScale),
                "Commissioning deck transform is invalid.");
            BoxCollider deckCollider = RequireSingleComponent<BoxCollider>(deck);
            Require(deckCollider.enabled && !deckCollider.isTrigger,
                "Commissioning deck must retain its solid BoxCollider.");

            float deckTop = expectedDeckPosition.y + expectedDeckScale.y * 0.5f;
            CharacterController capsule = player.GetComponent<CharacterController>();
            Require(capsule != null, "Player CharacterController is missing.");
            float capsuleBottom =
                expectedSpawnPosition.y + capsule.center.y - capsule.height * 0.5f;
            Require(capsuleBottom > deckTop,
                "Player spawn capsule bottom must begin above the deck surface.");

            GameObject polygonLight = FindDirectChild(identity.transform, PolygonLightName);
            Require(
                expectPolygonLight
                    ? polygonLight != null && polygonLight.GetComponent<Light>() != null
                    : polygonLight == null,
                "Polygon-only player key light contract failed.");

            for (int layer = 0; layer < 32; layer++)
            {
                Require(
                    Physics.GetIgnoreLayerCollision(playerWeaponLayer, layer),
                    "PlayerWeapon collides with layer " + layer + ".");
            }
        }

        private static void ValidatePlayerHierarchy(
            GameObject root,
            int playerWeaponLayer,
            bool requirePrefabSource)
        {
            Require(root != null && root.name == PlayerName,
                "Player prefab root name is invalid.");
            Require(root.GetComponents<Rigidbody>().Length == 0,
                "First-person player must not contain a Rigidbody.");
            CharacterController character = RequireSingleComponent<CharacterController>(root);
            FirstPersonPlayerController controller =
                RequireSingleComponent<FirstPersonPlayerController>(root);
            FirstPersonCameraRig cameraRig =
                RequireSingleComponent<FirstPersonCameraRig>(root);
            PlayerWeaponViewmodel viewmodel =
                RequireSingleComponent<PlayerWeaponViewmodel>(root);
            PlayerInputRouter router =
                RequireSingleComponent<PlayerInputRouter>(root);
            Require(controller.CharacterController == character ||
                    controller.GetComponent<CharacterController>() == character,
                "Player controller is not paired with the authored capsule.");
            Require(router.InputActions ==
                    LoadRequiredAsset<InputActionAsset>(InputActionsPath) &&
                    router.PlayerController == controller &&
                    router.WeaponViewmodel == viewmodel,
                "Player input router references are incomplete.");
            Require(cameraRig.WorldCamera != null &&
                    cameraRig.WeaponCamera != null &&
                    cameraRig.PlayerWeaponLayer == playerWeaponLayer,
                "Player camera rig references are incomplete.");
            Require(cameraRig.WorldCamera.CompareTag("MainCamera") &&
                    !cameraRig.WeaponCamera.CompareTag("MainCamera"),
                "Only the world camera may use the MainCamera tag.");
            Require(
                (cameraRig.WorldCamera.cullingMask & (1 << playerWeaponLayer)) == 0 &&
                cameraRig.WeaponCamera.cullingMask == (1 << playerWeaponLayer),
                "World/viewmodel camera masks are invalid.");
            Require(
                root.GetComponentsInChildren<AudioListener>(includeInactive: true).Length == 1 &&
                cameraRig.WorldCamera.GetComponent<AudioListener>() != null &&
                cameraRig.WeaponCamera.GetComponent<AudioListener>() == null,
                "Player prefab must contain exactly one AudioListener on the world camera.");

            UniversalAdditionalCameraData worldData =
                cameraRig.WorldCamera.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData weaponData =
                cameraRig.WeaponCamera.GetUniversalAdditionalCameraData();
            Require(worldData.renderType == CameraRenderType.Base &&
                    weaponData.renderType == CameraRenderType.Overlay &&
                    worldData.cameraStack.Count == 1 &&
                    worldData.cameraStack[0] == cameraRig.WeaponCamera,
                "URP Base/Overlay camera stack is invalid.");

            Require(viewmodel.MotionRoot != null,
                "Viewmodel motion root is missing.");
            Require(
                Approximately(viewmodel.MotionRoot.localPosition, ViewmodelHipPosition) &&
                Approximately(viewmodel.MotionRoot.localRotation, ViewmodelHipRotation) &&
                Approximately(viewmodel.MotionRoot.localScale, Vector3.one),
                "Viewmodel authored hip pose is invalid.");
            for (int index = 0; index < PlayerWeaponViewmodel.RequiredSlotCount; index++)
            {
                GameObject slot = viewmodel.GetSlotRoot(index);
                Require(slot != null &&
                        slot.transform.parent == viewmodel.MotionRoot &&
                        slot.layer == playerWeaponLayer,
                    "Viewmodel slot hierarchy/layer is invalid at slot " + (index + 1));
                Renderer[] renderers =
                    slot.GetComponentsInChildren<Renderer>(includeInactive: true);
                Require(renderers.Length > 0,
                    "Viewmodel slot has no renderers: " + slot.name);
                for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    Require(renderers[rendererIndex].gameObject.layer == playerWeaponLayer,
                        "Viewmodel renderer escaped the PlayerWeapon layer.");
                }

                Require(
                    slot.GetComponentsInChildren<Collider>(includeInactive: true).Length == 0,
                    "Viewmodel slot contains a collider.");
                Require(slot.activeSelf == (index == 0),
                    "Exactly weapon slot 1 must be active in the authored prefab.");
            }

            Require(
                root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true).Length == 0,
                "No body, legs or unapproved rigged hands may be present.");
            if (requirePrefabSource)
            {
                Require(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) ==
                    PlayerPrefabPath,
                    "Player scene object is not the managed prefab instance.");
            }
        }

        private static string BuildSignature(int playerWeaponLayer)
        {
            var builder = new StringBuilder(1024);
            InputActionAsset actions = LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            InputActionMap gameplay = actions.FindActionMap("Gameplay", true);
            builder.Append("layer=").Append(playerWeaponLayer);
            builder.Append("|playerGuid=").Append(AssetDatabase.AssetPathToGUID(PlayerPrefabPath));
            for (int index = 0; index < gameplay.actions.Count; index++)
            {
                builder.Append("|action=").Append(gameplay.actions[index].name);
            }

            AppendSceneSignature(builder, PolygonScenePath);
            AppendSceneSignature(builder, PerformanceScenePath);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                var hex = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    hex.Append(hash[index].ToString("X2", CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }

        private static void AppendSceneSignature(StringBuilder builder, string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            FirstPersonPlayerController player =
                RequireSingleSceneComponent<FirstPersonPlayerController>(scene);
            GameObject deck =
                FindDirectChild(RequireSingleSceneComponent<SceneIdentity>(scene).transform, DeckName);
            builder.Append("|scene=").Append(scenePath);
            AppendVector(builder, player.transform.localPosition);
            AppendQuaternion(builder, player.transform.localRotation);
            AppendVector(builder, deck.transform.localPosition);
            AppendVector(builder, deck.transform.localScale);
        }

        private static void RenderCamera(Camera camera, string absoluteOutputPath)
        {
            Require(camera != null, "Preview camera is missing.");
            var renderTexture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "Stage15_PlayerPreview_RT",
                antiAliasing = 1
            };
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, mipChain: false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = renderTexture;
                renderTexture.Create();
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
                texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                byte[] png = texture.EncodeToPNG();
                File.WriteAllBytes(absoluteOutputPath, png);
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

        private static GameObject NewChild(string name, Transform parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, worldPositionStays: false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            return child;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            for (int index = 0; index < root.transform.childCount; index++)
            {
                SetLayerRecursively(root.transform.GetChild(index).gameObject, layer);
            }
        }

        private static void SetObjectReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(property != null &&
                    property.propertyType == SerializedPropertyType.ObjectReference,
                "Object-reference property is missing: " +
                target.GetType().Name + "." + propertyName);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetInteger(
            UnityEngine.Object target,
            string propertyName,
            int value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(property != null &&
                    property.propertyType == SerializedPropertyType.Integer,
                "Integer property is missing: " +
                target.GetType().Name + "." + propertyName);
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetObjectArray(
            UnityEngine.Object target,
            string propertyName,
            GameObject[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(property != null && property.isArray,
                "Array property is missing: " +
                target.GetType().Name + "." + propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static T LoadRequiredAsset<T>(string assetPath)
            where T : UnityEngine.Object
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            Require(asset != null, "Required asset is missing: " + assetPath);
            return asset;
        }

        private static T RequireSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T[] components = GetSceneComponents<T>(scene);
            Require(components.Length == 1,
                "Scene must contain exactly one " + typeof(T).Name + ": " + scene.path);
            return components[0];
        }

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                count += roots[rootIndex]
                    .GetComponentsInChildren<T>(includeInactive: true)
                    .Length;
            }

            var result = new T[count];
            int writeIndex = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex]
                    .GetComponentsInChildren<T>(includeInactive: true);
                for (int index = 0; index < components.Length; index++)
                {
                    result[writeIndex++] = components[index];
                }
            }

            return result;
        }

        private static T RequireSingleComponent<T>(GameObject owner)
            where T : Component
        {
            T[] components = owner.GetComponents<T>();
            Require(components.Length == 1,
                owner.name + " must contain exactly one " + typeof(T).Name + ".");
            return components[0];
        }

        private static GameObject FindDirectChild(Transform parent, string name)
        {
            GameObject found = null;
            for (int index = 0; index < parent.childCount; index++)
            {
                GameObject child = parent.GetChild(index).gameObject;
                if (!string.Equals(child.name, name, StringComparison.Ordinal))
                {
                    continue;
                }

                Require(found == null,
                    "Duplicate direct child named '" + name + "'.");
                found = child;
            }

            return found;
        }

        private static void RestoreSceneSetup(SceneSetup[] setup)
        {
            if (setup != null && setup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private static bool Approximately(Vector3 left, Vector3 right)
        {
            return (left - right).sqrMagnitude <= 0.00000001f;
        }

        private static bool Approximately(Quaternion left, Quaternion right)
        {
            return 1f - Mathf.Abs(Quaternion.Dot(left, right)) <= 0.000001f;
        }

        private static void AppendVector(StringBuilder builder, Vector3 value)
        {
            builder.Append('|')
                .Append(value.x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(value.y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(value.z.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void AppendQuaternion(StringBuilder builder, Quaternion value)
        {
            builder.Append('|')
                .Append(value.x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(value.y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(value.z.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(value.w.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
