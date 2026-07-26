using System;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Deformation
{
    [Flags]
    public enum DeformationRequestValidationError
    {
        None = 0,
        NotCreatedByFactory = 1 << 0,
        InvalidImpact = 1 << 1,
        MissingOrderedTimestamp = 1 << 2,
        InvalidWorldPoint = 1 << 3,
        InvalidDirection = 1 << 4,
        InvalidRadius = 1 << 5,
        InvalidDepth = 1 << 6,
        InvalidCumulativeLimit = 1 << 7,
        InvalidFalloff = 1 << 8,
        InvalidRim = 1 << 9,
        InvalidNoise = 1 << 10,
        InvalidAnisotropy = 1 << 11,
        InvalidSourceId = 1 << 12
    }

    /// <summary>
    /// Immutable, bounded geometry request. It carries no Mesh reference and can therefore be
    /// recorded/replayed without giving a producer access to receiver-owned geometry.
    /// </summary>
    public readonly struct DeformationRequest
    {
        private readonly byte factoryMarker;

        private DeformationRequest(
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float radiusMeters,
            float depthMeters,
            float maximumCumulativeDisplacementMeters,
            DeformationFalloffMode falloffMode,
            float rimStrength,
            float noiseDisplacementMeters,
            float noiseFrequencyCyclesPerMeter,
            float noisePhase01,
            Vector3 anisotropyAxisLocal,
            float anisotropyAmount,
            in SimulationTimestamp timestamp,
            uint deterministicSeed,
            uint sourceId,
            ImpactKind kind,
            int stableEffectId)
        {
            WorldPointMeters = worldPointMeters;
            DisplacementDirectionWorld = displacementDirectionWorld;
            RadiusMeters = radiusMeters;
            DepthMeters = depthMeters;
            MaximumCumulativeDisplacementMeters = maximumCumulativeDisplacementMeters;
            FalloffMode = falloffMode;
            RimStrength = rimStrength;
            NoiseDisplacementMeters = noiseDisplacementMeters;
            NoiseFrequencyCyclesPerMeter = noiseFrequencyCyclesPerMeter;
            NoisePhase01 = noisePhase01;
            AnisotropyAxisLocal = anisotropyAxisLocal;
            AnisotropyAmount = anisotropyAmount;
            Timestamp = timestamp;
            DeterministicSeed = deterministicSeed;
            SourceId = sourceId;
            Kind = kind;
            StableEffectId = stableEffectId;
            factoryMarker = 1;
        }

        public Vector3 WorldPointMeters { get; }
        public Vector3 DisplacementDirectionWorld { get; }
        public float RadiusMeters { get; }
        public float DepthMeters { get; }
        public float MaximumCumulativeDisplacementMeters { get; }
        public DeformationFalloffMode FalloffMode { get; }
        public float RimStrength { get; }
        public float NoiseDisplacementMeters { get; }
        public float NoiseFrequencyCyclesPerMeter { get; }
        public float NoisePhase01 { get; }
        public Vector3 AnisotropyAxisLocal { get; }
        public float AnisotropyAmount { get; }
        public SimulationTimestamp Timestamp { get; }
        public uint DeterministicSeed { get; }
        public uint SourceId { get; }
        public ImpactKind Kind { get; }
        public int StableEffectId { get; }

        public bool IsValid => Validate() == DeformationRequestValidationError.None;

        public static bool TryCreate(
            in ImpactData impact,
            in ImpactResponse response,
            out DeformationRequest request,
            out DeformationRequestValidationError errors)
        {
            errors = DeformationRequestValidationError.None;
            if (!impact.IsValid)
            {
                errors |= DeformationRequestValidationError.InvalidImpact;
            }

            if (!impact.HasOrderedSimulationTimestamp)
            {
                errors |= DeformationRequestValidationError.MissingOrderedTimestamp;
            }

            errors |= ValidateValues(
                impact.WorldPointMeters,
                response.DisplacementDirectionWorld,
                response.RadiusMeters,
                response.DepthMeters,
                response.MaximumCumulativeDisplacementMeters,
                response.FalloffMode,
                response.RimStrength,
                response.DeterministicNoiseDisplacementMeters,
                response.NoiseFrequencyCyclesPerMeter,
                response.DeterministicNoisePhase01,
                response.AnisotropyAxisLocal,
                response.AnisotropyAmount,
                impact.SourceId);

            if (errors != DeformationRequestValidationError.None)
            {
                request = default;
                return false;
            }

            request = new DeformationRequest(
                impact.WorldPointMeters,
                response.DisplacementDirectionWorld,
                response.RadiusMeters,
                response.DepthMeters,
                response.MaximumCumulativeDisplacementMeters,
                response.FalloffMode,
                response.RimStrength,
                response.DeterministicNoiseDisplacementMeters,
                response.NoiseFrequencyCyclesPerMeter,
                response.DeterministicNoisePhase01,
                response.AnisotropyAxisLocal,
                response.AnisotropyAmount,
                impact.Timestamp,
                impact.DeterministicSeed,
                impact.SourceId,
                impact.Kind,
                response.StableEffectId);
            return true;
        }

        public DeformationRequestValidationError Validate()
        {
            DeformationRequestValidationError errors = factoryMarker == 1
                ? DeformationRequestValidationError.None
                : DeformationRequestValidationError.NotCreatedByFactory;

            if (!Timestamp.IsClockIssued)
            {
                errors |= DeformationRequestValidationError.MissingOrderedTimestamp;
            }

            return errors | ValidateValues(
                WorldPointMeters,
                DisplacementDirectionWorld,
                RadiusMeters,
                DepthMeters,
                MaximumCumulativeDisplacementMeters,
                FalloffMode,
                RimStrength,
                NoiseDisplacementMeters,
                NoiseFrequencyCyclesPerMeter,
                NoisePhase01,
                AnisotropyAxisLocal,
                AnisotropyAmount,
                SourceId);
        }

        internal static bool TryCreateRaw(
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float radiusMeters,
            float depthMeters,
            float maximumCumulativeDisplacementMeters,
            DeformationFalloffMode falloffMode,
            float rimStrength,
            float noiseDisplacementMeters,
            float noiseFrequencyCyclesPerMeter,
            float noisePhase01,
            Vector3 anisotropyAxisLocal,
            float anisotropyAmount,
            in SimulationTimestamp timestamp,
            uint deterministicSeed,
            uint sourceId,
            ImpactKind kind,
            out DeformationRequest request,
            out DeformationRequestValidationError errors)
        {
            errors = ValidateValues(
                worldPointMeters,
                displacementDirectionWorld,
                radiusMeters,
                depthMeters,
                maximumCumulativeDisplacementMeters,
                falloffMode,
                rimStrength,
                noiseDisplacementMeters,
                noiseFrequencyCyclesPerMeter,
                noisePhase01,
                anisotropyAxisLocal,
                anisotropyAmount,
                sourceId);
            if (!timestamp.IsClockIssued)
            {
                errors |= DeformationRequestValidationError.MissingOrderedTimestamp;
            }

            if (errors != DeformationRequestValidationError.None)
            {
                request = default;
                return false;
            }

            Vector3 direction = displacementDirectionWorld.normalized;
            Vector3 axis = anisotropyAmount > 0f ? anisotropyAxisLocal.normalized : Vector3.right;
            request = new DeformationRequest(
                worldPointMeters,
                direction,
                radiusMeters,
                depthMeters,
                maximumCumulativeDisplacementMeters,
                falloffMode,
                rimStrength,
                noiseDisplacementMeters,
                noiseFrequencyCyclesPerMeter,
                noisePhase01,
                axis,
                anisotropyAmount,
                timestamp,
                deterministicSeed,
                sourceId,
                kind,
                0);
            return true;
        }

        private static DeformationRequestValidationError ValidateValues(
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float radiusMeters,
            float depthMeters,
            float maximumCumulativeDisplacementMeters,
            DeformationFalloffMode falloffMode,
            float rimStrength,
            float noiseDisplacementMeters,
            float noiseFrequencyCyclesPerMeter,
            float noisePhase01,
            Vector3 anisotropyAxisLocal,
            float anisotropyAmount,
            uint sourceId)
        {
            DeformationRequestValidationError errors = DeformationRequestValidationError.None;
            if (!ImpactUnitValidator.IsFiniteVector(worldPointMeters))
                errors |= DeformationRequestValidationError.InvalidWorldPoint;
            if (!ImpactUnitValidator.TryNormalizeDirection(displacementDirectionWorld, out _))
                errors |= DeformationRequestValidationError.InvalidDirection;
            if (!IsFinitePositive(radiusMeters) || radiusMeters > ImpactResponseCalculator.MaximumResponseRadiusMeters)
                errors |= DeformationRequestValidationError.InvalidRadius;
            if (!IsFinitePositive(depthMeters) || depthMeters > ImpactResponseCalculator.MaximumResponseDepthMeters)
                errors |= DeformationRequestValidationError.InvalidDepth;
            if (!IsFinitePositive(maximumCumulativeDisplacementMeters) ||
                maximumCumulativeDisplacementMeters > ImpactResponseCalculator.MaximumResponseDepthMeters)
                errors |= DeformationRequestValidationError.InvalidCumulativeLimit;
            if (falloffMode < DeformationFalloffMode.Linear || falloffMode > DeformationFalloffMode.Sharp)
                errors |= DeformationRequestValidationError.InvalidFalloff;
            if (!IsFiniteInRange(rimStrength, 0f, 2f))
                errors |= DeformationRequestValidationError.InvalidRim;
            if (!ImpactUnitValidator.IsFinite(noiseDisplacementMeters) ||
                !IsFiniteInRange(noiseFrequencyCyclesPerMeter, 0f, 200f) ||
                !IsFiniteInRange(noisePhase01, 0f, 1f))
                errors |= DeformationRequestValidationError.InvalidNoise;
            if (!IsFiniteInRange(anisotropyAmount, 0f, 0.95f) ||
                (anisotropyAmount > 0f &&
                 !ImpactUnitValidator.TryNormalizeDirection(anisotropyAxisLocal, out _)))
                errors |= DeformationRequestValidationError.InvalidAnisotropy;
            if (sourceId == 0u)
                errors |= DeformationRequestValidationError.InvalidSourceId;
            return errors;
        }

        private static bool IsFinitePositive(float value)
        {
            return ImpactUnitValidator.IsFinite(value) && value > 0f;
        }

        private static bool IsFiniteInRange(float value, float minimum, float maximum)
        {
            return ImpactUnitValidator.IsFinite(value) && value >= minimum && value <= maximum;
        }
    }
}
