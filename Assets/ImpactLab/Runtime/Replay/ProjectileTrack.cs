using System;
using ImpactLab.Projectiles;
using UnityEngine;

namespace ImpactLab.Replay
{
    /// <summary>
    /// One allocation-free fixed-tick state stored by <see cref="ProjectileTrack"/> after the
    /// track buffer has reached its configured capacity.
    /// </summary>
    public readonly struct ProjectileTrackSample
    {
        internal ProjectileTrackSample(
            double timeSeconds,
            long tickIndex,
            Vector3 positionMeters,
            Quaternion rotation,
            Vector3 velocityMetersPerSecond,
            bool isActive)
        {
            TimeSeconds = timeSeconds;
            TickIndex = tickIndex;
            PositionMeters = positionMeters;
            Rotation = rotation;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            IsActive = isActive;
        }

        public double TimeSeconds { get; }

        public long TickIndex { get; }

        public Vector3 PositionMeters { get; }

        public Quaternion Rotation { get; }

        public Vector3 VelocityMetersPerSecond { get; }

        public bool IsActive { get; }

        internal static bool TryCreate(
            double timeSeconds,
            long tickIndex,
            Vector3 positionMeters,
            Quaternion rotation,
            Vector3 velocityMetersPerSecond,
            bool isActive,
            out ProjectileTrackSample sample)
        {
            if (!ProjectileTrack.IsFiniteNonNegative(timeSeconds) ||
                tickIndex < 0L ||
                !ProjectileTrack.IsFinite(positionMeters) ||
                !ProjectileTrack.IsFinite(velocityMetersPerSecond) ||
                !ProjectileTrack.TryNormalizeRotation(
                    rotation,
                    out Quaternion normalizedRotation))
            {
                sample = default;
                return false;
            }

            sample = new ProjectileTrackSample(
                timeSeconds,
                tickIndex,
                positionMeters,
                normalizedRotation,
                velocityMetersPerSecond,
                isActive);
            return true;
        }
    }

    /// <summary>
    /// Interpolated presentation state. The lower/upper ticks identify the factual samples used;
    /// InterpolationFactor is zero for an exact sample.
    /// </summary>
    public readonly struct ProjectileTrackState
    {
        internal ProjectileTrackState(
            double timeSeconds,
            Vector3 positionMeters,
            Quaternion rotation,
            Vector3 velocityMetersPerSecond,
            bool isActive,
            long lowerTickIndex,
            long upperTickIndex,
            float interpolationFactor)
        {
            TimeSeconds = timeSeconds;
            PositionMeters = positionMeters;
            Rotation = rotation;
            VelocityMetersPerSecond = velocityMetersPerSecond;
            IsActive = isActive;
            LowerTickIndex = lowerTickIndex;
            UpperTickIndex = upperTickIndex;
            InterpolationFactor = interpolationFactor;
        }

        public double TimeSeconds { get; }

        public Vector3 PositionMeters { get; }

        public Quaternion Rotation { get; }

        public Vector3 VelocityMetersPerSecond { get; }

        public bool IsActive { get; }

        public long LowerTickIndex { get; }

        public long UpperTickIndex { get; }

        public float InterpolationFactor { get; }
    }

    public readonly struct ProjectileTrackMemoryCounters
    {
        internal ProjectileTrackMemoryCounters(
            int sampleCount,
            int sampleCapacity,
            long droppedSampleCount,
            long conservativeAllocatedBytes)
        {
            SampleCount = sampleCount;
            SampleCapacity = sampleCapacity;
            DroppedSampleCount = droppedSampleCount;
            ConservativeAllocatedBytes = conservativeAllocatedBytes;
        }

        public int SampleCount { get; }

        public int SampleCapacity { get; }

        public long DroppedSampleCount { get; }

        public long ConservativeAllocatedBytes { get; }
    }

    /// <summary>
    /// Bounded, reusable fixed-tick history for one session-scoped projectile identity.
    /// Samples live in logical time order over a controlled-growing ring buffer.
    /// </summary>
    public sealed class ProjectileTrack
    {
        public const double MinimumHistorySeconds = 0.1d;
        public const double MaximumHistorySeconds = 30d;
        public const int MinimumMaximumSamples = 2;
        public const int MaximumMaximumSamples = 65536;
        public const double DefaultHistorySeconds = 25d;
        public const int DefaultMaximumSamples = 2048;
        public const int DefaultInitialCapacity = 128;

