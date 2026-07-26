using System;
using System.Globalization;
using System.IO;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent Pump Shotgun content pass. The approved Quaternius candidate remains an
    /// immutable render-only source; sockets, the procedural pump sleeve and both range fixtures
    /// are authored as first-party overrides.
    /// </summary>
    public static class ImpactLabStage20ShotgunSetup
    {
        public const string PolygonRootName = "Stage20 Shotgun Pattern Range";
        public const string PerformanceRootName = "Stage20 Shotgun Batch Lane";
        public const string MechanismRootName = "ShotgunMechanismRoot";
        public const string PumpHandleName = "ProceduralPumpHandle";
        public const string PerformanceTargetName = "Shotgun Batch Steel Target";

        public const float PelletVisualDiameterMeters = 0.012f;
        public const float PelletTrailTimeSeconds = 0.025f;
        public const float PelletTrailStartWidthMeters = 0.0045f;
        public const float PelletTrailEndWidthMeters = 0.0005f;
        public const float PelletTrailMinimumVertexDistanceMeters = 0.006f;
        public const float PelletTrailStartAlpha = 0.46f;
        public const float PelletPhysicalRadiusMeters = 0.003f;

        private const int PelletPrewarmCapacity = 64;
        private const float PelletMassKilograms = 0.0032f;
        private const float PelletGravityScale = 1f;
        private const float PelletLinearDragPerSecond = 0.035f;
        private const float PelletMaximumLifetimeSeconds = 0.55f;
        private const float PelletMaximumRangeMeters = 45f;
        private const float PelletRequestedImpactRadiusMeters = 0.045f;
        private const int ShotgunSlotIndex = 1;
        private const int PerShellReloadModeValue = 1;
        private const uint PerformanceTargetIdBase = 20020u;
        private const uint PerformanceExternalTargetIdBase = 21000u;
        private const float PatternSpreadDegrees = 2.75f;
        private const float PolygonRangeMeters = 15f;
        private const float PerformanceRangeMeters = 12f;

        private const string ShotgunDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string ShotgunCandidatePath =
            "Assets/ImpactLab/Prefabs/Weapons/WPN_PumpShotgun_Candidate.prefab";
        private const string PelletPrefabPath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab";
        private const string PelletTrailMaterialPath =
            "Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPelletTrail.mat";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string PerformanceScenePath =
            "Assets/ImpactLab/Scenes/PerformanceLab.unity";
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string SteelTargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
        private const string FlashPrefabPath =
            "Assets/ImpactLab/Content/Feedback/Stage24/Prefabs/VFX_Muzzle_Shotgun.prefab";
        private const string ShellPrefabPath =
            "Assets/ImpactLab/Content/Weapons/Pistol/Prefabs/VFX_PistolShell.prefab";
        private const string FireAudioPath =
            "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_ShotgunFire.wav";
        private const string ReloadAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/shotguncock.wav";
        private const string WarmPolymerMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_WarmPolymer.mat";
        private const string SafetyAccentMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_SafetyAccent.mat";
        private const string LaneMaterialPath =
            "Assets/ImpactLab/Content/Weapons/PumpShotgun/Materials/MAT_ShotgunLane.mat";
        private const string Stage18PolygonRootName =
            "Stage18 Pistol Calibration Range";
        private const string Stage19PerformanceRootName =
            "Stage19 Sniper Thin Surface Lane";
        private const string Stage13PerformanceRootName =
            "Stage13 Collision Ram Demo";
        private const string VisualOutputFolder = "work/stage20/visual";

        private static readonly Vector3 PolygonFiringMarkPosition =
            new Vector3(0f, 0.02f, -5f);
        private static readonly Vector3 PolygonPatternCenterPosition =
            new Vector3(0f, 0.025f, 10f);
        private static readonly Vector3 PerformanceFiringMarkPosition =
            new Vector3(5.5f, 0.02f, -7f);
        private static readonly Vector3 PerformanceTargetPosition =
            new Vector3(5.5f, 0f, 5f);
        private static readonly Vector3 PumpRestLocalPosition =
            new Vector3(0f, -0.018f, 0.38f);

        [MenuItem("Tools/Impact Lab/Stage 20/Build Detailed Pump Shotgun")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            RunForTests();
            Debug.Log("[ImpactLab] Stage 20 detailed Pump Shotgun authoring passed.");
        }

        public static void RunBatch()
        {
            try
            {
                RunForTests();
                Debug.Log("[ImpactLab] Stage 20 detailed Pump Shotgun authoring passed.");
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

        [MenuItem("Tools/Impact Lab/Stage 20/Capture Shotgun Visual Audit")]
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
                string firstSignature = BuildAndValidatePass();
                string secondSignature = BuildAndValidatePass();
                Require(
                    string.Equals(
                        firstSignature,
                        secondSignature,
                        StringComparison.Ordinal),
                    "Stage 20 authoring is not semantically idempotent.");
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static void ValidateForTests()
        {
            GuardPaths();
            ValidateDefinition();
            ValidateCandidateSource();
            ValidatePelletVisual();
            ValidateBootstrapProjectileFamily();
            ValidatePlayerPrefab();
            ValidatePolygonScene();
            ValidatePerformanceScene();
        }

        private static string BuildAndValidatePass()
        {
            EnsureFirstPartyPresentationAssets();
            ConfigurePelletVisual();
            ConfigureBootstrapProjectileFamily();
            ConfigureShotgunDefinition();
            WirePlayerPrefab();
            ConfigurePolygonPatternRange();
            ConfigurePerformanceBatchLane();
            AssetDatabase.SaveAssets();
            ValidateForTests();
            return BuildSemanticSignature();
        }

        private static void GuardPaths()
        {
            string[] paths =
            {
                ShotgunDefinitionPath,
                PlayerPrefabPath,
                ShotgunCandidatePath,
                PelletPrefabPath,
                PelletTrailMaterialPath,
                PolygonScenePath,
                PerformanceScenePath,
                BootstrapScenePath,
                SteelTargetPrefabPath,
                FlashPrefabPath,
                ShellPrefabPath,
                FireAudioPath,
                ReloadAudioPath,
                WarmPolymerMaterialPath,
                SafetyAccentMaterialPath,
                LaneMaterialPath
            };
            for (int index = 0; index < paths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(paths[index]);
            }
        }

        private static void EnsureFirstPartyPresentationAssets()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Require(shader != null, "URP Unlit shader is unavailable.");
            ImpactLabPathGuard.EnsureParentDirectory(LaneMaterialPath);
            Material material =
                AssetDatabase.LoadAssetAtPath<Material>(LaneMaterialPath);
            if (material == null)
            {
                material = new Material(shader)
                {
                    name = "MAT_ShotgunLane"
                };
                AssetDatabase.CreateAsset(material, LaneMaterialPath);
            }

            Color color = new Color(1f, 0.42f, 0.07f, 1f);
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2.2f);
            }

            EditorUtility.SetDirty(material);
        }

        private static void ConfigurePelletVisual()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PelletPrefabPath);
            Require(root != null, "Shotgun pellet prefab could not be loaded.");
            try
            {
                TrailRenderer trail = root.GetComponent<TrailRenderer>();
                Transform visual = root.transform.Find("Visual_ZForward");
                Material trailMaterial =
                    LoadRequired<Material>(PelletTrailMaterialPath);
                Require(
                    trail != null &&
                    visual != null &&
                    trail.sharedMaterial == trailMaterial,
                    "Shotgun pellet requires a root trail and Visual_ZForward.");

                Color trailColor =
                    new Color(1f, 0.58f, 0.16f, PelletTrailStartAlpha);
                trail.time = PelletTrailTimeSeconds;
                trail.minVertexDistance = PelletTrailMinimumVertexDistanceMeters;
                trail.startWidth = PelletTrailStartWidthMeters;
                trail.endWidth = PelletTrailEndWidthMeters;
                trail.startColor = trailColor;
                trail.endColor = new Color(1f, 0.58f, 0.16f, 0f);
                trail.numCornerVertices = 1;
                trail.numCapVertices = 1;
                trail.emitting = false;
                trail.autodestruct = false;
                trail.Clear();

                if (trailMaterial.HasProperty("_BaseColor"))
                {
                    trailMaterial.SetColor("_BaseColor", trailColor);
                }

                if (trailMaterial.HasProperty("_Color"))
                {
                    trailMaterial.SetColor("_Color", trailColor);
                }

                EditorUtility.SetDirty(trailMaterial);

                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one * PelletVisualDiameterMeters;

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PelletPrefabPath, out success);
                Require(success, "Shotgun pellet prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureBootstrapProjectileFamily()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ProjectilePool pool = RequireSingleSceneComponent<ProjectilePool>(scene);
            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            SerializedProperty pelletDefinition = null;
            for (int index = 0; index < definitions.arraySize; index++)
            {
                SerializedProperty candidate =
                    definitions.GetArrayElementAtIndex(index);
                if (RequireRelative(candidate, "archetype").enumValueIndex !=
                    (int)ProjectileArchetype.ShotgunPellet)
                {
                    continue;
                }

                Require(
                    pelletDefinition == null,
                    "Bootstrap ProjectilePool contains duplicate ShotgunPellet families.");
                pelletDefinition = candidate;
            }

            Require(
                pelletDefinition != null,
                "Bootstrap ProjectilePool is missing the ShotgunPellet family.");
            RequireRelative(pelletDefinition, "visualPrefab").objectReferenceValue =
                LoadRequired<GameObject>(PelletPrefabPath);
            RequireRelative(pelletDefinition, "prewarmCapacity").intValue =
                PelletPrewarmCapacity;
            RequireRelative(pelletDefinition, "physicalRadiusMeters").floatValue =
                PelletPhysicalRadiusMeters;
            RequireRelative(pelletDefinition, "massKilograms").floatValue =
                PelletMassKilograms;
            RequireRelative(pelletDefinition, "gravityScale").floatValue =
                PelletGravityScale;
            RequireRelative(pelletDefinition, "linearDragPerSecond").floatValue =
                PelletLinearDragPerSecond;
            RequireRelative(pelletDefinition, "maximumLifetimeSeconds").floatValue =
                PelletMaximumLifetimeSeconds;
            RequireRelative(pelletDefinition, "maximumRangeMeters").floatValue =
                PelletMaximumRangeMeters;
            RequireRelative(
                pelletDefinition,
                "requestedImpactRadiusMeters").floatValue =
                PelletRequestedImpactRadiusMeters;
            RequireRelative(pelletDefinition, "impactKind").enumValueIndex =
                (int)ImpactKind.Pellet;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Bootstrap scene could not save the canonical ShotgunPellet family.");
        }

        private static void ConfigureShotgunDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(ShotgunDefinitionPath);
            var serialized = new SerializedObject(definition);

            SetLong(serialized, "stableId", 1702L);
            SetString(serialized, "displayName", "Pump Shotgun");
            SetEnum(serialized, "fireMode", (int)WeaponFireMode.SemiAutomatic);
            SetFloat(serialized, "roundsPerMinute", 70f);
            SetInteger(serialized, "magazineCapacity", 6);
            SetInteger(serialized, "reserveRounds", 30);
            SetEnum(serialized, "reloadMode", PerShellReloadModeValue);
            SetFloat(serialized, "reloadDurationSeconds", 0.62f);
            SetFloat(serialized, "equipDurationSeconds", 0.28f);
            SetEnum(
                serialized,
                "projectileArchetype",
                (int)ProjectileArchetype.ShotgunPellet);
            SetObject(
                serialized,
                "projectilePrefab",
                LoadRequired<GameObject>(PelletPrefabPath));
            SetObject(
                serialized,
                "viewmodelPrefab",
                LoadRequired<GameObject>(ShotgunCandidatePath));
            SetFloat(serialized, "muzzleVelocityMetersPerSecond", 320f);
            SetFloat(
                serialized,
                "projectileMassKilograms",
                PelletMassKilograms);
            SetFloat(serialized, "gravityScale", PelletGravityScale);
            SetFloat(
                serialized,
                "linearDragPerSecond",
                PelletLinearDragPerSecond);
            SetFloat(
                serialized,
                "maximumLifetimeSeconds",
                PelletMaximumLifetimeSeconds);
            SetFloat(
                serialized,
                "maximumRangeMeters",
                PelletMaximumRangeMeters);
            SetFloat(
                serialized,
                "requestedImpactRadiusMeters",
                PelletRequestedImpactRadiusMeters);
            SetInteger(serialized, "pelletsPerShot", 10);
            SetFloat(serialized, "spreadHalfAngleDegrees", PatternSpreadDegrees);
            SetEnum(
                serialized,
                "spreadSeedPolicy",
                (int)SpreadSeedPolicy.SimulationEvent);
            SetFloat(serialized, "deformationEnergyMultiplier", 0.72f);
            SetFloat(serialized, "deformationRadiusMultiplier", 0.9f);
            SetFloat(serialized, "recoilDistanceMeters", 0.09f);
            SetFloat(serialized, "recoilPitchDegrees", 13f);
            SetFloat(serialized, "recoilReturnMetersPerSecond", 0.48f);
            SetFloat(serialized, "swayDistanceMeters", 0.0065f);
            SetFloat(serialized, "swayRotationDegrees", 1.25f);
            SetFloat(serialized, "swayResponsePerSecond", 9.5f);
            SetFloat(serialized, "aimFieldOfViewDegrees", 56f);
            SetFloat(serialized, "aimTransitionSeconds", 0.13f);
            SetEnum(
                serialized,
                "aimPresentationMode",
                (int)WeaponAimPresentationMode.Standard);
            SetFloat(serialized, "cameraRecoilPitchDegrees", 3.8f);
            SetFloat(
                serialized,
                "cameraRecoilRecoveryDegreesPerSecond",
                13f);
            SetBoolean(serialized, "usesProceduralBolt", false);
            SetFloat(serialized, "boltTravelMeters", 0f);
            SetFloat(serialized, "boltLiftDegrees", 0f);
            SetBoolean(serialized, "usesProceduralPump", true);
            SetFloat(serialized, "pumpTravelMeters", 0.105f);
            SetObject(
                serialized,
                "muzzleVfxPrefab",
                LoadRequired<GameObject>(FlashPrefabPath));
            SetObject(
                serialized,
                "shellEjectionPrefab",
                LoadRequired<GameObject>(ShellPrefabPath));
            SetFloat(serialized, "shellLifetimeSeconds", 1f);
            SetFloat(
                serialized,
                "shellEjectionSpeedMetersPerSecond",
                1.55f);
            SetFloat(
                serialized,
                "shellEjectionUpSpeedMetersPerSecond",
                0.95f);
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
                GameObject shotgunSlot = viewmodel.GetSlotRoot(ShotgunSlotIndex);
                Require(
                    shotgunSlot != null,
                    "Pump Shotgun inventory slot is missing.");
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");

                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    shotgunSlot.transform,
                    "Muzzle");
                Require(muzzle != null, "Pump Shotgun Muzzle is missing.");
                Transform anchor = WeaponDefinition.FindNamedDescendant(
                    shotgunSlot.transform,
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
                anchor.gameObject.layer = weaponLayer;

                EnsureProceduralPump(shotgunSlot, weaponLayer);

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(success, "Detailed Pump Shotgun player prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureProceduralPump(
            GameObject shotgunSlot,
            int weaponLayer)
        {
            Material warmPolymer =
                LoadRequired<Material>(WarmPolymerMaterialPath);
            Material safetyAccent =
                LoadRequired<Material>(SafetyAccentMaterialPath);

            Transform mechanism = FindDirectChild(
                shotgunSlot.transform,
                MechanismRootName);
            if (mechanism == null)
            {
                var mechanismObject = new GameObject(MechanismRootName);
                mechanismObject.transform.SetParent(shotgunSlot.transform, false);
                mechanism = mechanismObject.transform;
            }

            mechanism.localPosition = Vector3.zero;
            mechanism.localRotation = Quaternion.identity;
            mechanism.localScale = Vector3.one;
            mechanism.gameObject.layer = weaponLayer;

            Transform handle = FindDirectChild(mechanism, PumpHandleName);
            if (handle == null)
            {
                var handleObject = new GameObject(PumpHandleName);
                handleObject.transform.SetParent(mechanism, false);
                handle = handleObject.transform;
            }

            handle.localPosition = PumpRestLocalPosition;
            handle.localRotation = Quaternion.identity;
            handle.localScale = Vector3.one;
            handle.gameObject.layer = weaponLayer;

            EnsurePrimitiveChild(
                handle,
                "PumpSleeve",
                PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.058f, 0.052f, 0.18f),
                warmPolymer,
                weaponLayer);
            EnsurePrimitiveChild(
                handle,
                "PumpSafetyBandRear",
                PrimitiveType.Cube,
                new Vector3(0f, 0f, -0.073f),
                new Vector3(0.061f, 0.055f, 0.009f),
                safetyAccent,
                weaponLayer);
            EnsurePrimitiveChild(
                handle,
                "PumpSafetyBandFront",
                PrimitiveType.Cube,
                new Vector3(0f, 0f, 0.073f),
                new Vector3(0.061f, 0.055f, 0.009f),
                safetyAccent,
                weaponLayer);

            SetLayerRecursively(mechanism.gameObject, weaponLayer);
        }

        private static GameObject EnsurePrimitiveChild(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            int layer)
        {
            Transform existing = FindDirectChild(parent, name);
            GameObject primitive;
            if (existing == null ||
                existing.GetComponent<MeshFilter>() == null ||
                existing.GetComponent<MeshRenderer>() == null)
            {
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                primitive = GameObject.CreatePrimitive(primitiveType);
                primitive.name = name;
                primitive.transform.SetParent(parent, false);
            }
            else
            {
                primitive = existing.gameObject;
            }

            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            primitive.layer = layer;
            primitive.transform.localPosition = localPosition;
            primitive.transform.localRotation = Quaternion.identity;
            primitive.transform.localScale = localScale;
            MeshRenderer renderer = primitive.GetComponent<MeshRenderer>();
            Require(renderer != null, name + " renderer is missing.");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return primitive;
        }

        private static void ConfigurePolygonPatternRange()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            Require(
                FindSceneRoot(scene, Stage18PolygonRootName) != null,
                "Polygon17 Stage 18 target row is required for the Shotgun range.");
            DestroySceneRootIfPresent(scene, PolygonRootName);

            var root = new GameObject(PolygonRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material laneMaterial = LoadRequired<Material>(LaneMaterialPath);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                "Shotgun Firing Mark 15m",
                root.transform,
                PolygonFiringMarkPosition,
                new Vector3(0.9f, 0.02f, 0.9f),
                laneMaterial);
            CreateAimOrigin(root.transform, PolygonFiringMarkPosition);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Pattern Centerline",
                root.transform,
                new Vector3(0f, 0.012f, 2.3f),
                new Vector3(0.022f, 0.012f, 7.25f),
                laneMaterial);

            float halfPatternWidth =
                Mathf.Tan(PatternSpreadDegrees * Mathf.Deg2Rad) *
                PolygonRangeMeters;
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Pattern Edge Left",
                root.transform,
                PolygonPatternCenterPosition + Vector3.left * halfPatternWidth,
                new Vector3(0.045f, 0.025f, 0.22f),
                laneMaterial);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Pattern Edge Right",
                root.transform,
                PolygonPatternCenterPosition + Vector3.right * halfPatternWidth,
                new Vector3(0.045f, 0.025f, 0.22f),
                laneMaterial);

            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Polygon17 Shotgun pattern range could not be saved.");
        }

        private static void ConfigurePerformanceBatchLane()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            Require(
                FindSceneObject(scene, Stage19PerformanceRootName) != null &&
                FindSceneObject(scene, Stage13PerformanceRootName) != null,
                "PerformanceLab existing Stage 13/19 roots are missing.");
            DestroySceneRootIfPresent(scene, PerformanceRootName);

            var root = new GameObject(PerformanceRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material laneMaterial = LoadRequired<Material>(LaneMaterialPath);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                "Shotgun Batch Firing Mark",
                root.transform,
                PerformanceFiringMarkPosition,
                new Vector3(0.8f, 0.02f, 0.8f),
                laneMaterial);
            CreateAimOrigin(root.transform, PerformanceFiringMarkPosition);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Batch Centerline",
                root.transform,
                new Vector3(5.5f, 0.012f, -1.2f),
                new Vector3(0.022f, 0.012f, 5.7f),
                laneMaterial);

            float halfPatternWidth =
                Mathf.Tan(PatternSpreadDegrees * Mathf.Deg2Rad) *
                PerformanceRangeMeters;
            Vector3 patternCenter =
                new Vector3(
                    PerformanceTargetPosition.x,
                    0.025f,
                    PerformanceTargetPosition.z - 0.35f);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Batch Spread Edge Left",
                root.transform,
                patternCenter + Vector3.left * halfPatternWidth,
                new Vector3(0.04f, 0.025f, 0.2f),
                laneMaterial);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Batch Spread Edge Right",
                root.transform,
                patternCenter + Vector3.right * halfPatternWidth,
                new Vector3(0.04f, 0.025f, 0.2f),
                laneMaterial);

            GameObject target = InstantiateTarget(
                scene,
                root.transform,
                PerformanceTargetName,
                PerformanceTargetPosition);
            AssignStableTargetIds(target, PerformanceTargetIdBase);
            WireCollisionProxies(target);
            AssignExternalPerformanceTargetIds(scene, root.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "PerformanceLab Shotgun batch lane could not be saved.");
        }

        private static void CreateAimOrigin(
            Transform parent,
            Vector3 firingMarkPosition)
        {
            var aimOrigin = new GameObject("Aim Origin");
            aimOrigin.transform.SetParent(parent, false);
            aimOrigin.transform.position =
                new Vector3(
                    firingMarkPosition.x,
                    1.62f,
                    firingMarkPosition.z);
            aimOrigin.transform.rotation = Quaternion.identity;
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
            Require(colliders.Length > 0, "Target has no collision proxy.");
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

        private static void AssignStableTargetIds(
            GameObject targetRoot,
            uint firstTargetId)
        {
            DeformableMesh[] deformables =
                targetRoot.GetComponentsInChildren<DeformableMesh>(true);
            Require(deformables.Length > 0, "Target has no DeformableMesh.");
            SortDeformables(deformables);
            for (int index = 0; index < deformables.Length; index++)
            {
                SetSceneStableTargetId(
                    deformables[index],
                    firstTargetId + (uint)index);
            }
        }

        private static void AssignExternalPerformanceTargetIds(
            Scene scene,
            Transform stage20Root)
        {
            DeformableMesh[] deformables = GetSceneDeformables(scene);
            SortDeformables(deformables);
            uint nextId = PerformanceExternalTargetIdBase;
            for (int index = 0; index < deformables.Length; index++)
            {
                DeformableMesh deformable = deformables[index];
                if (deformable.transform == stage20Root ||
                    deformable.transform.IsChildOf(stage20Root))
                {
                    continue;
                }

                SetSceneStableTargetId(deformable, nextId);
                nextId++;
            }
        }

        private static void SetSceneStableTargetId(
            DeformableMesh deformable,
            uint stableTargetId)
        {
            var serialized = new SerializedObject(deformable);
            SerializedProperty property =
                RequireProperty(serialized, "stableTargetId");
            property.longValue = stableTargetId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(deformable))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(deformable);
            }

            EditorUtility.SetDirty(deformable);
        }

        private static void ValidateDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(ShotgunDefinitionPath);
            var serialized = new SerializedObject(definition);
            Require(
                ReadLong(serialized, "stableId") == 1702L &&
                ReadString(serialized, "displayName") == "Pump Shotgun" &&
                ReadEnum(serialized, "fireMode") ==
                    (int)WeaponFireMode.SemiAutomatic &&
                Approximately(ReadFloat(serialized, "roundsPerMinute"), 70f) &&
                ReadInteger(serialized, "magazineCapacity") == 6 &&
                ReadInteger(serialized, "reserveRounds") == 30 &&
                ReadEnum(serialized, "reloadMode") ==
                    PerShellReloadModeValue &&
                Approximately(
                    ReadFloat(serialized, "reloadDurationSeconds"),
                    0.62f) &&
                Approximately(
                    ReadFloat(serialized, "equipDurationSeconds"),
                    0.28f) &&
                ReadEnum(serialized, "projectileArchetype") ==
                    (int)ProjectileArchetype.ShotgunPellet &&
                ReadObject(serialized, "projectilePrefab") ==
                    LoadRequired<GameObject>(PelletPrefabPath) &&
                ReadObject(serialized, "viewmodelPrefab") ==
                    LoadRequired<GameObject>(ShotgunCandidatePath) &&
                Approximately(
                    ReadFloat(serialized, "muzzleVelocityMetersPerSecond"),
                    320f) &&
                Approximately(
                    ReadFloat(serialized, "projectileMassKilograms"),
                    PelletMassKilograms) &&
                Approximately(
                    ReadFloat(serialized, "gravityScale"),
                    PelletGravityScale) &&
                Approximately(
                    ReadFloat(serialized, "linearDragPerSecond"),
                    PelletLinearDragPerSecond) &&
                Approximately(
                    ReadFloat(serialized, "maximumLifetimeSeconds"),
                    PelletMaximumLifetimeSeconds) &&
                Approximately(
                    ReadFloat(serialized, "maximumRangeMeters"),
                    PelletMaximumRangeMeters) &&
                Approximately(
                    ReadFloat(serialized, "requestedImpactRadiusMeters"),
                    PelletRequestedImpactRadiusMeters) &&
                ReadInteger(serialized, "pelletsPerShot") == 10 &&
                Approximately(
                    ReadFloat(serialized, "spreadHalfAngleDegrees"),
                    PatternSpreadDegrees) &&
                ReadEnum(serialized, "spreadSeedPolicy") ==
                    (int)SpreadSeedPolicy.SimulationEvent &&
                Approximately(
                    ReadFloat(serialized, "deformationEnergyMultiplier"),
                    0.72f) &&
                Approximately(
                    ReadFloat(serialized, "deformationRadiusMultiplier"),
                    0.9f) &&
                Approximately(
                    ReadFloat(serialized, "recoilDistanceMeters"),
                    0.09f) &&
                Approximately(
                    ReadFloat(serialized, "recoilPitchDegrees"),
                    13f) &&
                Approximately(
                    ReadFloat(serialized, "recoilReturnMetersPerSecond"),
                    0.48f) &&
                Approximately(
                    ReadFloat(serialized, "aimFieldOfViewDegrees"),
                    56f) &&
                Approximately(
                    ReadFloat(serialized, "aimTransitionSeconds"),
                    0.13f) &&
                Approximately(
                    ReadFloat(serialized, "cameraRecoilPitchDegrees"),
                    3.8f) &&
                Approximately(
                    ReadFloat(
                        serialized,
                        "cameraRecoilRecoveryDegreesPerSecond"),
                    13f) &&
                !ReadBoolean(serialized, "usesProceduralBolt") &&
                ReadBoolean(serialized, "usesProceduralPump") &&
                Approximately(
                    ReadFloat(serialized, "pumpTravelMeters"),
                    0.105f) &&
                ReadObject(serialized, "muzzleVfxPrefab") ==
                    LoadRequired<GameObject>(FlashPrefabPath) &&
                ReadObject(serialized, "shellEjectionPrefab") ==
                    LoadRequired<GameObject>(ShellPrefabPath) &&
                ReadObject(serialized, "fireAudioClip") ==
                    LoadRequired<AudioClip>(FireAudioPath) &&
                ReadObject(serialized, "reloadAudioClip") ==
                    LoadRequired<AudioClip>(ReloadAudioPath) &&
                definition.TryValidate(out _),
                "Detailed Pump Shotgun definition is incomplete or drifted.");
        }

        private static void ValidateCandidateSource()
        {
            GameObject source = LoadRequired<GameObject>(ShotgunCandidatePath);
            Require(
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    "Muzzle") != null &&
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    "AimReference") != null &&
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    "ShellEject") != null &&
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    "MuzzleFlashAnchor") == null &&
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    MechanismRootName) == null &&
                WeaponDefinition.FindNamedDescendant(
                    source.transform,
                    PumpHandleName) == null &&
                source.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                source.GetComponentsInChildren<Collider>(true).Length == 0 &&
                source.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                source.GetComponentsInChildren<Animator>(true).Length == 0,
                "Approved Pump Shotgun candidate source was mutated.");
        }

        private static void ValidatePelletVisual()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PelletPrefabPath);
            Require(root != null, "Shotgun pellet prefab could not be loaded.");
            try
            {
                TrailRenderer[] trails =
                    root.GetComponentsInChildren<TrailRenderer>(true);
                Transform visual = root.transform.Find("Visual_ZForward");
                Material trailMaterial =
                    LoadRequired<Material>(PelletTrailMaterialPath);
                Color materialColor = trailMaterial.HasProperty("_BaseColor")
                    ? trailMaterial.GetColor("_BaseColor")
                    : trailMaterial.color;
                Require(
                    trails.Length == 1 &&
                    trails[0].transform == root.transform &&
                    trails[0].sharedMaterial == trailMaterial &&
                    Approximately(trails[0].time, PelletTrailTimeSeconds) &&
                    Approximately(
                        trails[0].minVertexDistance,
                        PelletTrailMinimumVertexDistanceMeters) &&
                    Approximately(
                        trails[0].startWidth,
                        PelletTrailStartWidthMeters) &&
                    Approximately(
                        trails[0].endWidth,
                        PelletTrailEndWidthMeters) &&
                    ApproximatelyColorChannel(
                        trails[0].startColor.r,
                        1f) &&
                    ApproximatelyColorChannel(
                        trails[0].startColor.g,
                        0.58f) &&
                    ApproximatelyColorChannel(
                        trails[0].startColor.b,
                        0.16f) &&
                    ApproximatelyColorChannel(
                        trails[0].startColor.a,
                        PelletTrailStartAlpha) &&
                    ApproximatelyColorChannel(trails[0].endColor.r, 1f) &&
                    ApproximatelyColorChannel(trails[0].endColor.g, 0.58f) &&
                    ApproximatelyColorChannel(trails[0].endColor.b, 0.16f) &&
                    ApproximatelyColorChannel(trails[0].endColor.a, 0f) &&
                    ApproximatelyColorChannel(materialColor.r, 1f) &&
                    ApproximatelyColorChannel(materialColor.g, 0.58f) &&
                    ApproximatelyColorChannel(materialColor.b, 0.16f) &&
                    ApproximatelyColorChannel(
                        materialColor.a,
                        PelletTrailStartAlpha) &&
                    trails[0].numCornerVertices == 1 &&
                    trails[0].numCapVertices == 1 &&
                    !trails[0].emitting &&
                    !trails[0].autodestruct &&
                    visual != null &&
                    Approximately(
                        visual.localScale,
                        Vector3.one * PelletVisualDiameterMeters) &&
                    root.GetComponentsInChildren<BallisticProjectile>(true).Length ==
                        1 &&
                    root.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    root.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                    "Shotgun pellet visual/tracer is not short, restrained and reusable.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateBootstrapProjectileFamily()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ProjectilePool pool = RequireSingleSceneComponent<ProjectilePool>(scene);
            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            SerializedProperty pelletDefinition = null;
            for (int index = 0; index < definitions.arraySize; index++)
            {
                SerializedProperty element =
                    definitions.GetArrayElementAtIndex(index);
                if (RequireRelative(element, "archetype").enumValueIndex !=
                    (int)ProjectileArchetype.ShotgunPellet)
                {
                    continue;
                }

                Require(
                    pelletDefinition == null,
                    "Bootstrap ProjectilePool contains duplicate ShotgunPellet families.");
                pelletDefinition = element;
            }

            Require(
                pelletDefinition != null,
                "Bootstrap ProjectilePool is missing the ShotgunPellet family.");
            Require(
                RequireRelative(
                    pelletDefinition,
                    "visualPrefab").objectReferenceValue ==
                    LoadRequired<GameObject>(PelletPrefabPath) &&
                RequireRelative(
                    pelletDefinition,
                    "prewarmCapacity").intValue ==
                    PelletPrewarmCapacity &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "physicalRadiusMeters").floatValue,
                    PelletPhysicalRadiusMeters) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "massKilograms").floatValue,
                    PelletMassKilograms) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "gravityScale").floatValue,
                    PelletGravityScale) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "linearDragPerSecond").floatValue,
                    PelletLinearDragPerSecond) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "maximumLifetimeSeconds").floatValue,
                    PelletMaximumLifetimeSeconds) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "maximumRangeMeters").floatValue,
                    PelletMaximumRangeMeters) &&
                Approximately(
                    RequireRelative(
                        pelletDefinition,
                        "requestedImpactRadiusMeters").floatValue,
                    PelletRequestedImpactRadiusMeters) &&
                RequireRelative(
                    pelletDefinition,
                    "impactKind").enumValueIndex ==
                    (int)ImpactKind.Pellet,
                "Bootstrap Shotgun family drifted from the Stage 20 physical pellet contract.");
        }

        private static void ValidatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded for validation.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                GameObject slot = viewmodel.GetSlotRoot(ShotgunSlotIndex);
                Require(slot != null, "Pump Shotgun slot is missing.");
                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
                    "Muzzle");
                Transform anchor = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
                    "MuzzleFlashAnchor");
                Transform mechanism = FindDirectChild(
                    slot.transform,
                    MechanismRootName);
                Transform pump = mechanism != null
                    ? FindDirectChild(mechanism, PumpHandleName)
                    : null;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);

                Require(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(slot) ==
                        ShotgunCandidatePath &&
                    muzzle != null &&
                    anchor != null &&
                    anchor.parent == muzzle &&
                    mechanism != null &&
                    pump != null &&
                    Approximately(pump.localPosition, PumpRestLocalPosition) &&
                    FindDirectChild(pump, "PumpSleeve") != null &&
                    FindDirectChild(pump, "PumpSafetyBandRear") != null &&
                    FindDirectChild(pump, "PumpSafetyBandFront") != null &&
                    CountNamedDescendants(slot.transform, MechanismRootName) == 1 &&
                    CountNamedDescendants(slot.transform, PumpHandleName) == 1 &&
                    slot.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Animator>(true).Length == 0 &&
                    AllLayersMatch(mechanism, weaponLayer),
                    "Pump Shotgun player override is missing, duplicated or contains physics.");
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
            GameObject existingRange =
                FindSceneRoot(scene, Stage18PolygonRootName);
            Require(
                root != null && existingRange != null,
                "Polygon17 Shotgun range or shared target row is missing.");
            Transform mark =
                FindDirectChild(root.transform, "Shotgun Firing Mark 15m");
            Transform aimOrigin = FindDirectChild(root.transform, "Aim Origin");
            Transform steelTarget = FindDescendantContaining(
                existingRange.transform,
                "CorrugatedSteelDoor");
            Require(
                mark != null &&
                aimOrigin != null &&
                steelTarget != null &&
                Approximately(
                    steelTarget.position.z - mark.position.z,
                    PolygonRangeMeters) &&
                root.GetComponentsInChildren<Collider>(true).Length == 0 &&
                root.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                root.GetComponentsInChildren<DeformableMesh>(true).Length == 0,
                "Polygon17 Shotgun marker is not a render-only factual 15 metre lane.");
        }

        private static void ValidatePerformanceScene()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            GameObject root = FindSceneRoot(scene, PerformanceRootName);
            Require(root != null, "PerformanceLab Shotgun batch lane is missing.");
            Transform mark =
                FindDirectChild(root.transform, "Shotgun Batch Firing Mark");
            Transform aimOrigin = FindDirectChild(root.transform, "Aim Origin");
            Transform target =
                FindDirectChild(root.transform, PerformanceTargetName);
            Require(
                mark != null &&
                aimOrigin != null &&
                target != null &&
                Approximately(target.position.x, mark.position.x) &&
                Approximately(
                    target.position.z - mark.position.z,
                    PerformanceRangeMeters) &&
                target.GetComponentsInChildren<DeformableMesh>(true).Length > 0 &&
                target.GetComponentsInChildren<Collider>(true).Length > 0 &&
                target.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                FindSceneObject(scene, Stage19PerformanceRootName) != null &&
                FindSceneObject(scene, Stage13PerformanceRootName) != null,
                "PerformanceLab Shotgun lane is not a static factual 12 metre lane.");

            DeformableMesh[] deformables =
                target.GetComponentsInChildren<DeformableMesh>(true);
            SortDeformables(deformables);
            for (int index = 0; index < deformables.Length; index++)
            {
                Require(
                    deformables[index].ColliderPolicy ==
                        ColliderUpdatePolicy.StaticProxy,
                    "Shotgun production lane must retain StaticProxy policy.");
                Require(
                    deformables[index].StableTargetId ==
                        PerformanceTargetIdBase + (uint)index,
                    "Shotgun batch target IDs must be stable and scene-unique.");
            }

            DeformableMesh[] sceneDeformables = GetSceneDeformables(scene);
            SortDeformables(sceneDeformables);
            uint nextExternalId = PerformanceExternalTargetIdBase;
            int externalCount = 0;
            for (int index = 0; index < sceneDeformables.Length; index++)
            {
                DeformableMesh deformable = sceneDeformables[index];
                Require(
                    deformable.StableTargetId != 0u,
                    "Every PerformanceLab DeformableMesh requires a non-zero stable ID.");
                bool belongsToStage20 =
                    deformable.transform == root.transform ||
                    deformable.transform.IsChildOf(root.transform);
                if (!belongsToStage20)
                {
                    Require(
                        deformable.StableTargetId == nextExternalId,
                        "Existing PerformanceLab target IDs drifted from deterministic scene IDs.");
                    nextExternalId++;
                    externalCount++;
                }

                for (int previous = 0; previous < index; previous++)
                {
                    Require(
                        sceneDeformables[previous].StableTargetId !=
                            deformable.StableTargetId,
                        "PerformanceLab stable target IDs must be globally unique.");
                }
            }

            Require(
                externalCount > 0,
                "PerformanceLab must retain targets outside the Stage 20 batch lane.");

            Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider collider = colliders[index];
                Require(
                    collider.GetComponentInParent<DeformableMesh>() != null ||
                    collider.GetComponent<DeformationCollisionReceiver>() != null,
                    "Shotgun batch collision proxy has no explicit receiver relay.");
            }
        }

        private static string BuildSemanticSignature()
        {
            var builder = new StringBuilder(768);
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(ShotgunDefinitionPath);
            var serialized = new SerializedObject(definition);
            builder.Append("WD:")
                .Append(ReadLong(serialized, "stableId"))
                .Append(':')
                .Append(ReadString(serialized, "displayName"))
                .Append(':')
                .Append(ReadInteger(serialized, "magazineCapacity"))
                .Append(':')
                .Append(ReadInteger(serialized, "reserveRounds"))
                .Append(':')
                .Append(ReadEnum(serialized, "reloadMode"))
                .Append(':')
                .Append(ReadInteger(serialized, "pelletsPerShot"))
                .Append(':')
                .Append(ReadBoolean(serialized, "usesProceduralPump") ? 1 : 0);
            AppendFloat(builder, ReadFloat(serialized, "roundsPerMinute"));
            AppendFloat(builder, ReadFloat(serialized, "reloadDurationSeconds"));
            AppendFloat(
                builder,
                ReadFloat(serialized, "muzzleVelocityMetersPerSecond"));
            AppendFloat(
                builder,
                ReadFloat(serialized, "spreadHalfAngleDegrees"));
            AppendFloat(
                builder,
                ReadFloat(serialized, "pumpTravelMeters"));

            GameObject pellet = PrefabUtility.LoadPrefabContents(PelletPrefabPath);
            try
            {
                TrailRenderer trail = pellet.GetComponent<TrailRenderer>();
                Transform visual = pellet.transform.Find("Visual_ZForward");
                builder.Append("|PV");
                AppendFloat(builder, trail.time);
                AppendFloat(builder, trail.minVertexDistance);
                AppendFloat(builder, trail.startWidth);
                AppendFloat(builder, trail.endWidth);
                AppendFloat(builder, trail.startColor.r);
                AppendFloat(builder, trail.startColor.g);
                AppendFloat(builder, trail.startColor.b);
                AppendFloat(builder, trail.startColor.a);
                Material trailMaterial =
                    LoadRequired<Material>(PelletTrailMaterialPath);
                Color materialColor = trailMaterial.HasProperty("_BaseColor")
                    ? trailMaterial.GetColor("_BaseColor")
                    : trailMaterial.color;
                AppendFloat(builder, materialColor.r);
                AppendFloat(builder, materialColor.g);
                AppendFloat(builder, materialColor.b);
                AppendFloat(builder, materialColor.a);
                builder.Append(':')
                    .Append(trail.numCornerVertices)
                    .Append(':')
                    .Append(trail.numCapVertices);
                AppendVector(builder, visual.localScale);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(pellet);
            }

            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(player);
                Transform slot =
                    viewmodel.GetSlotRoot(ShotgunSlotIndex).transform;
                Transform pump =
                    WeaponDefinition.FindNamedDescendant(slot, PumpHandleName);
                builder.Append("|PLAYER:")
                    .Append(CountNamedDescendants(slot, PumpHandleName));
                AppendVector(builder, pump.localPosition);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }

            Scene polygon = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject polygonRoot = FindSceneRoot(polygon, PolygonRootName);
            builder.Append("|POLY:")
                .Append(polygonRoot.transform.childCount);
            AppendVector(
                builder,
                FindDirectChild(
                    polygonRoot.transform,
                    "Shotgun Firing Mark 15m").position);

            Scene performance = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            GameObject performanceRoot =
                FindSceneRoot(performance, PerformanceRootName);
            builder.Append("|PERF:")
                .Append(performanceRoot.transform.childCount);
            AppendVector(
                builder,
                FindDirectChild(
                    performanceRoot.transform,
                    PerformanceTargetName).position);
            DeformableMesh[] sceneDeformables =
                GetSceneDeformables(performance);
            SortDeformables(sceneDeformables);
            builder.Append("|PERFIDS");
            for (int index = 0; index < sceneDeformables.Length; index++)
            {
                builder.Append(':')
                    .Append(GetDeformableSortKey(sceneDeformables[index]))
                    .Append('=')
                    .Append(sceneDeformables[index].StableTargetId);
            }
            builder.Append('|')
                .Append(AssetDatabase.AssetPathToGUID(ShotgunCandidatePath))
                .Append('|')
                .Append(AssetDatabase.AssetPathToGUID(PelletPrefabPath))
                .Append('|')
                .Append(AssetDatabase.AssetPathToGUID(LaneMaterialPath));
            return builder.ToString();
        }

        private static void CaptureVisualAudit()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ValidateForTests();
                CapturePolygonPumpView();
                CapturePerformanceLaneView();
                Debug.Log(
                    "[ImpactLab] Stage 20 visual audit rendered to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(
                        VisualOutputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void CapturePolygonPumpView()
        {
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
                "Polygon17 camera rig could not be configured.");
            GameObject markerRoot = FindSceneRoot(scene, PolygonRootName);
            Transform mark = FindDirectChild(
                markerRoot.transform,
                "Shotgun Firing Mark 15m");
            GameObject targetRoot =
                FindSceneRoot(scene, Stage18PolygonRootName);
            Transform target = FindDescendantContaining(
                targetRoot.transform,
                "CorrugatedSteelDoor");
            Bounds bounds = CalculateRendererBounds(target.gameObject);

            rig.transform.SetPositionAndRotation(
                new Vector3(mark.position.x, 0.05f, mark.position.z),
                Quaternion.identity);
            Quaternion aimRotation = Quaternion.LookRotation(
                bounds.center - rig.WorldCamera.transform.position,
                Vector3.up);
            rig.WorldCamera.transform.rotation = aimRotation;
            rig.WeaponCamera.transform.rotation = aimRotation;
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(ShotgunDefinitionPath);
            Require(
                viewmodel.SetSelectedSlot(ShotgunSlotIndex),
                "Pump Shotgun slot could not be selected.");
            viewmodel.ApplyDefinition(definition);
            viewmodel.SetAiming(false);
            viewmodel.SetScopeOccluded(false);
            viewmodel.SetOperationState(WeaponState.Cooldown, 0.5f);
            viewmodel.TickPresentation(1f);
            scope.SetPresentation(visible: false, alpha: 0f);
            rig.WorldCamera.fieldOfView = 68f;
            rig.WeaponCamera.fieldOfView = 52f;

            string outputPath =
                VisualOutputFolder + "/shotgun_pump_polygon17.png";
            ImpactLabPathGuard.EnsureParentDirectory(outputPath);
            RenderCamera(
                rig.WorldCamera,
                ImpactLabPathGuard.ResolveProjectRelativePath(outputPath));
        }

        private static void CapturePerformanceLaneView()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PerformanceScenePath,
                OpenSceneMode.Single);
            FirstPersonCameraRig rig =
                RequireSingleSceneComponent<FirstPersonCameraRig>(scene);
            PlayerWeaponViewmodel viewmodel =
                RequireSingleSceneComponent<PlayerWeaponViewmodel>(scene);
            WeaponScopeOverlay scope =
                RequireSingleSceneComponent<WeaponScopeOverlay>(scene);
            Require(
                rig.ConfigureAndValidate(),
                "PerformanceLab camera rig could not be configured.");
            viewmodel.SetScopeOccluded(true);
            scope.SetPresentation(visible: false, alpha: 0f);
            GameObject ram = FindSceneObject(scene, Stage13PerformanceRootName);
            GameObject sniper =
                FindSceneObject(scene, Stage19PerformanceRootName);
            if (ram != null)
            {
                ram.SetActive(false);
            }

            if (sniper != null)
            {
                sniper.SetActive(false);
            }

            GameObject lane = FindSceneRoot(scene, PerformanceRootName);
            Bounds bounds = CalculateRendererBounds(lane);
            rig.WorldCamera.fieldOfView = 58f;
            rig.WeaponCamera.fieldOfView = 52f;
            FrameCameraToBounds(
                rig.WorldCamera,
                bounds,
                new Vector3(1f, 0.28f, -1f),
                1.16f);
            rig.WeaponCamera.transform.SetPositionAndRotation(
                rig.WorldCamera.transform.position,
                rig.WorldCamera.transform.rotation);

            string outputPath =
                VisualOutputFolder +
                "/shotgun_batch_lane_performance_lab.png";
            ImpactLabPathGuard.EnsureParentDirectory(outputPath);
            RenderCamera(
                rig.WorldCamera,
                ImpactLabPathGuard.ResolveProjectRelativePath(outputPath));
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
                name = "Stage20_ShotgunPreview_RT",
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

        private static Bounds CalculateRendererBounds(GameObject root)
        {
            Renderer[] renderers =
                root.GetComponentsInChildren<Renderer>(includeInactive: true);
            Require(renderers.Length > 0, "Object has no renderer bounds.");
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }

            return bounds;
        }

        private static Transform FindDescendantContaining(
            Transform root,
            string nameFragment)
        {
            if (root.name.IndexOf(
                    nameFragment,
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return root;
            }

            for (int index = 0; index < root.childCount; index++)
            {
                Transform result = FindDescendantContaining(
                    root.GetChild(index),
                    nameFragment);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private static int CountNamedDescendants(
            Transform root,
            string name)
        {
            int count = root.name == name ? 1 : 0;
            for (int index = 0; index < root.childCount; index++)
            {
                count += CountNamedDescendants(root.GetChild(index), name);
            }

            return count;
        }

        private static bool AllLayersMatch(Transform root, int layer)
        {
            if (root.gameObject.layer != layer)
            {
                return false;
            }

            for (int index = 0; index < root.childCount; index++)
            {
                if (!AllLayersMatch(root.GetChild(index), layer))
                {
                    return false;
                }
            }

            return true;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            for (int index = 0; index < root.transform.childCount; index++)
            {
                SetLayerRecursively(
                    root.transform.GetChild(index).gameObject,
                    layer);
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

        private static GameObject FindSceneObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                Transform found = WeaponDefinition.FindNamedDescendant(
                    roots[index].transform,
                    name);
                if (found != null)
                {
                    return found.gameObject;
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

            Require(
                count == 1,
                "Expected exactly one scene " + typeof(T).Name + ".");
            return found;
        }

        private static DeformableMesh[] GetSceneDeformables(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                count += roots[index]
                    .GetComponentsInChildren<DeformableMesh>(true)
                    .Length;
            }

            var result = new DeformableMesh[count];
            int cursor = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                DeformableMesh[] components = roots[index]
                    .GetComponentsInChildren<DeformableMesh>(true);
                Array.Copy(
                    components,
                    0,
                    result,
                    cursor,
                    components.Length);
                cursor += components.Length;
            }

            return result;
        }

        private static void SortDeformables(DeformableMesh[] deformables)
        {
            Array.Sort(deformables, CompareDeformableOrder);
        }

        private static int CompareDeformableOrder(
            DeformableMesh left,
            DeformableMesh right)
        {
            int pathComparison = string.CompareOrdinal(
                GetHierarchySortKey(left.transform),
                GetHierarchySortKey(right.transform));
            if (pathComparison != 0)
            {
                return pathComparison;
            }

            DeformableMesh[] components =
                left.GetComponents<DeformableMesh>();
            int leftIndex = Array.IndexOf(components, left);
            int rightIndex = Array.IndexOf(components, right);
            return leftIndex.CompareTo(rightIndex);
        }

        private static string GetDeformableSortKey(DeformableMesh deformable)
        {
            DeformableMesh[] components =
                deformable.GetComponents<DeformableMesh>();
            int componentIndex = Array.IndexOf(components, deformable);
            return GetHierarchySortKey(deformable.transform) +
                "#" +
                componentIndex.ToString("D4", CultureInfo.InvariantCulture);
        }

        private static string GetHierarchySortKey(Transform transform)
        {
            string segment =
                transform.GetSiblingIndex().ToString(
                    "D4",
                    CultureInfo.InvariantCulture) +
                ":" +
                transform.name;
            return transform.parent == null
                ? segment
                : GetHierarchySortKey(transform.parent) + "/" + segment;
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

        private static void SetString(
            SerializedObject serialized,
            string propertyName,
            string value)
        {
            RequireProperty(serialized, propertyName).stringValue = value;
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

        private static void SetLong(
            SerializedObject serialized,
            string propertyName,
            long value)
        {
            RequireProperty(serialized, propertyName).longValue = value;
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

        private static UnityEngine.Object ReadObject(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).objectReferenceValue;
        }

        private static string ReadString(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).stringValue;
        }

        private static float ReadFloat(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).floatValue;
        }

        private static int ReadInteger(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).intValue;
        }

        private static long ReadLong(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).longValue;
        }

        private static int ReadEnum(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).enumValueIndex;
        }

        private static bool ReadBoolean(
            SerializedObject serialized,
            string propertyName)
        {
            return RequireProperty(serialized, propertyName).boolValue;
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
                propertyName +
                ".");
            return property;
        }

        private static SerializedProperty RequireRelative(
            SerializedProperty parent,
            string propertyName)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            Require(
                property != null,
                parent.propertyPath +
                " is missing serialized field " +
                propertyName +
                ".");
            return property;
        }

        private static void AppendFloat(StringBuilder builder, float value)
        {
            builder.Append(':')
                .Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void AppendVector(StringBuilder builder, Vector3 value)
        {
            AppendFloat(builder, value.x);
            AppendFloat(builder, value.y);
            AppendFloat(builder, value.z);
        }

        private static bool Approximately(float left, float right)
        {
            return Mathf.Abs(left - right) <= 0.00001f;
        }

        private static bool ApproximatelyColorChannel(float left, float right)
        {
            // Renderer gradients round-trip through Color32 on some Unity import
            // paths, so one 8-bit quantization step is the meaningful tolerance.
            return Mathf.Abs(left - right) <= (1f / 255f) + 0.00001f;
        }

        private static bool Approximately(Vector3 left, Vector3 right)
        {
            return (left - right).sqrMagnitude <= 0.0000000001f;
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
