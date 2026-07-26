using System;
using System.Globalization;
using System.IO;
using System.Text;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotent first-party authoring pass for the Stage 16 ballistic core. It owns only the
    /// projectile visual/material paths, the reserved ReplayGhost layer and the serialized
    /// ProjectilePool composition in Bootstrap.
    /// </summary>
    public static class ImpactLabStage16ProjectileSetup
    {
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";
        private const int ReplayGhostLayerIndex = 9;
        private const string ReplayGhostLayerName = "ReplayGhost";
        private const string PlayerWeaponLayerName = "PlayerWeapon";
        private const int SweepBufferCapacity = 64;
        private const string VisualAuditOutputPath =
            "work/stage16/visual_audit/projectile_prefabs.png";

        private static readonly ProjectileVisualSpec[] VisualSpecs =
        {
            new ProjectileVisualSpec(
                ProjectileArchetype.PistolBullet,
                "PV_PistolBullet",
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_PistolBullet.mat",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_PistolBulletTrail.mat",
                "Capsule.fbx",
                new Vector3(0.010f, 0.026f, 0.010f),
                Quaternion.Euler(90f, 0f, 0f),
                new Color(0.96f, 0.56f, 0.16f, 1f),
                new Color(1f, 0.48f, 0.12f, 0.82f),
                0.012f,
                0.0015f,
                0.12f,
                0.006f),
            new ProjectileVisualSpec(
                ProjectileArchetype.SniperBullet,
                "PV_SniperBullet",
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_SniperBullet.mat",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_SniperBulletTrail.mat",
                "Capsule.fbx",
                new Vector3(0.012f, 0.055f, 0.012f),
                Quaternion.Euler(90f, 0f, 0f),
                new Color(0.30f, 0.82f, 0.95f, 1f),
                new Color(0.16f, 0.88f, 1f, 0.88f),
                0.014f,
                0.001f,
                0.002f,
                0.01f),
            new ProjectileVisualSpec(
                ProjectileArchetype.ShotgunPellet,
                "PV_ShotgunPellet",
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPellet.mat",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPelletTrail.mat",
                "Sphere.fbx",
                new Vector3(0.012f, 0.012f, 0.012f),
                Quaternion.identity,
                new Color(0.98f, 0.70f, 0.30f, 1f),
                new Color(1f, 0.58f, 0.16f, 0.46f),
                0.0045f,
                0.0005f,
                0.025f,
                0.006f),
            new ProjectileVisualSpec(
                ProjectileArchetype.GrenadeShell,
                "PV_GrenadeShell",
                "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_GrenadeShell.mat",
                "Assets/ImpactLab/Content/Projectiles/Materials/MAT_GrenadeShellTrail.mat",
                "Capsule.fbx",
                new Vector3(0.045f, 0.072f, 0.045f),
                Quaternion.Euler(90f, 0f, 0f),
                new Color(0.32f, 0.42f, 0.18f, 1f),
                new Color(1f, 0.34f, 0.08f, 0.68f),
                0.026f,
                0.0035f,
                0.24f,
                0.01f)
        };

        private static readonly ProjectileDefinitionSpec[] DefinitionSpecs =
        {
            new ProjectileDefinitionSpec(
                ProjectileArchetype.PistolBullet,
                prewarmCapacity: 32,
                physicalRadiusMeters: 0.0045f,
                massKilograms: 0.008f,
                gravityScale: 1f,
                linearDragPerSecond: 0.002f,
                maximumLifetimeSeconds: 3f,
                maximumRangeMeters: 500f,
                requestedImpactRadiusMeters: 0.08f,
                impactKind: ImpactKind.Bullet),
            new ProjectileDefinitionSpec(
                ProjectileArchetype.SniperBullet,
                prewarmCapacity: 16,
                physicalRadiusMeters: 0.0025f,
                massKilograms: 0.0113f,
                gravityScale: 1f,
                linearDragPerSecond: 0.001f,
                maximumLifetimeSeconds: 4f,
                maximumRangeMeters: 1500f,
                requestedImpactRadiusMeters: 0.11f,
                impactKind: ImpactKind.Bullet),
            new ProjectileDefinitionSpec(
                ProjectileArchetype.ShotgunPellet,
                prewarmCapacity: 64,
                physicalRadiusMeters: 0.003f,
                massKilograms: 0.0032f,
                gravityScale: 1f,
                linearDragPerSecond: 0.035f,
                maximumLifetimeSeconds: 0.55f,
                maximumRangeMeters: 45f,
                requestedImpactRadiusMeters: 0.045f,
                impactKind: ImpactKind.Pellet),
            new ProjectileDefinitionSpec(
                ProjectileArchetype.GrenadeShell,
                prewarmCapacity: 16,
                physicalRadiusMeters: 0.024f,
                massKilograms: 0.23f,
                gravityScale: 1f,
                linearDragPerSecond: 0.04f,
                maximumLifetimeSeconds: 2.4f,
                maximumRangeMeters: 80f,
                requestedImpactRadiusMeters: 0.24f,
                impactKind: ImpactKind.Bullet)
        };

        [MenuItem("Tools/Impact Lab/Stage 16/Build Projectile Core Assets")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = ExecuteTwice();
            Debug.Log(
                "[ImpactLab] Stage 16 projectile assets validated twice. SIGNATURE=" +
                signature);
        }

        public static void RunBatch()
        {
            try
            {
                string signature = ExecuteTwice();
                Debug.Log(
                    "[ImpactLab] Stage 16 projectile assets validated twice. SIGNATURE=" +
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

        [MenuItem("Tools/Impact Lab/Stage 16/Render Projectile Visual Audit")]
        public static void RenderVisualAuditBatch()
        {
            try
            {
                ValidateForTests();
                RenderVisualAudit();
                Debug.Log(
                    "[ImpactLab] Stage 16 projectile visual audit rendered: " +
                    VisualAuditOutputPath);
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
            _ = ImpactLabPathGuard.ProjectRoot;
            ValidateOwnedPaths();
            RequireReplayGhostLayer();
            ValidateMaterialsAndPrefabs();

            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene =
                    EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
                ValidateBootstrapConfiguration(scene);
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static string ExecuteTwice()
        {
            string first = ExecuteWithSceneRestore();
            string second = ExecuteWithSceneRestore();
            Require(
                string.Equals(first, second, StringComparison.Ordinal),
                "Stage 16 authoring is not idempotent.");
            return second;
        }

        private static string ExecuteWithSceneRestore()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            ValidateOwnedPaths();
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EnsureReplayGhostLayer();
                for (int i = 0; i < VisualSpecs.Length; i++)
                {
                    ProjectileVisualSpec spec = VisualSpecs[i];
                    Material surfaceMaterial = EnsureSurfaceMaterial(in spec);
                    Material trailMaterial = EnsureTrailMaterial(in spec);
                    EnsureVisualPrefab(in spec, surfaceMaterial, trailMaterial);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                Scene scene =
                    EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
                ConfigureBootstrap(scene);
                Require(
                    EditorSceneManager.SaveScene(scene, BootstrapScenePath),
                    "Unity could not save the Stage 16 Bootstrap configuration.");
                AssetDatabase.SaveAssets();

                ValidateMaterialsAndPrefabs();
                ValidateBootstrapConfiguration(scene);
                return BuildSemanticSignature();
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static void ValidateOwnedPaths()
        {
            GuardAssetPath(BootstrapScenePath);
            GuardAssetPath(TagManagerPath);
            for (int i = 0; i < VisualSpecs.Length; i++)
            {
                GuardAssetPath(VisualSpecs[i].PrefabPath);
                GuardAssetPath(VisualSpecs[i].SurfaceMaterialPath);
                GuardAssetPath(VisualSpecs[i].TrailMaterialPath);
            }
        }

        private static void GuardAssetPath(string projectRelativePath)
        {
            _ = ImpactLabPathGuard.ResolveProjectRelativePath(projectRelativePath);
        }

        private static void EnsureReplayGhostLayer()
        {
            GuardAssetPath(TagManagerPath);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(TagManagerPath);
            Require(assets.Length == 1, "TagManager asset could not be loaded.");

            var serialized = new SerializedObject(assets[0]);
            SerializedProperty layers = serialized.FindProperty("layers");
            Require(
                layers != null && layers.isArray && layers.arraySize >= 32,
                "TagManager layers property is unavailable.");

            for (int index = 8; index < 32; index++)
            {
                string existing = layers.GetArrayElementAtIndex(index).stringValue;
                if (index != ReplayGhostLayerIndex &&
                    string.Equals(
                        existing,
                        ReplayGhostLayerName,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "ReplayGhost already occupies layer " + index +
                        "; refusing to duplicate or move an existing user layer.");
                }
            }

            SerializedProperty reserved =
                layers.GetArrayElementAtIndex(ReplayGhostLayerIndex);
            string reservedName = reserved.stringValue;
            if (string.IsNullOrEmpty(reservedName))
            {
                reserved.stringValue = ReplayGhostLayerName;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(assets[0]);
                AssetDatabase.SaveAssets();
            }
            else
            {
                Require(
                    string.Equals(
                        reservedName,
                        ReplayGhostLayerName,
                        StringComparison.Ordinal),
                    "Layer 9 is already named '" + reservedName +
                    "'; Stage 16 will not overwrite it with ReplayGhost.");
            }

            RequireReplayGhostLayer();
        }

        private static void RequireReplayGhostLayer()
        {
            int layer = LayerMask.NameToLayer(ReplayGhostLayerName);
            Require(
                layer == ReplayGhostLayerIndex,
                "ReplayGhost must occupy reserved user layer 9.");
        }

        private static Material EnsureSurfaceMaterial(in ProjectileVisualSpec spec)
        {
            GuardAssetPath(spec.SurfaceMaterialPath);
            ImpactLabPathGuard.EnsureParentDirectory(spec.SurfaceMaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Require(shader != null, "URP Lit shader is unavailable.");

            Material material = LoadOrCreateMaterial(spec.SurfaceMaterialPath, shader);
            material.name = GetAssetName(spec.SurfaceMaterialPath);
            material.shader = shader;
            material.SetColor("_BaseColor", spec.SurfaceColor);
            material.SetFloat("_Metallic", spec.Archetype == ProjectileArchetype.GrenadeShell
                ? 0.35f
                : 0.72f);
            material.SetFloat("_Smoothness", spec.Archetype == ProjectileArchetype.GrenadeShell
                ? 0.34f
                : 0.68f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor(
                    "_EmissionColor",
                    spec.SurfaceColor * (spec.Archetype == ProjectileArchetype.SniperBullet
                        ? 1.4f
                        : 0.22f));
                material.EnableKeyword("_EMISSION");
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnsureTrailMaterial(in ProjectileVisualSpec spec)
        {
            GuardAssetPath(spec.TrailMaterialPath);
            ImpactLabPathGuard.EnsureParentDirectory(spec.TrailMaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Require(shader != null, "URP Unlit shader is unavailable.");

            Material material = LoadOrCreateMaterial(spec.TrailMaterialPath, shader);
            material.name = GetAssetName(spec.TrailMaterialPath);
            material.shader = shader;
            material.SetColor("_BaseColor", spec.TrailColor);
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
            }

            if (material.HasProperty("_Blend"))
            {
                material.SetFloat("_Blend", 0f);
            }

            if (material.HasProperty("_SrcBlend"))
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            }

            if (material.HasProperty("_DstBlend"))
            {
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }

            if (material.HasProperty("_ZWrite"))
            {
                material.SetFloat("_ZWrite", 0f);
            }

            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreateMaterial(string assetPath, Shader shader)
        {
            GuardAssetPath(assetPath);
            UnityEngine.Object existing = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (existing != null && !(existing is Material))
            {
                throw new InvalidOperationException(
                    "Stage 16 owned material path contains a different asset type: " +
                    assetPath);
            }

            Material material = existing as Material;
            if (material != null)
            {
                return material;
            }

            material = new Material(shader);
            GuardAssetPath(assetPath);
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private static void EnsureVisualPrefab(
            in ProjectileVisualSpec spec,
            Material surfaceMaterial,
            Material trailMaterial)
        {
            GuardAssetPath(spec.PrefabPath);
            ImpactLabPathGuard.EnsureParentDirectory(spec.PrefabPath);
            UnityEngine.Object existing = AssetDatabase.LoadMainAssetAtPath(spec.PrefabPath);
            if (existing != null && !(existing is GameObject))
            {
                throw new InvalidOperationException(
                    "Stage 16 owned prefab path contains a different asset type: " +
                    spec.PrefabPath);
            }

            if (existing is GameObject existingPrefab &&
                existingPrefab.GetComponent<BallisticProjectile>() == null)
            {
                throw new InvalidOperationException(
                    "Refusing to overwrite an unrelated prefab at " + spec.PrefabPath);
            }

            GameObject root = new GameObject(spec.PrefabName);
            try
            {
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
                BallisticProjectile projectile =
                    root.AddComponent<BallisticProjectile>();
                ConfigureTrail(root.AddComponent<TrailRenderer>(), in spec, trailMaterial);

                Transform visualParent = root.transform;
                Transform spinRoot = null;
                if (spec.Archetype == ProjectileArchetype.GrenadeShell)
                {
                    var spinRootObject = new GameObject("SpinRoot");
                    spinRootObject.transform.SetParent(
                        root.transform,
                        worldPositionStays: false);
                    spinRoot = spinRootObject.transform;
                    visualParent = spinRoot;

                    var projectileSerialized = new SerializedObject(projectile);
                    RequireProperty(
                        projectileSerialized,
                        "spinRoot").objectReferenceValue = spinRoot;
                    projectileSerialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var visual = new GameObject("Visual_ZForward");
                visual.transform.SetParent(visualParent, worldPositionStays: false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = spec.VisualLocalRotation;
                visual.transform.localScale = spec.VisualLocalScale;
                Mesh mesh = Resources.GetBuiltinResource<Mesh>(spec.BuiltinMeshName);
                Require(mesh != null, "Built-in projectile mesh is unavailable: " +
                    spec.BuiltinMeshName);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = surfaceMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                if (spinRoot != null)
                {
                    var witness = new GameObject("SpinWitness");
                    witness.transform.SetParent(spinRoot, worldPositionStays: false);
                    witness.transform.localPosition = new Vector3(0.052f, 0f, 0f);
                    witness.transform.localRotation = Quaternion.identity;
                    witness.transform.localScale = Vector3.one * 0.014f;
                    Mesh witnessMesh =
                        Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                    Require(
                        witnessMesh != null,
                        "Built-in grenade spin witness mesh is unavailable.");
                    witness.AddComponent<MeshFilter>().sharedMesh = witnessMesh;
                    MeshRenderer witnessRenderer =
                        witness.AddComponent<MeshRenderer>();
                    witnessRenderer.sharedMaterial = surfaceMaterial;
                    witnessRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    witnessRenderer.receiveShadows = false;
                    witnessRenderer.lightProbeUsage = LightProbeUsage.Off;
                    witnessRenderer.reflectionProbeUsage =
                        ReflectionProbeUsage.Off;
                    witnessRenderer.motionVectorGenerationMode =
                        MotionVectorGenerationMode.ForceNoMotion;
                }

                bool success;
                GuardAssetPath(spec.PrefabPath);
                PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath, out success);
                Require(success, "Unity could not save projectile prefab: " + spec.PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureTrail(
            TrailRenderer trail,
            in ProjectileVisualSpec spec,
            Material trailMaterial)
        {
            trail.sharedMaterial = trailMaterial;
            trail.time = spec.TrailTimeSeconds;
            trail.minVertexDistance = spec.TrailMinimumVertexDistanceMeters;
            trail.startWidth = spec.TrailStartWidthMeters;
            trail.endWidth = spec.TrailEndWidthMeters;
            trail.startColor = spec.TrailColor;
            trail.endColor = new Color(
                spec.TrailColor.r,
                spec.TrailColor.g,
                spec.TrailColor.b,
                0f);
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            int roundedVertexCount =
                spec.Archetype == ProjectileArchetype.ShotgunPellet ? 1 : 2;
            trail.numCornerVertices = roundedVertexCount;
            trail.numCapVertices = roundedVertexCount;
            trail.generateLightingData = false;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.lightProbeUsage = LightProbeUsage.Off;
            trail.reflectionProbeUsage = ReflectionProbeUsage.Off;
            trail.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            trail.Clear();
        }

        private static void ConfigureBootstrap(Scene scene)
        {
            GuardAssetPath(BootstrapScenePath);
            Require(scene.IsValid() && scene.isLoaded, "Bootstrap scene could not be loaded.");
            ServiceBootstrap bootstrap = RequireSingleSceneComponent<ServiceBootstrap>(scene);
            ProjectilePool[] pools = GetSceneComponents<ProjectilePool>(scene);
            Require(pools.Length <= 1, "Bootstrap contains multiple ProjectilePool components.");

            ProjectilePool pool = pools.Length == 0
                ? bootstrap.gameObject.AddComponent<ProjectilePool>()
                : pools[0];
            Require(
                pool.gameObject == bootstrap.gameObject,
                "ProjectilePool must remain on the persistent Bootstrap service root.");
            pool.enabled = true;

            int playerWeaponLayer = LayerMask.NameToLayer(PlayerWeaponLayerName);
            Require(playerWeaponLayer == 8, "PlayerWeapon must remain on reserved layer 8.");
            RequireReplayGhostLayer();
            int collisionMask =
                ~((1 << playerWeaponLayer) | (1 << ReplayGhostLayerIndex));

            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            Require(definitions.isArray, "ProjectilePool definitions must be an array.");
            definitions.arraySize = DefinitionSpecs.Length;
            for (int i = 0; i < DefinitionSpecs.Length; i++)
            {
                ProjectileDefinitionSpec spec = DefinitionSpecs[i];
                ProjectileVisualSpec visualSpec = FindVisualSpec(spec.Archetype);
                GameObject prefab =
                    AssetDatabase.LoadAssetAtPath<GameObject>(visualSpec.PrefabPath);
                Require(prefab != null, "Projectile prefab is missing: " +
                    visualSpec.PrefabPath);
                SerializedProperty definition = definitions.GetArrayElementAtIndex(i);
                SetEnum(definition, "archetype", (int)spec.Archetype);
                SetObjectReference(definition, "visualPrefab", prefab);
                SetInteger(definition, "prewarmCapacity", spec.PrewarmCapacity);
                SetFloat(
                    definition,
                    "physicalRadiusMeters",
                    spec.PhysicalRadiusMeters);
                SetFloat(definition, "massKilograms", spec.MassKilograms);
                SetFloat(definition, "gravityScale", spec.GravityScale);
                SetFloat(
                    definition,
                    "linearDragPerSecond",
                    spec.LinearDragPerSecond);
                SetFloat(
                    definition,
                    "maximumLifetimeSeconds",
                    spec.MaximumLifetimeSeconds);
                SetFloat(
                    definition,
                    "maximumRangeMeters",
                    spec.MaximumRangeMeters);
                SetFloat(
                    definition,
                    "requestedImpactRadiusMeters",
                    spec.RequestedImpactRadiusMeters);
                SetInteger(definition, "collisionMask", collisionMask);
                SetEnum(definition, "impactKind", (int)spec.ImpactKind);
            }

            RequireProperty(serialized, "demonstrationSpeedScale").floatValue = 1f;
            RequireProperty(serialized, "sweepBufferCapacity").intValue =
                SweepBufferCapacity;
            SerializedProperty drawDebug = serialized.FindProperty("drawDebugTrajectory");
            if (drawDebug != null)
            {
                drawDebug.boolValue = false;
            }

            SerializedProperty debugDuration =
                serialized.FindProperty("debugTrajectoryDuration");
            if (debugDuration != null)
            {
                debugDuration.floatValue = 0.25f;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pool);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void RenderVisualAudit()
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var createdObjects = new GameObject[VisualSpecs.Length + 3];
            RenderTexture renderTexture = null;
            Texture2D readback = null;
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                float[] horizontalPositions = { -0.27f, -0.09f, 0.09f, 0.27f };
                for (int i = 0; i < VisualSpecs.Length; i++)
                {
                    ProjectileVisualSpec spec = VisualSpecs[i];
                    GameObject prefab =
                        AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
                    Require(prefab != null, "Missing visual audit prefab: " + spec.PrefabPath);
                    GameObject instance =
                        PrefabUtility.InstantiatePrefab(prefab, previewScene) as GameObject;
                    Require(instance != null, "Could not instantiate visual audit prefab: " +
                        spec.PrefabPath);
                    instance.transform.SetPositionAndRotation(
                        new Vector3(horizontalPositions[i], 0f, 0f),
                        Quaternion.Euler(8f, -35f, -5f));
                    createdObjects[i] = instance;

                    TrailRenderer trail = instance.GetComponent<TrailRenderer>();
                    Require(trail != null && trail.transform == instance.transform,
                        "Visual audit requires a physical-root trail: " + spec.PrefabPath);
                    trail.emitting = false;
                    trail.Clear();
                    // Shader warm-up in a fresh batch Editor can outlive the authored
                    // 0.08-0.32 s trail lifetime. Extend only the preview instance so the real
                    // configured streak survives until Camera.Render.
                    trail.time = 1000f;
                    Vector3 forward = instance.transform.forward;
                    const int trailSamples = 12;
                    for (int sample = 0; sample < trailSamples; sample++)
                    {
                        float normalized = sample / (trailSamples - 1f);
                        trail.AddPosition(
                            instance.transform.position -
                            (forward * Mathf.Lerp(0.34f, 0f, normalized)));
                    }

                    Require(trail.positionCount == trailSamples,
                        "Visual audit trail points were not accepted: " + spec.PrefabPath);
                    trail.emitting = true;
                }

                var keyObject = new GameObject("Stage16VisualAudit_Key");
                SceneManager.MoveGameObjectToScene(keyObject, previewScene);
                Light key = keyObject.AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 3.0f;
                key.color = new Color(1f, 0.75f, 0.50f);
                keyObject.transform.rotation = Quaternion.Euler(32f, 145f, 0f);
                createdObjects[VisualSpecs.Length] = keyObject;

                var fillObject = new GameObject("Stage16VisualAudit_Fill");
                SceneManager.MoveGameObjectToScene(fillObject, previewScene);
                Light fill = fillObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 2.2f;
                fill.color = new Color(0.30f, 0.68f, 1f);
                fillObject.transform.rotation = Quaternion.Euler(18f, -35f, 0f);
                createdObjects[VisualSpecs.Length + 1] = fillObject;

                var cameraObject = new GameObject("Stage16VisualAudit_Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.overrideSceneCullingMask =
                    EditorSceneManager.GetSceneCullingMask(previewScene);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.018f, 0.025f, 0.042f, 1f);
                camera.orthographic = true;
                camera.orthographicSize = 0.22f;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 10f;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                cameraObject.transform.position = new Vector3(0f, 0.16f, -1.0f);
                cameraObject.transform.rotation = Quaternion.LookRotation(
                    new Vector3(0f, 0.01f, 0f) - cameraObject.transform.position,
                    Vector3.up);
                createdObjects[VisualSpecs.Length + 2] = cameraObject;

                renderTexture =
                    new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32)
                    {
                        antiAliasing = 4
                    };
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture.active = renderTexture;
                readback = new Texture2D(1600, 900, TextureFormat.RGB24, false, true);
                readback.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                readback.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                byte[] png = readback.EncodeToPNG();
                Require(png != null && png.Length > 10000,
                    "Projectile visual audit render is unexpectedly empty.");
                ImpactLabPathGuard.EnsureParentDirectory(VisualAuditOutputPath);
                string outputPath =
                    ImpactLabPathGuard.ResolveProjectRelativePath(VisualAuditOutputPath);
                File.WriteAllBytes(outputPath, png);
                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (readback != null)
                {
                    UnityEngine.Object.DestroyImmediate(readback);
                }

                if (renderTexture != null)
                {
                    renderTexture.Release();
                    UnityEngine.Object.DestroyImmediate(renderTexture);
                }

                for (int i = 0; i < createdObjects.Length; i++)
                {
                    if (createdObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(createdObjects[i]);
                    }
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
                if (previousScene.IsValid())
                {
                    SceneManager.SetActiveScene(previousScene);
                }
            }
        }

        private static void ValidateMaterialsAndPrefabs()
        {
            for (int i = 0; i < VisualSpecs.Length; i++)
            {
                ProjectileVisualSpec spec = VisualSpecs[i];
                GuardAssetPath(spec.SurfaceMaterialPath);
                GuardAssetPath(spec.TrailMaterialPath);
                GuardAssetPath(spec.PrefabPath);
                Require(
                    AssetDatabase.LoadAssetAtPath<Material>(spec.SurfaceMaterialPath) != null,
                    "Surface material is missing: " + spec.SurfaceMaterialPath);
                Require(
                    AssetDatabase.LoadAssetAtPath<Material>(spec.TrailMaterialPath) != null,
                    "Trail material is missing: " + spec.TrailMaterialPath);

                GameObject root = PrefabUtility.LoadPrefabContents(spec.PrefabPath);
                Require(root != null, "Projectile prefab could not be loaded: " +
                    spec.PrefabPath);
                try
                {
                    Require(root.name == spec.PrefabName,
                        "Projectile prefab root name drifted: " + spec.PrefabPath);
                    Require(root.transform.localPosition == Vector3.zero &&
                            root.transform.localRotation == Quaternion.identity &&
                            root.transform.localScale == Vector3.one,
                        "Projectile prefab physical root transform must be identity: " +
                        spec.PrefabPath);
                    Require(
                        root.GetComponents<BallisticProjectile>().Length == 1,
                        "Projectile prefab must have one BallisticProjectile on its root: " +
                        spec.PrefabPath);
                    TrailRenderer[] trails =
                        root.GetComponentsInChildren<TrailRenderer>(includeInactive: true);
                    Require(
                        trails.Length == 1 &&
                        trails[0].transform == root.transform &&
                        !trails[0].autodestruct,
                        "Projectile trail must be unique, root-bound and reusable: " +
                        spec.PrefabPath);
                    Require(
                        root.GetComponentsInChildren<Collider>(includeInactive: true).Length ==
                        0,
                        "Projectile visual prefab may not contain a Collider: " +
                        spec.PrefabPath);
                    Require(
                        root.GetComponentsInChildren<Rigidbody>(includeInactive: true).Length ==
                        0,
                        "Projectile visual prefab may not contain a Rigidbody: " +
                        spec.PrefabPath);
                    Transform visual =
                        spec.Archetype == ProjectileArchetype.GrenadeShell
                            ? root.transform.Find(
                                "SpinRoot/Visual_ZForward")
                            : root.transform.Find("Visual_ZForward");
                    Require(
                        visual != null &&
                        visual.GetComponent<MeshFilter>() != null &&
                        visual.GetComponent<MeshRenderer>() != null,
                        "Projectile +Z visual is incomplete: " + spec.PrefabPath);
                    if (spec.Archetype == ProjectileArchetype.GrenadeShell)
                    {
                        BallisticProjectile projectile =
                            root.GetComponent<BallisticProjectile>();
                        Transform spinRoot =
                            root.transform.Find("SpinRoot");
                        Transform spinWitness =
                            root.transform.Find("SpinRoot/SpinWitness");
                        Require(
                            projectile != null &&
                            projectile.SpinRoot == spinRoot &&
                            spinWitness != null &&
                            spinWitness.GetComponent<MeshRenderer>() != null,
                            "Grenade visual requires one authored SpinRoot and visible SpinWitness.");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void ValidateBootstrapConfiguration(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded, "Bootstrap scene is not loaded.");
            ServiceBootstrap bootstrap = RequireSingleSceneComponent<ServiceBootstrap>(scene);
            ProjectilePool pool = RequireSingleSceneComponent<ProjectilePool>(scene);
            Require(
                pool.gameObject == bootstrap.gameObject && pool.enabled,
                "Bootstrap ProjectilePool must be enabled on the persistent service root.");

            int playerWeaponLayer = LayerMask.NameToLayer(PlayerWeaponLayerName);
            Require(playerWeaponLayer == 8, "PlayerWeapon must remain on reserved layer 8.");
            int expectedCollisionMask =
                ~((1 << playerWeaponLayer) | (1 << ReplayGhostLayerIndex));

            var serialized = new SerializedObject(pool);
            SerializedProperty definitions = RequireProperty(serialized, "definitions");
            Require(
                definitions.isArray && definitions.arraySize == DefinitionSpecs.Length,
                "Bootstrap ProjectilePool must contain exactly four definitions.");

            int capacityTotal = 0;
            for (int i = 0; i < DefinitionSpecs.Length; i++)
            {
                ProjectileDefinitionSpec expected = DefinitionSpecs[i];
                ProjectileVisualSpec visualSpec = FindVisualSpec(expected.Archetype);
                SerializedProperty definition = definitions.GetArrayElementAtIndex(i);
                Require(
                    RequireRelative(definition, "archetype").enumValueIndex ==
                    (int)expected.Archetype,
                    "Projectile definition archetype order drifted.");
                Require(
                    RequireRelative(definition, "visualPrefab").objectReferenceValue ==
                    AssetDatabase.LoadAssetAtPath<GameObject>(visualSpec.PrefabPath),
                    "Projectile definition visual reference drifted: " +
                    expected.Archetype);
                int capacity =
                    RequireRelative(definition, "prewarmCapacity").intValue;
                capacityTotal += capacity;
                Require(capacity == expected.PrewarmCapacity,
                    "Projectile capacity drifted: " + expected.Archetype);
                RequireFloat(
                    definition,
                    "physicalRadiusMeters",
                    expected.PhysicalRadiusMeters);
                RequireFloat(
                    definition,
                    "massKilograms",
                    expected.MassKilograms);
                RequireFloat(definition, "gravityScale", expected.GravityScale);
                RequireFloat(
                    definition,
                    "linearDragPerSecond",
                    expected.LinearDragPerSecond);
                RequireFloat(
                    definition,
                    "maximumLifetimeSeconds",
                    expected.MaximumLifetimeSeconds);
                RequireFloat(
                    definition,
                    "maximumRangeMeters",
                    expected.MaximumRangeMeters);
                RequireFloat(
                    definition,
                    "requestedImpactRadiusMeters",
                    expected.RequestedImpactRadiusMeters);
                Require(
                    RequireRelative(definition, "collisionMask").intValue ==
                    expectedCollisionMask,
                    "Projectile collision mask drifted: " + expected.Archetype);
                Require(
                    RequireRelative(definition, "impactKind").enumValueIndex ==
                    (int)expected.ImpactKind,
                    "Projectile impact kind drifted: " + expected.Archetype);
            }

            Require(capacityTotal == 128,
                "Projectile warm budget must remain exactly 128 instances.");
            Require(
                Mathf.Approximately(
                    RequireProperty(serialized, "demonstrationSpeedScale").floatValue,
                    1f),
                "Default demonstration speed scale must remain physical 1x.");
            Require(
                RequireProperty(serialized, "sweepBufferCapacity").intValue ==
                SweepBufferCapacity,
                "Projectile sweep buffer capacity drifted.");
        }

        private static string BuildSemanticSignature()
        {
            var builder = new StringBuilder(512);
            builder.Append("ReplayGhost@9|warm=128|sweep=");
            builder.Append(SweepBufferCapacity);
            for (int i = 0; i < VisualSpecs.Length; i++)
            {
                ProjectileVisualSpec visual = VisualSpecs[i];
                ProjectileDefinitionSpec definition = DefinitionSpecs[i];
                string prefabGuid = AssetDatabase.AssetPathToGUID(visual.PrefabPath);
                string surfaceGuid =
                    AssetDatabase.AssetPathToGUID(visual.SurfaceMaterialPath);
                string trailGuid = AssetDatabase.AssetPathToGUID(visual.TrailMaterialPath);
                Require(
                    !string.IsNullOrEmpty(prefabGuid) &&
                    !string.IsNullOrEmpty(surfaceGuid) &&
                    !string.IsNullOrEmpty(trailGuid),
                    "Stage 16 asset GUID is missing for " + visual.Archetype);
                builder.Append('|');
                builder.Append(visual.Archetype);
                builder.Append(':');
                builder.Append(definition.PrewarmCapacity);
                builder.Append(':');
                builder.Append(
                    definition.PhysicalRadiusMeters.ToString(
                        "R",
                        CultureInfo.InvariantCulture));
                builder.Append(':');
                builder.Append(prefabGuid);
                builder.Append(':');
                builder.Append(surfaceGuid);
                builder.Append(':');
                builder.Append(trailGuid);
            }

            return builder.ToString();
        }

        private static ProjectileVisualSpec FindVisualSpec(
            ProjectileArchetype archetype)
        {
            for (int i = 0; i < VisualSpecs.Length; i++)
            {
                if (VisualSpecs[i].Archetype == archetype)
                {
                    return VisualSpecs[i];
                }
            }

            throw new InvalidOperationException(
                "No Stage 16 visual spec exists for " + archetype);
        }

        private static T RequireSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T[] components = GetSceneComponents<T>(scene);
            Require(
                components.Length == 1,
                "Scene must contain exactly one " + typeof(T).Name + '.');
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
                    .GetComponentsInChildren<T>(includeInactive: true).Length;
            }

            var results = new T[count];
            int destination = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] found = roots[rootIndex]
                    .GetComponentsInChildren<T>(includeInactive: true);
                for (int componentIndex = 0;
                     componentIndex < found.Length;
                     componentIndex++)
                {
                    results[destination++] = found[componentIndex];
                }
            }

            return results;
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new MissingFieldException(
                    serialized.targetObject.GetType().Name,
                    propertyName);
            }

            return property;
        }

        private static SerializedProperty RequireRelative(
            SerializedProperty parent,
            string propertyName)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property == null)
            {
                throw new MissingFieldException("ProjectileDefinition", propertyName);
            }

            return property;
        }

        private static void SetEnum(
            SerializedProperty parent,
            string propertyName,
            int value)
        {
            RequireRelative(parent, propertyName).enumValueIndex = value;
        }

        private static void SetInteger(
            SerializedProperty parent,
            string propertyName,
            int value)
        {
            RequireRelative(parent, propertyName).intValue = value;
        }

        private static void SetFloat(
            SerializedProperty parent,
            string propertyName,
            float value)
        {
            RequireRelative(parent, propertyName).floatValue = value;
        }

        private static void SetObjectReference(
            SerializedProperty parent,
            string propertyName,
            UnityEngine.Object value)
        {
            RequireRelative(parent, propertyName).objectReferenceValue = value;
        }

        private static void RequireFloat(
            SerializedProperty parent,
            string propertyName,
            float expected)
        {
            Require(
                Mathf.Approximately(
                    RequireRelative(parent, propertyName).floatValue,
                    expected),
                "Projectile SI value drifted: " + propertyName);
        }

        private static string GetAssetName(string assetPath)
        {
            int slash = assetPath.LastIndexOf('/');
            int extension = assetPath.LastIndexOf('.');
            Require(
                slash >= 0 && extension > slash,
                "Asset path has no valid name: " + assetPath);
            return assetPath.Substring(slash + 1, extension - slash - 1);
        }

        private static void RestoreSceneSetup(SceneSetup[] setup)
        {
            if (setup != null && setup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private readonly struct ProjectileVisualSpec
        {
            public ProjectileVisualSpec(
                ProjectileArchetype archetype,
                string prefabName,
                string prefabPath,
                string surfaceMaterialPath,
                string trailMaterialPath,
                string builtinMeshName,
                Vector3 visualLocalScale,
                Quaternion visualLocalRotation,
                Color surfaceColor,
                Color trailColor,
                float trailStartWidthMeters,
                float trailEndWidthMeters,
                float trailTimeSeconds,
                float trailMinimumVertexDistanceMeters)
            {
                Archetype = archetype;
                PrefabName = prefabName;
                PrefabPath = prefabPath;
                SurfaceMaterialPath = surfaceMaterialPath;
                TrailMaterialPath = trailMaterialPath;
                BuiltinMeshName = builtinMeshName;
                VisualLocalScale = visualLocalScale;
                VisualLocalRotation = visualLocalRotation;
                SurfaceColor = surfaceColor;
                TrailColor = trailColor;
                TrailStartWidthMeters = trailStartWidthMeters;
                TrailEndWidthMeters = trailEndWidthMeters;
                TrailTimeSeconds = trailTimeSeconds;
                TrailMinimumVertexDistanceMeters =
                    trailMinimumVertexDistanceMeters;
            }

            public ProjectileArchetype Archetype { get; }
            public string PrefabName { get; }
            public string PrefabPath { get; }
            public string SurfaceMaterialPath { get; }
            public string TrailMaterialPath { get; }
            public string BuiltinMeshName { get; }
            public Vector3 VisualLocalScale { get; }
            public Quaternion VisualLocalRotation { get; }
            public Color SurfaceColor { get; }
            public Color TrailColor { get; }
            public float TrailStartWidthMeters { get; }
            public float TrailEndWidthMeters { get; }
            public float TrailTimeSeconds { get; }
            public float TrailMinimumVertexDistanceMeters { get; }
        }

        private readonly struct ProjectileDefinitionSpec
        {
            public ProjectileDefinitionSpec(
                ProjectileArchetype archetype,
                int prewarmCapacity,
                float physicalRadiusMeters,
                float massKilograms,
                float gravityScale,
                float linearDragPerSecond,
                float maximumLifetimeSeconds,
                float maximumRangeMeters,
                float requestedImpactRadiusMeters,
                ImpactKind impactKind)
            {
                Archetype = archetype;
                PrewarmCapacity = prewarmCapacity;
                PhysicalRadiusMeters = physicalRadiusMeters;
                MassKilograms = massKilograms;
                GravityScale = gravityScale;
                LinearDragPerSecond = linearDragPerSecond;
                MaximumLifetimeSeconds = maximumLifetimeSeconds;
                MaximumRangeMeters = maximumRangeMeters;
                RequestedImpactRadiusMeters = requestedImpactRadiusMeters;
                ImpactKind = impactKind;
            }

            public ProjectileArchetype Archetype { get; }
            public int PrewarmCapacity { get; }
            public float PhysicalRadiusMeters { get; }
            public float MassKilograms { get; }
            public float GravityScale { get; }
            public float LinearDragPerSecond { get; }
            public float MaximumLifetimeSeconds { get; }
            public float MaximumRangeMeters { get; }
            public float RequestedImpactRadiusMeters { get; }
            public ImpactKind ImpactKind { get; }
        }
    }
}
