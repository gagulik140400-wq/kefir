using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Explosions
{
    public enum GrenadeDetonationReason
    {
        None = 0,
        Contact = 1,
        Fuse = 2,
        BounceLimit = 3
    }

    public enum ExplosionFailure
    {
        None = 0,
        ServiceNotInitialized = 1,
        InvalidRequest = 2,
        SimulationNotLive = 3
    }

    /// <summary>
    /// Immutable SI-unit blast tuning shared by grenade and future explosion producers.
    /// An exponent of one is linear; larger values concentrate the response near the origin.
    /// </summary>
    public readonly struct ExplosionParameters
    {
        private readonly byte factoryMarker;

        private ExplosionParameters(
            float radiusMeters,
            float peakEnergyJoules,
            float falloffExponent,
            float deformationRadiusMeters,
            float propagationSpeedMetersPerSecond,
            float maximumRigidbodyImpulseNewtonSeconds)
        {
            RadiusMeters = radiusMeters;
            PeakEnergyJoules = peakEnergyJoules;
            FalloffExponent = falloffExponent;
            DeformationRadiusMeters = deformationRadiusMeters;
            PropagationSpeedMetersPerSecond = propagationSpeedMetersPerSecond;
            MaximumRigidbodyImpulseNewtonSeconds =
                maximumRigidbodyImpulseNewtonSeconds;
            factoryMarker = 1;
        }

        public float RadiusMeters { get; }

        public float PeakEnergyJoules { get; }

        /// <summary>Power applied to the linear (1 - normalized distance) term.</summary>
        public float FalloffExponent { get; }

        public float DeformationRadiusMeters { get; }

        public float RequestedDeformationRadiusMeters =>
            DeformationRadiusMeters;

        public float PropagationSpeedMetersPerSecond { get; }

        public float MaximumRigidbodyImpulseNewtonSeconds { get; }

        public bool HasRigidbodyImpulse =>
            MaximumRigidbodyImpulseNewtonSeconds > 0f;

        public bool IsValid =>
            factoryMarker == 1 &&
            IsFiniteInRange(RadiusMeters, 0.01f, 100f) &&
            IsFiniteInRange(
                PeakEnergyJoules,
                0.001f,
                ImpactUnitLimits.MaximumAcceptedEnergyJoules) &&
            IsFiniteInRange(FalloffExponent, 0.1f, 16f) &&
            IsFiniteInRange(
                DeformationRadiusMeters,
                0.001f,
                ImpactUnitLimits.MaximumRequestedRadiusMeters) &&
            IsFiniteInRange(
                PropagationSpeedMetersPerSecond,
                0.01f,
                ImpactUnitLimits.MaximumVelocityMetersPerSecond) &&
            IsFiniteInRange(
                MaximumRigidbodyImpulseNewtonSeconds,
                0f,
                ImpactUnitLimits.MaximumImpulseNewtonSeconds);

        public static bool TryCreate(
            float radiusMeters,
            float peakEnergyJoules,
            float falloffExponent,
            float deformationRadiusMeters,
            float propagationSpeedMetersPerSecond,
            float maximumRigidbodyImpulseNewtonSeconds,
            out ExplosionParameters parameters)
        {
            parameters = new ExplosionParameters(
                radiusMeters,
                peakEnergyJoules,
                falloffExponent,
                deformationRadiusMeters,
                propagationSpeedMetersPerSecond,
                maximumRigidbodyImpulseNewtonSeconds);
            if (parameters.IsValid)
            {
                return true;
            }

            parameters = default;
            return false;
        }

        public float EvaluateFalloff(float distanceMeters)
        {
            if (!IsValid || float.IsNaN(distanceMeters) ||
                float.IsInfinity(distanceMeters))
            {
                return 0f;
            }

            float normalizedDistance =
                Mathf.Clamp01(Mathf.Max(0f, distanceMeters) / RadiusMeters);
            float linearFalloff = 1f - normalizedDistance;
            return linearFalloff <= 0f
                ? 0f
                : Mathf.Pow(linearFalloff, FalloffExponent);
        }

        private static bool IsFiniteInRange(
            float value,
            float minimum,
            float maximum)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   value >= minimum &&
                   value <= maximum;
        }
    }

    /// <summary>
    /// One idempotent detonation request. The projectile activation ID becomes the common
    /// ImpactData source ID, while ReplayIdentity joins the blast back to its fire transaction.
    /// SurfaceNormalHint may be zero for an airborne fuse detonation.
    /// </summary>
    public readonly struct ExplosionRequest
    {
        private readonly byte factoryMarker;

        private ExplosionRequest(
            in ProjectileHandle projectile,
            in ProjectileReplayIdentity replayIdentity,
            GrenadeDetonationReason detonationReason,
            Vector3 originMeters,
            Vector3 surfaceNormalHintWorld,
            bool hasSurfaceNormalHint,
            Transform ownerRoot,
            in ExplosionParameters parameters)
        {
            Projectile = projectile;
            ReplayIdentity = replayIdentity;
            DetonationReason = detonationReason;
            OriginMeters = originMeters;
            SurfaceNormalHintWorld = surfaceNormalHintWorld;
            HasSurfaceNormalHint = hasSurfaceNormalHint;
            OwnerRoot = ownerRoot;
            Parameters = parameters;
            factoryMarker = 1;
        }

        public ProjectileHandle Projectile { get; }

        public ProjectileReplayIdentity ReplayIdentity { get; }

        public GrenadeDetonationReason DetonationReason { get; }

        public Vector3 OriginMeters { get; }

        public Vector3 SurfaceNormalHintWorld { get; }

        public bool HasSurfaceNormalHint { get; }

        /// <summary>Hierarchy ignored by overlap and occlusion, normally the firing player.</summary>
        public Transform OwnerRoot { get; }

        public Vector3 CenterMeters => OriginMeters;

        public ExplosionParameters Parameters { get; }

        public uint SourceId => Projectile.ActivationId;

        public bool IsValid =>
            factoryMarker == 1 &&
            Projectile.IsValid &&
            ReplayIdentity.IsValid &&
            IsValidReason(DetonationReason) &&
            IsFinite(OriginMeters) &&
            Parameters.IsValid &&
            (!HasSurfaceNormalHint ||
             IsFiniteNormalized(SurfaceNormalHintWorld));

        public static bool TryCreate(
            in ProjectileHandle projectile,
            in ProjectileReplayIdentity replayIdentity,
            GrenadeDetonationReason detonationReason,
            Vector3 originMeters,
            Vector3 surfaceNormalHintWorld,
            in ExplosionParameters parameters,
            out ExplosionRequest request)
        {
            if (!IsFinite(surfaceNormalHintWorld))
            {
                request = default;
                return false;
            }

            bool hasSurfaceNormalHint =
                surfaceNormalHintWorld.sqrMagnitude > 0.000000000001f;
            Vector3 normalizedSurfaceNormal = hasSurfaceNormalHint
                ? surfaceNormalHintWorld.normalized
                : Vector3.zero;
            request = new ExplosionRequest(
                in projectile,
                in replayIdentity,
                detonationReason,
                originMeters,
                normalizedSurfaceNormal,
                hasSurfaceNormalHint,
                null,
                in parameters);
            if (request.IsValid)
            {
                return true;
            }

            request = default;
            return false;
        }

        public static bool TryCreate(
            Vector3 centerMeters,
            Vector3 surfaceNormalHint,
            Transform ownerRoot,
            in ProjectileHandle projectile,
            in ProjectileReplayIdentity replayIdentity,
            GrenadeDetonationReason detonationReason,
            in ExplosionParameters parameters,
            out ExplosionRequest request)
        {
            if (!IsFinite(surfaceNormalHint))
            {
                request = default;
                return false;
            }

            bool hasSurfaceNormalHint =
                surfaceNormalHint.sqrMagnitude > 0.000000000001f;
            Vector3 normalizedSurfaceNormal = hasSurfaceNormalHint
                ? surfaceNormalHint.normalized
                : Vector3.zero;
            request = new ExplosionRequest(
                in projectile,
                in replayIdentity,
                detonationReason,
                centerMeters,
                normalizedSurfaceNormal,
                hasSurfaceNormalHint,
                ownerRoot,
                in parameters);
            if (request.IsValid)
            {
                return true;
            }

            request = default;
            return false;
        }

        private static bool IsValidReason(GrenadeDetonationReason reason)
        {
            return reason == GrenadeDetonationReason.Contact ||
                   reason == GrenadeDetonationReason.Fuse ||
                   reason == GrenadeDetonationReason.BounceLimit;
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

        private static bool IsFiniteNormalized(Vector3 value)
        {
            return IsFinite(value) &&
                   Mathf.Abs(value.sqrMagnitude - 1f) <= 0.002f;
        }
    }

    /// <summary>Replay-ready record for one receiver reached by one explosion.</summary>
    public readonly struct ExplosionTargetEvent
    {
        internal ExplosionTargetEvent(
            in ProjectileHandle projectile,
            in ProjectileReplayIdentity replayIdentity,
            in ImpactData impact,
            uint stableTargetId,
            float distanceMeters,
            float falloff)
        {
            Projectile = projectile;
            ReplayIdentity = replayIdentity;
            Impact = impact;
            StableTargetId = stableTargetId;
            DistanceMeters = distanceMeters;
            Falloff = falloff;
        }

        public ProjectileHandle Projectile { get; }

        public ProjectileReplayIdentity ReplayIdentity { get; }

        public ImpactData Impact { get; }

        public uint StableTargetId { get; }

        public float DistanceMeters { get; }

        public float Falloff { get; }

        public uint SourceId => Projectile.ActivationId;

        public bool IsReplayReady =>
            Projectile.IsValid &&
            ReplayIdentity.IsValid &&
            Impact.IsValid &&
            Impact.Kind == ImpactKind.Explosion;
    }

    /// <summary>
    /// One terminal grenade event. It remains valid when every target is occluded; target and
    /// rigidbody counts describe the bounded result actually dispatched by the service.
    /// </summary>
    public readonly struct ExplosionEvent
    {
        internal ExplosionEvent(
            in ProjectileHandle projectile,
            in ProjectileReplayIdentity replayIdentity,
            GrenadeDetonationReason detonationReason,
            Vector3 originMeters,
            Vector3 surfaceNormalHintWorld,
            bool hasSurfaceNormalHint,
            in ExplosionParameters parameters,
            in SimulationTimestamp timestamp,
            int overlapCount,
            int receiverImpactCount,
            int occludedReceiverCount,
            int rigidbodyImpulseCount,
            bool overlapBufferSaturated,
            bool receiverBufferSaturated,
            bool rigidbodyBufferSaturated,
            bool lineOfSightBufferSaturated)
        {
            Projectile = projectile;
            ReplayIdentity = replayIdentity;
            DetonationReason = detonationReason;
            OriginMeters = originMeters;
            SurfaceNormalHintWorld = surfaceNormalHintWorld;
            HasSurfaceNormalHint = hasSurfaceNormalHint;
            Parameters = parameters;
            Timestamp = timestamp;
            OverlapCount = overlapCount;
            ReceiverImpactCount = receiverImpactCount;
            OccludedReceiverCount = occludedReceiverCount;
            RigidbodyImpulseCount = rigidbodyImpulseCount;
            OverlapBufferSaturated = overlapBufferSaturated;
            ReceiverBufferSaturated = receiverBufferSaturated;
            RigidbodyBufferSaturated = rigidbodyBufferSaturated;
            LineOfSightBufferSaturated = lineOfSightBufferSaturated;
        }

        public ProjectileHandle Projectile { get; }

        public ProjectileReplayIdentity ReplayIdentity { get; }

        public GrenadeDetonationReason DetonationReason { get; }

        public Vector3 OriginMeters { get; }

        public Vector3 CenterMeters => OriginMeters;

        public Vector3 SurfaceNormalHintWorld { get; }

        public bool HasSurfaceNormalHint { get; }

        public ExplosionParameters Parameters { get; }

        public SimulationTimestamp Timestamp { get; }

        public uint SourceId => Projectile.ActivationId;

        public uint DeterministicSeed => Timestamp.DeterministicSeed;

        public float RadiusMeters => Parameters.RadiusMeters;

        public int OverlapCount { get; }

        public int ReceiverImpactCount { get; }

        public int AffectedReceiverCount => ReceiverImpactCount;

        public int OccludedReceiverCount { get; }

        public int RigidbodyImpulseCount { get; }

        public int AffectedRigidbodyCount => RigidbodyImpulseCount;

        public bool OverlapBufferSaturated { get; }

        public bool ReceiverBufferSaturated { get; }

        public bool RigidbodyBufferSaturated { get; }

        public bool LineOfSightBufferSaturated { get; }

        public bool IsReplayReady =>
            Projectile.IsValid &&
            ReplayIdentity.IsValid &&
            Timestamp.IsClockIssued &&
            DetonationReason != GrenadeDetonationReason.None &&
            Parameters.IsValid;
    }

    public readonly struct ExplosionResult
    {
        internal ExplosionResult(
            bool succeeded,
            ExplosionFailure failure,
            in ExplosionEvent explosionEvent)
        {
            Succeeded = succeeded;
            Failure = failure;
            Event = explosionEvent;
        }

        public bool Succeeded { get; }

        public ExplosionFailure Failure { get; }

        public ExplosionEvent Event { get; }

        public ExplosionEvent ExplosionEvent => Event;
    }

    public readonly struct ExplosionDiagnostics
    {
        internal ExplosionDiagnostics(
            int overlapCapacity,
            int lineOfSightCapacity,
            int receiverCapacity,
            int rigidbodyCapacity,
            int effectCapacity,
            uint explosionCount,
            uint receiverImpactCount,
            uint occludedReceiverCount,
            uint rigidbodyImpulseCount,
            uint invalidImpactCount,
            uint overlapBufferSaturationCount,
            uint receiverBufferSaturationCount,
            uint rigidbodyBufferSaturationCount,
            uint lineOfSightBufferSaturationCount,
            uint effectEmissionCount,
            uint effectReuseCount)
        {
            OverlapCapacity = overlapCapacity;
            LineOfSightCapacity = lineOfSightCapacity;
            ReceiverCapacity = receiverCapacity;
            RigidbodyCapacity = rigidbodyCapacity;
            EffectCapacity = effectCapacity;
            ExplosionCount = explosionCount;
            ReceiverImpactCount = receiverImpactCount;
            OccludedReceiverCount = occludedReceiverCount;
            RigidbodyImpulseCount = rigidbodyImpulseCount;
            InvalidImpactCount = invalidImpactCount;
            OverlapBufferSaturationCount = overlapBufferSaturationCount;
            ReceiverBufferSaturationCount = receiverBufferSaturationCount;
            RigidbodyBufferSaturationCount = rigidbodyBufferSaturationCount;
            LineOfSightBufferSaturationCount =
                lineOfSightBufferSaturationCount;
            EffectEmissionCount = effectEmissionCount;
            EffectReuseCount = effectReuseCount;
        }

        public int OverlapCapacity { get; }

        public int LineOfSightCapacity { get; }

        public int ReceiverCapacity { get; }

        public int RigidbodyCapacity { get; }

        public int EffectCapacity { get; }

        public uint ExplosionCount { get; }

        public uint ReceiverImpactCount { get; }

        public uint OccludedReceiverCount { get; }

        public uint RigidbodyImpulseCount { get; }

        public uint InvalidImpactCount { get; }

        public uint OverlapBufferSaturationCount { get; }

        public uint ReceiverBufferSaturationCount { get; }

        public uint RigidbodyBufferSaturationCount { get; }

        public uint LineOfSightBufferSaturationCount { get; }

        public uint EffectEmissionCount { get; }

        public uint EffectReuseCount { get; }
    }
}
