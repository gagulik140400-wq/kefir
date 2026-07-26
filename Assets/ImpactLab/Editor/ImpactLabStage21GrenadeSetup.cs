using System;
using System.Globalization;
using System.IO;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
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
    /// Idempotent detailed Grenade Launcher pass. The approved donor remains an immutable,
    /// render-only source. Shell spin, pooled blast presentation, procedural breech geometry,
    /// ExplosionService configuration and the safe Polygon17 blast zone are first-party.
    /// </summary>
    public static class ImpactLabStage21GrenadeSetup
    {
        public const string PolygonRootName = "Stage21 Grenade Blast Zone";
        public const string MechanismRootName = "GrenadeLauncherMechanismRoot";
        public const string BoltHandleName =
            "ProceduralGrenadeBreechHandle";
        public const string FiringMarkName = "Grenade Firing Mark 13.5m";
        public const string BlastReferenceName = "Blast Detonation Reference";

        public const float GrenadeFuseSeconds = 2.25f;
        public const float MinimumContactSpeedMetersPerSecond = 2f;
        public const int MaximumBounceCount = 0;
        public const float Restitution = 0.42f;
        public const float Friction = 0.2f;
        public const float SpinDegreesPerSecond = 720f;
        public const float ExplosionRadiusMeters = 4.25f;
        public const float ExplosionPeakEnergyJoules = 2400f;
        public const float ExplosionFalloffExponent = 1f;
        public const float ExplosionDeformationRadiusMeters = 0.24f;
        public const float ExplosionPropagationSpeedMetersPerSecond = 40f;
        public const float MaximumRigidbodyImpulseNewtonSeconds = 120f;

        private const int GrenadeSlotIndex = 3;
        private const int GrenadePrewarmCapacity = 16;
        private const float GrenadePhysicalRadiusMeters = 0.024f;
        private const float GrenadeMassKilograms = 0.23f;
        private const float GrenadeGravityScale = 1f;
        private const float GrenadeLinearDragPerSecond = 0.04f;
        private const float GrenadeMaximumLifetimeSeconds = 2.4f;
        private const float GrenadeMaximumRangeMeters = 80f;
        private const float GrenadeRequestedImpactRadiusMeters = 0.24f;
        private const float GrenadeMuzzleVelocityMetersPerSecond = 32f;
        private const float GrenadeSpreadHalfAngleDegrees = 0.15f;
        private const float GrenadeTrailTimeSeconds = 0.24f;
        private const float GrenadeTrailStartWidthMeters = 0.026f;
        private const float GrenadeTrailEndWidthMeters = 0.0035f;
        private const float GrenadeTrailMinimumVertexDistanceMeters = 0.01f;
        private const int ExplosionEffectPoolCapacity = 8;
        private const float ExplosionEffectLifetimeSeconds = 1.35f;
        private const float BlastZoneRangeMeters = 13.5f;

        private const string GrenadeDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string GrenadeDonorPath =
            "Assets/ImpactLab/Prefabs/Weapons/WPN_GrenadeLauncher_DonorCandidate.prefab";
        private const string GrenadeProjectilePath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab";
        private const string GrenadeTrailMaterialPath =
            "Assets/ImpactLab/Content/Projectiles/Materials/MAT_GrenadeShellTrail.mat";
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string Stage18TargetRootName =
            "Stage18 Pistol Calibration Range";
        private const string FlashPrefabPath =
            "Assets/ImpactLab/Content/Feedback/Stage24/Prefabs/VFX_Muzzle_GrenadeLauncher.prefab";
        private const string FireAudioPath =
            "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_GrenadeLauncherFire.wav";
        private const string ReloadAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/gunreload1.wav";
        private const string ExplosionAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringSpringMechanicalExplosion/Source/Audio/mechanical_explosion.wav";
        private const string WarmPolymerMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_WarmPolymer.mat";
        private const string GunmetalMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_Gunmetal.mat";
        private const string SafetyAccentMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_SafetyAccent.mat";
        private const string ExplosionCoreMaterialPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/MAT_GrenadeExplosionCore.mat";
        private const string ExplosionShockwaveMaterialPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/MAT_GrenadeExplosionShockwave.mat";
        private const string SpentCaseMaterialPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/MAT_GrenadeSpentCase.mat";
        private const string BlastZoneMaterialPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/MAT_GrenadeBlastZone.mat";
        private const string ExplosionEffectPrefabPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Prefabs/VFX_GrenadeExplosion.prefab";
        private const string SpentCasePrefabPath =
            "Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Prefabs/VFX_GrenadeSpentCase.prefab";
        private const string DefaultVisualOutputFolder = "work/stage21/visual";
        private const string VisualOutputArgument =
            "-impactLabStage21VisualOutput";

        private static readonly Vector3 FiringMarkPosition =
            new Vector3(0f, 0.02f, -3.5f);
        private static readonly Vector3 BlastReferencePosition =
            new Vector3(0f, 1.25f, 10f);
        private static readonly Vector3 GrenadeSlotLocalPosition =
            new Vector3(-0.045f, -0.01f, 0.12f);
        private static readonly Vector3 GrenadeSlotLocalScale =
            Vector3.one * 0.82f;
        private static readonly Vector3 BoltRestLocalPosition =
            new Vector3(0f, -0.028f, 0.29f);

        [MenuItem("Tools/Impact Lab/Stage 21/Build Detailed Grenade Launcher")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            RunForTests();
            Debug.Log("[ImpactLab] Stage 21 detailed Grenade Launcher authoring passed.");
        }

        public static void RunBatch()
        {
            try
            {
                RunForTests();
                Debug.Log("[ImpactLab] Stage 21 detailed Grenade Launcher authoring passed.");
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

        [MenuItem("Tools/Impact Lab/Stage 21/Capture Grenade Visual Audit")]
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
                    "Stage 21 authoring is not semantically idempotent.");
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
            ValidateDonorSource();
            ValidateGrenadeProjectile();
            ValidateExplosionPresentation();
            ValidateBootstrap();
            ValidatePlayerPrefab();
            ValidatePolygonScene();
        }

        private static string BuildAndValidatePass()
        {
            EnsureFirstPartyPresentationAssets();
            ConfigureGrenadeProjectile();
            ConfigureGrenadeDefinition();
            ConfigureBootstrap();
            WirePlayerPrefab();
            ConfigurePolygonBlastZone();
            AssetDatabase.SaveAssets();
            ValidateForTests();
            return BuildSemanticSignature();
        }

        private static void GuardPaths()
        {
            string[] paths =
            {
                GrenadeDefinitionPath,
                PlayerPrefabPath,
                GrenadeDonorPath,
                GrenadeProjectilePath,
                GrenadeTrailMaterialPath,
                BootstrapScenePath,
                PolygonScenePath,
                FlashPrefabPath,
                FireAudioPath,
                ReloadAudioPath,
                ExplosionAudioPath,
                WarmPolymerMaterialPath,
                GunmetalMaterialPath,
                SafetyAccentMaterialPath,
                ExplosionCoreMaterialPath,
                ExplosionShockwaveMaterialPath,
                SpentCaseMaterialPath,
                BlastZoneMaterialPath,
                ExplosionEffectPrefabPath,
                SpentCasePrefabPath,
                DefaultVisualOutputFolder
            };
            for (int index = 0; index < paths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(paths[index]);
            }
        }

        private static void EnsureFirstPartyPresentationAssets()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Require(unlit != null && lit != null, "Required URP shaders are unavailable.");

            Material core = UpsertMaterial(
                ExplosionCoreMaterialPath,
                "MAT_GrenadeExplosionCore",
                unlit,
                new Color(1f, 0.28f, 0.025f, 0.82f),
                transparent: true,
                additive: true,
                emissionMultiplier: 4.5f);
            Material shockwave = UpsertMaterial(
                ExplosionShockwaveMaterialPath,
                "MAT_GrenadeExplosionShockwave",
                unlit,
                new Color(1f, 0.72f, 0.18f, 0.34f),
                transparent: true,
                additive: true,
                emissionMultiplier: 2.4f);
            Material spentCase = UpsertMaterial(
                SpentCaseMaterialPath,
                "MAT_GrenadeSpentCase",
                lit,
                new Color(0.32f, 0.39f, 0.15f, 1f),
                transparent: false,
                additive: false,
                emissionMultiplier: 0f);
            UpsertMaterial(
                BlastZoneMaterialPath,
                "MAT_GrenadeBlastZone",
                unlit,
                new Color(1f, 0.35f, 0.035f, 0.32f),
                transparent: true,
                additive: false,
                emissionMultiplier: 1.2f);

            BuildExplosionEffectPrefab(core, shockwave);
            BuildSpentCasePrefab(spentCase);
        }

        private static Material UpsertMaterial(
            string path,
            string assetName,
            Shader shader,
            Color color,
            bool transparent,
            bool additive,
            float emissionMultiplier)
        {
            ImpactLabPathGuard.EnsureParentDirectory(path);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Require(
                    AssetDatabase.LoadMainAssetAtPath(path) == null,
                    "Owned material path contains a non-material asset: " + path);
                material = new Material(shader)
                {
                    name = assetName
                };
                AssetDatabase.CreateAsset(material, path);
            }

            material.name = assetName;
            material.shader = shader;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_EmissionColor"))
            {
                if (emissionMultiplier > 0f)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", color * emissionMultiplier);
                }
                else
                {
                    material.DisableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", Color.black);
                }
            }

            if (transparent)
            {
                SetMaterialFloatIfPresent(material, "_Surface", 1f);
                SetMaterialFloatIfPresent(material, "_ZWrite", 0f);
                SetMaterialFloatIfPresent(
                    material,
                    "_SrcBlend",
                    (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                SetMaterialFloatIfPresent(
                    material,
                    "_DstBlend",
                    additive
                        ? (float)UnityEngine.Rendering.BlendMode.One
                        : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                SetMaterialFloatIfPresent(material, "_Surface", 0f);
                SetMaterialFloatIfPresent(material, "_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = -1;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetMaterialFloatIfPresent(
            Material material,
            string propertyName,
            float value)
        {
            if (material.HasProperty(propertyName))
            {
                material.SetFloat(propertyName, value);
            }
        }

        private static void BuildExplosionEffectPrefab(
            Material coreMaterial,
            Material shockwaveMaterial)
        {
            ImpactLabPathGuard.EnsureParentDirectory(ExplosionEffectPrefabPath);
            GameObject root = new GameObject("VFX_GrenadeExplosion");
            try
            {
                root.AddComponent<ExplosionEffectInstance>();
                AudioSource audioSource = root.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 70f;
                audioSource.rolloffMode = AudioRolloffMode.Logarithmic;

                CreateBurstParticles(
                    root.transform,
                    "CoreBurst",
                    coreMaterial,
                    burstCount: 30,
                    durationSeconds: 0.42f,
                    lifetimeSeconds: 0.48f,
                    startSpeedMetersPerSecond: 6.5f,
                    startSizeMeters: 0.32f,
                    shapeRadiusMeters: 0.18f,
                    startColor: new Color(1f, 0.31f, 0.035f, 0.88f));
                CreateBurstParticles(
                    root.transform,
                    "PressureWave",
                    shockwaveMaterial,
                    burstCount: 22,
                    durationSeconds: 0.7f,
                    lifetimeSeconds: 0.72f,
                    startSpeedMetersPerSecond: 10f,
                    startSizeMeters: 0.24f,
                    shapeRadiusMeters: 0.08f,
                    startColor: new Color(1f, 0.74f, 0.2f, 0.38f));

                bool success;
                PrefabUtility.SaveAsPrefabAsset(
                    root,
                    ExplosionEffectPrefabPath,
                    out success);
                Require(success, "Grenade explosion effect prefab could not be saved.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateBurstParticles(
            Transform parent,
            string name,
            Material material,
            int burstCount,
            float durationSeconds,
            float lifetimeSeconds,
            float startSpeedMetersPerSecond,
            float startSizeMeters,
            float shapeRadiusMeters,
            Color startColor)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            ParticleSystem particles = child.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.duration = durationSeconds;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = lifetimeSeconds;
            main.startSpeed = startSpeedMetersPerSecond;
            main.startSize = startSizeMeters;
            main.startColor = startColor;
            main.maxParticles = burstCount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.None;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(
                new[]
                {
                    new ParticleSystem.Burst(0f, (short)burstCount)
                });

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = shapeRadiusMeters;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime =
                particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(
                new Gradient
                {
                    colorKeys = new[]
                    {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(startColor, 1f)
                    },
                    alphaKeys = new[]
                    {
                        new GradientAlphaKey(startColor.a, 0f),
                        new GradientAlphaKey(0f, 1f)
                    }
                });

            ParticleSystemRenderer renderer =
                child.GetComponent<ParticleSystemRenderer>();
            Require(renderer != null, name + " particle renderer is missing.");
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void BuildSpentCasePrefab(Material material)
        {
            ImpactLabPathGuard.EnsureParentDirectory(SpentCasePrefabPath);
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            try
            {
                root.name = "VFX_GrenadeSpentCase";
                Collider collider = root.GetComponent<Collider>();
                if (collider != null)
                {
                    UnityEngine.Object.DestroyImmediate(collider);
                }

                root.transform.localScale = new Vector3(0.038f, 0.065f, 0.038f);
                Renderer renderer = root.GetComponent<Renderer>();
                Require(renderer != null, "Grenade spent case renderer is missing.");
                renderer.sharedMaterial = material;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");
                root.layer = weaponLayer;

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, SpentCasePrefabPath, out success);
                Require(success, "Grenade spent case prefab could not be saved.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureGrenadeProjectile()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GrenadeProjectilePath);
            Require(root != null, "Grenade shell prefab could not be loaded.");
            try
            {
                BallisticProjectile projectile =
                    RequireSingleComponent<BallisticProjectile>(root);
                Transform spinRoot = FindDirectChild(root.transform, "SpinRoot");
                if (spinRoot == null)
                {
                    var spinRootObject = new GameObject("SpinRoot");
                    spinRootObject.transform.SetParent(root.transform, false);
                    spinRoot = spinRootObject.transform;
                }

                spinRoot.localPosition = Vector3.zero;
                spinRoot.localRotation = Quaternion.identity;
                spinRoot.localScale = Vector3.one;

                Transform visual = WeaponDefinition.FindNamedDescendant(
                    root.transform,
                    "Visual_ZForward");
                Require(visual != null, "Grenade Visual_ZForward is missing.");
                if (visual.parent != spinRoot)
                {
                    visual.SetParent(spinRoot, worldPositionStays: false);
                }

                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                visual.localScale = new Vector3(0.045f, 0.072f, 0.045f);

                Material surfaceMaterial =
                    visual.GetComponent<MeshRenderer>() != null
                        ? visual.GetComponent<MeshRenderer>().sharedMaterial
                        : null;
                Require(
                    surfaceMaterial != null,
                    "Grenade Visual_ZForward requires a material.");
                EnsureProjectileSpinWitness(spinRoot, surfaceMaterial);

                var serializedProjectile = new SerializedObject(projectile);
                SetObject(serializedProjectile, "spinRoot", spinRoot);
                serializedProjectile.ApplyModifiedPropertiesWithoutUndo();

                TrailRenderer trail = root.GetComponent<TrailRenderer>();
                Require(trail != null, "Grenade shell root TrailRenderer is missing.");
                Material trailMaterial =
                    LoadRequired<Material>(GrenadeTrailMaterialPath);
                Color trailColor = new Color(1f, 0.34f, 0.08f, 0.68f);
                trail.sharedMaterial = trailMaterial;
                trail.time = GrenadeTrailTimeSeconds;
                trail.minVertexDistance =
                    GrenadeTrailMinimumVertexDistanceMeters;
                trail.startWidth = GrenadeTrailStartWidthMeters;
                trail.endWidth = GrenadeTrailEndWidthMeters;
                trail.startColor = trailColor;
                trail.endColor = new Color(
                    trailColor.r,
                    trailColor.g,
                    trailColor.b,
                    0f);
                trail.numCornerVertices = 2;
                trail.numCapVertices = 2;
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

                bool success;
                PrefabUtility.SaveAsPrefabAsset(
                    root,
                    GrenadeProjectilePath,
                    out success);
                Require(success, "Grenade shell prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureProjectileSpinWitness(
            Transform spinRoot,
            Material material)
        {
            Transform existing = FindDirectChild(spinRoot, "SpinWitness");
            GameObject witness;
            if (existing == null ||
                existing.GetComponent<MeshFilter>() == null ||
                existing.GetComponent<MeshRenderer>() == null)
            {
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                witness = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                witness.name = "SpinWitness";
                witness.transform.SetParent(spinRoot, false);
            }
            else
            {
                witness = existing.gameObject;
            }

            Collider collider = witness.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            witness.transform.localPosition = new Vector3(0.052f, 0f, 0f);
            witness.transform.localRotation = Quaternion.identity;
            witness.transform.localScale = Vector3.one * 0.014f;
            witness.layer = spinRoot.gameObject.layer;
            MeshRenderer renderer = witness.GetComponent<MeshRenderer>();
            Require(renderer != null, "Grenade spin witness renderer is missing.");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void ConfigureGrenadeDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(GrenadeDefinitionPath);
            var serialized = new SerializedObject(definition);

            SetLong(serialized, "stableId", 1704L);
            SetString(serialized, "displayName", "Grenade Launcher");
            SetEnum(serialized, "fireMode", (int)WeaponFireMode.SemiAutomatic);
            SetFloat(serialized, "roundsPerMinute", 24f);
            SetInteger(serialized, "magazineCapacity", 1);
            SetInteger(serialized, "reserveRounds", 10);
            SetFloat(serialized, "reloadDurationSeconds", 2.35f);
            SetEnum(serialized, "reloadMode", (int)WeaponReloadMode.Magazine);
            SetFloat(serialized, "equipDurationSeconds", 0.38f);
            SetEnum(
                serialized,
                "projectileArchetype",
                (int)ProjectileArchetype.GrenadeShell);
            SetObject(
                serialized,
                "projectilePrefab",
                LoadRequired<GameObject>(GrenadeProjectilePath));
            SetFloat(
                serialized,
                "muzzleVelocityMetersPerSecond",
                GrenadeMuzzleVelocityMetersPerSecond);
            SetFloat(
                serialized,
                "projectileMassKilograms",
                GrenadeMassKilograms);
            SetFloat(serialized, "gravityScale", GrenadeGravityScale);
            SetFloat(
                serialized,
                "linearDragPerSecond",
                GrenadeLinearDragPerSecond);
            SetFloat(
                serialized,
                "maximumLifetimeSeconds",
                GrenadeMaximumLifetimeSeconds);
            SetFloat(
                serialized,
                "maximumRangeMeters",
                GrenadeMaximumRangeMeters);
            SetFloat(
                serialized,
                "requestedImpactRadiusMeters",
                GrenadeRequestedImpactRadiusMeters);
            SetInteger(serialized, "pelletsPerShot", 1);
            SetFloat(
                serialized,
                "spreadHalfAngleDegrees",
                GrenadeSpreadHalfAngleDegrees);
            SetEnum(
                serialized,
                "spreadSeedPolicy",
                (int)SpreadSeedPolicy.StableWeaponSequence);
            SetFloat(serialized, "deformationEnergyMultiplier", 1f);
            SetFloat(serialized, "deformationRadiusMultiplier", 1f);

            SetEnum(
                serialized,
                "grenadeDetonationMode",
                (int)GrenadeDetonationMode.ContactOrFuse);
            SetFloat(serialized, "grenadeFuseSeconds", GrenadeFuseSeconds);
            SetFloat(
                serialized,
                "grenadeMinimumContactSpeedMetersPerSecond",
                MinimumContactSpeedMetersPerSecond);
            SetInteger(
                serialized,
                "grenadeMaximumBounceCount",
                MaximumBounceCount);
            SetFloat(serialized, "grenadeRestitution", Restitution);
            SetFloat(serialized, "grenadeFriction", Friction);
            SetFloat(
                serialized,
                "grenadeSpinDegreesPerSecond",
                SpinDegreesPerSecond);
            SetFloat(
                serialized,
                "explosionRadiusMeters",
                ExplosionRadiusMeters);
            SetFloat(
                serialized,
                "explosionPeakEnergyJoules",
                ExplosionPeakEnergyJoules);
            SetFloat(
                serialized,
                "explosionFalloffExponent",
                ExplosionFalloffExponent);
            SetFloat(
                serialized,
                "explosionDeformationRadiusMeters",
                ExplosionDeformationRadiusMeters);
            SetFloat(
                serialized,
                "explosionPropagationSpeedMetersPerSecond",
                ExplosionPropagationSpeedMetersPerSecond);
            SetFloat(
                serialized,
                "explosionMaximumRigidbodyImpulseNewtonSeconds",
                MaximumRigidbodyImpulseNewtonSeconds);

            SetObject(
                serialized,
                "viewmodelPrefab",
                LoadRequired<GameObject>(GrenadeDonorPath));
            SetFloat(serialized, "recoilDistanceMeters", 0.105f);
            SetFloat(serialized, "recoilPitchDegrees", 14f);
            SetFloat(serialized, "recoilReturnMetersPerSecond", 0.38f);
            SetFloat(serialized, "swayDistanceMeters", 0.006f);
            SetFloat(serialized, "swayRotationDegrees", 1.2f);
            SetFloat(serialized, "swayResponsePerSecond", 8f);
            SetFloat(serialized, "aimFieldOfViewDegrees", 55f);
            SetFloat(serialized, "aimTransitionSeconds", 0.16f);
            SetEnum(
                serialized,
                "aimPresentationMode",
                (int)WeaponAimPresentationMode.Standard);
            SetFloat(serialized, "cameraRecoilPitchDegrees", 4.5f);
            SetFloat(
                serialized,
                "cameraRecoilRecoveryDegreesPerSecond",
                11f);
            SetBoolean(serialized, "usesProceduralBolt", true);
            SetFloat(serialized, "boltTravelMeters", 0.09f);
            SetFloat(serialized, "boltLiftDegrees", 38f);
            SetBoolean(serialized, "usesProceduralPump", false);
            SetFloat(serialized, "pumpTravelMeters", 0f);

            SetObject(
                serialized,
                "muzzleVfxPrefab",
                LoadRequired<GameObject>(FlashPrefabPath));
            SetObject(
                serialized,
                "shellEjectionPrefab",
                LoadRequired<GameObject>(SpentCasePrefabPath));
            SetFloat(serialized, "shellLifetimeSeconds", 1.25f);
            SetFloat(
                serialized,
                "shellEjectionSpeedMetersPerSecond",
                1.2f);
            SetFloat(
                serialized,
                "shellEjectionUpSpeedMetersPerSecond",
                1.1f);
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

        private static void ConfigureBootstrap()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ServiceBootstrap bootstrap =
                RequireSingleSceneComponent<ServiceBootstrap>(scene);
            ExplosionService[] services =
                GetSceneComponents<ExplosionService>(scene);
            ExplosionService service;
            if (services.Length == 0)
            {
                service = bootstrap.gameObject.AddComponent<ExplosionService>();
            }
            else
            {
                Require(
                    services.Length == 1 && services[0].gameObject == bootstrap.gameObject,
                    "Bootstrap requires one ExplosionService on ServiceBootstrap.");
                service = services[0];
            }

            int playerWeaponLayer = LayerMask.NameToLayer(
                FirstPersonCameraRig.PlayerWeaponLayerName);
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            Require(
                playerWeaponLayer >= 0 && replayGhostLayer >= 0,
                "PlayerWeapon and ReplayGhost layers are required.");
            int blastQueryMask =
                ~((1 << playerWeaponLayer) | (1 << replayGhostLayer));

            var serializedService = new SerializedObject(service);
            SetInteger(serializedService, "overlapBufferCapacity", 128);
            SetInteger(serializedService, "lineOfSightBufferCapacity", 32);
            SetInteger(serializedService, "receiverCapacity", 32);
            SetInteger(serializedService, "rigidbodyCapacity", 32);
            SetInteger(serializedService, "overlapLayerMask", blastQueryMask);
            SetInteger(serializedService, "receiverLayerMask", blastQueryMask);
            SetInteger(serializedService, "occlusionLayerMask", blastQueryMask);
            SetInteger(serializedService, "rigidbodyForceLayerMask", 0);
            SetObject(
                serializedService,
                "explosionEffectPrefab",
                LoadRequired<GameObject>(ExplosionEffectPrefabPath));
            SetInteger(
                serializedService,
                "effectPoolCapacity",
                ExplosionEffectPoolCapacity);
            SetFloat(
                serializedService,
                "effectLifetimeSeconds",
                ExplosionEffectLifetimeSeconds);
            SetObject(
                serializedService,
                "explosionAudioClip",
                LoadRequired<AudioClip>(ExplosionAudioPath));
            SetFloat(serializedService, "explosionAudioVolume", 0.9f);
            serializedService.ApplyModifiedPropertiesWithoutUndo();

            ProjectilePool pool =
                RequireSingleSceneComponent<ProjectilePool>(scene);
            var serializedPool = new SerializedObject(pool);
            SerializedProperty definitions =
                RequireProperty(serializedPool, "definitions");
            SerializedProperty grenadeDefinition = FindProjectileDefinition(
                definitions,
                ProjectileArchetype.GrenadeShell);
            Require(
                grenadeDefinition != null,
                "Bootstrap ProjectilePool is missing GrenadeShell.");
            RequireRelative(
                grenadeDefinition,
                "visualPrefab").objectReferenceValue =
                LoadRequired<GameObject>(GrenadeProjectilePath);
            RequireRelative(grenadeDefinition, "prewarmCapacity").intValue =
                GrenadePrewarmCapacity;
            RequireRelative(
                grenadeDefinition,
                "physicalRadiusMeters").floatValue =
                GrenadePhysicalRadiusMeters;
            RequireRelative(grenadeDefinition, "massKilograms").floatValue =
                GrenadeMassKilograms;
            RequireRelative(grenadeDefinition, "gravityScale").floatValue =
                GrenadeGravityScale;
            RequireRelative(
                grenadeDefinition,
                "linearDragPerSecond").floatValue =
                GrenadeLinearDragPerSecond;
            RequireRelative(
                grenadeDefinition,
                "maximumLifetimeSeconds").floatValue =
                GrenadeMaximumLifetimeSeconds;
            RequireRelative(
                grenadeDefinition,
                "maximumRangeMeters").floatValue =
                GrenadeMaximumRangeMeters;
            RequireRelative(
                grenadeDefinition,
                "requestedImpactRadiusMeters").floatValue =
                GrenadeRequestedImpactRadiusMeters;
            RequireRelative(grenadeDefinition, "impactKind").enumValueIndex =
                (int)ImpactKind.Bullet;
            serializedPool.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Bootstrap grenade/explosion configuration could not be saved.");
        }

        private static SerializedProperty FindProjectileDefinition(
            SerializedProperty definitions,
            ProjectileArchetype archetype)
        {
            SerializedProperty result = null;
            for (int index = 0; index < definitions.arraySize; index++)
            {
                SerializedProperty candidate =
                    definitions.GetArrayElementAtIndex(index);
                if (RequireRelative(candidate, "archetype").enumValueIndex !=
                    (int)archetype)
                {
                    continue;
                }

                Require(
                    result == null,
                    "Bootstrap ProjectilePool contains duplicate " +
                    archetype +
                    " definitions.");
                result = candidate;
            }

            return result;
        }

        private static void WirePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                GameObject slot = viewmodel.GetSlotRoot(GrenadeSlotIndex);
                Require(slot != null, "Grenade Launcher inventory slot is missing.");
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(weaponLayer >= 0, "PlayerWeapon layer is missing.");

                // The donor was authored at a larger first-person scale than the
                // other three slots. Keep its source prefab untouched and apply
                // a stable instance pose so the breech does not obscure the aim
                // point or leave the weapon-camera frame.
                slot.transform.localPosition = GrenadeSlotLocalPosition;
                slot.transform.localRotation = Quaternion.identity;
                slot.transform.localScale = GrenadeSlotLocalScale;

                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
                    "Muzzle");
                Require(muzzle != null, "Grenade Launcher Muzzle is missing.");
                Transform anchor = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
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

                EnsureProceduralBreech(slot, weaponLayer);

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out success);
                Require(
                    success,
                    "Detailed Grenade Launcher player prefab could not be saved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureProceduralBreech(GameObject slot, int layer)
        {
            Material warmPolymer =
                LoadRequired<Material>(WarmPolymerMaterialPath);
            Material gunmetal =
                LoadRequired<Material>(GunmetalMaterialPath);
            Material safetyAccent =
                LoadRequired<Material>(SafetyAccentMaterialPath);
            Transform legacyBreech = WeaponDefinition.FindNamedDescendant(
                slot.transform,
                "SM_WPN_GL_FirstPartyBreech");
            MeshRenderer legacyRenderer = legacyBreech != null
                ? legacyBreech.GetComponent<MeshRenderer>()
                : null;
            Require(
                legacyRenderer != null,
                "Grenade Launcher derived breech renderer is missing.");
            // Keep the approved donor prefab immutable. The old boxy derived
            // receiver is disabled only on the player instance and replaced by
            // a compact cylindrical receiver that reads clearly in first person.
            legacyRenderer.enabled = false;

            Transform mechanism = FindDirectChild(
                slot.transform,
                MechanismRootName);
            if (mechanism == null)
            {
                var mechanismObject = new GameObject(MechanismRootName);
                mechanismObject.transform.SetParent(slot.transform, false);
                mechanism = mechanismObject.transform;
            }

            mechanism.localPosition = Vector3.zero;
            mechanism.localRotation = Quaternion.identity;
            mechanism.localScale = Vector3.one;
            mechanism.gameObject.layer = layer;

            EnsurePrimitiveChild(
                mechanism,
                "ReceiverSleeve",
                PrimitiveType.Cylinder,
                new Vector3(0f, 0.055f, 0.18f),
                new Vector3(0.07f, 0.11f, 0.07f),
                gunmetal,
                layer,
                Quaternion.Euler(90f, 0f, 0f));
            EnsurePrimitiveChild(
                mechanism,
                "ReceiverSafetyRing",
                PrimitiveType.Cylinder,
                new Vector3(0f, 0.055f, 0.275f),
                new Vector3(0.073f, 0.012f, 0.073f),
                safetyAccent,
                layer,
                Quaternion.Euler(90f, 0f, 0f));

            Transform obsoleteHandle = FindDirectChild(
                mechanism,
                "ProceduralBoltHandle");
            if (obsoleteHandle != null)
            {
                UnityEngine.Object.DestroyImmediate(obsoleteHandle.gameObject);
            }

            Transform handle = FindDirectChild(mechanism, BoltHandleName);
            if (handle == null)
            {
                var handleObject = new GameObject(BoltHandleName);
                handleObject.transform.SetParent(mechanism, false);
                handle = handleObject.transform;
            }

            handle.localPosition = BoltRestLocalPosition;
            handle.localRotation = Quaternion.identity;
            handle.localScale = Vector3.one;
            handle.gameObject.layer = layer;

            EnsurePrimitiveChild(
                handle,
                "BreechBlock",
                PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.074f, 0.064f, 0.095f),
                warmPolymer,
                layer);
            EnsurePrimitiveChild(
                handle,
                "BreechSafetyBand",
                PrimitiveType.Cube,
                new Vector3(0f, 0f, -0.039f),
                new Vector3(0.078f, 0.068f, 0.012f),
                safetyAccent,
                layer);
            EnsurePrimitiveChild(
                handle,
                "BreechHinge",
                PrimitiveType.Cylinder,
                new Vector3(-0.045f, 0f, 0.035f),
                new Vector3(0.018f, 0.06f, 0.018f),
                safetyAccent,
                layer,
                Quaternion.Euler(0f, 0f, 90f));

            SetLayerRecursively(mechanism.gameObject, layer);
        }

        private static GameObject EnsurePrimitiveChild(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            int layer,
            Quaternion? localRotation = null)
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
            primitive.transform.localRotation =
                localRotation ?? Quaternion.identity;
            primitive.transform.localScale = localScale;
            MeshRenderer renderer = primitive.GetComponent<MeshRenderer>();
            Require(renderer != null, name + " renderer is missing.");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return primitive;
        }

        private static void ConfigurePolygonBlastZone()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject targetRange =
                FindSceneRoot(scene, Stage18TargetRootName);
            Require(
                targetRange != null,
                "Polygon17 Stage 18 five-target row is required.");
            Require(
                CountDirectDeformableTargetChildren(targetRange.transform) == 5,
                "Polygon17 Stage 18 target row must retain five target instances.");

            DestroySceneRootIfPresent(scene, PolygonRootName);
            var root = new GameObject(PolygonRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material zoneMaterial =
                LoadRequired<Material>(BlastZoneMaterialPath);

            CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                FiringMarkName,
                root.transform,
                FiringMarkPosition,
                new Vector3(1.25f, 0.018f, 1.25f),
                zoneMaterial);
            var aimOrigin = new GameObject("Aim Origin");
            aimOrigin.transform.SetParent(root.transform, false);
            aimOrigin.transform.position =
                new Vector3(
                    FiringMarkPosition.x,
                    1.62f,
                    FiringMarkPosition.z);
            aimOrigin.transform.rotation = Quaternion.LookRotation(
                BlastReferencePosition - aimOrigin.transform.position,
                Vector3.up);

            CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                "Grenade Arc Centerline",
                root.transform,
                new Vector3(0f, 0.014f, 3.25f),
                new Vector3(0.035f, 0.014f, 6.75f),
                zoneMaterial);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Cylinder,
                "Blast Radius Footprint 4.25m",
                root.transform,
                new Vector3(
                    BlastReferencePosition.x,
                    0.012f,
                    BlastReferencePosition.z),
                new Vector3(
                    ExplosionRadiusMeters * 2f,
                    0.01f,
                    ExplosionRadiusMeters * 2f),
                zoneMaterial);
            CreateRenderOnlyPrimitive(
                PrimitiveType.Sphere,
                BlastReferenceName,
                root.transform,
                BlastReferencePosition,
                Vector3.one * 0.22f,
                zoneMaterial);

            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Backstop",
                root.transform,
                new Vector3(0f, 2.5f, 16.25f),
                new Vector3(22f, 5f, 0.65f),
                zoneMaterial);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Left Containment Berm",
                root.transform,
                new Vector3(-10.5f, 1.75f, 10f),
                new Vector3(1.4f, 3.5f, 13f),
                zoneMaterial);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Right Containment Berm",
                root.transform,
                new Vector3(10.5f, 1.75f, 10f),
                new Vector3(1.4f, 3.5f, 13f),
                zoneMaterial);
            CreateWarningPanel(
                root.transform,
                "Warning - Blast Zone Left",
                new Vector3(-6.6f, 1.2f, -1.1f),
                zoneMaterial);
            CreateWarningPanel(
                root.transform,
                "Warning - Blast Zone Right",
                new Vector3(6.6f, 1.2f, -1.1f),
                zoneMaterial);

            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Polygon17 Stage 21 blast zone could not be saved.");
        }

        private static void CreateWarningPanel(
            Transform parent,
            string name,
            Vector3 worldPosition,
            Material material)
        {
            GameObject panel = CreateRenderOnlyPrimitive(
                PrimitiveType.Cube,
                name,
                parent,
                worldPosition,
                new Vector3(2.8f, 1.25f, 0.08f),
                material);
            panel.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }

        private static GameObject CreateRenderOnlyPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 worldPosition,
            Vector3 localScale,
            Material material)
        {
            GameObject primitive = CreateSolidPrimitive(
                type,
                name,
                parent,
                worldPosition,
                localScale,
                material);
            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            return primitive;
        }

        private static GameObject CreateSolidPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 worldPosition,
            Vector3 localScale,
            Material material)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, worldPositionStays: true);
            primitive.transform.position = worldPosition;
            primitive.transform.rotation = Quaternion.identity;
            primitive.transform.localScale = localScale;
            Renderer renderer = primitive.GetComponent<Renderer>();
            Require(renderer != null, name + " renderer is missing.");
            renderer.sharedMaterial = material;
            return primitive;
        }

        private static int CountDirectDeformableTargetChildren(
            Transform targetRange)
        {
            int count = 0;
            for (int index = 0; index < targetRange.childCount; index++)
            {
                if (targetRange.GetChild(index)
                    .GetComponentsInChildren<DeformableMesh>(true)
                    .Length > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static void ValidateDefinition()
        {
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(GrenadeDefinitionPath);
            var serialized = new SerializedObject(definition);
            Require(
                ReadLong(serialized, "stableId") == 1704L &&
                ReadString(serialized, "displayName") == "Grenade Launcher" &&
                ReadEnum(serialized, "fireMode") ==
                    (int)WeaponFireMode.SemiAutomatic &&
                Approximately(ReadFloat(serialized, "roundsPerMinute"), 24f) &&
                ReadInteger(serialized, "magazineCapacity") == 1 &&
                ReadInteger(serialized, "reserveRounds") == 10 &&
                Approximately(
                    ReadFloat(serialized, "reloadDurationSeconds"),
                    2.35f) &&
                ReadEnum(serialized, "reloadMode") ==
                    (int)WeaponReloadMode.Magazine &&
                Approximately(
                    ReadFloat(serialized, "equipDurationSeconds"),
                    0.38f) &&
                ReadEnum(serialized, "projectileArchetype") ==
                    (int)ProjectileArchetype.GrenadeShell &&
                ReadObject(serialized, "projectilePrefab") ==
                    LoadRequired<GameObject>(GrenadeProjectilePath) &&
                ReadObject(serialized, "viewmodelPrefab") ==
                    LoadRequired<GameObject>(GrenadeDonorPath) &&
                Approximately(
                    ReadFloat(serialized, "muzzleVelocityMetersPerSecond"),
                    GrenadeMuzzleVelocityMetersPerSecond) &&
                Approximately(
                    ReadFloat(serialized, "projectileMassKilograms"),
                    GrenadeMassKilograms) &&
                Approximately(
                    ReadFloat(serialized, "gravityScale"),
                    GrenadeGravityScale) &&
                Approximately(
                    ReadFloat(serialized, "linearDragPerSecond"),
                    GrenadeLinearDragPerSecond) &&
                Approximately(
                    ReadFloat(serialized, "maximumLifetimeSeconds"),
                    GrenadeMaximumLifetimeSeconds) &&
                Approximately(
                    ReadFloat(serialized, "maximumRangeMeters"),
                    GrenadeMaximumRangeMeters) &&
                Approximately(
                    ReadFloat(serialized, "requestedImpactRadiusMeters"),
                    GrenadeRequestedImpactRadiusMeters) &&
                ReadInteger(serialized, "pelletsPerShot") == 1 &&
                Approximately(
                    ReadFloat(serialized, "spreadHalfAngleDegrees"),
                    GrenadeSpreadHalfAngleDegrees) &&
                ReadEnum(serialized, "spreadSeedPolicy") ==
                    (int)SpreadSeedPolicy.StableWeaponSequence &&
                ReadEnum(serialized, "grenadeDetonationMode") ==
                    (int)GrenadeDetonationMode.ContactOrFuse &&
                Approximately(
                    ReadFloat(serialized, "grenadeFuseSeconds"),
                    GrenadeFuseSeconds) &&
                Approximately(
                    ReadFloat(
                        serialized,
                        "grenadeMinimumContactSpeedMetersPerSecond"),
                    MinimumContactSpeedMetersPerSecond) &&
                ReadInteger(serialized, "grenadeMaximumBounceCount") ==
                    MaximumBounceCount &&
                Approximately(
                    ReadFloat(serialized, "grenadeRestitution"),
                    Restitution) &&
                Approximately(
                    ReadFloat(serialized, "grenadeFriction"),
                    Friction) &&
                Approximately(
                    ReadFloat(serialized, "grenadeSpinDegreesPerSecond"),
                    SpinDegreesPerSecond) &&
                Approximately(
                    ReadFloat(serialized, "explosionRadiusMeters"),
                    ExplosionRadiusMeters) &&
                Approximately(
                    ReadFloat(serialized, "explosionPeakEnergyJoules"),
                    ExplosionPeakEnergyJoules) &&
                Approximately(
                    ReadFloat(serialized, "explosionFalloffExponent"),
                    ExplosionFalloffExponent) &&
                Approximately(
                    ReadFloat(serialized, "explosionDeformationRadiusMeters"),
                    ExplosionDeformationRadiusMeters) &&
                Approximately(
                    ReadFloat(
                        serialized,
                        "explosionPropagationSpeedMetersPerSecond"),
                    ExplosionPropagationSpeedMetersPerSecond) &&
                Approximately(
                    ReadFloat(
                        serialized,
                        "explosionMaximumRigidbodyImpulseNewtonSeconds"),
                    MaximumRigidbodyImpulseNewtonSeconds) &&
                Approximately(
                    ReadFloat(serialized, "recoilDistanceMeters"),
                    0.105f) &&
                Approximately(
                    ReadFloat(serialized, "recoilPitchDegrees"),
                    14f) &&
                Approximately(
                    ReadFloat(serialized, "recoilReturnMetersPerSecond"),
                    0.38f) &&
                Approximately(
                    ReadFloat(serialized, "aimFieldOfViewDegrees"),
                    55f) &&
                Approximately(
                    ReadFloat(serialized, "aimTransitionSeconds"),
                    0.16f) &&
                Approximately(
                    ReadFloat(serialized, "cameraRecoilPitchDegrees"),
                    4.5f) &&
                Approximately(
                    ReadFloat(
                        serialized,
                        "cameraRecoilRecoveryDegreesPerSecond"),
                    11f) &&
                ReadBoolean(serialized, "usesProceduralBolt") &&
                Approximately(
                    ReadFloat(serialized, "boltTravelMeters"),
                    0.09f) &&
                Approximately(
                    ReadFloat(serialized, "boltLiftDegrees"),
                    38f) &&
                !ReadBoolean(serialized, "usesProceduralPump") &&
                ReadObject(serialized, "muzzleVfxPrefab") ==
                    LoadRequired<GameObject>(FlashPrefabPath) &&
                ReadObject(serialized, "shellEjectionPrefab") ==
                    LoadRequired<GameObject>(SpentCasePrefabPath) &&
                ReadObject(serialized, "fireAudioClip") ==
                    LoadRequired<AudioClip>(FireAudioPath) &&
                ReadObject(serialized, "reloadAudioClip") ==
                    LoadRequired<AudioClip>(ReloadAudioPath),
                "Detailed Grenade Launcher definition drifted from Stage 21 balance.");
            Require(
                definition.TryBuildGrenadeFlightParameters(out _) &&
                definition.TryValidate(out _),
                "Grenade flight/explosion definition is invalid.");
        }

        private static void ValidateDonorSource()
        {
            GameObject donor = LoadRequired<GameObject>(GrenadeDonorPath);
            Require(
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    "Muzzle") != null &&
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    "AimReference") != null &&
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    "ShellEject") != null &&
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    "MuzzleFlashAnchor") == null &&
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    MechanismRootName) == null &&
                WeaponDefinition.FindNamedDescendant(
                    donor.transform,
                    BoltHandleName) == null &&
                donor.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                donor.GetComponentsInChildren<Collider>(true).Length == 0 &&
                donor.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                donor.GetComponentsInChildren<Animator>(true).Length == 0,
                "Approved Grenade Launcher donor source was mutated.");
        }

        private static void ValidateGrenadeProjectile()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(
                GrenadeProjectilePath);
            Require(root != null, "Grenade shell prefab could not be loaded.");
            try
            {
                BallisticProjectile projectile =
                    RequireSingleComponent<BallisticProjectile>(root);
                Transform spinRoot = FindDirectChild(root.transform, "SpinRoot");
                Transform visual = spinRoot != null
                    ? FindDirectChild(spinRoot, "Visual_ZForward")
                    : null;
                Transform witness = spinRoot != null
                    ? FindDirectChild(spinRoot, "SpinWitness")
                    : null;
                TrailRenderer[] trails =
                    root.GetComponentsInChildren<TrailRenderer>(true);
                Require(
                    spinRoot != null &&
                    projectile.SpinRoot == spinRoot &&
                    visual != null &&
                    visual.GetComponent<MeshRenderer>() != null &&
                    witness != null &&
                    witness.GetComponent<MeshRenderer>() != null &&
                    Approximately(
                        witness.localPosition,
                        new Vector3(0.052f, 0f, 0f)) &&
                    trails.Length == 1 &&
                    trails[0].transform == root.transform &&
                    trails[0].sharedMaterial ==
                        LoadRequired<Material>(GrenadeTrailMaterialPath) &&
                    Approximately(
                        trails[0].time,
                        GrenadeTrailTimeSeconds) &&
                    Approximately(
                        trails[0].minVertexDistance,
                        GrenadeTrailMinimumVertexDistanceMeters) &&
                    Approximately(
                        trails[0].startWidth,
                        GrenadeTrailStartWidthMeters) &&
                    Approximately(
                        trails[0].endWidth,
                        GrenadeTrailEndWidthMeters) &&
                    !trails[0].emitting &&
                    !trails[0].autodestruct &&
                    root.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    root.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                    "Grenade shell spin/tracer prefab is incomplete or contains physics.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateExplosionPresentation()
        {
            GameObject effect = PrefabUtility.LoadPrefabContents(
                ExplosionEffectPrefabPath);
            Require(effect != null, "Explosion effect prefab could not be loaded.");
            try
            {
                Require(
                    effect.GetComponentsInChildren<ExplosionEffectInstance>(true)
                        .Length == 1 &&
                    effect.GetComponentsInChildren<ParticleSystem>(true).Length == 2 &&
                    effect.GetComponentsInChildren<AudioSource>(true).Length == 1 &&
                    effect.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    effect.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    effect.GetComponentsInChildren<Animator>(true).Length == 0,
                    "Explosion effect must be one pooled render/audio prefab without physics.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(effect);
            }

            GameObject spent = PrefabUtility.LoadPrefabContents(
                SpentCasePrefabPath);
            Require(spent != null, "Grenade spent case prefab could not be loaded.");
            try
            {
                Require(
                    spent.GetComponentsInChildren<Renderer>(true).Length > 0 &&
                    spent.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    spent.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    spent.GetComponentsInChildren<Animator>(true).Length == 0,
                    "Grenade spent case must be pooled render-only geometry.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(spent);
            }
        }

        private static void ValidateBootstrap()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ServiceBootstrap bootstrap =
                RequireSingleSceneComponent<ServiceBootstrap>(scene);
            ExplosionService service =
                RequireSingleSceneComponent<ExplosionService>(scene);
            Require(
                service.gameObject == bootstrap.gameObject,
                "ExplosionService must be owned by ServiceBootstrap.");

            int playerWeaponLayer = LayerMask.NameToLayer(
                FirstPersonCameraRig.PlayerWeaponLayerName);
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            int blastQueryMask =
                ~((1 << playerWeaponLayer) | (1 << replayGhostLayer));
            var serializedService = new SerializedObject(service);
            Require(
                ReadInteger(serializedService, "overlapBufferCapacity") == 128 &&
                ReadInteger(
                    serializedService,
                    "lineOfSightBufferCapacity") == 32 &&
                ReadInteger(serializedService, "receiverCapacity") == 32 &&
                ReadInteger(serializedService, "rigidbodyCapacity") == 32 &&
                ReadInteger(serializedService, "overlapLayerMask") ==
                    blastQueryMask &&
                ReadInteger(serializedService, "receiverLayerMask") ==
                    blastQueryMask &&
                ReadInteger(serializedService, "occlusionLayerMask") ==
                    blastQueryMask &&
                ReadInteger(serializedService, "rigidbodyForceLayerMask") == 0 &&
                ReadObject(serializedService, "explosionEffectPrefab") ==
                    LoadRequired<GameObject>(ExplosionEffectPrefabPath) &&
                ReadInteger(serializedService, "effectPoolCapacity") ==
                    ExplosionEffectPoolCapacity &&
                Approximately(
                    ReadFloat(serializedService, "effectLifetimeSeconds"),
                    ExplosionEffectLifetimeSeconds) &&
                ReadObject(serializedService, "explosionAudioClip") ==
                    LoadRequired<AudioClip>(ExplosionAudioPath) &&
                Approximately(
                    ReadFloat(serializedService, "explosionAudioVolume"),
                    0.9f),
                "Bootstrap ExplosionService configuration drifted.");

            ProjectilePool pool =
                RequireSingleSceneComponent<ProjectilePool>(scene);
            var serializedPool = new SerializedObject(pool);
            SerializedProperty grenade = FindProjectileDefinition(
                RequireProperty(serializedPool, "definitions"),
                ProjectileArchetype.GrenadeShell);
            Require(
                grenade != null &&
                RequireRelative(grenade, "visualPrefab").objectReferenceValue ==
                    LoadRequired<GameObject>(GrenadeProjectilePath) &&
                RequireRelative(grenade, "prewarmCapacity").intValue ==
                    GrenadePrewarmCapacity &&
                Approximately(
                    RequireRelative(
                        grenade,
                        "physicalRadiusMeters").floatValue,
                    GrenadePhysicalRadiusMeters) &&
                Approximately(
                    RequireRelative(grenade, "massKilograms").floatValue,
                    GrenadeMassKilograms) &&
                Approximately(
                    RequireRelative(grenade, "gravityScale").floatValue,
                    GrenadeGravityScale) &&
                Approximately(
                    RequireRelative(
                        grenade,
                        "linearDragPerSecond").floatValue,
                    GrenadeLinearDragPerSecond) &&
                Approximately(
                    RequireRelative(
                        grenade,
                        "maximumLifetimeSeconds").floatValue,
                    GrenadeMaximumLifetimeSeconds) &&
                Approximately(
                    RequireRelative(
                        grenade,
                        "maximumRangeMeters").floatValue,
                    GrenadeMaximumRangeMeters) &&
                Approximately(
                    RequireRelative(
                        grenade,
                        "requestedImpactRadiusMeters").floatValue,
                    GrenadeRequestedImpactRadiusMeters) &&
                RequireRelative(grenade, "impactKind").enumValueIndex ==
                    (int)ImpactKind.Bullet,
                "Bootstrap GrenadeShell physical family drifted.");
        }

        private static void ValidatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Require(root != null, "Player prefab could not be loaded.");
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(root);
                GameObject slot = viewmodel.GetSlotRoot(GrenadeSlotIndex);
                Require(slot != null, "Grenade Launcher inventory slot is missing.");
                Transform muzzle = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
                    "Muzzle");
                Transform anchor = WeaponDefinition.FindNamedDescendant(
                    slot.transform,
                    "MuzzleFlashAnchor");
                Transform mechanism =
                    FindDirectChild(slot.transform, MechanismRootName);
                Transform handle = mechanism != null
                    ? FindDirectChild(mechanism, BoltHandleName)
                    : null;
                Transform legacyBreech =
                    WeaponDefinition.FindNamedDescendant(
                        slot.transform,
                        "SM_WPN_GL_FirstPartyBreech");
                MeshRenderer legacyRenderer = legacyBreech != null
                    ? legacyBreech.GetComponent<MeshRenderer>()
                    : null;
                int weaponLayer = LayerMask.NameToLayer(
                    FirstPersonCameraRig.PlayerWeaponLayerName);
                Require(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(slot) ==
                        GrenadeDonorPath &&
                    Approximately(
                        slot.transform.localPosition,
                        GrenadeSlotLocalPosition) &&
                    Approximately(
                        slot.transform.localScale,
                        GrenadeSlotLocalScale) &&
                    Quaternion.Angle(
                        slot.transform.localRotation,
                        Quaternion.identity) <= 0.001f &&
                    muzzle != null &&
                    anchor != null &&
                    anchor.parent == muzzle &&
                    mechanism != null &&
                    handle != null &&
                    legacyRenderer != null &&
                    !legacyRenderer.enabled &&
                    FindDirectChild(mechanism, "ReceiverSleeve") != null &&
                    FindDirectChild(mechanism, "ReceiverSafetyRing") != null &&
                    Approximately(handle.localPosition, BoltRestLocalPosition) &&
                    FindDirectChild(handle, "BreechBlock") != null &&
                    FindDirectChild(handle, "BreechSafetyBand") != null &&
                    FindDirectChild(handle, "BreechHinge") != null &&
                    CountNamedDescendants(
                        slot.transform,
                        MechanismRootName) == 1 &&
                    CountNamedDescendants(
                        slot.transform,
                        BoltHandleName) == 1 &&
                    slot.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    slot.GetComponentsInChildren<Animator>(true).Length == 0 &&
                    AllLayersMatch(mechanism, weaponLayer),
                    "Grenade Launcher player override is missing, duplicated or contains physics.");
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
            GameObject targetRange =
                FindSceneRoot(scene, Stage18TargetRootName);
            Require(
                root != null && targetRange != null,
                "Polygon17 Stage 21 blast zone or shared five-target row is missing.");

            Transform mark = FindDirectChild(root.transform, FiringMarkName);
            Transform aimOrigin =
                FindDirectChild(root.transform, "Aim Origin");
            Transform blastReference =
                FindDirectChild(root.transform, BlastReferenceName);
            Transform backstop =
                FindDirectChild(root.transform, "Blast Backstop");
            Transform leftBerm =
                FindDirectChild(root.transform, "Left Containment Berm");
            Transform rightBerm =
                FindDirectChild(root.transform, "Right Containment Berm");
            FirstPersonCameraRig rig =
                RequireSingleSceneComponent<FirstPersonCameraRig>(scene);
            float playerSafetyDistance =
                Vector3.Distance(
                    rig.transform.position,
                    BlastReferencePosition);

            Require(
                mark != null &&
                aimOrigin != null &&
                blastReference != null &&
                backstop != null &&
                leftBerm != null &&
                rightBerm != null &&
                Approximately(
                    blastReference.position.z - mark.position.z,
                    BlastZoneRangeMeters) &&
                playerSafetyDistance > ExplosionRadiusMeters + 1f &&
                CountDirectDeformableTargetChildren(targetRange.transform) == 5 &&
                CountTargetsWithinBlastRadius(
                    targetRange.transform,
                    BlastReferencePosition,
                    ExplosionRadiusMeters) >= 3 &&
                root.GetComponentsInChildren<Collider>(true).Length == 3 &&
                root.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                root.GetComponentsInChildren<DeformableMesh>(true).Length == 0,
                "Polygon17 safe blast zone geometry, range or target reuse drifted.");
        }

        private static int CountTargetsWithinBlastRadius(
            Transform targetRange,
            Vector3 blastPoint,
            float radius)
        {
            float radiusSquared = radius * radius;
            int count = 0;
            for (int index = 0; index < targetRange.childCount; index++)
            {
                Transform child = targetRange.GetChild(index);
                if (child.GetComponentsInChildren<DeformableMesh>(true).Length == 0)
                {
                    continue;
                }

                Vector3 flattenedTarget =
                    new Vector3(child.position.x, blastPoint.y, child.position.z);
                if ((flattenedTarget - blastPoint).sqrMagnitude <= radiusSquared)
                {
                    count++;
                }
            }

            return count;
        }

        private static string BuildSemanticSignature()
        {
            var builder = new StringBuilder(1024);
            WeaponDefinition definition =
                LoadRequired<WeaponDefinition>(GrenadeDefinitionPath);
            var weapon = new SerializedObject(definition);
            builder.Append("WD:")
                .Append(ReadLong(weapon, "stableId"))
                .Append(':')
                .Append(ReadString(weapon, "displayName"))
                .Append(':')
                .Append(ReadInteger(weapon, "magazineCapacity"))
                .Append(':')
                .Append(ReadInteger(weapon, "reserveRounds"))
                .Append(':')
                .Append(ReadEnum(weapon, "grenadeDetonationMode"))
                .Append(':')
                .Append(ReadInteger(weapon, "grenadeMaximumBounceCount"));
            string[] weaponFloats =
            {
                "roundsPerMinute",
                "reloadDurationSeconds",
                "equipDurationSeconds",
                "muzzleVelocityMetersPerSecond",
                "projectileMassKilograms",
                "gravityScale",
                "linearDragPerSecond",
                "maximumLifetimeSeconds",
                "maximumRangeMeters",
                "requestedImpactRadiusMeters",
                "spreadHalfAngleDegrees",
                "grenadeFuseSeconds",
                "grenadeMinimumContactSpeedMetersPerSecond",
                "grenadeRestitution",
                "grenadeFriction",
                "grenadeSpinDegreesPerSecond",
                "explosionRadiusMeters",
                "explosionPeakEnergyJoules",
                "explosionFalloffExponent",
                "explosionDeformationRadiusMeters",
                "explosionPropagationSpeedMetersPerSecond",
                "explosionMaximumRigidbodyImpulseNewtonSeconds",
                "recoilDistanceMeters",
                "recoilPitchDegrees",
                "boltTravelMeters",
                "boltLiftDegrees"
            };
            for (int index = 0; index < weaponFloats.Length; index++)
            {
                AppendFloat(builder, ReadFloat(weapon, weaponFloats[index]));
            }

            GameObject projectile = PrefabUtility.LoadPrefabContents(
                GrenadeProjectilePath);
            try
            {
                TrailRenderer trail = projectile.GetComponent<TrailRenderer>();
                Transform spinRoot =
                    FindDirectChild(projectile.transform, "SpinRoot");
                builder.Append("|PV:")
                    .Append(CountNamedDescendants(
                        projectile.transform,
                        "SpinRoot"))
                    .Append(':')
                    .Append(CountNamedDescendants(
                        projectile.transform,
                        "SpinWitness"));
                AppendFloat(builder, trail.time);
                AppendFloat(builder, trail.startWidth);
                AppendFloat(builder, trail.endWidth);
                AppendVector(
                    builder,
                    FindDirectChild(spinRoot, "SpinWitness").localPosition);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(projectile);
            }

            Scene bootstrapScene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ExplosionService service =
                RequireSingleSceneComponent<ExplosionService>(bootstrapScene);
            var explosion = new SerializedObject(service);
            builder.Append("|SERVICE:")
                .Append(ReadInteger(explosion, "overlapBufferCapacity"))
                .Append(':')
                .Append(ReadInteger(explosion, "lineOfSightBufferCapacity"))
                .Append(':')
                .Append(ReadInteger(explosion, "receiverCapacity"))
                .Append(':')
                .Append(ReadInteger(explosion, "rigidbodyCapacity"))
                .Append(':')
                .Append(ReadInteger(explosion, "overlapLayerMask"))
                .Append(':')
                .Append(ReadInteger(explosion, "rigidbodyForceLayerMask"))
                .Append(':')
                .Append(ReadInteger(explosion, "effectPoolCapacity"));
            AppendFloat(
                builder,
                ReadFloat(explosion, "effectLifetimeSeconds"));

            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    RequireSingleComponent<PlayerWeaponViewmodel>(player);
                Transform slot =
                    viewmodel.GetSlotRoot(GrenadeSlotIndex).transform;
                Transform mechanism =
                    FindDirectChild(slot, MechanismRootName);
                Transform handle =
                    FindDirectChild(mechanism, BoltHandleName);
                builder.Append("|PLAYER:")
                    .Append(CountNamedDescendants(
                        slot,
                        MechanismRootName))
                    .Append(':')
                    .Append(CountNamedDescendants(
                        slot,
                        BoltHandleName))
                    .Append(':')
                    .Append(mechanism.childCount);
                AppendVector(builder, handle.localPosition);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }

            Scene polygon = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject zone = FindSceneRoot(polygon, PolygonRootName);
            GameObject targets =
                FindSceneRoot(polygon, Stage18TargetRootName);
            builder.Append("|POLYGON:")
                .Append(zone.transform.childCount)
                .Append(':')
                .Append(zone.GetComponentsInChildren<Collider>(true).Length)
                .Append(':')
                .Append(CountDirectDeformableTargetChildren(targets.transform));
            AppendVector(
                builder,
                FindDirectChild(zone.transform, FiringMarkName).position);
            AppendVector(
                builder,
                FindDirectChild(
                    zone.transform,
                    BlastReferenceName).position);
            for (int childIndex = 0;
                 childIndex < targets.transform.childCount;
                 childIndex++)
            {
                Transform target = targets.transform.GetChild(childIndex);
                DeformableMesh[] deformables =
                    target.GetComponentsInChildren<DeformableMesh>(true);
                if (deformables.Length == 0)
                {
                    continue;
                }

                builder.Append('|').Append(target.name);
                for (int meshIndex = 0;
                     meshIndex < deformables.Length;
                     meshIndex++)
                {
                    builder.Append(':').Append(deformables[meshIndex].StableTargetId);
                }
            }

            builder.Append("|GUIDS:")
                .Append(AssetDatabase.AssetPathToGUID(GrenadeDonorPath))
                .Append(':')
                .Append(AssetDatabase.AssetPathToGUID(GrenadeProjectilePath))
                .Append(':')
                .Append(AssetDatabase.AssetPathToGUID(ExplosionEffectPrefabPath))
                .Append(':')
                .Append(AssetDatabase.AssetPathToGUID(SpentCasePrefabPath));
            return builder.ToString();
        }

        private static void CaptureVisualAudit()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ValidateForTests();
                string outputFolder = ResolveVisualOutputFolder();
                CaptureLauncherView(outputFolder);
                CaptureBlastZoneView(outputFolder);
                Debug.Log(
                    "[ImpactLab] Stage 21 visual audit rendered to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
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
                !string.IsNullOrWhiteSpace(candidate) &&
                !Path.IsPathRooted(candidate),
                "Stage 21 visual output must be project-relative.");
            string absoluteCandidate =
                ImpactLabPathGuard.ResolveProjectRelativePath(candidate);
            string requiredRoot =
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    DefaultVisualOutputFolder);
            bool isRequiredRoot = string.Equals(
                absoluteCandidate,
                requiredRoot,
                StringComparison.OrdinalIgnoreCase);
            bool isChild = absoluteCandidate.StartsWith(
                requiredRoot + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
            Require(
                isRequiredRoot || isChild,
                "Stage 21 visual output must stay under work/stage21/visual.");
            return candidate.Replace('\\', '/').TrimEnd('/');
        }

        private static void CaptureLauncherView(string outputFolder)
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
            GameObject zone = FindSceneRoot(scene, PolygonRootName);
            Transform mark = FindDirectChild(zone.transform, FiringMarkName);
            Transform blast =
                FindDirectChild(zone.transform, BlastReferenceName);
            rig.transform.SetPositionAndRotation(
                new Vector3(mark.position.x, 0.05f, mark.position.z),
                Quaternion.identity);
            Quaternion aim = Quaternion.LookRotation(
                blast.position - rig.WorldCamera.transform.position,
                Vector3.up);
            rig.WorldCamera.transform.rotation = aim;
            rig.WeaponCamera.transform.rotation = aim;
            Require(
                viewmodel.SetSelectedSlot(GrenadeSlotIndex),
                "Grenade Launcher slot could not be selected.");
            viewmodel.ApplyDefinition(
                LoadRequired<WeaponDefinition>(GrenadeDefinitionPath));
            viewmodel.SetAiming(false);
            viewmodel.SetScopeOccluded(false);
            viewmodel.SetOperationState(WeaponState.Cooldown, 0.45f);
            viewmodel.TickPresentation(0.016f);
            scope.SetPresentation(visible: false, alpha: 0f);
            rig.WorldCamera.fieldOfView = 68f;
            rig.WeaponCamera.fieldOfView = 52f;
            RenderCamera(
                rig.WorldCamera,
                outputFolder + "/grenade_launcher_viewmodel.png",
                "Stage21_GrenadeLauncher_RT");
        }

        private static void CaptureBlastZoneView(string outputFolder)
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
            GameObject zone = FindSceneRoot(scene, PolygonRootName);
            GameObject targetRange =
                FindSceneRoot(scene, Stage18TargetRootName);
            Bounds bounds = CalculateRendererBounds(zone);
            bounds.Encapsulate(CalculateRendererBounds(targetRange));
            bool motionRootWasActive =
                viewmodel.MotionRoot.gameObject.activeSelf;
            try
            {
                viewmodel.MotionRoot.gameObject.SetActive(false);
                scope.SetPresentation(visible: false, alpha: 0f);
                rig.WorldCamera.fieldOfView = 58f;
                FrameCameraToBounds(
                    rig.WorldCamera,
                    bounds,
                    new Vector3(1f, 0.48f, -1f),
                    1.08f);
                rig.WeaponCamera.transform.SetPositionAndRotation(
                    rig.WorldCamera.transform.position,
                    rig.WorldCamera.transform.rotation);
                RenderCamera(
                    rig.WorldCamera,
                    outputFolder + "/grenade_safe_blast_zone.png",
                    "Stage21_BlastZone_RT");
            }
            finally
            {
                viewmodel.MotionRoot.gameObject.SetActive(motionRootWasActive);
            }
        }

        private static Bounds CalculateRendererBounds(GameObject root)
        {
            Renderer[] renderers =
                root.GetComponentsInChildren<Renderer>(includeInactive: true);
            Require(renderers.Length > 0, root.name + " has no renderer bounds.");
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }

            return bounds;
        }

        private static void FrameCameraToBounds(
            Camera camera,
            Bounds bounds,
            Vector3 cameraDirection,
            float padding)
        {
            Vector3 direction = cameraDirection.normalized;
            float radius = Mathf.Max(0.5f, bounds.extents.magnitude);
            float verticalHalfAngle =
                Mathf.Clamp(camera.fieldOfView, 1f, 179f) *
                Mathf.Deg2Rad *
                0.5f;
            const float aspect = 1280f / 720f;
            float horizontalHalfAngle =
                Mathf.Atan(Mathf.Tan(verticalHalfAngle) * aspect);
            float halfAngle =
                Mathf.Min(verticalHalfAngle, horizontalHalfAngle);
            float distance =
                radius /
                Mathf.Sin(Mathf.Max(0.01f, halfAngle)) *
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

        private static void RenderCamera(
            Camera camera,
            string projectRelativeOutputPath,
            string renderTextureName)
        {
            ImpactLabPathGuard.EnsureParentDirectory(projectRelativeOutputPath);
            string absoluteOutputPath =
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    projectRelativeOutputPath);
            var renderTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32)
            {
                name = renderTextureName,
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

        private static int CountNamedDescendants(Transform root, string name)
        {
            int count = root.name == name ? 1 : 0;
            for (int index = 0; index < root.childCount; index++)
            {
                count += CountNamedDescendants(root.GetChild(index), name);
            }

            return count;
        }

        private static Transform FindDirectChild(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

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

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                count += roots[index].GetComponentsInChildren<T>(true).Length;
            }

            var result = new T[count];
            int cursor = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                T[] components = roots[index].GetComponentsInChildren<T>(true);
                Array.Copy(components, 0, result, cursor, components.Length);
                cursor += components.Length;
            }

            return result;
        }

        private static T RequireSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T[] components = GetSceneComponents<T>(scene);
            Require(
                components.Length == 1,
                "Expected exactly one scene " + typeof(T).Name + ".");
            return components[0];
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
