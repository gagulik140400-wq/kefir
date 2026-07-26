using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Replay
{
    /// <summary>
    /// Numeric values are part of the Stage 25 debug format. New values must be appended.
    /// </summary>
    public enum ReplayEventKind
    {
        SessionStarted = 0,
        WeaponFired = 100,
        ProjectileSpawn = 200,
        ProjectileSample = 300,
        ProjectileImpact = 400,
        DeformationPatch = 500,
        Explosion = 600,
        Restore = 700,
        ProjectileDespawn = 800,
        SessionCleared = 900,
        SessionChanged = 1000
    }

    public enum ReplayEventOrigin
    {
        LiveSimulation = 0,
        ReplayGenerated = 1
    }

    public enum ReplaySessionChangeReason
    {
        InitialStart = 0,
        ExplicitClear = 1,
        GlobalReset = 2,
        BootstrapShutdown = 3,
        Replaced = 4
    }

    public enum ReplayStoreWriteResult
    {
        Appended = 0,
        InvalidRecord = 1,
        ReplayModeRejected = 2,
        ReplayGeneratedRejected = 3,
        SequenceExhausted = 4,
        OutsideRetainedHistory = 5,
        CapacityRejected = 6
    }

    /// <summary>
    /// Compact union payload. Field interpretation is fixed per ReplayEventKind and documented in
    /// TIMELINE_FORMAT.md. It deliberately contains no Mesh, Transform, collider instance ID or
    /// vertex array.
    /// </summary>
    public readonly struct ReplayEventRecord
    {
        internal ReplayEventRecord(
            in ReplayEventDraft draft,
            ulong sequenceId)
        {
            Kind = draft.Kind;
            Origin = draft.Origin;
            Timestamp = draft.Timestamp;
            SequenceId = sequenceId;
            SourceSequenceId = draft.Timestamp.SequenceId;
            StableTargetId = draft.StableTargetId;
            StableProjectileId = draft.StableProjectileId;
            StableSourceId = draft.StableSourceId;
            DeterministicSeed = draft.DeterministicSeed;
            WeaponId = draft.WeaponId;
            ShotSequence = draft.ShotSequence;
            PelletIndex = draft.PelletIndex;
            ProjectileArchetype = draft.ProjectileArchetype;
            PositionMeters = draft.PositionMeters;
            Rotation = draft.Rotation;
            VelocityMetersPerSecond = draft.VelocityMetersPerSecond;
            Active = draft.Active;
            DespawnReason = draft.DespawnReason;
            ImpactKind = draft.ImpactKind;
            SurfaceNormalOrDirection = draft.SurfaceNormalOrDirection;
            RadiusMeters = draft.RadiusMeters;
            Magnitude = draft.Magnitude;
            Count = draft.Count;
            SecondaryCount = draft.SecondaryCount;
            GeometryGeneration = draft.GeometryGeneration;
            StateHashBefore = draft.StateHashBefore;
            StateHashAfter = draft.StateHashAfter;
            ExplosionReason = draft.ExplosionReason;
            RestoreScope = draft.RestoreScope;
            RestoreMode = draft.RestoreMode;
            RestoreOutcome = draft.RestoreOutcome;
            SessionReason = draft.SessionReason;
            RelatedSessionId = draft.RelatedSessionId;
        }

        public ReplayEventKind Kind { get; }
        public ReplayEventOrigin Origin { get; }
        public SimulationTimestamp Timestamp { get; }

        /// <summary>Strictly increasing capture order inside one ReplaySession.</summary>
        public ulong SequenceId { get; }

        /// <summary>
        /// Producer sequence from the authoritative SimulationTimestamp. Observed fixed samples
        /// use a recorder-local synthetic source sequence and never consume SimulationClock state.
        /// </summary>
        public ulong SourceSequenceId { get; }

        public uint StableTargetId { get; }
        public uint StableProjectileId { get; }
        public uint StableSourceId { get; }
        public uint DeterministicSeed { get; }
        public uint WeaponId { get; }
        public ulong ShotSequence { get; }
        public int PelletIndex { get; }
        public ProjectileArchetype ProjectileArchetype { get; }
        public Vector3 PositionMeters { get; }
        public Quaternion Rotation { get; }
        public Vector3 VelocityMetersPerSecond { get; }
        public bool Active { get; }
        public ProjectileDespawnReason DespawnReason { get; }
        public ImpactKind ImpactKind { get; }
        public Vector3 SurfaceNormalOrDirection { get; }
        public float RadiusMeters { get; }
        public float Magnitude { get; }
        public int Count { get; }
        public int SecondaryCount { get; }
        public long GeometryGeneration { get; }
        public ulong StateHashBefore { get; }
        public ulong StateHashAfter { get; }
        public GrenadeDetonationReason ExplosionReason { get; }
        public RestoreCommandScope RestoreScope { get; }
        public RestoreMode RestoreMode { get; }
        public RestoreOutcome RestoreOutcome { get; }
        public ReplaySessionChangeReason SessionReason { get; }
        public uint RelatedSessionId { get; }
    }

    /// <summary>
    /// Mutable-by-construction value handed to ReplayEventStore. Tests and TimelineRecorder build
    /// this value without heap allocations; the store assigns the session sequence ID.
    /// </summary>
    internal readonly struct ReplayEventDraft
    {
        internal ReplayEventDraft(
            ReplayEventKind kind,
            in SimulationTimestamp timestamp,
            uint deterministicSeed,
            ReplayEventOrigin origin = ReplayEventOrigin.LiveSimulation,
            uint stableTargetId = 0u,
            uint stableProjectileId = 0u,
            uint stableSourceId = 0u,
            uint weaponId = 0u,
            ulong shotSequence = 0UL,
            int pelletIndex = -1,
            ProjectileArchetype projectileArchetype =
                ProjectileArchetype.PistolBullet,
            Vector3 positionMeters = default,
            Quaternion rotation = default,
            Vector3 velocityMetersPerSecond = default,
            bool active = false,
            ProjectileDespawnReason despawnReason =
                ProjectileDespawnReason.None,
            ImpactKind impactKind = ImpactKind.Bullet,
            Vector3 surfaceNormalOrDirection = default,
            float radiusMeters = 0f,
            float magnitude = 0f,
            int count = 0,
            int secondaryCount = 0,
            long geometryGeneration = 0L,
            ulong stateHashBefore = 0UL,
            ulong stateHashAfter = 0UL,
            GrenadeDetonationReason explosionReason =
                GrenadeDetonationReason.None,
            RestoreCommandScope restoreScope =
                RestoreCommandScope.CurrentTarget,
            RestoreMode restoreMode = RestoreMode.Immediate,
            RestoreOutcome restoreOutcome = RestoreOutcome.Completed,
            ReplaySessionChangeReason sessionReason =
                ReplaySessionChangeReason.InitialStart,
            uint relatedSessionId = 0u)
        {
            Kind = kind;
            Timestamp = timestamp;
            DeterministicSeed = deterministicSeed;
            Origin = origin;
            StableTargetId = stableTargetId;
            StableProjectileId = stableProjectileId;
            StableSourceId = stableSourceId;
            WeaponId = weaponId;
            ShotSequence = shotSequence;
            PelletIndex = pelletIndex;
            ProjectileArchetype = projectileArchetype;
            PositionMeters = positionMeters;
            Rotation = rotation;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            Active = active;
            DespawnReason = despawnReason;
            ImpactKind = impactKind;
            SurfaceNormalOrDirection = surfaceNormalOrDirection;
            RadiusMeters = radiusMeters;
            Magnitude = magnitude;
            Count = count;
            SecondaryCount = secondaryCount;
            GeometryGeneration = geometryGeneration;
            StateHashBefore = stateHashBefore;
            StateHashAfter = stateHashAfter;
            ExplosionReason = explosionReason;
            RestoreScope = restoreScope;
            RestoreMode = restoreMode;
            RestoreOutcome = restoreOutcome;
            SessionReason = sessionReason;
            RelatedSessionId = relatedSessionId;
        }

        internal ReplayEventKind Kind { get; }
        internal ReplayEventOrigin Origin { get; }
        internal SimulationTimestamp Timestamp { get; }
        internal uint StableTargetId { get; }
        internal uint StableProjectileId { get; }
        internal uint StableSourceId { get; }
        internal uint DeterministicSeed { get; }
        internal uint WeaponId { get; }
        internal ulong ShotSequence { get; }
        internal int PelletIndex { get; }
        internal ProjectileArchetype ProjectileArchetype { get; }
        internal Vector3 PositionMeters { get; }
        internal Quaternion Rotation { get; }
        internal Vector3 VelocityMetersPerSecond { get; }
        internal bool Active { get; }
        internal ProjectileDespawnReason DespawnReason { get; }
        internal ImpactKind ImpactKind { get; }
        internal Vector3 SurfaceNormalOrDirection { get; }
        internal float RadiusMeters { get; }
        internal float Magnitude { get; }
        internal int Count { get; }
        internal int SecondaryCount { get; }
        internal long GeometryGeneration { get; }
        internal ulong StateHashBefore { get; }
        internal ulong StateHashAfter { get; }
        internal GrenadeDetonationReason ExplosionReason { get; }
        internal RestoreCommandScope RestoreScope { get; }
        internal RestoreMode RestoreMode { get; }
        internal RestoreOutcome RestoreOutcome { get; }
        internal ReplaySessionChangeReason SessionReason { get; }
        internal uint RelatedSessionId { get; }

        internal bool IsValid =>
            IsKnownKind(Kind) &&
            (Origin == ReplayEventOrigin.LiveSimulation ||
             Origin == ReplayEventOrigin.ReplayGenerated) &&
            Timestamp.IsClockIssued &&
            DeterministicSeed != 0u &&
            HasValidIdentityForKind() &&
            IsFinite(PositionMeters) &&
            IsFinite(Rotation) &&
            IsFinite(VelocityMetersPerSecond) &&
            IsFinite(SurfaceNormalOrDirection) &&
            IsFinite(RadiusMeters) &&
            IsFinite(Magnitude);

        private bool HasValidIdentityForKind()
        {
            switch (Kind)
            {
                case ReplayEventKind.SessionStarted:
                case ReplayEventKind.SessionCleared:
                    return HasNoStableIdentity() &&
                           RelatedSessionId == 0u;
                case ReplayEventKind.SessionChanged:
                    return HasNoStableIdentity() &&
                           RelatedSessionId != 0u;
                case ReplayEventKind.WeaponFired:
                    return WeaponId != 0u &&
                           StableSourceId != 0u;
                case ReplayEventKind.ProjectileSpawn:
                case ReplayEventKind.ProjectileSample:
                case ReplayEventKind.ProjectileDespawn:
                case ReplayEventKind.ProjectileImpact:
                case ReplayEventKind.Explosion:
                    return StableProjectileId != 0u &&
                           StableSourceId != 0u;
                case ReplayEventKind.DeformationPatch:
                    return StableTargetId != 0u &&
                           StableSourceId != 0u;
                case ReplayEventKind.Restore:
                    return StableTargetId != 0u;
                default:
                    return false;
            }
        }

        private bool HasNoStableIdentity()
        {
            return StableTargetId == 0u &&
                   StableProjectileId == 0u &&
                   StableSourceId == 0u &&
                   WeaponId == 0u &&
                   ShotSequence == 0UL;
        }

        private static bool IsKnownKind(ReplayEventKind value)
        {
            return value == ReplayEventKind.SessionStarted ||
                   value == ReplayEventKind.WeaponFired ||
                   value == ReplayEventKind.ProjectileSpawn ||
                   value == ReplayEventKind.ProjectileSample ||
                   value == ReplayEventKind.ProjectileImpact ||
                   value == ReplayEventKind.DeformationPatch ||
                   value == ReplayEventKind.Explosion ||
                   value == ReplayEventKind.Restore ||
                   value == ReplayEventKind.ProjectileDespawn ||
                   value == ReplayEventKind.SessionCleared ||
                   value == ReplayEventKind.SessionChanged;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(Quaternion value)
        {
            return IsFinite(value.x) &&
                   IsFinite(value.y) &&
                   IsFinite(value.z) &&
                   IsFinite(value.w);
        }
    }

    public readonly struct ReplayEventStoreMemoryCounters
    {
        internal ReplayEventStoreMemoryCounters(
            int eventCount,
            int eventCapacity,
            int maximumEventCount,
            long droppedEventCount,
            long estimatedAllocatedBytes)
        {
            EventCount = eventCount;
            EventCapacity = eventCapacity;
            MaximumEventCount = maximumEventCount;
            DroppedEventCount = droppedEventCount;
            EstimatedAllocatedBytes = estimatedAllocatedBytes;
        }

        public int EventCount { get; }
        public int EventCapacity { get; }
        public int MaximumEventCount { get; }
        public long DroppedEventCount { get; }
        public long EstimatedAllocatedBytes { get; }
    }

    public readonly struct ReplaySessionSummary
    {
        internal ReplaySessionSummary(
            uint sessionId,
            int eventCount,
            int projectileTrackCount,
            int deformationTrackCount,
            ulong eventHash,
            ReplaySessionChangeReason closeReason)
        {
            SessionId = sessionId;
            EventCount = eventCount;
            ProjectileTrackCount = projectileTrackCount;
            DeformationTrackCount = deformationTrackCount;
            EventHash = eventHash;
            CloseReason = closeReason;
        }

        public uint SessionId { get; }
        public int EventCount { get; }
        public int ProjectileTrackCount { get; }
        public int DeformationTrackCount { get; }
        public ulong EventHash { get; }
        public ReplaySessionChangeReason CloseReason { get; }
    }
}
