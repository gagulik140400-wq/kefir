using System;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent detailed Pistol pass. Third-party source assets and target prefabs are only
    /// referenced; all presentation geometry is first-party and authored below Assets/ImpactLab.
    /// </summary>
    public static class ImpactLabStage18PistolSetup
    {
        private const string PistolDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string FlashMaterialPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Materials/MAT_PistolMuzzleFlash.mat";
        private const string ShellMaterialPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Materials/MAT_PistolShell.mat";
        private const string LegacyFlashPrefabPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Prefabs/VFX_PistolMuzzleFlash.prefab";
        private const string FlashPrefabPath =
            "Assets/ImpactLab/Content/Feedback/Stage24/Prefabs/VFX_Muzzle_Pistol.prefab";
        private const string ShellPrefabPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Prefabs/VFX_PistolShell.prefab";
        private const string FireAudioPath =
            "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_PistolFire.wav";
        private const string ReloadAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/gunreload1.wav";
        private const string CalibrationRootName =
            "Stage18 Pistol Calibration Range";

        private static readonly string[] TargetPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly Vector3[] TargetPositions =
        {
            new Vector3(-6f, 0f, 10f),
            new Vector3(-3f, 0f, 10f),
            new Vector3(0f, 0f, 10f),
            new Vector3(3f, 0f, 10f),
            new Vector3(6f, 0f, 10f)
        };

        [MenuItem("Tools/Impact Lab/Stage 18/Build Detailed Pistol")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            RunForTests();
            Debug.Log("[ImpactLab] Stage 18 detailed Pistol authoring passed.");
        }

        public static void RunBatch()
        {
            try
            {
                RunForTests();
                Debug.Log("[ImpactLab] Stage 18 detailed Pistol authoring passed.");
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

        public static void RunForTests()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                GuardPaths();
                EnsurePresentationAssets();
                ConfigurePistolDefinition();
                WirePlayerPrefab();
                ConfigurePolygonRange();
                AssetDatabase.SaveAssets();
                ValidateForTests();
            }
            finally
            {
                if (previousSetup != null && previousSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        public static void ValidateForTests()
        {
            ValidateDefinition();
            ValidatePlayerPrefab();
            ValidatePolygonScene();
        }

        private static void GuardPaths()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(PistolDefinitionPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PlayerPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PolygonScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(FlashMaterialPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(ShellMaterialPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(LegacyFlashPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(FlashPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(ShellPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(FireAudioPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(ReloadAudioPath);
            for (int index = 0; index < TargetPrefabPaths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    TargetPrefabPaths[index]);
            }
        }

        private static void EnsurePresentationAssets()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Require(unlit != null && lit != null, "Required URP shaders are missing.");

            Material flashMaterial = LoadOrCreateMaterial(
                FlashMaterialPath,
                unlit,
                new Color(1f, 0.42f, 0.04f, 1f),
                emission: true);
            Material shellMaterial = LoadOrCreateMaterial(
                ShellMaterialPath,
                lit,
                new Color(0.72f, 0.42f, 0.08f, 1f),
                emission: false);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyFlashPrefabPath) == null)
            {
                ImpactLabPathGuard.EnsureParentDirectory(LegacyFlashPrefabPath);
                GameObject root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                root.name = "VFX_PistolMuzzleFlash";
                UnityEngine.Object.DestroyImmediate(root.GetComponent<Collider>());
                root.transform.localScale = new Vector3(0.075f, 0.075f, 0.22f);
                root.GetComponent<Renderer>().sharedMaterial = flashMaterial;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");
                root.layer = weaponLayer;
                Light light = root.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.48f, 0.12f);
                light.range = 2.2f;
                light.intensity = 2.4f;
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, LegacyFlashPrefabPath, out success);
                UnityEngine.Object.DestroyImmediate(root);
                Require(success, "Could not save muzzle flash prefab.");
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(ShellPrefabPath) == null)
            {
                ImpactLabPathGuard.EnsureParentDirectory(ShellPrefabPath);
                GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                root.name = "VFX_PistolShell";
                UnityEngine.Object.DestroyImmediate(root.GetComponent<Collider>());
                root.transform.localScale =
                    new Vector3(0.012f, 0.024f, 0.012f);
                root.GetComponent<Renderer>().sharedMaterial = shellMaterial;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");
                root.layer = weaponLayer;
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, ShellPrefabPath, out success);
                UnityEngine.Object.DestroyImmediate(root);
                Require(success, "Could not save shell prefab.");
            }

            ConfigureVisualPrefab(
                LegacyFlashPrefabPath,
                new Vector3(0.04f, 0.04f, 0.09f),
                flashMaterial,
                configureLight: true);
            ConfigureVisualPrefab(
                ShellPrefabPath,
                new Vector3(0.0045f, 0.0095f, 0.0045f),
                shellMaterial,
                configureLight: false);
        }

        private static void ConfigureVisualPrefab(
            string prefabPath,
            Vector3 localScale,
            Material material,
            bool configureLight)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            Require(root != null, "Could not load feedback prefab: " + prefabPath);
            try
            {
                root.transform.localScale = localScale;
                Renderer renderer = root.GetComponent<Renderer>();
                Require(renderer != null, "Feedback prefab renderer is missing.");
                renderer.sharedMaterial = material;
                Light light = root.GetComponent<Light>();
                if (configureLight)
                {
                    Require(light != null, "Muzzle flash Light is missing.");
                    light.range = 1.6f;
                    light.intensity = 1.6f;
                }
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out success);
                Require(success, "Could not update feedback prefab: " + prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Material LoadOrCreateMaterial(
            string path,
            Shader shader,
            Color color,
            bool emission)
        {
            ImpactLabPathGuard.EnsureParentDirectory(path);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", color);
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 3f);
            }
            else
            {
                material.SetFloat("_Metallic", 0.78f);
                material.SetFloat("_Smoothness", 0.62f);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigurePistolDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(PistolDefinitionPath);
            var serialized = new SerializedObject(definition);
            SetFloat(serialized, "roundsPerMinute", 300f);
            SetInteger(serialized, "magazineCapacity", 12);
            SetInteger(serialized, "reserveRounds", 60);
            SetFloat(serialized, "reloadDurationSeconds", 1.35f);
            SetFloat(serialized, "muzzleVelocityMetersPerSecond", 260f);
            SetFloat(serialized, "projectileMassKilograms", 0.009f);
            SetFloat(serialized, "requestedImpactRadiusMeters", 0.095f);
            SetInteger(serialized, "pelletsPerShot", 1);
            SetFloat(serialized, "spreadHalfAngleDegrees", 0.08f);
            SetFloat(serialized, "deformationEnergyMultiplier", 2.4f);
            SetFloat(serialized, "deformationRadiusMultiplier", 1f);
            SetFloat(serialized, "recoilDistanceMeters", 0.021f);
            SetFloat(serialized, "recoilPitchDegrees", 3.2f);
            SetFloat(serialized, "recoilReturnMetersPerSecond", 0.78f);
            SetObject(
                serialized,
                "muzzleVfxPrefab",
                LoadRequired<GameObject>(FlashPrefabPath));
            SetObject(
                serialized,
                "shellEjectionPrefab",
                LoadRequired<GameObject>(ShellPrefabPath));
            SetFloat(serialized, "shellLifetimeSeconds", 0.9f);
            SetFloat(serialized, "shellEjectionSpeedMetersPerSecond", 1.8f);
            SetFloat(serialized, "shellEjectionUpSpeedMetersPerSecond", 1.2f);
            SetObject(
                serialized,
                "fireAudioClip",
                LoadRequired<AudioClip>(FireAudioPath));
            SetObject(
                serialized,
                "reloadAudioClip",
                LoadRequired<AudioClip>(ReloadAudioPath));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        private static void WirePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded.");
            try
            {
                WeaponInventory inventory = RequireSingle<WeaponInventory>(root);
                WeaponController controller = RequireSingle<WeaponController>(root);
                PlayerWeaponViewmodel viewmodel =
                    RequireSingle<PlayerWeaponViewmodel>(root);
                GameObject pistolSlot = viewmodel.GetSlotRoot(0);
                Require(pistolSlot != null, "Pistol slot is missing.");
                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    pistolSlot.transform,
                    "Muzzle");
                Require(muzzle != null, "Pistol Muzzle is missing.");
                Transform anchor = WeaponDefinition.FindNamedDescendant(
                    pistolSlot.transform,
                    "MuzzleFlashAnchor");
                if (anchor == null)
                {
                    var anchorObject = new GameObject("MuzzleFlashAnchor");
                    anchorObject.transform.SetParent(muzzle, false);
                    anchor = anchorObject.transform;
                }
                anchor.localPosition = Vector3.zero;
                anchor.localRotation = Quaternion.identity;
                anchor.localScale = Vector3.one;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");
                anchor.gameObject.layer = weaponLayer;

                AudioSource audio = root.GetComponent<AudioSource>();
                if (audio == null)
                {
                    audio = root.AddComponent<AudioSource>();
                }
                audio.playOnAwake = false;
                audio.loop = false;
                audio.spatialBlend = 0f;

                WeaponFeedbackPool feedback =
                    root.GetComponent<WeaponFeedbackPool>();
                if (feedback == null)
                {
                    feedback = root.AddComponent<WeaponFeedbackPool>();
                }

                var serialized = new SerializedObject(feedback);
                SetObject(serialized, "weaponController", controller);
                SetObject(serialized, "inventory", inventory);
                SetObject(serialized, "audioSource", audio);
                SetObject(
                    serialized,
                    "muzzleFlashPrefab",
                    LoadRequired<GameObject>(FlashPrefabPath));
                SetObject(
                    serialized,
                    "shellPrefab",
                    LoadRequired<GameObject>(ShellPrefabPath));
                SetInteger(serialized, "muzzleFlashCapacity", 4);
                SetInteger(serialized, "shellCapacity", 12);
                SetFloat(serialized, "muzzleFlashLifetimeSeconds", 0.055f);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(success, "Could not save detailed Pistol player prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigurePolygonRange()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject existing = GameObject.Find(CalibrationRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            var rangeRoot = new GameObject(CalibrationRootName);
            var firingPoint = new GameObject("Fixed Fire Point");
            firingPoint.transform.SetParent(rangeRoot.transform, false);
            firingPoint.transform.position = new Vector3(0f, 1.6f, -5f);
            firingPoint.transform.rotation = Quaternion.identity;

            var targetRoots = new Transform[TargetPrefabPaths.Length];
            for (int index = 0; index < TargetPrefabPaths.Length; index++)
            {
                GameObject prefab =
                    LoadRequired<GameObject>(TargetPrefabPaths[index]);
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(
                    prefab,
                    scene);
                instance.name = "Pistol Calibration " + (index + 1) +
                                " - " + prefab.name;
                instance.transform.SetParent(rangeRoot.transform, false);
                instance.transform.SetPositionAndRotation(
                    TargetPositions[index],
                    Quaternion.Euler(0f, 180f, 0f));
                WireCollisionProxies(instance);
                targetRoots[index] = instance.transform;
            }

            RebindLaterStagePresentationIfPresent(scene, targetRoots);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Could not save Polygon17 Pistol calibration range.");
        }

        private static void RebindLaterStagePresentationIfPresent(
            Scene scene,
            Transform[] targetRoots)
        {
            Polygon17TargetGalleryController[] galleries =
                FindSceneComponents<Polygon17TargetGalleryController>(scene);
            if (galleries.Length == 0)
            {
                return;
            }

            Require(
                galleries.Length == 1,
                "Polygon17 must contain exactly one target gallery.");
            var serialized = new SerializedObject(galleries[0]);
            SetObjectArray(serialized, "targetRoots", targetRoots);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(galleries[0]);

            // Stage 18 predates pooled material presentation. If that later stage is
            // present, refresh its serialized source identities before saving the scene.
            ImpactLabStage24FeedbackSetup
                .RebindLoadedPolygonPresenterIfPresent(scene);
        }

        private static void WireCollisionProxies(GameObject targetRoot)
        {
            DeformableMesh[] deformables =
                targetRoot.GetComponentsInChildren<DeformableMesh>(true);
            Require(deformables.Length > 0, "Target has no DeformableMesh.");
            Collider[] colliders =
                targetRoot.GetComponentsInChildren<Collider>(true);
            for (int colliderIndex = 0;
                 colliderIndex < colliders.Length;
                 colliderIndex++)
            {
                Collider collider = colliders[colliderIndex];
                if (collider.GetComponentInParent<DeformableMesh>() != null)
                {
                    continue;
                }

                DeformableMesh nearest = deformables[0];
                float nearestDistance = float.MaxValue;
                Vector3 colliderCenter = collider.bounds.center;
                for (int meshIndex = 0;
                     meshIndex < deformables.Length;
                     meshIndex++)
                {
                    Renderer renderer =
                        deformables[meshIndex].GetComponent<Renderer>();
                    float distance = renderer != null
                        ? (renderer.bounds.center - colliderCenter).sqrMagnitude
                        : (deformables[meshIndex].transform.position -
                           colliderCenter).sqrMagnitude;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = deformables[meshIndex];
                    }
                }

                DeformationCollisionReceiver relay =
                    collider.GetComponent<DeformationCollisionReceiver>();
                if (relay == null)
                {
                    relay =
                        collider.gameObject.AddComponent<
                            DeformationCollisionReceiver>();
                }

                var serialized = new SerializedObject(relay);
                SetObject(serialized, "receiverBehaviour", nearest);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ValidateDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(PistolDefinitionPath);
            Require(
                definition.FireMode == WeaponFireMode.SemiAutomatic &&
                definition.PelletsPerShot == 1 &&
                definition.MagazineCapacity == 12 &&
                definition.MuzzleVfxPrefab != null &&
                definition.ShellEjectionPrefab != null &&
                definition.FireAudioClip != null &&
                definition.ReloadAudioClip != null &&
                definition.TryValidate(out _),
                "Detailed Pistol definition is incomplete.");
        }

        private static void ValidatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingle<PlayerWeaponViewmodel>(root);
                GameObject pistolSlot = viewmodel.GetSlotRoot(0);
                Require(
                    root.GetComponent<WeaponFeedbackPool>() != null &&
                    root.GetComponent<AudioSource>() != null &&
                    WeaponDefinition.FindNamedDescendant(
                        pistolSlot.transform,
                        "Muzzle") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        pistolSlot.transform,
                        "AimReference") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        pistolSlot.transform,
                        "MuzzleFlashAnchor") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        pistolSlot.transform,
                        "ShellEject") != null,
                    "Detailed Pistol sockets or feedback pool are missing.");
                Renderer[] renderers =
                    pistolSlot.GetComponentsInChildren<Renderer>(true);
                Require(renderers.Length > 0, "Pistol model has no renderer.");
                for (int index = 0; index < renderers.Length; index++)
                {
                    Require(
                        renderers[index].sharedMaterial != null,
                        "Pistol renderer has no material.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidatePolygonScene()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject range = GameObject.Find(CalibrationRootName);
            Require(range != null, "Polygon17 calibration range is missing.");
            Require(
                range.transform.childCount == TargetPrefabPaths.Length + 1,
                "Polygon17 must contain five Stage 18 targets and one fire point.");
            for (int index = 1; index < range.transform.childCount; index++)
            {
                Transform target = range.transform.GetChild(index);
                Require(
                    target.GetComponentsInChildren<DeformableMesh>(true).Length > 0,
                    "A Stage 18 target has no deformable receiver.");
                Collider[] colliders =
                    target.GetComponentsInChildren<Collider>(true);
                for (int colliderIndex = 0;
                     colliderIndex < colliders.Length;
                     colliderIndex++)
                {
                    Collider collider = colliders[colliderIndex];
                    Require(
                        collider.GetComponentInParent<DeformableMesh>() != null ||
                        collider.GetComponent<DeformationCollisionReceiver>() != null,
                        "A Stage 18 collision proxy has no explicit impact relay.");
                }
            }
            WeaponFeedbackPool[] feedback =
                FindSceneComponents<WeaponFeedbackPool>(scene);
            Require(
                feedback.Length == 1,
                "Polygon17 does not inherit exactly one Pistol feedback pool.");
        }

        private static T[] FindSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                count += roots[index].GetComponentsInChildren<T>(true).Length;
            }

            var result = new T[count];
            int write = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                T[] components = roots[index].GetComponentsInChildren<T>(true);
                Array.Copy(components, 0, result, write, components.Length);
                write += components.Length;
            }

            return result;
        }

        private static T RequireSingle<T>(GameObject root)
            where T : Component
        {
            T[] components = root.GetComponentsInChildren<T>(true);
            Require(
                components.Length == 1,
                "Expected exactly one " + typeof(T).Name + ".");
            return components[0];
        }

        private static T LoadRequired<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset != null, "Required asset is missing: " + path);
            return asset;
        }

        private static void SetObject(
            SerializedObject serialized,
            string propertyName,
            UnityEngine.Object value)
        {
            RequireProperty(serialized, propertyName).objectReferenceValue = value;
        }

        private static void SetObjectArray(
            SerializedObject serialized,
            string propertyName,
            UnityEngine.Object[] values)
        {
            SerializedProperty property =
                RequireProperty(serialized, propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue =
                    values[index];
            }
        }

        private static void SetFloat(
            SerializedObject serialized,
            string propertyName,
            float value)
        {
            RequireProperty(serialized, propertyName).floatValue = value;
        }

        private static void SetInteger(
            SerializedObject serialized,
            string propertyName,
            int value)
        {
            RequireProperty(serialized, propertyName).intValue = value;
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(
                property != null,
                serialized.targetObject.name +
                " is missing serialized field " +
                propertyName + ".");
            return property;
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
