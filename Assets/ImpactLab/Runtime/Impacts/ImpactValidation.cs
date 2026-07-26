using System;
using UnityEngine;

namespace ImpactLab.Impacts
{
    [Flags]
    public enum ImpactValidationError
    {
        None = 0,
        NotCreatedByFactory = 1 << 0,
        UnsupportedKind = 1 << 1,
        InvalidWorldPointMeters = 1 << 2,
        InvalidSurfaceNormalWorld = 1 << 3,
        InvalidIncomingDirectionWorld = 1 << 4,
        InvalidVelocityMetersPerSecond = 1 << 5,
        InvalidRequestedRadiusMeters = 1 << 6,
        InvalidSimulationTimestampSeconds = 1 << 7,
        InvalidSourceId = 1 << 8,
        InvalidMagnitudeMode = 1 << 9,
        InvalidMassKilograms = 1 << 10,
        InvalidEnergyJoules = 1 << 11,
        InvalidImpulseNewtonSeconds = 1 << 12,
        EffectiveEnergyOutOfRangeJoules = 1 << 13,
        SurfaceNormalIsNotNormalized = 1 << 14,
        IncomingDirectionIsNotNormalized = 1 << 15,
        IncomingDirectionDoesNotEnterSurface = 1 << 16,
        VelocityDirectionMismatch = 1 << 17,
        InvalidSimulationTickIndex = 1 << 18,
        InvalidSimulationSequenceId = 1 << 19
    }

    /// <summary>
    /// Diagnostic SI limits for raw impact events. They reject corrupt/unbounded producer data;
    /// the much smaller deformation response caps live in ImpactResponseCalculator.
    /// </summary>
    public static class ImpactUnitLimits
    {
        public const float MinimumDirectionMagnitude = 0.000001f;
        public const float MaximumVelocityMetersPerSecond = 20000f;
        public const float MaximumMassKilograms = 100000f;
        public const float MaximumAcceptedEnergyJoules = 1000000000f;
        public const float MaximumImpulseNewtonSeconds = 10000000f;
        public const float MaximumRequestedRadiusMeters = 10f;
        public const float NormalizedVectorTolerance = 0.001f;
    }

    public static class ImpactUnitValidator
    {
        public static ImpactValidationError Validate(in ImpactData impact)
        {
            ImpactValidationError errors = impact.IsFactoryCreated
                ? ImpactValidationError.None
                : ImpactValidationError.NotCreatedByFactory;

            errors |= ValidateRaw(
                impact.Kind,
                impact.MagnitudeMode,
                impact.WorldPointMeters,
                impact.SurfaceNormalWorld,
                impact.IncomingDirectionWorld,
                impact.VelocityMetersPerSecond,
                impact.MassKilograms,
                impact.SuppliedEnergyJoules,
                impact.ImpulseNewtonSeconds,
                impact.RequestedRadiusMeters,
                impact.SimulationTimestampSeconds,
                impact.SourceId);

            if (IsFiniteVector(impact.SurfaceNormalWorld) &&
                !IsNormalized(impact.SurfaceNormalWorld))
            {
                errors |= ImpactValidationError.SurfaceNormalIsNotNormalized;
            }

            if (IsFiniteVector(impact.IncomingDirectionWorld) &&
                !IsNormalized(impact.IncomingDirectionWorld))
            {
                errors |= ImpactValidationError.IncomingDirectionIsNotNormalized;
            }

            return errors;
        }

