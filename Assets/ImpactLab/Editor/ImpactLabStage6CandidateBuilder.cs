using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Creates first-party, idempotent Stage 6 candidate assets from the exact audited subset.
    /// Vendor FBX files are made readable only while their geometry is copied, then restored.
    /// </summary>
    public static class ImpactLabStage6CandidateBuilder
    {
        private const string MenuPath = "Tools/Impact Lab/Stage 6/Build Candidate Assets";
        private const string DerivedTargetRoot = "Assets/ImpactLab/Art/FirstParty/Derived/Targets";
        private const string DerivedWeaponRoot = "Assets/ImpactLab/Art/FirstParty/Derived/Weapons";
        private const string MaterialRoot = "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates";
        private const string TargetPrefabRoot = "Assets/ImpactLab/Prefabs/Targets";
        private const string WeaponPrefabRoot = "Assets/ImpactLab/Prefabs/Weapons";
        private const string ValidationReportPath = "work/stage6/reports/candidate_validation.json";
        private const string TargetPreviewPath = "work/stage6/reports/stage6_targets.png";
        private const string WeaponPreviewPath = "work/stage6/reports/stage6_weapons.png";

        private const string GateModel =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Models/large_castle_door_2k.fbx";
        private const string BoulderModel =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Models/boulder_01_2k.fbx";
        private const string ShutterModel =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Models/rollershutter_door_2k.fbx";
        private const string BarrierModel =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Models/concrete_road_barrier_2k.fbx";
        private const string SoftTargetModel =
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/ToonShooterGameKit/Source/Models/SackTrench.fbx";

        private const string PistolModel =
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Pistol_1.fbx";
        private const string ShotgunModel =
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Shotgun_1.fbx";
        private const string SniperModel =
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/SniperRifle_1.fbx";
        private const string LauncherDonorModel =
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Shotgun_ShortStock.fbx";

        private static readonly string[] TargetPrefabPaths =
        {
            TargetPrefabRoot + "/TGT_WoodenGate_Candidate.prefab",
            TargetPrefabRoot + "/TGT_BasaltBoulder_Candidate.prefab",
            TargetPrefabRoot + "/TGT_CorrugatedSteelDoor_Candidate.prefab",
            TargetPrefabRoot + "/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            TargetPrefabRoot + "/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly string[] WeaponPrefabPaths =
        {
            WeaponPrefabRoot + "/WPN_Pistol_Candidate.prefab",
            WeaponPrefabRoot + "/WPN_PumpShotgun_Candidate.prefab",
            WeaponPrefabRoot + "/WPN_BoltActionSniper_Candidate.prefab",
            WeaponPrefabRoot + "/WPN_GrenadeLauncher_DonorCandidate.prefab"
        };

        [MenuItem(MenuPath)]
        public static void BuildCandidateAssetsMenu()
        {
            BuildCandidateAssetsBatch();
        }

        public static void BuildCandidateAssetsBatch()
        {
            ImpactLabStage6AssetSetup.RunImportBaseline();
            EnsureOutputFolders();

            MaterialCatalog materials = CreateMaterials();
            BuildTargetAssets(materials);
            BuildWeaponAssets(materials);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            RenderPreview(TargetPrefabPaths, TargetPreviewPath, true);
            RenderPreview(WeaponPrefabPaths, WeaponPreviewPath, false);
            WriteValidationReport();
            ValidateFinalState();

            Debug.Log("[ImpactLab][Stage6] CANDIDATE_BUILD=PASS");
        }

        private static void EnsureOutputFolders()
        {
            EnsureAssetFolder(DerivedTargetRoot);
            EnsureAssetFolder(DerivedWeaponRoot);
            EnsureAssetFolder(MaterialRoot);
            EnsureAssetFolder(TargetPrefabRoot);
            EnsureAssetFolder(WeaponPrefabRoot);
            ImpactLabPathGuard.EnsureParentDirectory(ValidationReportPath);
            ImpactLabPathGuard.EnsureParentDirectory(TargetPreviewPath);
            ImpactLabPathGuard.EnsureParentDirectory(WeaponPreviewPath);
        }

        private static MaterialCatalog CreateMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || !shader.isSupported)
            {
                throw new InvalidOperationException("The URP/Lit shader is unavailable or unsupported.");
            }

            var catalog = new MaterialCatalog
            {
                wood = CreateTexturedMaterial(
                    "MAT_TGT_Wood",
                    shader,
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Textures/large_castle_door_diff_2k.jpg",
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Textures/large_castle_door_nor_gl_2k.jpg",
                    new Color(0.54f, 0.31f, 0.13f),
                    0f,
                    0.28f),
                basalt = CreateTexturedMaterial(
                    "MAT_TGT_Basalt",
                    shader,
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Textures/boulder_01_diff_2k.jpg",
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Textures/boulder_01_nor_gl_2k.jpg",
                    Color.white,
                    0f,
                    0.24f),
                steel = CreateTexturedMaterial(
                    "MAT_TGT_CorrugatedSteel",
                    shader,
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Textures/rollershutter_door_diff_2k.jpg",
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Textures/rollershutter_door_nor_gl_2k.jpg",
                    new Color(0.74f, 0.77f, 0.79f),
                    0.68f,
                    0.48f),
                concrete = CreateTexturedMaterial(
                    "MAT_TGT_Concrete",
                    shader,
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Textures/concrete_road_barrier_diff_2k.jpg",
                    "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Textures/concrete_road_barrier_nor_gl_2k.jpg",
                    Color.white,
                    0f,
                    0.18f),
                soft = CreateSolidMaterial(
                    "MAT_TGT_Sandbag",
                    shader,
                    new Color(0.42f, 0.34f, 0.20f),
                    0f,
                    0.20f),
                gunmetal = CreateSolidMaterial(
                    "MAT_WPN_Gunmetal",
                    shader,
                    new Color(0.14f, 0.16f, 0.18f),
                    0.68f,
                    0.48f),
                darkPolymer = CreateSolidMaterial(
                    "MAT_WPN_DarkPolymer",
                    shader,
                    new Color(0.075f, 0.085f, 0.090f),
                    0.05f,
                    0.30f),
                warmPolymer = CreateSolidMaterial(
                    "MAT_WPN_WarmPolymer",
                    shader,
                    new Color(0.20f, 0.13f, 0.075f),
                    0f,
                    0.24f),
                accent = CreateSolidMaterial(
                    "MAT_WPN_SafetyAccent",
                    shader,
                    new Color(0.93f, 0.52f, 0.04f),
                    0.18f,
                    0.36f)
            };

            return catalog;
        }

        private static Material CreateTexturedMaterial(
            string name,
            Shader shader,
            string baseTexturePath,
            string normalTexturePath,
            Color tint,
            float metallic,
            float smoothness)
        {
            Texture2D baseTexture = RequireAsset<Texture2D>(baseTexturePath);
            Texture2D normalTexture = RequireAsset<Texture2D>(normalTexturePath);
            Material material = GetOrCreateMaterial(name, shader);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", baseTexture);
            material.SetTexture("_BumpMap", normalTexture);
            material.SetFloat("_BumpScale", 0.72f);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateSolidMaterial(
            string name,
            Shader shader,
            Color color,
            float metallic,
            float smoothness)
        {
            Material material = GetOrCreateMaterial(name, shader);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_BumpMap", null);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GetOrCreateMaterial(string name, Shader shader)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
                material.name = name;
            }

            return material;
        }

        private static void BuildTargetAssets(MaterialCatalog materials)
        {
            MeshAsset[] gateMeshes = BuildNormalizedMeshes(
                GateModel,
                new Vector3(2.40f, 2.10f, 0.18f),
                new[]
                {
                    new MeshRequest("large_castle_door_frame", "SM_TGT_WoodenGate_Frame", false),
                    new MeshRequest("large_castle_door_left", "SM_TGT_WoodenGate_LeftLeaf_Donor", true),
                    new MeshRequest("large_castle_door_right", "SM_TGT_WoodenGate_RightLeaf_Donor", true)
                },
                DerivedTargetRoot + "/WoodenGate");

            MeshAsset[] boulderMeshes = BuildNormalizedMeshes(
                BoulderModel,
                new Vector3(1.45f, 1.15f, 1.20f),
                new[] { new MeshRequest("boulder_01_LOD3", "SM_TGT_BasaltBoulder_LOD3_Donor", true) },
                DerivedTargetRoot + "/BasaltBoulder");

            MeshAsset[] shutterMeshes = BuildNormalizedMeshes(
                ShutterModel,
                new Vector3(1.30f, 2.30f, 0.18f),
                new[] { new MeshRequest("rollershutter_door", "SM_TGT_CorrugatedDoor_SourceReference", false) },
                DerivedTargetRoot + "/CorrugatedSteelDoor");

            MeshAsset[] barrierMeshes = BuildNormalizedMeshes(
                BarrierModel,
                new Vector3(3.05f, 0.81f, 0.61f),
                new[] { new MeshRequest("concrete_road_barrier_LOD1", "SM_TGT_ConcreteBarrier_LOD1_Donor", false) },
                DerivedTargetRoot + "/ConcreteJerseyBarrier");

            MeshAsset[] softMeshes = BuildNormalizedMeshes(
                SoftTargetModel,
                new Vector3(1.50f, 0.90f, 0.55f),
                new[] { new MeshRequest("SackTrench", "SM_TGT_SandbagWall_SourceReference", false) },
                DerivedTargetRoot + "/SoftTarget");

            BuildWoodenGatePrefab(gateMeshes, materials.wood);
            BuildSingleTargetPrefab(
                "TGT_BasaltBoulder_Candidate",
                TargetPrefabPaths[1],
                null,
                boulderMeshes,
                materials.basalt,
                ProxyKind.Boulder);
            BuildSingleTargetPrefab(
                "TGT_CorrugatedSteelDoor_Candidate",
                TargetPrefabPaths[2],
                shutterMeshes,
                null,
                materials.steel,
                ProxyKind.SteelDoor);
            BuildSingleTargetPrefab(
                "TGT_ConcreteJerseyBarrier_Candidate",
                TargetPrefabPaths[3],
                barrierMeshes,
                null,
                materials.concrete,
                ProxyKind.ConcreteBarrier);
            BuildSingleTargetPrefab(
                "TGT_SoftTarget_Candidate",
                TargetPrefabPaths[4],
                softMeshes,
                null,
                materials.soft,
                ProxyKind.Sandbags);
        }

        private static void BuildWeaponAssets(MaterialCatalog materials)
        {
            Mesh pistol = BuildWeaponMesh(
                PistolModel,
                "Pistol_1",
                "SM_WPN_Pistol",
                0.205f,
                DerivedWeaponRoot + "/Pistol");
            Mesh shotgun = BuildWeaponMesh(
                ShotgunModel,
                "Shotgun_1",
                "SM_WPN_PumpShotgun",
                1.05f,
                DerivedWeaponRoot + "/PumpShotgun");
            Mesh sniper = BuildWeaponMesh(
                SniperModel,
                "SniperRifle_1",
                "SM_WPN_BoltActionSniper",
                1.20f,
                DerivedWeaponRoot + "/BoltActionSniper");
            Mesh launcherDonor = BuildWeaponMesh(
                LauncherDonorModel,
                "Shotgun_ShortStock",
                "SM_WPN_GrenadeLauncher_CC0Donor",
                0.78f,
                DerivedWeaponRoot + "/GrenadeLauncherKitbash");

            EnsureAssetFolder(DerivedWeaponRoot + "/GrenadeLauncherKitbash");
            Mesh launcherBarrel = UpdateMeshAsset(
                CreateTubeMesh("SM_WPN_GL_FirstPartyBarrel", 0.055f, 0.0375f, 0.12f, 0.78f, 24),
                DerivedWeaponRoot + "/GrenadeLauncherKitbash/SM_WPN_GL_FirstPartyBarrel.asset",
                false);
            Mesh launcherBreech = UpdateMeshAsset(
                CreateBoxMesh(
                    "SM_WPN_GL_FirstPartyBreech",
                    new Vector3(0f, 0.055f, 0.13f),
                    new Vector3(0.14f, 0.18f, 0.25f)),
                DerivedWeaponRoot + "/GrenadeLauncherKitbash/SM_WPN_GL_FirstPartyBreech.asset",
                false);

            BuildWeaponPrefab(
                "WPN_Pistol_Candidate",
                WeaponPrefabPaths[0],
                new[] { pistol },
                new[] { FillMaterials(pistol.subMeshCount, materials.gunmetal, materials.darkPolymer) },
                new Vector3(0f, 0.065f, 0.167f),
                new Vector3(0f, 0.115f, 0.015f),
                new Vector3(0.035f, 0.060f, 0.015f));
            BuildWeaponPrefab(
                "WPN_PumpShotgun_Candidate",
                WeaponPrefabPaths[1],
                new[] { shotgun },
                new[] { FillMaterials(shotgun.subMeshCount, materials.gunmetal, materials.warmPolymer) },
                new Vector3(0f, 0.042f, 0.765f),
                new Vector3(0f, 0.110f, 0.020f),
                new Vector3(0.048f, 0.065f, 0.085f));
            BuildWeaponPrefab(
                "WPN_BoltActionSniper_Candidate",
                WeaponPrefabPaths[2],
                new[] { sniper },
                new[] { FillMaterials(sniper.subMeshCount, materials.gunmetal, materials.darkPolymer) },
                new Vector3(0f, 0.044f, 0.864f),
                new Vector3(0f, 0.165f, 0.090f),
                new Vector3(0.055f, 0.075f, 0.095f));
            BuildWeaponPrefab(
                "WPN_GrenadeLauncher_DonorCandidate",
                WeaponPrefabPaths[3],
                new[] { launcherDonor, launcherBarrel, launcherBreech },
                new[]
                {
                    FillMaterials(launcherDonor.subMeshCount, materials.darkPolymer, materials.gunmetal),
                    new[] { materials.gunmetal },
                    new[] { materials.accent }
                },
                new Vector3(0f, 0.055f, 0.78f),
                new Vector3(0f, 0.155f, 0.20f),
                new Vector3(0.075f, 0.075f, 0.13f));
        }

        private static MeshAsset[] BuildNormalizedMeshes(
            string modelPath,
            Vector3 desiredSize,
            MeshRequest[] requests,
            string outputFolder)
        {
            EnsureAssetFolder(outputFolder);
            var importer = RequireImporter<ModelImporter>(modelPath);
            bool originalReadable = importer.isReadable;
            var temporaryMeshes = new List<Mesh>();
            try
            {
                if (!originalReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }

                GameObject source = RequireAsset<GameObject>(modelPath);
                GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (instance == null)
                {
                    throw new InvalidOperationException("Could not instantiate source model: " + modelPath);
                }

                instance.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(true);
                    for (int requestIndex = 0; requestIndex < requests.Length; requestIndex++)
                    {
                        MeshFilter filter = FindFilter(filters, requests[requestIndex].sourceMeshName);
                        Mesh mesh = CloneAndTransformMesh(
                            filter.sharedMesh,
                            filter.transform.localToWorldMatrix,
                            requests[requestIndex].outputMeshName);
                        temporaryMeshes.Add(mesh);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                NormalizeMeshesToBottomCenter(temporaryMeshes, desiredSize);
                var results = new MeshAsset[requests.Length];
                for (int i = 0; i < requests.Length; i++)
                {
                    string assetPath = outputFolder + "/" + requests[i].outputMeshName + ".asset";
                    Mesh saved = UpdateMeshAsset(temporaryMeshes[i], assetPath, requests[i].keepReadable);
                    temporaryMeshes[i] = null;
                    results[i] = new MeshAsset(saved, requests[i].outputMeshName);
                }

                return results;
            }
            finally
            {
                for (int i = 0; i < temporaryMeshes.Count; i++)
                {
                    if (temporaryMeshes[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(temporaryMeshes[i]);
                    }
                }

                importer = RequireImporter<ModelImporter>(modelPath);
                if (importer.isReadable != originalReadable)
                {
                    importer.isReadable = originalReadable;
                    importer.SaveAndReimport();
                }
            }
        }

        private static Mesh BuildWeaponMesh(
            string modelPath,
            string sourceMeshName,
            string outputMeshName,
            float desiredLength,
            string outputFolder)
        {
            EnsureAssetFolder(outputFolder);
            var importer = RequireImporter<ModelImporter>(modelPath);
            bool originalReadable = importer.isReadable;
            Mesh temporary = null;
            try
            {
                if (!originalReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }

                GameObject source = RequireAsset<GameObject>(modelPath);
                GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (instance == null)
                {
                    throw new InvalidOperationException("Could not instantiate weapon source: " + modelPath);
                }

                instance.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    MeshFilter filter = FindFilter(
                        instance.GetComponentsInChildren<MeshFilter>(true),
                        sourceMeshName);
                    temporary = CloneAndTransformMesh(
                        filter.sharedMesh,
                        filter.transform.localToWorldMatrix,
                        outputMeshName);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                Bounds sourceBounds = temporary.bounds;
                if (sourceBounds.size.x <= 0.000001f)
                {
                    throw new InvalidOperationException("Weapon source has no measurable +X length: " + modelPath);
                }

                float scale = desiredLength / sourceBounds.size.x;
                Matrix4x4 axisAndScale = Matrix4x4.TRS(
                    Vector3.zero,
                    Quaternion.Euler(0f, -90f, 0f),
                    Vector3.one * scale);
                TransformMeshInPlace(temporary, axisAndScale);
                AssertWeaponForwardBounds(temporary, desiredLength, outputMeshName);

                Mesh result = UpdateMeshAsset(
                    temporary,
                    outputFolder + "/" + outputMeshName + ".asset",
                    false);
                temporary = null;
                return result;
            }
            finally
            {
                if (temporary != null)
                {
                    UnityEngine.Object.DestroyImmediate(temporary);
                }

                importer = RequireImporter<ModelImporter>(modelPath);
                if (importer.isReadable != originalReadable)
                {
                    importer.isReadable = originalReadable;
                    importer.SaveAndReimport();
                }
            }
        }

        private static void AssertWeaponForwardBounds(Mesh mesh, float desiredLength, string name)
        {
            Bounds bounds = mesh.bounds;
            if (Mathf.Abs(bounds.size.z - desiredLength) > 0.002f ||
                bounds.size.z <= bounds.size.x ||
                bounds.size.z <= bounds.size.y)
            {
                throw new InvalidOperationException(
                    name + " did not bake to the expected +Z length. Bounds: " + bounds.size);
            }
        }

        private static Mesh CloneAndTransformMesh(Mesh source, Matrix4x4 matrix, string outputName)
        {
            if (source == null || !source.isReadable)
            {
                throw new InvalidOperationException("Readable source mesh was required for derivative creation.");
            }

            Mesh mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = outputName;
            TransformMeshInPlace(mesh, matrix);
            return mesh;
        }

        private static void TransformMeshInPlace(Mesh mesh, Matrix4x4 matrix)
        {
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            }

            mesh.vertices = vertices;

            Vector3[] normals = mesh.normals;
            if (normals != null && normals.Length == vertices.Length)
            {
                Matrix4x4 normalMatrix = matrix.inverse.transpose;
                for (int i = 0; i < normals.Length; i++)
                {
                    normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                }

                mesh.normals = normals;
            }

            Vector4[] tangents = mesh.tangents;
            if (tangents != null && tangents.Length == vertices.Length)
            {
                for (int i = 0; i < tangents.Length; i++)
                {
                    Vector3 tangent = matrix.MultiplyVector(
                        new Vector3(tangents[i].x, tangents[i].y, tangents[i].z)).normalized;
                    tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
                }

                mesh.tangents = tangents;
            }

            mesh.RecalculateBounds();
        }

        private static void NormalizeMeshesToBottomCenter(List<Mesh> meshes, Vector3 desiredSize)
        {
            if (meshes.Count == 0)
            {
                throw new InvalidOperationException("At least one mesh is required for normalization.");
            }

            Bounds combined = meshes[0].bounds;
            for (int i = 1; i < meshes.Count; i++)
            {
                combined.Encapsulate(meshes[i].bounds);
            }

            if (combined.size.x <= 0.000001f || combined.size.y <= 0.000001f || combined.size.z <= 0.000001f)
            {
                throw new InvalidOperationException("Source bounds are degenerate: " + combined.size);
            }

            Vector3 scale = new Vector3(
                desiredSize.x / combined.size.x,
                desiredSize.y / combined.size.y,
                desiredSize.z / combined.size.z);
            Vector3 sourceCenter = combined.center;
            float sourceBottom = combined.min.y;
            Matrix4x4 normalization = Matrix4x4.TRS(
                new Vector3(-sourceCenter.x * scale.x, -sourceBottom * scale.y, -sourceCenter.z * scale.z),
                Quaternion.identity,
                scale);

            for (int i = 0; i < meshes.Count; i++)
            {
                TransformMeshInPlace(meshes[i], normalization);
            }
        }

        private static Mesh UpdateMeshAsset(Mesh source, string assetPath, bool keepReadable)
        {
            EnsureAssetFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(source, assetPath);
                existing = source;
            }
            else
            {
                EditorUtility.CopySerialized(source, existing);
                existing.name = source.name;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(source);
            }

            AssetDatabase.SaveAssets();
            if (!keepReadable && existing.isReadable)
            {
                existing.UploadMeshData(true);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
            }

            return existing;
        }

        private static void BuildWoodenGatePrefab(MeshAsset[] meshes, Material material)
        {
            GameObject root = CreateTargetRoot("TGT_WoodenGate_Candidate", out GameObject rigid,
                out GameObject deformable, out GameObject proxy);
            try
            {
                AddMeshVisual(rigid.transform, meshes[0].displayName, meshes[0].mesh, new[] { material });
                AddMeshVisual(deformable.transform, meshes[1].displayName, meshes[1].mesh, new[] { material });
                AddMeshVisual(deformable.transform, meshes[2].displayName, meshes[2].mesh, new[] { material });

                AddBoxProxy(proxy.transform, "Proxy_LeftLeaf", new Vector3(-0.58f, 1.02f, 0f),
                    new Vector3(1.08f, 1.88f, 0.10f));
                AddBoxProxy(proxy.transform, "Proxy_RightLeaf", new Vector3(0.58f, 1.02f, 0f),
                    new Vector3(1.08f, 1.88f, 0.10f));
                AddBoxProxy(proxy.transform, "Proxy_LeftPost", new Vector3(-1.15f, 1.05f, 0f),
                    new Vector3(0.10f, 2.10f, 0.18f));
                AddBoxProxy(proxy.transform, "Proxy_RightPost", new Vector3(1.15f, 1.05f, 0f),
                    new Vector3(0.10f, 2.10f, 0.18f));
                AddBoxProxy(proxy.transform, "Proxy_Top", new Vector3(0f, 2.05f, 0f),
                    new Vector3(2.40f, 0.10f, 0.18f));
                SavePrefab(root, TargetPrefabPaths[0]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildSingleTargetPrefab(
            string rootName,
            string prefabPath,
            MeshAsset[] rigidMeshes,
            MeshAsset[] deformableMeshes,
            Material material,
            ProxyKind proxyKind)
        {
            GameObject root = CreateTargetRoot(rootName, out GameObject rigid, out GameObject deformable,
                out GameObject proxy);
            try
            {
                AddMeshAssets(rigid.transform, rigidMeshes, material);
                AddMeshAssets(deformable.transform, deformableMeshes, material);
                AddTargetProxies(proxy.transform, proxyKind);
                SavePrefab(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddMeshAssets(Transform parent, MeshAsset[] meshes, Material material)
        {
            if (meshes == null)
            {
                return;
            }

            for (int i = 0; i < meshes.Length; i++)
            {
                AddMeshVisual(parent, meshes[i].displayName, meshes[i].mesh, new[] { material });
            }
        }

        private static GameObject CreateTargetRoot(
            string name,
            out GameObject rigid,
            out GameObject deformable,
            out GameObject proxy)
        {
            GameObject root = NewIdentityObject(name, null);
            rigid = NewIdentityObject("RigidVisual", root.transform);
            deformable = NewIdentityObject("DeformableCandidate", root.transform);
            proxy = NewIdentityObject("CollisionProxy", root.transform);
            ApplyNotStaticRecursively(root);
            return root;
        }

        private static void AddTargetProxies(Transform parent, ProxyKind kind)
        {
            switch (kind)
            {
                case ProxyKind.Boulder:
                    GameObject boulder = NewIdentityObject("Proxy_Boulder", parent);
                    var capsule = boulder.AddComponent<CapsuleCollider>();
                    capsule.center = new Vector3(0f, 0.575f, 0f);
                    capsule.direction = 1;
                    capsule.height = 1.15f;
                    capsule.radius = 0.56f;
                    break;
                case ProxyKind.SteelDoor:
                    AddBoxProxy(parent, "Proxy_Panel", new Vector3(0f, 1.15f, 0f),
                        new Vector3(1.12f, 2.08f, 0.07f));
                    AddBoxProxy(parent, "Proxy_LeftFrame", new Vector3(-0.62f, 1.15f, 0f),
                        new Vector3(0.06f, 2.30f, 0.18f));
                    AddBoxProxy(parent, "Proxy_RightFrame", new Vector3(0.62f, 1.15f, 0f),
                        new Vector3(0.06f, 2.30f, 0.18f));
                    break;
                case ProxyKind.ConcreteBarrier:
                    AddBoxProxy(parent, "Proxy_Base", new Vector3(0f, 0.18f, 0f),
                        new Vector3(3.05f, 0.36f, 0.61f));
                    AddBoxProxy(parent, "Proxy_Upper", new Vector3(0f, 0.54f, 0f),
                        new Vector3(2.98f, 0.54f, 0.34f));
                    break;
                case ProxyKind.Sandbags:
                    AddBoxProxy(parent, "Proxy_Lower", new Vector3(0f, 0.25f, 0f),
                        new Vector3(1.50f, 0.50f, 0.55f));
                    AddBoxProxy(parent, "Proxy_Upper", new Vector3(0f, 0.68f, 0f),
                        new Vector3(1.25f, 0.38f, 0.48f));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static void AddBoxProxy(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject child = NewIdentityObject(name, parent);
            var collider = child.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        private static void BuildWeaponPrefab(
            string rootName,
            string prefabPath,
            Mesh[] meshes,
            Material[][] materials,
            Vector3 muzzlePosition,
            Vector3 aimPosition,
            Vector3 shellEjectPosition)
        {
            GameObject root = NewIdentityObject(rootName, null);
            try
            {
                GameObject viewModelRoot = NewIdentityObject("ViewModelRoot", root.transform);
                GameObject visual = NewIdentityObject("Visual", viewModelRoot.transform);
                for (int i = 0; i < meshes.Length; i++)
                {
                    AddMeshVisual(visual.transform, meshes[i].name, meshes[i], materials[i]);
                }

                AddAnchor(viewModelRoot.transform, "Muzzle", muzzlePosition, Quaternion.identity);
                AddAnchor(viewModelRoot.transform, "AimReference", aimPosition, Quaternion.identity);
                AddAnchor(
                    viewModelRoot.transform,
                    "ShellEject",
                    shellEjectPosition,
                    Quaternion.Euler(0f, 90f, 0f));
                ApplyNotStaticRecursively(root);
                SavePrefab(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddAnchor(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            GameObject anchor = NewIdentityObject(name, parent);
            anchor.transform.localPosition = position;
            anchor.transform.localRotation = rotation;
        }

        private static Material[] FillMaterials(int count, Material primary, Material secondary)
        {
            var materials = new Material[count];
            for (int i = 0; i < count; i++)
            {
                materials[i] = i == 0 || i % 3 == 0 ? primary : secondary;
            }

            return materials;
        }

        private static void AddMeshVisual(Transform parent, string name, Mesh mesh, Material[] materials)
        {
            GameObject visual = NewIdentityObject(name, parent);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private static void SavePrefab(GameObject root, string prefabPath)
        {
            ApplyNotStaticRecursively(root);
            bool success;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out success);
            if (!success)
            {
                throw new InvalidOperationException("Could not save prefab: " + prefabPath);
            }
        }

        private static GameObject NewIdentityObject(string name, Transform parent)
        {
            var gameObject = new GameObject(name);
            if (parent != null)
            {
                gameObject.transform.SetParent(parent, false);
            }

            gameObject.transform.localPosition = Vector3.zero;
            gameObject.transform.localRotation = Quaternion.identity;
            gameObject.transform.localScale = Vector3.one;
            GameObjectUtility.SetStaticEditorFlags(gameObject, 0);
            return gameObject;
        }

        private static void ApplyNotStaticRecursively(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                GameObjectUtility.SetStaticEditorFlags(transforms[i].gameObject, 0);
            }
        }

        private static MeshFilter FindFilter(MeshFilter[] filters, string meshName)
        {
            MeshFilter result = null;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null &&
                    string.Equals(filters[i].sharedMesh.name, meshName, StringComparison.Ordinal))
                {
                    if (result != null)
                    {
                        throw new InvalidOperationException("More than one MeshFilter uses mesh: " + meshName);
                    }

                    result = filters[i];
                }
            }

            if (result == null)
            {
                throw new InvalidOperationException("Source MeshFilter was not found: " + meshName);
            }

            return result;
        }

        private static Mesh CreateTubeMesh(
            string name,
            float outerRadius,
            float innerRadius,
            float startZ,
            float endZ,
            int segments)
        {
            var vertices = new Vector3[segments * 4];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 24];
            for (int segment = 0; segment < segments; segment++)
            {
                float angle = segment * Mathf.PI * 2f / segments;
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                int vertex = segment * 4;
                vertices[vertex] = new Vector3(x * outerRadius, y * outerRadius + 0.055f, startZ);
                vertices[vertex + 1] = new Vector3(x * outerRadius, y * outerRadius + 0.055f, endZ);
                vertices[vertex + 2] = new Vector3(x * innerRadius, y * innerRadius + 0.055f, startZ);
                vertices[vertex + 3] = new Vector3(x * innerRadius, y * innerRadius + 0.055f, endZ);
                float u = (float)segment / segments;
                uvs[vertex] = new Vector2(u, 0f);
                uvs[vertex + 1] = new Vector2(u, 1f);
                uvs[vertex + 2] = new Vector2(u, 0f);
                uvs[vertex + 3] = new Vector2(u, 1f);

                int next = ((segment + 1) % segments) * 4;
                int triangle = segment * 24;
                WriteQuad(triangles, triangle, vertex, next, next + 1, vertex + 1, false);
                WriteQuad(triangles, triangle + 6, vertex + 2, vertex + 3, next + 3, next + 2, false);
                WriteQuad(triangles, triangle + 12, vertex, vertex + 2, next + 2, next, false);
                WriteQuad(triangles, triangle + 18, vertex + 1, next + 1, next + 3, vertex + 3, false);
            }

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateBoxMesh(string name, Vector3 center, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            Vector3 min = center - half;
            Vector3 max = center + half;
            var vertices = new[]
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, max.y, min.z), new Vector3(min.x, max.y, min.z),
                new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z),
                new Vector3(min.x, min.y, max.z), new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z),
                new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, min.y, min.z), new Vector3(min.x, min.y, min.z)
            };
            var triangles = new int[36];
            for (int face = 0; face < 6; face++)
            {
                int vertex = face * 4;
                WriteQuad(triangles, face * 6, vertex, vertex + 1, vertex + 2, vertex + 3, false);
            }

            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void WriteQuad(
            int[] output,
            int offset,
            int a,
            int b,
            int c,
            int d,
            bool reverse)
        {
            if (!reverse)
            {
                output[offset] = a;
                output[offset + 1] = b;
                output[offset + 2] = c;
                output[offset + 3] = a;
                output[offset + 4] = c;
                output[offset + 5] = d;
            }
            else
            {
                output[offset] = a;
                output[offset + 1] = c;
                output[offset + 2] = b;
                output[offset + 3] = a;
                output[offset + 4] = d;
                output[offset + 5] = c;
            }
        }

        private static void RenderPreview(string[] prefabPaths, string outputPath, bool targets)
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var createdObjects = new List<GameObject>();
            RenderTexture renderTexture = null;
            Texture2D readback = null;
            try
            {
                for (int i = 0; i < prefabPaths.Length; i++)
                {
                    GameObject prefab = RequireAsset<GameObject>(prefabPaths[i]);
                    GameObject instance = PrefabUtility.InstantiatePrefab(prefab, previewScene) as GameObject;
                    if (instance == null)
                    {
                        throw new InvalidOperationException("Could not instantiate preview prefab: " + prefabPaths[i]);
                    }

                    if (targets)
                    {
                        float[] positions = { -5.2f, -3.0f, -0.9f, 1.35f, 4.35f };
                        instance.transform.position = new Vector3(positions[i], 0f, 0f);
                    }
                    else
                    {
                        instance.transform.position = new Vector3(0f, 3.45f - i * 1.0f, 0f);
                    }

                    createdObjects.Add(instance);
                }

                GameObject keyLightObject = new GameObject("Stage6Preview_KeyLight");
                SceneManager.MoveGameObjectToScene(keyLightObject, previewScene);
                Light keyLight = keyLightObject.AddComponent<Light>();
                keyLight.type = LightType.Directional;
                keyLight.intensity = 2.8f;
                keyLight.color = new Color(1f, 0.78f, 0.56f);
                keyLightObject.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
                createdObjects.Add(keyLightObject);

                GameObject fillLightObject = new GameObject("Stage6Preview_FillLight");
                SceneManager.MoveGameObjectToScene(fillLightObject, previewScene);
                Light fillLight = fillLightObject.AddComponent<Light>();
                fillLight.type = LightType.Directional;
                fillLight.intensity = 2.0f;
                fillLight.color = new Color(0.45f, 0.65f, 1f);
                fillLightObject.transform.rotation = Quaternion.Euler(20f, -35f, 0f);
                createdObjects.Add(fillLightObject);

                GameObject cameraFillObject = new GameObject("Stage6Preview_CameraFill");
                SceneManager.MoveGameObjectToScene(cameraFillObject, previewScene);
                Light cameraFill = cameraFillObject.AddComponent<Light>();
                cameraFill.type = LightType.Point;
                cameraFill.range = 30f;
                cameraFill.intensity = 8f;
                cameraFill.color = new Color(0.72f, 0.82f, 1f);
                cameraFillObject.transform.position = targets
                    ? new Vector3(0f, 4f, 8f)
                    : new Vector3(4f, 2f, 1.5f);
                createdObjects.Add(cameraFillObject);

                GameObject cameraObject = new GameObject("Stage6Preview_Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
                Camera camera = cameraObject.AddComponent<Camera>();
                // Cameras created outside a PreviewScene retain the default Scene culling mask.
                // Override it explicitly so SRP batch rendering sees the prefab instances.
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(previewScene);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1f);
                camera.orthographic = true;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 50f;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                if (targets)
                {
                    camera.orthographicSize = 4.0f;
                    cameraObject.transform.position = new Vector3(0f, 2.5f, 12f);
                    cameraObject.transform.rotation = Quaternion.LookRotation(
                        new Vector3(0f, 1.1f, 0f) - cameraObject.transform.position,
                        Vector3.up);
                }
                else
                {
                    camera.orthographicSize = 2.45f;
                    cameraObject.transform.position = new Vector3(6f, 1.95f, 0.25f);
                    cameraObject.transform.rotation = Quaternion.LookRotation(
                        new Vector3(0f, 1.95f, 0.25f) - cameraObject.transform.position,
                        Vector3.up);
                }

                createdObjects.Add(cameraObject);
                renderTexture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 4
                };
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = renderTexture;
                readback = new Texture2D(1600, 900, TextureFormat.RGB24, false, true);
                readback.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                readback.Apply(false, false);
                RenderTexture.active = previous;
                byte[] png = readback.EncodeToPNG();
                string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(outputPath);
                File.WriteAllBytes(fullPath, png);
                camera.targetTexture = null;
            }
            finally
            {
                if (readback != null)
                {
                    UnityEngine.Object.DestroyImmediate(readback);
                }

                if (renderTexture != null)
                {
                    renderTexture.Release();
                    UnityEngine.Object.DestroyImmediate(renderTexture);
                }

                for (int i = 0; i < createdObjects.Count; i++)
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

        private static void WriteValidationReport()
        {
            var report = new CandidateValidationReport
            {
                unityVersion = Application.unityVersion,
                generatedUtc = DateTime.UtcNow.ToString("o"),
                targetPreview = TargetPreviewPath,
                weaponPreview = WeaponPreviewPath,
                candidates = new List<CandidateValidationEntry>()
            };

            for (int i = 0; i < TargetPrefabPaths.Length; i++)
            {
                report.candidates.Add(InspectPrefab(TargetPrefabPaths[i], "Target"));
            }

            for (int i = 0; i < WeaponPrefabPaths.Length; i++)
            {
                report.candidates.Add(InspectPrefab(WeaponPrefabPaths[i], "Weapon"));
            }

            string json = JsonUtility.ToJson(report, true) + Environment.NewLine;
            File.WriteAllText(
                ImpactLabPathGuard.ResolveProjectRelativePath(ValidationReportPath),
                json,
                new System.Text.UTF8Encoding(false));
        }

        private static CandidateValidationEntry InspectPrefab(string path, string kind)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                throw new InvalidOperationException("Could not load prefab for validation: " + path);
            }

            try
            {
                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
                Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
                MeshCollider[] meshColliders = root.GetComponentsInChildren<MeshCollider>(true);
                MonoBehaviour[] scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
                bool hasBounds = false;
                Bounds bounds = new Bounds();
                int missingMaterials = 0;
                int errorShaders = 0;
                int readableMeshes = 0;
                int staticObjects = 0;
                int vertices = 0;

                for (int i = 0; i < renderers.Length; i++)
                {
                    if (!hasBounds)
                    {
                        bounds = renderers[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderers[i].bounds);
                    }

                    Material[] rendererMaterials = renderers[i].sharedMaterials;
                    for (int materialIndex = 0; materialIndex < rendererMaterials.Length; materialIndex++)
                    {
                        Material material = rendererMaterials[materialIndex];
                        if (material == null)
                        {
                            missingMaterials++;
                        }
                        else if (material.shader == null ||
                                 !material.shader.isSupported ||
                                 material.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            errorShaders++;
                        }
                    }
                }

                for (int i = 0; i < filters.Length; i++)
                {
                    if (filters[i].sharedMesh != null)
                    {
                        vertices += filters[i].sharedMesh.vertexCount;
                        if (filters[i].sharedMesh.isReadable)
                        {
                            readableMeshes++;
                        }
                    }
                }

                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i].gameObject.isStatic)
                    {
                        staticObjects++;
                    }
                }

                return new CandidateValidationEntry
                {
                    kind = kind,
                    prefabPath = path,
                    rendererCount = renderers.Length,
                    meshFilterCount = filters.Length,
                    totalVertexCount = vertices,
                    readableMeshCount = readableMeshes,
                    colliderCount = colliders.Length,
                    meshColliderCount = meshColliders.Length,
                    monoBehaviourCount = scripts.Length,
                    missingScriptCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root),
                    missingMaterialCount = missingMaterials,
                    unsupportedOrErrorShaderCount = errorShaders,
                    staticObjectCount = staticObjects,
                    boundsCenter = hasBounds ? bounds.center : Vector3.zero,
                    boundsSize = hasBounds ? bounds.size : Vector3.zero
                };
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateFinalState()
        {
            string[] sourceModels =
            {
                GateModel, BoulderModel, ShutterModel, BarrierModel, SoftTargetModel,
                PistolModel, ShotgunModel, SniperModel, LauncherDonorModel
            };
            for (int i = 0; i < sourceModels.Length; i++)
            {
                ModelImporter importer = RequireImporter<ModelImporter>(sourceModels[i]);
                if (importer.isReadable)
                {
                    throw new InvalidOperationException("Vendor source remained readable: " + sourceModels[i]);
                }
            }

            for (int i = 0; i < TargetPrefabPaths.Length; i++)
            {
                CandidateValidationEntry entry = InspectPrefab(TargetPrefabPaths[i], "Target");
                if (entry.rendererCount == 0 || entry.colliderCount == 0 || entry.meshColliderCount != 0 ||
                    entry.monoBehaviourCount != 0 || entry.missingScriptCount != 0 ||
                    entry.missingMaterialCount != 0 || entry.unsupportedOrErrorShaderCount != 0 ||
                    entry.staticObjectCount != 0)
                {
                    throw new InvalidOperationException("Target candidate validation failed: " + entry.prefabPath);
                }
            }

            for (int i = 0; i < WeaponPrefabPaths.Length; i++)
            {
                CandidateValidationEntry entry = InspectPrefab(WeaponPrefabPaths[i], "Weapon");
                if (entry.rendererCount == 0 || entry.colliderCount != 0 || entry.meshColliderCount != 0 ||
                    entry.monoBehaviourCount != 0 || entry.missingScriptCount != 0 ||
                    entry.missingMaterialCount != 0 || entry.unsupportedOrErrorShaderCount != 0 ||
                    entry.staticObjectCount != 0 || entry.boundsSize.z <= entry.boundsSize.x)
                {
                    throw new InvalidOperationException("Weapon candidate validation failed: " + entry.prefabPath);
                }
            }
        }

        private static T RequireAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            string absolutePath = ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            if (!File.Exists(absolutePath))
            {
                throw new FileNotFoundException("Required approved asset is missing.", absolutePath);
            }

            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                throw new InvalidOperationException("Unity could not load asset: " + assetPath);
            }

            return asset;
        }

        private static T RequireImporter<T>(string assetPath) where T : AssetImporter
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            T importer = AssetImporter.GetAtPath(assetPath) as T;
            if (importer == null)
            {
                throw new InvalidOperationException("Required importer is missing: " + assetPath);
            }

            return importer;
        }

        private static void EnsureAssetFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) ||
                (!string.Equals(assetFolder, "Assets", StringComparison.Ordinal) &&
                 !assetFolder.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                throw new ArgumentException("Expected an Assets-relative folder: " + assetFolder);
            }

            ImpactLabPathGuard.ResolveProjectRelativePath(assetFolder);
            string[] segments = assetFolder.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }

                current = next;
            }
        }

        private enum ProxyKind
        {
            Boulder,
            SteelDoor,
            ConcreteBarrier,
            Sandbags
        }

        private sealed class MaterialCatalog
        {
            public Material wood;
            public Material basalt;
            public Material steel;
            public Material concrete;
            public Material soft;
            public Material gunmetal;
            public Material darkPolymer;
            public Material warmPolymer;
            public Material accent;
        }

        private sealed class MeshRequest
        {
            public MeshRequest(string sourceMeshName, string outputMeshName, bool keepReadable)
            {
                this.sourceMeshName = sourceMeshName;
                this.outputMeshName = outputMeshName;
                this.keepReadable = keepReadable;
            }

            public readonly string sourceMeshName;
            public readonly string outputMeshName;
            public readonly bool keepReadable;
        }

        private sealed class MeshAsset
        {
            public MeshAsset(Mesh mesh, string displayName)
            {
                this.mesh = mesh;
                this.displayName = displayName;
            }

            public readonly Mesh mesh;
            public readonly string displayName;
        }

        [Serializable]
        private sealed class CandidateValidationReport
        {
            public string unityVersion;
            public string generatedUtc;
            public string targetPreview;
            public string weaponPreview;
            public List<CandidateValidationEntry> candidates;
        }

        [Serializable]
        private sealed class CandidateValidationEntry
        {
            public string kind;
            public string prefabPath;
            public int rendererCount;
            public int meshFilterCount;
            public int totalVertexCount;
            public int readableMeshCount;
            public int colliderCount;
            public int meshColliderCount;
            public int monoBehaviourCount;
            public int missingScriptCount;
            public int missingMaterialCount;
            public int unsupportedOrErrorShaderCount;
            public int staticObjectCount;
            public Vector3 boundsCenter;
            public Vector3 boundsSize;
        }
    }
}
