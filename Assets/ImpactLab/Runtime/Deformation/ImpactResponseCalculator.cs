using System;
using ImpactLab.Impacts;
using UnityEngine;

namespace ImpactLab.Deformation
{
    [Flags]
    public enum ImpactResponseFailure
    {
        None = 0,
        InvalidImpact = 1 << 0,
        MissingProfile = 1 << 1,
        InvalidProfile = 1 << 2,
        NonFiniteComputation = 1 << 3
    }

    [Flags]
    public enum ImpactResponseCapFlags
    {
        None = 0,
        MinimumRadius = 1 << 0,
        MaximumRadius = 1 << 1,
        ProfileCumulativeDepth = 1 << 2,
        AbsoluteDepth = 1 << 3,
        DepthToRadius = 1 << 4,
        NoiseToDepthLimits = 1 << 5
    }

    public readonly struct ImpactResponseDiagnostics
    {
        internal ImpactResponseDiagnostics(
            ImpactResponseFailure failure,
            ImpactValidationError impactErrors,
            DeformationProfileValidationError profileErrors)
        {
            Failure = failure;
            ImpactErrors = impactErrors;
            ProfileErrors = profileErrors;
        }

        public ImpactResponseFailure Failure { get; }
        public ImpactValidationError ImpactErrors { get; }
        public DeformationProfileValidationError ProfileErrors { get; }
        public bool IsValid => Failure == ImpactResponseFailure.None;
    }

    /// <summary>
    /// Normalized, bounded deformation request. It is a plan for a future solver and never reads
    /// or writes Mesh data.
    /// </summary>
    public readonly struct ImpactResponse
    {
        internal ImpactResponse(
            double effectiveEnergyJoules,
            float normalizedEnergy,
            float uncappedRadiusMeters,
            float radiusMeters,
            float uncappedDepthMeters,
            float depthMeters,
            Vector3 displacementDirectionWorld,
            float deterministicNoiseDisplacementMeters,
            float deterministicNoisePhase01,
            in DeformationProfileSnapshot profile,
            ImpactResponseCapFlags capFlags)
        {
            EffectiveEnergyJoules = effectiveEnergyJoules;
            NormalizedEnergy = normalizedEnergy;
            UncappedRadiusMeters = uncappedRadiusMeters;
            RadiusMeters = radiusMeters;
            UncappedDepthMeters = uncappedDepthMeters;
            DepthMeters = depthMeters;
            DisplacementDirectionWorld = displacementDirectionWorld;
            DeterministicNoiseDisplacementMeters = deterministicNoiseDisplacementMeters;
            DeterministicNoisePhase01 = deterministicNoisePhase01;
            MaximumCumulativeDisplacementMeters = profile.MaximumCumulativeDisplacementMeters;
            FalloffMode = profile.FalloffMode;
            RimStrength = profile.RimStrength;
            NoiseAmplitudeFraction = profile.NoiseAmplitudeFraction;
            NoiseFrequencyCyclesPerMeter = profile.NoiseFrequencyCyclesPerMeter;
            AnisotropyAxisLocal = profile.AnisotropyAxisLocal;
            AnisotropyAmount = profile.AnisotropyAmount;
            RecoveryMode = profile.RecoveryMode;
            RecoverySpeedMetersPerSecond = profile.RecoverySpeedMetersPerSecond;
            RecoveryFraction = profile.RecoveryFraction;
            TangentQualityMode = profile.TangentQualityMode;
            ColliderPolicy = profile.ColliderPolicy;
            EffectProfile = profile.EffectProfile;
            StableEffectId = profile.StableEffectId;
            CapFlags = capFlags;
        }

        public double EffectiveEnergyJoules { get; }
        public float NormalizedEnergy { get; }
        public float UncappedRadiusMeters { get; }
        public float RadiusMeters { get; }
        public float UncappedDepthMeters { get; }
        public float DepthMeters { get; }
        public Vector3 DisplacementDirectionWorld { get; }
        public float DeterministicNoiseDisplacementMeters { get; }
        public float DeterministicNoisePhase01 { get; }
        public float MaximumCumulativeDisplacementMeters { get; }
        public DeformationFalloffMode FalloffMode { get; }
        public float RimStrength { get; }
        public float NoiseAmplitudeFraction { get; }
        public float NoiseFrequencyCyclesPerMeter { get; }
        public Vector3 AnisotropyAxisLocal { get; }
        public float AnisotropyAmount { get; }
        public DeformationRecoveryMode RecoveryMode { get; }
        public float RecoverySpeedMetersPerSecond { get; }
        public float RecoveryFraction { get; }
        public TangentQualityMode TangentQualityMode { get; }
        public ColliderUpdatePolicy ColliderPolicy { get; }
        public MaterialImpactEffectProfile EffectProfile { get; }
        public int StableEffectId { get; }
        public ImpactResponseCapFlags CapFlags { get; }
    }

