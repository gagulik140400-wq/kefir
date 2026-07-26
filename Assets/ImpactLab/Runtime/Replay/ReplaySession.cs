using System;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;

namespace ImpactLab.Replay
{
    public readonly struct ReplaySessionMemoryCounters
    {
        internal ReplaySessionMemoryCounters(
            ReplayEventStoreMemoryCounters eventStore,
            RuntimeIdRegistryMemoryCounters runtimeIds,
            int projectileTrackCount,
            int projectileSampleCount,
            long projectileTrackAllocatedBytes,
            int deformationTrackCount,
            int deformationPatchCount,
            long deformationTrackAllocatedBytes,
            long estimatedAllocatedBytes,
            long memoryBudgetBytes)
        {
            EventStore = eventStore;
            RuntimeIds = runtimeIds;
            ProjectileTrackCount = projectileTrackCount;
            ProjectileSampleCount = projectileSampleCount;
            ProjectileTrackAllocatedBytes = projectileTrackAllocatedBytes;
            DeformationTrackCount = deformationTrackCount;
            DeformationPatchCount = deformationPatchCount;
            DeformationTrackAllocatedBytes = deformationTrackAllocatedBytes;
            EstimatedAllocatedBytes = estimatedAllocatedBytes;
            MemoryBudgetBytes = memoryBudgetBytes;
        }

        public ReplayEventStoreMemoryCounters EventStore { get; }
        public RuntimeIdRegistryMemoryCounters RuntimeIds { get; }
        public int ProjectileTrackCount { get; }
        public int ProjectileSampleCount { get; }
        public long ProjectileTrackAllocatedBytes { get; }
        public int DeformationTrackCount { get; }
        public int DeformationPatchCount { get; }
        public long DeformationTrackAllocatedBytes { get; }
        public long EstimatedAllocatedBytes { get; }
        public long MemoryBudgetBytes { get; }
        public bool IsWithinBudget => EstimatedAllocatedBytes <= MemoryBudgetBytes;
    }

    /// <summary>
    /// Reusable bounded storage for the one active replay session. A session boundary resets
    /// logical counts and registries but retains warmed arrays and track objects.
    /// </summary>
    public sealed class ReplaySession
    {
        public const double DefaultHistorySeconds = 20d;
        public const double MaximumHistorySeconds = 30d;
        public const int DefaultMemoryBudgetMiB = 64;
        public const int MinimumMemoryBudgetMiB = 8;
        public const int MaximumMemoryBudgetMiB = 64;
        public const int DefaultMaximumEventCount = 90000;
        public const int DefaultMaximumProjectileTracks = 256;
        public const int DefaultMaximumDeformationTracks = 128;
        public const int DefaultMaximumPatchesPerTrack = 256;
        public const int DefaultInitialProjectileTrackCapacity = 8;
        public const int DefaultInitialDeformationTrackCapacity = 8;
        private const int InitialEventCapacity = 1024;
        private const int InitialSamplesPerProjectileTrack = 8;
        private const int InitialPatchesPerDeformationTrack = 8;
        private const ulong ObservedSequenceDomain = 0x8000000000000000UL;

        private readonly double fixedTickSeconds;
        private readonly double historySeconds;
        private readonly long memoryBudgetBytes;
        private readonly int maximumProjectileTracks;
        private readonly int maximumDeformationTracks;
        private readonly int maximumSamplesPerProjectileTrack;
        private readonly int maximumPatchesPerDeformationTrack;
        private readonly ReplayEventStore eventStore;
        private readonly RuntimeIdRegistry runtimeIds;

        private ProjectileTrack[] projectileTracks;
        private DeformationTrack[] deformationTracks;
        private uint[] deformationTrackTargetIds;
        private int projectileTrackObjectCount;
        private int deformationTrackObjectCount;
        private uint sessionId;
        private uint sessionSeed;
        private string label;
        private ulong nextObservedSourceSequence;
        private bool isActive;
        private bool hasBegunInitialSession;
        private bool hasLastCompletedSummary;
        private long rejectedProjectileTrackAcquireCount;
        private ReplaySessionSummary lastCompletedSummary;