        internal static ImpactValidationError ValidateRaw(
            ImpactKind kind,
            ImpactMagnitudeMode magnitudeMode,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 velocityMetersPerSecond,
            float massKilograms,
            float suppliedEnergyJoules,
            float impulseNewtonSeconds,
            float requestedRadiusMeters,
            double simulationTimestampSeconds,
            uint sourceId)
        {
            ImpactValidationError errors = ImpactValidationError.None;

            if (kind < ImpactKind.Bullet || kind > ImpactKind.Debug)
            {
                errors |= ImpactValidationError.UnsupportedKind;
            }

            if (!IsFiniteVector(worldPointMeters))
            {
                errors |= ImpactValidationError.InvalidWorldPointMeters;
            }

            if (!IsFiniteNonZeroDirection(surfaceNormalWorld))
            {
                errors |= ImpactValidationError.InvalidSurfaceNormalWorld;
            }

            if (!IsFiniteNonZeroDirection(incomingDirectionWorld))
            {
                errors |= ImpactValidationError.InvalidIncomingDirectionWorld;
            }

            if (TryNormalizeDirection(surfaceNormalWorld, out Vector3 normalizedSurfaceNormal) &&
                TryNormalizeDirection(incomingDirectionWorld, out Vector3 normalizedIncomingDirection) &&
                Vector3.Dot(normalizedIncomingDirection, normalizedSurfaceNormal) >= -0.0001f)
            {
                errors |= ImpactValidationError.IncomingDirectionDoesNotEnterSurface;
            }

            if (!IsFiniteVelocity(velocityMetersPerSecond))
            {
                errors |= ImpactValidationError.InvalidVelocityMetersPerSecond;
            }
            else if (TryNormalizeDirection(
                         velocityMetersPerSecond,
                         out Vector3 normalizedVelocity) &&
                     TryNormalizeDirection(
                         incomingDirectionWorld,
                         out Vector3 normalizedIncomingForVelocity) &&
                     Vector3.Dot(normalizedVelocity, normalizedIncomingForVelocity) < 0.5f)
            {
                errors |= ImpactValidationError.VelocityDirectionMismatch;
            }

            if (!IsFinite(requestedRadiusMeters) ||
                requestedRadiusMeters <= 0f ||
                requestedRadiusMeters > ImpactUnitLimits.MaximumRequestedRadiusMeters)
            {
                errors |= ImpactValidationError.InvalidRequestedRadiusMeters;
            }

            if (double.IsNaN(simulationTimestampSeconds) ||
                double.IsInfinity(simulationTimestampSeconds) ||
                simulationTimestampSeconds < 0d)
            {
                errors |= ImpactValidationError.InvalidSimulationTimestampSeconds;
            }

            if (sourceId == 0u)
            {
                errors |= ImpactValidationError.InvalidSourceId;
            }

            double effectiveEnergyJoules = 0d;
            switch (magnitudeMode)
            {
                case ImpactMagnitudeMode.KineticEnergy:
                    if (!IsFinite(massKilograms) ||
                        massKilograms <= 0f ||
                        massKilograms > ImpactUnitLimits.MaximumMassKilograms)
                    {
                        errors |= ImpactValidationError.InvalidMassKilograms;
                    }

                    if (suppliedEnergyJoules != 0f)
                    {
                        errors |= ImpactValidationError.InvalidEnergyJoules;
                    }

                    if (impulseNewtonSeconds != 0f)
                    {
                        errors |= ImpactValidationError.InvalidImpulseNewtonSeconds;
                    }

                    double kineticSpeedSquared = VelocitySquared(velocityMetersPerSecond);
                    if (!(kineticSpeedSquared > 0d) || double.IsInfinity(kineticSpeedSquared))
                    {
                        errors |= ImpactValidationError.InvalidVelocityMetersPerSecond;
                    }
                    else
                    {
                        effectiveEnergyJoules = 0.5d * massKilograms * kineticSpeedSquared;
                    }

                    break;

                case ImpactMagnitudeMode.ExplicitEnergy:
                    if (!IsFinite(suppliedEnergyJoules) ||
                        suppliedEnergyJoules <= 0f)
                    {
                        errors |= ImpactValidationError.InvalidEnergyJoules;
                    }
                    else
                    {
                        effectiveEnergyJoules = suppliedEnergyJoules;
                    }

                    if (massKilograms != 0f)
                    {
                        errors |= ImpactValidationError.InvalidMassKilograms;
                    }

                    if (impulseNewtonSeconds != 0f)
                    {
                        errors |= ImpactValidationError.InvalidImpulseNewtonSeconds;
                    }

                    break;

                case ImpactMagnitudeMode.Impulse:
                    if (!IsFinite(impulseNewtonSeconds) ||
                        impulseNewtonSeconds <= 0f ||
                        impulseNewtonSeconds > ImpactUnitLimits.MaximumImpulseNewtonSeconds)
                    {
                        errors |= ImpactValidationError.InvalidImpulseNewtonSeconds;
                    }

                    if (massKilograms != 0f)
                    {
                        errors |= ImpactValidationError.InvalidMassKilograms;
                    }

                    if (suppliedEnergyJoules != 0f)
                    {
                        errors |= ImpactValidationError.InvalidEnergyJoules;
                    }

                    double impulseSpeedSquared = VelocitySquared(velocityMetersPerSecond);
                    if (!(impulseSpeedSquared > 0d) || double.IsInfinity(impulseSpeedSquared))
                    {
                        errors |= ImpactValidationError.InvalidVelocityMetersPerSecond;
                    }
                    else
                    {
                        // A collision impulse J acting against speed v has the full-stop work
                        // estimate E = 1/2 J |v|. J [N*s] * v [m/s] is Joules.
                        effectiveEnergyJoules =
                            0.5d * impulseNewtonSeconds * Math.Sqrt(impulseSpeedSquared);
                    }

                    break;

                default:
                    errors |= ImpactValidationError.InvalidMagnitudeMode;
                    break;
            }

            if (double.IsNaN(effectiveEnergyJoules) ||
                double.IsInfinity(effectiveEnergyJoules) ||
                effectiveEnergyJoules <= 0d ||
                effectiveEnergyJoules > ImpactUnitLimits.MaximumAcceptedEnergyJoules)
            {
                errors |= ImpactValidationError.EffectiveEnergyOutOfRangeJoules;
            }

            return errors;
        }