    public static class ImpactResponseCalculator
    {
        public const float MinimumResponseRadiusMeters = 0.001f;
        public const float MaximumResponseRadiusMeters = 2f;
        public const float MaximumResponseDepthMeters = 0.5f;
        public const float MaximumDepthToRadiusRatio = 0.75f;

        public static bool TryCalculate(
            in ImpactData impact,
            DeformationProfile profile,
            out ImpactResponse response,
            out ImpactResponseDiagnostics diagnostics)
        {
            ImpactValidationError impactErrors = ImpactUnitValidator.Validate(impact);
            if (impactErrors != ImpactValidationError.None)
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.InvalidImpact,
                    impactErrors,
                    DeformationProfileValidationError.None);
                return false;
            }

            if (profile == null)
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.MissingProfile,
                    ImpactValidationError.None,
                    DeformationProfileValidationError.None);
                return false;
            }

            if (!profile.TryBuildSnapshot(
                    out DeformationProfileSnapshot snapshot,
                    out DeformationProfileValidationError profileErrors))
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.InvalidProfile,
                    ImpactValidationError.None,
                    profileErrors);
                return false;
            }

            return TryCalculate(impact, snapshot, out response, out diagnostics);
        }

        public static bool TryCalculate(
            in ImpactData impact,
            in DeformationProfileSnapshot profile,
            out ImpactResponse response,
            out ImpactResponseDiagnostics diagnostics)
        {
            ImpactValidationError impactErrors = ImpactUnitValidator.Validate(impact);
            if (impactErrors != ImpactValidationError.None)
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.InvalidImpact,
                    impactErrors,
                    DeformationProfileValidationError.None);
                return false;
            }

            if (!profile.IsCreated)
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.InvalidProfile,
                    ImpactValidationError.None,
                    DeformationProfileValidationError.InvalidHardnessJoules);
                return false;
            }

            // H is the profile's effective resistance energy in Joules. q is dimensionless,
            // monotonic in energy, finite for E > 0 and H > 0, and asymptotically approaches 1.
            double effectiveEnergyJoules = impact.EffectiveEnergyJoules;
            double normalizedEnergyDouble =
                effectiveEnergyJoules / (effectiveEnergyJoules + profile.HardnessJoules);
            double uncappedRadiusDouble = impact.RequestedRadiusMeters *
                                          profile.RadiusMultiplier *
                                          Math.Sqrt(normalizedEnergyDouble);
            double uncappedDepthDouble = impact.RequestedRadiusMeters *
                                         profile.DepthMultiplier *
                                         normalizedEnergyDouble;

            if (!IsFinitePositive(normalizedEnergyDouble) ||
                !IsFinitePositive(uncappedRadiusDouble) ||
                !IsFinitePositive(uncappedDepthDouble))
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.NonFiniteComputation,
                    ImpactValidationError.None,
                    DeformationProfileValidationError.None);
                return false;
            }

            ImpactResponseCapFlags capFlags = ImpactResponseCapFlags.None;
            double radiusDouble = uncappedRadiusDouble;
            if (radiusDouble < MinimumResponseRadiusMeters)
            {
                radiusDouble = MinimumResponseRadiusMeters;
                capFlags |= ImpactResponseCapFlags.MinimumRadius;
            }
            else if (radiusDouble > MaximumResponseRadiusMeters)
            {
                radiusDouble = MaximumResponseRadiusMeters;
                capFlags |= ImpactResponseCapFlags.MaximumRadius;
            }

            double depthDouble = uncappedDepthDouble;
            if (depthDouble > profile.MaximumCumulativeDisplacementMeters)
            {
                depthDouble = profile.MaximumCumulativeDisplacementMeters;
                capFlags |= ImpactResponseCapFlags.ProfileCumulativeDepth;
            }

            if (depthDouble > MaximumResponseDepthMeters)
            {
                depthDouble = MaximumResponseDepthMeters;
                capFlags |= ImpactResponseCapFlags.AbsoluteDepth;
            }

            double depthToRadiusCap = radiusDouble * MaximumDepthToRadiusRatio;
            if (depthDouble > depthToRadiusCap)
            {
                depthDouble = depthToRadiusCap;
                capFlags |= ImpactResponseCapFlags.DepthToRadius;
            }

            Vector3 inwardDirection = -impact.SurfaceNormalWorld;
            Vector3 blendedDirection =
                (impact.IncomingDirectionWorld * (1f - profile.NormalDirectionBlend)) +
                (inwardDirection * profile.NormalDirectionBlend);
            if (blendedDirection.sqrMagnitude < 0.000000000001f)
            {
                // Opposing vectors can cancel at a 0.5 blend; inward normal is the stable fallback.
                blendedDirection = inwardDirection;
            }

            blendedDirection.Normalize();
            float radiusMeters = (float)radiusDouble;
            float depthMeters = (float)depthDouble;
            // Geometry variation is driven only by the event seed. Effect IDs route feedback and
            // must not alter physical deformation if a VFX/audio profile is replaced.
            const uint noiseStream = 0xC13FA9A9u;
            float noiseSample = DeterministicImpactRandom.SignedValue(
                impact.DeterministicSeed,
                noiseStream);
            float rawNoiseDisplacementMeters =
                depthMeters * profile.NoiseAmplitudeFraction * noiseSample;
            double responseDepthLimit = Math.Min(
                profile.MaximumCumulativeDisplacementMeters,
                Math.Min(MaximumResponseDepthMeters, depthToRadiusCap));
            float minimumNoiseDisplacementMeters = -depthMeters;
            float maximumNoiseDisplacementMeters =
                (float)Math.Max(0d, responseDepthLimit - depthDouble);
            float noiseDisplacementMeters = Mathf.Clamp(
                rawNoiseDisplacementMeters,
                minimumNoiseDisplacementMeters,
                maximumNoiseDisplacementMeters);
            if (noiseDisplacementMeters != rawNoiseDisplacementMeters)
            {
                capFlags |= ImpactResponseCapFlags.NoiseToDepthLimits;
            }
            float noisePhase01 = DeterministicImpactRandom.Value01(
                impact.DeterministicSeed,
                unchecked(noiseStream + 1u));

            if (!ImpactUnitValidator.IsFiniteVector(blendedDirection) ||
                !ImpactUnitValidator.IsFinite(radiusMeters) ||
                !ImpactUnitValidator.IsFinite(depthMeters) ||
                !ImpactUnitValidator.IsFinite(noiseDisplacementMeters) ||
                !ImpactUnitValidator.IsFinite(noisePhase01))
            {
                response = default;
                diagnostics = new ImpactResponseDiagnostics(
                    ImpactResponseFailure.NonFiniteComputation,
                    ImpactValidationError.None,
                    DeformationProfileValidationError.None);
                return false;
            }

            response = new ImpactResponse(
                effectiveEnergyJoules,
                (float)normalizedEnergyDouble,
                (float)uncappedRadiusDouble,
                radiusMeters,
                (float)uncappedDepthDouble,
                depthMeters,
                blendedDirection,
                noiseDisplacementMeters,
                noisePhase01,
                profile,
                capFlags);
            diagnostics = new ImpactResponseDiagnostics(
                ImpactResponseFailure.None,
                ImpactValidationError.None,
                DeformationProfileValidationError.None);
            return true;
        }

        private static bool IsFinitePositive(double value)
        {
            return value > 0d && !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
