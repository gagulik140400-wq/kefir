using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// Allocation-free notification emitted only after geometry accepted an impact. Consumers
    /// may route the stable effect ID to pooled VFX/audio without inspecting target names.
    /// </summary>
    public readonly struct ImpactEffectEvent
    {
        internal ImpactEffectEvent(
            in SimulationTimestamp timestamp,
            uint targetId,
            uint sourceId,
            ImpactKind kind,
            int stableEffectId,
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float responseRadiusMeters,
            float responseDepthMeters,
            int affectedVertexCount,
            int contributingImpactCount = 1)
        {
            Timestamp = timestamp;
            TargetId = targetId;
            SourceId = sourceId;
            Kind = kind;
            StableEffectId = stableEffectId;
            WorldPointMeters = worldPointMeters;
            DisplacementDirectionWorld = displacementDirectionWorld;
            ResponseRadiusMeters = responseRadiusMeters;
            ResponseDepthMeters = responseDepthMeters;
            AffectedVertexCount = affectedVertexCount;
            ContributingImpactCount = contributingImpactCount;
        }

        public SimulationTimestamp Timestamp { get; }
        public uint TargetId { get; }
        public uint SourceId { get; }
        public ImpactKind Kind { get; }
        public int StableEffectId { get; }
        public Vector3 WorldPointMeters { get; }
        public Vector3 DisplacementDirectionWorld { get; }
        public float ResponseRadiusMeters { get; }
        public float ResponseDepthMeters { get; }
        public int AffectedVertexCount { get; }
        public int ContributingImpactCount { get; }
        public bool IsValid =>
            Timestamp.IsClockIssued &&
            TargetId != 0u &&
            SourceId != 0u &&
            StableEffectId > 0 &&
            AffectedVertexCount > 0 &&
            ContributingImpactCount > 0;

        internal static ImpactEffectEvent Coalesce(
            in ImpactEffectEvent first,
            in ImpactEffectEvent next)
        {
            if (!first.IsValid ||
                !next.IsValid ||
                first.TargetId != next.TargetId ||
                first.Kind != next.Kind ||
                first.StableEffectId != next.StableEffectId)
            {
                return first;
            }

            int firstWeight = Mathf.Max(1, first.AffectedVertexCount);
            int nextWeight = Mathf.Max(1, next.AffectedVertexCount);
            float inverseWeight = 1f / (firstWeight + nextWeight);
            Vector3 point =
                ((first.WorldPointMeters * firstWeight) +
                 (next.WorldPointMeters * nextWeight)) *
                inverseWeight;
            Vector3 direction =
                (first.DisplacementDirectionWorld * firstWeight) +
                (next.DisplacementDirectionWorld * nextWeight);
            if (direction.sqrMagnitude > 0.000000000001f)
            {
                direction.Normalize();
            }
            else
            {
                direction = first.DisplacementDirectionWorld;
            }

            SimulationTimestamp timestamp = first.Timestamp;
            return new ImpactEffectEvent(
                in timestamp,
                first.TargetId,
                first.SourceId,
                first.Kind,
                first.StableEffectId,
                point,
                direction,
                Mathf.Max(
                    first.ResponseRadiusMeters,
                    next.ResponseRadiusMeters),
                Mathf.Max(
                    first.ResponseDepthMeters,
                    next.ResponseDepthMeters),
                first.AffectedVertexCount + next.AffectedVertexCount,
                first.ContributingImpactCount + next.ContributingImpactCount);
        }
    }
}
