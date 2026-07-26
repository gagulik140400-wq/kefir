using System;
using System.Collections;
using System.Reflection;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage25TimelineRecorderPlayModeTests
    {
        private const uint TargetId = 25001u;
        private const uint SourceId = 25002u;
        private const uint WeaponId = 25003u;
        private const uint PatchSeed = 0x25A025u;
        private float previousTimeScale;
        private GameObject weaponSourceObject;
        private GameObject restoreProbeObject;
        private TimelineIntegrationFixture timelineIntegrationFixture;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            DestroyAllBootstraps();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            timelineIntegrationFixture?.Dispose();
            timelineIntegrationFixture = null;

            if (weaponSourceObject != null)
            {
                Object.Destroy(weaponSourceObject);
                weaponSourceObject = null;
            }

            if (restoreProbeObject != null)
            {
                DeformableMesh restoreProbe =
                    restoreProbeObject.GetComponent<DeformableMesh>();
                ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
                if (bootstrap != null &&
                    bootstrap.TargetService != null &&
                    restoreProbe != null)
                {
                    bootstrap.TargetService.UnregisterTarget(restoreProbe);
                }

                Object.Destroy(restoreProbeObject);
                restoreProbeObject = null;
            }

            DestroyAllBootstraps();
            Time.timeScale = previousTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator BootstrapOwnsOneRecorderAndRepeatedBindingsAreIdempotent()
        {
            ServiceBootstrap bootstrap =
                CreateBootstrap("Stage25 Recorder Ownership Bootstrap");
            yield return null;

            TimelineRecorder recorder = bootstrap.TimelineRecorder;
            ISimulationClock clock = bootstrap.SimulationClock;
            BootstrapHealthReport health =
                ServiceBootstrap.GetHealthReport();
            Assert.That(recorder, Is.Not.Null);
            Assert.That(recorder.IsInitialized, Is.True);
            Assert.That(recorder.TickPhase,
                Is.EqualTo(SimulationTickPhase.Recorder));
            Assert.That(health.IsHealthy, Is.True);
            Assert.That(health.RegisteredServiceCount, Is.EqualTo(1));
            Assert.That(health.TimelineRecorderReady, Is.True);
            Assert.That(bootstrap.HealthStatus,
                Is.EqualTo(BootstrapHealthStatus.Healthy));

            int registeredTickables = clock.RegisteredTickableCount;
            Assert.That(bootstrap.Initialize(), Is.True);
            Assert.That(bootstrap.Initialize(), Is.True);
            Assert.That(bootstrap.TimelineRecorder, Is.SameAs(recorder));
            Assert.That(
                clock.RegisteredTickableCount,
                Is.EqualTo(registeredTickables),
                "Repeated bootstrap initialization registered a second recorder tick.");

            WeaponController source = CreateInactiveWeaponSource();
            int sourceCountBefore =
                recorder.Diagnostics.WeaponSourceCount;
            int subscribersBefore =
                GetFireCompletedSubscriberCount(source);
            Assert.That(recorder.RegisterWeaponSource(source), Is.True);
            int subscribersAfterFirst =
                GetFireCompletedSubscriberCount(source);
            Assert.That(recorder.RegisterWeaponSource(source), Is.True);
            int subscribersAfterSecond =
                GetFireCompletedSubscriberCount(source);

            Assert.That(
                recorder.Diagnostics.WeaponSourceCount,
                Is.EqualTo(sourceCountBefore + 1));
            Assert.That(
                subscribersAfterFirst,
                Is.EqualTo(subscribersBefore + 1));
            Assert.That(
                subscribersAfterSecond,
                Is.EqualTo(subscribersAfterFirst),
                "Idempotent source registration duplicated FireCompleted subscription.");
            Assert.That(
                clock.RegisteredTickableCount,
                Is.EqualTo(registeredTickables));
        }

        [UnityTest]
        public IEnumerator PlaybackAndScrubbingDoNotConsumeReplayOrClockSequences()
        {
            ServiceBootstrap bootstrap =
                CreateBootstrap("Stage25 Replay Mode Gate Bootstrap");
            yield return null;

            TimelineRecorder recorder = bootstrap.TimelineRecorder;
            ReplayEventStore events = recorder.Session.Events;
            ISimulationClock clock = bootstrap.SimulationClock;
            int eventCountBefore = events.Count;
            ulong replaySequenceBefore =
                events.LastIssuedSequenceId;
            ulong clockSequenceBefore =
                clock.LastIssuedSequenceId;

            Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
            yield return null;
            yield return null;
            yield return null;
            AssertNoSequenceChange(
                recorder,
                eventCountBefore,
                replaySequenceBefore,
                clockSequenceBefore,
                SimulationMode.Playback);

            Assert.That(clock.SetMode(SimulationMode.Scrubbing), Is.True);
            yield return null;
            yield return null;
            yield return null;
            AssertNoSequenceChange(
                recorder,
                eventCountBefore,
                replaySequenceBefore,
                clockSequenceBefore,
                SimulationMode.Scrubbing);
        }

        [UnityTest]
        public IEnumerator ExplicitClearStartsFreshLogicalSessionAndRetainsStorage()
        {
            ServiceBootstrap bootstrap =
                CreateBootstrap("Stage25 Session Clear Bootstrap");
            yield return null;

            TimelineRecorder recorder = bootstrap.TimelineRecorder;
            ReplaySession session = recorder.Session;
            ISimulationClock clock = bootstrap.SimulationClock;
            PopulateSession(
                session,
                clock,
                out ProjectileTrack projectileTrackBefore,
                out DeformationTrack deformationTrackBefore);
            ReplaySessionMemoryCounters populatedMemory =
                session.MemoryCounters;
            uint previousSessionId = session.SessionId;
            uint previousSessionSeed = session.SessionSeed;
            ulong previousRegistryGeneration =
                session.RuntimeIds.SessionGeneration;
            int previousEventCount = session.Events.Count;

            Assert.That(populatedMemory.IsWithinBudget, Is.True);
            Assert.That(session.ProjectileTrackCount, Is.EqualTo(1));
            Assert.That(session.DeformationTrackCount, Is.EqualTo(1));
            Assert.That(session.RuntimeIds.ProjectileCount, Is.EqualTo(1));
            Assert.That(session.RuntimeIds.TargetCount, Is.EqualTo(1));
            Assert.That(session.RuntimeIds.WeaponCount, Is.EqualTo(1));
            Assert.That(session.RuntimeIds.SourceCount, Is.EqualTo(1));

            Assert.That(
                recorder.ClearAndBeginNewSession(
                    ReplaySessionChangeReason.ExplicitClear,
                    "Stage25 cleared session"),
                Is.True);

            ReplaySessionMemoryCounters clearedMemory =
                session.MemoryCounters;
            Assert.That(session.SessionId,
                Is.EqualTo(previousSessionId + 1u));
            Assert.That(session.SessionSeed,
                Is.Not.EqualTo(previousSessionSeed));
            Assert.That(session.Label,
                Is.EqualTo("Stage25 cleared session"));
            Assert.That(session.RuntimeIds.SessionGeneration,
                Is.EqualTo(previousRegistryGeneration + 1UL));
            Assert.That(session.RuntimeIds.ProjectileCount, Is.Zero);
            Assert.That(session.RuntimeIds.TargetCount, Is.Zero);
            Assert.That(session.RuntimeIds.WeaponCount, Is.Zero);
            Assert.That(session.RuntimeIds.SourceCount, Is.Zero);
            Assert.That(session.ProjectileTrackCount, Is.Zero);
            Assert.That(session.DeformationTrackCount, Is.Zero);
            Assert.That(
                session.TryGetProjectileTrack(1u, out _),
                Is.False);
            Assert.That(
                session.TryGetDeformationTrack(TargetId, out _),
                Is.False);
            Assert.That(session.Events.Count, Is.EqualTo(1));
            Assert.That(
                session.Events.LastIssuedSequenceId,
                Is.EqualTo(1UL));
            Assert.That(
                session.Events.TryGet(
                    0,
                    out ReplayEventRecord sessionBoundary),
                Is.True);
            Assert.That(sessionBoundary.Kind,
                Is.EqualTo(ReplayEventKind.SessionChanged));
            Assert.That(sessionBoundary.SequenceId, Is.EqualTo(1UL));
            Assert.That(sessionBoundary.RelatedSessionId,
                Is.EqualTo(previousSessionId));
            Assert.That(sessionBoundary.SessionReason,
                Is.EqualTo(ReplaySessionChangeReason.ExplicitClear));

            Assert.That(session.HasLastCompletedSummary, Is.True);
            ReplaySessionSummary summary =
                session.LastCompletedSummary;
            Assert.That(summary.SessionId,
                Is.EqualTo(previousSessionId));
            Assert.That(summary.EventCount,
                Is.EqualTo(previousEventCount + 1));
            Assert.That(summary.ProjectileTrackCount, Is.EqualTo(1));
            Assert.That(summary.DeformationTrackCount, Is.EqualTo(1));
            Assert.That(summary.EventHash, Is.Not.Zero);
            Assert.That(summary.CloseReason,
                Is.EqualTo(ReplaySessionChangeReason.ExplicitClear));

            AssertRetainedMemory(populatedMemory, clearedMemory);

            PopulateSession(
                session,
                clock,
                out ProjectileTrack projectileTrackAfter,
                out DeformationTrack deformationTrackAfter);
            Assert.That(projectileTrackAfter,
                Is.SameAs(projectileTrackBefore));
            Assert.That(deformationTrackAfter,
                Is.SameAs(deformationTrackBefore));
            AssertRetainedMemory(
                populatedMemory,
                session.MemoryCounters);
        }

        [UnityTest]
        public IEnumerator ActiveRestoreRejectsClearUntilTerminalEventIsRecorded()
        {
            ServiceBootstrap bootstrap =
                CreateBootstrap("Stage25 Active Restore Clear Gate Bootstrap");
            yield return null;

            TimelineRecorder recorder = bootstrap.TimelineRecorder;
            ReplaySession session = recorder.Session;
            ISimulationClock clock = bootstrap.SimulationClock;
            Assert.That(clock.SetMode(SimulationMode.Paused), Is.True);

            DeformableMesh restoreProbe =
                CreateRegisteredRestoreProbe(bootstrap.TargetService);
            Assert.That(bootstrap.TargetService.HasActiveRestore, Is.True);

            SimulationTimestamp commandTimestamp =
                clock.CreateEventTimestamp();
            RestoreOptions options =
                RestoreOptions.SmoothForDuration(0.5d);
            var before = new RestoreStateSnapshot(
                TargetId,
                geometryGeneration: 4L,
                vertexCount: 12,
                positionStateHash: 0x250001UL,
                renderBounds: new Bounds(Vector3.zero, Vector3.one),
                isExactOriginal: false,
                geometryDirty: true,
                colliderDirty: false,
                colliderSyncedGeneration: 3L,
                pendingRequestCount: 0,
                deformationStatistics: default);
            var after = new RestoreStateSnapshot(
                TargetId,
                geometryGeneration: 5L,
                vertexCount: 12,
                positionStateHash: 0x250002UL,
                renderBounds: new Bounds(Vector3.zero, Vector3.one),
                isExactOriginal: true,
                geometryDirty: false,
                colliderDirty: false,
                colliderSyncedGeneration: 5L,
                pendingRequestCount: 0,
                deformationStatistics: default);
            var restoreEvent = new RestoreEvent(
                commandTimestamp,
                RestoreCommandScope.SpecificTarget,
                TargetId,
                options,
                effectiveDurationSeconds: 0.5d,
                RestoreOutcome.Completed,
                new RestorePatch(before, after));

            uint oldSessionId = session.SessionId;
            int oldEventCount = session.Events.Count;
            ulong oldReplaySequence =
                session.Events.LastIssuedSequenceId;
            bool hadCompletedSummary =
                session.HasLastCompletedSummary;
            long rejectedClearCount =
                recorder.Diagnostics.RejectedSessionClearCount;

            Assert.That(
                recorder.ClearAndBeginNewSession(
                    ReplaySessionChangeReason.ExplicitClear,
                    "Must not replace active restore session"),
                Is.False);
            Assert.That(session.SessionId, Is.EqualTo(oldSessionId));
            Assert.That(session.Events.Count, Is.EqualTo(oldEventCount));
            Assert.That(
                session.Events.LastIssuedSequenceId,
                Is.EqualTo(oldReplaySequence));
            Assert.That(
                session.HasLastCompletedSummary,
                Is.EqualTo(hadCompletedSummary));
            Assert.That(
                recorder.Diagnostics.RejectedSessionClearCount,
                Is.EqualTo(rejectedClearCount + 1L));

            SetRestoreLifecycleActive(restoreProbe, active: false);
            PublishRestoreCompletion(restoreProbe, in restoreEvent);

            Assert.That(bootstrap.TargetService.HasActiveRestore, Is.False);
            Assert.That(session.SessionId, Is.EqualTo(oldSessionId));
            Assert.That(
                session.Events.Count,
                Is.EqualTo(oldEventCount + 1));
            Assert.That(
                session.Events.TryGet(
                    session.Events.Count - 1,
                    out ReplayEventRecord recordedRestore),
                Is.True);
            Assert.That(
                recordedRestore.Kind,
                Is.EqualTo(ReplayEventKind.Restore));
            Assert.That(
                recordedRestore.StableTargetId,
                Is.EqualTo(TargetId));
            Assert.That(
                recordedRestore.RestoreMode,
                Is.EqualTo(RestoreMode.Smooth));

            Assert.That(
                recorder.ClearAndBeginNewSession(
                    ReplaySessionChangeReason.ExplicitClear,
                    "Restore completed before clear"),
                Is.True);
            Assert.That(session.SessionId, Is.EqualTo(oldSessionId + 1u));
            Assert.That(session.Events.Count, Is.EqualTo(1));
            Assert.That(
                session.Events.TryGet(
                    0,
                    out ReplayEventRecord sessionBoundary),
                Is.True);
            Assert.That(
                sessionBoundary.Kind,
                Is.EqualTo(ReplayEventKind.SessionChanged));
            Assert.That(
                sessionBoundary.RelatedSessionId,
                Is.EqualTo(oldSessionId));
            Assert.That(
                recorder.Diagnostics.RejectedSessionClearCount,
                Is.EqualTo(rejectedClearCount + 1L));
        }

        [UnityTest]
        public IEnumerator SessionClearSeedsRetainedTerminalSamplesWithoutGhostEvents()
        {
            const double fixedTickSeconds = 0.0125d;
            timelineIntegrationFixture =
                CreateTimelineIntegrationFixture(
                    fixedTickSeconds,
                    maximumLifetimeSeconds: 0.01f);
            TimelineIntegrationFixture fixture =
                timelineIntegrationFixture;

            ProjectileHandle firstHandle = SpawnTimelineProjectile(
                fixture,
                replayIdentity: default);
            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);
            Assert.That(
                CountEvents(
                    fixture.Recorder.Session.Events,
                    ReplayEventKind.ProjectileSpawn),
                Is.EqualTo(1));
            Assert.That(
                CountEvents(
                    fixture.Recorder.Session.Events,
                    ReplayEventKind.ProjectileDespawn),
                Is.EqualTo(1));

            Assert.That(
                fixture.Recorder.ClearAndBeginNewSession(
                    ReplaySessionChangeReason.ExplicitClear,
                    "Terminal sample baseline"),
                Is.True);
            ReplayEventStore events =
                fixture.Recorder.Session.Events;
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events.TryGet(0, out ReplayEventRecord boundary),
                Is.True);
            Assert.That(
                boundary.Kind,
                Is.EqualTo(ReplayEventKind.SessionChanged));

            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                events.Count,
                Is.EqualTo(1),
                "The pool retains a terminal sample, but it is not a new activation.");

            ProjectileHandle secondHandle = SpawnTimelineProjectile(
                fixture,
                replayIdentity: default);
            Assert.That(
                secondHandle.ActivationId,
                Is.Not.EqualTo(firstHandle.ActivationId));
            Assert.That(
                secondHandle.ActivationSequence,
                Is.Not.EqualTo(firstHandle.ActivationSequence));
            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);

            Assert.That(
                CountEvents(events, ReplayEventKind.ProjectileSpawn),
                Is.EqualTo(1));
            Assert.That(
                CountEvents(events, ReplayEventKind.ProjectileSample),
                Is.EqualTo(1));
            Assert.That(
                CountEvents(events, ReplayEventKind.ProjectileDespawn),
                Is.EqualTo(1));
            Assert.That(
                TryGetFirstEvent(
                    events,
                    ReplayEventKind.ProjectileSpawn,
                    out ReplayEventRecord spawn),
                Is.True);
            Assert.That(
                TryGetFirstEvent(
                    events,
                    ReplayEventKind.ProjectileDespawn,
                    out ReplayEventRecord despawn),
                Is.True);
            Assert.That(spawn.StableProjectileId, Is.Not.Zero);
            Assert.That(
                despawn.StableProjectileId,
                Is.EqualTo(spawn.StableProjectileId));
            yield return null;
        }

        [UnityTest]
        public IEnumerator AcceptedFirePrecedesSpawnAtExactFloatingPointBoundary()
        {
            const double fixedTickSeconds = 0.0125d;
            const ulong shotSequence = 25UL;
            timelineIntegrationFixture =
                CreateTimelineIntegrationFixture(
                    fixedTickSeconds,
                    maximumLifetimeSeconds: 1f);
            TimelineIntegrationFixture fixture =
                timelineIntegrationFixture;
            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds * 19d),
                Is.EqualTo(19));

            double fireTimeSeconds =
                fixture.Clock.SimulationTimeSeconds;
            double nextBoundarySeconds =
                fireTimeSeconds + fixedTickSeconds;
            double reconstructedPriorBoundary =
                nextBoundarySeconds - fixedTickSeconds;
            Assert.That(
                reconstructedPriorBoundary,
                Is.LessThan(fireTimeSeconds),
                "This regression requires an IEEE-754 cancellation case.");

            SimulationTimestamp fireTimestamp =
                fixture.Clock.CreateEventTimestamp();
            Assert.That(
                FireRequest.TryCreate(
                    in fireTimestamp,
                    WeaponId,
                    slotIndex: 0,
                    shotSequence,
                    ProjectileArchetype.PistolBullet,
                    Vector3.zero,
                    Vector3.forward * 10f,
                    Vector3.forward,
                    muzzleVelocityMetersPerSecond: 10f,
                    projectileMassKilograms: 0.01f,
                    gravityScale: 0f,
                    linearDragPerSecond: 0f,
                    maximumLifetimeSeconds: 1f,
                    maximumRangeMeters: 100f,
                    requestedImpactRadiusMeters: 0.08f,
                    pelletCount: 1,
                    spreadHalfAngleDegrees: 0f,
                    spreadSeed: PatchSeed,
                    deformationEnergyMultiplier: 1f,
                    deformationRadiusMultiplier: 1f,
                    out FireRequest fireRequest,
                    out FireRequestValidationError fireErrors),
                Is.True,
                fireErrors.ToString());
            Assert.That(
                fireRequest.TryGetPelletSeed(
                    pelletIndex: 0,
                    out uint pelletSeed),
                Is.True);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    WeaponId,
                    shotSequence,
                    pelletIndex: 0,
                    pelletSeed,
                    out ProjectileReplayIdentity replayIdentity),
                Is.True);

            WeaponController source = CreateInactiveWeaponSource();
            Assert.That(
                fixture.Recorder.RegisterWeaponSource(source),
                Is.True);
            ProjectileHandle firstProjectile =
                SpawnTimelineProjectile(fixture, in replayIdentity);
            PublishFireCompleted(
                source,
                in fireRequest,
                in firstProjectile);

            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            ReplayEventStore events =
                fixture.Recorder.Session.Events;
            int fireIndex = FindEventIndex(
                events,
                ReplayEventKind.WeaponFired,
                shotSequence);
            int spawnIndex = FindEventIndex(
                events,
                ReplayEventKind.ProjectileSpawn,
                shotSequence);
            Assert.That(fireIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(spawnIndex, Is.GreaterThan(fireIndex));
            Assert.That(
                events.TryGet(fireIndex, out ReplayEventRecord fired),
                Is.True);
            Assert.That(
                events.TryGet(spawnIndex, out ReplayEventRecord spawned),
                Is.True);
            Assert.That(
                fired.Timestamp.TimeSeconds,
                Is.EqualTo(fireTimeSeconds));
            Assert.That(
                spawned.Timestamp.TimeSeconds,
                Is.EqualTo(fireTimeSeconds),
                "Spawn must reuse the accepted FireRequest timestamp exactly.");
            Assert.That(
                spawned.Timestamp.TickIndex,
                Is.EqualTo(fireTimestamp.TickIndex));
            Assert.That(
                fired.SequenceId,
                Is.LessThan(spawned.SequenceId));
            Assert.That(
                fixture.Recorder.Session.TryGetProjectileTrack(
                    spawned.StableProjectileId,
                    out ProjectileTrack track),
                Is.True);
            Assert.That(
                track.SpawnTimeSeconds,
                Is.EqualTo(fireTimeSeconds));
            Assert.That(
                track.SpawnTickIndex,
                Is.EqualTo(fireTimestamp.TickIndex));
            yield return null;
        }

        [UnityTest]
        public IEnumerator NumericSourceCollisionUsesImpactProvenance()
        {
            const double fixedTickSeconds = 0.0125d;
            timelineIntegrationFixture =
                CreateTimelineIntegrationFixture(
                    fixedTickSeconds,
                    maximumLifetimeSeconds: 1f);
            TimelineIntegrationFixture fixture =
                timelineIntegrationFixture;
            DeformableMesh target =
                CreateRegisteredDeformationProbe(fixture.TargetService);
            ProjectileHandle projectile = SpawnTimelineProjectile(
                fixture,
                replayIdentity: default);

            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                fixture.Recorder.Session.TryResolveProjectileSource(
                    projectile.ActivationId,
                    out uint runtimeProjectileId),
                Is.True);
            Assert.That(
                runtimeProjectileId,
                Is.EqualTo(projectile.ActivationId),
                "The regression requires a numeric collision between ID domains.");

            ImpactEffectEvent collisionPatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId,
                    ImpactKind.Collision,
                    3f);
            PublishImpactEffect(target, in collisionPatch);

            ImpactEffectEvent debugPatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId,
                    ImpactKind.Debug,
                    3.1f);
            PublishImpactEffect(target, in debugPatch);

            ImpactEffectEvent bulletPatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId,
                    ImpactKind.Bullet,
                    3.2f);
            PublishImpactEffect(target, in bulletPatch);

            ImpactEffectEvent pelletPatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId,
                    ImpactKind.Pellet,
                    3.3f);
            PublishImpactEffect(target, in pelletPatch);

            ImpactEffectEvent explosionPatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId,
                    ImpactKind.Explosion,
                    3.4f);
            PublishImpactEffect(target, in explosionPatch);

            long rejectedBefore =
                fixture.Recorder.Diagnostics.RejectedRecordCount;
            ImpactEffectEvent unresolvedProjectilePatch =
                CreateImpactEffectEvent(
                    fixture.Clock,
                    projectile.ActivationId + 100u,
                    ImpactKind.Bullet,
                    3.5f);
            PublishImpactEffect(target, in unresolvedProjectilePatch);

            Assert.That(
                fixture.Clock.Advance(fixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                CountEvents(
                    fixture.Recorder.Session.Events,
                    ReplayEventKind.DeformationPatch),
                Is.EqualTo(5));
            Assert.That(
                fixture.Recorder.Diagnostics.RejectedRecordCount,
                Is.EqualTo(rejectedBefore + 1L),
                "An unresolved projectile source must not fall back to authored identity.");
            Assert.That(
                TryGetFirstDeformationEvent(
                    fixture.Recorder.Session.Events,
                    ImpactKind.Collision,
                    out ReplayEventRecord recordedCollision),
                Is.True);
            Assert.That(
                TryGetFirstDeformationEvent(
                    fixture.Recorder.Session.Events,
                    ImpactKind.Debug,
                    out ReplayEventRecord recordedDebug),
                Is.True);
            Assert.That(
                TryGetFirstDeformationEvent(
                    fixture.Recorder.Session.Events,
                    ImpactKind.Bullet,
                    out ReplayEventRecord recordedBullet),
                Is.True);
            Assert.That(
                TryGetFirstDeformationEvent(
                    fixture.Recorder.Session.Events,
                    ImpactKind.Pellet,
                    out ReplayEventRecord recordedPellet),
                Is.True);
            Assert.That(
                TryGetFirstDeformationEvent(
                    fixture.Recorder.Session.Events,
                    ImpactKind.Explosion,
                    out ReplayEventRecord recordedExplosion),
                Is.True);
            Assert.That(recordedCollision.StableSourceId,
                Is.EqualTo(projectile.ActivationId));
            Assert.That(recordedCollision.StableProjectileId, Is.Zero);
            Assert.That(recordedDebug.StableSourceId,
                Is.EqualTo(projectile.ActivationId));
            Assert.That(recordedDebug.StableProjectileId, Is.Zero);
            Assert.That(recordedBullet.StableSourceId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(recordedBullet.StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(recordedPellet.StableSourceId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(recordedPellet.StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(recordedExplosion.StableSourceId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(recordedExplosion.StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(
                fixture.Recorder.Session.RuntimeIds.SourceCount,
                Is.EqualTo(1),
                "Collision and Debug share one authored source registration.");
            Assert.That(
                fixture.Recorder.Session.TryGetDeformationTrack(
                    TargetId,
                    out DeformationTrack track),
                Is.True);
            Assert.That(track.Count, Is.EqualTo(5));
            Assert.That(track[0].StableProjectileId, Is.Zero);
            Assert.That(track[0].Kind, Is.EqualTo(ImpactKind.Collision));
            Assert.That(track[1].StableProjectileId, Is.Zero);
            Assert.That(track[1].Kind, Is.EqualTo(ImpactKind.Debug));
            Assert.That(track[2].StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(track[2].Kind, Is.EqualTo(ImpactKind.Bullet));
            Assert.That(track[3].StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(track[3].Kind, Is.EqualTo(ImpactKind.Pellet));
            Assert.That(track[4].StableProjectileId,
                Is.EqualTo(runtimeProjectileId));
            Assert.That(track[4].Kind, Is.EqualTo(ImpactKind.Explosion));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DestroyingBootstrapUnsubscribesRecorderAndDisposesClock()
        {
            ServiceBootstrap bootstrap =
                CreateBootstrap("Stage25 Recorder Disposal Bootstrap");
            yield return null;

            TimelineRecorder recorder = bootstrap.TimelineRecorder;
            ISimulationClock clock = bootstrap.SimulationClock;
            WeaponController source = CreateInactiveWeaponSource();
            Assert.That(recorder.RegisterWeaponSource(source), Is.True);
            Assert.That(
                GetFireCompletedSubscriberCount(source),
                Is.GreaterThan(0));
            Assert.That(
                clock.RegisteredTickableCount,
                Is.GreaterThan(0));

            Object.Destroy(bootstrap.gameObject);
            yield return null;

            Assert.That(recorder.IsInitialized, Is.False);
            Assert.That(
                GetFireCompletedSubscriberCount(source),
                Is.Zero);
            Assert.That(clock.IsDisposed, Is.True);
            Assert.That(clock.RegisteredTickableCount, Is.Zero);
            Assert.That(ServiceBootstrap.Instance, Is.Null);
        }

        private static ServiceBootstrap CreateBootstrap(string name)
        {
            var bootstrapObject = new GameObject(name);
            ServiceBootstrap bootstrap =
                bootstrapObject.AddComponent<ServiceBootstrap>();
            Assert.That(bootstrap.IsPrimaryInstance, Is.True);
            Assert.That(bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(bootstrap.TimelineRecorder, Is.Not.Null);
            return bootstrap;
        }

        private static TimelineIntegrationFixture
            CreateTimelineIntegrationFixture(
                double fixedTickSeconds,
                float maximumLifetimeSeconds)
        {
            var clock = new SimulationClock(
                fixedTickSeconds,
                initialDeterministicSeed: 250025u,
                maximumTicksPerAdvance: 256);
            var effectObject =
                new GameObject("Stage25 Timeline Explosion Service");
            ExplosionService explosionService =
                effectObject.AddComponent<ExplosionService>();
            Assert.That(
                explosionService.Initialize(clock),
                Is.True);

            var visualTemplate =
                new GameObject("Stage25 Timeline Projectile Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail =
                visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 1f;
            visualTemplate.SetActive(false);

            var poolObject =
                new GameObject("Stage25 Timeline Projectile Pool");
            ProjectilePool pool =
                poolObject.AddComponent<ProjectilePool>();
            var definition = new ProjectileDefinition(
                ProjectileArchetype.PistolBullet,
                visualTemplate,
                prewarmCapacity: 1,
                physicalRadiusMeters: 0.004f,
                massKilograms: 0.01f,
                gravityScale: 0f,
                linearDragPerSecond: 0f,
                maximumLifetimeSeconds,
                maximumRangeMeters: 100f,
                requestedImpactRadiusMeters: 0.08f,
                collisionMask: ~0,
                impactKind: ImpactKind.Bullet);
            Assert.That(
                pool.Initialize(
                    clock,
                    new[] { definition },
                    explosionService),
                Is.True);

            var targetService = new TargetService(clock);
            var recorder = new TimelineRecorder(
                clock,
                pool,
                explosionService,
                targetService,
                deterministicSeed: 250025u);
            return new TimelineIntegrationFixture(
                clock,
                pool,
                explosionService,
                targetService,
                recorder,
                poolObject,
                effectObject,
                visualTemplate);
        }

        private WeaponController CreateInactiveWeaponSource()
        {
            weaponSourceObject =
                new GameObject("Stage25 Inactive Weapon Source");
            weaponSourceObject.SetActive(false);
            return weaponSourceObject.AddComponent<WeaponController>();
        }

        private DeformableMesh CreateRegisteredRestoreProbe(
            TargetService targetService)
        {
            restoreProbeObject =
                new GameObject("Stage25 Active Restore Probe");
            restoreProbeObject.SetActive(false);
            DeformableMesh restoreProbe =
                restoreProbeObject.AddComponent<DeformableMesh>();
            SetPrivateField(restoreProbe, "stableTargetId", TargetId);
            SetRestoreLifecycleActive(restoreProbe, active: true);
            Assert.That(
                targetService.RegisterTarget(restoreProbe),
                Is.True);
            return restoreProbe;
        }

        private DeformableMesh CreateRegisteredDeformationProbe(
            TargetService targetService)
        {
            restoreProbeObject =
                new GameObject("Stage25 Deformation Provenance Probe");
            restoreProbeObject.SetActive(false);
            DeformableMesh deformationProbe =
                restoreProbeObject.AddComponent<DeformableMesh>();
            SetPrivateField(
                deformationProbe,
                "stableTargetId",
                TargetId);
            SetPrivateField(
                deformationProbe,
                "geometryGeneration",
                1L);
            Assert.That(
                targetService.RegisterTarget(deformationProbe),
                Is.True);
            return deformationProbe;
        }

        private static void SetRestoreLifecycleActive(
            DeformableMesh target,
            bool active)
        {
            SetPrivateField(target, "restoreLifecycleActive", active);
            Assert.That(target.IsRestoreActive, Is.EqualTo(active));
        }

        private static void PublishRestoreCompletion(
            DeformableMesh target,
            in RestoreEvent restoreEvent)
        {
            FieldInfo eventField = typeof(DeformableMesh).GetField(
                "RestoreEventCompleted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(eventField, Is.Not.Null);
            var callback =
                eventField.GetValue(target) as Action<RestoreEvent>;
            Assert.That(callback, Is.Not.Null);
            callback.Invoke(restoreEvent);
        }

        private static void PublishImpactEffect(
            DeformableMesh target,
            in ImpactEffectEvent impactEffect)
        {
            FieldInfo eventField = typeof(DeformableMesh).GetField(
                "ImpactEffectEmitted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(eventField, Is.Not.Null);
            var callback =
                eventField.GetValue(target) as Action<ImpactEffectEvent>;
            Assert.That(callback, Is.Not.Null);
            callback.Invoke(impactEffect);
        }

        private static ImpactEffectEvent CreateImpactEffectEvent(
            ISimulationClock clock,
            uint sourceId,
            ImpactKind impactKind,
            float forwardMeters)
        {
            SimulationTimestamp timestamp =
                clock.CreateEventTimestamp();
            return new ImpactEffectEvent(
                in timestamp,
                TargetId,
                sourceId,
                impactKind,
                stableEffectId: 2401,
                worldPointMeters: Vector3.forward * forwardMeters,
                displacementDirectionWorld: Vector3.back,
                responseRadiusMeters: 0.08f,
                responseDepthMeters: 0.02f,
                affectedVertexCount: 12);
        }

        private static void SetPrivateField<T>(
            DeformableMesh target,
            string fieldName,
            T value)
        {
            FieldInfo field = typeof(DeformableMesh).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        private static void PopulateSession(
            ReplaySession session,
            ISimulationClock clock,
            out ProjectileTrack projectileTrack,
            out DeformationTrack deformationTrack)
        {
            Assert.That(
                session.RuntimeIds.TryRegisterTargetId(
                    TargetId,
                    out uint registeredTargetId),
                Is.True);
            Assert.That(registeredTargetId, Is.EqualTo(TargetId));
            Assert.That(
                session.RuntimeIds.TryRegisterWeaponId(
                    WeaponId,
                    out uint registeredWeaponId),
                Is.True);
            Assert.That(registeredWeaponId, Is.EqualTo(WeaponId));
            Assert.That(
                session.RuntimeIds.TryRegisterSourceId(
                    SourceId,
                    out uint registeredSourceId),
                Is.True);
            Assert.That(registeredSourceId, Is.EqualTo(SourceId));

            var handle = new ProjectileHandle(
                projectileId: 1u,
                poolSlotId: 1,
                activationId: 25004u,
                activationSequence: 1u);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    WeaponId,
                    shotSequence: 1UL,
                    pelletIndex: 0,
                    pelletSeed: PatchSeed,
                    out ProjectileReplayIdentity replayIdentity),
                Is.True);
            var previous = new ProjectileKinematicState(
                Vector3.zero,
                Vector3.forward * 20f);
            var current = new ProjectileKinematicState(
                Vector3.forward * 0.25f,
                Vector3.forward * 20f);
            var sample = new ProjectileSample(
                in handle,
                ProjectileArchetype.PistolBullet,
                in replayIdentity,
                in previous,
                in current,
                ageSeconds: 0.0125d,
                distanceMeters: 0.25f,
                simulationTickIndex: clock.TickIndex,
                isActive: true,
                despawnReason: ProjectileDespawnReason.None,
                processedColliderInstanceId: 0,
                hitFraction: 1f,
                visualRotation: Quaternion.identity,
                grenadeBounceCount: 0,
                grenadeDetonationConsumed: false);
            Assert.That(
                session.TryRegisterProjectile(
                    in sample,
                    out uint runtimeProjectileId,
                    out bool wasRegistered),
                Is.True);
            Assert.That(wasRegistered, Is.True);
            Assert.That(runtimeProjectileId, Is.EqualTo(1u));
            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId,
                    runtimeProjectileId,
                    clock.SimulationTimeSeconds,
                    clock.TickIndex,
                    out projectileTrack),
                Is.True);
            Assert.That(
                session.TryAppendProjectileSample(
                    runtimeProjectileId,
                    clock.SimulationTimeSeconds,
                    clock.TickIndex,
                    current.PositionMeters,
                    Quaternion.identity,
                    current.VelocityMetersPerSecond,
                    isActive: true),
                Is.True);

            SimulationTimestamp patchTimestamp =
                session.CreateObservedTimestamp(
                    clock.SimulationTimeSeconds,
                    clock.TickIndex,
                    PatchSeed);
            var patchDraft = new ReplayEventDraft(
                ReplayEventKind.DeformationPatch,
                in patchTimestamp,
                PatchSeed,
                stableTargetId: TargetId,
                stableSourceId: SourceId,
                impactKind: ImpactKind.Bullet,
                positionMeters: Vector3.forward * 3f,
                surfaceNormalOrDirection: Vector3.back,
                radiusMeters: 0.08f,
                magnitude: 0.02f,
                count: 12,
                secondaryCount: 1,
                geometryGeneration: 1L);
            Assert.That(
                session.TryAppend(
                    in patchDraft,
                    out ReplayEventRecord patchEvent),
                Is.True);
            var impactEffect = new ImpactEffectEvent(
                in patchTimestamp,
                TargetId,
                SourceId,
                ImpactKind.Bullet,
                stableEffectId: 2401,
                worldPointMeters: Vector3.forward * 3f,
                displacementDirectionWorld: Vector3.back,
                responseRadiusMeters: 0.08f,
                responseDepthMeters: 0.02f,
                affectedVertexCount: 12,
                contributingImpactCount: 1);
            Assert.That(
                session.TryAppendDeformationPatch(
                    in impactEffect,
                    SourceId,
                    geometryGeneration: 1L,
                    replaySequenceId: patchEvent.SequenceId),
                Is.True);
            Assert.That(
                session.TryGetDeformationTrack(
                    TargetId,
                    out deformationTrack),
                Is.True);
        }

        private static void AssertNoSequenceChange(
            TimelineRecorder recorder,
            int expectedEventCount,
            ulong expectedReplaySequence,
            ulong expectedClockSequence,
            SimulationMode expectedMode)
        {
            Assert.That(recorder.Session.Events.SimulationMode,
                Is.EqualTo(expectedMode));
            Assert.That(recorder.Session.Events.Count,
                Is.EqualTo(expectedEventCount));
            Assert.That(
                recorder.Session.Events.LastIssuedSequenceId,
                Is.EqualTo(expectedReplaySequence));
            Assert.That(
                ServiceBootstrap.Instance.SimulationClock
                    .LastIssuedSequenceId,
                Is.EqualTo(expectedClockSequence));
            Assert.That(recorder.Diagnostics.PendingEventCount, Is.Zero);
        }

        private static void AssertRetainedMemory(
            in ReplaySessionMemoryCounters expected,
            in ReplaySessionMemoryCounters actual)
        {
            Assert.That(actual.IsWithinBudget, Is.True);
            Assert.That(
                actual.EventStore.EventCapacity,
                Is.EqualTo(expected.EventStore.EventCapacity));
            Assert.That(
                actual.RuntimeIds.EstimatedCapacityPayloadBytes,
                Is.EqualTo(
                    expected.RuntimeIds
                        .EstimatedCapacityPayloadBytes));
            Assert.That(
                actual.ProjectileTrackAllocatedBytes,
                Is.EqualTo(expected.ProjectileTrackAllocatedBytes));
            Assert.That(
                actual.DeformationTrackAllocatedBytes,
                Is.EqualTo(expected.DeformationTrackAllocatedBytes));
            Assert.That(
                actual.EstimatedAllocatedBytes,
                Is.EqualTo(expected.EstimatedAllocatedBytes));
        }

        private static int GetFireCompletedSubscriberCount(
            WeaponController source)
        {
            FieldInfo eventField = typeof(WeaponController).GetField(
                "FireCompleted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(eventField, Is.Not.Null);
            var callback = eventField.GetValue(source) as Delegate;
            return callback != null
                ? callback.GetInvocationList().Length
                : 0;
        }

        private static void PublishFireCompleted(
            WeaponController source,
            in FireRequest fireRequest,
            in ProjectileHandle firstProjectile)
        {
            FieldInfo eventField = typeof(WeaponController).GetField(
                "FireCompleted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(eventField, Is.Not.Null);
            var callback =
                eventField.GetValue(source) as Action<WeaponFireResult>;
            Assert.That(callback, Is.Not.Null);
            var result = new WeaponFireResult(
                in fireRequest,
                WeaponFireRejection.None,
                spawnedProjectileCount: fireRequest.PelletCount,
                in firstProjectile);
            Assert.That(result.Accepted, Is.True);
            callback.Invoke(result);
        }

        private static ProjectileHandle SpawnTimelineProjectile(
            TimelineIntegrationFixture fixture,
            in ProjectileReplayIdentity replayIdentity)
        {
            ProjectileLaunchParameters launchParameters = default;
            var request = new ProjectileSpawnRequest(
                ProjectileArchetype.PistolBullet,
                Vector3.zero,
                Vector3.forward * 10f,
                null,
                in launchParameters,
                in replayIdentity);
            Assert.That(
                fixture.Pool.TrySpawn(
                    in request,
                    out ProjectileHandle handle,
                    out ProjectileSpawnFailure failure),
                Is.True,
                failure.ToString());
            Assert.That(
                failure,
                Is.EqualTo(ProjectileSpawnFailure.None));
            return handle;
        }

        private static int CountEvents(
            ReplayEventStore events,
            ReplayEventKind kind)
        {
            int count = 0;
            for (int index = 0; index < events.Count; index++)
            {
                if (events.TryGet(index, out ReplayEventRecord record) &&
                    record.Kind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool TryGetFirstDeformationEvent(
            ReplayEventStore events,
            ImpactKind impactKind,
            out ReplayEventRecord record)
        {
            for (int index = 0; index < events.Count; index++)
            {
                if (events.TryGet(index, out ReplayEventRecord candidate) &&
                    candidate.Kind == ReplayEventKind.DeformationPatch &&
                    candidate.ImpactKind == impactKind)
                {
                    record = candidate;
                    return true;
                }
            }

            record = default;
            return false;
        }

        private static bool TryGetFirstEvent(
            ReplayEventStore events,
            ReplayEventKind kind,
            out ReplayEventRecord record)
        {
            int index = FindEventIndex(events, kind, shotSequence: 0UL);
            return events.TryGet(index, out record);
        }

        private static int FindEventIndex(
            ReplayEventStore events,
            ReplayEventKind kind,
            ulong shotSequence)
        {
            for (int index = 0; index < events.Count; index++)
            {
                if (!events.TryGet(index, out ReplayEventRecord record) ||
                    record.Kind != kind ||
                    (shotSequence != 0UL &&
                     record.ShotSequence != shotSequence))
                {
                    continue;
                }

                return index;
            }

            return -1;
        }

        private static void DestroyAllBootstraps()
        {
            ServiceBootstrap[] bootstraps =
                Object.FindObjectsByType<ServiceBootstrap>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            for (int index = 0; index < bootstraps.Length; index++)
            {
                if (bootstraps[index] != null)
                {
                    Object.Destroy(bootstraps[index].gameObject);
                }
            }
        }

        private sealed class TimelineIntegrationFixture : IDisposable
        {
            private readonly GameObject poolObject;
            private readonly GameObject effectObject;
            private readonly GameObject visualTemplate;
            private bool disposed;

            public TimelineIntegrationFixture(
                SimulationClock clock,
                ProjectilePool pool,
                ExplosionService explosionService,
                TargetService targetService,
                TimelineRecorder recorder,
                GameObject poolObject,
                GameObject effectObject,
                GameObject visualTemplate)
            {
                Clock = clock;
                Pool = pool;
                ExplosionService = explosionService;
                TargetService = targetService;
                Recorder = recorder;
                this.poolObject = poolObject;
                this.effectObject = effectObject;
                this.visualTemplate = visualTemplate;
            }

            public SimulationClock Clock { get; }

            public ProjectilePool Pool { get; }

            public ExplosionService ExplosionService { get; }

            public TargetService TargetService { get; }

            public TimelineRecorder Recorder { get; }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                Recorder.Dispose();
                TargetService.Dispose();
                Pool.ShutdownOwned();
                ExplosionService.ShutdownOwned();
                if (!Clock.IsDisposed)
                {
                    Clock.Dispose();
                }

                if (poolObject != null)
                {
                    Object.Destroy(poolObject);
                }

                if (effectObject != null)
                {
                    Object.Destroy(effectObject);
                }

                if (visualTemplate != null)
                {
                    Object.Destroy(visualTemplate);
                }

                disposed = true;
            }
        }
    }
}
