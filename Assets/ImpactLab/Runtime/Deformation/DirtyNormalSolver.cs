using System;
using System.Diagnostics;
using UnityEngine;

namespace ImpactLab.Deformation
{
    public readonly struct DirtyNormalSolveResult
    {
        internal DirtyNormalSolveResult(
            int dirtyMovedVertexCount,
            int dirtyTriangleCount,
            int normalClosureVertexCount,
            bool usedFullFallback,
            long solveElapsedTicks,
            int referenceComparedVertexCount,
            float referenceMaxError,
            long referenceElapsedTicks)
        {
            DirtyMovedVertexCount = dirtyMovedVertexCount;
            DirtyTriangleCount = dirtyTriangleCount;
            NormalClosureVertexCount = normalClosureVertexCount;
            UsedFullFallback = usedFullFallback;
            SolveElapsedTicks = solveElapsedTicks;
            ReferenceComparedVertexCount = referenceComparedVertexCount;
            ReferenceMaxError = referenceMaxError;
            ReferenceElapsedTicks = referenceElapsedTicks;
        }

        public int DirtyMovedVertexCount { get; }
        public int DirtyTriangleCount { get; }
        public int NormalClosureVertexCount { get; }
        public bool UsedFullFallback { get; }
        public long SolveElapsedTicks { get; }
        public int ReferenceComparedVertexCount { get; }
        public float ReferenceMaxError { get; }
        public long ReferenceElapsedTicks { get; }
        public bool ChangedNormals => NormalClosureVertexCount > 0;
    }

    /// <summary>
    /// Incremental area-weighted normal solver. Mutable face vectors and vertex sums belong to
    /// one runtime mesh instance; all work buffers are allocated by the constructor.
    /// </summary>
    public sealed class DirtyNormalSolver
    {
        private const float MinimumNormalSquaredMagnitude = 1e-20f;

        private readonly MeshTopologyCache topology;
        private readonly float fullRebuildTriangleRatio;
        private readonly Vector3[] fallbackNormals;
        private readonly Vector3[] currentFaceVectors;
        private readonly Vector3[] vertexFaceSums;

        private readonly int[] dirtyMovedVertices;
        private readonly int[] movedVertexStamps;
        private readonly int[] dirtyTriangles;
        private readonly int[] triangleStamps;
        private readonly int[] normalClosureVertices;
        private readonly int[] normalClosureStamps;

        private readonly Vector3[] referenceVertexFaceSums;
        private readonly Vector3[] referenceNormals;

        private int batchGeneration;
        private int dirtyMovedVertexCount;
        private bool cacheRequiresFullRebuild;

        public DirtyNormalSolver(
            MeshTopologyCache topologyCache,
            Vector3[] originalNormals,
            float fullRebuildRatio = 0.6f)
        {
            topology = topologyCache ?? throw new ArgumentNullException(nameof(topologyCache));
            if (originalNormals == null)
            {
                throw new ArgumentNullException(nameof(originalNormals));
            }

            if (originalNormals.Length != topology.VertexCount)
            {
                throw new ArgumentException(
                    $"Normal count must be {topology.VertexCount}, but was {originalNormals.Length}.",
                    nameof(originalNormals));
            }

            if (!MeshTopologyCache.IsFinite(fullRebuildRatio) ||
                fullRebuildRatio <= 0f ||
                fullRebuildRatio > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fullRebuildRatio),
                    "Full rebuild ratio must be finite and in the range (0, 1].");
            }

            fullRebuildTriangleRatio = fullRebuildRatio;
            fallbackNormals = new Vector3[topology.VertexCount];
            for (int vertexIndex = 0; vertexIndex < fallbackNormals.Length; vertexIndex++)
            {
                fallbackNormals[vertexIndex] = NormalizeOrFallback(originalNormals[vertexIndex], Vector3.up);
            }

            currentFaceVectors = new Vector3[topology.TriangleCount];
            vertexFaceSums = new Vector3[topology.VertexCount];
            topology.CopyInitialFaceVectorsTo(currentFaceVectors);
            topology.CopyInitialVertexFaceSumsTo(vertexFaceSums);

            dirtyMovedVertices = new int[topology.VertexCount];
            movedVertexStamps = new int[topology.VertexCount];
            dirtyTriangles = new int[topology.TriangleCount];
            triangleStamps = new int[topology.TriangleCount];
            normalClosureVertices = new int[topology.VertexCount];
            normalClosureStamps = new int[topology.VertexCount];