        public ReplaySession(
            double fixedTickSeconds,
            double historySeconds = DefaultHistorySeconds,
            int memoryBudgetMiB = DefaultMemoryBudgetMiB,
            int maximumEventCount = DefaultMaximumEventCount,
            int maximumProjectileTracks = DefaultMaximumProjectileTracks,
            int maximumDeformationTracks = DefaultMaximumDeformationTracks,
            int initialProjectileTrackCapacity =
                DefaultInitialProjectileTrackCapacity,
            int initialDeformationTrackCapacity =
                DefaultInitialDeformationTrackCapacity)
        {
            if (!IsFinite(fixedTickSeconds) ||
                fixedTickSeconds <= 0d ||
                fixedTickSeconds > 1d)
            {
                throw new ArgumentOutOfRangeException(nameof(fixedTickSeconds));
            }

            if (!IsFinite(historySeconds) ||
                historySeconds < ProjectileTrack.MinimumHistorySeconds ||
                historySeconds > MaximumHistorySeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(historySeconds));
            }

            if (memoryBudgetMiB < MinimumMemoryBudgetMiB ||
                memoryBudgetMiB > MaximumMemoryBudgetMiB)
            {
                throw new ArgumentOutOfRangeException(nameof(memoryBudgetMiB));
            }

            if (maximumEventCount < InitialEventCapacity ||
                maximumEventCount > ReplayEventStore.DefaultMaximumEventCount)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumEventCount));
            }

            if (maximumProjectileTracks < 1 ||
                maximumProjectileTracks >
                DefaultMaximumProjectileTracks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumProjectileTracks));
            }

            if (initialProjectileTrackCapacity < 0 ||
                initialProjectileTrackCapacity > maximumProjectileTracks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialProjectileTrackCapacity));
            }

            if (maximumDeformationTracks < 1 ||
                maximumDeformationTracks >
                DefaultMaximumDeformationTracks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumDeformationTracks));
            }

            if (initialDeformationTrackCapacity < 0 ||
                initialDeformationTrackCapacity > maximumDeformationTracks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialDeformationTrackCapacity));
            }

            this.fixedTickSeconds = fixedTickSeconds;
            this.historySeconds = historySeconds;
            this.maximumProjectileTracks = maximumProjectileTracks;
            this.maximumDeformationTracks = maximumDeformationTracks;
            memoryBudgetBytes = (long)memoryBudgetMiB * 1024L * 1024L;
            double requiredSamples =
                Math.Ceiling(historySeconds / fixedTickSeconds) + 2d;
            if (!IsFinite(requiredSamples) ||
                requiredSamples > ProjectileTrack.MaximumMaximumSamples)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fixedTickSeconds),
                    "Fixed tick rate requires more projectile samples than the supported per-track maximum.");
            }

            maximumSamplesPerProjectileTrack = Math.Max(
                InitialSamplesPerProjectileTrack,
                Math.Max(
                    ProjectileTrack.MinimumMaximumSamples,
                    (int)requiredSamples));
            maximumPatchesPerDeformationTrack =
                DefaultMaximumPatchesPerTrack;
            long conservativeTrackBudget =
                ((long)maximumProjectileTracks *
                 (160L +
                  ((long)maximumSamplesPerProjectileTrack * 64L))) +
                ((long)maximumDeformationTracks *
                 (160L +
                  ((long)maximumPatchesPerDeformationTrack *
                   DeformationTrack.EstimatedRecordPayloadBytes))) +
                (1024L * 1024L);
            long availableEventBytes =
                memoryBudgetBytes - conservativeTrackBudget;
            int budgetBoundedEventCount = availableEventBytes > 0L
                ? (int)Math.Min(
                    int.MaxValue,
                    availableEventBytes /
                    ReplayEventStore.ConservativeBytesPerRecord)
                : 0;
            int effectiveMaximumEventCount =
                Math.Min(maximumEventCount, budgetBoundedEventCount);
            if (effectiveMaximumEventCount < InitialEventCapacity)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(memoryBudgetMiB),
                    "Replay memory budget cannot hold the configured bounded tracks.");
            }

            eventStore = new ReplayEventStore(
                historySeconds,
                InitialEventCapacity,
                effectiveMaximumEventCount);
            runtimeIds = new RuntimeIdRegistry(
                Math.Max(1, initialProjectileTrackCapacity),
                RuntimeIdRegistry.DefaultMaximumProjectileCount,
                RuntimeIdRegistry.DefaultInitialAuthoredCapacity,
                RuntimeIdRegistry.DefaultMaximumAuthoredCountPerDomain);
            projectileTracks = new ProjectileTrack[
                Math.Max(1, initialProjectileTrackCapacity)];
            deformationTracks = new DeformationTrack[
                Math.Max(1, initialDeformationTrackCapacity)];
            deformationTrackTargetIds = new uint[
                Math.Max(1, initialDeformationTrackCapacity)];

            PrewarmProjectileTracks(initialProjectileTrackCapacity);
            PrewarmDeformationTracks(initialDeformationTrackCapacity);
        }

        public uint SessionId => sessionId;
        public uint SessionSeed => sessionSeed;
        public string Label => label;
        public bool IsActive => isActive;
        public double FixedTickSeconds => fixedTickSeconds;
        public double HistorySeconds => historySeconds;
        public ReplayEventStore Events => eventStore;
        internal RuntimeIdRegistry RuntimeIds => runtimeIds;
        public int ProjectileTrackCount => CountActiveProjectileTracks();
        public int DeformationTrackCount => CountActiveDeformationTracks();
        public long RejectedProjectileTrackAcquireCount =>
            rejectedProjectileTrackAcquireCount;
        public bool HasLastCompletedSummary => hasLastCompletedSummary;
        public ReplaySessionSummary LastCompletedSummary => lastCompletedSummary;

        public ReplaySessionMemoryCounters MemoryCounters
        {
            get
            {
                int projectileSampleCount = 0;
                long projectileBytes = 0L;
                for (int index = 0;
                     index < projectileTrackObjectCount;
                     index++)
                {
                    ProjectileTrack track = projectileTracks[index];
                    if (track == null)
                    {
                        continue;
                    }

                    projectileSampleCount += track.Count;
                    projectileBytes += track.ConservativeAllocatedBytes;
                }

                int deformationPatchCount = 0;
                long deformationBytes = 0L;
                for (int index = 0;
                     index < deformationTrackObjectCount;
                     index++)
                {
                    DeformationTrack track = deformationTracks[index];
                    if (track == null)
                    {
                        continue;
                    }

                    deformationPatchCount += track.Count;
                    deformationBytes += track.EstimatedAllocatedPayloadBytes;
                }

                ReplayEventStoreMemoryCounters eventCounters =
                    eventStore.MemoryCounters;
                RuntimeIdRegistryMemoryCounters idCounters =
                    runtimeIds.MemoryCounters;
                long totalBytes =
                    eventCounters.EstimatedAllocatedBytes +
                    idCounters.EstimatedCapacityPayloadBytes +
                    projectileBytes +
                    deformationBytes +
                    ((long)projectileTracks.Length * IntPtr.Size) +
                    ((long)deformationTracks.Length * IntPtr.Size);
                return new ReplaySessionMemoryCounters(
                    eventCounters,
                    idCounters,
                    CountActiveProjectileTracks(),
                    projectileSampleCount,
                    projectileBytes,
                    CountActiveDeformationTracks(),
                    deformationPatchCount,
                    deformationBytes,
                    totalBytes,
                    memoryBudgetBytes);
            }
        }

        internal bool BeginInitial(
            uint initialSessionId,
            uint deterministicSeed,
            double timeSeconds,
            long tickIndex,
            string sessionLabel = "Live recording")
        {
            if (isActive ||
                hasBegunInitialSession ||
                eventStore.SimulationMode != SimulationMode.LiveRecording ||
                eventStore.Count != 0 ||
                eventStore.LastIssuedSequenceId != 0UL ||
                initialSessionId == 0u ||
                deterministicSeed == 0u ||
                !IsValidTimelinePoint(timeSeconds, tickIndex))
            {
                return false;
            }

            uint eventSeed = BuildDeterministicSeed(
                deterministicSeed,
                initialSessionId,
                tickIndex,
                ReplayEventKind.SessionStarted);
            SimulationTimestamp timestamp = new SimulationTimestamp(
                timeSeconds,
                tickIndex,
                ObservedSequenceDomain | 1UL,
                eventSeed);
            var draft = new ReplayEventDraft(
                ReplayEventKind.SessionStarted,
                in timestamp,
                eventSeed,
                sessionReason: ReplaySessionChangeReason.InitialStart);
            if (eventStore.TryAppend(in draft, out _) !=
                ReplayStoreWriteResult.Appended)
            {
                return false;
            }

            sessionId = initialSessionId;
            sessionSeed = deterministicSeed;
            label = sessionLabel ?? string.Empty;
            nextObservedSourceSequence = 1UL;
            isActive = true;
            hasBegunInitialSession = true;
            return true;
        }

        /// <summary>
        /// Explicit global timeline clear. RestoreAll is intentionally not a session boundary.
        /// The outgoing summary includes SessionCleared; the new reusable store begins with one
        /// SessionChanged record that references the prior session.
        /// </summary>
        internal bool ClearAndBeginNew(
            ReplaySessionChangeReason reason,
            double timeSeconds,
            long tickIndex,
            string sessionLabel = "Live recording")
        {
            if (!CanMutateSession ||
                reason == ReplaySessionChangeReason.InitialStart ||
                !IsValidTimelinePoint(timeSeconds, tickIndex) ||
                sessionId == uint.MaxValue)
            {
                return false;
            }

            uint previousSessionId = sessionId;
            SimulationTimestamp clearTimestamp = CreateObservedTimestamp(
                timeSeconds,
                tickIndex,
                BuildDeterministicSeed(
                    sessionSeed,
                    previousSessionId,
                    tickIndex,
                    ReplayEventKind.SessionCleared));
            var clearDraft = new ReplayEventDraft(
                ReplayEventKind.SessionCleared,
                in clearTimestamp,
                clearTimestamp.DeterministicSeed,
                sessionReason: reason);
            if (!TryAppend(in clearDraft, out _))
            {
                return false;
            }

            lastCompletedSummary = new ReplaySessionSummary(
                previousSessionId,
                eventStore.Count,
                CountActiveProjectileTracks(),
                CountActiveDeformationTracks(),
                eventStore.CalculateEventHash(),
                reason);
            hasLastCompletedSummary = true;

            ResetReusableStorage();
            sessionId = previousSessionId + 1u;
            sessionSeed = BuildDeterministicSeed(
                sessionSeed,
                sessionId,
                tickIndex,
                ReplayEventKind.SessionChanged);
            label = sessionLabel ?? string.Empty;
            nextObservedSourceSequence = 0UL;
            isActive = true;
            eventStore.SetSimulationMode(SimulationMode.LiveRecording);
            SimulationTimestamp changedTimestamp = CreateObservedTimestamp(
                timeSeconds,
                tickIndex,
                sessionSeed);
            var changedDraft = new ReplayEventDraft(
                ReplayEventKind.SessionChanged,
                in changedTimestamp,
                changedTimestamp.DeterministicSeed,
                sessionReason: reason,
                relatedSessionId: previousSessionId);
            return TryAppend(in changedDraft, out _);
        }

        internal bool End(
            ReplaySessionChangeReason reason,
            double timeSeconds,
            long tickIndex)
        {
            if (!CanMutateSession ||
                reason == ReplaySessionChangeReason.InitialStart ||
                !IsValidTimelinePoint(timeSeconds, tickIndex))
            {
                return false;
            }

            SimulationTimestamp timestamp = CreateObservedTimestamp(
                timeSeconds,
                tickIndex,
                BuildDeterministicSeed(
                    sessionSeed,
                    sessionId,
                    tickIndex,
                    ReplayEventKind.SessionCleared));
            var draft = new ReplayEventDraft(
                ReplayEventKind.SessionCleared,
                in timestamp,
                timestamp.DeterministicSeed,
                sessionReason: reason);
            if (!TryAppend(in draft, out _))
            {
                return false;
            }

            lastCompletedSummary = new ReplaySessionSummary(
                sessionId,
                eventStore.Count,
                CountActiveProjectileTracks(),
                CountActiveDeformationTracks(),
                eventStore.CalculateEventHash(),
                reason);
            hasLastCompletedSummary = true;
            isActive = false;
            return true;
        }

        internal bool TryAppend(
            in ReplayEventDraft draft,
            out ReplayEventRecord record)
        {
            if (!CanMutateSession)
            {
                record = default;
                return false;
            }

            return eventStore.TryAppend(in draft, out record) ==
                   ReplayStoreWriteResult.Appended;
        }

        internal SimulationTimestamp CreateObservedTimestamp(
            double timeSeconds,
            long tickIndex,
            uint deterministicSeed)
        {
            if (!CanMutateSession ||
                !IsValidTimelinePoint(timeSeconds, tickIndex) ||
                deterministicSeed == 0u ||
                nextObservedSourceSequence ==
                (ulong.MaxValue ^ ObservedSequenceDomain))
            {
                return default;
            }

            nextObservedSourceSequence++;
            ulong sourceSequence =
                ObservedSequenceDomain | nextObservedSourceSequence;
            return new SimulationTimestamp(
                timeSeconds,
                tickIndex,
                sourceSequence,
                deterministicSeed);
        }

        internal bool TryRegisterProjectile(
            in ProjectileSample sample,
            out uint runtimeProjectileId,
            out bool wasRegistered)
        {
            if (!CanMutateSession)
            {
                runtimeProjectileId = 0u;
                wasRegistered = false;
                return false;
            }

            ProjectileHandle handle = sample.Handle;
            ProjectileReplayIdentity replayIdentity =
                sample.ReplayIdentity;
            return runtimeIds.TryGetOrRegisterProjectile(
                in handle,
                in replayIdentity,
                out runtimeProjectileId,
                out wasRegistered);
        }

        internal bool TryResolveProjectileSource(
            uint activationSourceId,
            out uint runtimeProjectileId)
        {
            return runtimeIds.TryResolveProjectileBySourceId(
                activationSourceId,
                out runtimeProjectileId);
        }

        internal bool TryBeginProjectileTrack(
            uint runtimeProjectileId,
            uint stableSourceId,
            double spawnTimeSeconds,
            long spawnTickIndex,
            out ProjectileTrack track)
        {
            return TryBeginProjectileTrack(
                runtimeProjectileId,
                stableSourceId,
                ProjectileArchetype.PistolBullet,
                spawnTimeSeconds,
                spawnTickIndex,
                out track);
        }

        internal bool TryBeginProjectileTrack(
            uint runtimeProjectileId,
            uint stableSourceId,
            ProjectileArchetype archetype,
            double spawnTimeSeconds,
            long spawnTickIndex,
            out ProjectileTrack track)
        {
            if (!CanMutateSession)
            {
                track = null;
                return false;
            }

            track = FindProjectileTrack(runtimeProjectileId);
            if (track != null)
            {
                return true;
            }

            track = AcquireProjectileTrack(spawnTimeSeconds);
            return track != null &&
                   track.TryBegin(
                       runtimeProjectileId,
                       stableSourceId,
                       archetype,
                       spawnTimeSeconds,
                       spawnTickIndex);
        }

        internal bool TryAppendProjectileSample(
            uint runtimeProjectileId,
            double timeSeconds,
            long tickIndex,
            UnityEngine.Vector3 positionMeters,
            UnityEngine.Quaternion rotation,
            UnityEngine.Vector3 velocityMetersPerSecond,
            bool isActive)
        {
            if (!CanMutateSession)
            {
                return false;
            }

            ProjectileTrack track =
                FindProjectileTrack(runtimeProjectileId);
            return track != null &&
                   track.TryAddSample(
                       timeSeconds,
                       tickIndex,
                       positionMeters,
                       rotation,
                       velocityMetersPerSecond,
                       isActive);
        }

        internal bool TryEndProjectileTrack(
            uint runtimeProjectileId,
            double despawnTimeSeconds,
            long despawnTickIndex)
        {
            if (!CanMutateSession)
            {
                return false;
            }

            ProjectileTrack track =
                FindProjectileTrack(runtimeProjectileId);
            return track != null &&
                   track.TryEnd(despawnTimeSeconds, despawnTickIndex);
        }

        public bool TryGetProjectileTrack(
            uint runtimeProjectileId,
            out ProjectileTrack track)
        {
            track = FindProjectileTrack(runtimeProjectileId);
            return track != null;
        }

        public bool TryGetProjectileTrackAt(
            int activeTrackIndex,
            out ProjectileTrack track)
        {
            if (activeTrackIndex < 0)
            {
                track = null;
                return false;
            }

            int activeIndex = 0;
            for (int objectIndex = 0;
                 objectIndex < projectileTrackObjectCount;
                 objectIndex++)
            {
                ProjectileTrack candidate =
                    projectileTracks[objectIndex];
                if (candidate == null || !candidate.HasIdentity)
                {
                    continue;
                }

                if (activeIndex++ == activeTrackIndex)
                {
                    track = candidate;
                    return true;
                }
            }

            track = null;
            return false;
        }

        internal bool TryAppendDeformationPatch(
            in ImpactEffectEvent impactEffect,
            uint stableSourceId,
            long geometryGeneration,
            ulong replaySequenceId)
        {
            return TryAppendDeformationPatch(
                in impactEffect,
                0u,
                stableSourceId,
                geometryGeneration,
                replaySequenceId);
        }

        internal bool TryAppendDeformationPatch(
            in ImpactEffectEvent impactEffect,
            uint stableProjectileId,
            uint stableSourceId,
            long geometryGeneration,
            ulong replaySequenceId)
        {
            if (!CanMutateSession)
            {
                return false;
            }

            if (!DeformationPatchRecord.TryCreate(
                    in impactEffect,
                    replaySequenceId,
                    stableProjectileId,
                    stableSourceId,
                    geometryGeneration,
                    out DeformationPatchRecord patch))
            {
                return false;
            }

            DeformationTrack track =
                FindOrAcquireDeformationTrack(impactEffect.TargetId);
            return track != null &&
                   track.TryAppend(in patch);
        }

        internal bool TryGetDeformationTrack(
            uint stableTargetId,
            out DeformationTrack track)
        {
            track = FindDeformationTrack(stableTargetId);
            return track != null;
        }

        public ulong CalculateEventHash()
        {
            return eventStore.CalculateEventHash();
        }

        public string ExportDebugJson()
        {
            return eventStore.ExportDebugJson(
                sessionId,
                sessionSeed,
                label);
        }

        internal void SetSimulationMode(SimulationMode mode)
        {
            eventStore.SetSimulationMode(mode);
        }

        internal void StopWithoutBoundary(
            ReplaySessionChangeReason reason)
        {
            // Lifecycle teardown must deactivate even when the timeline is being read in
            // Playback/Scrubbing. It deliberately does not alter event, ID or track storage.
            if (!isActive)
            {
                return;
            }

            lastCompletedSummary = new ReplaySessionSummary(
                sessionId,
                eventStore.Count,
                CountActiveProjectileTracks(),
                CountActiveDeformationTracks(),
                eventStore.CalculateEventHash(),
                reason);
            hasLastCompletedSummary = true;
            isActive = false;
        }

        internal static uint BuildDeterministicSeed(
            uint rootSeed,
            uint stableId,
            long tickIndex,
            ReplayEventKind kind)
        {
            uint seed = rootSeed != 0u ? rootSeed : 1u;
            seed = Mix(seed, stableId);
            seed = Mix(seed, unchecked((uint)tickIndex));
            seed = Mix(seed, unchecked((uint)(tickIndex >> 32)));
            seed = Mix(seed, unchecked((uint)kind));
            return seed != 0u ? seed : 1u;
        }

        private void ResetReusableStorage()
        {
            eventStore.Clear();
            runtimeIds.ResetForNewSession();
            rejectedProjectileTrackAcquireCount = 0L;
            for (int index = 0;
                 index < projectileTrackObjectCount;
                 index++)
            {
                projectileTracks[index]?.Clear();
            }

            for (int index = 0;
                 index < deformationTrackObjectCount;
                 index++)
            {
                deformationTracks[index]?.ResetForReuse();
                deformationTrackTargetIds[index] = 0u;
            }
        }

        private ProjectileTrack AcquireProjectileTrack(
            double newestTimeSeconds)
        {
            for (int index = 0;
                 index < projectileTrackObjectCount;
                 index++)
            {
                ProjectileTrack candidate = projectileTracks[index];
                if (candidate != null && !candidate.HasIdentity)
                {
                    return candidate;
                }
            }

            if (projectileTrackObjectCount < maximumProjectileTracks)
            {
                EnsureProjectileTrackReferenceCapacity(
                    projectileTrackObjectCount + 1);
                var created = ProjectileTrack.Create(
                    historySeconds,
                    maximumSamplesPerProjectileTrack,
                    InitialSamplesPerProjectileTrack);
                projectileTracks[projectileTrackObjectCount++] = created;
                return created;
            }

            double cutoff = newestTimeSeconds - historySeconds;
            int oldestCompletedIndex = -1;
            double oldestDespawn = double.PositiveInfinity;
            for (int index = 0;
                 index < projectileTrackObjectCount;
                 index++)
            {
                ProjectileTrack candidate = projectileTracks[index];
                if (candidate == null ||
                    !candidate.HasDespawn ||
                    candidate.DespawnTimeSeconds >= oldestDespawn)
                {
                    continue;
                }

                oldestCompletedIndex = index;
                oldestDespawn = candidate.DespawnTimeSeconds;
            }

            if (oldestCompletedIndex < 0 ||
                oldestDespawn >= cutoff)
            {
                if (rejectedProjectileTrackAcquireCount < long.MaxValue)
                {
                    rejectedProjectileTrackAcquireCount++;
                }

                return null;
            }

            ProjectileTrack recycled =
                projectileTracks[oldestCompletedIndex];
            recycled.Clear();
            return recycled;
        }

        private DeformationTrack FindOrAcquireDeformationTrack(
            uint stableTargetId)
        {
            if (stableTargetId == 0u)
            {
                return null;
            }

            DeformationTrack existing =
                FindDeformationTrack(stableTargetId);
            if (existing != null)
            {
                return existing;
            }

            for (int index = 0;
                 index < deformationTrackObjectCount;
                 index++)
            {
                if (deformationTrackTargetIds[index] == 0u &&
                    deformationTracks[index] != null)
                {
                    deformationTrackTargetIds[index] = stableTargetId;
                    return deformationTracks[index];
                }
            }

            if (deformationTrackObjectCount >= maximumDeformationTracks)
            {
                return null;
            }

            EnsureDeformationTrackReferenceCapacity(
                deformationTrackObjectCount + 1);
            var created = new DeformationTrack(
                historySeconds,
                maximumPatchesPerDeformationTrack,
                InitialPatchesPerDeformationTrack);
            deformationTracks[deformationTrackObjectCount] = created;
            deformationTrackTargetIds[deformationTrackObjectCount] =
                stableTargetId;
            deformationTrackObjectCount++;
            return created;
        }

        private ProjectileTrack FindProjectileTrack(
            uint runtimeProjectileId)
        {
            if (runtimeProjectileId == 0u)
            {
                return null;
            }

            for (int index = 0;
                 index < projectileTrackObjectCount;
                 index++)
            {
                ProjectileTrack candidate = projectileTracks[index];
                if (candidate != null &&
                    candidate.RuntimeProjectileId ==
                    runtimeProjectileId)
                {
                    return candidate;
                }
            }

            return null;
        }

        private DeformationTrack FindDeformationTrack(
            uint stableTargetId)
        {
            for (int index = 0;
                 index < deformationTrackObjectCount;
                 index++)
            {
                if (deformationTrackTargetIds[index] == stableTargetId)
                {
                    return deformationTracks[index];
                }
            }

            return null;
        }

        private void PrewarmProjectileTracks(int count)
        {
            for (int index = 0; index < count; index++)
            {
                projectileTracks[projectileTrackObjectCount++] =
                    ProjectileTrack.Create(
                        historySeconds,
                        maximumSamplesPerProjectileTrack,
                        InitialSamplesPerProjectileTrack);
            }
        }

        private void PrewarmDeformationTracks(int count)
        {
            for (int index = 0; index < count; index++)
            {
                deformationTracks[deformationTrackObjectCount++] =
                    new DeformationTrack(
                        historySeconds,
                        maximumPatchesPerDeformationTrack,
                        InitialPatchesPerDeformationTrack);
            }
        }

        private void EnsureProjectileTrackReferenceCapacity(int required)
        {
            if (required <= projectileTracks.Length)
            {
                return;
            }

            int capacity = Math.Min(
                maximumProjectileTracks,
                Math.Max(required, projectileTracks.Length * 2));
            Array.Resize(ref projectileTracks, capacity);
        }

        private void EnsureDeformationTrackReferenceCapacity(int required)
        {
            if (required <= deformationTracks.Length)
            {
                return;
            }

            int capacity = Math.Min(
                maximumDeformationTracks,
                Math.Max(required, deformationTracks.Length * 2));
            Array.Resize(ref deformationTracks, capacity);
            Array.Resize(ref deformationTrackTargetIds, capacity);
        }

        private int CountActiveProjectileTracks()
        {
            int count = 0;
            for (int index = 0;
                 index < projectileTrackObjectCount;
                 index++)
            {
                if (projectileTracks[index] != null &&
                    projectileTracks[index].HasIdentity)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountActiveDeformationTracks()
        {
            int count = 0;
            for (int index = 0;
                 index < deformationTrackObjectCount;
                 index++)
            {
                if (deformationTracks[index] != null &&
                    deformationTracks[index].Count > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static uint Mix(uint seed, uint value)
        {
            uint hash = seed ^ value;
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            hash ^= hash >> 16;
            return hash;
        }

        private static bool IsValidTimelinePoint(
            double timeSeconds,
            long tickIndex)
        {
            return IsFinite(timeSeconds) &&
                   timeSeconds >= 0d &&
                   tickIndex >= 0L;
        }

        private bool CanMutateSession =>
            isActive &&
            eventStore.SimulationMode != SimulationMode.Playback &&
            eventStore.SimulationMode != SimulationMode.Scrubbing;

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

    }
}
