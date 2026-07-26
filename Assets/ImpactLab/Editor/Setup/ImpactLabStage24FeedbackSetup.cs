using System;
using System.Collections.Generic;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent Stage 24 presentation pass. It authors only pooled visual/audio feedback and
    /// serialized references; deformation, projectile and explosion physics remain untouched.
    /// </summary>
    public static class ImpactLabStage24FeedbackSetup
    {
        public const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        public const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        public const string FeedbackRoot =
            "Assets/ImpactLab/Content/Feedback/Stage24";
        public const string SceneRootName = "Stage24 Impact Feedback";
        public const string GrenadeSmokeName = "Stage24_GrenadeSmokeTrail";
        public const int ExpectedGalleryTrackCount = 16;

        private const string MaterialRoot = FeedbackRoot + "/Materials";
        private const string PrefabRoot = FeedbackRoot + "/Prefabs";
        private const string GrenadeProjectilePath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab";
        private const string GrenadeSmokeMaterialPath =
            MaterialRoot + "/MAT_Stage24_GrenadeSmoke.mat";
        private const string ExplosionAudioPath =
            "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/" +
            "SpringSpringMechanicalExplosion/Source/Audio/mechanical_explosion.wav";

        private static readonly EffectSpec[] Effects =
        {
            new EffectSpec(
                ImpactMaterialKind.Wood,
                "Assets/ImpactLab/Data/ImpactEffects/FXP_Wood.asset",
                "Wood",
                "Assets/ImpactLab/Art/ThirdParty/Kenney/ImpactSounds/Source/Audio/impactPlank_medium_000.ogg",
                new Color(0.48f, 0.24f, 0.07f, 0.58f),
                new Color(1f, 0.62f, 0.18f, 0.96f),
                24,
                10,
                1.15f,
                2.9f,
                0.34f,
                0.064f,
                0.032f,
                8,
                1.05f,
                1f,
                0.78f,
                0.045f,
                true),
            new EffectSpec(
                ImpactMaterialKind.Basalt,
                "Assets/ImpactLab/Data/ImpactEffects/FXP_Basalt.asset",
                "Basalt",
                "Assets/ImpactLab/Art/ThirdParty/Kenney/ImpactSounds/Source/Audio/impactMining_000.ogg",
                new Color(0.055f, 0.06f, 0.07f, 0.66f),
                new Color(0.22f, 0.24f, 0.27f, 0.94f),
                28,
                12,
                0.9f,
                2.1f,
                0.58f,
                0.058f,
                0.026f,
                8,
                1.15f,
                0.95f,
                0.82f,
                0.025f,
                false),
            new EffectSpec(
                ImpactMaterialKind.Steel,
                "Assets/ImpactLab/Data/ImpactEffects/FXP_Steel.asset",
                "Steel",
                "Assets/ImpactLab/Art/ThirdParty/Kenney/ImpactSounds/Source/Audio/impactTin_medium_001.ogg",
                new Color(0.24f, 0.29f, 0.31f, 0.34f),
                new Color(1f, 0.62f, 0.08f, 1f),
                7,
                20,
                0.38f,
                6.2f,
                0.12f,
                0.075f,
                0.018f,
                10,
                0.7f,
                0.82f,
                0.88f,
                0.03f,
                true),
            new EffectSpec(
                ImpactMaterialKind.Concrete,
                "Assets/ImpactLab/Data/ImpactEffects/FXP_Concrete.asset",
                "Concrete",
                "Assets/ImpactLab/Art/ThirdParty/Kenney/ImpactSounds/Source/Audio/impactGeneric_light_002.ogg",
                new Color(0.68f, 0.67f, 0.61f, 0.62f),
                new Color(0.88f, 0.84f, 0.72f, 0.96f),
                34,
                14,
                1f,
                2.35f,
                0.48f,
                0.07f,
                0.032f,
                8,
                1.25f,
                1.08f,
                0.8f,
                0.035f,
                false),
            new EffectSpec(
                ImpactMaterialKind.SoftTarget,
                "Assets/ImpactLab/Data/ImpactEffects/FXP_Soft_Sandbag.asset",
                "SoftTarget",
                "Assets/ImpactLab/Art/ThirdParty/Kenney/ImpactSounds/Source/Audio/impactSoft_heavy_000.ogg",
                new Color(0.48f, 0.4f, 0.28f, 0.48f),
                new Color(0.78f, 0.68f, 0.48f, 0.86f),
                22,
                16,
                0.72f,
                1.55f,
                0.09f,
                0.07f,
                0.022f,
                8,
                1.05f,
                1.12f,
                0.72f,
                0.055f,
                true)
        };

        private static readonly WeaponPresentationSpec[] Weapons =
        {
            new WeaponPresentationSpec(
                "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset",
                "Pistol",
                "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_PistolFire.wav",
                "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/gunreload1.wav",
                new Color(1f, 0.42f, 0.07f, 0.96f),
                7,
                0.075f,
                1.7f,
                9f,
                0.9f,
                2.2f),
            new WeaponPresentationSpec(
                "Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset",
                "Shotgun",
                "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_ShotgunFire.wav",
                "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/shotguncock.wav",
                new Color(1f, 0.62f, 0.18f, 0.98f),
                15,
                0.12f,
                2.4f,
                24f,
                1.2f,
                3.4f),
            new WeaponPresentationSpec(
                "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset",
                "Sniper",
                "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_SniperFire.wav",
                "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/assaultriflereload1.wav",
                new Color(0.18f, 0.82f, 1f, 0.96f),
                9,
                0.06f,
                3.4f,
                5f,
                1f,
                2.7f),
            new WeaponPresentationSpec(
                "Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset",
                "GrenadeLauncher",
                "Assets/ImpactLab/Art/FirstParty/Audio/Stage24/SFX_GrenadeLauncherFire.wav",
                "Assets/ImpactLab/Art/ThirdParty/OpenGameArt/SpringySpringoReload/Source/Audio/gunreload1.wav",
                new Color(1f, 0.25f, 0.035f, 0.96f),
                11,
                0.14f,
                1.35f,
                18f,
                1.15f,
                3.1f)
        };

        [MenuItem("Tools/Impact Lab/Stage 24/Build Pooled Feedback")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            RunForTests();
            Debug.Log("[ImpactLab] Stage 24 pooled feedback authoring passed.");
        }

        public static void RunBatch()
        {
            try
            {
                RunForTests();
                Debug.Log("[ImpactLab] Stage 24 pooled feedback authoring passed.");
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
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ConfigureNewAudioImportSettings();
                EnsureImpactAssets();
                EnsureWeaponAssets();
                ConfigureGrenadeSmokeTrail();
                ConfigureWeaponDefinitions();
                ConfigureExplosionAudio();
                ConfigurePolygonPresenter();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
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
            ValidateProfiles();
            ValidateWeapons();
            ValidateGrenadeSmoke();
            ValidateExplosionAudio();
            ValidatePolygonPresenter();
        }

        private static void GuardPaths()
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(PolygonScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(BootstrapScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(GrenadeProjectilePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(GrenadeSmokeMaterialPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(ExplosionAudioPath);
            for (int index = 0; index < Effects.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(Effects[index].ProfilePath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Effects[index].AudioPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Effects[index].MaterialPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Effects[index].AccentMaterialPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Effects[index].PrefabPath);
            }

            for (int index = 0; index < Weapons.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(Weapons[index].DefinitionPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Weapons[index].FireAudioPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Weapons[index].ReloadAudioPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Weapons[index].MaterialPath);
                ImpactLabPathGuard.ResolveProjectRelativePath(Weapons[index].PrefabPath);
            }
        }

        private static void ConfigureNewAudioImportSettings()
        {
            for (int index = 0; index < Weapons.Length; index++)
            {
                ConfigureShortAudio(Weapons[index].FireAudioPath);
                ConfigureShortAudio(Weapons[index].ReloadAudioPath);
            }

            ConfigureShortAudio(ExplosionAudioPath);
        }

        private static void ConfigureShortAudio(string path)
        {
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(importer != null, "Audio importer is missing: " + path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.quality = 1f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.forceToMono = false;
            importer.SaveAndReimport();
        }

        private static void EnsureImpactAssets()
        {
            Shader particleShader = ResolveParticleShader();
            for (int index = 0; index < Effects.Length; index++)
            {
                EffectSpec spec = Effects[index];
                Material dust = LoadOrCreateParticleMaterial(
                    spec.MaterialPath,
                    particleShader,
                    spec.PrimaryColor,
                    additive: false);
                Material accent = LoadOrCreateParticleMaterial(
                    spec.AccentMaterialPath,
                    particleShader,
                    spec.AccentColor,
                    additive: spec.MaterialKind == ImpactMaterialKind.Steel);
                EnsureImpactPrefab(spec, dust, accent);

                MaterialImpactEffectProfile profile =
                    LoadRequired<MaterialImpactEffectProfile>(spec.ProfilePath);
                profile.ConfigurePresentationForEditor(
                    spec.MaterialKind,
                    LoadRequired<GameObject>(spec.PrefabPath),
                    LoadRequired<AudioClip>(spec.AudioPath),
                    spec.PoolCapacity,
                    spec.LifetimeSeconds,
                    spec.EffectScale,
                    spec.AudioVolume,
                    spec.AudioPitchJitter,
                    configuredDecalMaterial: null);
                EditorUtility.SetDirty(profile);
            }
        }

        private static void EnsureWeaponAssets()
        {
            Shader particleShader = ResolveParticleShader();
            for (int index = 0; index < Weapons.Length; index++)
            {
                WeaponPresentationSpec spec = Weapons[index];
                Material material = LoadOrCreateParticleMaterial(
                    spec.MaterialPath,
                    particleShader,
                    spec.Color,
                    additive: true);
                EnsureMuzzlePrefab(spec, material);
            }

            LoadOrCreateParticleMaterial(
                GrenadeSmokeMaterialPath,
                particleShader,
                new Color(0.22f, 0.24f, 0.24f, 0.34f),
                additive: false);
        }

        private static Shader ResolveParticleShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Require(shader != null, "A URP unlit particle shader is required.");
            return shader;
        }

        private static Material LoadOrCreateParticleMaterial(
            string path,
            Shader shader,
            Color color,
            bool additive)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                ImpactLabPathGuard.EnsureParentDirectory(path);
                material = new Material(shader)
                {
                    name = System.IO.Path.GetFileNameWithoutExtension(path)
                };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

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
                material.SetColor("_EmissionColor", color * (additive ? 2.4f : 0.35f));
                material.EnableKeyword("_EMISSION");
            }

            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
            }

            if (material.HasProperty("_SrcBlend"))
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            }

            if (material.HasProperty("_DstBlend"))
            {
                material.SetFloat(
                    "_DstBlend",
                    (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            }

            if (material.HasProperty("_ZWrite"))
            {
                material.SetFloat("_ZWrite", 0f);
            }

            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureImpactPrefab(
            EffectSpec spec,
            Material primaryMaterial,
            Material accentMaterial)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
            bool loadedPrefab = existing != null;
            GameObject root = loadedPrefab
                ? PrefabUtility.LoadPrefabContents(spec.PrefabPath)
                : new GameObject("VFX_Impact_" + spec.Name);
            Require(root != null, "Could not create impact prefab root: " + spec.PrefabPath);
            try
            {
                root.name = "VFX_Impact_" + spec.Name;
                ClearChildren(root.transform);
                if (root.GetComponent<ImpactEffectInstance>() == null)
                {
                    root.AddComponent<ImpactEffectInstance>();
                }

                AudioSource[] sources = root.GetComponents<AudioSource>();
                AudioSource voice = sources.Length > 0
                    ? sources[0]
                    : root.AddComponent<AudioSource>();
                for (int index = sources.Length - 1; index >= 1; index--)
                {
                    UnityEngine.Object.DestroyImmediate(sources[index]);
                }

                voice.playOnAwake = false;
                voice.loop = false;
                voice.clip = null;
                voice.spatialBlend = 1f;
                voice.dopplerLevel = 0f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 1.2f;
                voice.maxDistance = 32f;
                voice.volume = 1f;
                voice.pitch = 1f;

                ParticleSystem primary = CreateParticleChild(root.transform, "Dust");
                ConfigureImpactParticles(
                    primary,
                    spec.PrimaryColor,
                    primaryMaterial,
                    spec.PrimaryCount,
                    spec.PrimarySpeed,
                    spec.PrimarySize,
                    spec.Gravity,
                    stretched: false,
                    smoke: spec.MaterialKind == ImpactMaterialKind.Steel);
                ParticleSystem accent = CreateParticleChild(
                    root.transform,
                    spec.MaterialKind == ImpactMaterialKind.Steel
                        ? "Sparks"
                        : spec.MaterialKind == ImpactMaterialKind.Wood
                            ? "Splinters"
                            : spec.MaterialKind == ImpactMaterialKind.SoftTarget
                                ? "Fibres"
                                : "Chips");
                ConfigureImpactParticles(
                    accent,
                    spec.AccentColor,
                    accentMaterial,
                    spec.AccentCount,
                    spec.AccentSpeed,
                    spec.AccentSize,
                    spec.Gravity,
                    stretched: spec.StretchAccent,
                    smoke: false);

                ImpactLabPathGuard.EnsureParentDirectory(spec.PrefabPath);
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath, out success);
                Require(success, "Could not save impact prefab: " + spec.PrefabPath);
            }
            finally
            {
                if (loadedPrefab)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static ParticleSystem CreateParticleChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<ParticleSystem>();
        }

        private static void ConfigureImpactParticles(
            ParticleSystem particles,
            Color color,
            Material material,
            int count,
            float speed,
            float size,
            float gravity,
            bool stretched,
            bool smoke)
        {
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = smoke ? 0.36f : 0.22f;
            main.startDelay = 0f;
            main.startLifetime = smoke
                ? new ParticleSystem.MinMaxCurve(0.55f, 0.9f)
                : new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.62f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, count * 2);
            main.stopAction = ParticleSystemStopAction.None;

            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)count)
            });

            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = smoke ? 0.035f : 0.018f;
            shape.radiusThickness = 1f;

            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(smoke ? 0.34f : 0.72f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = gradient;

            var noise = particles.noise;
            noise.enabled = smoke;
            if (smoke)
            {
                noise.strength = 0.12f;
                noise.frequency = 0.45f;
                noise.scrollSpeed = 0.18f;
            }

            ParticleSystemRenderer renderer =
                particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = stretched
                ? ParticleSystemRenderMode.Stretch
                : ParticleSystemRenderMode.Billboard;
            renderer.lengthScale = stretched ? 3.8f : 1f;
            renderer.velocityScale = stretched ? 0.18f : 0f;
            renderer.cameraVelocityScale = 0f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Clear(true);
        }

        private static void EnsureMuzzlePrefab(
            WeaponPresentationSpec spec,
            Material material)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
            bool loadedPrefab = existing != null;
            GameObject root = loadedPrefab
                ? PrefabUtility.LoadPrefabContents(spec.PrefabPath)
                : new GameObject("VFX_Muzzle_" + spec.Name);
            Require(root != null, "Could not create muzzle prefab: " + spec.PrefabPath);
            try
            {
                root.name = "VFX_Muzzle_" + spec.Name;
                ClearChildren(root.transform);
                ParticleSystem particles = root.GetComponent<ParticleSystem>();
                if (particles == null)
                {
                    particles = root.AddComponent<ParticleSystem>();
                }

                var main = particles.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = 0.08f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(
                    spec.Speed * 0.65f,
                    spec.Speed);
                main.startSize = new ParticleSystem.MinMaxCurve(
                    spec.Size * 0.55f,
                    spec.Size);
                main.startColor = spec.Color;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = spec.Count * 2;
                main.stopAction = ParticleSystemStopAction.None;

                var emission = particles.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(0f, (short)spec.Count)
                });

                var shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = spec.ConeAngleDegrees;
                shape.radius = 0.008f;

                var colorOverLifetime = particles.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(Color.white, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colorOverLifetime.color = gradient;

                ParticleSystemRenderer renderer =
                    particles.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = spec.Name == "Shotgun" ? 2.4f : 4.5f;
                renderer.velocityScale = 0.22f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                Light light = root.GetComponent<Light>();
                if (light == null)
                {
                    light = root.AddComponent<Light>();
                }

                light.type = LightType.Point;
                light.color = spec.Color;
                light.range = spec.LightRange;
                light.intensity = spec.LightIntensity;
                light.shadows = LightShadows.None;
                light.enabled = true;
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Clear(true);

                ImpactLabPathGuard.EnsureParentDirectory(spec.PrefabPath);
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath, out success);
                Require(success, "Could not save muzzle prefab: " + spec.PrefabPath);
            }
            finally
            {
                if (loadedPrefab)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void ConfigureGrenadeSmokeTrail()
        {
            Material smokeMaterial = LoadRequired<Material>(GrenadeSmokeMaterialPath);
            GameObject root = PrefabUtility.LoadPrefabContents(GrenadeProjectilePath);
            Require(root != null, "Grenade projectile prefab is missing.");
            try
            {
                Transform existing = FindNamedTransform(root.transform, GrenadeSmokeName);
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                var smokeObject = new GameObject(GrenadeSmokeName);
                smokeObject.transform.SetParent(root.transform, false);
                smokeObject.transform.localPosition = Vector3.zero;
                smokeObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                ParticleSystem smoke = smokeObject.AddComponent<ParticleSystem>();
                var main = smoke.main;
                main.loop = true;
                main.playOnAwake = false;
                main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.82f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.075f);
                main.startColor = new Color(0.28f, 0.3f, 0.3f, 0.42f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 128;
                main.stopAction = ParticleSystemStopAction.None;

                var emission = smoke.emission;
                emission.enabled = true;
                emission.rateOverTime = 30f;

                var shape = smoke.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 10f;
                shape.radius = 0.012f;

                var colorOverLifetime = smoke.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(new Color(0.72f, 0.72f, 0.72f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.52f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colorOverLifetime.color = gradient;

                var noise = smoke.noise;
                noise.enabled = true;
                noise.strength = 0.09f;
                noise.frequency = 0.52f;
                noise.scrollSpeed = 0.16f;

                ParticleSystemRenderer renderer =
                    smoke.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = smokeMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                smoke.Clear(true);

                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, GrenadeProjectilePath, out success);
                Require(success, "Could not save grenade smoke trail.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureWeaponDefinitions()
        {
            for (int index = 0; index < Weapons.Length; index++)
            {
                WeaponPresentationSpec spec = Weapons[index];
                WeaponDefinition definition =
                    LoadRequired<WeaponDefinition>(spec.DefinitionPath);
                var serialized = new SerializedObject(definition);
                SetObject(serialized, "muzzleVfxPrefab", LoadRequired<GameObject>(spec.PrefabPath));
                SetObject(serialized, "fireAudioClip", LoadRequired<AudioClip>(spec.FireAudioPath));
                SetObject(serialized, "reloadAudioClip", LoadRequired<AudioClip>(spec.ReloadAudioPath));
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
            }
        }

        private static void ConfigureExplosionAudio()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ExplosionService[] services = FindSceneComponents<ExplosionService>(scene);
            Require(services.Length == 1, "Bootstrap must contain one ExplosionService.");
            var serialized = new SerializedObject(services[0]);
            SetObject(
                serialized,
                "explosionAudioClip",
                LoadRequired<AudioClip>(ExplosionAudioPath));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save Bootstrap scene.");
        }

        /// <summary>
        /// Rebinds an already-authored Stage 24 presenter after an older authoring stage
        /// replaces the persistent gallery target instances. Missing Stage 24 content is
        /// intentionally a no-op so historical setup fixtures remain independently usable.
        /// </summary>
        public static bool RebindLoadedPolygonPresenterIfPresent(Scene scene)
        {
            Require(
                scene.IsValid() && scene.isLoaded,
                "Polygon17 scene must be valid and loaded before rebinding feedback.");
            GameObject root = FindSceneRoot(scene, SceneRootName);
            if (root == null || root.GetComponent<ImpactEffectPresenter>() == null)
            {
                return false;
            }

            return ConfigureLoadedPolygonPresenter(scene, createIfMissing: false);
        }

        private static void ConfigurePolygonPresenter()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            Require(
                ConfigureLoadedPolygonPresenter(scene, createIfMissing: true),
                "Could not configure the Stage 24 impact presenter.");
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save Polygon17 scene.");
        }

        private static bool ConfigureLoadedPolygonPresenter(
            Scene scene,
            bool createIfMissing)
        {
            Require(
                scene.IsValid() && scene.isLoaded,
                "Polygon17 scene must be valid and loaded.");
            GameObject root = FindSceneRoot(scene, SceneRootName);
            if (root == null)
            {
                if (!createIfMissing)
                {
                    return false;
                }

                root = new GameObject(SceneRootName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            ImpactEffectPresenter presenter = root.GetComponent<ImpactEffectPresenter>();
            if (presenter == null)
            {
                if (!createIfMissing)
                {
                    return false;
                }

                presenter = root.AddComponent<ImpactEffectPresenter>();
            }

            Polygon17TargetGalleryController[] galleries =
                FindSceneComponents<Polygon17TargetGalleryController>(scene);
            Require(galleries.Length == 1, "Polygon17 must contain one target gallery.");
            Polygon17TargetGalleryController gallery = galleries[0];
            var tracks = new List<DeformableMesh>(ExpectedGalleryTrackCount);
            var stableIds = new HashSet<uint>();
            for (int slotIndex = 0;
                 slotIndex < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform targetRoot = gallery.GetTargetRoot(slotIndex);
                Require(targetRoot != null, "Gallery target root is missing: " + slotIndex);
                DeformableMesh[] slotTracks =
                    targetRoot.GetComponentsInChildren<DeformableMesh>(true);
                Array.Sort(
                    slotTracks,
                    (left, right) => left.StableTargetId.CompareTo(right.StableTargetId));
                for (int index = 0; index < slotTracks.Length; index++)
                {
                    DeformableMesh track = slotTracks[index];
                    Require(
                        track != null && stableIds.Add(track.StableTargetId),
                        "Gallery deformation track IDs must be unique and non-zero.");
                    tracks.Add(track);
                }
            }

            Require(
                tracks.Count == ExpectedGalleryTrackCount,
                "Stage 24 expects exactly 16 persistent gallery deformation tracks; found " +
                tracks.Count + ".");

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            var profiles = new MaterialImpactEffectProfile[Effects.Length];
            for (int index = 0; index < Effects.Length; index++)
            {
                profiles[index] =
                    LoadRequired<MaterialImpactEffectProfile>(Effects[index].ProfilePath);
            }

            presenter.ConfigureForEditor(tracks.ToArray(), profiles, 128);
            EditorUtility.SetDirty(presenter);
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        private static void ValidateProfiles()
        {
            var stableIds = new HashSet<int>();
            var materials = new HashSet<ImpactMaterialKind>();
            for (int index = 0; index < Effects.Length; index++)
            {
                EffectSpec spec = Effects[index];
                MaterialImpactEffectProfile profile =
                    LoadRequired<MaterialImpactEffectProfile>(spec.ProfilePath);
                Require(
                    profile.ValidatePresentation() ==
                    MaterialImpactEffectPresentationValidationError.None,
                    "Invalid presentation profile: " + spec.ProfilePath);
                Require(profile.MaterialKind == spec.MaterialKind, "Material kind mismatch.");
                Require(stableIds.Add(profile.StableEffectId), "Duplicate effect ID.");
                Require(materials.Add(profile.MaterialKind), "Duplicate material kind.");
                Require(profile.DecalMaterial == null, "Stage 24 decal policy is particles only.");
                GameObject prefab = profile.ImpactVfxPrefab;
                Require(prefab != null, "Impact VFX is null: " + spec.ProfilePath);
                Require(
                    prefab.GetComponent<ImpactEffectInstance>() != null,
                    "ImpactEffectInstance must be on the VFX root.");
                Require(
                    prefab.GetComponentsInChildren<AudioSource>(true).Length == 1,
                    "Impact VFX must own exactly one pooled AudioSource.");
                Require(
                    prefab.GetComponentsInChildren<ParticleSystem>(true).Length >= 2,
                    "Impact VFX must contain dust plus chips/sparks/fibres.");
            }
        }

        private static void ValidateWeapons()
        {
            var muzzlePrefabs = new HashSet<GameObject>();
            for (int index = 0; index < Weapons.Length; index++)
            {
                WeaponPresentationSpec spec = Weapons[index];
                WeaponDefinition definition =
                    LoadRequired<WeaponDefinition>(spec.DefinitionPath);
                Require(
                    definition.MuzzleVfxPrefab ==
                    LoadRequired<GameObject>(spec.PrefabPath),
                    "Weapon muzzle mapping mismatch: " + spec.DefinitionPath);
                Require(
                    definition.FireAudioClip == LoadRequired<AudioClip>(spec.FireAudioPath),
                    "Weapon fire audio mismatch: " + spec.DefinitionPath);
                Require(
                    definition.ReloadAudioClip == LoadRequired<AudioClip>(spec.ReloadAudioPath),
                    "Weapon reload audio mismatch: " + spec.DefinitionPath);
                Require(definition.ShellEjectionPrefab != null, "Shell prefab is required.");
                Require(muzzlePrefabs.Add(definition.MuzzleVfxPrefab), "Muzzle prefabs must differ.");
                Require(
                    definition.MuzzleVfxPrefab.GetComponentInChildren<ParticleSystem>(true) != null,
                    "Muzzle prefab requires a ParticleSystem.");
            }
        }

        private static void ValidateGrenadeSmoke()
        {
            GameObject grenade = LoadRequired<GameObject>(GrenadeProjectilePath);
            Transform smoke = FindNamedTransform(grenade.transform, GrenadeSmokeName);
            Require(smoke != null, "Grenade smoke trail is missing.");
            ParticleSystem particles = smoke.GetComponent<ParticleSystem>();
            Require(particles != null, "Grenade smoke object requires ParticleSystem.");
            Require(
                particles.main.simulationSpace == ParticleSystemSimulationSpace.World &&
                particles.main.stopAction == ParticleSystemStopAction.None,
                "Grenade smoke must be world-space and pool-resettable.");
        }

        private static void ValidateExplosionAudio()
        {
            Scene scene = EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);
            ExplosionService[] services = FindSceneComponents<ExplosionService>(scene);
            Require(services.Length == 1, "Bootstrap must contain one ExplosionService.");
            SerializedProperty clip = new SerializedObject(services[0])
                .FindProperty("explosionAudioClip");
            Require(
                clip != null &&
                clip.objectReferenceValue == LoadRequired<AudioClip>(ExplosionAudioPath),
                "Explosion audio mapping mismatch.");
        }

        private static void ValidatePolygonPresenter()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject root = FindSceneRoot(scene, SceneRootName);
            Require(root != null, "Stage 24 scene root is missing.");
            ImpactEffectPresenter presenter = root.GetComponent<ImpactEffectPresenter>();
            Require(presenter != null, "ImpactEffectPresenter is missing.");
            var serialized = new SerializedObject(presenter);
            SerializedProperty sources = serialized.FindProperty("sources");
            SerializedProperty profiles = serialized.FindProperty("profiles");
            Require(
                sources != null && sources.arraySize == ExpectedGalleryTrackCount,
                "Presenter must serialize all 16 gallery tracks.");
            Require(
                profiles != null && profiles.arraySize == Effects.Length,
                "Presenter must serialize five material profiles.");
            var stableTargetIds = new HashSet<uint>();
            for (int index = 0; index < sources.arraySize; index++)
            {
                DeformableMesh source =
                    sources.GetArrayElementAtIndex(index).objectReferenceValue
                    as DeformableMesh;
                Require(
                    source != null &&
                    source.StableTargetId != 0u &&
                    stableTargetIds.Add(source.StableTargetId),
                    "Presenter source " + index +
                    " must reference a unique persistent DeformableMesh.");
            }

            for (int index = 0; index < profiles.arraySize; index++)
            {
                MaterialImpactEffectProfile profile =
                    profiles.GetArrayElementAtIndex(index).objectReferenceValue
                    as MaterialImpactEffectProfile;
                Require(
                    profile != null &&
                    profile.ValidatePresentation() ==
                    MaterialImpactEffectPresentationValidationError.None,
                    "Presenter profile " + index +
                    " must reference a valid material presentation profile.");
            }
        }

        private static void ClearChildren(Transform root)
        {
            for (int index = root.childCount - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(root.GetChild(index).gameObject);
            }
        }

        private static Transform FindNamedTransform(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int index = 0; index < root.childCount; index++)
            {
                Transform found = FindNamedTransform(root.GetChild(index), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static T[] FindSceneComponents<T>(Scene scene)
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
            SerializedProperty property = serialized.FindProperty(propertyName);
            Require(
                property != null,
                serialized.targetObject.GetType().Name +
                " has no serialized property '" + propertyName + "'.");
            property.objectReferenceValue = value;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private readonly struct EffectSpec
        {
            public EffectSpec(
                ImpactMaterialKind materialKind,
                string profilePath,
                string name,
                string audioPath,
                Color primaryColor,
                Color accentColor,
                int primaryCount,
                int accentCount,
                float primarySpeed,
                float accentSpeed,
                float gravity,
                float primarySize,
                float accentSize,
                int poolCapacity,
                float lifetimeSeconds,
                float effectScale,
                float audioVolume,
                float audioPitchJitter,
                bool stretchAccent)
            {
                MaterialKind = materialKind;
                ProfilePath = profilePath;
                Name = name;
                AudioPath = audioPath;
                PrimaryColor = primaryColor;
                AccentColor = accentColor;
                PrimaryCount = primaryCount;
                AccentCount = accentCount;
                PrimarySpeed = primarySpeed;
                AccentSpeed = accentSpeed;
                Gravity = gravity;
                PrimarySize = primarySize;
                AccentSize = accentSize;
                PoolCapacity = poolCapacity;
                LifetimeSeconds = lifetimeSeconds;
                EffectScale = effectScale;
                AudioVolume = audioVolume;
                AudioPitchJitter = audioPitchJitter;
                StretchAccent = stretchAccent;
                MaterialPath = MaterialRoot + "/MAT_Impact_" + name + ".mat";
                AccentMaterialPath = MaterialRoot + "/MAT_Impact_" + name + "_Accent.mat";
                PrefabPath = PrefabRoot + "/VFX_Impact_" + name + ".prefab";
            }

            public ImpactMaterialKind MaterialKind { get; }
            public string ProfilePath { get; }
            public string Name { get; }
            public string AudioPath { get; }
            public Color PrimaryColor { get; }
            public Color AccentColor { get; }
            public int PrimaryCount { get; }
            public int AccentCount { get; }
            public float PrimarySpeed { get; }
            public float AccentSpeed { get; }
            public float Gravity { get; }
            public float PrimarySize { get; }
            public float AccentSize { get; }
            public int PoolCapacity { get; }
            public float LifetimeSeconds { get; }
            public float EffectScale { get; }
            public float AudioVolume { get; }
            public float AudioPitchJitter { get; }
            public bool StretchAccent { get; }
            public string MaterialPath { get; }
            public string AccentMaterialPath { get; }
            public string PrefabPath { get; }
        }

        private readonly struct WeaponPresentationSpec
        {
            public WeaponPresentationSpec(
                string definitionPath,
                string name,
                string fireAudioPath,
                string reloadAudioPath,
                Color color,
                int count,
                float size,
                float speed,
                float coneAngleDegrees,
                float lightRange,
                float lightIntensity)
            {
                DefinitionPath = definitionPath;
                Name = name;
                FireAudioPath = fireAudioPath;
                ReloadAudioPath = reloadAudioPath;
                Color = color;
                Count = count;
                Size = size;
                Speed = speed;
                ConeAngleDegrees = coneAngleDegrees;
                LightRange = lightRange;
                LightIntensity = lightIntensity;
                MaterialPath = MaterialRoot + "/MAT_Muzzle_" + name + ".mat";
                PrefabPath = PrefabRoot + "/VFX_Muzzle_" + name + ".prefab";
            }

            public string DefinitionPath { get; }
            public string Name { get; }
            public string FireAudioPath { get; }
            public string ReloadAudioPath { get; }
            public Color Color { get; }
            public int Count { get; }
            public float Size { get; }
            public float Speed { get; }
            public float ConeAngleDegrees { get; }
            public float LightRange { get; }
            public float LightIntensity { get; }
            public string MaterialPath { get; }
            public string PrefabPath { get; }
        }
    }
}
