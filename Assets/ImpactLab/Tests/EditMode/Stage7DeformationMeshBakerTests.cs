using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage7DeformationMeshBakerTests
    {
        private const string GeneratedMeshRoot =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes/";
        private const string TargetPrefabRoot = "Assets/ImpactLab/Prefabs/Targets";

        private static readonly string[] TargetPrefabPaths =
        {
            TargetPrefabRoot + "/TGT_WoodenGate_Candidate.prefab",
            TargetPrefabRoot + "/TGT_BasaltBoulder_Candidate.prefab",
            TargetPrefabRoot + "/TGT_CorrugatedSteelDoor_Candidate.prefab",
            TargetPrefabRoot + "/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            TargetPrefabRoot + "/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly int[] MinimumShellVertices = { 5000, 5000, 6000, 8000, 5800 };
        private static readonly int[] MaximumShellVertices = { 8000, 9000, 11000, 14000, 10000 };

        private static readonly SourceAssetRecord[] ProtectedSourceAssets =
        {
            new SourceAssetRecord(
                "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Models/large_castle_door_2k.fbx",
                "427686baf056d489120000b150c7fe6bbe59ed3b0e299d4f9a8ab2eb8c31c7d6",
                "da285131642b7909478c85ef255a3e6efd915f63453634886116e423ee75cf18"),
            new SourceAssetRecord(
                "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Models/boulder_01_2k.fbx",
                "b1125cd1e08a425fa89bc62b96279b40e9a921618e12bfbbe0d575cb78f53c95",
                "30315f991b74b1d11056b8aa0ca3c2d1fce59b158b4e03013c6d225d7b445883"),
            new SourceAssetRecord(
                "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Models/rollershutter_door_2k.fbx",
                "b47380af9bb0fdf287cb95e7963deb3de28791a07d193da88a25532be26ca30e",
                "28680811558b1fc7fd88c274d728dc3b7411cb73fa579147befc84c2450fce1a"),
            new SourceAssetRecord(
                "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Models/concrete_road_barrier_2k.fbx",
                "f6a9c2a0a7bc9cc22468f1eda214490b981a12ddc5cbcc2dc8af6c29a3db366e",
                "6257dd7da22c35ca9863edca1d7d5f70bb796f2ac974c7a3e16854ff834353e2"),
            new SourceAssetRecord(
                "Assets/ImpactLab/Art/ThirdParty/Quaternius/ToonShooterGameKit/Source/Models/SackTrench.fbx",
                "c38129f5f2805c9ee759faf3a2576deee71c6466e5f396a90234be9aec98f9b7",
                "65b6949a528dbc0f4bf83044d7b65a419bf6f1e9090b858cee62769c53e39274")
        };

        [Test]
        public void RegularGridReportsExactTopologyEdgeStatisticsAndRingEstimates()
        {
            Mesh mesh = CreateGridMesh(11, 11, 0.05f);
            try
            {
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    0.25f,
                    0.00001f);

                const float diagonal = 0.07071068f;
                float expectedMean = (220f * 0.05f + 100f * diagonal) / 320f;
                Vector3 boundsSize = GetBoundsSize(result.BoundsMeters);

                Assert.That(result.VertexCount, Is.EqualTo(121));
                Assert.That(result.TriangleCount, Is.EqualTo(200));
                Assert.That(result.SubMeshCount, Is.EqualTo(1));
                Assert.That(boundsSize.x, Is.EqualTo(0.5f).Within(0.00001f));
                Assert.That(boundsSize.y, Is.EqualTo(0.5f).Within(0.00001f));
                Assert.That(boundsSize.z, Is.EqualTo(0f).Within(0.00001f));
                Assert.That(result.MeanEdgeLength, Is.EqualTo(expectedMean).Within(0.00001f));
                Assert.That(result.MedianEdgeLength, Is.EqualTo(0.05f).Within(0.00001f));
                Assert.That(result.MaxEdgeLength, Is.EqualTo(diagonal).Within(0.00001f));
                Assert.That(result.ConservativeRingEstimate, Is.EqualTo(0.25f / diagonal).Within(0.001f));
                Assert.That(result.TypicalRingEstimate, Is.EqualTo(5f).Within(0.001f));
                Assert.That(result.CoincidentGroupCount, Is.Zero);
                Assert.That(result.DegenerateTriangleCount, Is.Zero);
                Assert.That(result.NonManifoldEdgeCount, Is.Zero);
                Assert.That(result.BoundaryEdgeCount, Is.EqualTo(40));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void CoincidentUvSeamWithHardNormalsIsGroupedWithoutWeldingArtisticData()
        {
            Mesh mesh = CreateUvSeamMesh();
            Vector3[] originalNormals = mesh.normals;
            Vector2[] originalUv = mesh.uv;
            int[] originalTriangles = mesh.triangles;
            try
            {
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    0.2f,
                    0.00001f);

                Assert.That(result.CoincidentGroupCount, Is.EqualTo(1));
                Assert.That(result.CoincidentVertexCount, Is.EqualTo(2));
                Assert.That(result.DuplicateVertexCount, Is.EqualTo(1));
                Assert.That(result.UvSeamGroupCount, Is.EqualTo(1));
                Assert.That(result.HardNormalGroupCount, Is.EqualTo(1));
                AssertVector3SequencesEqual(originalNormals, mesh.normals, 0f);
                AssertVector2SequencesEqual(originalUv, mesh.uv, 0f);
                CollectionAssert.AreEqual(originalTriangles, mesh.triangles);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void DegenerateAndNonManifoldTrianglesAreReportedSeparately()
        {
            Mesh mesh = CreateDegenerateNonManifoldMesh();
            try
            {
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    0.2f,
                    0.00001f);

                Assert.That(result.TriangleCount, Is.EqualTo(4));
                Assert.That(result.DegenerateTriangleCount, Is.EqualTo(1));
                Assert.That(result.NonManifoldEdgeCount, Is.EqualTo(1));
                Assert.That(result.NonManifoldVertexCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void SameDirectionSharedEdgeIsReportedAsSuspiciousNonManifold()
        {
            Mesh mesh = CreateSameDirectionSharedEdgeMesh();
            try
            {
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    0.2f,
                    0.00001f);

                Assert.That(result.DegenerateTriangleCount, Is.Zero);
                Assert.That(result.NonManifoldEdgeCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void DisconnectedTriangleFansAtOnePositionAreReportedAsNonManifoldVertex()
        {
            Mesh mesh = CreateBowTieVertexMesh();
            try
            {
                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    mesh,
                    0.2f,
                    0.00001f);

                Assert.That(result.DegenerateTriangleCount, Is.Zero);
                Assert.That(result.NonManifoldEdgeCount, Is.Zero);
                Assert.That(result.NonManifoldVertexCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void MeshFilterContextReportsWorldMeterBoundsAndUnsafeScale()
        {
            Mesh mesh = CreateGridMesh(11, 11, 0.05f);
            var gameObject = new GameObject("Stage7 Transform Audit Fixture");
            try
            {
                MeshFilter filter = gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                gameObject.AddComponent<MeshRenderer>();
                gameObject.transform.localScale = new Vector3(-2f, 1f, 0.5f);

                DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                    filter,
                    0.25f,
                    0.00001f);
                Vector3 boundsSize = GetBoundsSize(result.BoundsMeters);

                Assert.That(boundsSize.x, Is.EqualTo(1f).Within(0.00001f));
                Assert.That(boundsSize.y, Is.EqualTo(0.5f).Within(0.00001f));
                Assert.That(boundsSize.z, Is.EqualTo(0f).Within(0.00001f));
                Assert.That(result.RendererType, Is.EqualTo("MeshRenderer"));
                Assert.That(result.IsStatic, Is.False);
                Assert.That(result.HasNegativeScale, Is.True);
                Assert.That(result.HasNonUniformScale, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void DisplacementGroupsAreDeterministicAndCoverEveryVertexOnce()
        {
            Vector3[] positions = CreateGroupingFixturePositions();
            const float epsilon = 0.0001f;

            DisplacementGroupBuildResult first =
                DeformationMeshAnalysis.BuildDisplacementGroups(positions, epsilon);
            DisplacementGroupBuildResult second =
                DeformationMeshAnalysis.BuildDisplacementGroups(positions, epsilon);

            Assert.That(first.GroupCount, Is.EqualTo(4));
            AssertIntSequencesEqual(first.VertexToGroup, second.VertexToGroup);
            AssertIntSequencesEqual(first.GroupOffsets, second.GroupOffsets);
            AssertIntSequencesEqual(first.GroupVertices, second.GroupVertices);
            AssertGroupCoverage(first, positions.Length);

            Assert.That(first.VertexToGroup[0], Is.EqualTo(first.VertexToGroup[4]));
            Assert.That(first.VertexToGroup[1], Is.EqualTo(first.VertexToGroup[2]));
            Assert.That(first.VertexToGroup[1], Is.Not.EqualTo(first.VertexToGroup[5]));
        }

        [Test]
        public void EpsilonChainCannotMergeEndpointsFartherApartThanEpsilon()
        {
            const float epsilon = 0.001f;
            Vector3[] positions =
            {
                Vector3.zero,
                new Vector3(epsilon * 0.75f, 0f, 0f),
                new Vector3(epsilon * 1.50f, 0f, 0f)
            };

            DisplacementGroupBuildResult groups =
                DeformationMeshAnalysis.BuildDisplacementGroups(positions, epsilon);

            Assert.That(groups.GroupCount, Is.EqualTo(2));
            Assert.That(groups.VertexToGroup[0], Is.EqualTo(groups.VertexToGroup[1]));
            Assert.That(groups.VertexToGroup[0], Is.Not.EqualTo(groups.VertexToGroup[2]));
            AssertGroupCoverage(groups, positions.Length);
            AssertEveryGroupFitsEpsilon(groups, positions, epsilon);
        }

        [Test]
        public void SimulatedGroupDisplacementKeepsCoincidentPositionsTogether()
        {
            Vector3[] original = CreateGroupingFixturePositions();
            Vector3[] displaced = (Vector3[])original.Clone();
            const float epsilon = 0.0001f;
            DisplacementGroupBuildResult groups =
                DeformationMeshAnalysis.BuildDisplacementGroups(original, epsilon);

            for (int groupIndex = 0; groupIndex < groups.GroupCount; groupIndex++)
            {
                Vector3 delta = new Vector3(
                    0.015f * (groupIndex + 1),
                    -0.007f * groupIndex,
                    0.011f);
                int start = groups.GroupOffsets[groupIndex];
                int end = groups.GroupOffsets[groupIndex + 1];
                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    displaced[groups.GroupVertices[itemIndex]] += delta;
                }

                for (int left = start; left < end; left++)
                {
                    for (int right = left + 1; right < end; right++)
                    {
                        int leftVertex = groups.GroupVertices[left];
                        int rightVertex = groups.GroupVertices[right];
                        float before = Vector3.Distance(original[leftVertex], original[rightVertex]);
                        float after = Vector3.Distance(displaced[leftVertex], displaced[rightVertex]);
                        Assert.That(before, Is.LessThanOrEqualTo(epsilon));
                        Assert.That(after, Is.EqualTo(before).Within(0.0000001f));
                    }
                }
            }
        }

        [Test]
        public void PopulateBakeDataCopiesGroupsAndDoesNotMutateMeshGeometry()
        {
            Mesh mesh = CreateUvSeamMesh();
            DeformationMeshBakeData data =
                ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            try
            {
                const float epsilon = 0.00001f;
                const string sourceId = "TEST_SYNTHETIC_SEAM";
                string before = DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh);
                Vector3[] positions = mesh.vertices;
                DisplacementGroupBuildResult expected =
                    DeformationMeshAnalysis.BuildDisplacementGroups(positions, epsilon);

                DeformationMeshAnalysis.PopulateBakeData(data, mesh, sourceId, epsilon);

                Assert.That(data.Mesh, Is.SameAs(mesh));
                Assert.That(data.SourceId, Is.EqualTo(sourceId));
                Assert.That(data.PositionEpsilonMeters, Is.EqualTo(epsilon).Within(0.0000001f));
                Assert.That(data.GeometryFingerprint, Is.EqualTo(before));
                Assert.That(data.VertexCount, Is.EqualTo(mesh.vertexCount));
                Assert.That(data.GroupCount, Is.EqualTo(expected.GroupCount));
                AssertIntSequencesEqual(expected.VertexToGroup, data.VertexToGroup);
                AssertIntSequencesEqual(expected.GroupOffsets, data.GroupOffsets);
                AssertIntSequencesEqual(expected.GroupVertices, data.GroupVertices);
                Assert.That(DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh), Is.EqualTo(before));
                Assert.That(data.VertexToGroup, Is.Not.InstanceOf<int[]>());
                var mutableView = data.VertexToGroup as IList<int>;
                Assert.That(mutableView, Is.Not.Null);
                Assert.That(mutableView.IsReadOnly, Is.True);
                Assert.Throws<NotSupportedException>(() => mutableView[0] = 99);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(data);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ExactlyFiveProductionTargetPrefabsUseSafeShellAndProxyContracts()
        {
            AssertExactManagedPrefabSet();

            for (int pathIndex = 0; pathIndex < TargetPrefabPaths.Length; pathIndex++)
            {
                string path = TargetPrefabPaths[pathIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Assert.That(root, Is.Not.Null, path);
                try
                {
                    AssertIdentity(root.transform, path);
                    Assert.That(root.transform.childCount, Is.EqualTo(4), path);
                    Transform rigid = RequireDirectChild(root.transform, "RigidVisual", path);
                    Transform shell = RequireDirectChild(root.transform, "DeformableShell", path);
                    Transform collision = RequireDirectChild(root.transform, "CollisionProxy", path);
                    Transform vfxAnchors = RequireDirectChild(root.transform, "VFXAnchors", path);
                    AssertIdentity(rigid, path);
                    AssertIdentity(shell, path);
                    AssertIdentity(collision, path);
                    AssertIdentity(vfxAnchors, path);

                    Assert.That(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.Zero, path);
                    AssertShell(pathIndex, path, shell);
                    AssertCollisionProxy(path, collision);
                    AssertVfxAnchors(path, vfxAnchors);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        [Test]
        public void ProductionShellsMeetDirectionalOrTypicalDensityContracts()
        {
            float[] radii = { 0.20f, 0.19f, 0.32f, 0.22f, 0.25f };
            for (int targetIndex = 0; targetIndex < TargetPrefabPaths.Length; targetIndex++)
            {
                string path = TargetPrefabPaths[targetIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Assert.That(root, Is.Not.Null, path);
                try
                {
                    Transform shell = RequireDirectChild(root.transform, "DeformableShell", path);
                    MeshFilter[] filters = shell.GetComponentsInChildren<MeshFilter>(true);
                    Assert.That(filters.Length, Is.EqualTo(targetIndex == 4 ? 12 : 1), path);

                    int totalVertices = 0;
                    for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
                    {
                        Mesh mesh = filters[filterIndex].sharedMesh;
                        totalVertices += mesh.vertexCount;
                        DeformationMeshAuditResult result = DeformationMeshAnalysis.Analyze(
                            filters[filterIndex],
                            radii[targetIndex],
                            0.0001f);
                        Assert.That(result.DegenerateTriangleCount, Is.Zero, mesh.name);
                        Assert.That(result.NonManifoldEdgeCount, Is.Zero, mesh.name);
                        Assert.That(result.NonManifoldVertexCount, Is.Zero, mesh.name);

                        if (targetIndex > 0)
                        {
                            Assert.That(
                                result.TypicalRingEstimate,
                                Is.InRange(4f, 6.6f),
                                mesh.name + " typical rings");
                        }
                    }

                    if (targetIndex == 0)
                    {
                        Mesh gate = filters[0].sharedMesh;
                        float acrossGrainEdge = MeasureAxisAlignedMedianEdge(gate, 0);
                        float alongGrainEdge = MeasureAxisAlignedMedianEdge(gate, 1);
                        Assert.That(0.14f / acrossGrainEdge, Is.InRange(4f, 6f));
                        Assert.That(0.28f / alongGrainEdge, Is.InRange(4f, 6f));
                    }
                    else if (targetIndex == 4)
                    {
                        Assert.That(totalVertices, Is.EqualTo(5832));
                        for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
                        {
                            Assert.That(filters[filterIndex].sharedMesh.vertexCount, Is.EqualTo(486));
                            Assert.That(filters[filterIndex].transform.parent, Is.SameAs(shell));
                        }

                        AssertSoftCollisionProxyCoversShell(root, shell, path);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        [Test]
        public void ApprovedSourceMeshesAndImporterMetadataRemainImmutableAndUnreadable()
        {
            for (int sourceIndex = 0; sourceIndex < ProtectedSourceAssets.Length; sourceIndex++)
            {
                SourceAssetRecord source = ProtectedSourceAssets[sourceIndex];
                string absoluteSourcePath = ProjectAbsolutePath(source.AssetPath);
                string absoluteMetaPath = absoluteSourcePath + ".meta";

                Assert.That(File.Exists(absoluteSourcePath), Is.True, source.AssetPath);
                Assert.That(File.Exists(absoluteMetaPath), Is.True, source.AssetPath + ".meta");
                Assert.That(ComputeSha256(absoluteSourcePath), Is.EqualTo(source.AssetSha256), source.AssetPath);
                Assert.That(ComputeSha256(absoluteMetaPath), Is.EqualTo(source.MetaSha256), source.AssetPath + ".meta");

                var importer = AssetImporter.GetAtPath(source.AssetPath) as ModelImporter;
                Assert.That(importer, Is.Not.Null, source.AssetPath);
                Assert.That(importer.isReadable, Is.False, source.AssetPath);
            }
        }

        private static Mesh CreateGridMesh(int columns, int rows, float spacing)
        {
            var vertices = new Vector3[columns * rows];
            var uv = new Vector2[vertices.Length];
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int index = row * columns + column;
                    vertices[index] = new Vector3(column * spacing, row * spacing, 0f);
                    uv[index] = new Vector2(
                        column / (float)(columns - 1),
                        row / (float)(rows - 1));
                }
            }

            var triangles = new int[(columns - 1) * (rows - 1) * 6];
            int triangleOffset = 0;
            for (int row = 0; row < rows - 1; row++)
            {
                for (int column = 0; column < columns - 1; column++)
                {
                    int bottomLeft = row * columns + column;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + columns;
                    int topRight = topLeft + 1;
                    triangles[triangleOffset++] = bottomLeft;
                    triangles[triangleOffset++] = topLeft;
                    triangles[triangleOffset++] = bottomRight;
                    triangles[triangleOffset++] = bottomRight;
                    triangles[triangleOffset++] = topLeft;
                    triangles[triangleOffset++] = topRight;
                }
            }

            var mesh = new Mesh { name = "Stage7_RegularGrid_11x11" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateUvSeamMesh()
        {
            var mesh = new Mesh { name = "Stage7_UvSeamFixture" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 1f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0f),
                new Vector2(1f, 1f)
            };
            mesh.normals = new[]
            {
                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
                Vector3.back,
                Vector3.back
            };
            mesh.triangles = new[] { 0, 1, 2, 2, 3, 4 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateDegenerateNonManifoldMesh()
        {
            var mesh = new Mesh { name = "Stage7_DegenerateNonManifoldFixture" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, -1f, 0f),
                new Vector3(0f, 0f, 1f),
                new Vector3(2f, 0f, 0f)
            };
            mesh.triangles = new[]
            {
                0, 1, 2,
                1, 0, 3,
                0, 1, 4,
                0, 5, 1
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateSameDirectionSharedEdgeMesh()
        {
            var mesh = new Mesh { name = "Stage7_SameDirectionEdgeFixture" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, -1f, 0f)
            };
            mesh.triangles = new[]
            {
                0, 1, 2,
                0, 1, 3
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateBowTieVertexMesh()
        {
            var mesh = new Mesh { name = "Stage7_BowTieVertexFixture" };
            mesh.vertices = new[]
            {
                Vector3.zero,
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(-1f, 0f, 0f),
                new Vector3(0f, -1f, 0f)
            };
            mesh.triangles = new[]
            {
                0, 1, 2,
                0, 3, 4
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3[] CreateGroupingFixturePositions()
        {
            return new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1.00004f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(0f, 0f, 0f),
                new Vector3(1.0003f, 0f, 0f)
            };
        }

        private static void AssertExactManagedPrefabSet()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { TargetPrefabRoot });
            var actualPaths = new HashSet<string>(StringComparer.Ordinal);
            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[guidIndex]);
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    actualPaths.Add(path);
                }
            }

            Assert.That(actualPaths.Count, Is.EqualTo(TargetPrefabPaths.Length));
            for (int pathIndex = 0; pathIndex < TargetPrefabPaths.Length; pathIndex++)
            {
                Assert.That(actualPaths.Contains(TargetPrefabPaths[pathIndex]), Is.True, TargetPrefabPaths[pathIndex]);
            }
        }

        private static void AssertShell(int targetIndex, string context, Transform shell)
        {
            Transform[] transforms = shell.GetComponentsInChildren<Transform>(true);
            for (int transformIndex = 0; transformIndex < transforms.Length; transformIndex++)
            {
                Transform current = transforms[transformIndex];
                Assert.That(
                    (current.localScale - Vector3.one).sqrMagnitude,
                    Is.LessThan(0.0000001f),
                    context + " :: " + current.name + " scale");
                Assert.That(current.gameObject.isStatic, Is.False, context + " :: " + current.name);
                Assert.That(
                    GameObjectUtility.GetStaticEditorFlags(current.gameObject),
                    Is.EqualTo((StaticEditorFlags)0),
                    context + " :: " + current.name + " static flags");
            }

            MeshFilter[] filters = shell.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length, Is.GreaterThan(0), context);
            DeformableMesh[] deformableMeshes =
                shell.GetComponentsInChildren<DeformableMesh>(true);
            Assert.That(deformableMeshes.Length, Is.EqualTo(filters.Length), context);
            int totalVertexCount = 0;
            for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
            {
                MeshFilter filter = filters[filterIndex];
                Mesh mesh = filter.sharedMesh;
                Assert.That(mesh, Is.Not.Null, context + " :: " + filter.name);
                Assert.That(mesh.isReadable, Is.True, context + " :: " + mesh.name);
                string meshPath = AssetDatabase.GetAssetPath(mesh);
                Assert.That(
                    meshPath.StartsWith(GeneratedMeshRoot, StringComparison.Ordinal),
                    Is.True,
                    context + " :: " + meshPath);
                Assert.That(filter.GetComponent<MeshRenderer>(), Is.Not.Null, context + " :: " + filter.name);
                DeformableMesh deformableMesh = filter.GetComponent<DeformableMesh>();
                Assert.That(deformableMesh, Is.Not.Null, context + " :: " + filter.name);
                Assert.That(deformableMesh.BakeData, Is.Not.Null, context + " :: " + filter.name);
                Assert.That(deformableMesh.BakeData.Mesh, Is.SameAs(mesh), context + " :: " + filter.name);
                Assert.That(deformableMesh.DeformationProfile, Is.Not.Null, context + " :: " + filter.name);
                Assert.That(deformableMesh.StableTargetId, Is.Not.Zero, context + " :: " + filter.name);
                totalVertexCount += mesh.vertexCount;
            }

            Assert.That(
                totalVertexCount,
                Is.InRange(MinimumShellVertices[targetIndex], MaximumShellVertices[targetIndex]),
                context + " shell vertex budget");
        }

        private static void AssertCollisionProxy(string context, Transform collision)
        {
            Collider[] colliders = collision.GetComponentsInChildren<Collider>(true);
            Assert.That(colliders.Length, Is.GreaterThan(0), context);
            Assert.That(collision.GetComponentsInChildren<Renderer>(true).Length, Is.Zero, context);
            Assert.That(collision.GetComponentsInChildren<MeshCollider>(true).Length, Is.Zero, context);
            for (int colliderIndex = 0; colliderIndex < colliders.Length; colliderIndex++)
            {
                Collider collider = colliders[colliderIndex];
                bool primitive = collider is BoxCollider ||
                                 collider is CapsuleCollider ||
                                 collider is SphereCollider;
                Assert.That(primitive, Is.True, context + " :: " + collider.GetType().Name);
            }
        }

        private static void AssertSoftCollisionProxyCoversShell(
            GameObject root,
            Transform shell,
            string context)
        {
            Renderer[] renderers = shell.GetComponentsInChildren<Renderer>(true);
            Transform proxy = root.transform.Find("CollisionProxy");
            Assert.That(renderers.Length, Is.EqualTo(12), context);
            Assert.That(proxy, Is.Not.Null, context);

            const float tolerance = 0.005f;
            string[] courseNames = { "Course_Lower", "Course_Middle", "Course_Upper" };
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                int courseIndex = rendererIndex / 4;
                Transform course = proxy.Find(courseNames[courseIndex]);
                Assert.That(course, Is.Not.Null, context + " :: " + courseNames[courseIndex]);
                Collider collider = course.GetComponent<Collider>();
                Assert.That(collider, Is.Not.Null, context + " :: " + courseNames[courseIndex]);
                Bounds shellBounds = renderers[rendererIndex].bounds;
                Bounds proxyBounds = collider.bounds;
                string bagContext = context + " :: bag " + (rendererIndex + 1);
                Assert.That(proxyBounds.min.x, Is.LessThanOrEqualTo(shellBounds.min.x + tolerance), bagContext);
                Assert.That(proxyBounds.max.x, Is.GreaterThanOrEqualTo(shellBounds.max.x - tolerance), bagContext);
                Assert.That(proxyBounds.min.y, Is.LessThanOrEqualTo(shellBounds.min.y + tolerance), bagContext);
                Assert.That(proxyBounds.max.y, Is.GreaterThanOrEqualTo(shellBounds.max.y - tolerance), bagContext);
                Assert.That(proxyBounds.min.z, Is.LessThanOrEqualTo(shellBounds.min.z + tolerance), bagContext);
                Assert.That(proxyBounds.max.z, Is.GreaterThanOrEqualTo(shellBounds.max.z - tolerance), bagContext);
            }
        }

        private static void AssertVfxAnchors(string context, Transform vfxAnchors)
        {
            Assert.That(vfxAnchors.GetComponents<Component>().Length, Is.EqualTo(1), context);
            Assert.That(vfxAnchors.childCount, Is.GreaterThan(0), context);
            Transform[] transforms = vfxAnchors.GetComponentsInChildren<Transform>(true);
            for (int transformIndex = 1; transformIndex < transforms.Length; transformIndex++)
            {
                Transform anchor = transforms[transformIndex];
                Assert.That(anchor.parent, Is.SameAs(vfxAnchors), context + " :: " + anchor.name);
                Assert.That(anchor.childCount, Is.Zero, context + " :: " + anchor.name);
                Assert.That(anchor.GetComponents<Component>().Length, Is.EqualTo(1), context + " :: " + anchor.name);
                Assert.That(anchor.gameObject.isStatic, Is.False, context + " :: " + anchor.name);
                Assert.That(
                    (anchor.localScale - Vector3.one).sqrMagnitude,
                    Is.LessThan(0.0000001f),
                    context + " :: " + anchor.name);
            }
        }

        private static void AssertGroupCoverage(DisplacementGroupBuildResult groups, int vertexCount)
        {
            Assert.That(groups.VertexToGroup.Count, Is.EqualTo(vertexCount));
            Assert.That(groups.GroupOffsets.Count, Is.EqualTo(groups.GroupCount + 1));
            Assert.That(groups.GroupVertices.Count, Is.EqualTo(vertexCount));
            Assert.That(groups.GroupOffsets[0], Is.Zero);
            Assert.That(groups.GroupOffsets[groups.GroupCount], Is.EqualTo(vertexCount));

            var seen = new bool[vertexCount];
            for (int groupIndex = 0; groupIndex < groups.GroupCount; groupIndex++)
            {
                int start = groups.GroupOffsets[groupIndex];
                int end = groups.GroupOffsets[groupIndex + 1];
                Assert.That(end, Is.GreaterThan(start));
                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    int vertexIndex = groups.GroupVertices[itemIndex];
                    Assert.That(vertexIndex, Is.InRange(0, vertexCount - 1));
                    Assert.That(seen[vertexIndex], Is.False, "Duplicate group entry for vertex " + vertexIndex);
                    seen[vertexIndex] = true;
                    Assert.That(groups.VertexToGroup[vertexIndex], Is.EqualTo(groupIndex));
                }
            }

            for (int vertexIndex = 0; vertexIndex < seen.Length; vertexIndex++)
            {
                Assert.That(seen[vertexIndex], Is.True, "Missing group entry for vertex " + vertexIndex);
            }
        }

        private static void AssertEveryGroupFitsEpsilon(
            DisplacementGroupBuildResult groups,
            Vector3[] positions,
            float epsilon)
        {
            for (int groupIndex = 0; groupIndex < groups.GroupCount; groupIndex++)
            {
                int start = groups.GroupOffsets[groupIndex];
                int end = groups.GroupOffsets[groupIndex + 1];
                for (int left = start; left < end; left++)
                {
                    for (int right = left + 1; right < end; right++)
                    {
                        float distance = Vector3.Distance(
                            positions[groups.GroupVertices[left]],
                            positions[groups.GroupVertices[right]]);
                        Assert.That(distance, Is.LessThanOrEqualTo(epsilon + 0.0000001f));
                    }
                }
            }
        }

        private static float MeasureAxisAlignedMedianEdge(Mesh mesh, int axis)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            DisplacementGroupBuildResult groups =
                DeformationMeshAnalysis.BuildDisplacementGroups(vertices, 0.0001f);
            var seenEdges = new HashSet<ulong>();
            var lengths = new List<float>();
            for (int triangleIndex = 0; triangleIndex + 2 < triangles.Length; triangleIndex += 3)
            {
                AddAxisAlignedEdge(
                    triangles[triangleIndex],
                    triangles[triangleIndex + 1],
                    axis,
                    vertices,
                    groups,
                    seenEdges,
                    lengths);
                AddAxisAlignedEdge(
                    triangles[triangleIndex + 1],
                    triangles[triangleIndex + 2],
                    axis,
                    vertices,
                    groups,
                    seenEdges,
                    lengths);
                AddAxisAlignedEdge(
                    triangles[triangleIndex + 2],
                    triangles[triangleIndex],
                    axis,
                    vertices,
                    groups,
                    seenEdges,
                    lengths);
            }

            Assert.That(lengths.Count, Is.GreaterThan(0), "No axis-aligned gate edges found.");
            lengths.Sort();
            int middle = lengths.Count / 2;
            return lengths.Count % 2 == 0
                ? (lengths[middle - 1] + lengths[middle]) * 0.5f
                : lengths[middle];
        }

        private static void AddAxisAlignedEdge(
            int firstVertex,
            int secondVertex,
            int axis,
            Vector3[] vertices,
            DisplacementGroupBuildResult groups,
            HashSet<ulong> seenEdges,
            List<float> lengths)
        {
            int firstGroup = groups.VertexToGroup[firstVertex];
            int secondGroup = groups.VertexToGroup[secondVertex];
            if (firstGroup == secondGroup)
            {
                return;
            }

            uint lower = (uint)Math.Min(firstGroup, secondGroup);
            uint upper = (uint)Math.Max(firstGroup, secondGroup);
            ulong key = ((ulong)lower << 32) | upper;
            if (!seenEdges.Add(key))
            {
                return;
            }

            Vector3 delta = vertices[secondVertex] - vertices[firstVertex];
            float along = Mathf.Abs(delta[axis]);
            int otherA = (axis + 1) % 3;
            int otherB = (axis + 2) % 3;
            if (along > 0.000001f &&
                Mathf.Abs(delta[otherA]) <= 0.000001f &&
                Mathf.Abs(delta[otherB]) <= 0.000001f)
            {
                lengths.Add(along);
            }
        }

        private static void AssertIntSequencesEqual(IReadOnlyList<int> expected, IReadOnlyList<int> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Sequence index " + index);
            }
        }

        private static void AssertVector3SequencesEqual(Vector3[] expected, Vector3[] actual, float tolerance)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.That(Vector3.Distance(actual[index], expected[index]), Is.LessThanOrEqualTo(tolerance));
            }
        }

        private static void AssertVector2SequencesEqual(Vector2[] expected, Vector2[] actual, float tolerance)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.That(Vector2.Distance(actual[index], expected[index]), Is.LessThanOrEqualTo(tolerance));
            }
        }

        private static Vector3 GetBoundsSize(object boundsValue)
        {
            if (boundsValue is Bounds bounds)
            {
                return bounds.size;
            }

            if (boundsValue is Vector3 vector)
            {
                return vector;
            }

            Assert.Fail("Unsupported BoundsMeters type: " +
                        (boundsValue == null ? "null" : boundsValue.GetType().FullName));
            return Vector3.zero;
        }

        private static Transform RequireDirectChild(Transform parent, string name, string context)
        {
            Transform child = parent.Find(name);
            Assert.That(child, Is.Not.Null, context + " :: " + name);
            Assert.That(child.parent, Is.SameAs(parent), context + " :: " + name);
            return child;
        }

        private static void AssertIdentity(Transform transform, string context)
        {
            Assert.That(transform.localPosition.sqrMagnitude, Is.LessThan(0.0000001f), context);
            Assert.That(Quaternion.Angle(transform.localRotation, Quaternion.identity), Is.LessThan(0.001f), context);
            Assert.That((transform.localScale - Vector3.one).sqrMagnitude, Is.LessThan(0.0000001f), context);
        }

        private static string ProjectAbsolutePath(string projectRelativePath)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fullPath = Path.GetFullPath(Path.Combine(
                root,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            bool isRoot = string.Equals(
                fullPath.TrimEnd(Path.DirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
            bool isChild = fullPath.StartsWith(
                root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
            if (!isRoot && !isChild)
            {
                throw new InvalidOperationException("Test path escaped the project root: " + fullPath);
            }

            return fullPath;
        }

        private static string ComputeSha256(string absolutePath)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (FileStream stream = File.OpenRead(absolutePath))
            {
                byte[] digest = sha256.ComputeHash(stream);
                var builder = new StringBuilder(digest.Length * 2);
                for (int byteIndex = 0; byteIndex < digest.Length; byteIndex++)
                {
                    builder.Append(digest[byteIndex].ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private sealed class SourceAssetRecord
        {
            public SourceAssetRecord(string assetPath, string assetSha256, string metaSha256)
            {
                AssetPath = assetPath;
                AssetSha256 = assetSha256;
                MetaSha256 = metaSha256;
            }

            public string AssetPath { get; }

            public string AssetSha256 { get; }

            public string MetaSha256 { get; }
        }
    }
}
