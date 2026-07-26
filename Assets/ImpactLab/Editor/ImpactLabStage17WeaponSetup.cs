using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Explosions;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent Stage 17 authoring pass. It owns four first-party WeaponDefinition assets,
    /// Stage 17 gameplay bindings and weapon-system components on Player_FirstPerson.
    /// Imported candidate prefabs and Stage 16 projectile visuals remain immutable inputs.
    /// </summary>
    public static class ImpactLabStage17WeaponSetup
    {
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string PerformanceScenePath =
            "Assets/ImpactLab/Scenes/PerformanceLab.unity";
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string WeaponDataFolder = "Assets/ImpactLab/Data/Weapons";
        private const string VisualOutputFolder = "work/stage17/visual";
        private const float GrenadeFuseSeconds = 2.25f;
        private const float GrenadeMinimumContactSpeedMetersPerSecond = 2f;
        private const int GrenadeMaximumBounceCount = 0;
        private const float GrenadeRestitution = 0.42f;
        private const float GrenadeFriction = 0.2f;
        private const float GrenadeSpinDegreesPerSecond = 720f;
        private const float GrenadeExplosionRadiusMeters = 4.25f;
        private const float GrenadeExplosionPeakEnergyJoules = 2400f;
        private const float GrenadeExplosionFalloffExponent = 1f;
        private const float GrenadeExplosionDeformationRadiusMeters = 0.24f;
        private const float GrenadeExplosionPropagationSpeedMetersPerSecond = 40f;
        private const float GrenadeExplosionMaximumRigidbodyImpulseNewtonSeconds =
            120f;

        private static readonly WeaponSpec[] Specs =
        {
            new WeaponSpec(
                "WD_Pistol",
                1701u,
                "Pistol",
                WeaponFireMode.SemiAutomatic,
                300f,
                12,
                60,
                1.35f,
                0.18f,
                ProjectileArchetype.PistolBullet,
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab",
                "Assets/ImpactLab/Prefabs/Weapons/WPN_Pistol_Candidate.prefab",
                260f,
                0.009f,
                1f,
                0.002f,
                3f,
                500f,
                0.095f,
                1,
                0.08f,
                SpreadSeedPolicy.SimulationEvent,
                2.4f,
                1f,
                0.021f,
                3.2f,
                0.78f,
                0.008f,
                1.6f,
                13f,
                55f),
            new WeaponSpec(
                "WD_Shotgun",
                1702u,
                "Pump Shotgun",
                WeaponFireMode.SemiAutomatic,
                70f,
                6,
                30,
                0.62f,
                0.28f,
                ProjectileArchetype.ShotgunPellet,
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab",
                "Assets/ImpactLab/Prefabs/Weapons/WPN_PumpShotgun_Candidate.prefab",
                320f,
                0.0032f,
                1f,
                0.035f,
                0.55f,
                45f,
                0.045f,
                10,
                2.75f,
                SpreadSeedPolicy.SimulationEvent,
                0.72f,
                0.9f,
                0.09f,
                13f,
                0.48f,
                0.0065f,
                1.25f,
                9.5f,
                56f,
                aimTransitionSeconds: 0.13f,
                cameraRecoilPitchDegrees: 3.8f,
                cameraRecoilRecoveryDegreesPerSecond: 13f,
                reloadMode: WeaponReloadMode.PerShell,
                usesProceduralPump: true,
                pumpTravelMeters: 0.105f),
            new WeaponSpec(
                "WD_SniperRifle",
                1703u,
                "Sniper Rifle",
                WeaponFireMode.SemiAutomatic,
                40f,
                5,
                25,
                2.35f,
                0.34f,
                ProjectileArchetype.SniperBullet,
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab",
                "Assets/ImpactLab/Prefabs/Weapons/WPN_BoltActionSniper_Candidate.prefab",
                900f,
                0.0113f,
                1f,
                0.001f,
                4f,
                1500f,
                0.11f,
                1,
                0.02f,
                SpreadSeedPolicy.StableWeaponSequence,
                1f,
                1f,
                0.072f,
                11f,
                0.42f,
                0.0035f,
                0.75f,
                8.5f,
                24f,
                0.22f,
                WeaponAimPresentationMode.ScopeOverlay,
                5.2f,
                8f,
                true,
                0.075f,
                55f),
            new WeaponSpec(
                "WD_GrenadeLauncher",
                1704u,
                "Grenade Launcher",
                WeaponFireMode.SemiAutomatic,
                24f,
                1,
                10,
                2.35f,
                0.38f,
                ProjectileArchetype.GrenadeShell,
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab",
                "Assets/ImpactLab/Prefabs/Weapons/WPN_GrenadeLauncher_DonorCandidate.prefab",
                32f,
                0.23f,
                1f,
                0.04f,
                2.4f,
                80f,
                0.24f,
                1,
                0.15f,
                SpreadSeedPolicy.StableWeaponSequence,
                1f,
                1f,
                0.105f,
                14f,
                0.38f,
                0.006f,
                1.2f,
                8f,
                55f,
                aimTransitionSeconds: 0.16f,
                cameraRecoilPitchDegrees: 4.5f,
                cameraRecoilRecoveryDegreesPerSecond: 11f,
                usesProceduralBolt: true,
                boltTravelMeters: 0.09f,
                boltLiftDegrees: 38f)
        };

        [MenuItem("Tools/Impact Lab/Stage 17/Build Data-Driven Weapons")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = ExecuteTwice();
            Debug.Log(
                "[ImpactLab] Stage 17 weapons validated twice. SIGNATURE=" +
                signature);
        }

        [MenuItem("Tools/Impact Lab/Stage 17/Capture Weapon Viewmodels")]
        private static void CaptureFromMenu()
        {
            CaptureVisualAudit();
        }

        public static void RunBatch()
        {
            try
            {
                string signature = ExecuteTwice();
                Debug.Log(
                    "[ImpactLab] Stage 17 weapons validated twice. SIGNATURE=" +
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

        public static string RunForTests()
        {
            return ExecuteTwice();
        }

        public static void ValidateForTests()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                GuardOwnedPaths();
                ValidateDefinitions();
                ValidateProjectilePoolReferences();
                ValidateInputBindings();
                ValidatePlayerPrefab();
                ValidateScene(PolygonScenePath);
                ValidateScene(PerformanceScenePath);
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static string ExecuteTwice()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string first = ExecuteOnce();
                string second = ExecuteOnce();
                Require(
                    string.Equals(first, second, StringComparison.Ordinal),
                    "Stage 17 authoring is not idempotent.");
                return second;
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static string ExecuteOnce()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            GuardOwnedPaths();
            EnsureDataFolder();
            UpsertDefinitions();
            ConfigureGameplayBindings();
            WirePlayerPrefab();
            AssetDatabase.SaveAssets();
            ValidateDefinitions();
            ValidateProjectilePoolReferences();
            ValidateInputBindings();
            ValidatePlayerPrefab();
            ValidateScene(PolygonScenePath);
            ValidateScene(PerformanceScenePath);
            return BuildSignature();
        }

        private static void GuardOwnedPaths()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(InputActionsPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PlayerPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PolygonScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(PerformanceScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(BootstrapScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(WeaponDataFolder);
            ImpactLabPathGuard.ResolveProjectRelativePath(VisualOutputFolder);
            for (int index = 0; index < Specs.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    Specs[index].DefinitionAssetPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    Specs[index].ProjectilePrefabPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    Specs[index].ViewmodelPrefabPath);
            }
        }

        private static void EnsureDataFolder()
        {
            if (AssetDatabase.IsValidFolder(WeaponDataFolder))
            {
                return;
            }

            Require(
                AssetDatabase.IsValidFolder("Assets/ImpactLab/Data"),
                "ImpactLab Data folder is missing.");
            string guid = AssetDatabase.CreateFolder(
                "Assets/ImpactLab/Data",
                "Weapons");
            Require(!string.IsNullOrEmpty(guid),
                "Unity could not create the weapon data folder.");
        }

        private static void UpsertDefinitions()
        {
            for (int index = 0; index < Specs.Length; index++)
            {
                WeaponSpec spec = Specs[index];
                WeaponDefinition definition =
                    AssetDatabase.LoadAssetAtPath<WeaponDefinition>(
                        spec.DefinitionAssetPath);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<WeaponDefinition>();
                    definition.name = spec.AssetName;
                    AssetDatabase.CreateAsset(
                        definition,
                        spec.DefinitionAssetPath);
                }

                GameObject projectilePrefab =
                    LoadRequiredAsset<GameObject>(spec.ProjectilePrefabPath);
                GameObject viewmodelPrefab =
                    LoadRequiredAsset<GameObject>(spec.ViewmodelPrefabPath);
                var serialized = new SerializedObject(definition);
                SetLong(serialized, "stableId", spec.StableId);
                SetString(serialized, "displayName", spec.DisplayName);
                SetEnum(serialized, "fireMode", (int)spec.FireMode);
                SetFloat(serialized, "roundsPerMinute", spec.RoundsPerMinute);
                SetInteger(serialized, "magazineCapacity", spec.MagazineCapacity);
                SetInteger(serialized, "reserveRounds", spec.ReserveRounds);
                SetFloat(
                    serialized,
                    "reloadDurationSeconds",
                    spec.ReloadDurationSeconds);
                SetEnum(serialized, "reloadMode", (int)spec.ReloadMode);
                SetFloat(
                    serialized,
                    "equipDurationSeconds",
                    spec.EquipDurationSeconds);
                SetEnum(
                    serialized,
                    "projectileArchetype",
                    (int)spec.ProjectileArchetype);
                SetObject(serialized, "projectilePrefab", projectilePrefab);
                SetFloat(
                    serialized,
                    "muzzleVelocityMetersPerSecond",
                    spec.MuzzleVelocityMetersPerSecond);
                SetFloat(
                    serialized,
                    "projectileMassKilograms",
                    spec.ProjectileMassKilograms);
                SetFloat(serialized, "gravityScale", spec.GravityScale);
                SetFloat(
                    serialized,
                    "linearDragPerSecond",
                    spec.LinearDragPerSecond);
                SetFloat(
                    serialized,
                    "maximumLifetimeSeconds",
                    spec.MaximumLifetimeSeconds);
                SetFloat(
                    serialized,
                    "maximumRangeMeters",
                    spec.MaximumRangeMeters);
                SetFloat(
                    serialized,
                    "requestedImpactRadiusMeters",
                    spec.RequestedImpactRadiusMeters);
                SetInteger(serialized, "pelletsPerShot", spec.PelletsPerShot);
                SetFloat(
                    serialized,
                    "spreadHalfAngleDegrees",
                    spec.SpreadHalfAngleDegrees);
                SetEnum(
                    serialized,
                    "spreadSeedPolicy",
                    (int)spec.SpreadSeedPolicy);
                SetFloat(
                    serialized,
                    "deformationEnergyMultiplier",
                    spec.DeformationEnergyMultiplier);
                SetFloat(
                    serialized,
                    "deformationRadiusMultiplier",
                    spec.DeformationRadiusMultiplier);
                if (spec.ProjectileArchetype ==
                    ProjectileArchetype.GrenadeShell)
                {
                    SetEnum(
                        serialized,
                        "grenadeDetonationMode",
                        (int)GrenadeDetonationMode.ContactOrFuse);
                    SetFloat(
                        serialized,
                        "grenadeFuseSeconds",
                        GrenadeFuseSeconds);
                    SetFloat(
                        serialized,
                        "grenadeMinimumContactSpeedMetersPerSecond",
                        GrenadeMinimumContactSpeedMetersPerSecond);
                    SetInteger(
                        serialized,
                        "grenadeMaximumBounceCount",
                        GrenadeMaximumBounceCount);
                    SetFloat(
                        serialized,
                        "grenadeRestitution",
                        GrenadeRestitution);
                    SetFloat(
                        serialized,
                        "grenadeFriction",
                        GrenadeFriction);
                    SetFloat(
                        serialized,
                        "grenadeSpinDegreesPerSecond",
                        GrenadeSpinDegreesPerSecond);
                    SetFloat(
                        serialized,
                        "explosionRadiusMeters",
                        GrenadeExplosionRadiusMeters);
                    SetFloat(
                        serialized,
                        "explosionPeakEnergyJoules",
                        GrenadeExplosionPeakEnergyJoules);
                    SetFloat(
                        serialized,
                        "explosionFalloffExponent",
                        GrenadeExplosionFalloffExponent);
                    SetFloat(
                        serialized,
                        "explosionDeformationRadiusMeters",
                        GrenadeExplosionDeformationRadiusMeters);
                    SetFloat(
                        serialized,
                        "explosionPropagationSpeedMetersPerSecond",
                        GrenadeExplosionPropagationSpeedMetersPerSecond);
                    SetFloat(
                        serialized,
                        "explosionMaximumRigidbodyImpulseNewtonSeconds",
                        GrenadeExplosionMaximumRigidbodyImpulseNewtonSeconds);
                }

                SetObject(serialized, "viewmodelPrefab", viewmodelPrefab);
                SetFloat(
                    serialized,
                    "recoilDistanceMeters",
                    spec.RecoilDistanceMeters);
                SetFloat(
                    serialized,
                    "recoilPitchDegrees",
                    spec.RecoilPitchDegrees);
                SetFloat(
                    serialized,
                    "recoilReturnMetersPerSecond",
                    spec.RecoilReturnMetersPerSecond);
                SetFloat(
                    serialized,
                    "swayDistanceMeters",
                    spec.SwayDistanceMeters);
                SetFloat(
                    serialized,
                    "swayRotationDegrees",
                    spec.SwayRotationDegrees);
                SetFloat(
                    serialized,
                    "swayResponsePerSecond",
                    spec.SwayResponsePerSecond);
                SetFloat(
                    serialized,
                    "aimFieldOfViewDegrees",
                    spec.AimFieldOfViewDegrees);
                SetFloat(
                    serialized,
                    "aimTransitionSeconds",
                    spec.AimTransitionSeconds);
                SetEnum(
                    serialized,
                    "aimPresentationMode",
                    (int)spec.AimPresentationMode);
                SetFloat(
                    serialized,
                    "cameraRecoilPitchDegrees",
                    spec.CameraRecoilPitchDegrees);
                SetFloat(
                    serialized,
                    "cameraRecoilRecoveryDegreesPerSecond",
                    spec.CameraRecoilRecoveryDegreesPerSecond);
                SetBoolean(
                    serialized,
                    "usesProceduralBolt",
                    spec.UsesProceduralBolt);
                SetFloat(
                    serialized,
                    "boltTravelMeters",
                    spec.BoltTravelMeters);
                SetFloat(
                    serialized,
                    "boltLiftDegrees",
                    spec.BoltLiftDegrees);
                SetBoolean(
                    serialized,
                    "usesProceduralPump",
                    spec.UsesProceduralPump);
                SetFloat(
                    serialized,
                    "pumpTravelMeters",
                    spec.PumpTravelMeters);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureGameplayBindings()
        {
            InputActionAsset actions =
                LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            InputActionMap gameplay =
                actions.FindActionMap("Gameplay", throwIfNotFound: true);
            string[] actionIds = CaptureActionIds(gameplay);

            ReplaceSimpleBindings(
                gameplay.FindAction("Reload", true),
                "<Keyboard>/r",
                "<Gamepad>/buttonWest");
            ReplaceSimpleBindings(
                gameplay.FindAction("WeaponSlot1", true),
                "<Keyboard>/digit1",
                "<Gamepad>/dpad/up");
            ReplaceSimpleBindings(
                gameplay.FindAction("WeaponSlot2", true),
                "<Keyboard>/digit2",
                "<Gamepad>/dpad/right");
            ReplaceSimpleBindings(
                gameplay.FindAction("WeaponSlot3", true),
                "<Keyboard>/digit3",
                "<Gamepad>/dpad/down");
            ReplaceSimpleBindings(
                gameplay.FindAction("WeaponSlot4", true),
                "<Keyboard>/digit4",
                "<Gamepad>/dpad/left");

            InputAction next = gameplay.FindAction("WeaponNext", true);
            EraseBindings(next);
            next.AddBinding("<Gamepad>/rightShoulder");
            next
                .AddCompositeBinding(
                    "1DAxis",
                    interactions: "press(pressPoint=0.1)")
                .With(
                    "Positive",
                    "<Mouse>/scroll/y",
                    processors: "clamp(min=0,max=1)");

            InputAction previous = gameplay.FindAction("WeaponPrevious", true);
            EraseBindings(previous);
            previous.AddBinding("<Gamepad>/leftShoulder");
            previous
                .AddCompositeBinding(
                    "1DAxis",
                    interactions: "press(pressPoint=0.1)")
                .With(
                    "Positive",
                    "<Mouse>/scroll/y",
                    processors: "clamp(min=-1,max=0)");

            ReplaceSimpleBindings(
                gameplay.FindAction("TargetNext", true),
                "<Keyboard>/q");
            ReplaceSimpleBindings(
                gameplay.FindAction("TargetPrevious", true),
                "<Keyboard>/e");
            ReplaceSimpleBindings(
                gameplay.FindAction("RestoreCurrent", true),
                "<Keyboard>/f");

            InputAction restoreAll = gameplay.FindAction("RestoreAll", true);
            EraseBindings(restoreAll);
            restoreAll.AddCompositeBinding("ButtonWithOneModifier")
                .With("Modifier", "<Keyboard>/shift")
                .With("Button", "<Keyboard>/f");

            string absolutePath =
                ImpactLabPathGuard.ResolveProjectRelativePath(InputActionsPath);
            File.WriteAllText(
                absolutePath,
                actions.ToJson(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            AssetDatabase.ImportAsset(
                InputActionsPath,
                ImportAssetOptions.ForceSynchronousImport |
                ImportAssetOptions.ForceUpdate);

            InputActionAsset reloaded =
                LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            InputActionMap reloadedGameplay =
                reloaded.FindActionMap("Gameplay", true);
            RequireActionIdsUnchanged(reloadedGameplay, actionIds);
        }

        private static void WirePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                FirstPersonCameraRig cameraRig =
                    RequireSingleComponent<FirstPersonCameraRig>(root);
                PlayerInputRouter router =
                    RequireSingleComponent<PlayerInputRouter>(root);
                WeaponInventory inventory =
                    GetOrAddUniqueComponent<WeaponInventory>(root);
                WeaponController controller =
                    GetOrAddUniqueComponent<WeaponController>(root);

                var serializedInventory = new SerializedObject(inventory);
                SerializedProperty definitions =
                    RequireProperty(serializedInventory, "weaponDefinitions");
                definitions.arraySize = Specs.Length;
                for (int index = 0; index < Specs.Length; index++)
                {
                    definitions.GetArrayElementAtIndex(index).objectReferenceValue =
                        LoadRequiredAsset<WeaponDefinition>(
                            Specs[index].DefinitionAssetPath);
                }

                RequireProperty(serializedInventory, "weaponViewmodel")
                    .objectReferenceValue = viewmodel;
                serializedInventory.ApplyModifiedPropertiesWithoutUndo();

                var serializedController = new SerializedObject(controller);
                RequireProperty(serializedController, "inventory")
                    .objectReferenceValue = inventory;
                RequireProperty(serializedController, "cameraRig")
                    .objectReferenceValue = cameraRig;
                RequireProperty(serializedController, "ownerRoot")
                    .objectReferenceValue = root.transform;
                RequireProperty(serializedController, "playerController")
                    .objectReferenceValue =
                        RequireSingleComponent<FirstPersonPlayerController>(root);
                RequireProperty(serializedController, "scopeOverlay")
                    .objectReferenceValue =
                        root.GetComponentInChildren<WeaponScopeOverlay>(
                            includeInactive: true);
                RequireProperty(serializedController, "aimCollisionMask")
                    .intValue = ~0;
                RequireProperty(serializedController, "maximumAimDistanceMeters")
                    .floatValue = 1000f;
                serializedController.ApplyModifiedPropertiesWithoutUndo();

                var serializedRouter = new SerializedObject(router);
                RequireProperty(serializedRouter, "weaponController")
                    .objectReferenceValue = controller;
                serializedRouter.ApplyModifiedPropertiesWithoutUndo();

                bool success;
                PrefabUtility.SaveAsPrefabAsset(
                    root,
                    PlayerPrefabPath,
                    out success);
                Require(success, "Unity could not save the Stage 17 player prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateDefinitions()
        {
            for (int index = 0; index < Specs.Length; index++)
            {
                WeaponSpec spec = Specs[index];
                WeaponDefinition definition =
                    LoadRequiredAsset<WeaponDefinition>(
                        spec.DefinitionAssetPath);
                Require(
                    DefinitionMatchesSpec(definition, in spec) &&
                    definition.TryValidate(out _),
                    "Weapon definition does not match Stage 17 spec: " +
                    spec.AssetName);
                for (int previous = 0; previous < index; previous++)
                {
                    WeaponDefinition previousDefinition =
                        LoadRequiredAsset<WeaponDefinition>(
                            Specs[previous].DefinitionAssetPath);
                    Require(
                        previousDefinition.StableId != definition.StableId,
                        "Weapon definition IDs are not unique.");
                }
            }
        }

        private static bool DefinitionMatchesSpec(
            WeaponDefinition definition,
            in WeaponSpec spec)
        {
            return
                definition.StableId == spec.StableId &&
                definition.DisplayName == spec.DisplayName &&
                definition.FireMode == spec.FireMode &&
                Mathf.Approximately(
                    definition.RoundsPerMinute,
                    spec.RoundsPerMinute) &&
                definition.MagazineCapacity == spec.MagazineCapacity &&
                definition.ReserveRounds == spec.ReserveRounds &&
                Mathf.Approximately(
                    definition.ReloadDurationSeconds,
                    spec.ReloadDurationSeconds) &&
                definition.ReloadMode == spec.ReloadMode &&
                Mathf.Approximately(
                    definition.EquipDurationSeconds,
                    spec.EquipDurationSeconds) &&
                definition.ProjectileArchetype == spec.ProjectileArchetype &&
                definition.ProjectilePrefab ==
                    LoadRequiredAsset<GameObject>(spec.ProjectilePrefabPath) &&
                definition.ViewmodelPrefab ==
                    LoadRequiredAsset<GameObject>(spec.ViewmodelPrefabPath) &&
                Mathf.Approximately(
                    definition.MuzzleVelocityMetersPerSecond,
                    spec.MuzzleVelocityMetersPerSecond) &&
                Mathf.Approximately(
                    definition.ProjectileMassKilograms,
                    spec.ProjectileMassKilograms) &&
                Mathf.Approximately(definition.GravityScale, spec.GravityScale) &&
                Mathf.Approximately(
                    definition.LinearDragPerSecond,
                    spec.LinearDragPerSecond) &&
                Mathf.Approximately(
                    definition.MaximumLifetimeSeconds,
                    spec.MaximumLifetimeSeconds) &&
                Mathf.Approximately(
                    definition.MaximumRangeMeters,
                    spec.MaximumRangeMeters) &&
                Mathf.Approximately(
                    definition.RequestedImpactRadiusMeters,
                    spec.RequestedImpactRadiusMeters) &&
                definition.PelletsPerShot == spec.PelletsPerShot &&
                Mathf.Approximately(
                    definition.SpreadHalfAngleDegrees,
                    spec.SpreadHalfAngleDegrees) &&
                definition.SpreadSeedPolicy == spec.SpreadSeedPolicy &&
                Mathf.Approximately(
                    definition.DeformationEnergyMultiplier,
                    spec.DeformationEnergyMultiplier) &&
                Mathf.Approximately(
                    definition.DeformationRadiusMultiplier,
                    spec.DeformationRadiusMultiplier) &&
                Mathf.Approximately(
                    definition.RecoilDistanceMeters,
                    spec.RecoilDistanceMeters) &&
                Mathf.Approximately(
                    definition.RecoilPitchDegrees,
                    spec.RecoilPitchDegrees) &&
                Mathf.Approximately(
                    definition.RecoilReturnMetersPerSecond,
                    spec.RecoilReturnMetersPerSecond) &&
                Mathf.Approximately(
                    definition.SwayDistanceMeters,
                    spec.SwayDistanceMeters) &&
                Mathf.Approximately(
                    definition.SwayRotationDegrees,
                    spec.SwayRotationDegrees) &&
                Mathf.Approximately(
                    definition.SwayResponsePerSecond,
                    spec.SwayResponsePerSecond) &&
                Mathf.Approximately(
                    definition.AimFieldOfViewDegrees,
                    spec.AimFieldOfViewDegrees) &&
                Mathf.Approximately(
                    definition.AimTransitionSeconds,
                    spec.AimTransitionSeconds) &&
                definition.AimPresentationMode == spec.AimPresentationMode &&
                Mathf.Approximately(
                    definition.CameraRecoilPitchDegrees,
                    spec.CameraRecoilPitchDegrees) &&
                Mathf.Approximately(
                    definition.CameraRecoilRecoveryDegreesPerSecond,
                    spec.CameraRecoilRecoveryDegreesPerSecond) &&
                definition.UsesProceduralBolt == spec.UsesProceduralBolt &&
                Mathf.Approximately(
                    definition.BoltTravelMeters,
                    spec.BoltTravelMeters) &&
                Mathf.Approximately(
                    definition.BoltLiftDegrees,
                    spec.BoltLiftDegrees) &&
                definition.UsesProceduralPump == spec.UsesProceduralPump &&
                Mathf.Approximately(
                    definition.PumpTravelMeters,
                    spec.PumpTravelMeters) &&
                (spec.ProjectileArchetype !=
                     ProjectileArchetype.GrenadeShell ||
                 GrenadeDefinitionMatchesCanonical(definition));
        }

        private static bool GrenadeDefinitionMatchesCanonical(
            WeaponDefinition definition)
        {
            return
                definition.GrenadeDetonationMode ==
                    GrenadeDetonationMode.ContactOrFuse &&
                Mathf.Approximately(
                    definition.GrenadeFuseSeconds,
                    GrenadeFuseSeconds) &&
                Mathf.Approximately(
                    definition.GrenadeMinimumContactSpeedMetersPerSecond,
                    GrenadeMinimumContactSpeedMetersPerSecond) &&
                definition.GrenadeMaximumBounceCount ==
                    GrenadeMaximumBounceCount &&
                Mathf.Approximately(
                    definition.GrenadeRestitution,
                    GrenadeRestitution) &&
                Mathf.Approximately(
                    definition.GrenadeFriction,
                    GrenadeFriction) &&
                Mathf.Approximately(
                    definition.GrenadeSpinDegreesPerSecond,
                    GrenadeSpinDegreesPerSecond) &&
                Mathf.Approximately(
                    definition.ExplosionRadiusMeters,
                    GrenadeExplosionRadiusMeters) &&
                Mathf.Approximately(
                    definition.ExplosionPeakEnergyJoules,
                    GrenadeExplosionPeakEnergyJoules) &&
                Mathf.Approximately(
                    definition.ExplosionFalloffExponent,
                    GrenadeExplosionFalloffExponent) &&
                Mathf.Approximately(
                    definition.ExplosionDeformationRadiusMeters,
                    GrenadeExplosionDeformationRadiusMeters) &&
                Mathf.Approximately(
                    definition.ExplosionPropagationSpeedMetersPerSecond,
                    GrenadeExplosionPropagationSpeedMetersPerSecond) &&
                Mathf.Approximately(
                    definition
                        .ExplosionMaximumRigidbodyImpulseNewtonSeconds,
                    GrenadeExplosionMaximumRigidbodyImpulseNewtonSeconds);
        }

        private static void ValidateInputBindings()
        {
            InputActionAsset actions =
                LoadRequiredAsset<InputActionAsset>(InputActionsPath);
            InputActionMap gameplay =
                actions.FindActionMap("Gameplay", throwIfNotFound: true);
            Require(
                HasSimpleBinding(gameplay.FindAction("Reload", true), "<Keyboard>/r") &&
                HasSimpleBinding(gameplay.FindAction("WeaponSlot1", true), "<Keyboard>/digit1") &&
                HasSimpleBinding(gameplay.FindAction("WeaponSlot2", true), "<Keyboard>/digit2") &&
                HasSimpleBinding(gameplay.FindAction("WeaponSlot3", true), "<Keyboard>/digit3") &&
                HasSimpleBinding(gameplay.FindAction("WeaponSlot4", true), "<Keyboard>/digit4") &&
                HasDirectionalWheelComposite(
                    gameplay.FindAction("WeaponNext", true),
                    expectsNegativeDirection: false) &&
                HasDirectionalWheelComposite(
                    gameplay.FindAction("WeaponPrevious", true),
                    expectsNegativeDirection: true) &&
                !HasSimpleBinding(gameplay.FindAction("WeaponNext", true), "<Keyboard>/e") &&
                !HasSimpleBinding(gameplay.FindAction("WeaponPrevious", true), "<Keyboard>/q") &&
                HasSimpleBinding(gameplay.FindAction("TargetNext", true), "<Keyboard>/q") &&
                HasSimpleBinding(gameplay.FindAction("TargetPrevious", true), "<Keyboard>/e") &&
                HasSimpleBinding(gameplay.FindAction("RestoreCurrent", true), "<Keyboard>/f") &&
                HasShiftFComposite(gameplay.FindAction("RestoreAll", true)),
                "Stage 17 gameplay bindings are incomplete or ambiguous.");
        }

        private static void ValidateProjectilePoolReferences()
        {
            Scene scene =
                EditorSceneManager.OpenScene(
                    BootstrapScenePath,
                    OpenSceneMode.Single);
            ProjectilePool pool =
                RequireSingleSceneComponent<ProjectilePool>(scene);
            var serialized = new SerializedObject(pool);
            SerializedProperty definitions =
                RequireProperty(serialized, "definitions");
            Require(
                definitions.isArray &&
                definitions.arraySize == Specs.Length,
                "Bootstrap ProjectilePool must retain four Stage 16 families.");

            for (int specIndex = 0; specIndex < Specs.Length; specIndex++)
            {
                WeaponSpec spec = Specs[specIndex];
                bool found = false;
                for (int definitionIndex = 0;
                     definitionIndex < definitions.arraySize;
                     definitionIndex++)
                {
                    SerializedProperty element =
                        definitions.GetArrayElementAtIndex(definitionIndex);
                    SerializedProperty archetype =
                        element.FindPropertyRelative("archetype");
                    if (archetype == null ||
                        archetype.enumValueIndex !=
                        (int)spec.ProjectileArchetype)
                    {
                        continue;
                    }

                    SerializedProperty visual =
                        element.FindPropertyRelative("visualPrefab");
                    Require(
                        visual != null &&
                        visual.objectReferenceValue ==
                        LoadRequiredAsset<GameObject>(
                            spec.ProjectilePrefabPath),
                        spec.AssetName +
                        " projectile prefab differs from Bootstrap pool family.");
                    found = true;
                    break;
                }

                Require(
                    found,
                    "Bootstrap pool family is missing for " + spec.AssetName + ".");
            }
        }

        private static void ValidatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded for validation.");
            try
            {
                ValidatePlayerHierarchy(root, requirePrefabSource: false);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateScene(string scenePath)
        {
            Scene scene =
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            WeaponController[] controllers =
                GetSceneComponents<WeaponController>(scene);
            WeaponInventory[] inventories =
                GetSceneComponents<WeaponInventory>(scene);
            Require(
                controllers.Length == 1 &&
                inventories.Length == 1 &&
                controllers[0].gameObject == inventories[0].gameObject,
                "Scene does not inherit exactly one Stage 17 weapon system: " +
                scenePath);
            ValidatePlayerHierarchy(
                controllers[0].gameObject,
                requirePrefabSource: true);
        }

        private static void ValidatePlayerHierarchy(
            GameObject root,
            bool requirePrefabSource)
        {
            WeaponInventory inventory =
                RequireSingleComponent<WeaponInventory>(root);
            WeaponController controller =
                RequireSingleComponent<WeaponController>(root);
            PlayerWeaponViewmodel viewmodel =
                RequireSingleComponent<PlayerWeaponViewmodel>(root);
            PlayerInputRouter router =
                RequireSingleComponent<PlayerInputRouter>(root);
            FirstPersonCameraRig cameraRig =
                RequireSingleComponent<FirstPersonCameraRig>(root);
            Require(
                inventory.WeaponViewmodel == viewmodel &&
                controller.Inventory == inventory &&
                controller.CameraRig == cameraRig &&
                router.WeaponController == controller &&
                router.WeaponViewmodel == viewmodel,
                "Player weapon-system references are incomplete.");

            for (int index = 0; index < Specs.Length; index++)
            {
                WeaponDefinition definition =
                    LoadRequiredAsset<WeaponDefinition>(
                        Specs[index].DefinitionAssetPath);
                GameObject slot = viewmodel.GetSlotRoot(index);
                Require(
                    inventory.GetConfiguredDefinition(index) == definition &&
                    slot != null &&
                    slot.name == definition.ViewmodelPrefab.name &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "Muzzle") != null &&
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "AimReference") != null &&
                    slot.GetComponentsInChildren<Collider>(
                        includeInactive: true).Length == 0 &&
                    slot.GetComponentsInChildren<Rigidbody>(
                        includeInactive: true).Length == 0 &&
                    slot.GetComponentsInChildren<Animator>(
                        includeInactive: true).Length == 0,
                    "Player weapon slot contract failed at slot " + (index + 1));
            }

            Require(
                root.GetComponentsInChildren<AudioListener>(
                    includeInactive: true).Length == 1,
                "Player weapon integration introduced an AudioListener.");
            if (requirePrefabSource)
            {
                Require(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) ==
                    PlayerPrefabPath,
                    "Scene player is not the managed Player_FirstPerson prefab.");
            }
        }

        private static string BuildSignature()
        {
            var builder = new StringBuilder(2048);
            for (int index = 0; index < Specs.Length; index++)
            {
                WeaponSpec spec = Specs[index];
                WeaponDefinition definition =
                    LoadRequiredAsset<WeaponDefinition>(
                        spec.DefinitionAssetPath);
                builder.Append("|weapon=")
                    .Append(definition.StableId)
                    .Append(':')
                    .Append(definition.DisplayName)
                    .Append(':')
                    .Append((int)definition.FireMode)
                    .Append(':')
                    .Append(definition.MagazineCapacity)
                    .Append(':')
                    .Append(definition.ReserveRounds)
                    .Append(':')
                    .Append((int)definition.ReloadMode)
                    .Append(':')
                    .Append((int)definition.ProjectileArchetype)
                    .Append(':')
                    .Append(definition.PelletsPerShot)
                    .Append(':')
                    .Append((int)definition.SpreadSeedPolicy)
                    .Append(':')
                    .Append((int)definition.AimPresentationMode)
                    .Append(':')
                    .Append(definition.UsesProceduralBolt ? 1 : 0)
                    .Append(':')
                    .Append(definition.UsesProceduralPump ? 1 : 0)
                    .Append(':')
                    .Append(
                        AssetDatabase.AssetPathToGUID(
                            spec.ProjectilePrefabPath))
                    .Append(':')
                    .Append(
                        AssetDatabase.AssetPathToGUID(
                            spec.ViewmodelPrefabPath))
                    .Append(':')
                    .Append(
                        AssetDatabase.AssetPathToGUID(
                            spec.DefinitionAssetPath));
                AppendFloat(builder, definition.RoundsPerMinute);
                AppendFloat(builder, definition.ReloadDurationSeconds);
                AppendFloat(builder, definition.EquipDurationSeconds);
                AppendFloat(builder, definition.MuzzleVelocityMetersPerSecond);
                AppendFloat(builder, definition.ProjectileMassKilograms);
                AppendFloat(builder, definition.GravityScale);
                AppendFloat(builder, definition.LinearDragPerSecond);
                AppendFloat(builder, definition.MaximumLifetimeSeconds);
                AppendFloat(builder, definition.MaximumRangeMeters);
                AppendFloat(builder, definition.RequestedImpactRadiusMeters);
                AppendFloat(builder, definition.SpreadHalfAngleDegrees);
                AppendFloat(builder, definition.DeformationEnergyMultiplier);
                AppendFloat(builder, definition.DeformationRadiusMultiplier);
                AppendFloat(builder, definition.RecoilDistanceMeters);
                AppendFloat(builder, definition.RecoilPitchDegrees);
                AppendFloat(builder, definition.RecoilReturnMetersPerSecond);
                AppendFloat(builder, definition.SwayDistanceMeters);
                AppendFloat(builder, definition.SwayRotationDegrees);
                AppendFloat(builder, definition.SwayResponsePerSecond);
                AppendFloat(builder, definition.AimFieldOfViewDegrees);
                AppendFloat(builder, definition.AimTransitionSeconds);
                AppendFloat(builder, definition.CameraRecoilPitchDegrees);
                AppendFloat(
                    builder,
                    definition.CameraRecoilRecoveryDegreesPerSecond);
                AppendFloat(builder, definition.BoltTravelMeters);
                AppendFloat(builder, definition.BoltLiftDegrees);
                AppendFloat(builder, definition.PumpTravelMeters);
                if (definition.ProjectileArchetype ==
                    ProjectileArchetype.GrenadeShell)
                {
                    builder.Append(':')
                        .Append((int)definition.GrenadeDetonationMode)
                        .Append(':')
                        .Append(definition.GrenadeMaximumBounceCount);
                    AppendFloat(builder, definition.GrenadeFuseSeconds);
                    AppendFloat(
                        builder,
                        definition
                            .GrenadeMinimumContactSpeedMetersPerSecond);
                    AppendFloat(builder, definition.GrenadeRestitution);
                    AppendFloat(builder, definition.GrenadeFriction);
                    AppendFloat(
                        builder,
                        definition.GrenadeSpinDegreesPerSecond);
                    AppendFloat(
                        builder,
                        definition.ExplosionRadiusMeters);
                    AppendFloat(
                        builder,
                        definition.ExplosionPeakEnergyJoules);
                    AppendFloat(
                        builder,
                        definition.ExplosionFalloffExponent);
                    AppendFloat(
                        builder,
                        definition.ExplosionDeformationRadiusMeters);
                    AppendFloat(
                        builder,
                        definition
                            .ExplosionPropagationSpeedMetersPerSecond);
                    AppendFloat(
                        builder,
                        definition
                            .ExplosionMaximumRigidbodyImpulseNewtonSeconds);
                }
            }

            InputActionMap gameplay =
                LoadRequiredAsset<InputActionAsset>(InputActionsPath)
                    .FindActionMap("Gameplay", true);
            string[] relevantActions =
            {
                "Reload",
                "WeaponNext",
                "WeaponPrevious",
                "TargetNext",
                "TargetPrevious",
                "RestoreCurrent",
                "RestoreAll"
            };
            for (int index = 0; index < relevantActions.Length; index++)
            {
                InputAction action =
                    gameplay.FindAction(relevantActions[index], true);
                builder.Append("|action=")
                    .Append(action.id)
                    .Append(':')
                    .Append(action.bindings.Count);
            }

            builder.Append("|player=")
                .Append(AssetDatabase.AssetPathToGUID(PlayerPrefabPath));
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(
                    Encoding.UTF8.GetBytes(builder.ToString()));
                var hex = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    hex.Append(
                        hash[index].ToString(
                            "X2",
                            CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }

        private static void AppendFloat(StringBuilder builder, float value)
        {
            builder.Append(':')
                .Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void CaptureVisualAudit()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ValidateForTests();
                Scene scene =
                    EditorSceneManager.OpenScene(
                        PolygonScenePath,
                        OpenSceneMode.Single);
                FirstPersonCameraRig rig =
                    RequireSingleSceneComponent<FirstPersonCameraRig>(scene);
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleSceneComponent<PlayerWeaponViewmodel>(scene);
                Require(
                    rig.ConfigureAndValidate(),
                    "Camera rig could not be configured for Stage 17 visual audit.");
                for (int index = 0; index < Specs.Length; index++)
                {
                    Require(
                        viewmodel.SetSelectedSlot(index),
                        "Could not select weapon slot for visual audit.");
                    viewmodel.ApplyDefinition(
                        LoadRequiredAsset<WeaponDefinition>(
                            Specs[index].DefinitionAssetPath));
                    viewmodel.SetAiming(false);
                    viewmodel.SetOperationState(WeaponState.Idle, 1f);
                    viewmodel.TickPresentation(1f);
                    string outputPath =
                        VisualOutputFolder +
                        "/slot_" +
                        (index + 1) +
                        "_" +
                        Specs[index].AssetName +
                        ".png";
                    ImpactLabPathGuard.EnsureParentDirectory(outputPath);
                    RenderCamera(
                        rig.WorldCamera,
                        ImpactLabPathGuard.ResolveProjectRelativePath(
                            outputPath));
                }

                viewmodel.SetSelectedSlot(0);
                Debug.Log(
                    "[ImpactLab] Stage 17 visual audit rendered to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(
                        VisualOutputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void RenderCamera(Camera camera, string absoluteOutputPath)
        {
            var renderTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32)
            {
                name = "Stage17_WeaponPreview_RT",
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

        private static string[] CaptureActionIds(InputActionMap map)
        {
            var ids = new string[map.actions.Count * 2];
            for (int index = 0; index < map.actions.Count; index++)
            {
                ids[index * 2] = map.actions[index].name;
                ids[(index * 2) + 1] = map.actions[index].id.ToString();
            }

            return ids;
        }

        private static void RequireActionIdsUnchanged(
            InputActionMap map,
            string[] expected)
        {
            Require(
                expected != null &&
                expected.Length == map.actions.Count * 2,
                "Gameplay action count changed while rebinding.");
            for (int index = 0; index < map.actions.Count; index++)
            {
                InputAction action =
                    map.FindAction(expected[index * 2], true);
                Require(
                    action.id.ToString() == expected[(index * 2) + 1],
                    "Rebinding changed action GUID: " + action.name);
            }
        }

        private static void ReplaceSimpleBindings(
            InputAction action,
            string primary,
            string secondary = null)
        {
            EraseBindings(action);
            action.AddBinding(primary);
            if (!string.IsNullOrEmpty(secondary))
            {
                action.AddBinding(secondary);
            }
        }

        private static void EraseBindings(InputAction action)
        {
            while (action.bindings.Count > 0)
            {
                action.ChangeBinding(0).Erase();
            }
        }

        private static bool HasSimpleBinding(
            InputAction action,
            string path)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                if (!binding.isComposite &&
                    !binding.isPartOfComposite &&
                    string.Equals(
                        binding.path,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasDirectionalWheelComposite(
            InputAction action,
            bool expectsNegativeDirection)
        {
            string expectedMinimum = expectsNegativeDirection
                ? "min=-1"
                : "min=0";
            string expectedMaximum = expectsNegativeDirection
                ? "max=0"
                : "max=1";
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                string processors = binding.processors ?? string.Empty;
                if (binding.isPartOfComposite &&
                    string.Equals(
                        binding.path,
                        "<Mouse>/scroll/y",
                        StringComparison.OrdinalIgnoreCase) &&
                    processors.IndexOf(
                        "clamp",
                        StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMinimum,
                        StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMaximum,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasShiftFComposite(InputAction action)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding composite = action.bindings[index];
                if (!composite.isComposite ||
                    composite.path == null ||
                    composite.path.IndexOf(
                        "ButtonWithOneModifier",
                        StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                bool modifier = false;
                bool button = false;
                for (int partIndex = index + 1;
                     partIndex < action.bindings.Count &&
                     action.bindings[partIndex].isPartOfComposite;
                     partIndex++)
                {
                    InputBinding part = action.bindings[partIndex];
                    modifier |=
                        string.Equals(
                            part.name,
                            "Modifier",
                            StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(
                            part.path,
                            "<Keyboard>/shift",
                            StringComparison.OrdinalIgnoreCase);
                    button |=
                        string.Equals(
                            part.name,
                            "Button",
                            StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(
                            part.path,
                            "<Keyboard>/f",
                            StringComparison.OrdinalIgnoreCase);
                }

                if (modifier && button)
                {
                    return true;
                }
            }

            return false;
        }

        private static T GetOrAddUniqueComponent<T>(GameObject root)
            where T : Component
        {
            T[] components = root.GetComponents<T>();
            Require(
                components.Length <= 1,
                root.name + " contains duplicate " + typeof(T).Name + ".");
            return components.Length == 1
                ? components[0]
                : root.AddComponent<T>();
        }

        private static T RequireSingleComponent<T>(GameObject root)
            where T : Component
        {
            T[] components = root.GetComponents<T>();
            Require(
                components.Length == 1,
                root.name + " must contain exactly one " + typeof(T).Name + ".");
            return components[0];
        }

        private static T RequireSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T[] components = GetSceneComponents<T>(scene);
            Require(
                components.Length == 1,
                scene.path + " must contain exactly one " + typeof(T).Name + ".");
            return components[0];
        }

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                count += roots[index]
                    .GetComponentsInChildren<T>(includeInactive: true)
                    .Length;
            }

            var result = new T[count];
            int cursor = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                T[] components = roots[index]
                    .GetComponentsInChildren<T>(includeInactive: true);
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

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string name)
        {
            SerializedProperty property = serialized.FindProperty(name);
            Require(property != null, "Serialized property is missing: " + name);
            return property;
        }

        private static void SetObject(
            SerializedObject serialized,
            string name,
            UnityEngine.Object value)
        {
            RequireProperty(serialized, name).objectReferenceValue = value;
        }

        private static void SetFloat(
            SerializedObject serialized,
            string name,
            float value)
        {
            RequireProperty(serialized, name).floatValue = value;
        }

        private static void SetInteger(
            SerializedObject serialized,
            string name,
            int value)
        {
            RequireProperty(serialized, name).intValue = value;
        }

        private static void SetBoolean(
            SerializedObject serialized,
            string name,
            bool value)
        {
            RequireProperty(serialized, name).boolValue = value;
        }

        private static void SetLong(
            SerializedObject serialized,
            string name,
            uint value)
        {
            RequireProperty(serialized, name).longValue = value;
        }

        private static void SetString(
            SerializedObject serialized,
            string name,
            string value)
        {
            RequireProperty(serialized, name).stringValue = value;
        }

        private static void SetEnum(
            SerializedObject serialized,
            string name,
            int value)
        {
            RequireProperty(serialized, name).enumValueIndex = value;
        }

        private static T LoadRequiredAsset<T>(string path)
            where T : UnityEngine.Object
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(path);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset != null, "Required asset is missing: " + path);
            return asset;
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

        private readonly struct WeaponSpec
        {
            public WeaponSpec(
                string assetName,
                uint stableId,
                string displayName,
                WeaponFireMode fireMode,
                float roundsPerMinute,
                int magazineCapacity,
                int reserveRounds,
                float reloadDurationSeconds,
                float equipDurationSeconds,
                ProjectileArchetype projectileArchetype,
                string projectilePrefabPath,
                string viewmodelPrefabPath,
                float muzzleVelocityMetersPerSecond,
                float projectileMassKilograms,
                float gravityScale,
                float linearDragPerSecond,
                float maximumLifetimeSeconds,
                float maximumRangeMeters,
                float requestedImpactRadiusMeters,
                int pelletsPerShot,
                float spreadHalfAngleDegrees,
                SpreadSeedPolicy spreadSeedPolicy,
                float deformationEnergyMultiplier,
                float deformationRadiusMultiplier,
                float recoilDistanceMeters,
                float recoilPitchDegrees,
                float recoilReturnMetersPerSecond,
                float swayDistanceMeters,
                float swayRotationDegrees,
                float swayResponsePerSecond,
                float aimFieldOfViewDegrees,
                float aimTransitionSeconds = 0.14f,
                WeaponAimPresentationMode aimPresentationMode =
                    WeaponAimPresentationMode.Standard,
                float cameraRecoilPitchDegrees = 1.2f,
                float cameraRecoilRecoveryDegreesPerSecond = 12f,
                bool usesProceduralBolt = false,
                float boltTravelMeters = 0f,
                float boltLiftDegrees = 0f,
                WeaponReloadMode reloadMode = WeaponReloadMode.Magazine,
                bool usesProceduralPump = false,
                float pumpTravelMeters = 0f)
            {
                AssetName = assetName;
                StableId = stableId;
                DisplayName = displayName;
                FireMode = fireMode;
                RoundsPerMinute = roundsPerMinute;
                MagazineCapacity = magazineCapacity;
                ReserveRounds = reserveRounds;
                ReloadDurationSeconds = reloadDurationSeconds;
                ReloadMode = reloadMode;
                EquipDurationSeconds = equipDurationSeconds;
                ProjectileArchetype = projectileArchetype;
                ProjectilePrefabPath = projectilePrefabPath;
                ViewmodelPrefabPath = viewmodelPrefabPath;
                MuzzleVelocityMetersPerSecond = muzzleVelocityMetersPerSecond;
                ProjectileMassKilograms = projectileMassKilograms;
                GravityScale = gravityScale;
                LinearDragPerSecond = linearDragPerSecond;
                MaximumLifetimeSeconds = maximumLifetimeSeconds;
                MaximumRangeMeters = maximumRangeMeters;
                RequestedImpactRadiusMeters = requestedImpactRadiusMeters;
                PelletsPerShot = pelletsPerShot;
                SpreadHalfAngleDegrees = spreadHalfAngleDegrees;
                SpreadSeedPolicy = spreadSeedPolicy;
                DeformationEnergyMultiplier = deformationEnergyMultiplier;
                DeformationRadiusMultiplier = deformationRadiusMultiplier;
                RecoilDistanceMeters = recoilDistanceMeters;
                RecoilPitchDegrees = recoilPitchDegrees;
                RecoilReturnMetersPerSecond = recoilReturnMetersPerSecond;
                SwayDistanceMeters = swayDistanceMeters;
                SwayRotationDegrees = swayRotationDegrees;
                SwayResponsePerSecond = swayResponsePerSecond;
                AimFieldOfViewDegrees = aimFieldOfViewDegrees;
                AimTransitionSeconds = aimTransitionSeconds;
                AimPresentationMode = aimPresentationMode;
                CameraRecoilPitchDegrees = cameraRecoilPitchDegrees;
                CameraRecoilRecoveryDegreesPerSecond =
                    cameraRecoilRecoveryDegreesPerSecond;
                UsesProceduralBolt = usesProceduralBolt;
                BoltTravelMeters = boltTravelMeters;
                BoltLiftDegrees = boltLiftDegrees;
                UsesProceduralPump = usesProceduralPump;
                PumpTravelMeters = pumpTravelMeters;
            }

            public string AssetName { get; }
            public string DefinitionAssetPath =>
                WeaponDataFolder + "/" + AssetName + ".asset";
            public uint StableId { get; }
            public string DisplayName { get; }
            public WeaponFireMode FireMode { get; }
            public float RoundsPerMinute { get; }
            public int MagazineCapacity { get; }
            public int ReserveRounds { get; }
            public float ReloadDurationSeconds { get; }
            public WeaponReloadMode ReloadMode { get; }
            public float EquipDurationSeconds { get; }
            public ProjectileArchetype ProjectileArchetype { get; }
            public string ProjectilePrefabPath { get; }
            public string ViewmodelPrefabPath { get; }
            public float MuzzleVelocityMetersPerSecond { get; }
            public float ProjectileMassKilograms { get; }
            public float GravityScale { get; }
            public float LinearDragPerSecond { get; }
            public float MaximumLifetimeSeconds { get; }
            public float MaximumRangeMeters { get; }
            public float RequestedImpactRadiusMeters { get; }
            public int PelletsPerShot { get; }
            public float SpreadHalfAngleDegrees { get; }
            public SpreadSeedPolicy SpreadSeedPolicy { get; }
            public float DeformationEnergyMultiplier { get; }
            public float DeformationRadiusMultiplier { get; }
            public float RecoilDistanceMeters { get; }
            public float RecoilPitchDegrees { get; }
            public float RecoilReturnMetersPerSecond { get; }
            public float SwayDistanceMeters { get; }
            public float SwayRotationDegrees { get; }
            public float SwayResponsePerSecond { get; }
            public float AimFieldOfViewDegrees { get; }
            public float AimTransitionSeconds { get; }
            public WeaponAimPresentationMode AimPresentationMode { get; }
            public float CameraRecoilPitchDegrees { get; }
            public float CameraRecoilRecoveryDegreesPerSecond { get; }
            public bool UsesProceduralBolt { get; }
            public float BoltTravelMeters { get; }
            public float BoltLiftDegrees { get; }
            public bool UsesProceduralPump { get; }
            public float PumpTravelMeters { get; }
        }
    }
}
