using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Impacts;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ImpactLab.Deformation
{
    public interface IRuntimeMeshDataView
    {
        Mesh SourceMesh { get; }
        Mesh RuntimeMesh { get; }
        int VertexCount { get; }
        int GroupCount { get; }
        int SubMeshCount { get; }
        int TriangleCount { get; }
        Bounds OriginalBounds { get; }
        Bounds ConservativeBounds { get; }
        string GeometryFingerprint { get; }
        bool IsDirty { get; }
        bool HasDirtyGeometry { get; }
        bool HasPendingNormalSolve { get; }
        bool HasTangentRebuildRequested { get; }
        bool IsResetPending { get; }
        bool IsExactOriginalState { get; }
        bool IsDisposed { get; }
        int FullScanFallbackCount { get; }
        int SpatialFullScanFallbackCount { get; }
        int SpatialLinearFallbackCount { get; }
        int LastSpatialCandidateCount { get; }
        int LastSpatialCellVisitCount { get; }
        long LastSpatialQueryStopwatchTicks { get; }
        int LastDirtyVertexCount { get; }
        int LastDirtyTriangleCount { get; }
        int LastNormalClosureVertexCount { get; }
        int NormalFullFallbackCount { get; }
        int NormalReferenceComparisonCount { get; }
        float LastNormalReferenceMaxError { get; }
        long LastNormalSolveStopwatchTicks { get; }
        long LastNormalReferenceStopwatchTicks { get; }
        long LastMeshUploadStopwatchTicks { get; }
        long LastTangentRebuildStopwatchTicks { get; }
        long PositionUploadCount { get; }
        long NormalSolveCount { get; }
        long NormalUploadCount { get; }
        long TangentRebuildCount { get; }
        long BoundsUpdateCount { get; }
        IReadOnlyList<Vector3> OriginalVertices { get; }
        IReadOnlyList<Vector3> CurrentVertices { get; }
        IReadOnlyList<Vector3> OriginalNormals { get; }
        IReadOnlyList<Vector3> CurrentNormals { get; }
        IReadOnlyList<Vector4> OriginalTangents { get; }
        IReadOnlyList<Vector4> CurrentTangents { get; }
        Vector3 GetOriginalVertex(int vertexIndex);
        Vector3 GetCurrentVertex(int vertexIndex);
        IReadOnlyList<int> GetSubmeshTriangles(int submeshIndex);
    }

    [Flags]
    public enum RuntimeMeshDataFailure
    {
        None = 0,
        MissingMeshFilter = 1 << 0,
        MissingSourceMesh = 1 << 1,
        SourceMeshNotReadable = 1 << 2,
        EmptyMesh = 1 << 3,
        InvalidNormals = 1 << 4,
        InvalidTangents = 1 << 5,
        UnsupportedTopology = 1 << 6,
        InvalidTriangles = 1 << 7,
        DegenerateTriangles = 1 << 8,
        MissingBakeData = 1 << 9,
        BakeMeshMismatch = 1 << 10,
        InvalidDisplacementGroups = 1 << 11,
        InvalidSpatialCellSize = 1 << 12,
        InvalidMaximumDisplacement = 1 << 13,
        RuntimeCloneFailed = 1 << 14,
        InvalidVertexData = 1 << 15,
        BakeFingerprintMismatch = 1 << 16,
        MissingUvForTangentRecalculation = 1 << 17
    }

    internal readonly struct RuntimeDentApplication
    {
        internal RuntimeDentApplication(
            int candidateGroups,
            int affectedGroups,
            int affectedVertices,
            int cumulativeClamps,
            int triangleBackoffs,
            bool rejectedByTriangleSafety)
        {
            CandidateGroups = candidateGroups;
            AffectedGroups = affectedGroups;
            AffectedVertices = affectedVertices;
            CumulativeClamps = cumulativeClamps;
            TriangleBackoffs = triangleBackoffs;
            RejectedByTriangleSafety = rejectedByTriangleSafety;
        }

        internal int CandidateGroups { get; }
        internal int AffectedGroups { get; }
        internal int AffectedVertices { get; }
        internal int CumulativeClamps { get; }
        internal int TriangleBackoffs { get; }
        internal bool RejectedByTriangleSafety { get; }
        internal bool ChangedGeometry => AffectedVertices > 0 && !RejectedByTriangleSafety;
    }

    internal readonly struct RuntimeDentAccumulation
    {
        internal RuntimeDentAccumulation(
            int candidateGroups,
            int affectedGroups,
            int affectedVertices)
        {
            CandidateGroups = candidateGroups;
            AffectedGroups = affectedGroups;
            AffectedVertices = affectedVertices;
        }

        internal int CandidateGroups { get; }
        internal int AffectedGroups { get; }
        internal int AffectedVertices { get; }
    }

    internal readonly struct RuntimeDentBatchApplication
    {
        internal RuntimeDentBatchApplication(
            int affectedGroups,
            int affectedVertices,
            int cumulativeClamps,
            int triangleBackoffs,
            bool rejectedByTriangleSafety)
        {
            AffectedGroups = affectedGroups;
            AffectedVertices = affectedVertices;
            CumulativeClamps = cumulativeClamps;
            TriangleBackoffs = triangleBackoffs;
            RejectedByTriangleSafety = rejectedByTriangleSafety;
        }

        internal int AffectedGroups { get; }
        internal int AffectedVertices { get; }
        internal int CumulativeClamps { get; }
        internal int TriangleBackoffs { get; }
        internal bool RejectedByTriangleSafety { get; }
        internal bool ChangedGeometry =>
            AffectedVertices > 0 && !RejectedByTriangleSafety;
    }

    /// <summary>
    /// Instance-owned CPU geometry, topology and sparse spatial cache. All managed allocations
    /// happen during initialization; impact queries reuse fixed work buffers.
    /// </summary>
    public sealed class RuntimeMeshData : IRuntimeMeshDataView
    {
        private const float MinimumOriginalTriangleDoubleArea = 0.0000000001f;
        private const float MinimumDeltaSquared = 0.00000000000001f;
        private const float TwoPi = Mathf.PI * 2f;

        private readonly Mesh sourceMesh;
        private Mesh runtimeMesh;
        private readonly Vector3[] originalVertices;
        private readonly Vector3[] currentVertices;
        private readonly Vector3[] restoreStartVertices;
        private readonly Vector3[] originalNormals;
        private readonly Vector3[] currentNormals;
        private readonly Vector4[] originalTangents;
        private readonly Vector4[] currentTangents;
        private readonly int[][] submeshTriangles;
        private readonly ReadOnlyCollection<int>[] submeshTriangleViews;
        private readonly SeamDisplacementMap seamDisplacementMap;
        private readonly MeshSpatialGrid spatialGrid;
        private readonly MeshTopologyCache topologyCache;
        private readonly DirtyNormalSolver dirtyNormalSolver;
        private readonly int[] candidateGroups;
        private readonly int[] touchedGroups;
        private readonly Vector3[] touchedOldDisplacements;
        private readonly Vector3[] touchedBaseDeltas;
        private readonly int[] touchedTriangles;
        private readonly int[] triangleStamps;
        private readonly int[] batchTouchedGroups;
        private readonly int[] batchGroupStamps;
        private readonly Vector3[] batchStartDisplacements;
        private readonly Vector3[] batchAccumulatedDeltas;
        private readonly int[] patchVertexStamps;
        private readonly Vector3[] patchBeforeByVertex;
        private readonly int[] lastPatchVertexIndices;
        private readonly Vector3[] lastPatchBeforePositions;
        private readonly Vector3[] lastPatchAfterPositions;
        private readonly ReadOnlyCollection<Vector3> originalVertexView;
        private readonly ReadOnlyCollection<Vector3> currentVertexView;
        private readonly ReadOnlyCollection<Vector3> originalNormalView;
        private readonly ReadOnlyCollection<Vector3> currentNormalView;
        private readonly ReadOnlyCollection<Vector4> originalTangentView;
        private readonly ReadOnlyCollection<Vector4> currentTangentView;
        private readonly List<Vector4> tangentReadback;
        private readonly Bounds originalBounds;
        private readonly Bounds conservativeBounds;
        private readonly string geometryFingerprint;
        private readonly float spatialCellSizeMeters;
        private readonly float maximumSupportedDisplacementMeters;

        private bool isDirty;
        private bool tangentDirty;
        private bool tangentRebuildRequested;
        private bool restoreOriginalTangentsOnUpload;
        private bool restoreOriginalBoundsOnUpload;
        private bool restoreNormalSolvePending;
        private bool isExactOriginalState = true;
        private bool isDisposed;
        private int currentTangentCount;
        private int triangleStampGeneration;
        private int batchGroupStampGeneration;
        private int batchTouchedGroupCount;
        private int patchVertexStampGeneration;
        private int lastPatchVertexCount;
        private bool impactBatchActive;
        private ulong batchBeforeStateHash;
        private ulong restoreStartStateHash;
        private ulong lastPatchHashBefore;
        private ulong lastPatchHashAfter;
        private long lastMeshUploadStopwatchTicks;
        private long lastTangentRebuildStopwatchTicks;
        private long positionUploadCount;
        private long normalSolveCount;
        private long normalUploadCount;
        private long tangentRebuildCount;
        private long boundsUpdateCount;

        private RuntimeMeshData(
            Mesh source,
            Mesh runtime,
            Vector3[] vertices,
            Vector3[] normals,
            Vector4[] tangents,
            int[][] trianglesBySubmesh,
            DeformationMeshBakeData bakeData,
            float spatialCellSize,
            float maximumSupportedDisplacement)
        {
            sourceMesh = source;
            runtimeMesh = runtime;
            originalVertices = vertices;
            currentVertices = (Vector3[])vertices.Clone();
            restoreStartVertices = new Vector3[vertices.Length];
            originalNormals = normals;
            currentNormals = (Vector3[])normals.Clone();
            originalTangents = tangents;
            // A source Mesh may legitimately omit tangents. Reserve the final-size cache once so
            // a later reference RecalculateTangents can populate it without resizing/allocating.
            currentTangents = tangents.Length == vertices.Length
                ? (Vector4[])tangents.Clone()
                : new Vector4[vertices.Length];
            currentTangentCount = tangents.Length;
            submeshTriangles = trianglesBySubmesh;
            submeshTriangleViews = new ReadOnlyCollection<int>[trianglesBySubmesh.Length];
            for (int submeshIndex = 0; submeshIndex < trianglesBySubmesh.Length; submeshIndex++)
            {
                submeshTriangleViews[submeshIndex] = Array.AsReadOnly(trianglesBySubmesh[submeshIndex]);
            }

            originalVertexView = Array.AsReadOnly(originalVertices);
            currentVertexView = Array.AsReadOnly(currentVertices);
            originalNormalView = Array.AsReadOnly(originalNormals);
            currentNormalView = Array.AsReadOnly(currentNormals);
            originalTangentView = Array.AsReadOnly(originalTangents);
            currentTangentView = Array.AsReadOnly(currentTangents);
            tangentReadback = new List<Vector4>(vertices.Length);
            originalBounds = source.bounds;
            conservativeBounds = source.bounds;
            conservativeBounds.Expand(maximumSupportedDisplacement * 2f);
            runtimeMesh.bounds = conservativeBounds;
            geometryFingerprint = bakeData.GeometryFingerprint;
            spatialCellSizeMeters = spatialCellSize;
            maximumSupportedDisplacementMeters = maximumSupportedDisplacement;

            seamDisplacementMap = new SeamDisplacementMap(bakeData, originalVertices);
            spatialGrid = new MeshSpatialGrid(seamDisplacementMap, spatialCellSizeMeters);
            topologyCache = new MeshTopologyCache(originalVertices, submeshTriangles);
            dirtyNormalSolver = new DirtyNormalSolver(topologyCache, originalNormals);

            candidateGroups = new int[GroupCount];
            touchedGroups = new int[GroupCount];
            touchedOldDisplacements = new Vector3[GroupCount];
            touchedBaseDeltas = new Vector3[GroupCount];
            touchedTriangles = new int[TriangleCount];
            triangleStamps = new int[TriangleCount];
            batchTouchedGroups = new int[GroupCount];
            batchGroupStamps = new int[GroupCount];
            batchStartDisplacements = new Vector3[GroupCount];
            batchAccumulatedDeltas = new Vector3[GroupCount];
            patchVertexStamps = new int[VertexCount];
            patchBeforeByVertex = new Vector3[VertexCount];
            lastPatchVertexIndices = new int[VertexCount];
            lastPatchBeforePositions = new Vector3[VertexCount];
            lastPatchAfterPositions = new Vector3[VertexCount];
            triangleStampGeneration = 1;
            batchGroupStampGeneration = 1;
            patchVertexStampGeneration = 1;
        }

        public Mesh SourceMesh => sourceMesh;
        public Mesh RuntimeMesh => runtimeMesh;
        public int VertexCount => originalVertices.Length;
        public int GroupCount => seamDisplacementMap.GroupCount;
        public int SubMeshCount => submeshTriangles.Length;
        public int TriangleCount => topologyCache.TriangleCount;
        public Bounds OriginalBounds => originalBounds;
        public Bounds ConservativeBounds => conservativeBounds;
        public string GeometryFingerprint => geometryFingerprint;
        public bool IsDirty => isDirty || tangentRebuildRequested;
        public bool HasDirtyGeometry => isDirty;
        public bool HasPendingNormalSolve => dirtyNormalSolver.HasPendingDirtyVertices;
        public bool HasTangentRebuildRequested => tangentRebuildRequested;
        public bool IsResetPending => restoreOriginalBoundsOnUpload;
        public bool IsExactOriginalState => isExactOriginalState;
        public bool IsDisposed => isDisposed;
        public int FullScanFallbackCount => spatialGrid.FullScanFallbackCount;
        public int SpatialFullScanFallbackCount => spatialGrid.FullScanFallbackCount;
        public int SpatialLinearFallbackCount => spatialGrid.LinearFallbackCount;
        public int LastSpatialCandidateCount => spatialGrid.LastCandidateCount;
        public int LastSpatialCellVisitCount => spatialGrid.LastVisitedCellCount;
        public long LastSpatialQueryStopwatchTicks => spatialGrid.LastQueryStopwatchTicks;
        public int LastDirtyVertexCount => dirtyNormalSolver.LastDirtyMovedVertexCount;
        public int LastDirtyTriangleCount => dirtyNormalSolver.LastDirtyTriangleCount;
        public int LastNormalClosureVertexCount => dirtyNormalSolver.LastNormalClosureVertexCount;
        public int NormalFullFallbackCount => dirtyNormalSolver.FullFallbackCount;
        public int NormalReferenceComparisonCount => dirtyNormalSolver.ReferenceComparisonCount;
        public float LastNormalReferenceMaxError => dirtyNormalSolver.LastReferenceMaxError;
        public long LastNormalSolveStopwatchTicks => dirtyNormalSolver.LastSolveElapsedTicks;
        public long LastNormalReferenceStopwatchTicks => dirtyNormalSolver.LastReferenceElapsedTicks;
        public long LastMeshUploadStopwatchTicks => lastMeshUploadStopwatchTicks;
        public long LastTangentRebuildStopwatchTicks => lastTangentRebuildStopwatchTicks;
        public long PositionUploadCount => positionUploadCount;
        public long NormalSolveCount => normalSolveCount;
        public long NormalUploadCount => normalUploadCount;
        public long TangentRebuildCount => tangentRebuildCount;
        public long BoundsUpdateCount => boundsUpdateCount;
        public IReadOnlyList<Vector3> OriginalVertices => originalVertexView;
        public IReadOnlyList<Vector3> CurrentVertices => currentVertexView;
        public IReadOnlyList<Vector3> OriginalNormals => originalNormalView;
        public IReadOnlyList<Vector3> CurrentNormals => currentNormalView;
        public IReadOnlyList<Vector4> OriginalTangents => originalTangentView;
        public IReadOnlyList<Vector4> CurrentTangents => currentTangentCount == 0
            ? originalTangentView
            : currentTangentView;

        public static bool TryCreate(
            MeshFilter meshFilter,
            DeformationMeshBakeData bakeData,
            float spatialCellSizeMeters,
            float maximumSupportedDisplacementMeters,
            TangentQualityMode tangentQualityMode,
            int ownerInstanceId,
            out RuntimeMeshData data,
            out RuntimeMeshDataFailure failure)
        {
            failure = ValidateSource(
                meshFilter,
                bakeData,
                spatialCellSizeMeters,
                maximumSupportedDisplacementMeters,
                tangentQualityMode);
            if (failure != RuntimeMeshDataFailure.None)
            {
                data = null;
                return false;
            }

            Mesh source = meshFilter.sharedMesh;
            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector4[] tangents = source.tangents;
            int[][] trianglesBySubmesh = new int[source.subMeshCount][];
            for (int submeshIndex = 0; submeshIndex < source.subMeshCount; submeshIndex++)
            {
                trianglesBySubmesh[submeshIndex] = source.GetIndices(submeshIndex, true);
            }

            Mesh runtime = Object.Instantiate(source);
            if (runtime == null)
            {
                data = null;
                failure = RuntimeMeshDataFailure.RuntimeCloneFailed;
                return false;
            }

            runtime.name = source.name + " [Runtime " + ownerInstanceId + "]";
            runtime.hideFlags = HideFlags.DontSave;
            runtime.MarkDynamic();

            try
            {
                data = new RuntimeMeshData(
                    source,
                    runtime,
                    vertices,
                    normals,
                    tangents,
                    trianglesBySubmesh,
                    bakeData,
                    spatialCellSizeMeters,
                    maximumSupportedDisplacementMeters);
                failure = RuntimeMeshDataFailure.None;
                return true;
            }
            catch
            {
                DestroyRuntimeMesh(runtime);
                data = null;
                failure = RuntimeMeshDataFailure.InvalidDisplacementGroups;
                return false;
            }
        }

        public Vector3 GetOriginalVertex(int vertexIndex)
        {
            ThrowIfDisposed();
            return originalVertices[vertexIndex];
        }

        public Vector3 GetCurrentVertex(int vertexIndex)
        {
            ThrowIfDisposed();
            return currentVertices[vertexIndex];
        }

        public IReadOnlyList<int> GetSubmeshTriangles(int submeshIndex)
        {
            ThrowIfDisposed();
            if (submeshIndex < 0 || submeshIndex >= submeshTriangleViews.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(submeshIndex));
            }

            return submeshTriangleViews[submeshIndex];
        }

        internal void BeginImpactBatch()
        {
            ThrowIfDisposed();
            if (impactBatchActive)
            {
                CancelImpactBatch();
            }

            if (batchGroupStampGeneration == int.MaxValue)
            {
                Array.Clear(batchGroupStamps, 0, batchGroupStamps.Length);
                batchGroupStampGeneration = 1;
            }
            else
            {
                batchGroupStampGeneration++;
            }

            batchTouchedGroupCount = 0;
            ClearLastPatch();
            batchBeforeStateHash = CalculatePositionStateHash(
                currentVertices,
                currentVertices.Length);
            impactBatchActive = true;
        }

        internal RuntimeDentAccumulation AccumulateRequest(
            in DeformationRequest request,
            Vector3 localPoint,
            Vector3 localDirection)
        {
            ThrowIfDisposed();
            if (!impactBatchActive ||
                !request.IsValid ||
                !ImpactUnitValidator.IsFiniteVector(localPoint) ||
                !ImpactUnitValidator.TryNormalizeDirection(
                    localDirection,
                    out localDirection))
            {
                return default;
            }

            int candidateGroupCount = 0;
            int touchedGroupCount = 0;
            using (DeformationProfiler.SpatialQuery.Auto())
            {
                CollectAffectedGroups(
                    in request,
                    localPoint,
                    localDirection,
                    ref candidateGroupCount,
                    ref touchedGroupCount);
            }

            int affectedVertices = 0;
            for (int touchedIndex = 0;
                 touchedIndex < touchedGroupCount;
                 touchedIndex++)
            {
                int groupIndex = touchedGroups[touchedIndex];
                affectedVertices +=
                    seamDisplacementMap.GetGroupVertexCount(groupIndex);
                if (batchGroupStamps[groupIndex] != batchGroupStampGeneration)
                {
                    batchGroupStamps[groupIndex] = batchGroupStampGeneration;
                    batchTouchedGroups[batchTouchedGroupCount++] = groupIndex;
                    batchStartDisplacements[groupIndex] =
                        touchedOldDisplacements[touchedIndex];
                    batchAccumulatedDeltas[groupIndex] =
                        touchedBaseDeltas[touchedIndex];
                }
                else
                {
                    batchAccumulatedDeltas[groupIndex] +=
                        touchedBaseDeltas[touchedIndex];
                }
            }

            return new RuntimeDentAccumulation(
                candidateGroupCount,
                touchedGroupCount,
                affectedVertices);
        }

        internal RuntimeDentBatchApplication CommitImpactBatch(
            int maximumTriangleBackoffSteps,
            float minimumTriangleAreaRatio)
        {
            ThrowIfDisposed();
            if (!impactBatchActive)
            {
                return default;
            }

            int groupCount = batchTouchedGroupCount;
            if (groupCount == 0)
            {
                impactBatchActive = false;
                ClearLastPatch();
                return default;
            }

            for (int index = 0; index < groupCount; index++)
            {
                int groupIndex = batchTouchedGroups[index];
                touchedGroups[index] = groupIndex;
                touchedOldDisplacements[index] =
                    batchStartDisplacements[groupIndex];
            }

            int touchedTriangleCount = BuildTouchedTriangleSet(groupCount);
            int triangleBackoffs = 0;
            int finalClampCount = 0;
            int finalAffectedGroups = 0;
            int finalAffectedVertices = 0;
            bool accepted = false;
            float scale = 1f;

            try
            {
                using (DeformationProfiler.DentSolve.Auto())
                {
                    for (int attempt = 0;
                         attempt <= maximumTriangleBackoffSteps;
                         attempt++)
                    {
                        RestoreAccumulatedBatch(groupCount);
                        ApplyAccumulatedBatch(
                            groupCount,
                            scale,
                            out int clampCount,
                            out int affectedGroups,
                            out int affectedVertices);

                        bool safe;
                        using (DeformationProfiler.TriangleSafety.Auto())
                        {
                            safe = ValidateTouchedTriangles(
                                touchedTriangleCount,
                                minimumTriangleAreaRatio);
                        }

                        if (safe)
                        {
                            accepted = true;
                            finalClampCount = clampCount;
                            finalAffectedGroups = affectedGroups;
                            finalAffectedVertices = affectedVertices;
                            break;
                        }

                        triangleBackoffs++;
                        scale *= 0.5f;
                    }
                }

                if (!accepted)
                {
                    RestoreAccumulatedBatch(groupCount);
                    ClearLastPatch();
                    return new RuntimeDentBatchApplication(
                        0,
                        0,
                        0,
                        triangleBackoffs,
                        true);
                }

                if (finalAffectedVertices > 0)
                {
                    MarkAcceptedTouchedVertices(groupCount);
                    CaptureCommittedImpactPatch(groupCount);
                    isDirty = true;
                    isExactOriginalState = false;
                    restoreOriginalTangentsOnUpload = false;
                }

                return new RuntimeDentBatchApplication(
                    finalAffectedGroups,
                    finalAffectedVertices,
                    finalClampCount,
                    triangleBackoffs,
                    false);
            }
            catch
            {
                RestoreAccumulatedBatch(groupCount);
                throw;
            }
            finally
            {
                impactBatchActive = false;
                batchTouchedGroupCount = 0;
            }
        }

        internal void CancelImpactBatch()
        {
            impactBatchActive = false;
            batchTouchedGroupCount = 0;
            ClearLastPatch();
        }

        internal RuntimeDentApplication ApplyRequest(
            in DeformationRequest request,
            Vector3 localPoint,
            Vector3 localDirection,
            int maximumTriangleBackoffSteps,
            float minimumTriangleAreaRatio)
        {
            ThrowIfDisposed();
            if (!request.IsValid)
            {
                return default;
            }

            if (!ImpactUnitValidator.IsFiniteVector(localPoint) ||
                !ImpactUnitValidator.TryNormalizeDirection(localDirection, out localDirection))
            {
                return default;
            }

            int candidateGroupCount = 0;
            int touchedGroupCount = 0;
            using (DeformationProfiler.SpatialQuery.Auto())
            {
                CollectAffectedGroups(
                    in request,
                    localPoint,
                    localDirection,
                    ref candidateGroupCount,
                    ref touchedGroupCount);
            }

            if (touchedGroupCount == 0)
            {
                return new RuntimeDentApplication(
                    candidateGroupCount,
                    0,
                    0,
                    0,
                    0,
                    false);
            }

            int touchedTriangleCount = BuildTouchedTriangleSet(touchedGroupCount);
            int triangleBackoffs = 0;
            int finalClampCount = 0;
            int finalAffectedGroups = 0;
            int finalAffectedVertices = 0;
            bool accepted = false;
            float scale = 1f;

            using (DeformationProfiler.DentSolve.Auto())
            {
                for (int attempt = 0; attempt <= maximumTriangleBackoffSteps; attempt++)
                {
                    RestoreTouchedGroups(touchedGroupCount);
                    ApplyTouchedGroups(
                        touchedGroupCount,
                        scale,
                        maximumSupportedDisplacementMeters,
                        out int clampCount,
                        out int affectedGroups,
                        out int affectedVertices);

                    bool safe;
                    using (DeformationProfiler.TriangleSafety.Auto())
                    {
                        safe = ValidateTouchedTriangles(
                            touchedTriangleCount,
                            minimumTriangleAreaRatio);
                    }

                    if (safe)
                    {
                        accepted = true;
                        finalClampCount = clampCount;
                        finalAffectedGroups = affectedGroups;
                        finalAffectedVertices = affectedVertices;
                        break;
                    }

                    triangleBackoffs++;
                    scale *= 0.5f;
                }
            }

            if (!accepted)
            {
                RestoreTouchedGroups(touchedGroupCount);
                return new RuntimeDentApplication(
                    candidateGroupCount,
                    0,
                    0,
                    0,
                    triangleBackoffs,
                    true);
            }

            if (finalAffectedVertices > 0)
            {
                MarkAcceptedTouchedVertices(touchedGroupCount);
                isDirty = true;
                isExactOriginalState = false;
                // A reset may have staged the original tangent stream for a later coalesced
                // upload. A valid impact arriving before that upload makes that stream stale:
                // retain the normal/tangent dirty work produced by this factual geometry state.
                restoreOriginalTangentsOnUpload = false;
            }

            return new RuntimeDentApplication(
                candidateGroupCount,
                finalAffectedGroups,
                finalAffectedVertices,
                finalClampCount,
                triangleBackoffs,
                false);
        }

        internal DirtyNormalSolveResult FinalizeNormalBatch(
            bool compareWithFullReference,
            bool forceFullRebuild = false)
        {
            ThrowIfDisposed();
            using (DeformationProfiler.DirtyNormalSolve.Auto())
            {
                forceFullRebuild |= restoreNormalSolvePending;
                DirtyNormalSolveResult result;
                if (compareWithFullReference)
                {
                    using (DeformationProfiler.ReferenceNormals.Auto())
                    {
                        result = dirtyNormalSolver.FinalizeBatch(
                            currentVertices,
                            currentNormals,
                            forceFullRebuild,
                            true);
                    }
                }
                else
                {
                    result = dirtyNormalSolver.FinalizeBatch(
                        currentVertices,
                        currentNormals,
                        forceFullRebuild,
                        false);
                }

                normalSolveCount++;
                if (result.ChangedNormals)
                {
                    tangentDirty = true;
                }

                restoreNormalSolvePending = false;

                return result;
            }
        }

        internal bool FinalizePendingNormalBatch(bool compareWithFullReference)
        {
            ThrowIfDisposed();
            if (!dirtyNormalSolver.HasPendingDirtyVertices)
            {
                restoreNormalSolvePending = false;
                return false;
            }

            FinalizeNormalBatch(compareWithFullReference, restoreNormalSolvePending);
            return true;
        }

        internal bool HasPendingTangentRebuild => tangentDirty;

        internal bool RequestTangentRebuild()
        {
            ThrowIfDisposed();
            if (!tangentDirty)
            {
                return false;
            }

            tangentRebuildRequested = true;
            return true;
        }

        /// <summary>
        /// Resets all mutable geometry and incremental-normal state. The render Mesh is updated by
        /// the normal frame gate; its bounds shrink to the exact source bounds only after the
        /// original vertex stream has been committed in that same operation.
        /// </summary>
        internal void ResetToOriginal()
        {
            ThrowIfDisposed();
            Array.Copy(originalVertices, currentVertices, originalVertices.Length);
            Array.Copy(originalNormals, currentNormals, originalNormals.Length);
            if (originalTangents.Length == currentTangents.Length)
            {
                Array.Copy(originalTangents, currentTangents, originalTangents.Length);
            }
            else
            {
                Array.Clear(currentTangents, 0, currentTangents.Length);
            }

            currentTangentCount = originalTangents.Length;
            dirtyNormalSolver.ResetToInitialState();
            spatialGrid.ResetDiagnostics();
            isDirty = true;
            tangentDirty = false;
            tangentRebuildRequested = false;
            restoreOriginalTangentsOnUpload = true;
            restoreOriginalBoundsOnUpload = true;
            restoreNormalSolvePending = false;
            isExactOriginalState = true;
        }

        /// <summary>
        /// Captures the factual CPU state once for a normalized smooth restore. The buffer is
        /// instance-owned and preallocated, so starting a restore does not allocate.
        /// </summary>
        internal float CaptureRestoreStart()
        {
            ThrowIfDisposed();
            Array.Copy(currentVertices, restoreStartVertices, currentVertices.Length);
            restoreStartStateHash = CalculatePositionStateHash(
                restoreStartVertices,
                restoreStartVertices.Length);
            float maximumDistanceSquared = 0f;
            for (int vertexIndex = 0; vertexIndex < currentVertices.Length; vertexIndex++)
            {
                float distanceSquared =
                    (restoreStartVertices[vertexIndex] - originalVertices[vertexIndex]).sqrMagnitude;
                if (distanceSquared > maximumDistanceSquared)
                {
                    maximumDistanceSquared = distanceSquared;
                }
            }

            return Mathf.Sqrt(maximumDistanceSquared);
        }

        /// <summary>
        /// Captures one terminal restore transaction from the factual state saved by
        /// CaptureRestoreStart to the current CPU state. The returned buffers are owned by this
        /// instance and remain valid only until the next impact/restore capture.
        /// </summary>
        internal bool CaptureRestoreTransitionPatch()
        {
            ThrowIfDisposed();
            ClearLastPatch();
            for (int vertexIndex = 0;
                 vertexIndex < currentVertices.Length;
                 vertexIndex++)
            {
                Vector3 before = restoreStartVertices[vertexIndex];
                Vector3 after = currentVertices[vertexIndex];
                if (PositionsEqual(before, after))
                {
                    continue;
                }

                int patchIndex = lastPatchVertexCount++;
                lastPatchVertexIndices[patchIndex] = vertexIndex;
                lastPatchBeforePositions[patchIndex] = before;
                lastPatchAfterPositions[patchIndex] = after;
            }

            if (lastPatchVertexCount == 0)
            {
                return false;
            }

            lastPatchHashBefore = restoreStartStateHash != 0UL
                ? restoreStartStateHash
                : CalculatePositionStateHash(
                    restoreStartVertices,
                    restoreStartVertices.Length);
            lastPatchHashAfter = CalculatePositionStateHash(
                currentVertices,
                currentVertices.Length);
            return true;
        }

        /// <summary>
        /// Evaluates original + (capturedStart - original) * (1-progress). It never interpolates
        /// from the previous sample, so progress is independent of render FPS and tick chunking.
        /// The terminal path deliberately delegates to ResetToOriginal for byte-exact streams.
        /// </summary>
        internal bool ApplyRestoreProgress(float normalizedProgress)
        {
            ThrowIfDisposed();
            if (float.IsNaN(normalizedProgress) || float.IsInfinity(normalizedProgress))
            {
                throw new ArgumentOutOfRangeException(nameof(normalizedProgress));
            }

            if (normalizedProgress >= 1f)
            {
                ResetToOriginal();
                return true;
            }

            if (normalizedProgress <= 0f)
            {
                return false;
            }

            float remaining = 1f - normalizedProgress;
            bool changed = false;
            for (int vertexIndex = 0; vertexIndex < currentVertices.Length; vertexIndex++)
            {
                Vector3 original = originalVertices[vertexIndex];
                Vector3 restored = original +
                                   (restoreStartVertices[vertexIndex] - original) * remaining;
                Vector3 current = currentVertices[vertexIndex];
                if (current.x != restored.x ||
                    current.y != restored.y ||
                    current.z != restored.z)
                {
                    currentVertices[vertexIndex] = restored;
                    changed = true;
                }
            }

            if (!changed)
            {
                return false;
            }

            // Smooth restore touches the full mutable surface. One full dirty closure is retained
            // until the coalesced render upload, including across multiple catch-up ticks.
            dirtyNormalSolver.MarkAllVerticesDirty();
            restoreNormalSolvePending = true;
            isDirty = true;
            tangentDirty = true;
            restoreOriginalTangentsOnUpload = false;
            restoreOriginalBoundsOnUpload = false;
            isExactOriginalState = false;
            return true;
        }

        internal ulong CalculateCurrentPositionStateHash()
        {
            ThrowIfDisposed();
            return CalculatePositionStateHash(
                currentVertices,
                currentVertices.Length);
        }

        internal bool TryCopyCurrentPositions(Vector3[] destination)
        {
            ThrowIfDisposed();
            if (destination == null ||
                destination.Length < currentVertices.Length)
            {
                return false;
            }

            Array.Copy(
                currentVertices,
                destination,
                currentVertices.Length);
            return true;
        }

        internal bool TryGetLastCommittedPatch(
            out int[] vertexIndices,
            out Vector3[] beforePositions,
            out Vector3[] afterPositions,
            out int vertexCount,
            out ulong meshHashBefore,
            out ulong meshHashAfter)
        {
            ThrowIfDisposed();
            vertexIndices = lastPatchVertexIndices;
            beforePositions = lastPatchBeforePositions;
            afterPositions = lastPatchAfterPositions;
            vertexCount = lastPatchVertexCount;
            meshHashBefore = lastPatchHashBefore;
            meshHashAfter = lastPatchHashAfter;
            return vertexCount > 0 &&
                   meshHashBefore != 0UL &&
                   meshHashAfter != 0UL;
        }

        internal bool TryApplyIndexedVertexState(
            int[] sortedVertexIndices,
            Vector3[] expectedPositions,
            Vector3[] desiredPositions,
            int count,
            ulong expectedMeshHash,
            out int changedVertexCount)
        {
            ThrowIfDisposed();
            changedVertexCount = 0;
            if (sortedVertexIndices == null ||
                expectedPositions == null ||
                desiredPositions == null ||
                count < 1 ||
                count > sortedVertexIndices.Length ||
                count > expectedPositions.Length ||
                count > desiredPositions.Length ||
                expectedMeshHash == 0UL ||
                CalculateCurrentPositionStateHash() != expectedMeshHash)
            {
                return false;
            }

            int previousVertexIndex = -1;
            for (int patchIndex = 0; patchIndex < count; patchIndex++)
            {
                int vertexIndex = sortedVertexIndices[patchIndex];
                Vector3 expected = expectedPositions[patchIndex];
                Vector3 desired = desiredPositions[patchIndex];
                if (vertexIndex <= previousVertexIndex ||
                    vertexIndex >= currentVertices.Length ||
                    !ImpactUnitValidator.IsFiniteVector(expected) ||
                    !IsSupportedReplayPosition(vertexIndex, desired) ||
                    !PositionsEqual(currentVertices[vertexIndex], expected))
                {
                    return false;
                }

                previousVertexIndex = vertexIndex;
            }

            if (!ValidateCompleteReplayGroups(
                    sortedVertexIndices,
                    desiredPositions,
                    count))
            {
                return false;
            }

            for (int patchIndex = 0; patchIndex < count; patchIndex++)
            {
                int vertexIndex = sortedVertexIndices[patchIndex];
                Vector3 desired = desiredPositions[patchIndex];
                if (PositionsEqual(currentVertices[vertexIndex], desired))
                {
                    continue;
                }

                currentVertices[vertexIndex] = desired;
                lastPatchVertexIndices[changedVertexCount++] = vertexIndex;
            }

            if (changedVertexCount > 0)
            {
                MarkReplayGeometryDirty(
                    lastPatchVertexIndices,
                    changedVertexCount);
            }

            return true;
        }

        internal bool TryApplyFullVertexState(
            Vector3[] desiredPositions,
            int count,
            out int changedVertexCount)
        {
            ThrowIfDisposed();
            changedVertexCount = 0;
            if (desiredPositions == null ||
                count != currentVertices.Length ||
                count > desiredPositions.Length)
            {
                return false;
            }

            for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
            {
                if (!IsSupportedReplayPosition(
                        vertexIndex,
                        desiredPositions[vertexIndex]))
                {
                    return false;
                }
            }

            if (!ValidateFullReplayGroups(desiredPositions))
            {
                return false;
            }

            for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
            {
                Vector3 desired = desiredPositions[vertexIndex];
                if (PositionsEqual(currentVertices[vertexIndex], desired))
                {
                    continue;
                }

                currentVertices[vertexIndex] = desired;
                lastPatchVertexIndices[changedVertexCount++] = vertexIndex;
            }

            if (changedVertexCount > 0)
            {
                MarkReplayGeometryDirty(
                    lastPatchVertexIndices,
                    changedVertexCount);
            }

            return true;
        }

        internal bool IsCurrentPositionStateExactOriginal()
        {
            ThrowIfDisposed();
            for (int vertexIndex = 0;
                 vertexIndex < currentVertices.Length;
                 vertexIndex++)
            {
                if (!PositionsEqual(
                        currentVertices[vertexIndex],
                        originalVertices[vertexIndex]))
                {
                    return false;
                }
            }

            return true;
        }

        internal void FinalizeExactOriginalReplayState()
        {
            ThrowIfDisposed();
            Array.Copy(
                originalNormals,
                currentNormals,
                originalNormals.Length);
            if (originalTangents.Length == currentTangents.Length)
            {
                Array.Copy(
                    originalTangents,
                    currentTangents,
                    originalTangents.Length);
            }
            else
            {
                Array.Clear(
                    currentTangents,
                    0,
                    currentTangents.Length);
            }

            currentTangentCount = originalTangents.Length;
            dirtyNormalSolver.ResetToInitialState();
            tangentDirty = false;
            tangentRebuildRequested = false;
            restoreOriginalTangentsOnUpload = true;
            restoreOriginalBoundsOnUpload = true;
            restoreNormalSolvePending = false;
            isExactOriginalState = true;
            isDirty = true;
        }

        internal Bounds CurrentRenderBounds
        {
            get
            {
                ThrowIfDisposed();
                return runtimeMesh.bounds;
            }
        }

        /// <summary>
        /// Switches back to the precomputed conservative envelope once per reset/deformation
        /// transition. It is safe for inward dents, outward rims and bounded recovery because every
        /// vertex displacement magnitude is capped by maximumSupportedDisplacementMeters.
        /// </summary>
        internal void PrepareConservativeBounds()
        {
            ThrowIfDisposed();
            restoreOriginalBoundsOnUpload = false;
            if (runtimeMesh.bounds != conservativeBounds)
            {
                runtimeMesh.bounds = conservativeBounds;
                boundsUpdateCount++;
            }
        }

        internal bool UploadMeshChannels(TangentQualityMode tangentQualityMode)
        {
            ThrowIfDisposed();
            bool uploadGeometry = isDirty;
            bool restoreOriginalTangents = restoreOriginalTangentsOnUpload;
            bool rebuildTangents = tangentDirty &&
                                   (tangentQualityMode == TangentQualityMode.FullReference ||
                                    tangentRebuildRequested);
            if (!uploadGeometry && !rebuildTangents && !restoreOriginalTangents)
            {
                return false;
            }

            long uploadStartedAt = Stopwatch.GetTimestamp();

            if (uploadGeometry)
            {
                using (DeformationProfiler.UploadPositions.Auto())
                {
                    runtimeMesh.SetVertices(
                        currentVertices,
                        0,
                        currentVertices.Length,
                        MeshUpdateFlags.DontRecalculateBounds |
                        MeshUpdateFlags.DontValidateIndices);
                    positionUploadCount++;
                }

                using (DeformationProfiler.UploadNormals.Auto())
                {
                    runtimeMesh.SetNormals(
                        currentNormals,
                        0,
                        currentNormals.Length,
                        MeshUpdateFlags.DontRecalculateBounds |
                        MeshUpdateFlags.DontValidateIndices);
                    normalUploadCount++;
                }

                isDirty = false;
                if (tangentQualityMode == TangentQualityMode.Off)
                {
                    tangentDirty = false;
                    tangentRebuildRequested = false;
                }
            }

            if (restoreOriginalTangents)
            {
                if (originalTangents.Length == currentTangents.Length)
                {
                    runtimeMesh.SetTangents(
                        currentTangents,
                        0,
                        currentTangents.Length,
                        MeshUpdateFlags.DontRecalculateBounds |
                        MeshUpdateFlags.DontValidateIndices);
                }
                else
                {
                    runtimeMesh.tangents = Array.Empty<Vector4>();
                }

                restoreOriginalTangentsOnUpload = false;
                tangentDirty = false;
                tangentRebuildRequested = false;
            }

            if (rebuildTangents)
            {
                RebuildTangentsReference();
            }

            if (restoreOriginalBoundsOnUpload)
            {
                runtimeMesh.bounds = originalBounds;
                restoreOriginalBoundsOnUpload = false;
                boundsUpdateCount++;
            }

            lastMeshUploadStopwatchTicks = Stopwatch.GetTimestamp() - uploadStartedAt;
            return true;
        }

        /// <summary>
        /// Copies the current CPU positions into the collision-only runtime Mesh. This method is
        /// called only after policy scheduling has detached that Mesh from its MeshCollider.
        /// </summary>
        internal void UploadColliderSnapshot(Mesh colliderMesh)
        {
            ThrowIfDisposed();
            if (colliderMesh == null)
            {
                throw new ArgumentNullException(nameof(colliderMesh));
            }

            if (colliderMesh.vertexCount != currentVertices.Length)
            {
                throw new InvalidOperationException(
                    "Runtime collider Mesh no longer matches the deformable vertex count.");
            }

            colliderMesh.SetVertices(
                currentVertices,
                0,
                currentVertices.Length,
                MeshUpdateFlags.DontRecalculateBounds |
                MeshUpdateFlags.DontValidateIndices);
            colliderMesh.bounds = runtimeMesh.bounds;
        }

        private void RebuildTangentsReference()
        {
            long tangentStartedAt = Stopwatch.GetTimestamp();
            using (DeformationProfiler.TangentPolicy.Auto())
            using (DeformationProfiler.ReferenceTangents.Auto())
            {
                // Unity exposes no partial tangent solver. Policies control when this measured
                // full rebuild is allowed; pellets never trigger independent calls.
                runtimeMesh.RecalculateTangents(
                    MeshUpdateFlags.DontRecalculateBounds |
                    MeshUpdateFlags.DontValidateIndices);
                tangentReadback.Clear();
                runtimeMesh.GetTangents(tangentReadback);
                if (tangentReadback.Count == currentTangents.Length)
                {
                    for (int vertexIndex = 0; vertexIndex < currentTangents.Length; vertexIndex++)
                    {
                        currentTangents[vertexIndex] = tangentReadback[vertexIndex];
                    }

                    currentTangentCount = currentTangents.Length;
                }
                else
                {
                    throw new InvalidOperationException(
                        "Reference tangent rebuild did not produce one tangent per vertex.");
                }
            }

            tangentDirty = false;
            tangentRebuildRequested = false;
            tangentRebuildCount++;
            lastTangentRebuildStopwatchTicks = Stopwatch.GetTimestamp() - tangentStartedAt;
        }

        internal void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            using (DeformationProfiler.Dispose.Auto())
            {
                isDisposed = true;
                if (runtimeMesh != null)
                {
                    DestroyRuntimeMesh(runtimeMesh);
                    runtimeMesh = null;
                }
            }
        }

        private void CollectAffectedGroups(
            in DeformationRequest request,
            Vector3 localPoint,
            Vector3 localDirection,
            ref int candidateGroupCount,
            ref int touchedGroupCount)
        {
            // The hash remains on original group centers. Cumulative displacement is capped, so
            // R + Dmax + group extent is a proof-backed conservative query margin.
            float expandedRadius = request.RadiusMeters +
                                   maximumSupportedDisplacementMeters +
                                   spatialGrid.MaximumGroupExtentMeters;
            int queryCount;
            using (DeformationProfiler.SpatialGridCells.Auto())
            {
                queryCount = spatialGrid.Query(localPoint, expandedRadius, candidateGroups);
            }

            candidateGroupCount += queryCount;
            for (int candidateIndex = 0; candidateIndex < queryCount; candidateIndex++)
            {
                TryCollectGroup(
                    candidateGroups[candidateIndex],
                    in request,
                    localPoint,
                    localDirection,
                    ref touchedGroupCount);
            }
        }

        private void TryCollectGroup(
            int groupIndex,
            in DeformationRequest request,
            Vector3 localPoint,
            Vector3 localDirection,
            ref int touchedGroupCount)
        {
            int representativeVertex = seamDisplacementMap.GetRepresentativeVertex(groupIndex);
            Vector3 currentRepresentative = currentVertices[representativeVertex];
            Vector3 localOffset = currentRepresentative - localPoint;
            float distance = DeformationSolverMath.CalculateAnisotropicDistance(
                localOffset,
                request.AnisotropyAxisLocal,
                request.AnisotropyAmount);
            if (!ImpactUnitValidator.IsFinite(distance) || distance >= request.RadiusMeters)
            {
                return;
            }

            float normalizedInfluence = Mathf.Clamp01(1f - (distance / request.RadiusMeters));
            float falloff = DeformationSolverMath.EvaluateFalloff(
                request.FalloffMode,
                normalizedInfluence);
            if (falloff <= 0f)
            {
                return;
            }

            Vector3 originalRepresentative =
                seamDisplacementMap.GetOriginalRepresentative(groupIndex);
            float spatialCoordinate =
                (originalRepresentative.x * 1.0f) +
                (originalRepresentative.y * 1.6180339f) +
                (originalRepresentative.z * 2.4142136f);
            float noisePhase =
                (spatialCoordinate * request.NoiseFrequencyCyclesPerMeter * TwoPi) +
                (request.NoisePhase01 * TwoPi);
            float noiseMeters = request.NoiseDisplacementMeters * Mathf.Sin(noisePhase) * falloff;
            float rimMeters = request.DepthMeters * request.RimStrength *
                              DeformationSolverMath.EvaluateRimWeight(normalizedInfluence);
            float signedDisplacementMeters =
                (request.DepthMeters * falloff) + noiseMeters - rimMeters;
            Vector3 baseDelta = localDirection * signedDisplacementMeters;
            if (!ImpactUnitValidator.IsFiniteVector(baseDelta) ||
                baseDelta.sqrMagnitude <= MinimumDeltaSquared)
            {
                return;
            }

            touchedGroups[touchedGroupCount] = groupIndex;
            touchedOldDisplacements[touchedGroupCount] =
                currentRepresentative - originalRepresentative;
            touchedBaseDeltas[touchedGroupCount] = baseDelta;
            touchedGroupCount++;
        }

        private int BuildTouchedTriangleSet(int touchedGroupCount)
        {
            AdvanceTriangleStamp();
            int touchedTriangleCount = 0;
            for (int touchedIndex = 0; touchedIndex < touchedGroupCount; touchedIndex++)
            {
                int groupIndex = touchedGroups[touchedIndex];
                int groupVertexCount = seamDisplacementMap.GetGroupVertexCount(groupIndex);
                for (int groupVertexIndex = 0; groupVertexIndex < groupVertexCount; groupVertexIndex++)
                {
                    int vertexIndex = seamDisplacementMap.GetGroupVertex(
                        groupIndex,
                        groupVertexIndex);
                    int triangleStart = topologyCache.VertexIncidentTriangleOffsetsUnsafe[vertexIndex];
                    int triangleEnd = topologyCache.VertexIncidentTriangleOffsetsUnsafe[vertexIndex + 1];
                    for (int adjacencyIndex = triangleStart; adjacencyIndex < triangleEnd; adjacencyIndex++)
                    {
                        int triangleIndex = topologyCache.VertexIncidentTrianglesUnsafe[adjacencyIndex];
                        if (triangleStamps[triangleIndex] == triangleStampGeneration)
                        {
                            continue;
                        }

                        triangleStamps[triangleIndex] = triangleStampGeneration;
                        touchedTriangles[touchedTriangleCount++] = triangleIndex;
                    }
                }
            }

            return touchedTriangleCount;
        }

        private void AdvanceTriangleStamp()
        {
            if (triangleStampGeneration == int.MaxValue)
            {
                Array.Clear(triangleStamps, 0, triangleStamps.Length);
                triangleStampGeneration = 1;
            }
            else
            {
                triangleStampGeneration++;
            }
        }

        private void RestoreTouchedGroups(int touchedGroupCount)
        {
            for (int touchedIndex = 0; touchedIndex < touchedGroupCount; touchedIndex++)
            {
                int groupIndex = touchedGroups[touchedIndex];
                Vector3 oldDisplacement = touchedOldDisplacements[touchedIndex];
                seamDisplacementMap.ApplyAbsoluteDisplacement(
                    groupIndex,
                    oldDisplacement,
                    originalVertices,
                    currentVertices);
            }
        }

        private void RestoreAccumulatedBatch(int groupCount)
        {
            for (int index = 0; index < groupCount; index++)
            {
                int groupIndex = batchTouchedGroups[index];
                seamDisplacementMap.ApplyAbsoluteDisplacement(
                    groupIndex,
                    batchStartDisplacements[groupIndex],
                    originalVertices,
                    currentVertices);
            }
        }

        private void ApplyAccumulatedBatch(
            int groupCount,
            float scale,
            out int clampCount,
            out int affectedGroups,
            out int affectedVertices)
        {
            clampCount = 0;
            affectedGroups = 0;
            affectedVertices = 0;
            float maximumSquared =
                maximumSupportedDisplacementMeters *
                maximumSupportedDisplacementMeters;

            for (int index = 0; index < groupCount; index++)
            {
                int groupIndex = batchTouchedGroups[index];
                Vector3 start = batchStartDisplacements[groupIndex];
                Vector3 desired =
                    start + (batchAccumulatedDeltas[groupIndex] * scale);
                if (desired.sqrMagnitude > maximumSquared)
                {
                    desired = desired.normalized *
                              maximumSupportedDisplacementMeters;
                    clampCount++;
                }

                if ((desired - start).sqrMagnitude <= MinimumDeltaSquared)
                {
                    continue;
                }

                seamDisplacementMap.ApplyAbsoluteDisplacement(
                    groupIndex,
                    desired,
                    originalVertices,
                    currentVertices);
                affectedGroups++;
                affectedVertices +=
                    seamDisplacementMap.GetGroupVertexCount(groupIndex);
            }
        }

        private void ApplyTouchedGroups(
            int touchedGroupCount,
            float scale,
            float maximumCumulativeDisplacement,
            out int clampCount,
            out int affectedGroups,
            out int affectedVertices)
        {
            clampCount = 0;
            affectedGroups = 0;
            affectedVertices = 0;
            float maximumSquared =
                maximumCumulativeDisplacement * maximumCumulativeDisplacement;

            for (int touchedIndex = 0; touchedIndex < touchedGroupCount; touchedIndex++)
            {
                Vector3 oldDisplacement = touchedOldDisplacements[touchedIndex];
                Vector3 desiredDisplacement =
                    oldDisplacement + (touchedBaseDeltas[touchedIndex] * scale);
                if (desiredDisplacement.sqrMagnitude > maximumSquared)
                {
                    desiredDisplacement = desiredDisplacement.normalized *
                                          maximumCumulativeDisplacement;
                    clampCount++;
                }

                if ((desiredDisplacement - oldDisplacement).sqrMagnitude <= MinimumDeltaSquared)
                {
                    continue;
                }

                int groupIndex = touchedGroups[touchedIndex];
                seamDisplacementMap.ApplyAbsoluteDisplacement(
                    groupIndex,
                    desiredDisplacement,
                    originalVertices,
                    currentVertices);

                affectedGroups++;
                affectedVertices += seamDisplacementMap.GetGroupVertexCount(groupIndex);
            }
        }

        private void MarkAcceptedTouchedVertices(int touchedGroupCount)
        {
            using (DeformationProfiler.DirtyNormalCollect.Auto())
            {
                for (int touchedIndex = 0; touchedIndex < touchedGroupCount; touchedIndex++)
                {
                    int groupIndex = touchedGroups[touchedIndex];
                    int representativeVertex =
                        seamDisplacementMap.GetRepresentativeVertex(groupIndex);
                    Vector3 previousPosition = originalVertices[representativeVertex] +
                                               touchedOldDisplacements[touchedIndex];
                    if ((currentVertices[representativeVertex] - previousPosition).sqrMagnitude <=
                        MinimumDeltaSquared)
                    {
                        continue;
                    }

                    int memberCount = seamDisplacementMap.GetGroupVertexCount(groupIndex);
                    for (int memberIndex = 0; memberIndex < memberCount; memberIndex++)
                    {
                        dirtyNormalSolver.MarkVertexDirty(
                            seamDisplacementMap.GetGroupVertex(groupIndex, memberIndex));
                    }
                }
            }
        }

        private void CaptureCommittedImpactPatch(int touchedGroupCount)
        {
            AdvancePatchVertexStamp();
            lastPatchVertexCount = 0;
            lastPatchHashBefore = 0UL;
            lastPatchHashAfter = 0UL;

            for (int touchedIndex = 0;
                 touchedIndex < touchedGroupCount;
                 touchedIndex++)
            {
                int groupIndex = batchTouchedGroups[touchedIndex];
                int representativeVertex =
                    seamDisplacementMap.GetRepresentativeVertex(groupIndex);
                Vector3 beforeDisplacement =
                    batchStartDisplacements[groupIndex];
                Vector3 representativeBefore =
                    originalVertices[representativeVertex] +
                    beforeDisplacement;
                if (PositionsEqual(
                        representativeBefore,
                        currentVertices[representativeVertex]))
                {
                    continue;
                }

                int memberCount =
                    seamDisplacementMap.GetGroupVertexCount(groupIndex);
                for (int memberIndex = 0;
                     memberIndex < memberCount;
                     memberIndex++)
                {
                    int vertexIndex =
                        seamDisplacementMap.GetGroupVertex(
                            groupIndex,
                            memberIndex);
                    patchVertexStamps[vertexIndex] =
                        patchVertexStampGeneration;
                    patchBeforeByVertex[vertexIndex] =
                        originalVertices[vertexIndex] +
                        beforeDisplacement;
                }
            }

            // A vertex-index scan makes the patch ordering stable regardless of spatial-query,
            // seam-group or producer iteration order.
            for (int vertexIndex = 0;
                 vertexIndex < currentVertices.Length;
                 vertexIndex++)
            {
                if (patchVertexStamps[vertexIndex] !=
                    patchVertexStampGeneration)
                {
                    continue;
                }

                int patchIndex = lastPatchVertexCount++;
                lastPatchVertexIndices[patchIndex] = vertexIndex;
                lastPatchBeforePositions[patchIndex] =
                    patchBeforeByVertex[vertexIndex];
                lastPatchAfterPositions[patchIndex] =
                    currentVertices[vertexIndex];
            }

            if (lastPatchVertexCount == 0)
            {
                return;
            }

            lastPatchHashBefore = batchBeforeStateHash;
            lastPatchHashAfter = CalculatePositionStateHash(
                currentVertices,
                currentVertices.Length);
        }

        private void MarkReplayGeometryDirty(
            int[] changedVertexIndices,
            int changedVertexCount)
        {
            using (DeformationProfiler.DirtyNormalCollect.Auto())
            {
                dirtyNormalSolver.MarkVerticesDirty(
                    changedVertexIndices,
                    changedVertexCount);
            }

            isDirty = true;
            tangentDirty = true;
            tangentRebuildRequested = false;
            restoreOriginalTangentsOnUpload = false;
            restoreOriginalBoundsOnUpload = false;
            restoreNormalSolvePending = false;
            isExactOriginalState = false;
        }

        private bool ValidateCompleteReplayGroups(
            int[] sortedVertexIndices,
            Vector3[] desiredPositions,
            int count)
        {
            AdvancePatchVertexStamp();
            for (int patchIndex = 0; patchIndex < count; patchIndex++)
            {
                int vertexIndex = sortedVertexIndices[patchIndex];
                patchVertexStamps[vertexIndex] =
                    patchVertexStampGeneration;
                patchBeforeByVertex[vertexIndex] =
                    desiredPositions[patchIndex];
            }

            for (int patchIndex = 0; patchIndex < count; patchIndex++)
            {
                int vertexIndex = sortedVertexIndices[patchIndex];
                int groupIndex =
                    seamDisplacementMap.GetGroupForVertex(vertexIndex);
                Vector3 referenceDisplacement =
                    patchBeforeByVertex[vertexIndex] -
                    originalVertices[vertexIndex];
                int memberCount =
                    seamDisplacementMap.GetGroupVertexCount(groupIndex);
                for (int memberIndex = 0;
                     memberIndex < memberCount;
                     memberIndex++)
                {
                    int memberVertex =
                        seamDisplacementMap.GetGroupVertex(
                            groupIndex,
                            memberIndex);
                    if (patchVertexStamps[memberVertex] !=
                        patchVertexStampGeneration)
                    {
                        return false;
                    }

                    Vector3 memberDisplacement =
                        patchBeforeByVertex[memberVertex] -
                        originalVertices[memberVertex];
                    if ((memberDisplacement -
                         referenceDisplacement).sqrMagnitude >
                        0.0000000001f)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool ValidateFullReplayGroups(Vector3[] positions)
        {
            for (int groupIndex = 0;
                 groupIndex < seamDisplacementMap.GroupCount;
                 groupIndex++)
            {
                int representativeVertex =
                    seamDisplacementMap.GetRepresentativeVertex(groupIndex);
                Vector3 referenceDisplacement =
                    positions[representativeVertex] -
                    originalVertices[representativeVertex];
                int memberCount =
                    seamDisplacementMap.GetGroupVertexCount(groupIndex);
                for (int memberIndex = 0;
                     memberIndex < memberCount;
                     memberIndex++)
                {
                    int vertexIndex =
                        seamDisplacementMap.GetGroupVertex(
                            groupIndex,
                            memberIndex);
                    Vector3 displacement =
                        positions[vertexIndex] -
                        originalVertices[vertexIndex];
                    if ((displacement -
                         referenceDisplacement).sqrMagnitude >
                        0.0000000001f)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool IsSupportedReplayPosition(
            int vertexIndex,
            Vector3 position)
        {
            if (!ImpactUnitValidator.IsFiniteVector(position))
            {
                return false;
            }

            float maximumSquared =
                maximumSupportedDisplacementMeters *
                maximumSupportedDisplacementMeters;
            return (position - originalVertices[vertexIndex]).sqrMagnitude <=
                   maximumSquared + 0.00000001f;
        }

        private void AdvancePatchVertexStamp()
        {
            if (patchVertexStampGeneration == int.MaxValue)
            {
                Array.Clear(
                    patchVertexStamps,
                    0,
                    patchVertexStamps.Length);
                patchVertexStampGeneration = 1;
            }
            else
            {
                patchVertexStampGeneration++;
            }
        }

        private void ClearLastPatch()
        {
            lastPatchVertexCount = 0;
            lastPatchHashBefore = 0UL;
            lastPatchHashAfter = 0UL;
        }

        private bool ValidateTouchedTriangles(int touchedTriangleCount, float minimumAreaRatio)
        {
            for (int touchedIndex = 0; touchedIndex < touchedTriangleCount; touchedIndex++)
            {
                int triangleIndex = touchedTriangles[touchedIndex];
                int triangleOffset = triangleIndex * 3;
                int[] triangleVertices = topologyCache.TriangleVertexIndicesUnsafe;
                Vector3 a = currentVertices[triangleVertices[triangleOffset]];
                Vector3 b = currentVertices[triangleVertices[triangleOffset + 1]];
                Vector3 c = currentVertices[triangleVertices[triangleOffset + 2]];
                Vector3 currentCross = Vector3.Cross(b - a, c - a);
                float originalArea = topologyCache.GetOriginalTriangleDoubleArea(triangleIndex);
                if (originalArea <= MinimumOriginalTriangleDoubleArea)
                {
                    // Existing degenerate faces contribute zero to normals and cannot provide a
                    // stable orientation/area constraint for the dent backoff test.
                    continue;
                }

                float minimumArea = originalArea * minimumAreaRatio;
                if (!ImpactUnitValidator.IsFiniteVector(currentCross) ||
                    currentCross.magnitude < minimumArea)
                {
                    return false;
                }

                Vector3 originalNormal =
                    topologyCache.GetInitialFaceVector(triangleIndex) / originalArea;
                if (Vector3.Dot(currentCross, originalNormal) < minimumArea)
                {
                    return false;
                }
            }

            return true;
        }

        private static RuntimeMeshDataFailure ValidateSource(
            MeshFilter meshFilter,
            DeformationMeshBakeData bakeData,
            float spatialCellSizeMeters,
            float maximumSupportedDisplacementMeters,
            TangentQualityMode tangentQualityMode)
        {
            RuntimeMeshDataFailure failure = RuntimeMeshDataFailure.None;
            if (meshFilter == null)
            {
                return RuntimeMeshDataFailure.MissingMeshFilter;
            }

            Mesh source = meshFilter.sharedMesh;
            if (source == null)
            {
                return RuntimeMeshDataFailure.MissingSourceMesh;
            }

            if (!source.isReadable)
                failure |= RuntimeMeshDataFailure.SourceMeshNotReadable;
            if (source.vertexCount <= 0)
                failure |= RuntimeMeshDataFailure.EmptyMesh;
            if (!ImpactUnitValidator.IsFinite(spatialCellSizeMeters) || spatialCellSizeMeters <= 0f)
                failure |= RuntimeMeshDataFailure.InvalidSpatialCellSize;
            if (!ImpactUnitValidator.IsFinite(maximumSupportedDisplacementMeters) ||
                maximumSupportedDisplacementMeters <= 0f)
                failure |= RuntimeMeshDataFailure.InvalidMaximumDisplacement;
            if (bakeData == null)
                failure |= RuntimeMeshDataFailure.MissingBakeData;
            else
            {
                if (bakeData.Mesh != source)
                    failure |= RuntimeMeshDataFailure.BakeMeshMismatch;
                if (bakeData.VertexCount != source.vertexCount ||
                    bakeData.GroupCount <= 0 ||
                    !ImpactUnitValidator.IsFinite(bakeData.PositionEpsilonMeters) ||
                    bakeData.PositionEpsilonMeters <= 0f ||
                    string.IsNullOrWhiteSpace(bakeData.SourceId) ||
                    string.IsNullOrWhiteSpace(bakeData.GeometryFingerprint))
                    failure |= RuntimeMeshDataFailure.InvalidDisplacementGroups;
            }

            if (!source.isReadable || source.vertexCount <= 0)
            {
                return failure;
            }

            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector4[] tangents = source.tangents;
            if (normals.Length != vertices.Length)
                failure |= RuntimeMeshDataFailure.InvalidNormals;
            if (tangents.Length != 0 && tangents.Length != vertices.Length)
                failure |= RuntimeMeshDataFailure.InvalidTangents;
            if (tangentQualityMode != TangentQualityMode.Off)
            {
                Vector2[] uv0 = source.uv;
                if (uv0.Length != vertices.Length)
                {
                    failure |= RuntimeMeshDataFailure.MissingUvForTangentRecalculation;
                }
                else
                {
                    for (int vertexIndex = 0; vertexIndex < uv0.Length; vertexIndex++)
                    {
                        if (!ImpactUnitValidator.IsFinite(uv0[vertexIndex].x) ||
                            !ImpactUnitValidator.IsFinite(uv0[vertexIndex].y))
                        {
                            failure |= RuntimeMeshDataFailure.MissingUvForTangentRecalculation;
                            break;
                        }
                    }
                }
            }
            if (source.subMeshCount <= 0)
                failure |= RuntimeMeshDataFailure.InvalidTriangles;
            for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
            {
                if (!ImpactUnitValidator.IsFiniteVector(vertices[vertexIndex]))
                {
                    failure |= RuntimeMeshDataFailure.InvalidVertexData;
                }

                if (normals.Length == vertices.Length &&
                    (!ImpactUnitValidator.IsFiniteVector(normals[vertexIndex]) ||
                     normals[vertexIndex].sqrMagnitude <= MinimumDeltaSquared ||
                     Mathf.Abs(normals[vertexIndex].sqrMagnitude - 1f) > 0.01f))
                {
                    failure |= RuntimeMeshDataFailure.InvalidNormals;
                }

                if (tangents.Length == vertices.Length)
                {
                    Vector4 tangent = tangents[vertexIndex];
                    if (!ImpactUnitValidator.IsFinite(tangent.x) ||
                        !ImpactUnitValidator.IsFinite(tangent.y) ||
                        !ImpactUnitValidator.IsFinite(tangent.z) ||
                        !ImpactUnitValidator.IsFinite(tangent.w))
                    {
                        failure |= RuntimeMeshDataFailure.InvalidTangents;
                    }
                }
            }

            for (int submeshIndex = 0; submeshIndex < source.subMeshCount; submeshIndex++)
            {
                if (source.GetTopology(submeshIndex) != MeshTopology.Triangles)
                {
                    failure |= RuntimeMeshDataFailure.UnsupportedTopology;
                    continue;
                }

                int[] indices = source.GetIndices(submeshIndex, true);
                if (indices.Length == 0 || indices.Length % 3 != 0)
                {
                    failure |= RuntimeMeshDataFailure.InvalidTriangles;
                    continue;
                }

                for (int index = 0; index < indices.Length; index += 3)
                {
                    int ia = indices[index];
                    int ib = indices[index + 1];
                    int ic = indices[index + 2];
                    if (ia < 0 || ib < 0 || ic < 0 ||
                        ia >= vertices.Length || ib >= vertices.Length || ic >= vertices.Length)
                    {
                        failure |= RuntimeMeshDataFailure.InvalidTriangles;
                        continue;
                    }

                    Vector3 cross = Vector3.Cross(vertices[ib] - vertices[ia], vertices[ic] - vertices[ia]);
                    if (!ImpactUnitValidator.IsFiniteVector(cross))
                    {
                        failure |= RuntimeMeshDataFailure.InvalidTriangles;
                    }
                    // Finite zero-area triangles are retained as zero normal contributions.
                    // Their orientation/area safety check is skipped during deformation.
                }
            }

            if (bakeData != null &&
                !string.IsNullOrWhiteSpace(bakeData.GeometryFingerprint) &&
                !string.Equals(
                    ComputeGeometryFingerprint(source),
                    bakeData.GeometryFingerprint,
                    StringComparison.Ordinal))
            {
                failure |= RuntimeMeshDataFailure.BakeFingerprintMismatch;
            }

            return failure;
        }

        private static string ComputeGeometryFingerprint(Mesh mesh)
        {
            byte[] serializedGeometry;
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
                {
                    writer.Write("ImpactLab.Geometry.v1");
                    Vector3[] vertices = mesh.vertices;
                    writer.Write(vertices.Length);
                    for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
                    {
                        writer.Write(vertices[vertexIndex].x);
                        writer.Write(vertices[vertexIndex].y);
                        writer.Write(vertices[vertexIndex].z);
                    }

                    writer.Write(mesh.subMeshCount);
                    for (int submeshIndex = 0; submeshIndex < mesh.subMeshCount; submeshIndex++)
                    {
                        writer.Write((int)mesh.GetTopology(submeshIndex));
                        int[] indices = mesh.GetIndices(submeshIndex, true);
                        writer.Write(indices.Length);
                        for (int index = 0; index < indices.Length; index++)
                        {
                            writer.Write(indices[index]);
                        }
                    }

                    writer.Flush();
                    serializedGeometry = memory.ToArray();
                }
            }

            byte[] digest;
            using (SHA256 sha256 = SHA256.Create())
            {
                digest = sha256.ComputeHash(serializedGeometry);
            }

            var builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
            {
                builder.Append(digest[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static void DestroyRuntimeMesh(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(mesh);
            }
            else
            {
                Object.DestroyImmediate(mesh);
            }
        }

        private static ulong MixFloat(ulong hash, float value, ulong prime)
        {
            uint bits = unchecked((uint)BitConverter.SingleToInt32Bits(value));
            hash ^= bits & 0xffu;
            hash *= prime;
            hash ^= (bits >> 8) & 0xffu;
            hash *= prime;
            hash ^= (bits >> 16) & 0xffu;
            hash *= prime;
            hash ^= (bits >> 24) & 0xffu;
            hash *= prime;
            return hash;
        }

        private static ulong CalculatePositionStateHash(
            Vector3[] vertices,
            int count)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            for (int vertexIndex = 0;
                 vertexIndex < count;
                 vertexIndex++)
            {
                Vector3 vertex = vertices[vertexIndex];
                hash = MixFloat(hash, vertex.x, prime);
                hash = MixFloat(hash, vertex.y, prime);
                hash = MixFloat(hash, vertex.z, prime);
            }

            return hash;
        }

        private static bool PositionsEqual(Vector3 left, Vector3 right)
        {
            return left.x == right.x &&
                   left.y == right.y &&
                   left.z == right.z;
        }

        private void ThrowIfDisposed()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException(nameof(RuntimeMeshData));
            }
        }

    }
}
