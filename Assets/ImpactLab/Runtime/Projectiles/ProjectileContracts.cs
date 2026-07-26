using ImpactLab.Explosions;
using ImpactLab.Impacts;
using UnityEngine;

namespace ImpactLab.Projectiles
{
    public enum ProjectileArchetype
    {
        PistolBullet = 0,
        SniperBullet = 1,
        ShotgunPellet = 2,
        GrenadeShell = 3
    }

    public enum ProjectileDespawnReason
    {
        None = 0,
        ReceiverHit = 1,
        SolidHit = 2,
        LifetimeExpired = 3,
        RangeExceeded = 4,
        SweepBufferOverflow = 5,
        InvalidImpact = 6,
        PoolShutdown = 7,
        GrenadeDetonatedContact = 8,
        GrenadeDetonatedFuse = 9,
        GrenadeDetonatedBounceLimit = 10
    }

    public enum ProjectileSpawnFailure
    {
        None = 0,
        PoolNotInitialized = 1,
        InvalidRequest = 2,
        UnknownArchetype = 3,
        PoolExhausted = 4,
        ProjectileIdExhausted = 5,
        SimulationNotLive = 6
    }

    public enum GrenadeDetonationMode
    {
        ContactOrFuse = 0,
        FuseOnly = 1
    }