        private const int ConservativeTrackObjectBytes = 128;
        private const int ConservativeArrayObjectBytes = 32;
        private const int ConservativeSampleBytes = 64;
        private const float MinimumRotationSquaredMagnitude = 0.000000000001f;

        private ProjectileTrackSample[] samples;
        private int headIndex;
        private int sampleCount;
        private int maximumSamples;
        private double historySeconds;
        private long droppedSampleCount;

        private uint runtimeProjectileId;
        private uint stableSourceId;
        private ProjectileArchetype archetype;
        private bool hasSpawn;
        private bool hasDespawn;
        private double spawnTimeSeconds;
        private double despawnTimeSeconds;
        private long spawnTickIndex;
        private long despawnTickIndex;

        internal ProjectileTrack(
            double configuredHistorySeconds = DefaultHistorySeconds,
            int configuredMaximumSamples = DefaultMaximumSamples,
            int initialCapacity = DefaultInitialCapacity)
        {
            if (!IsValidConfiguration(
                    configuredHistorySeconds,
                    configuredMaximumSamples) ||
                initialCapacity < 0 ||
                initialCapacity > configuredMaximumSamples)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialCapacity),
                    "Projectile track configuration is outside its supported bounds.");
            }

            historySeconds = configuredHistorySeconds;
            maximumSamples = configuredMaximumSamples;
            samples = initialCapacity > 0
                ? new ProjectileTrackSample[initialCapacity]
                : Array.Empty<ProjectileTrackSample>();
            ResetLogicalState();
        }

        public uint RuntimeProjectileId => runtimeProjectileId;

        public uint StableSourceId => stableSourceId;

        public ProjectileArchetype Archetype => archetype;

        public bool HasIdentity => runtimeProjectileId != 0u;

        public bool HasSpawn => hasSpawn;

        public bool HasDespawn => hasDespawn;

        public double SpawnTimeSeconds => spawnTimeSeconds;

        public double DespawnTimeSeconds => despawnTimeSeconds;

        public long SpawnTickIndex => spawnTickIndex;

        public long DespawnTickIndex => despawnTickIndex;

        public double HistorySeconds => historySeconds;

        public int MaximumSamples => maximumSamples;

        public int Count => sampleCount;

        public int Capacity => samples.Length;

        public long DroppedSampleCount => droppedSampleCount;

        public long ConservativeAllocatedBytes =>
            ConservativeTrackObjectBytes +
            (samples.Length > 0
                ? ConservativeArrayObjectBytes +
                  ((long)samples.Length * ConservativeSampleBytes)
                : 0L);

        public ProjectileTrackMemoryCounters MemoryCounters =>
            new ProjectileTrackMemoryCounters(
                sampleCount,
                samples.Length,
                droppedSampleCount,
                ConservativeAllocatedBytes);

        internal static ProjectileTrack Create(
            double configuredHistorySeconds = DefaultHistorySeconds,
            int configuredMaximumSamples = DefaultMaximumSamples,
            int initialCapacity = DefaultInitialCapacity)
        {
            return new ProjectileTrack(
                configuredHistorySeconds,
                configuredMaximumSamples,
                initialCapacity);
        }

        internal bool TryConfigure(
            double configuredHistorySeconds,
            int configuredMaximumSamples)
        {
            if (!IsValidConfiguration(
                    configuredHistorySeconds,
                    configuredMaximumSamples))
            {
                return false;
            }

            historySeconds = configuredHistorySeconds;
            maximumSamples = configuredMaximumSamples;
            while (sampleCount > maximumSamples)
            {
                DropOldestSample();
            }

            if (sampleCount > 0)
            {
                EvictExpiredSamples(GetSampleUnchecked(sampleCount - 1).TimeSeconds);
            }

            return true;
        }

        /// <summary>
        /// Opens the inclusive spawn boundary of the projectile's [spawn, despawn) visibility
        /// interval. A pooled track must be cleared before it can receive a new identity.
        /// </summary>
        internal bool TryBegin(
            uint configuredRuntimeProjectileId,
            uint configuredStableSourceId,
            double configuredSpawnTimeSeconds,
            long configuredSpawnTickIndex)
        {
            return TryBegin(
                configuredRuntimeProjectileId,
                configuredStableSourceId,
                ProjectileArchetype.PistolBullet,
                configuredSpawnTimeSeconds,
                configuredSpawnTickIndex);
        }

        internal bool TryBegin(
            uint configuredRuntimeProjectileId,
            uint configuredStableSourceId,
            ProjectileArchetype configuredArchetype,
            double configuredSpawnTimeSeconds,
            long configuredSpawnTickIndex)
        {
            if (HasIdentity ||
                hasSpawn ||
                sampleCount != 0 ||
                configuredRuntimeProjectileId == 0u ||
                configuredArchetype < ProjectileArchetype.PistolBullet ||
                configuredArchetype > ProjectileArchetype.GrenadeShell ||
                !IsFiniteNonNegative(configuredSpawnTimeSeconds) ||
                configuredSpawnTickIndex < 0L)
            {
                return false;
            }

            runtimeProjectileId = configuredRuntimeProjectileId;
            stableSourceId = configuredStableSourceId;
            archetype = configuredArchetype;
            spawnTimeSeconds = configuredSpawnTimeSeconds;
            spawnTickIndex = configuredSpawnTickIndex;
            hasSpawn = true;
            return true;
        }

        /// <summary>
        /// Closes the exclusive despawn boundary. A sample exactly on this boundary may be retained
        /// as factual terminal data, but evaluation at the same time is not visible.
        /// </summary>
        internal bool TryEnd(
            double configuredDespawnTimeSeconds,
            long configuredDespawnTickIndex)
        {
            if (!hasSpawn ||
                hasDespawn ||
                !IsFiniteNonNegative(configuredDespawnTimeSeconds) ||
                configuredDespawnTimeSeconds < spawnTimeSeconds ||
                configuredDespawnTickIndex < spawnTickIndex)
            {
                return false;
            }

            if (sampleCount > 0)
            {
                ProjectileTrackSample newest =
                    GetSampleUnchecked(sampleCount - 1);
                if (configuredDespawnTimeSeconds < newest.TimeSeconds ||
                    configuredDespawnTickIndex < newest.TickIndex)
                {
                    return false;
                }
            }

            despawnTimeSeconds = configuredDespawnTimeSeconds;
            despawnTickIndex = configuredDespawnTickIndex;
            hasDespawn = true;
            return true;
        }

        internal bool TryAddSample(
            double timeSeconds,
            long tickIndex,
            Vector3 positionMeters,
            Quaternion rotation,
            Vector3 velocityMetersPerSecond,
            bool isActive)
        {
            if (!ProjectileTrackSample.TryCreate(
                    timeSeconds,
                    tickIndex,
                    positionMeters,
                    rotation,
                    velocityMetersPerSecond,
                    isActive,
                    out ProjectileTrackSample sample))
            {
                return false;
            }

            return TryAddSample(in sample);
        }

        internal bool TryAddSample(in ProjectileTrackSample sample)
        {
            if (!hasSpawn ||
                !IsSampleValid(in sample) ||
                sample.TimeSeconds < spawnTimeSeconds ||
                sample.TickIndex < spawnTickIndex ||
                (hasDespawn &&
                 (sample.TimeSeconds > despawnTimeSeconds ||
                  sample.TickIndex > despawnTickIndex)))
            {
                return false;
            }

            if (sampleCount > 0)
            {
                ProjectileTrackSample newest =
                    GetSampleUnchecked(sampleCount - 1);
                if (sample.TimeSeconds < newest.TimeSeconds ||
                    sample.TickIndex < newest.TickIndex)
                {
                    return false;
                }
            }

            TryNormalizeRotation(
                sample.Rotation,
                out Quaternion normalizedRotation);
            var normalizedSample = new ProjectileTrackSample(
                sample.TimeSeconds,
                sample.TickIndex,
                sample.PositionMeters,
                normalizedRotation,
                sample.VelocityMetersPerSecond,
                sample.IsActive);
            EvictExpiredSamples(sample.TimeSeconds);
            EnsureSpaceForOneSample();
            int writeIndex = PhysicalIndex(sampleCount);
            samples[writeIndex] = normalizedSample;
            sampleCount++;
            return true;
        }

        public bool IsVisibleAt(double timeSeconds)
        {
            return IsFiniteNonNegative(timeSeconds) &&
                   hasSpawn &&
                   timeSeconds >= spawnTimeSeconds &&
                   (!hasDespawn || timeSeconds < despawnTimeSeconds);
        }

        /// <summary>
        /// Evaluates only between factual samples. Position and velocity use linear interpolation;
        /// orientation uses spherical interpolation so angular speed does not depend on quaternion
        /// component length. Requests outside the retained sample range are never extrapolated.
        /// </summary>
        public bool TryEvaluate(
            double timeSeconds,
            out ProjectileTrackState state)
        {
            state = default;
            if (!IsVisibleAt(timeSeconds) || sampleCount == 0)
            {
                return false;
            }

            ProjectileTrackSample oldest = GetSampleUnchecked(0);
            ProjectileTrackSample newest =
                GetSampleUnchecked(sampleCount - 1);
            if (timeSeconds < oldest.TimeSeconds ||
                timeSeconds > newest.TimeSeconds)
            {
                return false;
            }

            int lowerLogicalIndex = FindLastSampleAtOrBefore(timeSeconds);
            if (lowerLogicalIndex < 0)
            {
                return false;
            }

            ProjectileTrackSample lower =
                GetSampleUnchecked(lowerLogicalIndex);
            if (timeSeconds.Equals(lower.TimeSeconds))
            {
                state = CreateExactState(in lower, timeSeconds);
                return true;
            }

            int upperLogicalIndex = lowerLogicalIndex + 1;
            if (upperLogicalIndex >= sampleCount)
            {
                return false;
            }

            ProjectileTrackSample upper =
                GetSampleUnchecked(upperLogicalIndex);
            double durationSeconds = upper.TimeSeconds - lower.TimeSeconds;
            if (durationSeconds <= 0d)
            {
                return false;
            }

            float interpolationFactor = Mathf.Clamp01(
                (float)((timeSeconds - lower.TimeSeconds) / durationSeconds));
            state = new ProjectileTrackState(
                timeSeconds,
                Vector3.Lerp(
                    lower.PositionMeters,
                    upper.PositionMeters,
                    interpolationFactor),
                Quaternion.Slerp(
                    lower.Rotation,
                    upper.Rotation,
                    interpolationFactor),
                Vector3.Lerp(
                    lower.VelocityMetersPerSecond,
                    upper.VelocityMetersPerSecond,
                    interpolationFactor),
                lower.IsActive,
                lower.TickIndex,
                upper.TickIndex,
                interpolationFactor);
            return true;
        }

        public bool TryGetSample(
            int logicalIndex,
            out ProjectileTrackSample sample)
        {
            if (logicalIndex < 0 || logicalIndex >= sampleCount)
            {
                sample = default;
                return false;
            }

            sample = GetSampleUnchecked(logicalIndex);
            return true;
        }

        /// <summary>
        /// Resets all session-owned state while deliberately retaining the largest allocated
        /// sample array so a pooled track can be reused without another warm-path allocation.
        /// </summary>
        internal void Clear()
        {
            ResetLogicalState();
        }

        private void ResetLogicalState()
        {
            headIndex = 0;
            sampleCount = 0;
            droppedSampleCount = 0L;
            runtimeProjectileId = 0u;
            stableSourceId = 0u;
            archetype = ProjectileArchetype.PistolBullet;
            hasSpawn = false;
            hasDespawn = false;
            spawnTimeSeconds = 0d;
            despawnTimeSeconds = 0d;
            spawnTickIndex = 0L;
            despawnTickIndex = 0L;
        }

        private void EvictExpiredSamples(double newestTimeSeconds)
        {
            double earliestRetainedTime = newestTimeSeconds - historySeconds;
            while (sampleCount > 0 &&
                   GetSampleUnchecked(0).TimeSeconds < earliestRetainedTime)
            {
                DropOldestSample();
            }
        }

        private void EnsureSpaceForOneSample()
        {
            if (sampleCount >= maximumSamples)
            {
                DropOldestSample();
                return;
            }

            if (sampleCount < samples.Length)
            {
                return;
            }

            if (samples.Length < maximumSamples)
            {
                int doubledCapacity = samples.Length > 0
                    ? samples.Length * 2
                    : 1;
                int nextCapacity = Math.Min(
                    maximumSamples,
                    Math.Max(samples.Length + 1, doubledCapacity));
                var grown = new ProjectileTrackSample[nextCapacity];
                for (int logicalIndex = 0;
                     logicalIndex < sampleCount;
                     logicalIndex++)
                {
                    grown[logicalIndex] =
                        GetSampleUnchecked(logicalIndex);
                }

                samples = grown;
                headIndex = 0;
                return;
            }

            DropOldestSample();
        }

        private void DropOldestSample()
        {
            if (sampleCount <= 0)
            {
                return;
            }

            headIndex++;
            if (headIndex >= samples.Length)
            {
                headIndex = 0;
            }

            sampleCount--;
            droppedSampleCount++;
            if (sampleCount == 0)
            {
                headIndex = 0;
            }
        }

        private int FindLastSampleAtOrBefore(double timeSeconds)
        {
            int low = 0;
            int high = sampleCount - 1;
            int result = -1;
            while (low <= high)
            {
                int middle = low + ((high - low) / 2);
                ProjectileTrackSample sample =
                    GetSampleUnchecked(middle);
                if (sample.TimeSeconds <= timeSeconds)
                {
                    result = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return result;
        }

        private ProjectileTrackSample GetSampleUnchecked(int logicalIndex)
        {
            return samples[PhysicalIndex(logicalIndex)];
        }

        private int PhysicalIndex(int logicalIndex)
        {
            int index = headIndex + logicalIndex;
            if (index >= samples.Length)
            {
                index %= samples.Length;
            }

            return index;
        }

        private static ProjectileTrackState CreateExactState(
            in ProjectileTrackSample sample,
            double requestedTimeSeconds)
        {
            return new ProjectileTrackState(
                requestedTimeSeconds,
                sample.PositionMeters,
                sample.Rotation,
                sample.VelocityMetersPerSecond,
                sample.IsActive,
                sample.TickIndex,
                sample.TickIndex,
                0f);
        }

        private static bool IsSampleValid(in ProjectileTrackSample sample)
        {
            return IsFiniteNonNegative(sample.TimeSeconds) &&
                   sample.TickIndex >= 0L &&
                   IsFinite(sample.PositionMeters) &&
                   IsFinite(sample.VelocityMetersPerSecond) &&
                   TryNormalizeRotation(sample.Rotation, out _);
        }

        private static bool IsValidConfiguration(
            double configuredHistorySeconds,
            int configuredMaximumSamples)
        {
            return IsFiniteNonNegative(configuredHistorySeconds) &&
                   configuredHistorySeconds >= MinimumHistorySeconds &&
                   configuredHistorySeconds <= MaximumHistorySeconds &&
                   configuredMaximumSamples >= MinimumMaximumSamples &&
                   configuredMaximumSamples <= MaximumMaximumSamples;
        }

        internal static bool IsFiniteNonNegative(double value)
        {
            return !double.IsNaN(value) &&
                   !double.IsInfinity(value) &&
                   value >= 0d;
        }

        internal static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) &&
                   !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) &&
                   !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) &&
                   !float.IsInfinity(value.z);
        }

        internal static bool TryNormalizeRotation(
            Quaternion rotation,
            out Quaternion normalized)
        {
            if (float.IsNaN(rotation.x) ||
                float.IsInfinity(rotation.x) ||
                float.IsNaN(rotation.y) ||
                float.IsInfinity(rotation.y) ||
                float.IsNaN(rotation.z) ||
                float.IsInfinity(rotation.z) ||
                float.IsNaN(rotation.w) ||
                float.IsInfinity(rotation.w))
            {
                normalized = default;
                return false;
            }

            float squaredMagnitude =
                (rotation.x * rotation.x) +
                (rotation.y * rotation.y) +
                (rotation.z * rotation.z) +
                (rotation.w * rotation.w);
            if (squaredMagnitude <= MinimumRotationSquaredMagnitude ||
                float.IsNaN(squaredMagnitude) ||
                float.IsInfinity(squaredMagnitude))
            {
                normalized = default;
                return false;
            }

            float inverseMagnitude = 1f / Mathf.Sqrt(squaredMagnitude);
            normalized = new Quaternion(
                rotation.x * inverseMagnitude,
                rotation.y * inverseMagnitude,
                rotation.z * inverseMagnitude,
                rotation.w * inverseMagnitude);
            return true;
        }
    }
}
