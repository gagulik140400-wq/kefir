using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ImpactLab.Deformation;
using UnityEngine;

namespace ImpactLab.Replay
{
    /// <summary>Absolute per-target geometry state used as a bounded large-seek anchor.</summary>
    public sealed class ReplayCheckpoint
    {
        private const int ConservativeObjectPayloadBytes = 192;
        private readonly Vector3[] positions;
        private readonly ReadOnlyCollection<Vector3> positionView;

        private ReplayCheckpoint(
            uint sessionId,
            uint stableTargetId,
            string geometryFingerprint,
            double timeSeconds,
            ulong sequenceId,
            int appliedPatchCount,
            Vector3[] ownedPositions,
            ulong meshHash)
        {
            SessionId = sessionId;
            StableTargetId = stableTargetId;
            GeometryFingerprint = geometryFingerprint;
            TimeSeconds = timeSeconds;
            SequenceId = sequenceId;
            AppliedPatchCount = appliedPatchCount;
            positions = ownedPositions;
            positionView = Array.AsReadOnly(positions);
            MeshHash = meshHash;
        }

        public uint SessionId { get; }

        public uint StableTargetId { get; }

        public string GeometryFingerprint { get; }

        public double TimeSeconds { get; }

        public ulong SequenceId { get; }

        public int AppliedPatchCount { get; }

        public int VertexCount => positions.Length;

        public IReadOnlyList<Vector3> Positions => positionView;

        public ulong MeshHash { get; }

        public long EstimatedPayloadBytes =>
            ConservativeObjectPayloadBytes +
            ((long)positions.Length * sizeof(float) * 3L);

        public Vector3 GetPosition(int vertexIndex)
        {
            return positions[vertexIndex];
        }

        public bool Apply(DeformableMesh target)
        {
            return target != null &&
                   target.TryApplyReplayCheckpointStandalone(this);
        }

        public static bool TryCreate(
            uint sessionId,
            uint stableTargetId,
            string geometryFingerprint,
            double timeSeconds,
            ulong sequenceId,
            int appliedPatchCount,
            Vector3[] sourcePositions,
            int vertexCount,
            out ReplayCheckpoint checkpoint)
        {
            checkpoint = null;
            if (sessionId == 0u ||
                stableTargetId == 0u ||
                string.IsNullOrEmpty(geometryFingerprint) ||
                double.IsNaN(timeSeconds) ||
                double.IsInfinity(timeSeconds) ||
                timeSeconds < 0d ||
                appliedPatchCount < 0 ||
                sourcePositions == null ||
                vertexCount < 1 ||
                vertexCount > sourcePositions.Length)
            {
                return false;
            }

            var owned = new Vector3[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                Vector3 position = sourcePositions[index];
                if (!IsFinite(position))
                {
                    return false;
                }

                owned[index] = position;
            }

            ulong hash = CalculatePositionHash(owned, owned.Length);
            checkpoint = new ReplayCheckpoint(
                sessionId,
                stableTargetId,
                geometryFingerprint,
                timeSeconds,
                sequenceId,
                appliedPatchCount,
                owned,
                hash);
            return true;
        }

        internal Vector3[] PositionsUnsafe => positions;

        internal ReplayCheckpoint WithAppliedPatchCount(int newAppliedPatchCount)
        {
            return new ReplayCheckpoint(
                SessionId,
                StableTargetId,
                GeometryFingerprint,
                TimeSeconds,
                SequenceId,
                newAppliedPatchCount,
                positions,
                MeshHash);
        }

        internal static ulong CalculatePositionHash(
            Vector3[] sourcePositions,
            int count)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            for (int index = 0; index < count; index++)
            {
                Vector3 value = sourcePositions[index];
                hash = MixFloat(hash, value.x, prime);
                hash = MixFloat(hash, value.y, prime);
                hash = MixFloat(hash, value.z, prime);
            }

            return hash;
        }

        private static ulong MixFloat(ulong hash, float value, ulong prime)
        {
            FloatBits converter = default;
            converter.Float = value;
            uint bits = converter.UInt;
            for (int byteIndex = 0; byteIndex < sizeof(uint); byteIndex++)
            {
                hash ^= (byte)(bits >> (byteIndex * 8));
                hash *= prime;
            }

            return hash;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) &&
                   !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) &&
                   !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) &&
                   !float.IsInfinity(value.z);
        }

        [System.Runtime.InteropServices.StructLayout(
            System.Runtime.InteropServices.LayoutKind.Explicit)]
        private struct FloatBits
        {
            [System.Runtime.InteropServices.FieldOffset(0)]
            internal float Float;

            [System.Runtime.InteropServices.FieldOffset(0)]
            internal uint UInt;
        }
    }
}
