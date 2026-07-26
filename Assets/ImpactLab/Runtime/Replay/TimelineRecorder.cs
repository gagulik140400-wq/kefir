using System;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Replay
{
    public readonly struct TimelineRecorderDiagnostics
    {
        internal TimelineRecorderDiagnostics(
            int weaponSourceCount,
            long recordedEventCount,
            long droppedPendingEventCount,
            long rejectedRecordCount,
            long rejectedSessionClearCount,
            int pendingEventCount)
        {
            WeaponSourceCount = weaponSourceCount;
            RecordedEventCount = recordedEventCount;
            DroppedPendingEventCount = droppedPendingEventCount;
            RejectedRecordCount = rejectedRecordCount;
            RejectedSessionClearCount = rejectedSessionClearCount;
            PendingEventCount = pendingEventCount;
        }

        public int WeaponSourceCount { get; }
        public long RecordedEventCount { get; }
        public long DroppedPendingEventCount { get; }
        public long RejectedRecordCount { get; }
        public long RejectedSessionClearCount { get; }
        public int PendingEventCount { get; }
    }

    /// <summary>
    /// Bootstrap-owned observer. It commits producer callbacks and projectile snapshots in the
    /// canonical Recorder phase without changing projectile integration, deformation or PhysX.
    /// </summary>
    public sealed class TimelineRecorder : ISimulationTickable, IDisposable
    {
        public const int MinimumTotalMemoryBudgetMiB =
            ReplaySession.MinimumMemoryBudgetMiB +
            DeformationGeometryTimeline.MinimumMemoryBudgetMiB;

        private const int InitialWeaponSourceCapacity = 2;
        private const int MaximumWeaponSourceCount = 32;
        private const int PendingWeaponCapacity = 128;
        private const int PendingImpactCapacity = 512;
        private const int PendingDeformationCapacity = 512;
        private const int PendingExplosionCapacity = 64;
        private const int PendingRestoreCapacity = 256;

        private readonly ISimulationClock clock;
        private readonly ProjectilePool projectilePool;
        private readonly ExplosionService explosionService;
        private readonly TargetService targetService;
        private readonly ReplaySession session;
        private readonly DeformationGeometryTimeline geometryTimeline;
        private readonly long totalMemoryBudgetBytes;
        private readonly ProjectileSample[] sampleBuffer;
        private readonly ProjectileObservation[] observations;
        private readonly ProjectileSample[] pendingDespawns;
        private readonly uint[] pendingDespawnRuntimeIds;
        private readonly FireRequest[] pendingWeaponFires;
        private readonly FireRequest[] boundaryWeaponFires;
        private readonly ProjectileImpactEvent[] pendingImpacts;
        private readonly ImpactEffectEvent[] pendingDeformations;
        private readonly ExplosionEvent[] pendingExplosions;
        private readonly RestoreEvent[] pendingRestores;
        private WeaponController[] weaponSources;
        private int weaponSourceCount;
        private int pendingWeaponCount;
        private int pendingImpactCount;
        private int pendingDeformationCount;
        private int pendingExplosionCount;
        private int pendingRestoreCount;
        private int pendingDespawnCount;
        private int boundaryWeaponFireCount;
        private long recordedEventCount;
        private long droppedPendingEventCount;
        private long rejectedRecordCount;
        private long rejectedSessionClearCount;
        private double previousBoundaryTimeSeconds;
        private long previousBoundaryTickIndex;
        private bool initialized;
        private bool disposed;

        public TimelineRecorder(
            ISimulationClock simulationClock,
            ProjectilePool projectilePool,
            ExplosionService explosionService,
            TargetService targetService,
            uint deterministicSeed,
            double historySeconds = ReplaySession.DefaultHistorySeconds,
            int memoryBudgetMiB = ReplaySession.DefaultMemoryBudgetMiB)
        {
            clock = simulationClock ??
                    throw new ArgumentNullException(nameof(simulationClock));
            this.projectilePool = projectilePool ??
                                  throw new ArgumentNullException(
                                      nameof(projectilePool));
            this.explosionService = explosionService ??
                                    throw new ArgumentNullException(
                                        nameof(explosionService));
            this.targetService = targetService ??
                                 throw new ArgumentNullException(
                                     nameof(targetService));
            if (clock.IsDisposed)
            {
                throw new ObjectDisposedException(nameof(simulationClock));
            }

            if (deterministicSeed == 0u)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deterministicSeed));
            }

            if (memoryBudgetMiB <
                MinimumTotalMemoryBudgetMiB ||
                memoryBudgetMiB >
                ReplaySession.MaximumMemoryBudgetMiB)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(memoryBudgetMiB));
            }

            int geometryBudgetMiB = Mathf.Clamp(
                memoryBudgetMiB / 4,
                DeformationGeometryTimeline.MinimumMemoryBudgetMiB,
                Mathf.Min(
                    DeformationGeometryTimeline.MaximumMemoryBudgetMiB,
                    memoryBudgetMiB -
                    ReplaySession.MinimumMemoryBudgetMiB));
            int sessionBudgetMiB =
                memoryBudgetMiB - geometryBudgetMiB;
            totalMemoryBudgetBytes =
                (long)memoryBudgetMiB * 1024L * 1024L;
            int projectileCapacity = projectilePool.PrewarmedCount;
            int prewarmedTrackCount = Mathf.Clamp(
                projectileCapacity,
                0,
                ReplaySession.DefaultMaximumProjectileTracks);
            session = new ReplaySession(
                clock.FixedTickSeconds,
                historySeconds,
                sessionBudgetMiB,
                ReplaySession.DefaultMaximumEventCount,
                ReplaySession.DefaultMaximumProjectileTracks,
                ReplaySession.DefaultMaximumDeformationTracks,
                prewarmedTrackCount,
                ReplaySession.DefaultInitialDeformationTrackCapacity);
            geometryTimeline = new DeformationGeometryTimeline(
                historySeconds,
                geometryBudgetMiB);
            sampleBuffer = projectileCapacity > 0
                ? new ProjectileSample[projectileCapacity]
                : Array.Empty<ProjectileSample>();
            observations = projectileCapacity > 0
                ? new ProjectileObservation[projectileCapacity]
                : Array.Empty<ProjectileObservation>();
            pendingDespawns = projectileCapacity > 0
                ? new ProjectileSample[projectileCapacity]
                : Array.Empty<ProjectileSample>();
            pendingDespawnRuntimeIds = projectileCapacity > 0
                ? new uint[projectileCapacity]
                : Array.Empty<uint>();
            pendingWeaponFires = new FireRequest[PendingWeaponCapacity];
            boundaryWeaponFires = new FireRequest[PendingWeaponCapacity];
            pendingImpacts =
                new ProjectileImpactEvent[PendingImpactCapacity];
            pendingDeformations =
                new ImpactEffectEvent[PendingDeformationCapacity];
            pendingExplosions =
                new ExplosionEvent[PendingExplosionCapacity];
            pendingRestores = new RestoreEvent[PendingRestoreCapacity];
            weaponSources =
                new WeaponController[InitialWeaponSourceCapacity];
            for (int index = 0; index < observations.Length; index++)
            {
                observations[index].LastSampleTick = -1L;
            }

            previousBoundaryTimeSeconds = clock.SimulationTimeSeconds;
            previousBoundaryTickIndex = clock.TickIndex;
            if (!session.BeginInitial(
                    1u,
                    deterministicSeed,
                    clock.SimulationTimeSeconds,
                    clock.TickIndex) ||
                !geometryTimeline.BeginSession(
                    session.SessionId,
                    clock.SimulationTimeSeconds) ||
                !clock.Register(this))
            {
                throw new InvalidOperationException(
                    "TimelineRecorder could not begin or register its recorder phase.");
            }

            projectilePool.ImpactDispatched += OnProjectileImpact;
            explosionService.ExplosionOccurred += OnExplosion;
            targetService.DeformationPatchRecorded += OnDeformationPatch;
            targetService.GeometryPatchRecorded +=
                OnGeometryPatchRecorded;
            targetService.RestoreEventRecorded += OnRestore;
            clock.ModeChanged += OnSimulationModeChanged;
            initialized = true;
        }

        public SimulationTickPhase TickPhase =>
            SimulationTickPhase.Recorder;

        public int TickOrder => 0;

        public bool IsInitialized =>
            initialized &&
            !disposed &&
            !clock.IsDisposed;

        public ReplaySession Session => session;

        public DeformationGeometryTimeline GeometryTimeline =>
            geometryTimeline;

        public long TotalMemoryBudgetBytes =>
            totalMemoryBudgetBytes;

        public long EstimatedReplayBytes =>
            session.MemoryCounters.EstimatedAllocatedBytes +
            geometryTimeline.EstimatedPayloadBytes;

        public bool IsWithinMemoryBudget =>
            session.MemoryCounters.IsWithinBudget &&
            geometryTimeline.MemoryCounters.IsWithinBudget &&
            EstimatedReplayBytes <= totalMemoryBudgetBytes;

        public TimelineRecorderDiagnostics Diagnostics =>
            new TimelineRecorderDiagnostics(
                weaponSourceCount,
                recordedEventCount,
                droppedPendingEventCount,
                rejectedRecordCount,
                rejectedSessionClearCount,
                pendingWeaponCount +
                pendingImpactCount +
                pendingDeformationCount +
                pendingExplosionCount +
                pendingRestoreCount);

        public bool RegisterWeaponSource(WeaponController source)
        {
            if (!IsInitialized || source == null)
            {
                return false;
            }

            for (int index = 0; index < weaponSourceCount; index++)
            {
                if (ReferenceEquals(weaponSources[index], source))
                {
                    return true;
                }
            }

            if (weaponSourceCount >= MaximumWeaponSourceCount)
            {
                return false;
            }

            if (weaponSourceCount >= weaponSources.Length)
            {
                int nextCapacity = Mathf.Min(
                    MaximumWeaponSourceCount,
                    weaponSources.Length * 2);
                Array.Resize(ref weaponSources, nextCapacity);
            }

            weaponSources[weaponSourceCount++] = source;
            source.FireCompleted += OnWeaponFireCompleted;
            return true;
        }

        public bool UnregisterWeaponSource(WeaponController source)
        {
            if (source == null)
            {
                return false;
            }

            for (int index = 0; index < weaponSourceCount; index++)
            {
                if (!ReferenceEquals(weaponSources[index], source))
                {
                    continue;
                }

                source.FireCompleted -= OnWeaponFireCompleted;
                int moveCount = weaponSourceCount - index - 1;
                if (moveCount > 0)
                {
                    Array.Copy(
                        weaponSources,
                        index + 1,
                        weaponSources,
                        index,
                        moveCount);
                }

                weaponSources[--weaponSourceCount] = null;
                return true;
            }

            return false;
        }

        public void Tick(in SimulationTickContext context)
        {
            if (!IsInitialized ||
                context.Mode != SimulationMode.LiveRecording)
            {
                return;
            }

            CommitBoundary(
                context.SimulationTimeSeconds,
                context.TickIndex,
                captureProjectiles: true);
        }

        public bool ClearAndBeginNewSession(
            ReplaySessionChangeReason reason =
                ReplaySessionChangeReason.ExplicitClear,
            string sessionLabel = "Live recording")
        {
            if (!IsInitialized ||
                (clock.Mode != SimulationMode.LiveRecording &&
                 clock.Mode != SimulationMode.Paused) ||
                !IsSessionReplacementReason(reason))
            {
                return false;
            }

            // A terminal RestoreEvent retains the timestamp of its accepted command. Clearing its
            // session while the restore is still active would allow that delayed callback to enter
            // the new store before SessionChanged (or be rejected as older than retained history).
            // The recorder observes the lifecycle only; it must not cancel or advance deformation.
            if (targetService.HasActiveRestore)
            {
                if (rejectedSessionClearCount < long.MaxValue)
                {
                    rejectedSessionClearCount++;
                }

                return false;
            }

            CommitBoundary(
                clock.SimulationTimeSeconds,
                clock.TickIndex,
                captureProjectiles:
                    clock.Mode == SimulationMode.LiveRecording);
            if (!session.ClearAndBeginNew(
                    reason,
                    clock.SimulationTimeSeconds,
                    clock.TickIndex,
                    sessionLabel))
            {
                return false;
            }

            if (!geometryTimeline.BeginSession(
                    session.SessionId,
                    clock.SimulationTimeSeconds))
            {
                throw new InvalidOperationException(
                    "Geometry timeline rejected a valid replay session boundary.");
            }

            session.SetSimulationMode(clock.Mode);
            ClearObservations();
            SeedInactiveProjectileObservations();
            ClearPending();
            previousBoundaryTimeSeconds = clock.SimulationTimeSeconds;
            previousBoundaryTickIndex = clock.TickIndex;
            return true;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            if (initialized &&
                !clock.IsDisposed &&
                (clock.Mode == SimulationMode.LiveRecording ||
                 clock.Mode == SimulationMode.Paused))
            {
                CommitBoundary(
                    clock.SimulationTimeSeconds,
                    clock.TickIndex,
                    captureProjectiles:
                        clock.Mode == SimulationMode.LiveRecording);
                session.End(
                    ReplaySessionChangeReason.BootstrapShutdown,
                    clock.SimulationTimeSeconds,
                    clock.TickIndex);
            }
            else if (session.IsActive)
            {
                // Playback/Scrubbing shutdown must not synthesize a recordable live event.
                session.StopWithoutBoundary(
                    ReplaySessionChangeReason.BootstrapShutdown);
            }

            for (int index = 0; index < weaponSourceCount; index++)
            {
                WeaponController source = weaponSources[index];
                if (source != null)
                {
                    source.FireCompleted -= OnWeaponFireCompleted;
                }

                weaponSources[index] = null;
            }

            weaponSourceCount = 0;
            projectilePool.ImpactDispatched -= OnProjectileImpact;
            explosionService.ExplosionOccurred -= OnExplosion;
            targetService.DeformationPatchRecorded -= OnDeformationPatch;
            targetService.GeometryPatchRecorded -=
                OnGeometryPatchRecorded;
            targetService.RestoreEventRecorded -= OnRestore;
            if (!clock.IsDisposed)
            {
                clock.ModeChanged -= OnSimulationModeChanged;
                clock.Unregister(this);
            }

            ClearPending();
            initialized = false;
            disposed = true;
        }

        private void CommitBoundary(
            double timeSeconds,
            long tickIndex,
            bool captureProjectiles)
        {
            RecordPendingWeaponFires();
            if (captureProjectiles)
            {
                CaptureProjectileSamples(timeSeconds, tickIndex);
            }

            ClearBoundaryWeaponFires();
            RecordPendingImpacts();
            RecordPendingDeformations();
            RecordPendingExplosions();
            RecordPendingRestores();
            RecordPendingDespawns(timeSeconds, tickIndex);
            previousBoundaryTimeSeconds = timeSeconds;
            previousBoundaryTickIndex = tickIndex;
        }

        private void CaptureProjectileSamples(
            double timeSeconds,
            long tickIndex)
        {
            if (sampleBuffer.Length == 0)
            {
                return;
            }

            int sampleCount =
                projectilePool.CopyLatestSamples(sampleBuffer);
            pendingDespawnCount = 0;
            for (int slotIndex = 0;
                 slotIndex < sampleCount;
                 slotIndex++)
            {
                ProjectileSample sample = sampleBuffer[slotIndex];
                if (!sample.Handle.IsValid)
                {
                    continue;
                }

                ref ProjectileObservation observation =
                    ref observations[slotIndex];
                bool newActivation =
                    !observation.HasActivation ||
                    observation.ActivationId !=
                    sample.Handle.ActivationId ||
                    observation.ActivationSequence !=
                    sample.Handle.ActivationSequence;
                if (newActivation)
                {
                    if (!BeginObservedProjectile(
                            in sample,
                            timeSeconds,
                            tickIndex,
                            out uint runtimeProjectileId))
                    {
                        rejectedRecordCount++;
                        continue;
                    }

                    observation = new ProjectileObservation(
                        sample.Handle.ActivationId,
                        sample.Handle.ActivationSequence,
                        runtimeProjectileId);
                }

                if (sample.SimulationTickIndex !=
                    observation.LastSampleTick)
                {
                    RecordProjectileSample(
                        in sample,
                        observation.RuntimeProjectileId,
                        timeSeconds,
                        tickIndex);
                    observation.LastSampleTick =
                        sample.SimulationTickIndex;
                }

                if (!sample.IsActive &&
                    !observation.DespawnRecorded &&
                    pendingDespawnCount < pendingDespawns.Length)
                {
                    pendingDespawns[pendingDespawnCount] = sample;
                    pendingDespawnRuntimeIds[pendingDespawnCount] =
                        observation.RuntimeProjectileId;
                    pendingDespawnCount++;
                    observation.DespawnRecorded = true;
                }
            }
        }

        private bool BeginObservedProjectile(
            in ProjectileSample sample,
            double boundaryTimeSeconds,
            long boundaryTickIndex,
            out uint runtimeProjectileId)
        {
            if (!session.TryRegisterProjectile(
                    in sample,
                    out runtimeProjectileId,
                    out _))
            {
                return false;
            }

            ResolveSpawnBoundary(
                in sample,
                boundaryTimeSeconds,
                boundaryTickIndex,
                out double spawnTimeSeconds,
                out long spawnTickIndex);
            uint sourceId = runtimeProjectileId;
            if (!session.TryBeginProjectileTrack(
                    runtimeProjectileId,
                    sourceId,
                    sample.Archetype,
                    spawnTimeSeconds,
                    spawnTickIndex,
                    out _))
            {
                return false;
            }

            uint seed = sample.ReplayIdentity.IsValid
                ? sample.ReplayIdentity.PelletSeed
                : ReplaySession.BuildDeterministicSeed(
                    session.SessionSeed,
                    runtimeProjectileId,
                    spawnTickIndex,
                    ReplayEventKind.ProjectileSpawn);
            SimulationTimestamp timestamp =
                session.CreateObservedTimestamp(
                    spawnTimeSeconds,
                    spawnTickIndex,
                    seed);
            var draft = new ReplayEventDraft(
                ReplayEventKind.ProjectileSpawn,
                in timestamp,
                seed,
                stableProjectileId: runtimeProjectileId,
                stableSourceId: sourceId,
                weaponId: sample.ReplayIdentity.WeaponId,
                shotSequence: sample.ReplayIdentity.ShotSequence,
                pelletIndex: sample.ReplayIdentity.IsValid
                    ? sample.ReplayIdentity.PelletIndex
                    : 0,
                projectileArchetype: sample.Archetype,
                positionMeters: sample.Previous.PositionMeters,
                rotation: sample.VisualRotation,
                velocityMetersPerSecond:
                    sample.Previous.VelocityMetersPerSecond,
                active: true);
            return TryAppend(in draft, out _);
        }

        private void RecordProjectileSample(
            in ProjectileSample sample,
            uint runtimeProjectileId,
            double boundaryTimeSeconds,
            long boundaryTickIndex)
        {
            long sampleTickIndex = Math.Max(
                0L,
                sample.SimulationTickIndex);
            double sampleTimeSeconds =
                sampleTickIndex == boundaryTickIndex
                    ? boundaryTimeSeconds
                    : sampleTickIndex * clock.FixedTickSeconds;
            uint seed = ReplaySession.BuildDeterministicSeed(
                session.SessionSeed,
                runtimeProjectileId,
                sampleTickIndex,
                ReplayEventKind.ProjectileSample);
            SimulationTimestamp timestamp =
                session.CreateObservedTimestamp(
                    sampleTimeSeconds,
                    sampleTickIndex,
                    seed);
            var draft = new ReplayEventDraft(
                ReplayEventKind.ProjectileSample,
                in timestamp,
                seed,
                stableProjectileId: runtimeProjectileId,
                stableSourceId: runtimeProjectileId,
                weaponId: sample.ReplayIdentity.WeaponId,
                shotSequence: sample.ReplayIdentity.ShotSequence,
                pelletIndex: sample.ReplayIdentity.IsValid
                    ? sample.ReplayIdentity.PelletIndex
                    : 0,
                projectileArchetype: sample.Archetype,
                positionMeters: sample.Current.PositionMeters,
                rotation: sample.VisualRotation,
                velocityMetersPerSecond:
                    sample.Current.VelocityMetersPerSecond,
                active: sample.IsActive,
                despawnReason: sample.DespawnReason);
            if (TryAppend(in draft, out _))
            {
                session.TryAppendProjectileSample(
                    runtimeProjectileId,
                    sampleTimeSeconds,
                    sampleTickIndex,
                    sample.Current.PositionMeters,
                    sample.VisualRotation,
                    sample.Current.VelocityMetersPerSecond,
                    sample.IsActive);
            }
        }

        private void RecordPendingWeaponFires()
        {
            int count = pendingWeaponCount;
            pendingWeaponCount = 0;
            boundaryWeaponFireCount = 0;
            for (int index = 0; index < count; index++)
            {
                FireRequest request = pendingWeaponFires[index];
                pendingWeaponFires[index] = default;
                if (!request.IsValid)
                {
                    rejectedRecordCount++;
                    continue;
                }

                session.RuntimeIds.TryRegisterWeaponId(
                    request.WeaponId,
                    out _);
                SimulationTimestamp timestamp = request.Timestamp;
                var draft = new ReplayEventDraft(
                    ReplayEventKind.WeaponFired,
                    in timestamp,
                    request.SpreadSeed,
                    stableSourceId: request.WeaponId,
                    weaponId: request.WeaponId,
                    shotSequence: request.ShotSequence,
                    projectileArchetype: request.Archetype,
                    positionMeters: request.MuzzlePositionMeters,
                    velocityMetersPerSecond:
                        request.BaseDirection *
                        request.MuzzleVelocityMetersPerSecond,
                    surfaceNormalOrDirection:
                        request.BaseDirection,
                    radiusMeters:
                        request.RequestedImpactRadiusMeters,
                    magnitude: request.ProjectileMassKilograms,
                    count: request.PelletCount,
                    secondaryCount: request.SlotIndex);
                if (TryAppend(in draft, out _) &&
                    boundaryWeaponFireCount < boundaryWeaponFires.Length)
                {
                    boundaryWeaponFires[boundaryWeaponFireCount++] =
                        request;
                }
            }
        }

        private void RecordPendingImpacts()
        {
            int count = pendingImpactCount;
            pendingImpactCount = 0;
            for (int index = 0; index < count; index++)
            {
                ProjectileImpactEvent impactEvent =
                    pendingImpacts[index];
                pendingImpacts[index] = default;
                ProjectileHandle impactHandle = impactEvent.Handle;
                if (!impactEvent.Handle.IsValid ||
                    !impactEvent.Impact.IsValid ||
                    !session.RuntimeIds.TryResolveProjectile(
                        in impactHandle,
                        out uint runtimeProjectileId))
                {
                    rejectedRecordCount++;
                    continue;
                }

                ImpactData impact = impactEvent.Impact;
                SimulationTimestamp impactTimestamp =
                    impact.Timestamp;
                if (impactEvent.TargetId != 0u)
                {
                    session.RuntimeIds.TryRegisterTargetId(
                        impactEvent.TargetId,
                        out _);
                }

                var draft = new ReplayEventDraft(
                    ReplayEventKind.ProjectileImpact,
                    in impactTimestamp,
                    impact.DeterministicSeed,
                    stableTargetId: impactEvent.TargetId,
                    stableProjectileId: runtimeProjectileId,
                    stableSourceId: runtimeProjectileId,
                    weaponId: impactEvent.ReplayIdentity.WeaponId,
                    shotSequence:
                        impactEvent.ReplayIdentity.ShotSequence,
                    pelletIndex:
                        impactEvent.ReplayIdentity.IsValid
                            ? impactEvent.ReplayIdentity.PelletIndex
                            : 0,
                    positionMeters: impact.WorldPointMeters,
                    velocityMetersPerSecond:
                        impact.VelocityMetersPerSecond,
                    impactKind: impact.Kind,
                    surfaceNormalOrDirection:
                        impact.SurfaceNormalWorld,
                    radiusMeters: impact.RequestedRadiusMeters,
                    magnitude: (float)Math.Min(
                        float.MaxValue,
                        impact.EffectiveEnergyJoules));
                TryAppend(in draft, out _);
            }
        }

        private void RecordPendingDeformations()
        {
            int count = pendingDeformationCount;
            pendingDeformationCount = 0;
            for (int index = 0; index < count; index++)
            {
                ImpactEffectEvent deformation =
                    pendingDeformations[index];
                pendingDeformations[index] = default;
                if (!TryResolveDeformationIdentity(
                        in deformation,
                        out uint stableProjectileId,
                        out uint stableSourceId))
                {
                    rejectedRecordCount++;
                    continue;
                }

                session.RuntimeIds.TryRegisterTargetId(
                    deformation.TargetId,
                    out _);
                targetService.TryGetGeometryGeneration(
                    deformation.TargetId,
                    out long geometryGeneration);
                SimulationTimestamp deformationTimestamp =
                    deformation.Timestamp;
                var draft = new ReplayEventDraft(
                    ReplayEventKind.DeformationPatch,
                    in deformationTimestamp,
                    deformation.Timestamp.DeterministicSeed,
                    stableTargetId: deformation.TargetId,
                    stableProjectileId: stableProjectileId,
                    stableSourceId: stableSourceId,
                    impactKind: deformation.Kind,
                    positionMeters: deformation.WorldPointMeters,
                    surfaceNormalOrDirection:
                        deformation.DisplacementDirectionWorld,
                    radiusMeters: deformation.ResponseRadiusMeters,
                    magnitude: deformation.ResponseDepthMeters,
                    count: deformation.AffectedVertexCount,
                    secondaryCount:
                        deformation.ContributingImpactCount,
                    geometryGeneration: geometryGeneration);
                if (TryAppend(in draft, out ReplayEventRecord record))
                {
                    if (!session.TryAppendDeformationPatch(
                            in deformation,
                            stableProjectileId,
                            stableSourceId,
                            geometryGeneration,
                            record.SequenceId))
                    {
                        rejectedRecordCount++;
                    }
                }
            }
        }

        private bool TryResolveDeformationIdentity(
            in ImpactEffectEvent deformation,
            out uint stableProjectileId,
            out uint stableSourceId)
        {
            // Source IDs intentionally occupy independent numeric domains. Only producer kinds
            // that are authored by the projectile/explosion pipeline may resolve through the
            // session-local projectile registry; Collision/Debug IDs remain authored sources
            // even when their numeric value matches a live projectile activation.
            switch (deformation.Kind)
            {
                case ImpactKind.Bullet:
                case ImpactKind.Pellet:
                case ImpactKind.Explosion:
                    if (session.TryResolveProjectileSource(
                            deformation.SourceId,
                            out stableProjectileId))
                    {
                        stableSourceId = stableProjectileId;
                        return true;
                    }

                    stableProjectileId = 0u;
                    stableSourceId = 0u;
                    return false;
                case ImpactKind.Collision:
                case ImpactKind.Debug:
                    stableProjectileId = 0u;
                    return session.RuntimeIds.TryRegisterSourceId(
                        deformation.SourceId,
                        out stableSourceId);
                default:
                    stableProjectileId = 0u;
                    stableSourceId = 0u;
                    return false;
            }
        }

        private void RecordPendingExplosions()
        {
            int count = pendingExplosionCount;
            pendingExplosionCount = 0;
            for (int index = 0; index < count; index++)
            {
                ExplosionEvent explosion = pendingExplosions[index];
                pendingExplosions[index] = default;
                ProjectileHandle explosionProjectile =
                    explosion.Projectile;
                if (!explosion.IsReplayReady ||
                    !session.RuntimeIds.TryResolveProjectile(
                        in explosionProjectile,
                        out uint runtimeProjectileId))
                {
                    rejectedRecordCount++;
                    continue;
                }

                SimulationTimestamp explosionTimestamp =
                    explosion.Timestamp;
                var draft = new ReplayEventDraft(
                    ReplayEventKind.Explosion,
                    in explosionTimestamp,
                    explosion.DeterministicSeed,
                    stableProjectileId: runtimeProjectileId,
                    stableSourceId: runtimeProjectileId,
                    weaponId: explosion.ReplayIdentity.WeaponId,
                    shotSequence:
                        explosion.ReplayIdentity.ShotSequence,
                    pelletIndex:
                        explosion.ReplayIdentity.PelletIndex,
                    projectileArchetype:
                        ProjectileArchetype.GrenadeShell,
                    positionMeters: explosion.OriginMeters,
                    impactKind: ImpactKind.Explosion,
                    surfaceNormalOrDirection:
                        explosion.HasSurfaceNormalHint
                            ? explosion.SurfaceNormalHintWorld
                            : Vector3.zero,
                    radiusMeters: explosion.Parameters.RadiusMeters,
                    magnitude:
                        explosion.Parameters.PeakEnergyJoules,
                    count: explosion.ReceiverImpactCount,
                    secondaryCount:
                        explosion.RigidbodyImpulseCount,
                    explosionReason:
                        explosion.DetonationReason);
                TryAppend(in draft, out _);
            }
        }

        private void RecordPendingRestores()
        {
            int count = pendingRestoreCount;
            pendingRestoreCount = 0;
            for (int index = 0; index < count; index++)
            {
                RestoreEvent restore = pendingRestores[index];
                pendingRestores[index] = default;
                if (!restore.IsClockOrdered)
                {
                    rejectedRecordCount++;
                    continue;
                }

                RestoreStateSnapshot before = restore.Patch.Before;
                RestoreStateSnapshot after = restore.Patch.After;
                uint targetId = after.TargetId != 0u
                    ? after.TargetId
                    : restore.RequestedTargetId;
                if (targetId != 0u)
                {
                    session.RuntimeIds.TryRegisterTargetId(
                        targetId,
                        out _);
                }

                SimulationTimestamp restoreTimestamp =
                    restore.CommandTimestamp;
                var draft = new ReplayEventDraft(
                    ReplayEventKind.Restore,
                    in restoreTimestamp,
                    restore.CommandTimestamp.DeterministicSeed,
                    stableTargetId: targetId,
                    positionMeters: after.RenderBounds.center,
                    surfaceNormalOrDirection:
                        after.RenderBounds.extents,
                    magnitude:
                        (float)restore.EffectiveDurationSeconds,
                    count: after.VertexCount,
                    secondaryCount: after.PendingRequestCount,
                    geometryGeneration:
                        after.GeometryGeneration,
                    stateHashBefore: before.PositionStateHash,
                    stateHashAfter: after.PositionStateHash,
                    restoreScope: restore.Scope,
                    restoreMode: restore.Options.Mode,
                    restoreOutcome: restore.Outcome);
                TryAppend(in draft, out _);
            }
        }

        private void RecordPendingDespawns(
            double timeSeconds,
            long tickIndex)
        {
            int count = pendingDespawnCount;
            pendingDespawnCount = 0;
            for (int index = 0; index < count; index++)
            {
                ProjectileSample sample = pendingDespawns[index];
                uint runtimeProjectileId =
                    pendingDespawnRuntimeIds[index];
                pendingDespawns[index] = default;
                pendingDespawnRuntimeIds[index] = 0u;
                uint seed = ReplaySession.BuildDeterministicSeed(
                    session.SessionSeed,
                    runtimeProjectileId,
                    tickIndex,
                    ReplayEventKind.ProjectileDespawn);
                SimulationTimestamp timestamp =
                    session.CreateObservedTimestamp(
                        timeSeconds,
                        tickIndex,
                        seed);
                var draft = new ReplayEventDraft(
                    ReplayEventKind.ProjectileDespawn,
                    in timestamp,
                    seed,
                    stableProjectileId: runtimeProjectileId,
                    stableSourceId: runtimeProjectileId,
                    weaponId: sample.ReplayIdentity.WeaponId,
                    shotSequence:
                        sample.ReplayIdentity.ShotSequence,
                    pelletIndex:
                        sample.ReplayIdentity.IsValid
                            ? sample.ReplayIdentity.PelletIndex
                            : 0,
                    projectileArchetype: sample.Archetype,
                    positionMeters:
                        sample.Current.PositionMeters,
                    rotation: sample.VisualRotation,
                    velocityMetersPerSecond:
                        sample.Current.VelocityMetersPerSecond,
                    active: false,
                    despawnReason: sample.DespawnReason);
                if (TryAppend(in draft, out _))
                {
                    session.TryEndProjectileTrack(
                        runtimeProjectileId,
                        timeSeconds,
                        tickIndex);
                }
            }
        }

        private bool TryAppend(
            in ReplayEventDraft draft,
            out ReplayEventRecord record)
        {
            bool appended = session.TryAppend(in draft, out record);
            if (appended)
            {
                recordedEventCount++;
            }
            else
            {
                rejectedRecordCount++;
            }

            return appended;
        }

        private void OnWeaponFireCompleted(WeaponFireResult result)
        {
            if (!CanCaptureLiveCallback() || !result.Accepted)
            {
                return;
            }

            if (pendingWeaponCount >= pendingWeaponFires.Length)
            {
                droppedPendingEventCount++;
                return;
            }

            pendingWeaponFires[pendingWeaponCount++] = result.Request;
        }

        private void OnProjectileImpact(
            ProjectileImpactEvent impactEvent)
        {
            if (!CanCaptureLiveCallback())
            {
                return;
            }

            if (pendingImpactCount >= pendingImpacts.Length)
            {
                droppedPendingEventCount++;
                return;
            }

            pendingImpacts[pendingImpactCount++] = impactEvent;
        }

        private void OnDeformationPatch(
            ImpactEffectEvent deformation)
        {
            if (!CanCaptureLiveCallback())
            {
                return;
            }

            if (pendingDeformationCount >=
                pendingDeformations.Length)
            {
                droppedPendingEventCount++;
                return;
            }

            pendingDeformations[pendingDeformationCount++] =
                deformation;
        }

        private void OnGeometryPatchRecorded(
            in DeformationPatchCapture capture)
        {
            if (!CanCaptureLiveCallback() ||
                !targetService.TryGetRegisteredTarget(
                    capture.StableTargetId,
                    out DeformableMesh target) ||
                !geometryTimeline.TryAppendCapture(
                    in capture,
                    target,
                    out _))
            {
                if (CanCaptureLiveCallback())
                {
                    rejectedRecordCount++;
                }
            }
        }

        private void OnExplosion(ExplosionEvent explosion)
        {
            if (!CanCaptureLiveCallback())
            {
                return;
            }

            if (pendingExplosionCount >= pendingExplosions.Length)
            {
                droppedPendingEventCount++;
                return;
            }

            pendingExplosions[pendingExplosionCount++] = explosion;
        }

        private void OnRestore(RestoreEvent restore)
        {
            if (!IsInitialized ||
                (clock.Mode != SimulationMode.LiveRecording &&
                 clock.Mode != SimulationMode.Paused))
            {
                return;
            }

            if (clock.Mode == SimulationMode.Paused)
            {
                pendingRestores[0] = restore;
                pendingRestoreCount = 1;
                RecordPendingRestores();
                return;
            }

            if (pendingRestoreCount >= pendingRestores.Length)
            {
                droppedPendingEventCount++;
                return;
            }

            pendingRestores[pendingRestoreCount++] = restore;
        }

        private void OnSimulationModeChanged(
            SimulationModeChanged change)
        {
            if (disposed)
            {
                return;
            }

            if (change.PreviousMode == SimulationMode.LiveRecording &&
                change.CurrentMode != SimulationMode.LiveRecording)
            {
                CommitBoundary(
                    change.SimulationTimeSeconds,
                    change.TickIndex,
                    captureProjectiles: true);
            }

            session.SetSimulationMode(change.CurrentMode);
            if (change.CurrentMode == SimulationMode.Playback ||
                change.CurrentMode == SimulationMode.Scrubbing)
            {
                ClearPending();
            }

            previousBoundaryTimeSeconds = change.SimulationTimeSeconds;
            previousBoundaryTickIndex = change.TickIndex;
        }

        private bool CanCaptureLiveCallback()
        {
            return IsInitialized &&
                   clock.Mode == SimulationMode.LiveRecording;
        }

        private void ClearObservations()
        {
            for (int index = 0; index < observations.Length; index++)
            {
                observations[index] = default;
                observations[index].LastSampleTick = -1L;
            }
        }

        private void SeedInactiveProjectileObservations()
        {
            if (sampleBuffer.Length == 0)
            {
                return;
            }

            int sampleCount =
                projectilePool.CopyLatestSamples(sampleBuffer);
            for (int slotIndex = 0;
                 slotIndex < sampleCount;
                 slotIndex++)
            {
                ProjectileSample sample = sampleBuffer[slotIndex];
                if (!sample.Handle.IsValid || sample.IsActive)
                {
                    continue;
                }

                // The pool deliberately retains a terminal sample after returning a slot. Mark
                // that exact activation as the new session baseline so it cannot be mistaken for
                // a fresh spawn. A later rent changes activation identity and is recorded normally,
                // including a projectile that both spawns and despawns before the next recorder tick.
                observations[slotIndex] = new ProjectileObservation(
                    sample.Handle.ActivationId,
                    sample.Handle.ActivationSequence,
                    runtimeProjectileId: 0u)
                {
                    LastSampleTick = sample.SimulationTickIndex,
                    DespawnRecorded = true
                };
            }
        }

        private void ResolveSpawnBoundary(
            in ProjectileSample sample,
            double currentBoundaryTimeSeconds,
            long currentBoundaryTickIndex,
            out double spawnTimeSeconds,
            out long spawnTickIndex)
        {
            ProjectileReplayIdentity identity = sample.ReplayIdentity;
            if (identity.IsValid)
            {
                for (int index = boundaryWeaponFireCount - 1;
                     index >= 0;
                     index--)
                {
                    FireRequest request = boundaryWeaponFires[index];
                    if (request.WeaponId != identity.WeaponId ||
                        request.ShotSequence != identity.ShotSequence)
                    {
                        continue;
                    }

                    spawnTimeSeconds = request.Timestamp.TimeSeconds;
                    spawnTickIndex = request.Timestamp.TickIndex;
                    return;
                }
            }

            // Keep the exact prior clock boundary. Reconstructing it with
            // currentTime - fixedDelta can round below the WeaponFired timestamp and reorder
            // Spawn before Fire because the event store sorts time before recorder sequence.
            spawnTimeSeconds = previousBoundaryTimeSeconds;
            spawnTickIndex = previousBoundaryTickIndex;
            if (spawnTimeSeconds < 0d ||
                spawnTimeSeconds > currentBoundaryTimeSeconds ||
                spawnTickIndex < 0L ||
                spawnTickIndex > currentBoundaryTickIndex)
            {
                spawnTimeSeconds = currentBoundaryTimeSeconds;
                spawnTickIndex = currentBoundaryTickIndex;
            }
        }

        private void ClearBoundaryWeaponFires()
        {
            if (boundaryWeaponFireCount > 0)
            {
                Array.Clear(
                    boundaryWeaponFires,
                    0,
                    boundaryWeaponFireCount);
                boundaryWeaponFireCount = 0;
            }
        }

        private void ClearPending()
        {
            Array.Clear(
                pendingWeaponFires,
                0,
                pendingWeaponCount);
            Array.Clear(pendingImpacts, 0, pendingImpactCount);
            Array.Clear(
                pendingDeformations,
                0,
                pendingDeformationCount);
            Array.Clear(
                pendingExplosions,
                0,
                pendingExplosionCount);
            Array.Clear(pendingRestores, 0, pendingRestoreCount);
            Array.Clear(
                pendingDespawns,
                0,
                pendingDespawnCount);
            Array.Clear(
                pendingDespawnRuntimeIds,
                0,
                pendingDespawnCount);
            pendingWeaponCount = 0;
            pendingImpactCount = 0;
            pendingDeformationCount = 0;
            pendingExplosionCount = 0;
            pendingRestoreCount = 0;
            pendingDespawnCount = 0;
            ClearBoundaryWeaponFires();
        }

        private static bool IsSessionReplacementReason(
            ReplaySessionChangeReason reason)
        {
            return reason == ReplaySessionChangeReason.ExplicitClear ||
                   reason == ReplaySessionChangeReason.GlobalReset ||
                   reason == ReplaySessionChangeReason.Replaced;
        }

        private struct ProjectileObservation
        {
            public ProjectileObservation(
                uint activationId,
                uint activationSequence,
                uint runtimeProjectileId)
            {
                ActivationId = activationId;
                ActivationSequence = activationSequence;
                RuntimeProjectileId = runtimeProjectileId;
                LastSampleTick = -1L;
                HasActivation = true;
                DespawnRecorded = false;
            }

            public uint ActivationId;
            public uint ActivationSequence;
            public uint RuntimeProjectileId;
            public long LastSampleTick;
            public bool HasActivation;
            public bool DespawnRecorded;
        }
    }
}
