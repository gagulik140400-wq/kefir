using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Replay
{
    public enum DeformationPatchKind
    {
        Impact = 0,
        Restore = 1
    }

    /// <summary>
    /// Immutable, reversible geometry delta. Positions are absolute local-space values, so apply
    /// never replays impact forces, falloff, triangle safety, explosions or PhysX.
    /// </summary>
    public sealed class DeformationPatch
    {
        private const int ConservativeObjectPayloadBytes = 256;
        private const int BytesPerVertexDelta = sizeof(int) + (sizeof(float) * 6);

        private readonly int[] vertexIndices;
        private readonly Vector3[] beforePositions;
        private readonly Vector3[] afterPositions;
        private readonly ReadOnlyCollection<int> vertexIndexView;
        private readonly ReadOnlyCollection<Vector3> beforePositionView;
        private readonly ReadOnlyCollection<Vector3> afterPositionView;

        private DeformationPatch(
            uint sessionId,
            in SimulationTimestamp timestamp,
            ulong sequenceId,
            ulong eventGroupId,
            uint stableTargetId,
            uint stableSourceId,
            DeformationPatchKind kind,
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
            int[] ownedVertexIndices,
            Vector3[] ownedBeforePositions,
            Vector3[] ownedAfterPositions,
            ulong meshHashBefore,
            ulong meshHashAfter)
        {
            SessionId = sessionId;
            Timestamp = timestamp;
            SequenceId = sequenceId;
            EventGroupId = eventGroupId;
            StableTargetId = stableTargetId;
            StableSourceId = stableSourceId;
            Kind = kind;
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
            vertexIndices = ownedVertexIndices;
            beforePositions = ownedBeforePositions;
            afterPositions = ownedAfterPositions;
            vertexIndexView = Array.AsReadOnly(vertexIndices);
            beforePositionView = Array.AsReadOnly(beforePositions);
            afterPositionView = Array.AsReadOnly(afterPositions);
            MeshHashBefore = meshHashBefore;
            MeshHashAfter = meshHashAfter;
        }

        public uint SessionId { get; }

        public SimulationTimestamp Timestamp { get; }

        /// <summary>Strictly increasing geometry order inside one replay session.</summary>
        public ulong SequenceId { get; }

        /// <summary>
        /// Shared non-zero group for one logical producer event. Explosion patches on different
        /// targets and group restores retain the same value.
        /// </summary>
        public ulong EventGroupId { get; }

        public uint StableTargetId { get; }

        public uint StableSourceId { get; }

        public DeformationPatchKind Kind { get; }

        public ImpactKind ImpactKind { get; }

        public int StableEffectId { get; }

        public Vector3 WorldPointMeters { get; }

        public Vector3 DisplacementDirectionWorld { get; }

        public float RadiusMeters { get; }

        public float DepthMeters { get; }

        public int ContributingImpactCount { get; }

        public long GeometryGeneration { get; }

        public string GeometryFingerprint { get; }

        public int MeshVertexCount { get; }

        public int VertexCount => vertexIndices.Length;

        public IReadOnlyList<int> VertexIndices => vertexIndexView;

        public IReadOnlyList<Vector3> BeforePositions => beforePositionView;

        public IReadOnlyList<Vector3> AfterPositions => afterPositionView;

        public ulong MeshHashBefore { get; }

        public ulong MeshHashAfter { get; }

        public long EstimatedPayloadBytes =>
            ConservativeObjectPayloadBytes +
            ((long)VertexCount * BytesPerVertexDelta);

        public int GetVertexIndex(int index)
        {
            return vertexIndices[index];
        }

        public Vector3 GetBeforePosition(int index)
        {
            return beforePositions[index];
        }

        public Vector3 GetAfterPosition(int index)
        {
            return afterPositions[index];
        }

        /// <summary>
        /// Applies the exact after state through the target-owned CPU geometry path. This public
        /// convenience commits one target transaction; ReplaySeekEngine uses the internal batched
        /// path to coalesce several patches into one normal solve/upload.
        /// </summary>
        public bool ApplyForward(DeformableMesh target)
        {
            return target != null &&
                   target.TryApplyReplayPatchStandalone(this, forward: true);
        }

        /// <summary>Applies the exact before state without touching the imported shared Mesh.</summary>
        public bool ApplyBackward(DeformableMesh target)
        {
            return target != null &&
                   target.TryApplyReplayPatchStandalone(this, forward: false);
        }

        public static bool TryCreate(
            uint sessionId,
            in SimulationTimestamp timestamp,
            ulong sequenceId,
            ulong eventGroupId,
            uint stableTargetId,
            uint stableSourceId,
            DeformationPatchKind kind,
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
            int[] sourceVertexIndices,
            Vector3[] sourceBeforePositions,
            Vector3[] sourceAfterPositions,
            int vertexCount,
            ulong meshHashBefore,
            ulong meshHashAfter,
            out DeformationPatch patch)
        {
            patch = null;
            if (!Validate(
                    sessionId,
                    in timestamp,
                    sequenceId,
                    eventGroupId,
                    stableTargetId,
                    kind,
                    impactKind,
                    geometryGeneration,
                    geometryFingerprint,
                    meshVertexCount,
                    sourceVertexIndices,
                    sourceBeforePositions,
                    sourceAfterPositions,
                    vertexCount,
                    meshHashBefore,
                    meshHashAfter))
            {
                return false;
            }

            var ownedIndices = new int[vertexCount];
            var ownedBefore = new Vector3[vertexCount];
            var ownedAfter = new Vector3[vertexCount];
            Array.Copy(sourceVertexIndices, ownedIndices, vertexCount);
            Array.Copy(sourceBeforePositions, ownedBefore, vertexCount);
            Array.Copy(sourceAfterPositions, ownedAfter, vertexCount);
            patch = new DeformationPatch(
                sessionId,
                in timestamp,
                sequenceId,
                eventGroupId,
                stableTargetId,
                stableSourceId,
                kind,
                impactKind,
                stableEffectId,
                worldPointMeters,
                displacementDirectionWorld,
                radiusMeters,
                depthMeters,
                contributingImpactCount,
                geometryGeneration,
                geometryFingerprint,
                meshVertexCount,
                ownedIndices,
                ownedBefore,
                ownedAfter,
                meshHashBefore,
                meshHashAfter);
            return true;
        }

        internal int[] VertexIndicesUnsafe => vertexIndices;

        internal Vector3[] BeforePositionsUnsafe => beforePositions;

        internal Vector3[] AfterPositionsUnsafe => afterPositions;

        internal static bool TryCreate(
            uint sessionId,
            ulong sequenceId,
            in DeformationPatchCapture capture,
            out DeformationPatch patch)
        {
            SimulationTimestamp timestamp = capture.Timestamp;
            return TryCreate(
                sessionId,
                in timestamp,
                sequenceId,
                capture.EventGroupId,
                capture.StableTargetId,
                capture.StableSourceId,
                capture.IsRestore
                    ? DeformationPatchKind.Restore
                    : DeformationPatchKind.Impact,
                capture.ImpactKind,
                capture.StableEffectId,
                capture.WorldPointMeters,
                capture.DisplacementDirectionWorld,
                capture.RadiusMeters,
                capture.DepthMeters,
                capture.ContributingImpactCount,
                capture.GeometryGeneration,
                capture.GeometryFingerprint,
                capture.MeshVertexCount,
                capture.VertexIndices,
                capture.BeforePositions,
                capture.AfterPositions,
                capture.VertexCount,
                capture.MeshHashBefore,
                capture.MeshHashAfter,
                out patch);
        }

        private static bool Validate(
            uint sessionId,
            in SimulationTimestamp timestamp,
            ulong sequenceId,
            ulong eventGroupId,
            uint stableTargetId,
            DeformationPatchKind kind,
            ImpactKind impactKind,
            long geometryGeneration,
            string geometryFingerprint,
            int meshVertexCount,
            int[] indices,
            Vector3[] before,
            Vector3[] after,
            int count,
            ulong meshHashBefore,
            ulong meshHashAfter)
        {
            if (sessionId == 0u ||
                !timestamp.IsClockIssued ||
                sequenceId == 0UL ||
                eventGroupId == 0UL ||
                stableTargetId == 0u ||
                (kind != DeformationPatchKind.Impact &&
                 kind != DeformationPatchKind.Restore) ||
                impactKind < ImpactKind.Bullet ||
                impactKind > ImpactKind.Debug ||
                geometryGeneration <= 0L ||
                string.IsNullOrEmpty(geometryFingerprint) ||
                meshVertexCount < 1 ||
                indices == null ||
                before == null ||
                after == null ||
                count < 1 ||
                count > indices.Length ||
                count > before.Length ||
                count > after.Length ||
                meshHashBefore == 0UL ||
                meshHashAfter == 0UL)
            {
                return false;
            }

            int previousIndex = -1;
            bool hasChange = false;
            for (int index = 0; index < count; index++)
            {
                int vertexIndex = indices[index];
                Vector3 beforePosition = before[index];
                Vector3 afterPosition = after[index];
                if (vertexIndex <= previousIndex ||
                    vertexIndex < 0 ||
                    vertexIndex >= meshVertexCount ||
                    !IsFinite(beforePosition) ||
                    !IsFinite(afterPosition))
                {
                    return false;
                }

                hasChange |= !ExactlyEquals(beforePosition, afterPosition);
                previousIndex = vertexIndex;
            }

            return hasChange;
        }

        internal static bool ExactlyEquals(Vector3 left, Vector3 right)
        {
            return left.x == right.x &&
                   left.y == right.y &&
                   left.z == right.z;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) &&
                   IsFinite(value.y) &&
                   IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