        internal static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        internal static bool IsFiniteVector(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        internal static bool TryNormalizeDirection(Vector3 value, out Vector3 normalized)
        {
            if (!IsFiniteNonZeroDirection(value))
            {
                normalized = default;
                return false;
            }

            double magnitude = Math.Sqrt(VelocitySquared(value));
            normalized = new Vector3(
                (float)(value.x / magnitude),
                (float)(value.y / magnitude),
                (float)(value.z / magnitude));
            return IsFiniteVector(normalized) && IsNormalized(normalized);
        }

        private static bool IsFiniteNonZeroDirection(Vector3 value)
        {
            if (!IsFiniteVector(value))
            {
                return false;
            }

            double magnitudeSquared = VelocitySquared(value);
            double minimum = ImpactUnitLimits.MinimumDirectionMagnitude;
            return magnitudeSquared >= minimum * minimum && !double.IsInfinity(magnitudeSquared);
        }

        private static bool IsFiniteVelocity(Vector3 velocityMetersPerSecond)
        {
            if (!IsFiniteVector(velocityMetersPerSecond))
            {
                return false;
            }

            float maximum = ImpactUnitLimits.MaximumVelocityMetersPerSecond;
            return VelocitySquared(velocityMetersPerSecond) <= (double)maximum * maximum;
        }

        private static bool IsNormalized(Vector3 value)
        {
            double magnitude = Math.Sqrt(VelocitySquared(value));
            return Math.Abs(magnitude - 1d) <= ImpactUnitLimits.NormalizedVectorTolerance;
        }

        internal static double VelocitySquared(Vector3 value)
        {
            double x = value.x;
            double y = value.y;
            double z = value.z;
            return (x * x) + (y * y) + (z * z);
        }
    }
}