            referenceVertexFaceSums = new Vector3[topology.VertexCount];
            referenceNormals = new Vector3[topology.VertexCount];
            batchGeneration = 1;
        }

        public MeshTopologyCache Topology => topology;
        public float FullRebuildTriangleRatio => fullRebuildTriangleRatio;
        public bool HasPendingDirtyVertices => dirtyMovedVertexCount > 0;
        public int PendingDirtyVertexCount => dirtyMovedVertexCount;

        public int LastDirtyMovedVertexCount { get; private set; }
        public int LastDirtyTriangleCount { get; private set; }
        public int LastNormalClosureVertexCount { get; private set; }
        public bool LastUsedFullFallback { get; private set; }
        public int FullFallbackCount { get; private set; }
        public int ReferenceComparisonCount { get; private set; }
        public int LastReferenceComparedVertexCount { get; private set; }
        public float LastReferenceMaxError { get; private set; }
        public float MaximumReferenceErrorObserved { get; private set; }
        public long LastSolveElapsedTicks { get; private set; }
        public long LastReferenceElapsedTicks { get; private set; }
        public long CumulativeSolveElapsedTicks { get; private set; }
        public long CumulativeReferenceElapsedTicks { get; private set; }
        public long CumulativeDirtyMovedVertexCount { get; private set; }
        public long CumulativeDirtyTriangleCount { get; private set; }
        public long CumulativeNormalClosureVertexCount { get; private set; }

        public void MarkVertexDirty(int vertexIndex)
        {
            if ((uint)vertexIndex >= (uint)topology.VertexCount)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexIndex));
            }

            if (movedVertexStamps[vertexIndex] == batchGeneration)
            {
                return;
            }

            movedVertexStamps[vertexIndex] = batchGeneration;
            dirtyMovedVertices[dirtyMovedVertexCount++] = vertexIndex;
        }

        public void MarkVerticesDirty(int[] vertexIndices, int count)
        {
            if (vertexIndices == null)
            {
                throw new ArgumentNullException(nameof(vertexIndices));
            }

            if ((uint)count > (uint)vertexIndices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            for (int index = 0; index < count; index++)
            {
                MarkVertexDirty(vertexIndices[index]);
            }
        }

        public void MarkAllVerticesDirty()
        {
            for (int vertexIndex = 0; vertexIndex < topology.VertexCount; vertexIndex++)
            {
                MarkVertexDirty(vertexIndex);
            }
        }

        /// <summary>
        /// Drops a batch that was rolled back before its geometry became authoritative.
        /// No topology state is changed until FinalizeBatch is called.
        /// </summary>
        public void DiscardPendingBatch()
        {
            dirtyMovedVertexCount = 0;
            AdvanceBatchGeneration();
        }

        /// <summary>
        /// Restores the mutable topology accumulators to the immutable source state. Copying only
        /// the public normal stream would leave stale face vectors behind and corrupt the next
        /// incremental deformation after reset.
        /// </summary>
        internal void ResetToInitialState()
        {
            topology.CopyInitialFaceVectorsTo(currentFaceVectors);
            topology.CopyInitialVertexFaceSumsTo(vertexFaceSums);
            dirtyMovedVertexCount = 0;
            cacheRequiresFullRebuild = false;
            LastDirtyMovedVertexCount = 0;
            LastDirtyTriangleCount = 0;
            LastNormalClosureVertexCount = 0;
            LastUsedFullFallback = false;
            LastReferenceComparedVertexCount = 0;
            LastReferenceMaxError = 0f;
            LastSolveElapsedTicks = 0L;
            LastReferenceElapsedTicks = 0L;
            FullFallbackCount = 0;
            ReferenceComparisonCount = 0;
            MaximumReferenceErrorObserved = 0f;
            CumulativeSolveElapsedTicks = 0L;
            CumulativeReferenceElapsedTicks = 0L;
            CumulativeDirtyMovedVertexCount = 0L;
            CumulativeDirtyTriangleCount = 0L;
            CumulativeNormalClosureVertexCount = 0L;
            AdvanceBatchGeneration();
        }

        public DirtyNormalSolveResult FinalizeBatch(
            Vector3[] currentPositions,
            Vector3[] currentNormals,
            bool forceFullRebuild = false,
            bool compareWithFullReference = false)
        {
            ValidateGeometryBuffers(currentPositions, currentNormals);

            LastReferenceComparedVertexCount = 0;
            LastReferenceMaxError = 0f;
            LastReferenceElapsedTicks = 0L;

            long solveStart = Stopwatch.GetTimestamp();
            int movedCount = dirtyMovedVertexCount;
            int dirtyTriangleCount = 0;
            int closureVertexCount = 0;
            bool usedFullFallback = false;

            if (movedCount > 0)
            {
                CollectDirtyTrianglesAndNormalClosure(
                    movedCount,
                    out dirtyTriangleCount,
                    out closureVertexCount);

                bool ratioRequestsFullRebuild =
                    topology.TriangleCount > 0 &&
                    dirtyTriangleCount >=
                    Mathf.CeilToInt(topology.TriangleCount * fullRebuildTriangleRatio);
                usedFullFallback =
                    forceFullRebuild || cacheRequiresFullRebuild || ratioRequestsFullRebuild;

                if (usedFullFallback)
                {
                    cacheRequiresFullRebuild = !RebuildAllCaches(currentPositions);
                }
                else if (!UpdateDirtyTriangles(currentPositions, dirtyTriangleCount))
                {
                    usedFullFallback = true;
                    cacheRequiresFullRebuild = !RebuildAllCaches(currentPositions);
                }

                NormalizeClosure(currentNormals, closureVertexCount);
            }

            long solveElapsed = Stopwatch.GetTimestamp() - solveStart;
            LastDirtyMovedVertexCount = movedCount;
            LastDirtyTriangleCount = dirtyTriangleCount;
            LastNormalClosureVertexCount = closureVertexCount;
            LastUsedFullFallback = usedFullFallback;
            LastSolveElapsedTicks = solveElapsed;
            CumulativeSolveElapsedTicks += solveElapsed;
            CumulativeDirtyMovedVertexCount += movedCount;
            CumulativeDirtyTriangleCount += dirtyTriangleCount;
            CumulativeNormalClosureVertexCount += closureVertexCount;
            if (usedFullFallback)
            {
                FullFallbackCount++;
            }

            if (compareWithFullReference && closureVertexCount > 0)
            {
                CompareWithFullReference(currentPositions, currentNormals, closureVertexCount);
            }

            dirtyMovedVertexCount = 0;
            AdvanceBatchGeneration();

            return new DirtyNormalSolveResult(
                movedCount,
                dirtyTriangleCount,
                closureVertexCount,
                usedFullFallback,
                solveElapsed,
                LastReferenceComparedVertexCount,
                LastReferenceMaxError,
                LastReferenceElapsedTicks);
        }

        public Vector3 GetCurrentFaceVector(int triangleIndex)
        {
            if ((uint)triangleIndex >= (uint)topology.TriangleCount)
            {
                throw new ArgumentOutOfRangeException(nameof(triangleIndex));
            }

            return currentFaceVectors[triangleIndex];
        }

        public Vector3 GetCurrentVertexFaceSum(int vertexIndex)
        {
            ValidateVertexIndex(vertexIndex);
            return vertexFaceSums[vertexIndex];
        }

        public Vector3 GetLastReferenceNormal(int vertexIndex)
        {
            ValidateVertexIndex(vertexIndex);
            if (ReferenceComparisonCount <= 0)
            {
                throw new InvalidOperationException("No full reference comparison has been run.");
            }

            return referenceNormals[vertexIndex];
        }

        private void CollectDirtyTrianglesAndNormalClosure(
            int movedCount,
            out int dirtyTriangleCount,
            out int closureVertexCount)
        {
            int[] adjacencyOffsets = topology.VertexIncidentTriangleOffsetsUnsafe;
            int[] adjacencyTriangles = topology.VertexIncidentTrianglesUnsafe;
            int[] triangleVertices = topology.TriangleVertexIndicesUnsafe;
            dirtyTriangleCount = 0;

            for (int dirtyIndex = 0; dirtyIndex < movedCount; dirtyIndex++)
            {
                int vertexIndex = dirtyMovedVertices[dirtyIndex];
                int end = adjacencyOffsets[vertexIndex + 1];
                for (int adjacencyIndex = adjacencyOffsets[vertexIndex];
                     adjacencyIndex < end;
                     adjacencyIndex++)
                {
                    int triangleIndex = adjacencyTriangles[adjacencyIndex];
                    if (triangleStamps[triangleIndex] == batchGeneration)
                    {
                        continue;
                    }

                    triangleStamps[triangleIndex] = batchGeneration;
                    dirtyTriangles[dirtyTriangleCount++] = triangleIndex;
                }
            }

            closureVertexCount = 0;
            for (int dirtyIndex = 0; dirtyIndex < dirtyTriangleCount; dirtyIndex++)
            {
                int triangleOffset = dirtyTriangles[dirtyIndex] * 3;
                AddNormalClosureVertex(triangleVertices[triangleOffset], ref closureVertexCount);
                AddNormalClosureVertex(triangleVertices[triangleOffset + 1], ref closureVertexCount);
                AddNormalClosureVertex(triangleVertices[triangleOffset + 2], ref closureVertexCount);
            }
        }

        private void AddNormalClosureVertex(int vertexIndex, ref int closureVertexCount)
        {
            if (normalClosureStamps[vertexIndex] == batchGeneration)
            {
                return;
            }

            normalClosureStamps[vertexIndex] = batchGeneration;
            normalClosureVertices[closureVertexCount++] = vertexIndex;
        }

        private bool UpdateDirtyTriangles(Vector3[] positions, int count)
        {
            int[] triangleVertices = topology.TriangleVertexIndicesUnsafe;
            bool sumsRemainFinite = true;

            for (int dirtyIndex = 0; dirtyIndex < count; dirtyIndex++)
            {
                int triangleIndex = dirtyTriangles[dirtyIndex];
                int triangleOffset = triangleIndex * 3;
                int vertexA = triangleVertices[triangleOffset];
                int vertexB = triangleVertices[triangleOffset + 1];
                int vertexC = triangleVertices[triangleOffset + 2];
                Vector3 oldFaceVector = currentFaceVectors[triangleIndex];

                // Each cached sum contains this triangle's previous area vector. Remove it from
                // all three corners before installing the face vector from the final batch state.
                sumsRemainFinite &= AddToVertexSum(vertexA, -oldFaceVector);
                sumsRemainFinite &= AddToVertexSum(vertexB, -oldFaceVector);
                sumsRemainFinite &= AddToVertexSum(vertexC, -oldFaceVector);

                MeshTopologyCache.TryCalculateFaceVector(
                    positions[vertexA],
                    positions[vertexB],
                    positions[vertexC],
                    out Vector3 newFaceVector);
                currentFaceVectors[triangleIndex] = newFaceVector;

                sumsRemainFinite &= AddToVertexSum(vertexA, newFaceVector);
                sumsRemainFinite &= AddToVertexSum(vertexB, newFaceVector);
                sumsRemainFinite &= AddToVertexSum(vertexC, newFaceVector);
            }

            return sumsRemainFinite;
        }

        private bool RebuildAllCaches(Vector3[] positions)
        {
            Array.Clear(vertexFaceSums, 0, vertexFaceSums.Length);
            int[] triangleVertices = topology.TriangleVertexIndicesUnsafe;
            bool sumsRemainFinite = true;

            for (int triangleIndex = 0; triangleIndex < topology.TriangleCount; triangleIndex++)
            {
                int triangleOffset = triangleIndex * 3;
                int vertexA = triangleVertices[triangleOffset];
                int vertexB = triangleVertices[triangleOffset + 1];
                int vertexC = triangleVertices[triangleOffset + 2];
                MeshTopologyCache.TryCalculateFaceVector(
                    positions[vertexA],
                    positions[vertexB],
                    positions[vertexC],
                    out Vector3 faceVector);
                currentFaceVectors[triangleIndex] = faceVector;

                sumsRemainFinite &= AddToVertexSum(vertexA, faceVector);
                sumsRemainFinite &= AddToVertexSum(vertexB, faceVector);
                sumsRemainFinite &= AddToVertexSum(vertexC, faceVector);
            }

            return sumsRemainFinite;
        }

        private bool AddToVertexSum(int vertexIndex, Vector3 contribution)
        {
            Vector3 sum = vertexFaceSums[vertexIndex] + contribution;
            if (!MeshTopologyCache.IsFinite(sum))
            {
                vertexFaceSums[vertexIndex] = Vector3.zero;
                return false;
            }

            vertexFaceSums[vertexIndex] = sum;
            return true;
        }

        private void NormalizeClosure(Vector3[] normals, int count)
        {
            for (int index = 0; index < count; index++)
            {
                int vertexIndex = normalClosureVertices[index];
                normals[vertexIndex] = NormalizeOrFallback(
                    vertexFaceSums[vertexIndex],
                    fallbackNormals[vertexIndex]);
            }
        }

        private void CompareWithFullReference(
            Vector3[] positions,
            Vector3[] normals,
            int closureVertexCount)
        {
            long referenceStart = Stopwatch.GetTimestamp();
            Array.Clear(referenceVertexFaceSums, 0, referenceVertexFaceSums.Length);
            int[] triangleVertices = topology.TriangleVertexIndicesUnsafe;

            for (int triangleIndex = 0; triangleIndex < topology.TriangleCount; triangleIndex++)
            {
                int triangleOffset = triangleIndex * 3;
                int vertexA = triangleVertices[triangleOffset];
                int vertexB = triangleVertices[triangleOffset + 1];
                int vertexC = triangleVertices[triangleOffset + 2];
                MeshTopologyCache.TryCalculateFaceVector(
                    positions[vertexA],
                    positions[vertexB],
                    positions[vertexC],
                    out Vector3 faceVector);
                AddFiniteReferenceSum(vertexA, faceVector);
                AddFiniteReferenceSum(vertexB, faceVector);
                AddFiniteReferenceSum(vertexC, faceVector);
            }

            for (int vertexIndex = 0; vertexIndex < topology.VertexCount; vertexIndex++)
            {
                referenceNormals[vertexIndex] = NormalizeOrFallback(
                    referenceVertexFaceSums[vertexIndex],
                    fallbackNormals[vertexIndex]);
            }

            float maximumError = 0f;
            for (int index = 0; index < closureVertexCount; index++)
            {
                int vertexIndex = normalClosureVertices[index];
                Vector3 delta = normals[vertexIndex] - referenceNormals[vertexIndex];
                float squaredError = delta.sqrMagnitude;
                float error = MeshTopologyCache.IsFinite(squaredError)
                    ? Mathf.Sqrt(Mathf.Max(0f, squaredError))
                    : float.MaxValue;
                if (error > maximumError)
                {
                    maximumError = error;
                }
            }

            long elapsed = Stopwatch.GetTimestamp() - referenceStart;
            ReferenceComparisonCount++;
            LastReferenceComparedVertexCount = closureVertexCount;
            LastReferenceMaxError = maximumError;
            LastReferenceElapsedTicks = elapsed;
            CumulativeReferenceElapsedTicks += elapsed;
            if (maximumError > MaximumReferenceErrorObserved)
            {
                MaximumReferenceErrorObserved = maximumError;
            }
        }

        private void AddFiniteReferenceSum(int vertexIndex, Vector3 contribution)
        {
            Vector3 sum = referenceVertexFaceSums[vertexIndex] + contribution;
            referenceVertexFaceSums[vertexIndex] = MeshTopologyCache.IsFinite(sum)
                ? sum
                : Vector3.zero;
        }

        private static Vector3 NormalizeOrFallback(Vector3 value, Vector3 fallback)
        {
            float squaredMagnitude = value.sqrMagnitude;
            if (MeshTopologyCache.IsFinite(value) &&
                MeshTopologyCache.IsFinite(squaredMagnitude) &&
                squaredMagnitude > MinimumNormalSquaredMagnitude)
            {
                Vector3 normalized = value * (1f / Mathf.Sqrt(squaredMagnitude));
                if (MeshTopologyCache.IsFinite(normalized))
                {
                    return normalized;
                }
            }

            float fallbackSquaredMagnitude = fallback.sqrMagnitude;
            if (MeshTopologyCache.IsFinite(fallback) &&
                MeshTopologyCache.IsFinite(fallbackSquaredMagnitude) &&
                fallbackSquaredMagnitude > MinimumNormalSquaredMagnitude)
            {
                return fallback * (1f / Mathf.Sqrt(fallbackSquaredMagnitude));
            }

            return Vector3.up;
        }

        private void ValidateGeometryBuffers(Vector3[] positions, Vector3[] normals)
        {
            if (positions == null)
            {
                throw new ArgumentNullException(nameof(positions));
            }

            if (normals == null)
            {
                throw new ArgumentNullException(nameof(normals));
            }

            if (positions.Length != topology.VertexCount)
            {
                throw new ArgumentException(
                    $"Position count must be {topology.VertexCount}, but was {positions.Length}.",
                    nameof(positions));
            }

            if (normals.Length != topology.VertexCount)
            {
                throw new ArgumentException(
                    $"Normal count must be {topology.VertexCount}, but was {normals.Length}.",
                    nameof(normals));
            }
        }

        private void ValidateVertexIndex(int vertexIndex)
        {
            if ((uint)vertexIndex >= (uint)topology.VertexCount)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexIndex));
            }
        }

        private void AdvanceBatchGeneration()
        {
            if (batchGeneration == int.MaxValue)
            {
                Array.Clear(movedVertexStamps, 0, movedVertexStamps.Length);
                Array.Clear(triangleStamps, 0, triangleStamps.Length);
                Array.Clear(normalClosureStamps, 0, normalClosureStamps.Length);
                batchGeneration = 1;
                return;
            }

            batchGeneration++;
        }
    }
}
