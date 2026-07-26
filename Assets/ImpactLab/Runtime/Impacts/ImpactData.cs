using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// Immutable, allocation-free impact event in world space and SI units. Producers must use
    /// one of the TryCreate factories; default(ImpactData) is intentionally invalid.
    /// </summary>
    public readonly struct ImpactData
    {
        private readonly byte factoryMarker;

        private ImpactData(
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
            in SimulationTimestamp timestamp,
            uint sourceId)
        {
            Kind = kind;
            MagnitudeMode = magnitudeMode;
            WorldPointMeters = worldPointMeters;
            SurfaceNormalWorld = surfaceNormalWorld;
            IncomingDirectionWorld = incomingDirectionWorld;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            MassKilograms = massKilograms;
            SuppliedEnergyJoules = suppliedEnergyJoules;
            ImpulseNewtonSeconds = impulseNewtonSeconds;
            RequestedRadiusMeters = requestedRadiusMeters;
            Timestamp = timestamp;
            SimulationTimestampSeconds = timestamp.TimeSeconds;
            DeterministicSeed = timestamp.DeterministicSeed;
            SourceId = sourceId;
            factoryMarker = 1;
        }

        public ImpactKind Kind { get; }

        public ImpactMagnitudeMode MagnitudeMode { get; }

        public Vector3 WorldPointMeters { get; }

        public Vector3 SurfaceNormalWorld { get; }

        /// <summary>Unit vector in the direction of travel, pointing toward the receiver.</summary>
        public Vector3 IncomingDirectionWorld { get; }

        public Vector3 VelocityMetersPerSecond { get; }

        public float MassKilograms { get; }

        public float SuppliedEnergyJoules { get; }

        public float ImpulseNewtonSeconds { get; }

        public float RequestedRadiusMeters { get; }

        public double SimulationTimestampSeconds { get; }

        /// <summary>
        /// Ordered clock stamp. Legacy Stage 8 overloads retain seconds/seed but have sequence 0;
        /// all future runtime producers should pass a clock-issued timestamp overload.
        /// </summary>
        public SimulationTimestamp Timestamp { get; }

        public long SimulationTickIndex => Timestamp.TickIndex;

        public ulong SimulationSequenceId => Timestamp.SequenceId;

        public bool HasOrderedSimulationTimestamp => Timestamp.IsClockIssued;

        public uint DeterministicSeed { get; }

        /// <summary>Stable producer-owned numeric ID; zero is reserved as invalid/unassigned.</summary>
        public uint SourceId { get; }

        public bool IsValid => ImpactUnitValidator.Validate(this) == ImpactValidationError.None;

        public double EffectiveEnergyJoules
        {
            get
            {
                switch (MagnitudeMode)
                {
                    case ImpactMagnitudeMode.KineticEnergy:
                        return 0.5d * MassKilograms *
                               ImpactUnitValidator.VelocitySquared(VelocityMetersPerSecond);
                    case ImpactMagnitudeMode.ExplicitEnergy:
                        return SuppliedEnergyJoules;
                    case ImpactMagnitudeMode.Impulse:
                        return 0.5d * ImpulseNewtonSeconds *
                               System.Math.Sqrt(
                                   ImpactUnitValidator.VelocitySquared(VelocityMetersPerSecond));
                    default:
                        return 0d;
                }
            }
        }

        internal bool IsFactoryCreated => factoryMarker == 1;

        public static bool TryCreateKinetic(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 velocityMetersPerSecond,
            float massKilograms,
            float requestedRadiusMeters,
            double simulationTimestampSeconds,
            uint deterministicSeed,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            var timestamp = new SimulationTimestamp(
                simulationTimestampSeconds,
                0L,
                0UL,
                deterministicSeed);
            return TryCreate(
                kind,
                ImpactMagnitudeMode.KineticEnergy,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                velocityMetersPerSecond,
                massKilograms,
                0f,
                0f,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: false,
                sourceId,
                out impact,
                out errors);
        }

        public static bool TryCreateKinetic(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 velocityMetersPerSecond,
            float massKilograms,
            float requestedRadiusMeters,
            in SimulationTimestamp timestamp,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            return TryCreate(
                kind,
                ImpactMagnitudeMode.KineticEnergy,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                velocityMetersPerSecond,
                massKilograms,
                0f,
                0f,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: true,
                sourceId,
                out impact,
                out errors);
        }

        public static bool TryCreateEnergy(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 velocityMetersPerSecond,
            float energyJoules,
            float requestedRadiusMeters,
            double simulationTimestampSeconds,
            uint deterministicSeed,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            var timestamp = new SimulationTimestamp(
                simulationTimestampSeconds,
                0L,
                0UL,
                deterministicSeed);
            return TryCreate(
                kind,
                ImpactMagnitudeMode.ExplicitEnergy,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                velocityMetersPerSecond,
                0f,
                energyJoules,
                0f,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: false,
                sourceId,
                out impact,
                out errors);
        }

        public static bool TryCreateEnergy(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 velocityMetersPerSecond,
            float energyJoules,
            float requestedRadiusMeters,
            in SimulationTimestamp timestamp,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            return TryCreate(
                kind,
                ImpactMagnitudeMode.ExplicitEnergy,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                velocityMetersPerSecond,
                0f,
                energyJoules,
                0f,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: true,
                sourceId,
                out impact,
                out errors);
        }

        public static bool TryCreateImpulse(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 relativeVelocityMetersPerSecond,
            float impulseNewtonSeconds,
            float requestedRadiusMeters,
            double simulationTimestampSeconds,
            uint deterministicSeed,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            var timestamp = new SimulationTimestamp(
                simulationTimestampSeconds,
                0L,
                0UL,
                deterministicSeed);
            return TryCreate(
                kind,
                ImpactMagnitudeMode.Impulse,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                relativeVelocityMetersPerSecond,
                0f,
                0f,
                impulseNewtonSeconds,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: false,
                sourceId,
                out impact,
                out errors);
        }

        public static bool TryCreateImpulse(
            ImpactKind kind,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 relativeVelocityMetersPerSecond,
            float impulseNewtonSeconds,
            float requestedRadiusMeters,
            in SimulationTimestamp timestamp,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            return TryCreate(
                kind,
                ImpactMagnitudeMode.Impulse,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                relativeVelocityMetersPerSecond,
                0f,
                0f,
                impulseNewtonSeconds,
                requestedRadiusMeters,
                in timestamp,
                requireOrderedTimestamp: true,
                sourceId,
                out impact,
                out errors);
        }

        private static bool TryCreate(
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
            in SimulationTimestamp timestamp,
            bool requireOrderedTimestamp,
            uint sourceId,
            out ImpactData impact,
            out ImpactValidationError errors)
        {
            errors = ImpactUnitValidator.ValidateRaw(
                kind,
                magnitudeMode,
                worldPointMeters,
                surfaceNormalWorld,
                incomingDirectionWorld,
                velocityMetersPerSecond,
                massKilograms,
                suppliedEnergyJoules,
                impulseNewtonSeconds,
                requestedRadiusMeters,
                timestamp.TimeSeconds,
                sourceId);

            if (requireOrderedTimestamp)
            {
                if (timestamp.TickIndex < 0L)
                {
                    errors |= ImpactValidationError.InvalidSimulationTickIndex;
                }

                if (timestamp.SequenceId == 0UL)
                {
                    errors |= ImpactValidationError.InvalidSimulationSequenceId;
                }
            }

            if (errors != ImpactValidationError.None)
            {
                impact = default;
                return false;
            }

            // Normalize in double precision. Vector3.normalized can overflow its float
            // squared magnitude for very large but otherwise finite producer vectors.
            if (!ImpactUnitValidator.TryNormalizeDirection(
                    surfaceNormalWorld,
                    out Vector3 normalizedSurfaceNormal) ||
                !ImpactUnitValidator.TryNormalizeDirection(
                    incomingDirectionWorld,
                    out Vector3 normalizedIncomingDirection))
            {
                errors |= ImpactValidationError.InvalidSurfaceNormalWorld |
                          ImpactValidationError.InvalidIncomingDirectionWorld;
                impact = default;
                return false;
            }

            impact = new ImpactData(
                kind,
                magnitudeMode,
                worldPointMeters,
                normalizedSurfaceNormal,
                normalizedIncomingDirection,
                velocityMetersPerSecond,
                massKilograms,
                suppliedEnergyJoules,
                impulseNewtonSeconds,
                requestedRadiusMeters,
                in timestamp,
                sourceId);
            return true;
        }
    }
}