    /// <summary>
    /// Per-shot physical values supplied by a data-driven weapon. The pool definition still owns
    /// prewarm capacity, swept radius, collision mask and visual family; these values own the
    /// actual launch trajectory and deformation magnitude.
    /// </summary>
    public readonly struct ProjectileLaunchParameters
    {
        private readonly byte factoryMarker;

        private ProjectileLaunchParameters(
            float massKilograms,
            float gravityScale,
            float linearDragPerSecond,
            float maximumLifetimeSeconds,
            float maximumRangeMeters,
            float requestedImpactRadiusMeters,
            float deformationEnergyMultiplier)
        {
            MassKilograms = massKilograms;
            GravityScale = gravityScale;
            LinearDragPerSecond = linearDragPerSecond;
            MaximumLifetimeSeconds = maximumLifetimeSeconds;
            MaximumRangeMeters = maximumRangeMeters;
            RequestedImpactRadiusMeters = requestedImpactRadiusMeters;
            DeformationEnergyMultiplier = deformationEnergyMultiplier;
            factoryMarker = 1;
        }

        public float MassKilograms { get; }
        public float GravityScale { get; }
        public float LinearDragPerSecond { get; }
        public float MaximumLifetimeSeconds { get; }
        public float MaximumRangeMeters { get; }
        public float RequestedImpactRadiusMeters { get; }
        public float DeformationEnergyMultiplier { get; }
        public bool HasOverrides => factoryMarker == 1;

        public static bool TryCreate(
            float massKilograms,
            float gravityScale,
            float linearDragPerSecond,
            float maximumLifetimeSeconds,
            float maximumRangeMeters,
            float requestedImpactRadiusMeters,
            float deformationEnergyMultiplier,
            out ProjectileLaunchParameters parameters)
        {
            if (!IsFiniteInRange(massKilograms, 0.0001f, 1000f) ||
                !IsFiniteInRange(gravityScale, 0f, 10f) ||
                !IsFiniteInRange(linearDragPerSecond, 0f, 10f) ||
                !IsFiniteInRange(maximumLifetimeSeconds, 0.01f, 60f) ||
                !IsFiniteInRange(maximumRangeMeters, 0.01f, 5000f) ||
                !IsFiniteInRange(requestedImpactRadiusMeters, 0.001f, 10f) ||
                !IsFiniteInRange(deformationEnergyMultiplier, 0.01f, 100f))
            {
                parameters = default;
                return false;
            }

            parameters = new ProjectileLaunchParameters(
                massKilograms,
                gravityScale,
                linearDragPerSecond,
                maximumLifetimeSeconds,
                maximumRangeMeters,
                requestedImpactRadiusMeters,
                deformationEnergyMultiplier);
            return true;
        }

        internal static ProjectileLaunchParameters FromDefinition(
            ProjectileDefinition definition)
        {
            return new ProjectileLaunchParameters(
                definition.MassKilograms,
                definition.GravityScale,
                definition.LinearDragPerSecond,
                definition.MaximumLifetimeSeconds,
                definition.MaximumRangeMeters,
                definition.RequestedImpactRadiusMeters,
                1f);
        }

        private static bool IsFiniteInRange(float value, float minimum, float maximum)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   value >= minimum &&
                   value <= maximum;
        }
    }

    /// <summary>
    /// Immutable per-shot grenade policy. The physical trajectory remains in ProjectilePool;
    /// ExplosionParameters are consumed synchronously by ExplosionService at the terminal point.
    /// </summary>
    public readonly struct GrenadeFlightParameters
    {
        private readonly byte factoryMarker;

        private GrenadeFlightParameters(
            GrenadeDetonationMode detonationMode,
            float fuseSeconds,
            float minimumContactSpeedMetersPerSecond,
            int maximumBounceCount,
            float restitution,
            float friction,
            float spinDegreesPerSecond,
            in ExplosionParameters explosion)
        {
            DetonationMode = detonationMode;
            FuseSeconds = fuseSeconds;
            MinimumContactSpeedMetersPerSecond =
                minimumContactSpeedMetersPerSecond;
            MaximumBounceCount = maximumBounceCount;
            Restitution = restitution;
            Friction = friction;
            SpinDegreesPerSecond = spinDegreesPerSecond;
            Explosion = explosion;
            factoryMarker = 1;
        }

        public GrenadeDetonationMode DetonationMode { get; }
        public float FuseSeconds { get; }
        public float MinimumContactSpeedMetersPerSecond { get; }
        public int MaximumBounceCount { get; }
        public float Restitution { get; }
        public float Friction { get; }
        public float SpinDegreesPerSecond { get; }
        public ExplosionParameters Explosion { get; }
        public bool IsValid => factoryMarker == 1 && Explosion.IsValid;

        public static bool TryCreate(
            GrenadeDetonationMode detonationMode,
            float fuseSeconds,
            float minimumContactSpeedMetersPerSecond,
            int maximumBounceCount,
            float restitution,
            float friction,
            float spinDegreesPerSecond,
            in ExplosionParameters explosion,
            out GrenadeFlightParameters parameters)
        {
            if ((detonationMode != GrenadeDetonationMode.ContactOrFuse &&
                 detonationMode != GrenadeDetonationMode.FuseOnly) ||
                !IsFiniteInRange(fuseSeconds, 0.05f, 60f) ||
                !IsFiniteInRange(
                    minimumContactSpeedMetersPerSecond,
                    0f,
                    1000f) ||
                maximumBounceCount < 0 ||
                maximumBounceCount > 2 ||
                !IsFiniteInRange(restitution, 0f, 1f) ||
                !IsFiniteInRange(friction, 0f, 1f) ||
                !IsFiniteInRange(spinDegreesPerSecond, 0f, 5000f) ||
                !explosion.IsValid)
            {
                parameters = default;
                return false;
            }

            parameters = new GrenadeFlightParameters(
                detonationMode,
                fuseSeconds,
                minimumContactSpeedMetersPerSecond,
                maximumBounceCount,
                restitution,
                friction,
                spinDegreesPerSecond,
                in explosion);
            return true;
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
    /// Identifies one activation of one stable prewarmed pool slot. ProjectileId is unique for
    /// the pool lifetime; PoolSlotId remains stable when the same visual instance is reused.
    /// </summary>
    public readonly struct ProjectileHandle
    {
        internal ProjectileHandle(
            uint projectileId,
            int poolSlotId,
            uint activationId,
            uint activationSequence)
        {
            ProjectileId = projectileId;
            PoolSlotId = poolSlotId;
            ActivationId = activationId;
            ActivationSequence = activationSequence;
        }

        /// <summary>Stable identity of the prewarmed object inside the one central pool.</summary>
        public uint ProjectileId { get; }

        public int PoolSlotId { get; }

        /// <summary>Pool-lifetime unique identity of this shot; also used as ImpactData.SourceId.</summary>
        public uint ActivationId { get; }

        /// <summary>Monotonic generation of this particular prewarmed slot.</summary>
        public uint ActivationSequence { get; }

        public bool IsValid =>
            ProjectileId != 0u &&
            PoolSlotId > 0 &&
            ActivationId != 0u &&
            ActivationSequence != 0u;
    }

    /// <summary>
    /// Replay-facing identity derived once by the weapon for one physical projectile. It joins
    /// every trajectory sample and terminal impact back to the trigger transaction.
    /// </summary>
    public readonly struct ProjectileReplayIdentity
    {
        private readonly byte factoryMarker;

        private ProjectileReplayIdentity(
            uint weaponId,
            ulong shotSequence,
            int pelletIndex,
            uint pelletSeed)
        {
            WeaponId = weaponId;
            ShotSequence = shotSequence;
            PelletIndex = pelletIndex;
            PelletSeed = pelletSeed;
            factoryMarker = 1;
        }

        public uint WeaponId { get; }
        public ulong ShotSequence { get; }
        public int PelletIndex { get; }
        public uint PelletSeed { get; }
        public bool IsValid =>
            factoryMarker == 1 &&
            WeaponId != 0u &&
            ShotSequence != 0UL &&
            PelletIndex >= 0 &&
            PelletSeed != 0u;

        public static bool TryCreate(
            uint weaponId,
            ulong shotSequence,
            int pelletIndex,
            uint pelletSeed,
            out ProjectileReplayIdentity identity)
        {
            if (weaponId == 0u ||
                shotSequence == 0UL ||
                pelletIndex < 0 ||
                pelletSeed == 0u)
            {
                identity = default;
                return false;
            }

            identity = new ProjectileReplayIdentity(
                weaponId,
                shotSequence,
                pelletIndex,
                pelletSeed);
            return true;
        }
    }

    /// <summary>
    /// World-space initial state supplied by a future weapon or a diagnostic fixture. Velocity
    /// is physical m/s; slow-motion is owned by ProjectilePool and never rewrites this value.
    /// </summary>
    public readonly struct ProjectileSpawnRequest
    {
        public ProjectileSpawnRequest(
            ProjectileArchetype archetype,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            Transform ownerRoot)
        {
            Archetype = archetype;
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            OwnerRoot = ownerRoot;
            LaunchParameters = default;
            ReplayIdentity = default;
            GrenadeParameters = default;
        }

        public ProjectileSpawnRequest(
            ProjectileArchetype archetype,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            Transform ownerRoot,
            in ProjectileLaunchParameters launchParameters)
        {
            Archetype = archetype;
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            OwnerRoot = ownerRoot;
            LaunchParameters = launchParameters;
            ReplayIdentity = default;
            GrenadeParameters = default;
        }

        public ProjectileSpawnRequest(
            ProjectileArchetype archetype,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            Transform ownerRoot,
            in ProjectileLaunchParameters launchParameters,
            in ProjectileReplayIdentity replayIdentity)
        {
            Archetype = archetype;
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            OwnerRoot = ownerRoot;
            LaunchParameters = launchParameters;
            ReplayIdentity = replayIdentity;
            GrenadeParameters = default;
        }

        public ProjectileSpawnRequest(
            ProjectileArchetype archetype,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            Transform ownerRoot,
            in ProjectileLaunchParameters launchParameters,
            in ProjectileReplayIdentity replayIdentity,
            in GrenadeFlightParameters grenadeParameters)
        {
            Archetype = archetype;
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            OwnerRoot = ownerRoot;
            LaunchParameters = launchParameters;
            ReplayIdentity = replayIdentity;
            GrenadeParameters = grenadeParameters;
        }

        public ProjectileArchetype Archetype { get; }

        public Vector3 PositionMeters { get; }

        public Vector3 VelocityMetersPerSecond { get; }

        /// <summary>
        /// Exact shooter hierarchy to ignore. It is intentionally separate from the layer mask,
        /// because the current first-person player shares the Default layer with world geometry.
        /// </summary>
        public Transform OwnerRoot { get; }

        public ProjectileLaunchParameters LaunchParameters { get; }

        public ProjectileReplayIdentity ReplayIdentity { get; }

        public GrenadeFlightParameters GrenadeParameters { get; }
    }

    public readonly struct ProjectileKinematicState
    {
        public ProjectileKinematicState(Vector3 positionMeters, Vector3 velocityMetersPerSecond)
        {
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
        }

        public Vector3 PositionMeters { get; }

        public Vector3 VelocityMetersPerSecond { get; }
    }

    /// <summary>
    /// Allocation-free snapshot suitable for a later replay recorder. The latest terminal sample
    /// remains available after a projectile returns to the pool and until that slot is reused.
    /// </summary>
    public readonly struct ProjectileSample
    {
        internal ProjectileSample(
            in ProjectileHandle handle,
            ProjectileArchetype archetype,
            in ProjectileReplayIdentity replayIdentity,
            in ProjectileKinematicState previous,
            in ProjectileKinematicState current,
            double ageSeconds,
            float distanceMeters,
            long simulationTickIndex,
            bool isActive,
            ProjectileDespawnReason despawnReason,
            int processedColliderInstanceId,
            float hitFraction,
            Quaternion visualRotation,
            int grenadeBounceCount,
            bool grenadeDetonationConsumed)
        {
            Handle = handle;
            Archetype = archetype;
            ReplayIdentity = replayIdentity;
            Previous = previous;
            Current = current;
            AgeSeconds = ageSeconds;
            DistanceMeters = distanceMeters;
            SimulationTickIndex = simulationTickIndex;
            IsActive = isActive;
            DespawnReason = despawnReason;
            ProcessedColliderInstanceId = processedColliderInstanceId;
            HitFraction = hitFraction;
            VisualRotation = visualRotation;
            GrenadeBounceCount = grenadeBounceCount;
            GrenadeDetonationConsumed = grenadeDetonationConsumed;
        }

        public ProjectileHandle Handle { get; }

        public ProjectileArchetype Archetype { get; }

        public ProjectileReplayIdentity ReplayIdentity { get; }

        public ProjectileKinematicState Previous { get; }

        public ProjectileKinematicState Current { get; }

        public double AgeSeconds { get; }

        public float DistanceMeters { get; }

        public long SimulationTickIndex { get; }

        public bool IsActive { get; }

        public ProjectileDespawnReason DespawnReason { get; }

        public int ProcessedColliderInstanceId { get; }

        /// <summary>Normalized time of impact inside the last local ballistic step.</summary>
        public float HitFraction { get; }

        /// <summary>
        /// Replay-ready presentation orientation. The physical collision state remains the sphere
        /// center in Current.PositionMeters.
        /// </summary>
        public Quaternion VisualRotation { get; }

        public int GrenadeBounceCount { get; }

        public bool GrenadeDetonationConsumed { get; }
    }

    public readonly struct ProjectileImpactEvent
    {
        internal ProjectileImpactEvent(
            in ProjectileHandle handle,
            in ProjectileReplayIdentity replayIdentity,
            in ImpactData impact,
            uint targetId)
        {
            Handle = handle;
            ReplayIdentity = replayIdentity;
            Impact = impact;
            TargetId = targetId;
        }

        public ProjectileHandle Handle { get; }
        public ProjectileReplayIdentity ReplayIdentity { get; }
        public ImpactData Impact { get; }
        public uint TargetId { get; }
        public bool IsValid =>
            Handle.IsValid &&
            Impact.IsValid &&
            (ReplayIdentity.IsValid || TargetId != 0u);
    }

    public readonly struct ProjectilePoolDiagnostics
    {
        internal ProjectilePoolDiagnostics(
            int prewarmedCount,
            int activeCount,
            uint spawnCount,
            uint returnCount,
            uint impactCount,
            uint poolMissCount,
            uint sweepOverflowCount,
            uint invalidImpactCount,
            uint grenadeContactDetonationCount,
            uint grenadeFuseDetonationCount,
            uint grenadeBounceCount,
            ProjectileSpawnFailure lastSpawnFailure,
            ProjectileDespawnReason lastDespawnReason)
        {
            PrewarmedCount = prewarmedCount;
            ActiveCount = activeCount;
            SpawnCount = spawnCount;
            ReturnCount = returnCount;
            ImpactCount = impactCount;
            PoolMissCount = poolMissCount;
            SweepOverflowCount = sweepOverflowCount;
            InvalidImpactCount = invalidImpactCount;
            GrenadeContactDetonationCount = grenadeContactDetonationCount;
            GrenadeFuseDetonationCount = grenadeFuseDetonationCount;
            GrenadeBounceCount = grenadeBounceCount;
            LastSpawnFailure = lastSpawnFailure;
            LastDespawnReason = lastDespawnReason;
        }

        public int PrewarmedCount { get; }
        public int ActiveCount { get; }
        public uint SpawnCount { get; }
        public uint ReturnCount { get; }
        public uint ImpactCount { get; }
        public uint PoolMissCount { get; }
        public uint SweepOverflowCount { get; }
        public uint InvalidImpactCount { get; }
        public uint GrenadeContactDetonationCount { get; }
        public uint GrenadeFuseDetonationCount { get; }
        public uint GrenadeBounceCount { get; }
        public ProjectileSpawnFailure LastSpawnFailure { get; }
        public ProjectileDespawnReason LastDespawnReason { get; }
    }
}
