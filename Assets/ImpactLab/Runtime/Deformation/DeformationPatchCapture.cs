using ImpactLab.Impacts;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Synchronous, non-owning view of one factual geometry transaction. The backing arrays are
    /// instance scratch owned by RuntimeMeshData and are valid only for the duration of the
    /// callback. Replay storage must copy the first <see cref="VertexCount"/> elements.
    /// </summary>
    internal readonly struct DeformationPatchCapture
    {
        internal DeformationPatchCapture(
            in SimulationTimestamp timestamp,
            ulong eventGroupId,
            uint stableTargetId,
            uint stableSourceId,
            ImpactKind impactKind,
            int stableEffectId,
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float radiusMeters,
            float depthMeters,
            int contributingImpactCount,
            long geometryGeneration,
            string geometryFingerprint,
            int meshVertexCount,
            int[] vertexIndices,
            Vector3[] beforePositions,
            Vector3[] afterPositions,
            int vertexCount,
            ulong meshHashBefore,
            ulong meshHashAfter,
            bool isRestore)
        {
            Timestamp = timestamp;
            EventGroupId = eventGroupId;
            StableTargetId = stableTargetId;
            StableSourceId = stableSourceId;
            ImpactKind = impactKind;
            StableEffectId = stableEffectId;
            WorldPointMeters = worldPointMeters;
            DisplacementDirectionWorld = displacementDirectionWorld;
            RadiusMeters = radiusMeters;
            DepthMeters = depthMeters;
            ContributingImpactCount = contributingImpactCount;
            GeometryGeneration = geometryGeneration;
            GeometryFingerprint = geometryFingerprint;
            MeshVertexCount = meshVertexCount;
            VertexIndices = vertexIndices;
            BeforePositions = beforePositions;
            AfterPositions = afterPositions;
            VertexCount = vertexCount;
            MeshHashBefore = meshHashBefore;
            MeshHashAfter = meshHashAfter;
            IsRestore = isRestore;
        }

        internal SimulationTimestamp Timestamp { get; }

        internal ulong EventGroupId { get; }

        internal uint StableTargetId { get; }

        internal uint StableSourceId { get; }

        internal ImpactKind ImpactKind { get; }

        internal int StableEffectId { get; }

        internal Vector3 WorldPointMeters { get; }

        internal Vector3 DisplacementDirectionWorld { get; }

        internal float RadiusMeters { get; }

        internal float DepthMeters { get; }

        internal int ContributingImpactCount { get; }

        internal long GeometryGeneration { get; }

        internal string GeometryFingerprint { get; }

        internal int MeshVertexCount { get; }

        internal int[] VertexIndices { get; }

        internal Vector3[] BeforePositions { get; }

        internal Vector3[] AfterPositions { get; }

        internal int VertexCount { get; }

        internal ulong MeshHashBefore { get; }

        internal ulong MeshHashAfter { get; }

        internal bool IsRestore { get; }

        internal bool IsValid =>
            Timestamp.IsClockIssued &&
            EventGroupId != 0UL &&
            StableTargetId != 0u &&
            GeometryGeneration > 0L &&
            !string.IsNullOrEmpty(GeometryFingerprint) &&
            MeshVertexCount > 0 &&
            VertexIndices != null &&
            BeforePositions != null &&
            AfterPositions != null &&
            VertexCount > 0 &&
            VertexCount <= VertexIndices.Length &&
            VertexCount <= BeforePositions.Length &&
            VertexCount <= AfterPositions.Length &&
            MeshHashBefore != 0UL &&
            MeshHashAfter != 0UL;
    }

    internal delegate void DeformationPatchCaptureHandler(
        in DeformationPatchCapture capture);
}
