using System;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent detailed SniperRifle pass. The approved candidate remains an immutable,
    /// render-only source; scope, procedural mechanism and range fixtures are first-party.
    /// </summary>
    public static class ImpactLabStage19SniperSetup
    {
        public const string PolygonRootName = "Stage19 Sniper Long Range";
        public const string PerformanceRootName =
            "Stage19 Sniper Thin Surface Lane";
        public const string ScopeRootName = "Sniper Scope Overlay";
        public const string MechanismRootName = "SniperMechanismRoot";
        public const string BoltHandleName = "ProceduralBoltHandle";
        public const string ThinProxyName = "Thin 2mm Swept Proxy";

        private const string SniperDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string SniperCandidatePath =
            "Assets/ImpactLab/Prefabs/Weapons/WPN_BoltActionSniper_Candidate.prefab";
        private const string ProjectilePrefabPath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab";
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string PerformanceScenePath =
            "Assets/ImpactLab/Scenes/PerformanceLab.unity";
        private const string SteelTargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
        private const string FlashPrefabPath =
            "Assets/ImpactLab/Content/Feedback/Stage24/Prefabs/VFX_Muzzle_Sniper.prefab";
        private const string ShellPrefabPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Prefabs/VFX_PistolShell.prefab";
        private const string FireAudioPath =
            "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_SniperFire.wav";
        private const string ReloadAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/assaultriflereload1.wav";
        private const string ScopeTexturePath =
            "Assets/ImpactLab/Content/Weapons/SniperRifle/UI/T_SniperScopeOverlay.png";
        private const string LaneMaterialPath =
            "Assets/ImpactLab/Content/Weapons/SniperRifle/Materials/MAT_SniperLane.mat";
        private const string ThinSteelMaterialPath =
            "Assets/ImpactLab/Content/Weapons/SniperRifle/Materials/MAT_SniperThinSteel.mat";
        private const string VisualOutputFolder = "work/stage19/visual";

        private static readonly Vector3 PolygonFiringMarkPosition =
            new Vector3(9f, 0.02f, -9f);
        private static readonly Vector3 PolygonTargetPosition =
            new Vector3(9f, 0f, 111f);
        private static readonly Vector3 ThinLaneFiringMarkPosition =
            new Vector3(-5.5f, 0.02f, -7f);
        private static readonly Vector3 ThinLaneTargetPosition =
            new Vector3(-5.5f, 0f, 5f);

        [MenuItem("Tools/Impact Lab/Stage 19/Build Detailed SniperRifle")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            RunForTests();
            Debug.Log("[ImpactLab] Stage 19 detailed SniperRifle authoring passed.");
        }

        public static void RunBatch()
        {
            try
            {
                RunForTests();
                Debug.Log("[ImpactLab] Stage 19 detailed SniperRifle authoring passed.");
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

        [MenuItem("Tools/Impact Lab/Stage 19/Capture Sniper Visual Audit")]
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

        public static void RunForTests()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                GuardPaths();
                EnsureFirstPartyPresentationAssets();
                ConfigureSniperProjectileFamily();
                ConfigureSniperDefinition();
                WirePlayerPrefab();
                ConfigurePolygonLongRange();
                ConfigurePerformanceThinSurface();
                AssetDatabase.SaveAssets();
                ValidateForTests();
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static void ValidateForTests()
        {
            ValidateDefinition();
            ValidateCandidateSource();
            ValidateProjectileFamily();
            ValidatePlayerPrefab();
            ValidatePolygonScene();
            ValidatePerformanceScene();
        }

        private static void GuardPaths()
        {
            string[] paths =
            {
                SniperDefinitionPath,
                PlayerPrefabPath,
                SniperCandidatePath,
                ProjectilePrefabPath,
                BootstrapScenePath,
                PolygonScenePath,
                PerformanceScenePath,
                SteelTargetPrefabPath,
                FlashPrefabPath,
                ShellPrefabPath,
                FireAudioPath,
                ReloadAudioPath,
                ScopeTexturePath,
                LaneMaterialPath,
                ThinSteelMaterialPath
            };
            for (int index = 0; index < paths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(paths[index]);
            }
        }

        private static void EnsureFirstPartyPresentationAssets()
        {
            CreateScopeTexture();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Require(unlit != null && lit != null, "Required URP shaders are missing.");
            LoadOrCreateMaterial(
                LaneMaterialPath,
                unlit,
                new Color(0.08f, 0.72f, 0.95f, 1f),
                emission: true);
            LoadOrCreateMaterial(
                ThinSteelMaterialPath,
                lit,
                new Color(0.19f, 0.25f, 0.29f, 1f),
                emission: false);
        }

        private static void CreateScopeTexture()
        {
            const int width = 960;
            const int height = 540;
            const float radius = 229f;
            const float feather = 5f;
            var texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                mipChain: false,
                linear: true);
            texture.name = "T_SniperScopeOverlay";
            var pixels = new Color32[width * height];
            float centerX = (width - 1) * 0.5f;
            float centerY = (height - 1) * 0.5f;
            for (int y = 0; y < height; y++)
            {
                float dy = y - centerY;
                for (int x = 0; x < width; x++)
                {
                    float dx = x - centerX;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 pixel;
                    if (distance < radius - feather)
                    {
                        bool crosshair =
                            (Mathf.Abs(dx) <= 0.75f && Mathf.Abs(dy) > 10f) ||
                            (Mathf.Abs(dy) <= 0.75f && Mathf.Abs(dx) > 10f);
                        bool tick =
                            (Mathf.Abs(Mathf.Abs(dx) - 58f) <= 1f &&
                             Mathf.Abs(dy) <= 6f) ||
                            (Mathf.Abs(Mathf.Abs(dy) - 58f) <= 1f &&
                             Mathf.Abs(dx) <= 6f);
                        pixel = crosshair || tick
                            ? new Color32(70, 220, 255, 225)
                            : new Color32(0, 0, 0, 0);
                    }
                    else if (distance <= radius + feather)
                    {
                        pixel = new Color32(0, 4, 7, 255);
                    }
                    else
                    {
                        pixel = new Color32(0, 4, 7, 250);
                    }

                    pixels[y * width + x] = pixel;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            Require(png != null && png.Length > 0, "Scope texture encoding failed.");

            ImpactLabPathGuard.EnsureParentDirectory(ScopeTexturePath);
            string absolutePath =
                ImpactLabPathGuard.ResolveProjectRelativePath(ScopeTexturePath);
            File.WriteAllBytes(absolutePath, png);
            AssetDatabase.ImportAsset(
                ScopeTexturePath,
                ImportAssetOptions.ForceSynchronousImport |
                ImportAssetOptions.ForceUpdate);
            TextureImporter importer =
                AssetImporter.GetAtPath(ScopeTexturePath) as TextureImporter;
            Require(importer != null, "Scope texture importer is missing.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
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
                material.SetColor("_EmissionColor", color * 2.5f);
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetFloat("_Metallic", 0.88f);
                material.SetFloat("_Smoothness", 0.72f);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigureSniperProjectileFamily()
        {
            GameObject projectile =
                PrefabUtility.LoadPrefabContents(ProjectilePrefabPath);
            Require(projectile != null, "Sniper projectile prefab could not be loaded.");
            try
            {
                TrailRenderer trail = projectile.GetComponent<TrailRenderer>();
                Require(trail != null, "Sniper projectile root trail is missing.");
                trail.time = 0.002f;
                trail.minVertexDistance = 0.01f;
                bool success;
                PrefabUtility.SaveAsPrefabAsset(
                    projectile,
                    ProjectilePrefabPath,
                    out success);
                Require(success, "Sniper projectile prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(projectile);
            }

            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ProjectilePool pool = RequireSingleSceneComponent<ProjectilePool>(scene);
            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            bool found = false;
            for (int index = 0; index < definitions.arraySize; index++)
            {
                SerializedProperty element =
                    definitions.GetArrayElementAtIndex(index);
                SerializedProperty archetype =
                    element.FindPropertyRelative("archetype");
                if (archetype == null ||
                    archetype.enumValueIndex !=
                    (int)ProjectileArchetype.SniperBullet)
                {
                    continue;
                }

                element.FindPropertyRelative("physicalRadiusMeters").floatValue =
                    0.0025f;
                element.FindPropertyRelative("requestedImpactRadiusMeters").floatValue =
                    0.11f;
                found = true;
                break;
            }

            Require(found, "Bootstrap Sniper projectile family is missing.");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Bootstrap Sniper projectile family could not be saved.");
        }

        private static void ConfigureSniperDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(SniperDefinitionPath);
            var serialized = new SerializedObject(definition);
            SetEnum(serialized, "fireMode", (int)WeaponFireMode.SemiAutomatic);
            SetFloat(serialized, "roundsPerMinute", 40f);
            SetInteger(serialized, "magazineCapacity", 5);
            SetInteger(serialized, "reserveRounds", 25);
            SetFloat(serialized, "reloadDurationSeconds", 2.35f);
            SetFloat(serialized, "equipDurationSeconds", 0.34f);
            SetFloat(serialized, "muzzleVelocityMetersPerSecond", 900f);
            SetFloat(serialized, "projectileMassKilograms", 0.0113f);
            SetFloat(serialized, "gravityScale", 1f);
            SetFloat(serialized, "linearDragPerSecond", 0.001f);
            SetFloat(serialized, "maximumLifetimeSeconds", 4f);
            SetFloat(serialized, "maximumRangeMeters", 1500f);
            SetFloat(serialized, "requestedImpactRadiusMeters", 0.11f);
            SetInteger(serialized, "pelletsPerShot", 1);
            SetFloat(serialized, "spreadHalfAngleDegrees", 0.02f);
            SetEnum(
                serialized,
                "spreadSeedPolicy",
                (int)SpreadSeedPolicy.StableWeaponSequence);
            SetFloat(serialized, "deformationEnergyMultiplier", 1f);
            SetFloat(serialized, "deformationRadiusMultiplier", 1f);
            SetFloat(serialized, "recoilDistanceMeters", 0.072f);
            SetFloat(serialized, "recoilPitchDegrees", 11f);
            SetFloat(serialized, "recoilReturnMetersPerSecond", 0.42f);
            SetFloat(serialized, "swayDistanceMeters", 0.0035f);
            SetFloat(serialized, "swayRotationDegrees", 0.75f);
            SetFloat(serialized, "swayResponsePerSecond", 8.5f);
            SetFloat(serialized, "aimFieldOfViewDegrees", 24f);
            SetFloat(serialized, "aimTransitionSeconds", 0.22f);
            SetEnum(
                serialized,
                "aimPresentationMode",
                (int)WeaponAimPresentationMode.ScopeOverlay);
            SetFloat(serialized, "cameraRecoilPitchDegrees", 5.2f);
            SetFloat(
                serialized,
                "cameraRecoilRecoveryDegreesPerSecond",
                8f);
            SetBoolean(serialized, "usesProceduralBolt", true);
            SetFloat(serialized, "boltTravelMeters", 0.075f);
            SetFloat(serialized, "boltLiftDegrees", 55f);
            SetObject(
                serialized,
                "muzzleVfxPrefab",
                LoadRequired<GameObject>(FlashPrefabPath));
            SetObject(
                serialized,
                "shellEjectionPrefab",
                LoadRequired<GameObject>(ShellPrefabPath));
            SetFloat(serialized, "shellLifetimeSeconds", 0.9f);
            SetFloat(serialized, "shellEjectionSpeedMetersPerSecond", 2.4f);
            SetFloat(serialized, "shellEjectionUpSpeedMetersPerSecond", 1.1f);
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
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                WeaponController controller =
                    RequireSingleComponent<WeaponController>(root);
                FirstPersonPlayerController playerController =
                    RequireSingleComponent<FirstPersonPlayerController>(root);
                GameObject sniperSlot = viewmodel.GetSlotRoot(2);
                Require(sniperSlot != null, "Sniper inventory slot is missing.");
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");

                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    sniperSlot.transform,
                    "Muzzle");
                Require(muzzle != null, "Sniper Muzzle is missing.");
                Transform flashAnchor = WeaponDefinition.FindNamedDescendant(
                    sniperSlot.transform,
                    "MuzzleFlashAnchor");
                if (flashAnchor == null)
                {
                    var anchorObject = new GameObject("MuzzleFlashAnchor");
                    anchorObject.transform.SetParent(muzzle, false);
                    flashAnchor = anchorObject.transform;
                }

                flashAnchor.localPosition = Vector3.zero;
                flashAnchor.localRotation = Quaternion.identity;
                flashAnchor.localScale = Vector3.one;
                flashAnchor.gameObject.layer = weaponLayer;

                CreateProceduralBolt(sniperSlot, weaponLayer);
                WeaponScopeOverlay scope = CreateScopeOverlay(root);
                var serializedController = new SerializedObject(controller);
                SetObject(serializedController, "playerController", playerController);
                SetObject(serializedController, "scopeOverlay", scope);
                serializedController.ApplyModifiedPropertiesWithoutUndo();

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(success, "Detailed Sniper player prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void CreateProceduralBolt(
            GameObject sniperSlot,
            int weaponLayer)
        {
            Transform existing = WeaponDefinition.FindNamedDescendant(
                sniperSlot.transform,
                MechanismRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            Renderer sourceRenderer =
                sniperSlot.GetComponentInChildren<Renderer>(includeInactive: true);
            Require(
                sourceRenderer != null && sourceRenderer.sharedMaterial != null,
                "Sniper source material is missing.");
            Material material = sourceRenderer.sharedMaterial;

            var mechanismRoot = new GameObject(MechanismRootName);
            mechanismRoot.layer = weaponLayer;
            mechanismRoot.transform.SetParent(sniperSlot.transform, false);
            mechanismRoot.transform.localPosition = Vector3.zero;
            mechanismRoot.transform.localRotation = Quaternion.identity;

            var handle = new GameObject(BoltHandleName);
            handle.layer = weaponLayer;
            handle.transform.SetParent(mechanismRoot.transform, false);
            handle.transform.localPosition = new Vector3(0.052f, 0.081f, 0.135f);
            handle.transform.localRotation = Quaternion.identity;

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "BoltStem";
            stem.layer = weaponLayer;
            UnityEngine.Object.DestroyImmediate(stem.GetComponent<Collider>());
            stem.transform.SetParent(handle.transform, false);
            stem.transform.localPosition = new Vector3(0.028f, 0f, 0f);
            stem.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            stem.transform.localScale = new Vector3(0.006f, 0.028f, 0.006f);
            stem.GetComponent<Renderer>().sharedMaterial = material;

            GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "BoltKnob";
            knob.layer = weaponLayer;
            UnityEngine.Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.transform.SetParent(handle.transform, false);
            knob.transform.localPosition = new Vector3(0.058f, 0f, 0f);
            knob.transform.localRotation = Quaternion.identity;
            knob.transform.localScale = Vector3.one * 0.017f;
            knob.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static WeaponScopeOverlay CreateScopeOverlay(GameObject playerRoot)
        {
            Transform existing = FindDirectChild(playerRoot.transform, ScopeRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var scopeObject = new GameObject(
                ScopeRootName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup),
                typeof(WeaponScopeOverlay));
            scopeObject.transform.SetParent(playerRoot.transform, false);
            Canvas canvas = scopeObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            CanvasScaler scaler = scopeObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = scopeObject.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var imageObject = new GameObject(
                "Scope Vignette And Reticle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            imageObject.transform.SetParent(scopeObject.transform, false);
            RectTransform imageRect = imageObject.GetComponent<RectTransform>();
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            Image image = imageObject.GetComponent<Image>();
            image.sprite = LoadRequired<Sprite>(ScopeTexturePath);
            image.color = Color.white;
            image.raycastTarget = false;
            image.maskable = false;

            WeaponScopeOverlay scope =
                scopeObject.GetComponent<WeaponScopeOverlay>();
            var serialized = new SerializedObject(scope);
            SetObject(serialized, "canvasGroup", group);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return scope;
        }

        private static void ConfigurePolygonLongRange()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            DestroySceneRootIfPresent(scene, PolygonRootName);
            var root = new GameObject(PolygonRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material laneMaterial = LoadRequired<Material>(LaneMaterialPath);

            GameObject firingMark = CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                "Firing Mark 120m",
                root.transform,
                PolygonFiringMarkPosition,
                new Vector3(1.15f, 0.025f, 1.15f),
                laneMaterial);
            firingMark.transform.rotation = Quaternion.identity;
            var aimOrigin = new GameObject("Aim Origin");
            aimOrigin.transform.SetParent(root.transform, false);
            aimOrigin.transform.position =
                PolygonFiringMarkPosition + Vector3.up * 1.58f;

            for (int distance = 20; distance <= 100; distance += 20)
            {
                CreateRenderOnlyPrimitive(
                    PrimitiveType.Cube,
                    "Lane Marker " + distance + "m",
                    root.transform,
                    new Vector3(
                        PolygonFiringMarkPosition.x,
                        0.025f,
                        PolygonFiringMarkPosition.z + distance),
                    new Vector3(0.85f, 0.02f, 0.09f),
                    laneMaterial);
            }

            GameObject target = InstantiateTarget(
                scene,
                root.transform,
                "Long Range Steel Target",
                PolygonTargetPosition);
            WireCollisionProxies(target);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Polygon17 Sniper long range could not be saved.");
        }

        private static void ConfigurePerformanceThinSurface()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            DestroySceneRootIfPresent(scene, PerformanceRootName);
            var root = new GameObject(PerformanceRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material laneMaterial = LoadRequired<Material>(LaneMaterialPath);
            Material steelMaterial = LoadRequired<Material>(ThinSteelMaterialPath);

            CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                "Thin Lane Firing Mark",
                root.transform,
                ThinLaneFiringMarkPosition,
                new Vector3(0.8f, 0.02f, 0.8f),
                laneMaterial);
            GameObject target = InstantiateTarget(
                scene,
                root.transform,
                "Thin Surface Steel Target",
                ThinLaneTargetPosition);
            DeformableMesh receiver =
                RequireFirstDeformable(target);
            Collider[] inheritedColliders =
                target.GetComponentsInChildren<Collider>(includeInactive: true);
            for (int index = 0; index < inheritedColliders.Length; index++)
            {
                inheritedColliders[index].enabled = false;
            }

            Bounds visualBounds = CalculateRendererBounds(target);
            float width = Mathf.Clamp(visualBounds.size.x, 0.5f, 3.5f);
            float height = Mathf.Clamp(visualBounds.size.y, 0.5f, 3.5f);
            var proxy = new GameObject(ThinProxyName);
            proxy.transform.SetParent(root.transform, false);
            proxy.transform.position = new Vector3(
                visualBounds.center.x,
                visualBounds.center.y,
                visualBounds.min.z - 0.002f);
            proxy.transform.rotation = Quaternion.identity;
            proxy.transform.localScale = Vector3.one;
            BoxCollider box = proxy.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(width, height, 0.002f);
            DeformationCollisionReceiver relay =
                proxy.AddComponent<DeformationCollisionReceiver>();
            var serializedRelay = new SerializedObject(relay);
            SetObject(serializedRelay, "receiverBehaviour", receiver);
            serializedRelay.ApplyModifiedPropertiesWithoutUndo();

            GameObject visual = CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Thin Surface Visual",
                proxy.transform,
                proxy.transform.position,
                new Vector3(width, height, 0.002f),
                steelMaterial);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(width, height, 0.002f);

            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "PerformanceLab Sniper thin surface could not be saved.");
        }

        private static GameObject InstantiateTarget(
            Scene scene,
            Transform parent,
            string name,
            Vector3 position)
        {
            GameObject prefab = LoadRequired<GameObject>(SteelTargetPrefabPath);
            GameObject instance =
                (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Require(instance != null, "Steel target could not be instantiated.");
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.SetPositionAndRotation(
                position,
                Quaternion.Euler(0f, 180f, 0f));
            return instance;
        }

        private static GameObject CreateRenderOnlyPrimitive(
            PrimitiveType primitiveType,
            string name,
            Transform parent,
            Vector3 worldPosition,
            Vector3 scale,
            Material material)
        {
            GameObject primitive = GameObject.CreatePrimitive(primitiveType);
            primitive.name = name;
            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            primitive.transform.SetParent(parent, worldPositionStays: true);
            primitive.transform.position = worldPosition;
            primitive.transform.rotation = Quaternion.identity;
            primitive.transform.localScale = scale;
            Renderer renderer = primitive.GetComponent<Renderer>();
            Require(renderer != null, name + " renderer is missing.");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return primitive;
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

        private static Bounds CalculateRendererBounds(GameObject root)
        {
            Renderer[] renderers =
                root.GetComponentsInChildren<Renderer>(includeInactive: true);
            Require(renderers.Length > 0, "Target has no renderer bounds.");
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }

            return bounds;
        }

        private static DeformableMesh RequireFirstDeformable(GameObject root)
        {
            DeformableMesh[] deformables =
                root.GetComponentsInChildren<DeformableMesh>(includeInactive: true);
            Require(deformables.Length > 0, "Target has no deformable receiver.");
            return deformables[0];
        }

        private static void ValidateDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(SniperDefinitionPath);
            Require(
                definition.FireMode == WeaponFireMode.SemiAutomatic &&
                Mathf.Approximately(definition.RoundsPerMinute, 40f) &&
                definition.MagazineCapacity == 5 &&
                definition.ReserveRounds == 25 &&
                Mathf.Approximately(definition.ReloadDurationSeconds, 2.35f) &&
                Mathf.Approximately(
                    definition.MuzzleVelocityMetersPerSecond,
                    900f) &&
                Mathf.Approximately(definition.RequestedImpactRadiusMeters, 0.11f) &&
                definition.PelletsPerShot == 1 &&
                Mathf.Approximately(definition.SpreadHalfAngleDegrees, 0.02f) &&
                definition.AimPresentationMode ==
                    WeaponAimPresentationMode.ScopeOverlay &&
                definition.UsesProceduralBolt &&
                definition.MuzzleVfxPrefab != null &&
                definition.ShellEjectionPrefab != null &&
                definition.FireAudioClip != null &&
                definition.ReloadAudioClip != null &&
                definition.TryValidate(out _),
                "Detailed Sniper definition is incomplete.");
        }

        private static void ValidateCandidateSource()
        {
            GameObject source = LoadRequired<GameObject>(SniperCandidatePath);
            Require(
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    BoltHandleName) == null &&
                source.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                source.GetComponentsInChildren<Collider>(true).Length == 0 &&
                source.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                source.GetComponentsInChildren<Animator>(true).Length == 0,
                "Approved Sniper candidate source was mutated.");
        }

        private static void ValidateProjectileFamily()
        {
            GameObject projectile =
                PrefabUtility.LoadPrefabContents(ProjectilePrefabPath);
            try
            {
                TrailRenderer trail = projectile.GetComponent<TrailRenderer>();
                Transform visual = projectile.transform.Find("Visual_ZForward");
                Require(
                    trail != null &&
                    Mathf.Approximately(trail.time, 0.002f) &&
                    visual != null &&
                    visual.localScale.z > 0.0025f,
                    "Sniper projectile visual/tracer is not readable or bounded.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(projectile);
            }

            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ProjectilePool pool = RequireSingleSceneComponent<ProjectilePool>(scene);
            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            bool found = false;
            for (int index = 0; index < definitions.arraySize; index++)
            {
                SerializedProperty element =
                    definitions.GetArrayElementAtIndex(index);
                SerializedProperty archetype =
                    element.FindPropertyRelative("archetype");
                if (archetype != null &&
                    archetype.enumValueIndex ==
                    (int)ProjectileArchetype.SniperBullet)
                {
                    found =
                        Mathf.Approximately(
                            element.FindPropertyRelative("physicalRadiusMeters")
                                .floatValue,
                            0.0025f) &&
                        Mathf.Approximately(
                            element.FindPropertyRelative(
                                    "requestedImpactRadiusMeters")
                                .floatValue,
                            0.11f);
                    break;
                }
            }

            Require(found, "Bootstrap Sniper physical family is not Stage 19 tuned.");
        }

        private static void ValidatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded for validation.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                WeaponController controller =
                    RequireSingleComponent<WeaponController>(root);
                WeaponScopeOverlay[] scopes =
                    root.GetComponentsInChildren<WeaponScopeOverlay>(true);
                Require(
                    scopes.Length == 1 &&
                    controller.ScopeOverlay == scopes[0] &&
                    root.GetComponentsInChildren<Camera>(true).Length == 2 &&
                    root.GetComponentsInChildren<AudioListener>(true).Length == 1 &&
                    scopes[0].GetComponent<Canvas>() != null &&
                    scopes[0].GetComponent<Canvas>().renderMode ==
                        RenderMode.ScreenSpaceOverlay &&
                    scopes[0].GetComponent<GraphicRaycaster>() == null &&
                    scopes[0].GetComponentsInChildren<Camera>(true).Length == 0 &&
                    scopes[0].GetComponentsInChildren<AudioListener>(true).Length ==
                        0,
                    "Sniper scope adds an invalid render or interaction path.");
                Graphic[] graphics = scopes[0].GetComponentsInChildren<Graphic>(true);
                Require(graphics.Length > 0, "Scope overlay graphic is missing.");
                for (int index = 0; index < graphics.Length; index++)
                {
                    Require(
                        !graphics[index].raycastTarget,
                        "Scope overlay must not capture UI input.");
                }

                GameObject slot = viewmodel.GetSlotRoot(2);
                Require(
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "Muzzle") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "AimReference") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "ShellEject") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "MuzzleFlashAnchor") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        BoltHandleName) != null &&
                    slot.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Animator>(true).Length == 0,
                    "Detailed Sniper slot is missing a socket or contains physics.");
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
            GameObject root = FindSceneRoot(scene, PolygonRootName);
            Require(root != null, "Polygon17 Sniper long range is missing.");
            Transform mark = FindDirectChild(root.transform, "Firing Mark 120m");
            Transform aimOrigin = FindDirectChild(root.transform, "Aim Origin");
            Transform target =
                FindDirectChild(root.transform, "Long Range Steel Target");
            Require(
                mark != null &&
                aimOrigin != null &&
                target != null &&
                Mathf.Approximately(
                    target.position.z - mark.position.z,
                    120f) &&
                target.GetComponentsInChildren<DeformableMesh>(true).Length > 0,
                "Polygon17 Sniper lane is not a factual 120 metre lane.");
        }

        private static void ValidatePerformanceScene()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            GameObject root = FindSceneRoot(scene, PerformanceRootName);
            Require(root != null, "PerformanceLab Sniper thin lane is missing.");
            Transform proxyTransform = FindDirectChild(root.transform, ThinProxyName);
            Require(proxyTransform != null, "Thin swept proxy is missing.");
            BoxCollider proxy = proxyTransform.GetComponent<BoxCollider>();
            DeformationCollisionReceiver relay =
                proxyTransform.GetComponent<DeformationCollisionReceiver>();
            Require(
                proxy != null &&
                Mathf.Approximately(proxy.size.z, 0.002f) &&
                proxyTransform.localScale == Vector3.one &&
                relay != null &&
                proxyTransform.GetComponent<Rigidbody>() == null &&
                proxyTransform.GetComponent<MeshCollider>() == null,
                "PerformanceLab thin proxy must be a static 2 mm primitive relay.");
        }

        private static void CaptureVisualAudit()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ValidateForTests();
                Scene scene = EditorSceneManager.OpenScene(
                    PolygonScenePath,
                    OpenSceneMode.Single);
                FirstPersonCameraRig rig =
                    RequireSingleSceneComponent<FirstPersonCameraRig>(scene);
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleSceneComponent<PlayerWeaponViewmodel>(scene);
                WeaponScopeOverlay scope =
                    RequireSingleSceneComponent<WeaponScopeOverlay>(scene);
                Require(
                    rig.ConfigureAndValidate(),
                    "Camera rig could not be configured for Stage 19 visual audit.");
                GameObject range = FindSceneRoot(scene, PolygonRootName);
                Transform mark =
                    FindDirectChild(range.transform, "Firing Mark 120m");
                Transform target =
                    FindDirectChild(range.transform, "Long Range Steel Target");
                Bounds targetBounds = CalculateRendererBounds(target.gameObject);

                Transform playerRoot = rig.transform;
                playerRoot.SetPositionAndRotation(
                    new Vector3(mark.position.x, 0.05f, mark.position.z),
                    Quaternion.identity);
                Quaternion aimRotation = Quaternion.LookRotation(
                    targetBounds.center - rig.WorldCamera.transform.position,
                    Vector3.up);
                rig.WorldCamera.transform.rotation = aimRotation;
                rig.WeaponCamera.transform.rotation = aimRotation;

                WeaponDefinition definition =
                    LoadRequired<WeaponDefinition>(SniperDefinitionPath);
                Require(
                    viewmodel.SetSelectedSlot(2),
                    "Sniper slot could not be selected for visual audit.");
                viewmodel.ApplyDefinition(definition);
                viewmodel.SetOperationState(WeaponState.Idle, 1f);
                viewmodel.SetAiming(false);
                viewmodel.SetScopeOccluded(false);
                viewmodel.TickPresentation(1f);
                scope.SetPresentation(visible: false, alpha: 0f);
                rig.WorldCamera.fieldOfView = 68f;
                rig.WeaponCamera.fieldOfView = 52f;

                string hipPath =
                    VisualOutputFolder + "/sniper_hip_polygon17.png";
                ImpactLabPathGuard.EnsureParentDirectory(hipPath);
                RenderCamera(
                    rig.WorldCamera,
                    ImpactLabPathGuard.ResolveProjectRelativePath(hipPath));

                Canvas scopeCanvas = scope.GetComponent<Canvas>();
                scopeCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                scopeCanvas.worldCamera = rig.WorldCamera;
                scopeCanvas.planeDistance = 0.35f;
                viewmodel.SetAiming(true);
                viewmodel.TickPresentation(1f);
                viewmodel.SetScopeOccluded(true);
                scope.SetPresentation(visible: true, alpha: 1f);
                rig.WorldCamera.fieldOfView = definition.AimFieldOfViewDegrees;
                rig.WeaponCamera.fieldOfView =
                    52f * definition.AimFieldOfViewDegrees / 68f;

                string scopePath =
                    VisualOutputFolder + "/sniper_scope_polygon17.png";
                ImpactLabPathGuard.EnsureParentDirectory(scopePath);
                RenderCamera(
                    rig.WorldCamera,
                    ImpactLabPathGuard.ResolveProjectRelativePath(scopePath));

                scope.SetPresentation(visible: false, alpha: 0f);
                viewmodel.SetScopeOccluded(false);
                scopeCanvas.worldCamera = null;
                scopeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                Scene performanceScene = EditorSceneManager.OpenScene(
                    PerformanceScenePath,
                    OpenSceneMode.Single);
                FirstPersonCameraRig performanceRig =
                    RequireSingleSceneComponent<FirstPersonCameraRig>(
                        performanceScene);
                PlayerWeaponViewmodel performanceViewmodel =
                    RequireSingleSceneComponent<PlayerWeaponViewmodel>(
                        performanceScene);
                WeaponScopeOverlay performanceScope =
                    RequireSingleSceneComponent<WeaponScopeOverlay>(
                        performanceScene);
                Require(
                    performanceRig.ConfigureAndValidate(),
                    "PerformanceLab camera rig could not be configured for " +
                    "Stage 19 visual audit.");

                GameObject thinLane =
                    FindSceneRoot(performanceScene, PerformanceRootName);
                Require(
                    thinLane != null,
                    "PerformanceLab Stage 19 thin surface lane is missing.");
                Transform thinMark = FindDirectChild(
                    thinLane.transform,
                    "Thin Lane Firing Mark");
                Transform thinTarget = FindDirectChild(
                    thinLane.transform,
                    "Thin Surface Steel Target");
                Transform thinProxy = FindDirectChild(
                    thinLane.transform,
                    ThinProxyName);
                Require(
                    thinMark != null &&
                    thinTarget != null &&
                    thinProxy != null,
                    "PerformanceLab visual audit requires the firing mark, " +
                    "steel target and 2 mm swept proxy.");

                GameObject collisionRamDemo = FindSceneRoot(
                    performanceScene,
                    "Stage13 Collision Ram Demo");
                if (collisionRamDemo != null)
                {
                    collisionRamDemo.SetActive(false);
                }

                performanceScope.SetPresentation(
                    visible: false,
                    alpha: 0f);
                performanceViewmodel.SetScopeOccluded(true);
                performanceRig.WorldCamera.fieldOfView = 58f;
                performanceRig.WeaponCamera.fieldOfView = 52f;
                Bounds thinLaneBounds =
                    CalculateRendererBounds(thinLane);
                FrameCameraToBounds(
                    performanceRig.WorldCamera,
                    thinLaneBounds,
                    new Vector3(0.9f, 0.24f, -1f),
                    padding: 1.1f);
                performanceRig.WeaponCamera.transform.SetPositionAndRotation(
                    performanceRig.WorldCamera.transform.position,
                    performanceRig.WorldCamera.transform.rotation);

                string thinLanePath =
                    VisualOutputFolder +
                    "/sniper_thin_surface_performance_lab.png";
                ImpactLabPathGuard.EnsureParentDirectory(thinLanePath);
                RenderCamera(
                    performanceRig.WorldCamera,
                    ImpactLabPathGuard.ResolveProjectRelativePath(
                        thinLanePath));

                Debug.Log(
                    "[ImpactLab] Stage 19 visual audit rendered to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(
                        VisualOutputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void FrameCameraToBounds(
            Camera camera,
            Bounds bounds,
            Vector3 cameraDirection,
            float padding)
        {
            Require(camera != null, "Visual audit camera is missing.");
            Require(
                bounds.extents.sqrMagnitude > 0.000001f,
                "Visual audit bounds are empty.");
            Require(
                cameraDirection.sqrMagnitude > 0.000001f,
                "Visual audit camera direction is invalid.");

            Vector3 direction = cameraDirection.normalized;
            float radius = Mathf.Max(0.5f, bounds.extents.magnitude);
            float verticalHalfAngle =
                Mathf.Clamp(camera.fieldOfView, 1f, 179f) *
                Mathf.Deg2Rad *
                0.5f;
            const float outputAspect = 1280f / 720f;
            float horizontalHalfAngle = Mathf.Atan(
                Mathf.Tan(verticalHalfAngle) * outputAspect);
            float limitingHalfAngle =
                Mathf.Min(verticalHalfAngle, horizontalHalfAngle);
            float distance =
                radius /
                Mathf.Sin(Mathf.Max(0.01f, limitingHalfAngle)) *
                Mathf.Max(1f, padding);
            Vector3 position = bounds.center + direction * distance;
            camera.transform.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(bounds.center - position, Vector3.up));
            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.03f);
            camera.farClipPlane = Mathf.Max(
                camera.farClipPlane,
                distance + radius * 3f);
        }

        private static void RenderCamera(Camera camera, string absoluteOutputPath)
        {
            var renderTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32)
            {
                name = "Stage19_SniperPreview_RT",
                antiAliasing = 1
            };
            var texture = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = renderTexture;
                renderTexture.Create();
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(
                    new Rect(0f, 0f, 1280f, 720f),
                    0,
                    0);
                texture.Apply(
                    updateMipmaps: false,
                    makeNoLongerReadable: false);
                File.WriteAllBytes(absoluteOutputPath, texture.EncodeToPNG());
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

        private static void DestroySceneRootIfPresent(Scene scene, string name)
        {
            GameObject existing = FindSceneRoot(scene, name);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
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

        private static Transform FindDirectChild(Transform root, string name)
        {
            for (int index = 0; index < root.childCount; index++)
            {
                Transform child = root.GetChild(index);
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        private static T RequireSingleComponent<T>(GameObject root)
            where T : Component
        {
            T[] components = root.GetComponentsInChildren<T>(true);
            Require(
                components.Length == 1,
                "Expected exactly one " + typeof(T).Name + ".");
            return components[0];
        }

        private static T RequireSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            T found = null;
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                T[] components = roots[index].GetComponentsInChildren<T>(true);
                count += components.Length;
                if (components.Length > 0)
                {
                    found = components[0];
                }
            }

            Require(count == 1, "Expected exactly one scene " + typeof(T).Name + ".");
            return found;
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

        private static void SetEnum(
            SerializedObject serialized,
            string propertyName,
            int value)
        {
            RequireProperty(serialized, propertyName).enumValueIndex = value;
        }

        private static void SetBoolean(
            SerializedObject serialized,
            string propertyName,
            bool value)
        {
            RequireProperty(serialized, propertyName).boolValue = value;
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

        private static void RestoreSceneSetup(SceneSetup[] previousSetup)
        {
            if (previousSetup != null && previousSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
            }
            else
            {
                EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single);
            }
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
