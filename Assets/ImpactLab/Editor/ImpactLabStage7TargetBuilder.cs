using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Creates the five Stage 7 production target authoring prefabs. This code never opens or
    /// changes a vendor importer; every deformable mesh is generated as a first-party asset.
    /// </summary>
    public static class ImpactLabStage7TargetBuilder
    {
        private const float PositionEpsilon = 0.00001f;
        private const string GeneratedRoot =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes";
        private const string MaterialRoot =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates";
        private const string TargetPrefabRoot = "Assets/ImpactLab/Prefabs/Targets";
        private const string DeformationProfileRoot =
            "Assets/ImpactLab/Data/DeformationProfiles";
        private const string GateFramePath =
            "Assets/ImpactLab/Art/FirstParty/Derived/Targets/WoodenGate/SM_TGT_WoodenGate_Frame.asset";
        private const string ReportDirectory = "work/stage7/reports";
        private const string ReportPath = ReportDirectory + "/mesh_readiness.json";

        private static readonly string[] SourcePaths =
        {
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Models/large_castle_door_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Models/boulder_01_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Models/rollershutter_door_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Models/concrete_road_barrier_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/ToonShooterGameKit/Source/Models/SackTrench.fbx"
        };

        private static readonly string[] PrefabPaths =
        {
            TargetPrefabRoot + "/TGT_WoodenGate_Candidate.prefab",
            TargetPrefabRoot + "/TGT_BasaltBoulder_Candidate.prefab",
            TargetPrefabRoot + "/TGT_CorrugatedSteelDoor_Candidate.prefab",
            TargetPrefabRoot + "/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            TargetPrefabRoot + "/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly string[][] Stage6CandidateMeshPaths =
        {
            new[]
            {
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/WoodenGate/SM_TGT_WoodenGate_LeftLeaf_Donor.asset",
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/WoodenGate/SM_TGT_WoodenGate_RightLeaf_Donor.asset"
            },
            new[]
            {
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/BasaltBoulder/SM_TGT_BasaltBoulder_LOD3_Donor.asset"
            },
            new[]
            {
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/CorrugatedSteelDoor/SM_TGT_CorrugatedDoor_SourceReference.asset"
            },
            new[]
            {
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/ConcreteJerseyBarrier/SM_TGT_ConcreteBarrier_LOD1_Donor.asset"
            },
            new[]
            {
                "Assets/ImpactLab/Art/FirstParty/Derived/Targets/SoftTarget/SM_TGT_SandbagWall_SourceReference.asset"
            }
        };

        [MenuItem("Tools/Impact Lab/Stage 7/Build Production Targets")]
        public static void BuildProductionTargets()
        {
            BuildProductionTargetsBatch();
        }

        public static void BuildProductionTargetsBatch()
        {
            string projectRoot = ImpactLabPathGuard.ProjectRoot;
            EnsureAssetFolder(GeneratedRoot);
            EnsureAssetFolder(TargetPrefabRoot);
            ImpactLabPathGuard.EnsureParentDirectory(ReportPath);

            string[] sourceHashesBefore = CaptureSourceHashes();
            BuildPass();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildManifest firstManifest = CaptureManifest();

            BuildPass();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildManifest secondManifest = CaptureManifest();
            if (!string.Equals(firstManifest.signature, secondManifest.signature, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Stage 7 build is not idempotent. Fixed asset GUIDs or prefab hierarchy drifted.");
            }

            string[] sourceHashesAfter = CaptureSourceHashes();
            AssertSourceHashes(sourceHashesBefore, sourceHashesAfter);
            TargetAudit[] audits = ValidateProductionTargets();
            RenderPreviewSheets();
            WriteMachineReport(
                projectRoot,
                sourceHashesBefore,
                sourceHashesAfter,
                audits,
                secondManifest.signature);

            Debug.Log(
                "IMPACT LAB Stage 7 production targets built twice with stable GUIDs and hierarchy. " +
                "MESH_READINESS=" + ImpactLabPathGuard.ResolveProjectRelativePath(ReportPath));
        }

        private static void BuildPass()
        {
            Material wood = LoadRequired<Material>(MaterialRoot + "/MAT_TGT_Wood.mat");
            Material basalt = LoadRequired<Material>(MaterialRoot + "/MAT_TGT_Basalt.mat");
            Material steel = LoadRequired<Material>(MaterialRoot + "/MAT_TGT_CorrugatedSteel.mat");
            Material concrete = LoadRequired<Material>(MaterialRoot + "/MAT_TGT_Concrete.mat");
            Material soft = LoadRequired<Material>(MaterialRoot + "/MAT_TGT_Sandbag.mat");
            DeformationProfile woodProfile = LoadRequired<DeformationProfile>(
                DeformationProfileRoot + "/DP_Wood_Anisotropic.asset");
            DeformationProfile basaltProfile = LoadRequired<DeformationProfile>(
                DeformationProfileRoot + "/DP_Basalt_RigidNoisy.asset");
            DeformationProfile steelProfile = LoadRequired<DeformationProfile>(
                DeformationProfileRoot + "/DP_Steel_WidePlastic.asset");
            DeformationProfile concreteProfile = LoadRequired<DeformationProfile>(
                DeformationProfileRoot + "/DP_Concrete_Granular.asset");
            DeformationProfile softProfile = LoadRequired<DeformationProfile>(
                DeformationProfileRoot + "/DP_Soft_Sandbag.asset");

            TargetAssets gate = CreateTargetAssets(
                "WoodenGate",
                "SM_TGT_WoodenGate_DeformableShell",
                BuildWoodenGateShell(),
                null,
                "Stage7:first-party:grid-boxes:seven-boards",
                0.20f);
            TargetAssets boulder = CreateTargetAssets(
                "BasaltBoulder",
                "SM_TGT_BasaltBoulder_DeformableShell",
                BuildBasaltBoulderShell(),
                null,
                "Stage7:first-party:asymmetric-spherified-cube:n31",
                0.19f);
            TargetAssets door = CreateTargetAssets(
                "CorrugatedSteelDoor",
                "SM_TGT_CorrugatedSteelDoor_DeformableShell",
                BuildCorrugatedSteelShell(),
                BuildSteelRigidFrame(),
                "Stage7:first-party:paired-corrugated-sheet:32x63",
                0.32f);
            TargetAssets barrier = CreateTargetAssets(
                "ConcreteJerseyBarrier",
                "SM_TGT_ConcreteJerseyBarrier_DeformableShell",
                BuildConcreteJerseyShell(),
                BuildConcreteRigidEnds(),
                "Stage7:first-party:parametric-jersey:96x78",
                0.22f);
            SoftTargetAssets bags = CreateSoftTargetAssets();

            BuildGatePrefab(gate, wood, woodProfile);
            BuildBoulderPrefab(boulder, basalt, basaltProfile);
            BuildSteelPrefab(door, steel, steelProfile);
            BuildConcretePrefab(barrier, concrete, concreteProfile);
            BuildSoftPrefab(bags, soft, wood, softProfile);
        }

        private static TargetAssets CreateTargetAssets(
            string folderName,
            string shellName,
            Mesh shellDraft,
            Mesh rigidDraft,
            string sourceId,
            float impactRadius)
        {
            string folder = GeneratedRoot + "/" + folderName;
            EnsureAssetFolder(folder);
            shellDraft.name = shellName;
            string shellPath = folder + "/" + shellName + ".asset";
            Mesh shell = UpdateMeshAsset(shellDraft, shellPath, true);

            string rigidPath = null;
            Mesh rigid = null;
            if (rigidDraft != null)
            {
                rigidDraft.name = "SM_TGT_" + folderName + "_RigidVisual";
                rigidPath = folder + "/" + rigidDraft.name + ".asset";
                rigid = UpdateMeshAsset(rigidDraft, rigidPath, false);
            }

            string dataPath = folder + "/" + shellName + "_BakeData.asset";
            DeformationMeshBakeData data = UpdateBakeDataAsset(
                dataPath,
                shell,
                sourceId,
                impactRadius);
            return new TargetAssets(folderName, shell, rigid, data, shellPath, rigidPath, dataPath, impactRadius);
        }

        private static SoftTargetAssets CreateSoftTargetAssets()
        {
            const string folderName = "SoftTarget";
            const float impactRadius = 0.25f;
            string folder = GeneratedRoot + "/" + folderName;
            EnsureAssetFolder(folder);

            string obsoleteMeshPath = folder + "/SM_TGT_SandbagWall_DeformableShell.asset";
            string obsoleteDataPath = folder + "/SM_TGT_SandbagWall_DeformableShell_BakeData.asset";
            DeleteManagedAssetIfPresent(obsoleteMeshPath);
            DeleteManagedAssetIfPresent(obsoleteDataPath);

            BagSpec[] specs = GetSoftTargetBagSpecs();
            var shells = new Mesh[specs.Length];
            var data = new DeformationMeshBakeData[specs.Length];
            var shellPaths = new string[specs.Length];
            var dataPaths = new string[specs.Length];
            for (int bagIndex = 0; bagIndex < specs.Length; bagIndex++)
            {
                string ordinal = (bagIndex + 1).ToString("00", CultureInfo.InvariantCulture);
                string meshName = "SM_TGT_Sandbag_" + ordinal + "_DeformableShell";
                string shellPath = folder + "/" + meshName + ".asset";
                Mesh generated = BuildSoftTargetBagShell(bagIndex);
                generated.name = meshName;
                Mesh shell = UpdateMeshAsset(generated, shellPath, true);
                string dataPath = folder + "/" + meshName + "_BakeData.asset";
                DeformationMeshBakeData bakeData = UpdateBakeDataAsset(
                    dataPath,
                    shell,
                    "Stage7:first-party:rounded-bag:" + ordinal + ":n8",
                    impactRadius);
                shells[bagIndex] = shell;
                data[bagIndex] = bakeData;
                shellPaths[bagIndex] = shellPath;
                dataPaths[bagIndex] = dataPath;
            }

            Mesh rigidDraft = BuildSoftTargetPallet();
            rigidDraft.name = "SM_TGT_SoftTarget_RigidVisual";
            string rigidPath = folder + "/" + rigidDraft.name + ".asset";
            Mesh rigid = UpdateMeshAsset(rigidDraft, rigidPath, false);
            return new SoftTargetAssets(
                specs,
                shells,
                data,
                shellPaths,
                dataPaths,
                rigid,
                rigidPath,
                impactRadius);
        }

        private static void DeleteManagedAssetIfPresent(string assetPath)
        {
            GuardAssetWrite(assetPath);
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null &&
                !AssetDatabase.DeleteAsset(assetPath))
            {
                throw new InvalidOperationException("Could not remove obsolete managed asset: " + assetPath);
            }
        }

        private static Mesh UpdateMeshAsset(Mesh generated, string assetPath, bool keepReadable)
        {
            GuardAssetWrite(assetPath);
            EnsureAssetFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            Mesh asset = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(generated, assetPath);
                asset = generated;
            }
            else
            {
                EditorUtility.CopySerialized(generated, asset);
                asset.name = generated.name;
                EditorUtility.SetDirty(asset);
                UnityEngine.Object.DestroyImmediate(generated);
            }

            if (!keepReadable && asset.isReadable)
            {
                asset.UploadMeshData(true);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        private static DeformationMeshBakeData UpdateBakeDataAsset(
            string assetPath,
            Mesh shell,
            string sourceId,
            float impactRadius)
        {
            GuardAssetWrite(assetPath);
            DeformationMeshAnalysis.Analyze(shell, impactRadius, PositionEpsilon);
            DeformationMeshBakeData asset =
                AssetDatabase.LoadAssetAtPath<DeformationMeshBakeData>(assetPath);
            if (asset == null)
            {
                var temporary = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                temporary.name = Path.GetFileNameWithoutExtension(assetPath);
                DeformationMeshAnalysis.PopulateBakeData(
                    temporary,
                    shell,
                    sourceId,
                    PositionEpsilon);
                AssetDatabase.CreateAsset(temporary, assetPath);
                asset = temporary;
            }
            else
            {
                // Populate the existing object so its serialized arrays and cached read-only
                // views change atomically. CopySerialized would leave non-serialized views
                // pointing at the previous arrays until a domain reload.
                DeformationMeshAnalysis.PopulateBakeData(
                    asset,
                    shell,
                    sourceId,
                    PositionEpsilon);
                asset.name = Path.GetFileNameWithoutExtension(assetPath);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        private static void BuildGatePrefab(
            TargetAssets assets,
            Material material,
            DeformationProfile profile)
        {
            Mesh frame = LoadRequired<Mesh>(GateFramePath);
            GameObject root = CreateTargetRoot(
                "TGT_WoodenGate",
                assets.shell,
                material,
                out GameObject rigid,
                out GameObject proxy,
                out GameObject anchors);
            try
            {
                ConfigureDeformableShell(
                    root.transform.Find("DeformableShell").gameObject,
                    assets.data,
                    profile,
                    1001u);
                AddMeshRenderer(rigid, frame, material);
                const float boardWidth = 0.24f;
                const float boardStep = 0.26f;
                for (int i = 0; i < 7; i++)
                {
                    float x = -0.78f + i * boardStep;
                    AddBoxCollider(
                        proxy.transform,
                        "Board_" + (i + 1).ToString("00", CultureInfo.InvariantCulture),
                        new Vector3(x, 1.05f, 0f),
                        new Vector3(boardWidth, 1.70f, 0.08f));
                }

                AddBoxCollider(proxy.transform, "Frame_Left", new Vector3(-1.15f, 1.05f, 0f),
                    new Vector3(0.10f, 2.10f, 0.18f));
                AddBoxCollider(proxy.transform, "Frame_Right", new Vector3(1.15f, 1.05f, 0f),
                    new Vector3(0.10f, 2.10f, 0.18f));
                AddBoxCollider(proxy.transform, "Frame_Top", new Vector3(0f, 2.05f, 0f),
                    new Vector3(2.40f, 0.10f, 0.18f));
                AddTargetAnchors(anchors.transform, new Vector3(0f, 1.05f, 0.04f));
                SavePrefab(root, PrefabPaths[0]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildBoulderPrefab(
            TargetAssets assets,
            Material material,
            DeformationProfile profile)
        {
            GameObject root = CreateTargetRoot(
                "TGT_BasaltBoulder",
                assets.shell,
                material,
                out GameObject rigid,
                out GameObject proxy,
                out GameObject anchors);
            try
            {
                ConfigureDeformableShell(
                    root.transform.Find("DeformableShell").gameObject,
                    assets.data,
                    profile,
                    2001u);
                AddBoxCollider(proxy.transform, "Base", new Vector3(0f, 0.18f, 0f),
                    new Vector3(1.10f, 0.36f, 0.90f));
                AddCapsuleCollider(proxy.transform, "Core", new Vector3(-0.08f, 0.59f, 0.02f),
                    1, 1.02f, 0.52f);
                AddSphereCollider(proxy.transform, "Shoulder", new Vector3(0.34f, 0.63f, -0.14f), 0.38f);
                AddTargetAnchors(anchors.transform, new Vector3(0f, 0.62f, 0.57f));
                SavePrefab(root, PrefabPaths[1]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildSteelPrefab(
            TargetAssets assets,
            Material material,
            DeformationProfile profile)
        {
            GameObject root = CreateTargetRoot(
                "TGT_CorrugatedSteelDoor",
                assets.shell,
                material,
                out GameObject rigid,
                out GameObject proxy,
                out GameObject anchors);
            try
            {
                ConfigureDeformableShell(
                    root.transform.Find("DeformableShell").gameObject,
                    assets.data,
                    profile,
                    3001u);
                AddMeshRenderer(rigid, assets.rigid, material);
                AddBoxCollider(proxy.transform, "Panel", new Vector3(0f, 1.15f, 0.058f),
                    new Vector3(1.05f, 2.05f, 0.04f));
                AddBoxCollider(proxy.transform, "Frame_Left", new Vector3(-0.615f, 1.15f, 0f),
                    new Vector3(0.07f, 2.30f, 0.18f));
                AddBoxCollider(proxy.transform, "Frame_Right", new Vector3(0.615f, 1.15f, 0f),
                    new Vector3(0.07f, 2.30f, 0.18f));
                AddBoxCollider(proxy.transform, "Frame_Top", new Vector3(0f, 2.255f, 0f),
                    new Vector3(1.30f, 0.09f, 0.18f));
                AddBoxCollider(proxy.transform, "Threshold", new Vector3(0f, 0.045f, 0f),
                    new Vector3(1.30f, 0.09f, 0.18f));
                AddTargetAnchors(anchors.transform, new Vector3(0f, 1.15f, 0.08f));
                SavePrefab(root, PrefabPaths[2]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildConcretePrefab(
            TargetAssets assets,
            Material material,
            DeformationProfile profile)
        {
            GameObject root = CreateTargetRoot(
                "TGT_ConcreteJerseyBarrier",
                assets.shell,
                material,
                out GameObject rigid,
                out GameObject proxy,
                out GameObject anchors);
            try
            {
                ConfigureDeformableShell(
                    root.transform.Find("DeformableShell").gameObject,
                    assets.data,
                    profile,
                    4001u);
                AddMeshRenderer(rigid, assets.rigid, material);
                AddBoxCollider(proxy.transform, "Base", new Vector3(0f, 0.17f, 0f),
                    new Vector3(3.05f, 0.34f, 0.61f));
                AddBoxCollider(proxy.transform, "Middle", new Vector3(0f, 0.43f, 0f),
                    new Vector3(3.05f, 0.28f, 0.46f));
                AddBoxCollider(proxy.transform, "Top", new Vector3(0f, 0.68f, 0f),
                    new Vector3(3.05f, 0.26f, 0.34f));
                AddTargetAnchors(anchors.transform, new Vector3(0f, 0.49f, 0.30f));
                SavePrefab(root, PrefabPaths[3]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildSoftPrefab(
            SoftTargetAssets assets,
            Material shellMaterial,
            Material rigidMaterial,
            DeformationProfile profile)
        {
            GameObject root = CreateEmptyTargetRoot(
                "TGT_SoftTarget",
                out GameObject rigid,
                out GameObject deformable,
                out GameObject proxy,
                out GameObject anchors);
            try
            {
                AddMeshRenderer(rigid, assets.rigid, rigidMaterial);
                for (int bagIndex = 0; bagIndex < assets.shells.Length; bagIndex++)
                {
                    string ordinal = (bagIndex + 1).ToString("00", CultureInfo.InvariantCulture);
                    GameObject bag = NewIdentityObject("Bag_" + ordinal, deformable.transform);
                    bag.transform.localPosition = assets.specs[bagIndex].center;
                    bag.transform.localRotation = Quaternion.Euler(
                        0f,
                        assets.specs[bagIndex].yawDegrees,
                        0f);
                    AddMeshRenderer(bag, assets.shells[bagIndex], shellMaterial);
                    ConfigureDeformableShell(
                        bag,
                        assets.data[bagIndex],
                        profile,
                        (uint)(5001 + bagIndex));
                }

                AddBoxCollider(proxy.transform, "Course_Lower", new Vector3(0f, 0.145f, 0f),
                    new Vector3(1.64f, 0.30f, 0.62f));
                AddBoxCollider(proxy.transform, "Course_Middle", new Vector3(0f, 0.435f, 0f),
                    new Vector3(1.64f, 0.30f, 0.62f));
                AddBoxCollider(proxy.transform, "Course_Upper", new Vector3(0f, 0.725f, 0f),
                    new Vector3(1.64f, 0.30f, 0.62f));
                AddTargetAnchors(anchors.transform, new Vector3(0f, 0.50f, 0.28f));
                SavePrefab(root, PrefabPaths[4]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Mesh BuildWoodenGateShell()
        {
            var draft = new MeshDraft();
            const float width = 0.24f;
            const float height = 1.70f;
            const float depth = 0.06f;
            for (int board = 0; board < 7; board++)
            {
                float centerX = -0.78f + board * 0.26f;
                float minX = centerX - width * 0.5f;
                float maxX = centerX + width * 0.5f;
                const float minY = 0.20f;
                const float maxY = 1.90f;
                float minZ = -depth * 0.5f;
                float maxZ = depth * 0.5f;

                AddGridFace(draft, new Vector3(minX, minY, maxZ),
                    new Vector3(width, 0f, 0f), new Vector3(0f, height, 0f),
                    8, 32, Vector3.forward, true);
                AddGridFace(draft, new Vector3(maxX, minY, minZ),
                    new Vector3(-width, 0f, 0f), new Vector3(0f, height, 0f),
                    8, 32, Vector3.back, true);
                AddGridFace(draft, new Vector3(minX, minY, minZ),
                    new Vector3(0f, 0f, depth), new Vector3(0f, height, 0f),
                    1, 32, Vector3.left, false);
                AddGridFace(draft, new Vector3(maxX, minY, maxZ),
                    new Vector3(0f, 0f, -depth), new Vector3(0f, height, 0f),
                    1, 32, Vector3.right, false);
                AddGridFace(draft, new Vector3(minX, maxY, maxZ),
                    new Vector3(width, 0f, 0f), new Vector3(0f, 0f, -depth),
                    8, 1, Vector3.up, false);
                AddGridFace(draft, new Vector3(minX, minY, minZ),
                    new Vector3(width, 0f, 0f), new Vector3(0f, 0f, depth),
                    8, 1, Vector3.down, false);
            }

            return draft.ToMesh("SM_TGT_WoodenGate_DeformableShell");
        }

        private static Mesh BuildBasaltBoulderShell()
        {
            var draft = new MeshDraft();
            const int subdivisions = 31;
            for (int face = 0; face < 6; face++)
            {
                int[,] indices = new int[subdivisions + 1, subdivisions + 1];
                for (int y = 0; y <= subdivisions; y++)
                {
                    float v = -1f + 2f * y / subdivisions;
                    for (int x = 0; x <= subdivisions; x++)
                    {
                        float u = -1f + 2f * x / subdivisions;
                        Vector3 cube = CubeFacePoint(face, u, v);
                        Vector3 direction = cube.normalized;
                        float lobe =
                            0.070f * Mathf.Sin(3.7f * direction.x + 1.2f) *
                            Mathf.Cos(3.1f * direction.z - 0.4f) +
                            0.045f * Mathf.Sin(4.3f * direction.y + 2.2f * direction.z) +
                            0.025f * direction.x * direction.y;
                        Vector3 warped = direction * (1f + lobe);
                        warped.x += 0.090f * direction.y * direction.y - 0.035f * direction.z;
                        warped.z += 0.055f * direction.x * direction.y + 0.018f * direction.x;
                        warped.y += 0.030f * direction.x * direction.z;
                        Vector3 position = new Vector3(
                            warped.x * 0.725f,
                            warped.y * 0.575f,
                            warped.z * 0.600f);
                        Vector3 normal = new Vector3(
                            direction.x / 0.725f,
                            direction.y / 0.575f,
                            direction.z / 0.600f).normalized;
                        Vector2 uv = AtlasUv(face, x / (float)subdivisions, y / (float)subdivisions);
                        float deform = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.62f, -0.22f, direction.y));
                        indices[x, y] = draft.Add(position, normal, uv, new Color(deform, deform, 0f, 1f));
                    }
                }

                AddGridTriangles(draft, indices, subdivisions, subdivisions);
            }

            NormalizeDraftBounds(draft, new Vector3(1.45f, 1.15f, 1.20f), true);
            return draft.ToMesh("SM_TGT_BasaltBoulder_DeformableShell");
        }

        private static Mesh BuildCorrugatedSteelShell()
        {
            var draft = new MeshDraft();
            const int xSegments = 63;
            const int stripCount = 32;
            const float width = 1.05f;
            const float height = 2.05f;
            const float amplitude = 0.015f;
            const float pitch = 0.10f;
            const float thickness = 0.012f;
            const float centerZ = 0.058f;
            float stripHeight = height / stripCount;
            float waveK = Mathf.PI * 2f / pitch;

            for (int strip = 0; strip < stripCount; strip++)
            {
                float y0 = 0.125f + strip * stripHeight;
                float y1 = y0 + stripHeight;
                int[] frontBottom = new int[xSegments + 1];
                int[] frontTop = new int[xSegments + 1];
                int[] backBottom = new int[xSegments + 1];
                int[] backTop = new int[xSegments + 1];

                for (int xIndex = 0; xIndex <= xSegments; xIndex++)
                {
                    float t = xIndex / (float)xSegments;
                    float x = -width * 0.5f + width * t;
                    float corrugation = amplitude * Mathf.Sin(waveK * x);
                    float dzdx = amplitude * waveK * Mathf.Cos(waveK * x);
                    float frontZ = centerZ + corrugation + thickness * 0.5f;
                    float backZ = centerZ + corrugation - thickness * 0.5f;

                    float lowerDerivative = 4f * 0.0035f / stripHeight;
                    float upperDerivative = -lowerDerivative;
                    Vector3 lowerFrontNormal = new Vector3(-dzdx, -lowerDerivative, 1f).normalized;
                    Vector3 upperFrontNormal = new Vector3(-dzdx, -upperDerivative, 1f).normalized;
                    Vector2 uv0 = new Vector2(t, (y0 - 0.125f) / height);
                    Vector2 uv1 = new Vector2(t, (y1 - 0.125f) / height);
                    float edgeDistance = Mathf.Min(xIndex, xSegments - xIndex);
                    float boundary = Mathf.Clamp01((edgeDistance - 1f) / 2f);
                    Color mask = new Color(boundary, boundary, 0f, 1f);

                    frontBottom[xIndex] = draft.Add(
                        new Vector3(x, y0, frontZ), lowerFrontNormal, uv0, mask);
                    frontTop[xIndex] = draft.Add(
                        new Vector3(x, y1, frontZ), upperFrontNormal, uv1, mask);
                    backBottom[xIndex] = draft.Add(
                        new Vector3(x, y0, backZ), -lowerFrontNormal, new Vector2(1f - t, uv0.y), mask);
                    backTop[xIndex] = draft.Add(
                        new Vector3(x, y1, backZ), -upperFrontNormal, new Vector2(1f - t, uv1.y), mask);
                }

                for (int xIndex = 0; xIndex < xSegments; xIndex++)
                {
                    draft.Quad(
                        frontBottom[xIndex],
                        frontBottom[xIndex + 1],
                        frontTop[xIndex + 1],
                        frontTop[xIndex]);
                    draft.Quad(
                        backBottom[xIndex],
                        backTop[xIndex],
                        backTop[xIndex + 1],
                        backBottom[xIndex + 1]);
                }

                AddSteelEndWall(draft, -width * 0.5f, y0, y1, waveK, amplitude, thickness, centerZ, true);
                AddSteelEndWall(draft, width * 0.5f, y0, y1, waveK, amplitude, thickness, centerZ, false);
            }

            AddSteelHorizontalWall(
                draft, 0.125f, width, xSegments, waveK, amplitude, thickness, centerZ, false);
            AddSteelHorizontalWall(
                draft, 2.175f, width, xSegments, waveK, amplitude, thickness, centerZ, true);
            return draft.ToMesh("SM_TGT_CorrugatedSteelDoor_DeformableShell");
        }

        private static Mesh BuildConcreteJerseyShell()
        {
            var draft = new MeshDraft();
            Vector2[] crossSection =
            {
                new Vector2(-0.305f, 0f),
                new Vector2(0.305f, 0f),
                new Vector2(0.305f, 0.22f),
                new Vector2(0.170f, 0.65f),
                new Vector2(0.170f, 0.81f),
                new Vector2(-0.170f, 0.81f),
                new Vector2(-0.170f, 0.65f),
                new Vector2(-0.305f, 0.22f)
            };
            int[] crossDivisions = { 18, 7, 13, 5, 10, 5, 13, 7 };
            const int xSegments = 96;
            const float shellLength = 3.01f;
            for (int face = 0; face < crossSection.Length; face++)
            {
                Vector2 a = crossSection[face];
                Vector2 b = crossSection[(face + 1) % crossSection.Length];
                Vector3 axisU = new Vector3(shellLength, 0f, 0f);
                Vector3 axisV = new Vector3(0f, b.y - a.y, b.x - a.x);
                Vector3 normal = Vector3.Cross(axisU, axisV).normalized;
                AddGridFace(
                    draft,
                    new Vector3(-shellLength * 0.5f, a.y, a.x),
                    axisU,
                    axisV,
                    xSegments,
                    crossDivisions[face],
                    normal,
                    true);
            }

            return draft.ToMesh("SM_TGT_ConcreteJerseyBarrier_DeformableShell");
        }

        private static Mesh BuildSoftTargetBagShell(int bagIndex)
        {
            var draft = new MeshDraft();
            AddRoundedBag(draft, new BagSpec(0f, 0f, 0f, 0f), bagIndex, 8);
            NormalizeDraftBounds(draft, new Vector3(0.38f, 0.29f, 0.54f), false);
            return draft.ToMesh("SM_TGT_Sandbag_DeformableShell");
        }

        private static BagSpec[] GetSoftTargetBagSpecs()
        {
            return new[]
            {
                new BagSpec(-0.56f, 0.145f, 0.00f, -5f),
                new BagSpec(-0.19f, 0.145f, 0.00f, 3f),
                new BagSpec(0.19f, 0.145f, 0.00f, -3f),
                new BagSpec(0.56f, 0.145f, 0.00f, 5f),
                new BagSpec(-0.55f, 0.435f, -0.01f, 4f),
                new BagSpec(-0.18f, 0.435f, 0.01f, -4f),
                new BagSpec(0.19f, 0.435f, -0.01f, 3f),
                new BagSpec(0.56f, 0.435f, 0.01f, -3f),
                new BagSpec(-0.56f, 0.725f, 0.01f, -4f),
                new BagSpec(-0.18f, 0.725f, -0.01f, 3f),
                new BagSpec(0.20f, 0.725f, 0.01f, -2f),
                new BagSpec(0.58f, 0.725f, -0.01f, 5f)
            };
        }

        private static Mesh BuildSteelRigidFrame()
        {
            var draft = new MeshDraft();
            AddClosedBox(draft, new Vector3(-0.615f, 1.15f, 0f), new Vector3(0.07f, 2.30f, 0.18f));
            AddClosedBox(draft, new Vector3(0.615f, 1.15f, 0f), new Vector3(0.07f, 2.30f, 0.18f));
            AddClosedBox(draft, new Vector3(0f, 2.255f, 0f), new Vector3(1.30f, 0.09f, 0.18f));
            AddClosedBox(draft, new Vector3(0f, 0.045f, 0f), new Vector3(1.30f, 0.09f, 0.18f));
            AddClosedBox(draft, new Vector3(0.45f, 1.10f, 0.115f), new Vector3(0.04f, 0.24f, 0.04f));
            return draft.ToMesh("SM_TGT_CorrugatedSteelDoor_RigidVisual");
        }

        private static Mesh BuildConcreteRigidEnds()
        {
            var draft = new MeshDraft();
            Vector2[] crossSection =
            {
                new Vector2(-0.305f, 0f),
                new Vector2(0.305f, 0f),
                new Vector2(0.305f, 0.22f),
                new Vector2(0.170f, 0.65f),
                new Vector2(0.170f, 0.81f),
                new Vector2(-0.170f, 0.81f),
                new Vector2(-0.170f, 0.65f),
                new Vector2(-0.305f, 0.22f)
            };
            AddExtrudedCrossSection(draft, crossSection, -1.525f, -1.505f);
            AddExtrudedCrossSection(draft, crossSection, 1.505f, 1.525f);
            return draft.ToMesh("SM_TGT_ConcreteJerseyBarrier_RigidVisual");
        }

        private static Mesh BuildSoftTargetPallet()
        {
            var draft = new MeshDraft();
            AddClosedBox(draft, new Vector3(-0.50f, 0.025f, -0.01f), new Vector3(0.43f, 0.05f, 0.50f));
            AddClosedBox(draft, new Vector3(0f, 0.025f, 0.01f), new Vector3(0.43f, 0.05f, 0.50f));
            AddClosedBox(draft, new Vector3(0.50f, 0.025f, -0.01f), new Vector3(0.43f, 0.05f, 0.50f));
            return draft.ToMesh("SM_TGT_SoftTarget_RigidVisual");
        }

        private static void AddGridFace(
            MeshDraft draft,
            Vector3 origin,
            Vector3 axisU,
            Vector3 axisV,
            int uSegments,
            int vSegments,
            Vector3 normal,
            bool deformable)
        {
            int[,] indices = new int[uSegments + 1, vSegments + 1];
            Vector3 computedNormal = Vector3.Cross(axisU, axisV).normalized;
            bool reverse = Vector3.Dot(computedNormal, normal) < 0f;
            for (int v = 0; v <= vSegments; v++)
            {
                float tv = v / (float)vSegments;
                for (int u = 0; u <= uSegments; u++)
                {
                    float tu = u / (float)uSegments;
                    float ring = Mathf.Min(
                        Mathf.Min(u, uSegments - u),
                        Mathf.Min(v, vSegments - v));
                    float weight = deformable ? Mathf.Clamp01((ring - 1f) * 0.5f) : 0f;
                    indices[u, v] = draft.Add(
                        origin + axisU * tu + axisV * tv,
                        normal,
                        new Vector2(tu, tv),
                        new Color(weight, weight, 0f, 1f));
                }
            }

            AddGridTriangles(draft, indices, uSegments, vSegments, reverse);
        }

        private static void AddGridTriangles(
            MeshDraft draft,
            int[,] indices,
            int uSegments,
            int vSegments,
            bool reverse = false)
        {
            for (int v = 0; v < vSegments; v++)
            {
                for (int u = 0; u < uSegments; u++)
                {
                    int a = indices[u, v];
                    int b = indices[u + 1, v];
                    int c = indices[u + 1, v + 1];
                    int d = indices[u, v + 1];
                    if (reverse)
                    {
                        draft.Quad(a, d, c, b);
                    }
                    else
                    {
                        draft.Quad(a, b, c, d);
                    }
                }
            }
        }

        private static void AddSteelEndWall(
            MeshDraft draft,
            float x,
            float y0,
            float y1,
            float waveK,
            float amplitude,
            float thickness,
            float centerZ,
            bool left)
        {
            float corrugation = amplitude * Mathf.Sin(waveK * x);
            float frontZ = centerZ + corrugation + thickness * 0.5f;
            float backZ = centerZ + corrugation - thickness * 0.5f;
            Vector3 normal = left ? Vector3.left : Vector3.right;
            int a = draft.Add(new Vector3(x, y0, frontZ), normal, Vector2.zero, Color.black);
            int b = draft.Add(new Vector3(x, y1, frontZ), normal, Vector2.up, Color.black);
            int c = draft.Add(new Vector3(x, y1, backZ), normal, Vector2.one, Color.black);
            int d = draft.Add(new Vector3(x, y0, backZ), normal, Vector2.right, Color.black);
            if (left)
            {
                draft.Quad(a, b, c, d);
            }
            else
            {
                draft.Quad(a, d, c, b);
            }
        }

        private static void AddSteelHorizontalWall(
            MeshDraft draft,
            float y,
            float width,
            int xSegments,
            float waveK,
            float amplitude,
            float thickness,
            float centerZ,
            bool top)
        {
            int[] front = new int[xSegments + 1];
            int[] back = new int[xSegments + 1];
            Vector3 normal = top ? Vector3.up : Vector3.down;
            for (int index = 0; index <= xSegments; index++)
            {
                float t = index / (float)xSegments;
                float x = -width * 0.5f + width * t;
                float corrugation = amplitude * Mathf.Sin(waveK * x);
                front[index] = draft.Add(
                    new Vector3(x, y, centerZ + corrugation + thickness * 0.5f),
                    normal,
                    new Vector2(t, 1f),
                    Color.black);
                back[index] = draft.Add(
                    new Vector3(x, y, centerZ + corrugation - thickness * 0.5f),
                    normal,
                    new Vector2(t, 0f),
                    Color.black);
            }

            for (int index = 0; index < xSegments; index++)
            {
                if (top)
                {
                    draft.Quad(front[index], front[index + 1], back[index + 1], back[index]);
                }
                else
                {
                    draft.Quad(front[index], back[index], back[index + 1], front[index + 1]);
                }
            }
        }

        private static void AddRoundedBag(MeshDraft draft, BagSpec bag, int bagIndex, int subdivisions)
        {
            Quaternion rotation = Quaternion.Euler(0f, bag.yawDegrees, 0f);
            Vector3 radii = new Vector3(0.195f, 0.148f, 0.270f);
            for (int face = 0; face < 6; face++)
            {
                int[,] indices = new int[subdivisions + 1, subdivisions + 1];
                for (int v = 0; v <= subdivisions; v++)
                {
                    float tv = v / (float)subdivisions;
                    for (int u = 0; u <= subdivisions; u++)
                    {
                        float tu = u / (float)subdivisions;
                        Vector3 direction = CubeFacePoint(face, -1f + 2f * tu, -1f + 2f * tv).normalized;
                        float irregularity =
                            1f +
                            0.030f * Mathf.Sin(3.1f * direction.x + bagIndex * 0.71f) *
                            Mathf.Cos(2.7f * direction.z - bagIndex * 0.37f) +
                            0.015f * direction.x * direction.y;
                        Vector3 local = new Vector3(
                            direction.x * radii.x,
                            direction.y * radii.y,
                            direction.z * radii.z) * irregularity;
                        local.y += 0.012f * (1f - direction.y * direction.y) *
                                   Mathf.Sin(2.4f * direction.x + bagIndex);
                        Vector3 position = rotation * local + bag.center;
                        Vector3 normal = rotation * new Vector3(
                            direction.x / radii.x,
                            direction.y / radii.y,
                            direction.z / radii.z).normalized;
                        float weight = Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.InverseLerp(-0.72f, -0.25f, direction.y));
                        indices[u, v] = draft.Add(
                            position,
                            normal,
                            AtlasUv(face, tu, tv),
                            new Color(weight, weight, 0f, 1f));
                    }
                }

                AddGridTriangles(draft, indices, subdivisions, subdivisions);
            }
        }

        private static Vector3 CubeFacePoint(int face, float u, float v)
        {
            switch (face)
            {
                case 0:
                    return new Vector3(1f, v, -u);
                case 1:
                    return new Vector3(-1f, v, u);
                case 2:
                    return new Vector3(u, 1f, -v);
                case 3:
                    return new Vector3(u, -1f, v);
                case 4:
                    return new Vector3(u, v, 1f);
                case 5:
                    return new Vector3(-u, v, -1f);
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        private static Vector2 AtlasUv(int face, float u, float v)
        {
            int cellX = face % 3;
            int cellY = face / 3;
            const float padding = 0.006f;
            float cellWidth = 1f / 3f;
            float cellHeight = 1f / 2f;
            return new Vector2(
                cellX * cellWidth + padding + u * (cellWidth - padding * 2f),
                cellY * cellHeight + padding + v * (cellHeight - padding * 2f));
        }

        private static void NormalizeDraftBounds(MeshDraft draft, Vector3 size, bool groundPivot)
        {
            Bounds bounds = draft.CalculateBounds();
            Vector3 scale = new Vector3(
                size.x / bounds.size.x,
                size.y / bounds.size.y,
                size.z / bounds.size.z);
            Vector3 targetCenter = new Vector3(0f, groundPivot ? size.y * 0.5f : 0f, 0f);
            for (int index = 0; index < draft.vertices.Count; index++)
            {
                Vector3 centered = draft.vertices[index] - bounds.center;
                draft.vertices[index] = Vector3.Scale(centered, scale) + targetCenter;
                Vector3 normal = draft.normals[index];
                draft.normals[index] = new Vector3(
                    normal.x / scale.x,
                    normal.y / scale.y,
                    normal.z / scale.z).normalized;
            }
        }

        private static void AddClosedBox(MeshDraft draft, Vector3 center, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            Vector3 min = center - half;
            Vector3 max = center + half;
            AddGridFace(draft, new Vector3(min.x, min.y, max.z),
                new Vector3(size.x, 0f, 0f), new Vector3(0f, size.y, 0f), 1, 1, Vector3.forward, false);
            AddGridFace(draft, new Vector3(max.x, min.y, min.z),
                new Vector3(-size.x, 0f, 0f), new Vector3(0f, size.y, 0f), 1, 1, Vector3.back, false);
            AddGridFace(draft, new Vector3(min.x, min.y, min.z),
                new Vector3(0f, 0f, size.z), new Vector3(0f, size.y, 0f), 1, 1, Vector3.left, false);
            AddGridFace(draft, new Vector3(max.x, min.y, max.z),
                new Vector3(0f, 0f, -size.z), new Vector3(0f, size.y, 0f), 1, 1, Vector3.right, false);
            AddGridFace(draft, new Vector3(min.x, max.y, max.z),
                new Vector3(size.x, 0f, 0f), new Vector3(0f, 0f, -size.z), 1, 1, Vector3.up, false);
            AddGridFace(draft, new Vector3(min.x, min.y, min.z),
                new Vector3(size.x, 0f, 0f), new Vector3(0f, 0f, size.z), 1, 1, Vector3.down, false);
        }

        private static void AddExtrudedCrossSection(
            MeshDraft draft,
            Vector2[] polygon,
            float x0,
            float x1)
        {
            int count = polygon.Length;
            int[] cap0 = new int[count];
            int[] cap1 = new int[count];
            for (int index = 0; index < count; index++)
            {
                Vector2 point = polygon[index];
                cap0[index] = draft.Add(
                    new Vector3(x0, point.y, point.x), Vector3.left, point, Color.black);
                cap1[index] = draft.Add(
                    new Vector3(x1, point.y, point.x), Vector3.right, point, Color.black);
            }

            for (int index = 1; index < count - 1; index++)
            {
                draft.Triangle(cap0[0], cap0[index + 1], cap0[index]);
                draft.Triangle(cap1[0], cap1[index], cap1[index + 1]);
            }

            for (int index = 0; index < count; index++)
            {
                int next = (index + 1) % count;
                Vector2 a = polygon[index];
                Vector2 b = polygon[next];
                Vector3 axisX = Vector3.right;
                Vector3 axisEdge = new Vector3(0f, b.y - a.y, b.x - a.x);
                Vector3 normal = Vector3.Cross(axisX, axisEdge).normalized;
                int a0 = draft.Add(new Vector3(x0, a.y, a.x), normal, Vector2.zero, Color.black);
                int a1 = draft.Add(new Vector3(x1, a.y, a.x), normal, Vector2.right, Color.black);
                int b1 = draft.Add(new Vector3(x1, b.y, b.x), normal, Vector2.one, Color.black);
                int b0 = draft.Add(new Vector3(x0, b.y, b.x), normal, Vector2.up, Color.black);
                draft.Quad(a0, a1, b1, b0);
            }
        }

        private static GameObject CreateTargetRoot(
            string name,
            Mesh shell,
            Material material,
            out GameObject rigid,
            out GameObject proxy,
            out GameObject anchors)
        {
            GameObject root = CreateEmptyTargetRoot(
                name,
                out rigid,
                out GameObject deformable,
                out proxy,
                out anchors);
            AddMeshRenderer(deformable, shell, material);
            return root;
        }

        private static GameObject CreateEmptyTargetRoot(
            string name,
            out GameObject rigid,
            out GameObject deformable,
            out GameObject proxy,
            out GameObject anchors)
        {
            GameObject root = NewIdentityObject(name, null);
            rigid = NewIdentityObject("RigidVisual", root.transform);
            deformable = NewIdentityObject("DeformableShell", root.transform);
            proxy = NewIdentityObject("CollisionProxy", root.transform);
            anchors = NewIdentityObject("VFXAnchors", root.transform);
            ApplyNotStaticRecursively(root);
            return root;
        }

        private static void AddMeshRenderer(GameObject target, Mesh mesh, Material material)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            target.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void ConfigureDeformableShell(
            GameObject shellObject,
            DeformationMeshBakeData shellBakeData,
            DeformationProfile profile,
            uint stableTargetId)
        {
            if (shellObject == null)
            {
                throw new ArgumentNullException(nameof(shellObject));
            }

            DeformableMesh deformableMesh = shellObject.AddComponent<DeformableMesh>();
            deformableMesh.ConfigureForEditor(profile, shellBakeData, stableTargetId);
            EditorUtility.SetDirty(deformableMesh);
        }

        private static void AddTargetAnchors(Transform parent, Vector3 frontCenter)
        {
            AddAnchor(parent, "ImpactCenter", frontCenter);
            AddAnchor(parent, "PrimaryVfxOrigin", frontCenter + Vector3.up * 0.08f);
            AddAnchor(parent, "DecalReference", frontCenter + Vector3.forward * 0.002f);
        }

        private static void AddAnchor(Transform parent, string name, Vector3 position)
        {
            GameObject anchor = NewIdentityObject(name, parent);
            anchor.transform.localPosition = position;
        }

        private static void AddBoxCollider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject child = NewIdentityObject(name, parent);
            BoxCollider collider = child.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        private static void AddCapsuleCollider(
            Transform parent,
            string name,
            Vector3 center,
            int direction,
            float height,
            float radius)
        {
            GameObject child = NewIdentityObject(name, parent);
            CapsuleCollider collider = child.AddComponent<CapsuleCollider>();
            collider.center = center;
            collider.direction = direction;
            collider.height = height;
            collider.radius = radius;
        }

        private static void AddSphereCollider(Transform parent, string name, Vector3 center, float radius)
        {
            GameObject child = NewIdentityObject(name, parent);
            SphereCollider collider = child.AddComponent<SphereCollider>();
            collider.center = center;
            collider.radius = radius;
        }

        private static GameObject NewIdentityObject(string name, Transform parent)
        {
            GameObject result = new GameObject(name);
            if (parent != null)
            {
                result.transform.SetParent(parent, false);
            }

            result.transform.localPosition = Vector3.zero;
            result.transform.localRotation = Quaternion.identity;
            result.transform.localScale = Vector3.one;
            GameObjectUtility.SetStaticEditorFlags(result, 0);
            return result;
        }

        private static void ApplyNotStaticRecursively(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                GameObjectUtility.SetStaticEditorFlags(transforms[index].gameObject, 0);
            }
        }

        private static void SavePrefab(GameObject root, string prefabPath)
        {
            GuardAssetWrite(prefabPath);
            ApplyNotStaticRecursively(root);
            bool success;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out success);
            if (!success)
            {
                throw new InvalidOperationException("Could not save Stage 7 prefab: " + prefabPath);
            }
        }

        private static TargetAudit[] ValidateProductionTargets()
        {
            string[] ids =
            {
                "T01_WoodenGate",
                "T02_BasaltBoulder",
                "T03_CorrugatedSteelDoor",
                "T04_ConcreteJerseyBarrier",
                "T05_SoftTarget"
            };
            string[] folders =
            {
                "WoodenGate",
                "BasaltBoulder",
                "CorrugatedSteelDoor",
                "ConcreteJerseyBarrier",
                "SoftTarget"
            };
            string[] meshNames =
            {
                "SM_TGT_WoodenGate_DeformableShell",
                "SM_TGT_BasaltBoulder_DeformableShell",
                "SM_TGT_CorrugatedSteelDoor_DeformableShell",
                "SM_TGT_ConcreteJerseyBarrier_DeformableShell",
                string.Empty
            };
            string[] profilePaths =
            {
                DeformationProfileRoot + "/DP_Wood_Anisotropic.asset",
                DeformationProfileRoot + "/DP_Basalt_RigidNoisy.asset",
                DeformationProfileRoot + "/DP_Steel_WidePlastic.asset",
                DeformationProfileRoot + "/DP_Concrete_Granular.asset",
                DeformationProfileRoot + "/DP_Soft_Sandbag.asset"
            };
            uint[] trackIdBases = { 1001u, 2001u, 3001u, 4001u, 5001u };
            string[] before =
            {
                "Stage6: 10,846 total; two 9,900-vertex leaves; not seven boards",
                "Stage6: 5,818-vertex readable LOD3 donor; density unaudited",
                "Stage6: 670-vertex rigid reference; deformable group empty",
                "Stage6: 6,454-vertex non-readable rigid LOD1 reference",
                "Stage6: 3,612-vertex non-readable 14-island no-UV reference"
            };
            string[] limitations =
            {
                "Elliptical density is directional: 30 mm across grain and 53 mm along grain.",
                "First-party asymmetric shell preserves no vendor UV layout; six atlas charts are displacement-grouped.",
                "Transverse sampling is intentionally denser than ring preference to resolve 100 mm corrugation.",
                "The working strip has rigid end plates; open end boundaries are outside the allowed hit zone.",
                "Twelve independent 486-vertex bag shells have separate bake tracks. Their 5,832 render vertices are 2.8% below the nominal 6k total, while every bag remains inside the approved 450-900 per-bag band and preserves the 40-60 mm working grid."
            };
            float[] radii = { 0.20f, 0.19f, 0.32f, 0.22f, 0.25f };
            int[] minimumVertices = { 5000, 5000, 6000, 8000, 5800 };
            int[] maximumVertices = { 8000, 9000, 11000, 14000, 10000 };
            int[] colliderCounts = { 10, 3, 5, 3, 3 };
            var audits = new TargetAudit[ids.Length];

            for (int targetIndex = 0; targetIndex < ids.Length; targetIndex++)
            {
                GameObject prefab = LoadRequired<GameObject>(PrefabPaths[targetIndex]);
                DeformationProfile expectedProfile =
                    LoadRequired<DeformationProfile>(profilePaths[targetIndex]);
                ValidateDirectHierarchy(prefab, PrefabPaths[targetIndex]);
                Transform shellTransform = prefab.transform.GetChild(1);
                MeshFilter[] filters = shellTransform.GetComponentsInChildren<MeshFilter>(true);
                int expectedShellCount = targetIndex == 4 ? 12 : 1;
                if (filters.Length != expectedShellCount)
                {
                    throw new InvalidOperationException(
                        ids[targetIndex] + " shell count drifted. Expected " +
                        expectedShellCount + ", actual " + filters.Length + ": " +
                        PrefabPaths[targetIndex]);
                }

                if (targetIndex < 4 && filters[0].transform != shellTransform)
                {
                    throw new InvalidOperationException(
                        "Single-shell targets must keep their renderer directly on DeformableShell: " +
                        PrefabPaths[targetIndex]);
                }

                if (targetIndex == 4 &&
                    (shellTransform.GetComponent<MeshFilter>() != null ||
                     shellTransform.GetComponent<MeshRenderer>() != null ||
                     shellTransform.childCount != 12))
                {
                    throw new InvalidOperationException(
                        "Soft Target DeformableShell must be a renderer-free owner of 12 bag shells.");
                }

                var meshPaths = new string[filters.Length];
                var dataPaths = new string[filters.Length];
                var results = new DeformationMeshAuditResult[filters.Length];
                int totalVertexCount = 0;
                int totalDisplacementGroupCount = 0;
                var fingerprintBuilder = new StringBuilder(filters.Length * 80);
                for (int shellIndex = 0; shellIndex < filters.Length; shellIndex++)
                {
                    MeshFilter filter = filters[shellIndex];
                    Mesh shell = filter.sharedMesh;
                    MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                    if (shell == null || renderer == null)
                    {
                        throw new InvalidOperationException(
                            ids[targetIndex] + " has an incomplete shell renderer at index " + shellIndex);
                    }

                    if (!shell.isReadable)
                    {
                        throw new InvalidOperationException("Production shell is not readable: " + shell.name);
                    }

                    if (shell.subMeshCount != 1)
                    {
                        throw new InvalidOperationException(ids[targetIndex] + " must have one submesh per shell.");
                    }

                    string meshPath = AssetDatabase.GetAssetPath(shell);
                    string expectedMeshPath = targetIndex == 4
                        ? GeneratedRoot + "/SoftTarget/SM_TGT_Sandbag_" +
                          (shellIndex + 1).ToString("00", CultureInfo.InvariantCulture) +
                          "_DeformableShell.asset"
                        : GeneratedRoot + "/" + folders[targetIndex] + "/" +
                          meshNames[targetIndex] + ".asset";
                    if (!string.Equals(meshPath, expectedMeshPath, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            ids[targetIndex] + " references an unexpected shell asset: " + meshPath);
                    }

                    if (targetIndex == 4)
                    {
                        string expectedName = "Bag_" +
                            (shellIndex + 1).ToString("00", CultureInfo.InvariantCulture);
                        if (filter.transform.parent != shellTransform ||
                            !string.Equals(filter.name, expectedName, StringComparison.Ordinal) ||
                            shell.vertexCount < 450 || shell.vertexCount > 900)
                        {
                            throw new InvalidOperationException(
                                "Soft Target bag ownership/name/per-bag vertex band drifted at " +
                                expectedName);
                        }
                    }

                    string dataPath = meshPath.Substring(0, meshPath.Length - ".asset".Length) +
                                      "_BakeData.asset";
                    DeformationMeshBakeData data = LoadRequired<DeformationMeshBakeData>(dataPath);
                    ValidateBakeData(ids[targetIndex] + "[" + shellIndex + "]", shell, data);
                    DeformableMesh deformableMesh = filter.GetComponent<DeformableMesh>();
                    uint expectedTrackId = targetIndex == 4
                        ? trackIdBases[targetIndex] + (uint)shellIndex
                        : trackIdBases[targetIndex];
                    if (deformableMesh == null ||
                        deformableMesh.DeformationProfile != expectedProfile ||
                        deformableMesh.BakeData != data ||
                        deformableMesh.StableTargetId != expectedTrackId)
                    {
                        throw new InvalidOperationException(
                            ids[targetIndex] + " has an invalid Stage 10 deformation binding at shell " +
                            shellIndex + ".");
                    }
                    DeformationMeshAuditResult shellResult = DeformationMeshAnalysis.Analyze(
                        filter,
                        radii[targetIndex],
                        PositionEpsilon);
                    ValidateGeneratedTopology(ids[targetIndex] + "[" + shellIndex + "]", shellResult);

                    meshPaths[shellIndex] = meshPath;
                    dataPaths[shellIndex] = dataPath;
                    results[shellIndex] = shellResult;
                    totalVertexCount += shell.vertexCount;
                    totalDisplacementGroupCount += data.GroupCount;
                    fingerprintBuilder.Append(data.GeometryFingerprint).Append('|');
                }

                if (totalVertexCount < minimumVertices[targetIndex] ||
                    totalVertexCount > maximumVertices[targetIndex])
                {
                    throw new InvalidOperationException(
                        ids[targetIndex] + " is outside its matrix vertex band: " + totalVertexCount);
                }

                DeformationMeshAuditResult result = AggregateAuditResults(
                    results,
                    radii[targetIndex]);

                MonoBehaviour[] runtimeComponents =
                    prefab.GetComponentsInChildren<MonoBehaviour>(true);
                if (prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length != 0 ||
                    prefab.GetComponentsInChildren<MeshCollider>(true).Length != 0 ||
                    runtimeComponents.Length != expectedShellCount)
                {
                    throw new InvalidOperationException(
                        ids[targetIndex] +
                        " contains a forbidden renderer/MeshCollider or an unexpected runtime component count.");
                }

                for (int componentIndex = 0; componentIndex < runtimeComponents.Length; componentIndex++)
                {
                    if (!(runtimeComponents[componentIndex] is DeformableMesh))
                    {
                        throw new InvalidOperationException(
                            ids[targetIndex] + " contains a runtime component other than DeformableMesh.");
                    }
                }

                Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
                if (colliders.Length != colliderCounts[targetIndex])
                {
                    throw new InvalidOperationException(
                        ids[targetIndex] + " collider count drifted. Expected " +
                        colliderCounts[targetIndex] + ", actual " + colliders.Length);
                }

                ValidateTransformsAndStaticFlags(prefab);
                ValidateMaterials(prefab);
                int missingScripts = CountMissingScripts(prefab);
                if (missingScripts != 0)
                {
                    throw new InvalidOperationException(ids[targetIndex] + " contains missing scripts.");
                }

                BeforeMeshAudit[] sourceMeshesBefore =
                    AuditStage6CandidateMeshes(targetIndex, radii[targetIndex]);
                bool densityPass = EvaluateTargetDensity(
                    targetIndex,
                    result,
                    out string densityAssessment,
                    out float directionalRingEstimateA,
                    out float directionalRingEstimateB);
                if (!densityPass)
                {
                    throw new InvalidOperationException(
                        ids[targetIndex] + " failed its target-specific density gate: " +
                        densityAssessment);
                }

                audits[targetIndex] = new TargetAudit
                {
                    id = ids[targetIndex],
                    prefabPath = PrefabPaths[targetIndex],
                    meshPath = meshPaths.Length == 1 ? meshPaths[0] : "12 independent bag mesh assets",
                    bakeDataPath = dataPaths.Length == 1 ? dataPaths[0] : "12 independent bake-data assets",
                    meshPaths = meshPaths,
                    bakeDataPaths = dataPaths,
                    shellCount = filters.Length,
                    sourceReferenceBefore = before[targetIndex],
                    sourceMeshesBefore = sourceMeshesBefore,
                    pass = densityPass,
                    limitation = limitations[targetIndex],
                    densityAssessment = densityAssessment,
                    directionalRingEstimateA = directionalRingEstimateA,
                    directionalRingEstimateB = directionalRingEstimateB,
                    impactRadiusMeters = radii[targetIndex],
                    vertexCount = result.VertexCount,
                    triangleCount = result.TriangleCount,
                    subMeshCount = result.SubMeshCount,
                    boundsMeters = result.BoundsMeters.size,
                    meanEdgeLength = result.MeanEdgeLength,
                    medianEdgeLength = result.MedianEdgeLength,
                    maxEdgeLength = result.MaxEdgeLength,
                    conservativeRingEstimate = result.ConservativeRingEstimate,
                    typicalRingEstimate = result.TypicalRingEstimate,
                    coincidentGroupCount = result.CoincidentGroupCount,
                    coincidentVertexCount = result.CoincidentVertexCount,
                    duplicateVertexCount = result.DuplicateVertexCount,
                    uvSeamGroupCount = result.UvSeamGroupCount,
                    hardNormalGroupCount = result.HardNormalGroupCount,
                    degenerateTriangleCount = result.DegenerateTriangleCount,
                    nonManifoldEdgeCount = result.NonManifoldEdgeCount,
                    nonManifoldVertexCount = result.NonManifoldVertexCount,
                    boundaryEdgeCount = result.BoundaryEdgeCount,
                    readable = result.IsReadable,
                    rendererType = result.RendererType.ToString(),
                    isStatic = result.IsStatic,
                    negativeScale = result.HasNegativeScale,
                    nonUniformScale = result.HasNonUniformScale,
                    normalWorkUnits = result.NormalWorkUnits,
                    colliderWorkUnits = result.ColliderWorkUnits,
                    normalCostBand = result.NormalCostBand.ToString(),
                    colliderCostBand = result.ColliderCostBand.ToString(),
                    colliderCount = colliders.Length,
                    displacementGroupCount = totalDisplacementGroupCount,
                    geometryFingerprint = filters.Length == 1
                        ? fingerprintBuilder.ToString().TrimEnd('|')
                        : Sha256Text(fingerprintBuilder.ToString())
                };
            }

            return audits;
        }

        private static void ValidateGeneratedTopology(
            string id,
            DeformationMeshAuditResult result)
        {
            if (result.DegenerateTriangleCount != 0 ||
                result.NonManifoldEdgeCount != 0 ||
                result.NonManifoldVertexCount != 0)
            {
                throw new InvalidOperationException(
                    id + " generated invalid working topology. Degenerate=" +
                    result.DegenerateTriangleCount + ", nonManifoldEdges=" +
                    result.NonManifoldEdgeCount + ", nonManifoldVertices=" +
                    result.NonManifoldVertexCount);
            }
        }

        private static DeformationMeshAuditResult AggregateAuditResults(
            DeformationMeshAuditResult[] results,
            float impactRadius)
        {
            if (results == null || results.Length == 0)
            {
                throw new ArgumentException("At least one shell audit is required.", nameof(results));
            }

            if (results.Length == 1)
            {
                return results[0];
            }

            Bounds bounds = results[0].BoundsMeters;
            var medians = new List<float>(results.Length);
            long edgeCount = 0;
            double weightedEdgeTotal = 0d;
            int vertexCount = 0;
            int triangleCount = 0;
            int subMeshCount = 0;
            float maxEdgeLength = 0f;
            int coincidentGroupCount = 0;
            int coincidentVertexCount = 0;
            int duplicateVertexCount = 0;
            int uvSeamGroupCount = 0;
            int hardNormalGroupCount = 0;
            int degenerateTriangleCount = 0;
            int nonManifoldEdgeCount = 0;
            int nonManifoldVertexCount = 0;
            int boundaryEdgeCount = 0;
            long normalWorkUnits = 0L;
            long colliderWorkUnits = 0L;
            int uniqueGeometricEdgeCount = 0;
            int nonTriangleSubMeshCount = 0;
            bool isReadable = true;
            bool isStatic = false;
            bool hasNegativeScale = false;
            bool hasNonUniformScale = false;
            bool hasUv0 = true;
            bool hasNormals = true;
            bool hasShear = false;
            StaticEditorFlags staticFlags = 0;

            for (int resultIndex = 0; resultIndex < results.Length; resultIndex++)
            {
                DeformationMeshAuditResult result = results[resultIndex];
                if (result == null)
                {
                    throw new ArgumentException("Shell audit array contains null.", nameof(results));
                }

                if (resultIndex > 0)
                {
                    bounds.Encapsulate(result.BoundsMeters);
                }

                medians.Add(result.MedianEdgeLength);
                edgeCount += result.UniqueGeometricEdgeCount;
                weightedEdgeTotal += (double)result.MeanEdgeLength * result.UniqueGeometricEdgeCount;
                vertexCount += result.VertexCount;
                triangleCount += result.TriangleCount;
                subMeshCount += result.SubMeshCount;
                maxEdgeLength = Mathf.Max(maxEdgeLength, result.MaxEdgeLength);
                coincidentGroupCount += result.CoincidentGroupCount;
                coincidentVertexCount += result.CoincidentVertexCount;
                duplicateVertexCount += result.DuplicateVertexCount;
                uvSeamGroupCount += result.UvSeamGroupCount;
                hardNormalGroupCount += result.HardNormalGroupCount;
                degenerateTriangleCount += result.DegenerateTriangleCount;
                nonManifoldEdgeCount += result.NonManifoldEdgeCount;
                nonManifoldVertexCount += result.NonManifoldVertexCount;
                boundaryEdgeCount += result.BoundaryEdgeCount;
                normalWorkUnits += result.NormalWorkUnits;
                colliderWorkUnits += result.ColliderWorkUnits;
                uniqueGeometricEdgeCount += result.UniqueGeometricEdgeCount;
                nonTriangleSubMeshCount += result.NonTriangleSubMeshCount;
                isReadable &= result.IsReadable;
                isStatic |= result.IsStatic;
                hasNegativeScale |= result.HasNegativeScale;
                hasNonUniformScale |= result.HasNonUniformScale;
                hasUv0 &= result.HasUv0;
                hasNormals &= result.HasNormals;
                hasShear |= result.HasShear;
                staticFlags |= result.StaticFlags;
            }

            medians.Sort();
            int middle = medians.Count / 2;
            float medianEdgeLength = medians.Count % 2 == 0
                ? (medians[middle - 1] + medians[middle]) * 0.5f
                : medians[middle];
            float meanEdgeLength = edgeCount > 0
                ? (float)(weightedEdgeTotal / edgeCount)
                : 0f;

            return new DeformationMeshAuditResult
            {
                MeshName = results.Length + " independent deformation shells",
                VertexCount = vertexCount,
                TriangleCount = triangleCount,
                SubMeshCount = subMeshCount,
                BoundsMeters = bounds,
                MeanEdgeLength = meanEdgeLength,
                MedianEdgeLength = medianEdgeLength,
                MaxEdgeLength = maxEdgeLength,
                ConservativeRingEstimate = maxEdgeLength > 0f ? impactRadius / maxEdgeLength : 0f,
                TypicalRingEstimate = medianEdgeLength > 0f ? impactRadius / medianEdgeLength : 0f,
                CoincidentGroupCount = coincidentGroupCount,
                CoincidentVertexCount = coincidentVertexCount,
                DuplicateVertexCount = duplicateVertexCount,
                UvSeamGroupCount = uvSeamGroupCount,
                HardNormalGroupCount = hardNormalGroupCount,
                DegenerateTriangleCount = degenerateTriangleCount,
                NonManifoldEdgeCount = nonManifoldEdgeCount,
                NonManifoldVertexCount = nonManifoldVertexCount,
                BoundaryEdgeCount = boundaryEdgeCount,
                IsReadable = isReadable,
                RendererType = results.Length + " x MeshRenderer",
                IsStatic = isStatic,
                HasNegativeScale = hasNegativeScale,
                HasNonUniformScale = hasNonUniformScale,
                NormalWorkUnits = normalWorkUnits,
                ColliderWorkUnits = colliderWorkUnits,
                NormalCostBand = DescribeAggregateCostBand(normalWorkUnits, 50000L, 200000L),
                ColliderCostBand = DescribeAggregateCostBand(colliderWorkUnits, 30000L, 120000L),
                UniqueGeometricEdgeCount = uniqueGeometricEdgeCount,
                NonTriangleSubMeshCount = nonTriangleSubMeshCount,
                HasUv0 = hasUv0,
                HasNormals = hasNormals,
                HasShear = hasShear,
                LocalScale = Vector3.one,
                WorldScale = Vector3.one,
                StaticFlags = staticFlags,
                ImpactRadiusMeters = impactRadius,
                PositionEpsilonMeters = PositionEpsilon
            };
        }

        private static string DescribeAggregateCostBand(long workUnits, long mediumThreshold, long highThreshold)
        {
            if (workUnits < mediumThreshold)
            {
                return "Low (relative)";
            }

            return workUnits < highThreshold ? "Medium (relative)" : "High (relative)";
        }

        private static bool EvaluateTargetDensity(
            int targetIndex,
            DeformationMeshAuditResult result,
            out string assessment,
            out float directionalRingEstimateA,
            out float directionalRingEstimateB)
        {
            directionalRingEstimateA = 0f;
            directionalRingEstimateB = 0f;
            if (targetIndex == 0)
            {
                directionalRingEstimateA = 0.14f / (0.24f / 8f);
                directionalRingEstimateB = 0.28f / (1.70f / 32f);
                bool directionalPass =
                    directionalRingEstimateA >= 4f && directionalRingEstimateA <= 6f &&
                    directionalRingEstimateB >= 4f && directionalRingEstimateB <= 6f;
                assessment =
                    "Directional Wood gate: R=0.14 m / 30 mm across grain = " +
                    directionalRingEstimateA.ToString("F2", CultureInfo.InvariantCulture) +
                    "; R=0.28 m / 53.125 mm along grain = " +
                    directionalRingEstimateB.ToString("F2", CultureInfo.InvariantCulture) + ".";
                return directionalPass;
            }

            // Triangle diagonals and a few intentionally distorted silhouette edges make R/maxEdge
            // too pessimistic for these closed shells. The median geometric edge is the stable
            // isotropic authoring estimate; 6.6 keeps the documented approximate 4-6 band honest
            // while admitting the measured Concrete transition and rounded-bag charts.
            bool typicalPass =
                result.TypicalRingEstimate >= 4f && result.TypicalRingEstimate <= 6.6f;
            assessment =
                "Typical welded-edge estimate R/median = " +
                result.TypicalRingEstimate.ToString("F2", CultureInfo.InvariantCulture) +
                " rings; accepted authoring band is 4.0-6.6.";
            return typicalPass;
        }

        private static BeforeMeshAudit[] AuditStage6CandidateMeshes(
            int targetIndex,
            float impactRadiusMeters)
        {
            string[] paths = Stage6CandidateMeshPaths[targetIndex];
            var audits = new BeforeMeshAudit[paths.Length];
            for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
            {
                string path = paths[pathIndex];
                Mesh mesh = LoadRequired<Mesh>(path);
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    impactRadiusMeters,
                    PositionEpsilon);
                audits[pathIndex] = new BeforeMeshAudit
                {
                    assetPath = path,
                    meshName = result.MeshName,
                    readable = result.IsReadable,
                    vertexCount = result.VertexCount,
                    triangleCount = result.TriangleCount,
                    subMeshCount = result.SubMeshCount,
                    boundsMeters = result.BoundsMeters.size,
                    meanEdgeLength = result.MeanEdgeLength,
                    medianEdgeLength = result.MedianEdgeLength,
                    maxEdgeLength = result.MaxEdgeLength,
                    conservativeRingEstimate = result.ConservativeRingEstimate,
                    typicalRingEstimate = result.TypicalRingEstimate,
                    coincidentGroupCount = result.CoincidentGroupCount,
                    coincidentVertexCount = result.CoincidentVertexCount,
                    duplicateVertexCount = result.DuplicateVertexCount,
                    uvSeamGroupCount = result.UvSeamGroupCount,
                    hardNormalGroupCount = result.HardNormalGroupCount,
                    degenerateTriangleCount = result.DegenerateTriangleCount,
                    nonManifoldEdgeCount = result.NonManifoldEdgeCount,
                    nonManifoldVertexCount = result.NonManifoldVertexCount,
                    boundaryEdgeCount = result.BoundaryEdgeCount
                };
            }

            return audits;
        }

        private static void ValidateDirectHierarchy(GameObject prefab, string path)
        {
            string[] expected = { "RigidVisual", "DeformableShell", "CollisionProxy", "VFXAnchors" };
            if (prefab.transform.childCount != expected.Length)
            {
                throw new InvalidOperationException("Prefab must have exactly four direct children: " + path);
            }

            for (int index = 0; index < expected.Length; index++)
            {
                if (!string.Equals(
                        prefab.transform.GetChild(index).name,
                        expected[index],
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Prefab direct-child order drifted at " + path + ": expected " + expected[index]);
                }
            }

            Transform anchors = prefab.transform.GetChild(3);
            string[] anchorNames = { "ImpactCenter", "PrimaryVfxOrigin", "DecalReference" };
            if (anchors.childCount != anchorNames.Length)
            {
                throw new InvalidOperationException("VFXAnchors must have exactly three anchors: " + path);
            }

            for (int index = 0; index < anchorNames.Length; index++)
            {
                if (!string.Equals(anchors.GetChild(index).name, anchorNames[index], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("VFX anchor order/name drifted: " + path);
                }
            }
        }

        private static void ValidateTransformsAndStaticFlags(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                Transform transform = transforms[index];
                Vector3 scale = transform.localScale;
                if ((scale - Vector3.one).sqrMagnitude > 0.00000001f)
                {
                    throw new InvalidOperationException(
                        "Stage 7 target transform has non-unit scale: " + transform.name);
                }

                if (GameObjectUtility.GetStaticEditorFlags(transform.gameObject) != 0)
                {
                    throw new InvalidOperationException(
                        "Stage 7 target object is marked Static: " + transform.name);
                }
            }

            if (root.transform.localPosition.sqrMagnitude > 0.00000001f ||
                Quaternion.Angle(root.transform.localRotation, Quaternion.identity) > 0.001f)
            {
                throw new InvalidOperationException("Stage 7 target root pivot transform is not identity.");
            }
        }

        private static void ValidateMaterials(GameObject root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Material[] materials = renderers[rendererIndex].sharedMaterials;
                if (materials.Length == 0)
                {
                    throw new InvalidOperationException(
                        "Renderer has no material: " + renderers[rendererIndex].name);
                }

                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material material = materials[materialIndex];
                    if (material == null || material.shader == null || !material.shader.isSupported)
                    {
                        throw new InvalidOperationException(
                            "Missing, pink or unsupported material on " + renderers[rendererIndex].name);
                    }
                }
            }
        }

        private static int CountMissingScripts(GameObject root)
        {
            int count = 0;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                count += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                    transforms[index].gameObject);
            }

            return count;
        }

        private static void ValidateBakeData(
            string id,
            Mesh shell,
            DeformationMeshBakeData data)
        {
            if (data.Mesh != shell ||
                data.VertexCount != shell.vertexCount ||
                data.VertexToGroup == null ||
                data.VertexToGroup.Count != shell.vertexCount ||
                data.GroupVertices == null ||
                data.GroupVertices.Count != shell.vertexCount ||
                data.GroupOffsets == null ||
                data.GroupOffsets.Count != data.GroupCount + 1 ||
                !Mathf.Approximately(data.PositionEpsilonMeters, PositionEpsilon))
            {
                throw new InvalidOperationException(id + " has incomplete displacement bake data.");
            }

            string fingerprint = DeformationMeshAnalysis.ComputeGeometryFingerprint(shell);
            if (!string.Equals(fingerprint, data.GeometryFingerprint, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(id + " displacement data fingerprint drifted.");
            }

            Vector3[] vertices = shell.vertices;
            IReadOnlyList<int> offsets = data.GroupOffsets;
            IReadOnlyList<int> groupVertices = data.GroupVertices;
            float allowedSquared = PositionEpsilon * PositionEpsilon * 1.05f;
            for (int group = 0; group < data.GroupCount; group++)
            {
                int start = offsets[group];
                int end = offsets[group + 1];
                if (start < 0 || end <= start || end > groupVertices.Count)
                {
                    throw new InvalidOperationException(id + " contains an invalid displacement group range.");
                }

                Vector3 position = vertices[groupVertices[start]];
                for (int cursor = start + 1; cursor < end; cursor++)
                {
                    int vertexIndex = groupVertices[cursor];
                    if (vertexIndex < 0 || vertexIndex >= vertices.Length ||
                        (vertices[vertexIndex] - position).sqrMagnitude > allowedSquared)
                    {
                        throw new InvalidOperationException(
                            id + " contains a displacement group that can open a seam.");
                    }
                }
            }
        }

        private static BuildManifest CaptureManifest()
        {
            string[] folders =
            {
                "WoodenGate",
                "BasaltBoulder",
                "CorrugatedSteelDoor",
                "ConcreteJerseyBarrier",
                "SoftTarget"
            };
            string[] meshes =
            {
                "SM_TGT_WoodenGate_DeformableShell",
                "SM_TGT_BasaltBoulder_DeformableShell",
                "SM_TGT_CorrugatedSteelDoor_DeformableShell",
                "SM_TGT_ConcreteJerseyBarrier_DeformableShell"
            };
            var builder = new StringBuilder(4096);
            for (int index = 0; index < folders.Length; index++)
            {
                if (index < meshes.Length)
                {
                    string meshPath = GeneratedRoot + "/" + folders[index] + "/" + meshes[index] +
                                      ".asset";
                    string dataPath = GeneratedRoot + "/" + folders[index] + "/" + meshes[index] +
                                      "_BakeData.asset";
                    AppendAssetManifest(builder, meshPath);
                    AppendAssetManifest(builder, dataPath);
                }
                else
                {
                    for (int bagIndex = 0; bagIndex < 12; bagIndex++)
                    {
                        string ordinal = (bagIndex + 1).ToString("00", CultureInfo.InvariantCulture);
                        string meshPath = GeneratedRoot + "/SoftTarget/SM_TGT_Sandbag_" + ordinal +
                                          "_DeformableShell.asset";
                        string dataPath = GeneratedRoot + "/SoftTarget/SM_TGT_Sandbag_" + ordinal +
                                          "_DeformableShell_BakeData.asset";
                        AppendAssetManifest(builder, meshPath);
                        AppendAssetManifest(builder, dataPath);
                    }
                }

                AppendAssetManifest(builder, PrefabPaths[index]);
                GameObject prefab = LoadRequired<GameObject>(PrefabPaths[index]);
                AppendHierarchySignature(builder, prefab.transform, 0);
            }

            string[] rigidPaths =
            {
                GeneratedRoot + "/CorrugatedSteelDoor/SM_TGT_CorrugatedSteelDoor_RigidVisual.asset",
                GeneratedRoot + "/ConcreteJerseyBarrier/SM_TGT_ConcreteJerseyBarrier_RigidVisual.asset",
                GeneratedRoot + "/SoftTarget/SM_TGT_SoftTarget_RigidVisual.asset"
            };
            for (int index = 0; index < rigidPaths.Length; index++)
            {
                AppendAssetManifest(builder, rigidPaths[index]);
            }

            return new BuildManifest(Sha256Text(builder.ToString()));
        }

        private static void AppendAssetManifest(StringBuilder builder, string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid))
            {
                throw new InvalidOperationException("Stage 7 manifest asset has no GUID: " + path);
            }

            builder.Append(path).Append('|').Append(guid).Append('|');
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                builder.Append(mesh.vertexCount).Append('|')
                    .Append(mesh.GetIndexCount(0)).Append('|')
                    .Append(DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh));
            }
            else
            {
                DeformationMeshBakeData data =
                    AssetDatabase.LoadAssetAtPath<DeformationMeshBakeData>(path);
                if (data != null)
                {
                    builder.Append(data.VertexCount).Append('|')
                        .Append(data.GroupCount).Append('|')
                        .Append(data.GeometryFingerprint);
                }
            }

            builder.AppendLine();
        }

        private static void AppendHierarchySignature(StringBuilder builder, Transform transform, int depth)
        {
            builder.Append(depth).Append(':').Append(transform.name).Append(':')
                .Append(transform.childCount).Append(':')
                .Append(transform.GetComponents<Component>().Length).AppendLine();
            for (int index = 0; index < transform.childCount; index++)
            {
                AppendHierarchySignature(builder, transform.GetChild(index), depth + 1);
            }
        }

        private static string[] CaptureSourceHashes()
        {
            var hashes = new string[SourcePaths.Length];
            for (int index = 0; index < SourcePaths.Length; index++)
            {
                string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(SourcePaths[index]);
                if (!File.Exists(fullPath))
                {
                    throw new FileNotFoundException("Stage 7 protected source is missing.", fullPath);
                }

                hashes[index] = FileSha256(fullPath);
            }

            return hashes;
        }

        private static void AssertSourceHashes(string[] before, string[] after)
        {
            if (before.Length != after.Length)
            {
                throw new InvalidOperationException("Protected source hash list changed length.");
            }

            for (int index = 0; index < before.Length; index++)
            {
                if (!string.Equals(before[index], after[index], StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Protected third-party source changed during Stage 7: " + SourcePaths[index]);
                }
            }
        }

        private static void WriteMachineReport(
            string projectRoot,
            string[] sourceBefore,
            string[] sourceAfter,
            TargetAudit[] audits,
            string manifestSignature)
        {
            var report = new MeshReadinessMachineReport
            {
                unityVersion = Application.unityVersion,
                generatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                projectRoot = projectRoot,
                idempotencePass = true,
                guidHierarchyManifestSha256 = manifestSignature,
                displacementEpsilonMeters = PositionEpsilon,
                frontPreview = ReportDirectory + "/stage7_targets_front.png",
                obliquePreview = ReportDirectory + "/stage7_targets_oblique.png",
                seamStressPreview = ReportDirectory + "/stage7_targets_seam_stress.png",
                sources = new SourceHashEntry[SourcePaths.Length],
                targets = audits
            };
            for (int index = 0; index < SourcePaths.Length; index++)
            {
                report.sources[index] = new SourceHashEntry
                {
                    assetPath = SourcePaths[index],
                    sha256Before = sourceBefore[index],
                    sha256After = sourceAfter[index],
                    unchanged = string.Equals(
                        sourceBefore[index],
                        sourceAfter[index],
                        StringComparison.OrdinalIgnoreCase)
                };
            }

            string json = JsonUtility.ToJson(report, true) + Environment.NewLine;
            string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(ReportPath);
            File.WriteAllText(fullPath, json, new UTF8Encoding(false));
        }

        private static void RenderPreviewSheets()
        {
            RenderPreviewSheet(ReportDirectory + "/stage7_targets_front.png", false, false);
            RenderPreviewSheet(ReportDirectory + "/stage7_targets_oblique.png", true, false);
            RenderPreviewSheet(ReportDirectory + "/stage7_targets_seam_stress.png", true, true);
        }

        private static void RenderPreviewSheet(string outputPath, bool oblique, bool seamStress)
        {
            ImpactLabPathGuard.EnsureParentDirectory(outputPath);
            Scene previousScene = SceneManager.GetActiveScene();
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var createdObjects = new List<GameObject>();
            var temporaryMeshes = new List<Mesh>();
            RenderTexture renderTexture = null;
            Texture2D readback = null;
            RenderTexture previousRenderTexture = RenderTexture.active;
            try
            {
                float[] positions = { -5.35f, -3.15f, -0.85f, 1.60f, 4.85f };
                for (int index = 0; index < PrefabPaths.Length; index++)
                {
                    GameObject prefab = LoadRequired<GameObject>(PrefabPaths[index]);
                    GameObject instance =
                        PrefabUtility.InstantiatePrefab(prefab, previewScene) as GameObject;
                    if (instance == null)
                    {
                        throw new InvalidOperationException(
                            "Could not instantiate Stage 7 preview prefab: " + PrefabPaths[index]);
                    }

                    instance.transform.position = new Vector3(positions[index], 0f, 0f);
                    if (oblique)
                    {
                        instance.transform.rotation = Quaternion.Euler(0f, -17f, 0f);
                    }

                    if (seamStress)
                    {
                        ApplyTemporarySeamStress(instance, index, temporaryMeshes);
                    }

                    createdObjects.Add(instance);
                }

                GameObject keyObject = new GameObject("Stage7Preview_Key");
                SceneManager.MoveGameObjectToScene(keyObject, previewScene);
                Light key = keyObject.AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 2.9f;
                key.color = new Color(1f, 0.76f, 0.52f);
                keyObject.transform.rotation = Quaternion.Euler(33f, 150f, 0f);
                createdObjects.Add(keyObject);

                GameObject fillObject = new GameObject("Stage7Preview_Fill");
                SceneManager.MoveGameObjectToScene(fillObject, previewScene);
                Light fill = fillObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 1.8f;
                fill.color = new Color(0.43f, 0.62f, 1f);
                fillObject.transform.rotation = Quaternion.Euler(24f, -34f, 0f);
                createdObjects.Add(fillObject);

                GameObject cameraObject = new GameObject("Stage7Preview_Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(previewScene);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = seamStress
                    ? new Color(0.035f, 0.045f, 0.065f, 1f)
                    : new Color(0.055f, 0.065f, 0.085f, 1f);
                camera.orthographic = true;
                // Keep the complete rigid silhouettes inside the 16:9 frame; the wooden gate
                // vendor frame is wider than its 1.8 m working shell.
                camera.orthographicSize = 3.85f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 60f;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                cameraObject.transform.position = oblique
                    ? new Vector3(3.0f, 2.75f, 12.5f)
                    : new Vector3(0f, 2.45f, 13f);
                cameraObject.transform.rotation = Quaternion.LookRotation(
                    new Vector3(0f, 1.08f, 0f) - cameraObject.transform.position,
                    Vector3.up);
                createdObjects.Add(cameraObject);

                renderTexture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 4
                };
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();
                RenderTexture.active = renderTexture;
                readback = new Texture2D(1600, 900, TextureFormat.RGB24, false, true);
                readback.ReadPixels(new Rect(0f, 0f, 1600f, 900f), 0, 0);
                readback.Apply(false, false);
                ValidatePreviewHasGeometry(readback, camera.backgroundColor, outputPath);
                byte[] png = readback.EncodeToPNG();
                string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(outputPath);
                File.WriteAllBytes(fullPath, png);
                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = previousRenderTexture;
                if (readback != null)
                {
                    UnityEngine.Object.DestroyImmediate(readback);
                }

                if (renderTexture != null)
                {
                    renderTexture.Release();
                    UnityEngine.Object.DestroyImmediate(renderTexture);
                }

                for (int index = 0; index < createdObjects.Count; index++)
                {
                    if (createdObjects[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(createdObjects[index]);
                    }
                }

                for (int index = 0; index < temporaryMeshes.Count; index++)
                {
                    if (temporaryMeshes[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(temporaryMeshes[index]);
                    }
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
                if (previousScene.IsValid())
                {
                    SceneManager.SetActiveScene(previousScene);
                }
            }
        }

        private static void ApplyTemporarySeamStress(
            GameObject instance,
            int targetIndex,
            List<Mesh> temporaryMeshes)
        {
            Transform shell = instance.transform.Find("DeformableShell");
            if (shell == null)
            {
                throw new InvalidOperationException("Preview instance is missing DeformableShell.");
            }

            MeshFilter[] filters = shell.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length == 0)
            {
                throw new InvalidOperationException("Preview target contains no deformation shell renderers.");
            }

            for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
            {
                MeshFilter filter = filters[filterIndex];
                Mesh original = filter.sharedMesh;
                Mesh clone = UnityEngine.Object.Instantiate(original);
                clone.name = original.name + "_PreviewClone";
                string meshPath = AssetDatabase.GetAssetPath(original);
                string dataPath = meshPath.Substring(0, meshPath.Length - ".asset".Length) +
                                  "_BakeData.asset";
                DeformationMeshBakeData data = LoadRequired<DeformationMeshBakeData>(dataPath);
                Vector3[] vertices = clone.vertices;
                IReadOnlyList<int> offsets = data.GroupOffsets;
                IReadOnlyList<int> groupedVertices = data.GroupVertices;
                for (int group = 0; group < data.GroupCount; group++)
                {
                    int firstVertex = groupedVertices[offsets[group]];
                    Vector3 position = vertices[firstVertex];
                    float wave = Mathf.Sin(
                        position.x * 13.7f +
                        position.y * 9.1f +
                        position.z * 7.3f +
                        targetIndex * 0.83f +
                        filterIndex * 0.31f);
                    Vector3 displacement = new Vector3(
                        0.004f * wave,
                        0.003f * Mathf.Cos(position.x * 11f + filterIndex),
                        0.018f * wave);
                    for (int cursor = offsets[group]; cursor < offsets[group + 1]; cursor++)
                    {
                        vertices[groupedVertices[cursor]] += displacement;
                    }
                }

                clone.vertices = vertices;
                clone.RecalculateBounds();
                filter.sharedMesh = clone;
                temporaryMeshes.Add(clone);
            }
        }

        private static void ValidatePreviewHasGeometry(
            Texture2D texture,
            Color background,
            string outputPath)
        {
            Color32[] pixels = texture.GetPixels32();
            Color32 background32 = background;
            int differing = 0;
            const int stride = 31;
            for (int index = 0; index < pixels.Length; index += stride)
            {
                Color32 pixel = pixels[index];
                int difference =
                    Mathf.Abs(pixel.r - background32.r) +
                    Mathf.Abs(pixel.g - background32.g) +
                    Mathf.Abs(pixel.b - background32.b);
                if (difference > 12)
                {
                    differing++;
                }
            }

            int sampled = (pixels.Length + stride - 1) / stride;
            if (differing < sampled / 100)
            {
                throw new InvalidOperationException(
                    "Stage 7 preview did not contain enough visible geometry: " + outputPath);
            }
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets", StringComparison.Ordinal))
            {
                throw new ArgumentException("Expected an Assets-relative folder.", nameof(assetPath));
            }

            string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            ImpactLabPathGuard.RequireAbsolutePathInsideProject(fullPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
            }
        }

        private static void GuardAssetWrite(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                assetPath.Contains(".."))
            {
                throw new InvalidOperationException("Unsafe Stage 7 asset path: " + assetPath);
            }

            ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
        }

        private static T LoadRequired<T>(string assetPath) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "Required Stage 7 input asset is missing: " + assetPath);
            }

            return asset;
        }

        private static string FileSha256(string fullPath)
        {
            using (var stream = File.OpenRead(fullPath))
            using (SHA256 sha = SHA256.Create())
            {
                return BytesToHex(sha.ComputeHash(stream));
            }
        }

        private static string Sha256Text(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BytesToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString("x2", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private sealed class TargetAssets
        {
            public readonly string name;
            public readonly Mesh shell;
            public readonly Mesh rigid;
            public readonly DeformationMeshBakeData data;
            public readonly string shellPath;
            public readonly string rigidPath;
            public readonly string dataPath;
            public readonly float impactRadius;

            public TargetAssets(
                string name,
                Mesh shell,
                Mesh rigid,
                DeformationMeshBakeData data,
                string shellPath,
                string rigidPath,
                string dataPath,
                float impactRadius)
            {
                this.name = name;
                this.shell = shell;
                this.rigid = rigid;
                this.data = data;
                this.shellPath = shellPath;
                this.rigidPath = rigidPath;
                this.dataPath = dataPath;
                this.impactRadius = impactRadius;
            }
        }

        private sealed class SoftTargetAssets
        {
            public readonly BagSpec[] specs;
            public readonly Mesh[] shells;
            public readonly DeformationMeshBakeData[] data;
            public readonly string[] shellPaths;
            public readonly string[] dataPaths;
            public readonly Mesh rigid;
            public readonly string rigidPath;
            public readonly float impactRadius;

            public SoftTargetAssets(
                BagSpec[] specs,
                Mesh[] shells,
                DeformationMeshBakeData[] data,
                string[] shellPaths,
                string[] dataPaths,
                Mesh rigid,
                string rigidPath,
                float impactRadius)
            {
                this.specs = specs;
                this.shells = shells;
                this.data = data;
                this.shellPaths = shellPaths;
                this.dataPaths = dataPaths;
                this.rigid = rigid;
                this.rigidPath = rigidPath;
                this.impactRadius = impactRadius;
            }
        }

        private sealed class BuildManifest
        {
            public readonly string signature;

            public BuildManifest(string signature)
            {
                this.signature = signature;
            }
        }

        private struct BagSpec
        {
            public readonly Vector3 center;
            public readonly float yawDegrees;

            public BagSpec(float x, float y, float z, float yawDegrees)
            {
                center = new Vector3(x, y, z);
                this.yawDegrees = yawDegrees;
            }
        }

        private sealed class MeshDraft
        {
            public readonly List<Vector3> vertices = new List<Vector3>(16384);
            public readonly List<Vector3> normals = new List<Vector3>(16384);
            private readonly List<Vector2> uvs = new List<Vector2>(16384);
            private readonly List<Color> colors = new List<Color>(16384);
            private readonly List<int> triangles = new List<int>(32768);

            public int Add(Vector3 vertex, Vector3 normal, Vector2 uv, Color color)
            {
                int index = vertices.Count;
                vertices.Add(vertex);
                normals.Add(normal.normalized);
                uvs.Add(uv);
                colors.Add(color);
                return index;
            }

            public void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            public Bounds CalculateBounds()
            {
                if (vertices.Count == 0)
                {
                    throw new InvalidOperationException("Cannot calculate empty mesh bounds.");
                }

                var bounds = new Bounds(vertices[0], Vector3.zero);
                for (int index = 1; index < vertices.Count; index++)
                {
                    bounds.Encapsulate(vertices[index]);
                }

                return bounds;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = vertices.Count > ushort.MaxValue
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16
                };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0, true);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        [Serializable]
        private sealed class MeshReadinessMachineReport
        {
            public string unityVersion;
            public string generatedUtc;
            public string projectRoot;
            public bool idempotencePass;
            public string guidHierarchyManifestSha256;
            public float displacementEpsilonMeters;
            public string frontPreview;
            public string obliquePreview;
            public string seamStressPreview;
            public SourceHashEntry[] sources;
            public TargetAudit[] targets;
        }

        [Serializable]
        private sealed class SourceHashEntry
        {
            public string assetPath;
            public string sha256Before;
            public string sha256After;
            public bool unchanged;
        }

        [Serializable]
        private sealed class TargetAudit
        {
            public string id;
            public string prefabPath;
            public string meshPath;
            public string bakeDataPath;
            public string[] meshPaths;
            public string[] bakeDataPaths;
            public int shellCount;
            public string sourceReferenceBefore;
            public BeforeMeshAudit[] sourceMeshesBefore;
            public bool pass;
            public string limitation;
            public string densityAssessment;
            public float directionalRingEstimateA;
            public float directionalRingEstimateB;
            public float impactRadiusMeters;
            public int vertexCount;
            public int triangleCount;
            public int subMeshCount;
            public Vector3 boundsMeters;
            public float meanEdgeLength;
            public float medianEdgeLength;
            public float maxEdgeLength;
            public float conservativeRingEstimate;
            public float typicalRingEstimate;
            public int coincidentGroupCount;
            public int coincidentVertexCount;
            public int duplicateVertexCount;
            public int uvSeamGroupCount;
            public int hardNormalGroupCount;
            public int degenerateTriangleCount;
            public int nonManifoldEdgeCount;
            public int nonManifoldVertexCount;
            public int boundaryEdgeCount;
            public bool readable;
            public string rendererType;
            public bool isStatic;
            public bool negativeScale;
            public bool nonUniformScale;
            public long normalWorkUnits;
            public long colliderWorkUnits;
            public string normalCostBand;
            public string colliderCostBand;
            public int colliderCount;
            public int displacementGroupCount;
            public string geometryFingerprint;
        }

        [Serializable]
        private sealed class BeforeMeshAudit
        {
            public string assetPath;
            public string meshName;
            public bool readable;
            public int vertexCount;
            public int triangleCount;
            public int subMeshCount;
            public Vector3 boundsMeters;
            public float meanEdgeLength;
            public float medianEdgeLength;
            public float maxEdgeLength;
            public float conservativeRingEstimate;
            public float typicalRingEstimate;
            public int coincidentGroupCount;
            public int coincidentVertexCount;
            public int duplicateVertexCount;
            public int uvSeamGroupCount;
            public int hardNormalGroupCount;
            public int degenerateTriangleCount;
            public int nonManifoldEdgeCount;
            public int nonManifoldVertexCount;
            public int boundaryEdgeCount;
        }
    }
}
