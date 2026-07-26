using System;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage11DirtyNormalSolverTests
    {
        private const float NormalTolerance = 0.00002f;

        [Test]
        public void TangentQualityMode_NumericValuesRemainStableForSerializedAssets()
        {
            RunAssertions(() =>
            {
                Assert.That((int)TangentQualityMode.Off, Is.EqualTo(0));
                Assert.That((int)TangentQualityMode.Debounced, Is.EqualTo(1));
                Assert.That((int)TangentQualityMode.FullReference, Is.EqualTo(2));
                Assert.That((int)TangentQualityMode.OnImpactEnd, Is.EqualTo(3));
                Assert.That(Enum.GetValues(typeof(TangentQualityMode)).Length, Is.EqualTo(4));
            });
        }

        [Test]
        public void DirtyNormalSolver_TwoSequentialPartialBatchesMatchScratchReference()
        {
            CreateGridFixture(
                4,
                4,
                out Vector3[] positions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            var topology = new MeshTopologyCache(positions, submeshTriangles);
            var solver = new DirtyNormalSolver(topology, normals, 1f);

            positions[5] = new Vector3(1f, 1f, 0.2f);
            solver.MarkVertexDirty(5);
            DirtyNormalSolveResult first = solver.FinalizeBatch(
                positions,
                normals,
                compareWithFullReference: true);

            Assert.That(first.UsedFullFallback, Is.False);
            Assert.That(first.ReferenceMaxError, Is.LessThanOrEqualTo(NormalTolerance));

            // A second solve over the same incident triangles specifically exercises subtraction
            // of their previous cached face vectors before the new contribution is installed.
            positions[5] = new Vector3(1f, 1f, 0.45f);
            solver.MarkVertexDirty(5);
            DirtyNormalSolveResult second = solver.FinalizeBatch(
                positions,
                normals,
                compareWithFullReference: true);
            Vector3[] scratchReference = CalculateScratchAreaWeightedNormals(
                positions,
                submeshTriangles,
                CreateForwardNormals(positions.Length));

            RunAssertions(() =>
            {
                Assert.That(second.UsedFullFallback, Is.False);
                Assert.That(second.ReferenceMaxError, Is.LessThanOrEqualTo(NormalTolerance));
                Assert.That(solver.ReferenceComparisonCount, Is.EqualTo(2));
                Assert.That(second.DirtyTriangleCount, Is.GreaterThan(0));
                Assert.That(second.DirtyTriangleCount, Is.LessThan(topology.TriangleCount));
            });

            for (int vertexIndex = 0; vertexIndex < normals.Length; vertexIndex++)
            {
                AssertFiniteUnitNormal(normals[vertexIndex], $"normal[{vertexIndex}]");
                AssertVectorApproximately(
                    scratchReference[vertexIndex],
                    normals[vertexIndex],
                    NormalTolerance,
                    $"normal[{vertexIndex}] differs from a scratch full solve");
            }
        }

        [Test]
        public void DirtyNormalSolver_RemoteNormalRemainsBitExact()
        {
            CreateGridFixture(
                4,
                4,
                out Vector3[] positions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            normals[15] = new Vector3(0.26726124f, 0.5345225f, 0.8017837f);
            Vector3 remoteBefore = normals[15];
            var solver = new DirtyNormalSolver(
                new MeshTopologyCache(positions, submeshTriangles),
                normals,
                1f);

            positions[0] = new Vector3(0f, 0f, 0.3f);
            solver.MarkVertexDirty(0);
            DirtyNormalSolveResult result = solver.FinalizeBatch(positions, normals);

            RunAssertions(() =>
            {
                Assert.That(result.UsedFullFallback, Is.False);
                Assert.That(normals[15].x, Is.EqualTo(remoteBefore.x));
                Assert.That(normals[15].y, Is.EqualTo(remoteBefore.y));
                Assert.That(normals[15].z, Is.EqualTo(remoteBefore.z));
            });
        }

        [Test]
        public void DirtyNormalSolver_FoldedSplitIndexHardEdgeDoesNotCrossSmooth()
        {
            CreateFoldedSplitFixture(
                out Vector3[] positions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            var solver = new DirtyNormalSolver(
                new MeshTopologyCache(positions, submeshTriangles),
                normals,
                1f);

            Vector3 sharedEndpointDisplacement = new Vector3(-0.2f, 0f, 0f);
            positions[0] += sharedEndpointDisplacement;
            positions[3] += sharedEndpointDisplacement;
            solver.MarkVertexDirty(0);
            solver.MarkVertexDirty(3);
            solver.FinalizeBatch(positions, normals, compareWithFullReference: true);

            RunAssertions(() =>
            {
                AssertVectorApproximately(Vector3.forward, normals[0], NormalTolerance, "first face");
                AssertVectorApproximately(Vector3.up, normals[3], NormalTolerance, "second face");
                Assert.That(Vector3.Dot(normals[0], normals[3]), Is.LessThan(0.001f));
            });
        }

        [Test]
        public void DirtyNormalSolver_DegenerateTriangleUsesFiniteFallback()
        {
            var positions = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(2f, 0f, 0f)
            };
            var normals = new[] { Vector3.up, Vector3.up, Vector3.up };
            var triangles = new[] { new[] { 0, 1, 2 } };
            var topology = new MeshTopologyCache(positions, triangles);
            var solver = new DirtyNormalSolver(topology, normals, 1f);

            positions[1] = new Vector3(0.5f, 0f, 0f);
            solver.MarkVertexDirty(1);
            DirtyNormalSolveResult result = solver.FinalizeBatch(
                positions,
                normals,
                compareWithFullReference: true);

            RunAssertions(() =>
            {
                Assert.That(topology.DegenerateTriangleCount, Is.EqualTo(1));
                Assert.That(solver.GetCurrentFaceVector(0), Is.EqualTo(Vector3.zero));
                Assert.That(result.ReferenceMaxError, Is.LessThanOrEqualTo(NormalTolerance));
            });
            for (int vertexIndex = 0; vertexIndex < normals.Length; vertexIndex++)
            {
                AssertFiniteUnitNormal(normals[vertexIndex], $"degenerate normal[{vertexIndex}]");
                AssertVectorApproximately(
                    Vector3.up,
                    normals[vertexIndex],
                    NormalTolerance,
                    $"degenerate fallback[{vertexIndex}]");
            }
        }

        [Test]
        public void SeamDisplacementMap_CoincidentIndicesMoveTogetherWithoutMergingNormals()
        {
            CreateFoldedSplitFixture(
                out Vector3[] originalPositions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            Mesh mesh = CreateMesh(originalPositions, submeshTriangles[0], "Stage11 Seam Fixture");
            DeformationMeshBakeData bakeData = null;
            try
            {
                bakeData = CreateBakeData(
                    mesh,
                    new[] { 0, 1, 2, 0, 1, 3 },
                    new[] { 0, 2, 4, 5, 6 },
                    new[] { 0, 3, 1, 4, 2, 5 },
                    0.0001f);
                var displacementMap = new SeamDisplacementMap(bakeData, originalPositions);
                Vector3[] currentPositions = (Vector3[])originalPositions.Clone();
                Vector3 displacement = new Vector3(-0.2f, 0f, 0f);

                displacementMap.ApplyAbsoluteDisplacement(
                    0,
                    displacement,
                    originalPositions,
                    currentPositions);

            RunAssertions(() =>
                {
                    AssertVectorApproximately(
                        displacement,
                        currentPositions[0] - originalPositions[0],
                        0f,
                        "first seam displacement");
                    AssertVectorApproximately(
                        displacement,
                        currentPositions[3] - originalPositions[3],
                        0f,
                        "second seam displacement");
                    Assert.That(currentPositions[0], Is.EqualTo(currentPositions[3]));
                });

                var solver = new DirtyNormalSolver(
                    new MeshTopologyCache(originalPositions, submeshTriangles),
                    normals,
                    1f);
                solver.MarkVertexDirty(0);
                solver.MarkVertexDirty(3);
                solver.FinalizeBatch(currentPositions, normals);

            RunAssertions(() =>
                {
                    AssertVectorApproximately(Vector3.forward, normals[0], NormalTolerance, "seam face A");
                    AssertVectorApproximately(Vector3.up, normals[3], NormalTolerance, "seam face B");
                    Assert.That(Vector3.Dot(normals[0], normals[3]), Is.LessThan(0.001f));
                });
            }
            finally
            {
                if (bakeData != null)
                {
                    Object.DestroyImmediate(bakeData);
                }

                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void MeshSpatialGrid_QueryIsSelectiveAndConservativeForDisplacedGeometry()
        {
            const int groupCount = 40;
            var originalPositions = new Vector3[groupCount];
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                originalPositions[groupIndex] = new Vector3(groupIndex * 4f, 0f, 0f);
            }

            Mesh mesh = CreateVertexOnlyMesh(originalPositions, "Stage11 Spatial Fixture");
            DeformationMeshBakeData bakeData = null;
            try
            {
                bakeData = CreateIdentityBakeData(mesh, groupCount);
                var displacementMap = new SeamDisplacementMap(bakeData, originalPositions);
                var grid = new MeshSpatialGrid(
                    displacementMap,
                    1f,
                    linearFallbackGroupThreshold: 0);
                var candidates = new int[groupCount];

                int selectiveCount = grid.Query(
                    originalPositions[20],
                    0.49f,
                    candidates);

            RunAssertions(() =>
                {
                    Assert.That(selectiveCount, Is.EqualTo(1));
                    Assert.That(candidates[0], Is.EqualTo(20));
                    Assert.That(grid.LastUsedLinearFallback, Is.False);
                    Assert.That(grid.LastUsedFullScanFallback, Is.False);
                });

                const int displacedGroup = 10;
                const float impactRadiusMeters = 2f;
                const float maximumCumulativeDisplacementMeters = 4f;
                Vector3 impactCenter = new Vector3(35f, 0f, 0f);
                Vector3 currentRepresentative =
                    displacementMap.GetOriginalRepresentative(displacedGroup) +
                    new Vector3(-maximumCumulativeDisplacementMeters, 0f, 0f);
                float conservativeRadius =
                    impactRadiusMeters +
                    maximumCumulativeDisplacementMeters +
                    displacementMap.MaximumGroupExtentMeters;

                int conservativeCount = grid.Query(
                    impactCenter,
                    conservativeRadius,
                    candidates);

            RunAssertions(() =>
                {
                    Assert.That(
                        ContainsGroup(candidates, conservativeCount, displacedGroup),
                        Is.True,
                        "The immutable original-cell index must retain a group that can move into the exact radius.");
                    Assert.That(
                        Vector3.Distance(currentRepresentative, impactCenter),
                        Is.LessThanOrEqualTo(impactRadiusMeters));
                    Assert.That(conservativeCount, Is.LessThan(groupCount));
                    Assert.That(grid.FullScanFallbackCount, Is.Zero);
                    Assert.That(grid.LinearFallbackCount, Is.Zero);
                });
            }
            finally
            {
                if (bakeData != null)
                {
                    Object.DestroyImmediate(bakeData);
                }

                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void CpuTopologyHotPath_AfterWarmupAllocatesNoManagedMemory()
        {
            CreateGridFixture(
                4,
                4,
                out Vector3[] positions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            var solver = new DirtyNormalSolver(
                new MeshTopologyCache(positions, submeshTriangles),
                normals,
                1f);
            Mesh mesh = CreateVertexOnlyMesh(positions, "Stage11 Allocation Fixture");
            DeformationMeshBakeData bakeData = null;
            try
            {
                bakeData = CreateIdentityBakeData(mesh, positions.Length);
                var displacementMap = new SeamDisplacementMap(bakeData, positions);
                var grid = new MeshSpatialGrid(
                    displacementMap,
                    0.5f,
                    linearFallbackGroupThreshold: 0);
                var candidates = new int[positions.Length];
                int checksum = 0;

                for (int iteration = 0; iteration < 64; iteration++)
                {
                    checksum += RunCpuHotPathIteration(
                        iteration,
                        positions,
                        normals,
                        solver,
                        grid,
                        candidates);
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                for (int iteration = 0; iteration < 256; iteration++)
                {
                    checksum += RunCpuHotPathIteration(
                        iteration,
                        positions,
                        normals,
                        solver,
                        grid,
                        candidates);
                }

                long allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
                long allocatedBytes = allocatedAfter - allocatedBefore;

            RunAssertions(() =>
                {
                    Assert.That(checksum, Is.GreaterThan(0));
                    Assert.That(
                        allocatedBytes,
                        Is.Zero,
                        "Warmed MeshSpatialGrid.Query plus DirtyNormalSolver Mark/Finalize must not allocate managed memory.");
                });
            }
            finally
            {
                if (bakeData != null)
                {
                    Object.DestroyImmediate(bakeData);
                }

                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void RuntimeMeshDataApplyAndNormalFinalize_AfterWarmupAllocateNoManagedMemory()
        {
            CreateGridFixture(
                9,
                9,
                out Vector3[] positions,
                out Vector3[] normals,
                out int[][] submeshTriangles);
            Mesh mesh = CreateMesh(
                positions,
                submeshTriangles[0],
                "Stage11 RuntimeMeshData Allocation Fixture");
            mesh.normals = normals;
            mesh.RecalculateBounds();
            var root = new GameObject("Stage11 RuntimeMeshData Allocation Root");
            MeshFilter filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            DeformationMeshBakeData bakeData = null;
            RuntimeMeshData data = null;
            try
            {
                bakeData = CreateIdentityBakeData(mesh, mesh.vertexCount);
                Assert.That(
                    RuntimeMeshData.TryCreate(
                        filter,
                        bakeData,
                        0.15f,
                        0.2f,
                        TangentQualityMode.Off,
                        root.GetInstanceID(),
                        out data,
                        out RuntimeMeshDataFailure failure),
                    Is.True,
                    failure.ToString());

                Vector3 localPoint = positions[40];
                DeformationRequest forward = CreateRawRequest(Vector3.forward, sequenceId: 1UL);
                DeformationRequest backward = CreateRawRequest(Vector3.back, sequenceId: 2UL);
                int checksum = 0;
                for (int iteration = 0; iteration < 64; iteration++)
                {
                    checksum += RunRuntimeMeshDataHotPathIteration(
                        data,
                        in forward,
                        in backward,
                        localPoint);
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                for (int iteration = 0; iteration < 256; iteration++)
                {
                    checksum += RunRuntimeMeshDataHotPathIteration(
                        data,
                        in forward,
                        in backward,
                        localPoint);
                }

                long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            RunAssertions(() =>
                {
                    Assert.That(checksum, Is.GreaterThan(0));
                    Assert.That(
                        allocatedBytes,
                        Is.Zero,
                        "Warmed ApplyRequest plus FinalizeNormalBatch must not allocate managed memory.");
                });
            }
            finally
            {
                data?.Dispose();
                Object.DestroyImmediate(root);
                if (bakeData != null)
                {
                    Object.DestroyImmediate(bakeData);
                }

                Object.DestroyImmediate(mesh);
            }
        }

        private static int RunCpuHotPathIteration(
            int iteration,
            Vector3[] positions,
            Vector3[] normals,
            DirtyNormalSolver solver,
            MeshSpatialGrid grid,
            int[] candidates)
        {
            positions[5].z = (iteration & 1) == 0 ? 0.2f : 0.35f;
            solver.MarkVertexDirty(5);
            DirtyNormalSolveResult result = solver.FinalizeBatch(positions, normals);
            int candidateCount = grid.Query(new Vector3(1f, 1f, 0f), 1.25f, candidates);
            return result.DirtyTriangleCount + candidateCount;
        }

        private static int RunRuntimeMeshDataHotPathIteration(
            RuntimeMeshData data,
            in DeformationRequest forward,
            in DeformationRequest backward,
            Vector3 localPoint)
        {
            RuntimeDentApplication first = data.ApplyRequest(
                in forward,
                localPoint,
                Vector3.forward,
                4,
                0.05f);
            RuntimeDentApplication second = data.ApplyRequest(
                in backward,
                localPoint,
                Vector3.back,
                4,
                0.05f);
            DirtyNormalSolveResult normals = data.FinalizeNormalBatch(false);
            return first.AffectedVertices + second.AffectedVertices + normals.DirtyTriangleCount;
        }

        private static DeformationRequest CreateRawRequest(Vector3 direction, ulong sequenceId)
        {
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    Vector3.zero,
                    direction,
                    0.25f,
                    0.002f,
                    0.2f,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    new SimulationTimestamp(0d, 0L, sequenceId, 11001u + (uint)sequenceId),
                    11001u + (uint)sequenceId,
                    11001u,
                    ImpactKind.Debug,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            return request;
        }

        private static void CreateGridFixture(
            int width,
            int height,
            out Vector3[] positions,
            out Vector3[] normals,
            out int[][] submeshTriangles)
        {
            positions = new Vector3[width * height];
            normals = CreateForwardNormals(positions.Length);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    positions[(y * width) + x] = new Vector3(x, y, 0f);
                }
            }

            var triangles = new int[(width - 1) * (height - 1) * 6];
            int writeIndex = 0;
            for (int y = 0; y < height - 1; y++)
            {
                for (int x = 0; x < width - 1; x++)
                {
                    int a = (y * width) + x;
                    int b = a + 1;
                    int c = a + width;
                    int d = c + 1;
                    triangles[writeIndex++] = a;
                    triangles[writeIndex++] = b;
                    triangles[writeIndex++] = d;
                    triangles[writeIndex++] = a;
                    triangles[writeIndex++] = d;
                    triangles[writeIndex++] = c;
                }
            }

            submeshTriangles = new[] { triangles };
        }

        private static void CreateFoldedSplitFixture(
            out Vector3[] positions,
            out Vector3[] normals,
            out int[][] submeshTriangles)
        {
            positions = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 0f, 1f)
            };
            normals = new[]
            {
                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
                Vector3.up,
                Vector3.up,
                Vector3.up
            };
            submeshTriangles = new[] { new[] { 0, 1, 2, 3, 5, 4 } };
        }

        private static Vector3[] CreateForwardNormals(int count)
        {
            var normals = new Vector3[count];
            for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
            {
                normals[vertexIndex] = Vector3.forward;
            }

            return normals;
        }

        private static Vector3[] CalculateScratchAreaWeightedNormals(
            Vector3[] positions,
            int[][] submeshTriangles,
            Vector3[] fallbackNormals)
        {
            var sums = new Vector3[positions.Length];
            for (int submeshIndex = 0; submeshIndex < submeshTriangles.Length; submeshIndex++)
            {
                int[] triangles = submeshTriangles[submeshIndex];
                for (int triangleOffset = 0; triangleOffset < triangles.Length; triangleOffset += 3)
                {
                    int vertexA = triangles[triangleOffset];
                    int vertexB = triangles[triangleOffset + 1];
                    int vertexC = triangles[triangleOffset + 2];
                    if (!MeshTopologyCache.TryCalculateFaceVector(
                            positions[vertexA],
                            positions[vertexB],
                            positions[vertexC],
                            out Vector3 faceVector))
                    {
                        continue;
                    }

                    sums[vertexA] += faceVector;
                    sums[vertexB] += faceVector;
                    sums[vertexC] += faceVector;
                }
            }

            var result = new Vector3[positions.Length];
            for (int vertexIndex = 0; vertexIndex < result.Length; vertexIndex++)
            {
                result[vertexIndex] = NormalizeOrFallback(
                    sums[vertexIndex],
                    fallbackNormals[vertexIndex]);
            }

            return result;
        }

        private static Vector3 NormalizeOrFallback(Vector3 value, Vector3 fallback)
        {
            if (IsFinite(value) && value.sqrMagnitude > 0.00000000000000000001f)
            {
                return value.normalized;
            }

            return IsFinite(fallback) && fallback.sqrMagnitude > 0.00000000000000000001f
                ? fallback.normalized
                : Vector3.up;
        }

        private static DeformationMeshBakeData CreateIdentityBakeData(Mesh mesh, int vertexCount)
        {
            var vertexToGroup = new int[vertexCount];
            var groupOffsets = new int[vertexCount + 1];
            var groupVertices = new int[vertexCount];
            for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
            {
                vertexToGroup[vertexIndex] = vertexIndex;
                groupOffsets[vertexIndex] = vertexIndex;
                groupVertices[vertexIndex] = vertexIndex;
            }

            groupOffsets[vertexCount] = vertexCount;
            return CreateBakeData(
                mesh,
                vertexToGroup,
                groupOffsets,
                groupVertices,
                0.0001f);
        }

        private static DeformationMeshBakeData CreateBakeData(
            Mesh mesh,
            int[] vertexToGroup,
            int[] groupOffsets,
            int[] groupVertices,
            float epsilonMeters)
        {
            DeformationMeshBakeData bakeData =
                ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bakeData.SetBakedData(
                mesh,
                "stage11-test-source",
                epsilonMeters,
                ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                vertexToGroup,
                groupOffsets,
                groupVertices);
            return bakeData;
        }

        private static Mesh CreateMesh(Vector3[] vertices, int[] triangles, string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            return mesh;
        }

        private static Mesh CreateVertexOnlyMesh(Vector3[] vertices, string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = vertices;
            return mesh;
        }

        private static bool ContainsGroup(int[] groups, int count, int expectedGroup)
        {
            for (int index = 0; index < count; index++)
            {
                if (groups[index] == expectedGroup)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RunAssertions(Action assertions)
        {
            assertions();
        }

        private static void AssertFiniteUnitNormal(Vector3 normal, string label)
        {
            RunAssertions(() =>
            {
                Assert.That(IsFinite(normal), Is.True, label + " must be finite");
                Assert.That(normal.magnitude, Is.EqualTo(1f).Within(0.0001f), label + " must be unit length");
            });
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual,
            float tolerance,
            string label)
        {
            Assert.That(
                Vector3.Distance(expected, actual),
                Is.LessThanOrEqualTo(tolerance),
                label + $": expected {expected}, actual {actual}");
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
