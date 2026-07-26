using System;
using System.Reflection;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage25TimelineBackendTests
    {
        private const float VectorTolerance = 0.00001f;

        [Test]
        public void SameTimeEventsRetainRecorderSequenceOrder()
        {
            var store = new ReplayEventStore(
                historySeconds: 20d,
                initialCapacity: 2,
                maximumEventCount: 8);
            SimulationTimestamp timestamp =
                CreateTimestamp(4d, 240L, 17UL, 170017u);

            ReplayEventDraft weapon = CreateDraft(
                ReplayEventKind.WeaponFired,
                in timestamp,
                deterministicSeed: 101u,
                stableSourceId: 1701u,
                weaponId: 1701u);
            ReplayEventDraft spawn = CreateDraft(
                ReplayEventKind.ProjectileSpawn,
                in timestamp,
                deterministicSeed: 102u,
                stableProjectileId: 1u,
                stableSourceId: 1u);
            ReplayEventDraft sample = CreateDraft(
                ReplayEventKind.ProjectileSample,
                in timestamp,
                deterministicSeed: 103u,
                stableProjectileId: 1u,
                stableSourceId: 1u);

            Assert.That(
                store.TryAppend(in weapon, out ReplayEventRecord first),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(
                store.TryAppend(in spawn, out ReplayEventRecord second),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(
                store.TryAppend(in sample, out ReplayEventRecord third),
                Is.EqualTo(ReplayStoreWriteResult.Appended));

            Assert.That(first.SequenceId, Is.EqualTo(1UL));
            Assert.That(second.SequenceId, Is.EqualTo(2UL));
            Assert.That(third.SequenceId, Is.EqualTo(3UL));
            Assert.That(store.TryGet(0, out ReplayEventRecord orderedFirst), Is.True);
            Assert.That(store.TryGet(1, out ReplayEventRecord orderedSecond), Is.True);
            Assert.That(store.TryGet(2, out ReplayEventRecord orderedThird), Is.True);
            Assert.That(orderedFirst.Kind, Is.EqualTo(ReplayEventKind.WeaponFired));
            Assert.That(orderedSecond.Kind, Is.EqualTo(ReplayEventKind.ProjectileSpawn));
            Assert.That(orderedThird.Kind, Is.EqualTo(ReplayEventKind.ProjectileSample));
            Assert.That(orderedFirst.Timestamp.TimeSeconds, Is.EqualTo(4d));
            Assert.That(orderedSecond.Timestamp.TimeSeconds, Is.EqualTo(4d));
            Assert.That(orderedThird.Timestamp.TimeSeconds, Is.EqualTo(4d));
        }

        [Test]
        public void ProjectileTrackInterpolatesPositionRotationAndVelocity()
        {
            ProjectileTrack track = ProjectileTrack.Create(
                configuredHistorySeconds: 10d,
                configuredMaximumSamples: 16,
                initialCapacity: 2);
            Assert.That(track.TryBegin(7u, 1701u, 1d, 60L), Is.True);
            Assert.That(
                track.TryAddSample(
                    1d,
                    60L,
                    Vector3.zero,
                    Quaternion.identity,
                    new Vector3(2f, 0f, 0f),
                    isActive: true),
                Is.True);
            Assert.That(
                track.TryAddSample(
                    3d,
                    180L,
                    new Vector3(10f, 4f, -2f),
                    Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(6f, 2f, -2f),
                    isActive: true),
                Is.True);

            Assert.That(track.TryEvaluate(2d, out ProjectileTrackState state), Is.True);
            AssertVectorApproximately(
                new Vector3(5f, 2f, -1f),
                state.PositionMeters);
            AssertVectorApproximately(
                new Vector3(4f, 1f, -1f),
                state.VelocityMetersPerSecond);
            Assert.That(
                Quaternion.Angle(
                    Quaternion.Euler(0f, 45f, 0f),
                    state.Rotation),
                Is.LessThan(0.001f));
            Assert.That(state.InterpolationFactor, Is.EqualTo(0.5f).Within(0.000001f));
            Assert.That(state.LowerTickIndex, Is.EqualTo(60L));
            Assert.That(state.UpperTickIndex, Is.EqualTo(180L));
            Assert.That(state.IsActive, Is.True);
        }

        [Test]
        public void ProjectileVisibilityUsesInclusiveSpawnAndExclusiveDespawn()
        {
            ProjectileTrack track = ProjectileTrack.Create(
                configuredHistorySeconds: 10d,
                configuredMaximumSamples: 8,
                initialCapacity: 2);
            Assert.That(track.TryBegin(3u, 1701u, 10d, 100L), Is.True);
            Assert.That(
                track.TryAddSample(
                    10d,
                    100L,
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.forward,
                    isActive: true),
                Is.True);
            Assert.That(
                track.TryAddSample(
                    12d,
                    120L,
                    Vector3.forward * 2f,
                    Quaternion.identity,
                    Vector3.forward,
                    isActive: false),
                Is.True);
            Assert.That(track.TryEnd(12d, 120L), Is.True);

            Assert.That(track.IsVisibleAt(9.999d), Is.False);
            Assert.That(track.IsVisibleAt(10d), Is.True);
            Assert.That(track.IsVisibleAt(11.999d), Is.True);
            Assert.That(track.IsVisibleAt(12d), Is.False);
            Assert.That(track.IsVisibleAt(12.001d), Is.False);
            Assert.That(track.TryEvaluate(9.999d, out _), Is.False);
            Assert.That(track.TryEvaluate(10d, out ProjectileTrackState spawn), Is.True);
            Assert.That(spawn.IsActive, Is.True);
            Assert.That(track.TryEvaluate(12d, out _), Is.False);
        }

        [Test]
        public void ProjectileTrackEvictsByHistoryAndCapacityAndClearRetainsStorage()
        {
            ProjectileTrack historyTrack = ProjectileTrack.Create(
                configuredHistorySeconds: 0.1d,
                configuredMaximumSamples: 8,
                initialCapacity: 2);
            Assert.That(historyTrack.TryBegin(1u, 91u, 0d, 0L), Is.True);
            AddSimpleSample(historyTrack, 0d, 0L);
            AddSimpleSample(historyTrack, 0.05d, 1L);
            AddSimpleSample(historyTrack, 0.11d, 2L);

            Assert.That(historyTrack.Count, Is.EqualTo(2));
            Assert.That(historyTrack.DroppedSampleCount, Is.EqualTo(1L));
            Assert.That(
                historyTrack.TryGetSample(0, out ProjectileTrackSample oldestRetained),
                Is.True);
            Assert.That(oldestRetained.TimeSeconds, Is.EqualTo(0.05d));

            ProjectileTrack capacityTrack = ProjectileTrack.Create(
                configuredHistorySeconds: 30d,
                configuredMaximumSamples: 3,
                initialCapacity: 1);
            Assert.That(capacityTrack.TryBegin(2u, 92u, 0d, 0L), Is.True);
            AddSimpleSample(capacityTrack, 0d, 0L);
            AddSimpleSample(capacityTrack, 0.01d, 1L);
            AddSimpleSample(capacityTrack, 0.02d, 2L);
            AddSimpleSample(capacityTrack, 0.03d, 3L);

            Assert.That(capacityTrack.Count, Is.EqualTo(3));
            Assert.That(capacityTrack.Capacity, Is.EqualTo(3));
            Assert.That(capacityTrack.DroppedSampleCount, Is.EqualTo(1L));
            Assert.That(
                capacityTrack.TryGetSample(0, out ProjectileTrackSample capacityOldest),
                Is.True);
            Assert.That(capacityOldest.TimeSeconds, Is.EqualTo(0.01d));

            int warmedCapacity = capacityTrack.Capacity;
            long warmedBytes = capacityTrack.ConservativeAllocatedBytes;
            capacityTrack.Clear();

            Assert.That(capacityTrack.Count, Is.Zero);
            Assert.That(capacityTrack.HasIdentity, Is.False);
            Assert.That(capacityTrack.HasSpawn, Is.False);
            Assert.That(capacityTrack.HasDespawn, Is.False);
            Assert.That(capacityTrack.DroppedSampleCount, Is.Zero);
            Assert.That(capacityTrack.Capacity, Is.EqualTo(warmedCapacity));
            Assert.That(
                capacityTrack.ConservativeAllocatedBytes,
                Is.EqualTo(warmedBytes));
        }

        [Test]
        public void EventStoreRejectsReplayModesAndReplayOriginWithoutConsumingSequence()
        {
            var store = new ReplayEventStore(
                historySeconds: 20d,
                initialCapacity: 2,
                maximumEventCount: 8);
            SimulationTimestamp timestamp =
                CreateTimestamp(1d, 60L, 5UL, 55u);
            ReplayEventDraft live = CreateDraft(
                ReplayEventKind.ProjectileSample,
                in timestamp,
                deterministicSeed: 55u,
                stableProjectileId: 1u,
                stableSourceId: 1u);

            Assert.That(store.SetSimulationMode(SimulationMode.Playback), Is.True);
            Assert.That(
                store.TryAppend(in live, out _),
                Is.EqualTo(ReplayStoreWriteResult.ReplayModeRejected));
            Assert.That(store.LastIssuedSequenceId, Is.Zero);
            Assert.That(store.Count, Is.Zero);

            Assert.That(store.SetSimulationMode(SimulationMode.Scrubbing), Is.True);
            Assert.That(
                store.TryAppend(in live, out _),
                Is.EqualTo(ReplayStoreWriteResult.ReplayModeRejected));
            Assert.That(store.LastIssuedSequenceId, Is.Zero);
            Assert.That(store.Count, Is.Zero);

            Assert.That(store.SetSimulationMode(SimulationMode.LiveRecording), Is.True);
            ReplayEventDraft replayGenerated = CreateDraft(
                ReplayEventKind.ProjectileSample,
                in timestamp,
                deterministicSeed: 55u,
                stableProjectileId: 1u,
                stableSourceId: 1u,
                origin: ReplayEventOrigin.ReplayGenerated);
            Assert.That(
                store.TryAppend(in replayGenerated, out _),
                Is.EqualTo(ReplayStoreWriteResult.ReplayGeneratedRejected));
            Assert.That(store.LastIssuedSequenceId, Is.Zero);
            Assert.That(store.Count, Is.Zero);

            Assert.That(
                store.TryAppend(in live, out ReplayEventRecord accepted),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(accepted.SequenceId, Is.EqualTo(1UL));
        }

        [TestCase(SimulationMode.Playback)]
        [TestCase(SimulationMode.Scrubbing)]
        public void ReplayModesBlockAllSessionOwnedMutationPaths(
            SimulationMode replayMode)
        {
            ReplaySession session = CreateSmallSession(
                historySeconds: 20d,
                maximumProjectileTracks: 2,
                maximumDeformationTracks: 2);
            Assert.That(
                session.BeginInitial(
                    1u,
                    250025u,
                    0d,
                    0L,
                    "Mode lock"),
                Is.True);

            ProjectileSample firstSample = CreateProjectileSample(
                projectileId: 1u,
                activationId: 101u,
                shotSequence: 1UL,
                pelletSeed: 10101u);
            Assert.That(
                session.TryRegisterProjectile(
                    in firstSample,
                    out uint runtimeProjectileId,
                    out bool wasRegistered),
                Is.True);
            Assert.That(wasRegistered, Is.True);
            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId,
                    stableSourceId: 101u,
                    spawnTimeSeconds: 0d,
                    spawnTickIndex: 0L,
                    out ProjectileTrack projectileTrack),
                Is.True);
            Assert.That(
                session.TryAppendProjectileSample(
                    runtimeProjectileId,
                    0d,
                    0L,
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.forward,
                    isActive: true),
                Is.True);

            ImpactEffectEvent firstDeformation =
                CreateImpactEffectEvent(
                    targetId: 2201u,
                    sourceId: 101u,
                    timeSeconds: 0.05d,
                    tickIndex: 1L,
                    sequenceId: 2UL,
                    deterministicSeed: 20202u);
            Assert.That(
                session.TryAppendDeformationPatch(
                    in firstDeformation,
                    stableSourceId: 101u,
                    geometryGeneration: 1L,
                    replaySequenceId: 2UL),
                Is.True);
            Assert.That(
                session.TryGetDeformationTrack(
                    2201u,
                    out DeformationTrack deformationTrack),
                Is.True);

            int eventCount = session.Events.Count;
            ulong eventHash = session.CalculateEventHash();
            uint sessionId = session.SessionId;
            uint sessionSeed = session.SessionSeed;
            string label = session.Label;
            int runtimeIdCount = session.RuntimeIds.ProjectileCount;
            int projectileSampleCount = projectileTrack.Count;
            int deformationPatchCount = deformationTrack.Count;

            session.SetSimulationMode(replayMode);

            ProjectileSample secondSample = CreateProjectileSample(
                projectileId: 2u,
                activationId: 102u,
                shotSequence: 2UL,
                pelletSeed: 10202u);
            Assert.That(
                session.TryRegisterProjectile(
                    in secondSample,
                    out _,
                    out _),
                Is.False);
            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId: 2u,
                    stableSourceId: 102u,
                    spawnTimeSeconds: 0.1d,
                    spawnTickIndex: 1L,
                    out _),
                Is.False);
            Assert.That(
                session.TryAppendProjectileSample(
                    runtimeProjectileId,
                    0.1d,
                    1L,
                    Vector3.forward,
                    Quaternion.identity,
                    Vector3.forward,
                    isActive: true),
                Is.False);
            Assert.That(
                session.TryEndProjectileTrack(
                    runtimeProjectileId,
                    0.1d,
                    1L),
                Is.False);

            ImpactEffectEvent secondDeformation =
                CreateImpactEffectEvent(
                    targetId: 2202u,
                    sourceId: 102u,
                    timeSeconds: 0.1d,
                    tickIndex: 1L,
                    sequenceId: 3UL,
                    deterministicSeed: 30303u);
            Assert.That(
                session.TryAppendDeformationPatch(
                    in secondDeformation,
                    stableSourceId: 102u,
                    geometryGeneration: 1L,
                    replaySequenceId: 3UL),
                Is.False);

            SimulationTimestamp attemptedTimestamp =
                CreateTimestamp(0.1d, 1L, 4UL, 40404u);
            ReplayEventDraft attemptedEvent = CreateDraft(
                ReplayEventKind.ProjectileSample,
                in attemptedTimestamp,
                deterministicSeed: 40404u,
                stableProjectileId: 2u,
                stableSourceId: 2u);
            Assert.That(
                session.TryAppend(in attemptedEvent, out _),
                Is.False);
            Assert.That(
                session.CreateObservedTimestamp(0.1d, 1L, 50505u),
                Is.EqualTo(default(SimulationTimestamp)));
            Assert.That(
                session.ClearAndBeginNew(
                    ReplaySessionChangeReason.ExplicitClear,
                    0.2d,
                    2L,
                    "Forbidden"),
                Is.False);
            Assert.That(
                session.End(
                    ReplaySessionChangeReason.BootstrapShutdown,
                    0.2d,
                    2L),
                Is.False);
            Assert.That(session.Events.PruneBefore(100d), Is.Zero);
            Assert.That(session.Events.Clear(), Is.False);

            Assert.That(session.IsActive, Is.True);
            Assert.That(session.SessionId, Is.EqualTo(sessionId));
            Assert.That(session.SessionSeed, Is.EqualTo(sessionSeed));
            Assert.That(session.Label, Is.EqualTo(label));
            Assert.That(session.Events.Count, Is.EqualTo(eventCount));
            Assert.That(session.CalculateEventHash(), Is.EqualTo(eventHash));
            Assert.That(
                session.RuntimeIds.ProjectileCount,
                Is.EqualTo(runtimeIdCount));
            Assert.That(session.ProjectileTrackCount, Is.EqualTo(1));
            Assert.That(projectileTrack.Count, Is.EqualTo(projectileSampleCount));
            Assert.That(projectileTrack.HasDespawn, Is.False);
            Assert.That(session.DeformationTrackCount, Is.EqualTo(1));
            Assert.That(
                deformationTrack.Count,
                Is.EqualTo(deformationPatchCount));
            Assert.That(
                session.TryGetProjectileTrack(
                    runtimeProjectileId,
                    out ProjectileTrack readableProjectile),
                Is.True);
            Assert.That(readableProjectile, Is.SameAs(projectileTrack));
            Assert.That(
                session.TryGetDeformationTrack(
                    2201u,
                    out DeformationTrack readableDeformation),
                Is.True);
            Assert.That(readableDeformation, Is.SameAs(deformationTrack));
            Assert.That(
                session.ExportDebugJson(),
                Does.Contain("\"sessionId\":1"));

            session.SetSimulationMode(SimulationMode.LiveRecording);
            SimulationTimestamp nextObserved =
                session.CreateObservedTimestamp(0.2d, 2L, 60606u);
            Assert.That(nextObserved.IsClockIssued, Is.True);
            Assert.That(
                nextObserved.SequenceId,
                Is.EqualTo(0x8000000000000002UL));

            int teardownEventCount = session.Events.Count;
            ulong teardownEventHash = session.CalculateEventHash();
            session.SetSimulationMode(replayMode);
            session.StopWithoutBoundary(
                ReplaySessionChangeReason.BootstrapShutdown);
            Assert.That(session.IsActive, Is.False);
            Assert.That(session.Events.Count, Is.EqualTo(teardownEventCount));
            Assert.That(
                session.CalculateEventHash(),
                Is.EqualTo(teardownEventHash));
        }

        [Test]
        public void IdenticalInputSequenceProducesEqualNonZeroHashAndChangedInputDiffers()
        {
            var first = new ReplayEventStore(20d, 2, 16);
            var repeated = new ReplayEventStore(20d, 2, 16);
            var changed = new ReplayEventStore(20d, 2, 16);

            AppendDeterministicSequence(first, terminalMagnitude: 42f);
            AppendDeterministicSequence(repeated, terminalMagnitude: 42f);
            AppendDeterministicSequence(changed, terminalMagnitude: 42.5f);

            ulong firstHash = first.CalculateEventHash();
            ulong repeatedHash = repeated.CalculateEventHash();
            ulong changedHash = changed.CalculateEventHash();
            Assert.That(firstHash, Is.Not.Zero);
            Assert.That(repeatedHash, Is.EqualTo(firstHash));
            Assert.That(changedHash, Is.Not.EqualTo(firstHash));
        }

        [Test]
        public void EventHashIncludesTimestampDeterministicSeed()
        {
            var first = new ReplayEventStore(20d, 1, 4);
            var changedTimestampSeed = new ReplayEventStore(20d, 1, 4);
            SimulationTimestamp firstTimestamp =
                CreateTimestamp(1d, 10L, 1UL, 111u);
            SimulationTimestamp changedTimestamp =
                CreateTimestamp(1d, 10L, 1UL, 222u);
            ReplayEventDraft firstDraft = CreateDraft(
                ReplayEventKind.WeaponFired,
                in firstTimestamp,
                deterministicSeed: 333u,
                stableSourceId: 1701u,
                weaponId: 1701u);
            ReplayEventDraft changedDraft = CreateDraft(
                ReplayEventKind.WeaponFired,
                in changedTimestamp,
                deterministicSeed: 333u,
                stableSourceId: 1701u,
                weaponId: 1701u);

            Assert.That(
                first.TryAppend(in firstDraft, out _),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(
                changedTimestampSeed.TryAppend(in changedDraft, out _),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(
                changedTimestampSeed.CalculateEventHash(),
                Is.Not.EqualTo(first.CalculateEventHash()));
            string json = changedTimestampSeed.ExportDebugJson(
                sessionId: 1u,
                sessionSeed: 999u,
                label: "Timestamp seed");
            Assert.That(json, Does.Contain("\"sourceSeed\":222"));
            Assert.That(json, Does.Contain("\"seed\":333"));
        }

        [Test]
        public void RuntimeIdRegistryIsIdempotentAndResetStartsNewGeneration()
        {
            var registry = new RuntimeIdRegistry(
                initialProjectileCapacity: 1,
                maximumProjectileCount: 8,
                initialAuthoredCapacity: 1,
                maximumAuthoredCountPerDomain: 8);
            var handle = new ProjectileHandle(
                projectileId: 1u,
                poolSlotId: 1,
                activationId: 77u,
                activationSequence: 3u);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    weaponId: 1702u,
                    shotSequence: 9UL,
                    pelletIndex: 2,
                    pelletSeed: 991u,
                    out ProjectileReplayIdentity identity),
                Is.True);

            Assert.That(
                registry.TryGetOrRegisterProjectile(
                    in handle,
                    in identity,
                    out uint firstRuntimeId,
                    out bool firstWasRegistered),
                Is.True);
            Assert.That(firstWasRegistered, Is.True);
            Assert.That(firstRuntimeId, Is.EqualTo(1u));
            Assert.That(
                registry.TryGetOrRegisterProjectile(
                    in handle,
                    in identity,
                    out uint repeatedRuntimeId,
                    out bool repeatedWasRegistered),
                Is.True);
            Assert.That(repeatedWasRegistered, Is.False);
            Assert.That(repeatedRuntimeId, Is.EqualTo(firstRuntimeId));

            const uint SharedNumericId = 17017u;
            Assert.That(
                registry.TryRegisterTargetId(SharedNumericId, out uint targetId),
                Is.True);
            Assert.That(
                registry.TryRegisterWeaponId(SharedNumericId, out uint weaponId),
                Is.True);
            Assert.That(
                registry.TryRegisterSourceId(SharedNumericId, out uint sourceId),
                Is.True);
            Assert.That(targetId, Is.EqualTo(SharedNumericId));
            Assert.That(weaponId, Is.EqualTo(SharedNumericId));
            Assert.That(sourceId, Is.EqualTo(SharedNumericId));
            Assert.That(registry.TargetCount, Is.EqualTo(1));
            Assert.That(registry.WeaponCount, Is.EqualTo(1));
            Assert.That(registry.SourceCount, Is.EqualTo(1));

            RuntimeIdRegistryMemoryCounters warmed = registry.MemoryCounters;
            ulong priorGeneration = registry.SessionGeneration;
            registry.ResetForNewSession();
            Assert.That(registry.SessionGeneration, Is.EqualTo(priorGeneration + 1UL));
            Assert.That(registry.ProjectileCount, Is.Zero);
            Assert.That(registry.TargetCount, Is.Zero);
            Assert.That(registry.WeaponCount, Is.Zero);
            Assert.That(registry.SourceCount, Is.Zero);
            Assert.That(
                registry.MemoryCounters.EstimatedCapacityPayloadBytes,
                Is.EqualTo(warmed.EstimatedCapacityPayloadBytes));

            Assert.That(
                registry.TryGetOrRegisterProjectile(
                    in handle,
                    in identity,
                    out uint newGenerationRuntimeId,
                    out bool newGenerationRegistered),
                Is.True);
            Assert.That(newGenerationRegistered, Is.True);
            Assert.That(newGenerationRuntimeId, Is.EqualTo(1u));
            AssertNoUnityObjectOrInstanceIdRegistrySurface();
        }

        [Test]
        public void RepeatedSessionClearAndReuseDoesNotGrowAfterWarmup()
        {
            var session = new ReplaySession(
                fixedTickSeconds: 0.1d,
                historySeconds: 2d,
                memoryBudgetMiB: 8,
                maximumEventCount: 1024,
                maximumProjectileTracks: 1,
                maximumDeformationTracks: 1,
                initialProjectileTrackCapacity: 1,
                initialDeformationTrackCapacity: 1);
            Assert.That(
                session.BeginInitial(
                    initialSessionId: 1u,
                    deterministicSeed: 250025u,
                    timeSeconds: 0d,
                    tickIndex: 0L,
                    sessionLabel: "Stage 25 memory"),
                Is.True);

            PopulateSessionTrack(session, 0d, 0L);
            ReplaySessionMemoryCounters warmed = session.MemoryCounters;
            Assert.That(warmed.ProjectileTrackCount, Is.EqualTo(1));
            Assert.That(warmed.ProjectileSampleCount, Is.EqualTo(20));
            Assert.That(warmed.IsWithinBudget, Is.True);

            for (int cycle = 1; cycle <= 3; cycle++)
            {
                double baseTime = cycle * 3d;
                long baseTick = cycle * 30L;
                Assert.That(
                    session.ClearAndBeginNew(
                        ReplaySessionChangeReason.ExplicitClear,
                        baseTime,
                        baseTick,
                        "Stage 25 memory"),
                    Is.True);
                PopulateSessionTrack(session, baseTime, baseTick);
                ReplaySessionMemoryCounters current = session.MemoryCounters;
                Assert.That(current.ProjectileTrackCount, Is.EqualTo(1));
                Assert.That(current.ProjectileSampleCount, Is.EqualTo(20));
                Assert.That(
                    current.EstimatedAllocatedBytes,
                    Is.EqualTo(warmed.EstimatedAllocatedBytes));
                Assert.That(
                    current.EventStore.EventCapacity,
                    Is.EqualTo(warmed.EventStore.EventCapacity));
                Assert.That(
                    current.RuntimeIds.EstimatedCapacityPayloadBytes,
                    Is.EqualTo(warmed.RuntimeIds.EstimatedCapacityPayloadBytes));
                Assert.That(current.IsWithinBudget, Is.True);
            }
        }

        [Test]
        public void DebugJsonContainsMetadataWithoutVertexSnapshotPayload()
        {
            var session = new ReplaySession(
                fixedTickSeconds: 0.1d,
                historySeconds: 2d,
                memoryBudgetMiB: 8,
                maximumEventCount: 1024,
                maximumProjectileTracks: 1,
                maximumDeformationTracks: 1,
                initialProjectileTrackCapacity: 1,
                initialDeformationTrackCapacity: 1);
            Assert.That(
                session.BeginInitial(
                    initialSessionId: 25u,
                    deterministicSeed: 250025u,
                    timeSeconds: 0d,
                    tickIndex: 0L,
                    sessionLabel: "Stage 25 debug"),
                Is.True);
            SimulationTimestamp timestamp =
                CreateTimestamp(0.1d, 1L, 7UL, 7007u);
            ReplayEventDraft sample = CreateDraft(
                ReplayEventKind.ProjectileSample,
                in timestamp,
                deterministicSeed: 7007u,
                stableProjectileId: 1u,
                stableSourceId: 1u,
                positionMeters: new Vector3(1f, 2f, 3f),
                magnitude: 0.25f);
            Assert.That(session.TryAppend(in sample, out _), Is.True);

            string json = session.ExportDebugJson();
            Assert.That(
                json,
                Does.Contain("\"format\":\"impact-lab-timeline-1\""));
            Assert.That(json, Does.Contain("\"sessionId\":25"));
            Assert.That(json, Does.Contain("\"sessionSeed\":250025"));
            Assert.That(json, Does.Contain("\"historySeconds\":2"));
            Assert.That(json, Does.Contain("\"eventCount\":2"));
            Assert.That(json, Does.Contain("\"eventHash\":\""));
            Assert.That(
                json,
                Does.Contain("\"containsVertexSnapshots\":false"));
            Assert.That(json, Does.Contain("\"type\":\"ProjectileSample\""));
            Assert.That(json, Does.Not.Contain("\"vertices\":"));
            Assert.That(json, Does.Not.Contain("\"vertexData\":"));
            Assert.That(json, Does.Not.Contain("\"vertexSnapshots\":["));
        }

        [Test]
        public void EndedSessionRejectsSecondInitialStartWithoutChangingState()
        {
            ReplaySession session = CreateSmallSession();
            Assert.That(
                session.BeginInitial(
                    7u,
                    70707u,
                    0d,
                    0L,
                    "First session"),
                Is.True);
            Assert.That(
                session.End(
                    ReplaySessionChangeReason.BootstrapShutdown,
                    1d,
                    10L),
                Is.True);

            int eventCount = session.Events.Count;
            ulong eventHash = session.CalculateEventHash();
            uint sessionId = session.SessionId;
            uint sessionSeed = session.SessionSeed;
            string label = session.Label;
            ReplaySessionSummary summary = session.LastCompletedSummary;

            Assert.That(
                session.BeginInitial(
                    8u,
                    80808u,
                    2d,
                    20L,
                    "Must not replace"),
                Is.False);

            Assert.That(session.IsActive, Is.False);
            Assert.That(session.SessionId, Is.EqualTo(sessionId));
            Assert.That(session.SessionSeed, Is.EqualTo(sessionSeed));
            Assert.That(session.Label, Is.EqualTo(label));
            Assert.That(session.Events.Count, Is.EqualTo(eventCount));
            Assert.That(session.CalculateEventHash(), Is.EqualTo(eventHash));
            Assert.That(session.HasLastCompletedSummary, Is.True);
            Assert.That(
                session.LastCompletedSummary.SessionId,
                Is.EqualTo(summary.SessionId));
            Assert.That(
                session.LastCompletedSummary.EventHash,
                Is.EqualTo(summary.EventHash));
        }

        [Test]
        public void ProjectileTrackLimitRetainsCompletedTrackInsideHistoryWindow()
        {
            ReplaySession session = CreateSmallSession(
                historySeconds: 20d,
                maximumProjectileTracks: 1,
                maximumDeformationTracks: 1);
            Assert.That(
                session.BeginInitial(
                    1u,
                    250025u,
                    0d,
                    0L,
                    "Track retention"),
                Is.True);
            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId: 1u,
                    stableSourceId: 101u,
                    spawnTimeSeconds: 0d,
                    spawnTickIndex: 0L,
                    out ProjectileTrack retained),
                Is.True);
            Assert.That(
                session.TryEndProjectileTrack(
                    runtimeProjectileId: 1u,
                    despawnTimeSeconds: 1d,
                    despawnTickIndex: 10L),
                Is.True);

            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId: 2u,
                    stableSourceId: 102u,
                    spawnTimeSeconds: 2d,
                    spawnTickIndex: 20L,
                    out _),
                Is.False);
            Assert.That(
                session.RejectedProjectileTrackAcquireCount,
                Is.EqualTo(1L));
            Assert.That(
                session.TryGetProjectileTrack(1u, out ProjectileTrack stillRetained),
                Is.True);
            Assert.That(stillRetained, Is.SameAs(retained));
            Assert.That(stillRetained.HasDespawn, Is.True);
            Assert.That(session.TryGetProjectileTrack(2u, out _), Is.False);

            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId: 2u,
                    stableSourceId: 102u,
                    spawnTimeSeconds: 21.001d,
                    spawnTickIndex: 211L,
                    out ProjectileTrack recycled),
                Is.True);
            Assert.That(recycled, Is.SameAs(retained));
            Assert.That(recycled.RuntimeProjectileId, Is.EqualTo(2u));
            Assert.That(session.TryGetProjectileTrack(1u, out _), Is.False);
            Assert.That(
                session.RejectedProjectileTrackAcquireCount,
                Is.EqualTo(1L));

            Assert.That(
                session.ClearAndBeginNew(
                    ReplaySessionChangeReason.ExplicitClear,
                    22d,
                    220L,
                    "Counter reset"),
                Is.True);
            Assert.That(
                session.RejectedProjectileTrackAcquireCount,
                Is.Zero);
        }

        [Test]
        public void ReplaySessionConstructorValidatesTrackCompatibleBounds()
        {
            ArgumentOutOfRangeException shortHistory =
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => CreateSmallSession(historySeconds: 0.099d));
            Assert.That(
                shortHistory.ParamName,
                Is.EqualTo("historySeconds"));

            ArgumentOutOfRangeException excessiveSampleRate =
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new ReplaySession(
                        fixedTickSeconds: 0.0001d,
                        historySeconds: 30d,
                        memoryBudgetMiB: 8,
                        maximumEventCount: 1024,
                        maximumProjectileTracks: 1,
                        maximumDeformationTracks: 1,
                        initialProjectileTrackCapacity: 0,
                        initialDeformationTrackCapacity: 0));
            Assert.That(
                excessiveSampleRate.ParamName,
                Is.EqualTo("fixedTickSeconds"));

            ArgumentOutOfRangeException projectilePrewarm =
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new ReplaySession(
                        fixedTickSeconds: 0.1d,
                        historySeconds: 20d,
                        memoryBudgetMiB: 8,
                        maximumEventCount: 1024,
                        maximumProjectileTracks: 1,
                        maximumDeformationTracks: 1,
                        initialProjectileTrackCapacity: 2,
                        initialDeformationTrackCapacity: 0));
            Assert.That(
                projectilePrewarm.ParamName,
                Is.EqualTo("initialProjectileTrackCapacity"));

            ArgumentOutOfRangeException deformationPrewarm =
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new ReplaySession(
                        fixedTickSeconds: 0.1d,
                        historySeconds: 20d,
                        memoryBudgetMiB: 8,
                        maximumEventCount: 1024,
                        maximumProjectileTracks: 1,
                        maximumDeformationTracks: 1,
                        initialProjectileTrackCapacity: 0,
                        initialDeformationTrackCapacity: 2));
            Assert.That(
                deformationPrewarm.ParamName,
                Is.EqualTo("initialDeformationTrackCapacity"));

            ReplaySession minimumHistory = CreateSmallSession(
                historySeconds: ProjectileTrack.MinimumHistorySeconds);
            Assert.That(
                minimumHistory.HistorySeconds,
                Is.EqualTo(ProjectileTrack.MinimumHistorySeconds));
            Assert.That(
                minimumHistory.BeginInitial(
                    1u,
                    10101u,
                    0d,
                    0L),
                Is.True);
            Assert.That(
                minimumHistory.TryBeginProjectileTrack(
                    1u,
                    1u,
                    0d,
                    0L,
                    out ProjectileTrack prewarmedTrack),
                Is.True);
            Assert.That(
                prewarmedTrack.MaximumSamples,
                Is.GreaterThanOrEqualTo(8));
            Assert.That(
                prewarmedTrack.MaximumSamples,
                Is.LessThanOrEqualTo(
                    ProjectileTrack.MaximumMaximumSamples));
        }

        [Test]
        public void SessionOwnedMutableStoresAreNotPubliclyExposed()
        {
            PropertyInfo runtimeIds = typeof(ReplaySession).GetProperty(
                "RuntimeIds",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(runtimeIds, Is.Not.Null);
            MethodInfo runtimeIdsGetter =
                runtimeIds.GetGetMethod(nonPublic: true);
            Assert.That(runtimeIdsGetter, Is.Not.Null);
            Assert.That(runtimeIdsGetter.IsPublic, Is.False);

            MethodInfo deformationTrackLookup =
                typeof(ReplaySession).GetMethod(
                    "TryGetDeformationTrack",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(deformationTrackLookup, Is.Not.Null);
            Assert.That(deformationTrackLookup.IsPublic, Is.False);

            string[] sessionLifecycleMutationMethods =
            {
                "BeginInitial",
                "ClearAndBeginNew",
                "End"
            };
            for (int index = 0;
                 index < sessionLifecycleMutationMethods.Length;
                 index++)
            {
                MethodInfo mutation = typeof(ReplaySession).GetMethod(
                    sessionLifecycleMutationMethods[index],
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(
                    mutation,
                    Is.Not.Null,
                    sessionLifecycleMutationMethods[index]);
                Assert.That(
                    mutation.IsPublic,
                    Is.False,
                    sessionLifecycleMutationMethods[index]);
            }

            string[] eventStoreMutationMethods =
            {
                "SetSimulationMode",
                "PruneBefore",
                "Clear"
            };
            for (int index = 0;
                 index < eventStoreMutationMethods.Length;
                 index++)
            {
                MethodInfo mutation = typeof(ReplayEventStore).GetMethod(
                    eventStoreMutationMethods[index],
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(
                    mutation,
                    Is.Not.Null,
                    eventStoreMutationMethods[index]);
                Assert.That(
                    mutation.IsPublic,
                    Is.False,
                    eventStoreMutationMethods[index]);
            }

            MethodInfo[] deformationTrackMethods =
                typeof(DeformationTrack).GetMethods(
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);
            int deformationMutationCount = 0;
            for (int index = 0;
                 index < deformationTrackMethods.Length;
                 index++)
            {
                MethodInfo method = deformationTrackMethods[index];
                if (method.Name != "TryAppend" &&
                    method.Name != "Clear" &&
                    method.Name != "ResetForReuse")
                {
                    continue;
                }

                deformationMutationCount++;
                Assert.That(method.IsPublic, Is.False, method.Name);
            }

            Assert.That(deformationMutationCount, Is.EqualTo(4));
            MethodInfo publicClear =
                typeof(TimelineRecorder).GetMethod(
                    "ClearAndBeginNewSession",
                    BindingFlags.Instance | BindingFlags.Public);
            Assert.That(publicClear, Is.Not.Null);
        }

        private static void PopulateSessionTrack(
            ReplaySession session,
            double baseTime,
            long baseTick)
        {
            Assert.That(
                session.TryBeginProjectileTrack(
                    runtimeProjectileId: 1u,
                    stableSourceId: 1701u,
                    spawnTimeSeconds: baseTime,
                    spawnTickIndex: baseTick,
                    out ProjectileTrack track),
                Is.True);
            Assert.That(track, Is.Not.Null);
            for (int sampleIndex = 0; sampleIndex < 20; sampleIndex++)
            {
                double sampleTime = baseTime + (sampleIndex * 0.1d);
                long sampleTick = baseTick + sampleIndex;
                Assert.That(
                    session.TryAppendProjectileSample(
                        runtimeProjectileId: 1u,
                        timeSeconds: sampleTime,
                        tickIndex: sampleTick,
                        positionMeters: new Vector3(sampleIndex, 0f, 0f),
                        rotation: Quaternion.identity,
                        velocityMetersPerSecond: Vector3.right,
                        isActive: true),
                    Is.True);
            }

            Assert.That(
                session.TryEndProjectileTrack(
                    runtimeProjectileId: 1u,
                    despawnTimeSeconds: baseTime + 2d,
                    despawnTickIndex: baseTick + 20L),
                Is.True);
        }

        private static ReplaySession CreateSmallSession(
            double historySeconds = 20d,
            int maximumProjectileTracks = 1,
            int maximumDeformationTracks = 1)
        {
            return new ReplaySession(
                fixedTickSeconds: 0.1d,
                historySeconds: historySeconds,
                memoryBudgetMiB: 8,
                maximumEventCount: 1024,
                maximumProjectileTracks: maximumProjectileTracks,
                maximumDeformationTracks: maximumDeformationTracks,
                initialProjectileTrackCapacity: 0,
                initialDeformationTrackCapacity: 0);
        }

        private static ProjectileSample CreateProjectileSample(
            uint projectileId,
            uint activationId,
            ulong shotSequence,
            uint pelletSeed)
        {
            var handle = new ProjectileHandle(
                projectileId: projectileId,
                poolSlotId: (int)projectileId,
                activationId: activationId,
                activationSequence: 1u);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    weaponId: 1701u,
                    shotSequence: shotSequence,
                    pelletIndex: 0,
                    pelletSeed: pelletSeed,
                    out ProjectileReplayIdentity replayIdentity),
                Is.True);
            var previous = new ProjectileKinematicState(
                Vector3.zero,
                Vector3.forward);
            var current = new ProjectileKinematicState(
                Vector3.forward,
                Vector3.forward);
            return new ProjectileSample(
                in handle,
                ProjectileArchetype.PistolBullet,
                in replayIdentity,
                in previous,
                in current,
                ageSeconds: 0.1d,
                distanceMeters: 1f,
                simulationTickIndex: 1L,
                isActive: true,
                despawnReason: ProjectileDespawnReason.None,
                processedColliderInstanceId: 0,
                hitFraction: 0f,
                visualRotation: Quaternion.identity,
                grenadeBounceCount: 0,
                grenadeDetonationConsumed: false);
        }

        private static ImpactEffectEvent CreateImpactEffectEvent(
            uint targetId,
            uint sourceId,
            double timeSeconds,
            long tickIndex,
            ulong sequenceId,
            uint deterministicSeed)
        {
            SimulationTimestamp timestamp = CreateTimestamp(
                timeSeconds,
                tickIndex,
                sequenceId,
                deterministicSeed);
            return new ImpactEffectEvent(
                in timestamp,
                targetId,
                sourceId,
                ImpactKind.Bullet,
                stableEffectId: 1,
                worldPointMeters: Vector3.zero,
                displacementDirectionWorld: Vector3.back,
                responseRadiusMeters: 0.2f,
                responseDepthMeters: 0.05f,
                affectedVertexCount: 3);
        }

        private static void AppendDeterministicSequence(
            ReplayEventStore store,
            float terminalMagnitude)
        {
            SimulationTimestamp fireTimestamp =
                CreateTimestamp(0d, 0L, 1UL, 1001u);
            ReplayEventDraft fire = CreateDraft(
                ReplayEventKind.WeaponFired,
                in fireTimestamp,
                deterministicSeed: 1001u,
                stableSourceId: 1701u,
                weaponId: 1701u,
                magnitude: 1f);
            Assert.That(
                store.TryAppend(in fire, out _),
                Is.EqualTo(ReplayStoreWriteResult.Appended));

            SimulationTimestamp impactTimestamp =
                CreateTimestamp(0.2d, 12L, 2UL, 1002u);
            ReplayEventDraft impact = CreateDraft(
                ReplayEventKind.ProjectileImpact,
                in impactTimestamp,
                deterministicSeed: 1002u,
                stableTargetId: 2201u,
                stableProjectileId: 1u,
                stableSourceId: 77u,
                positionMeters: new Vector3(1f, 2f, 3f),
                magnitude: terminalMagnitude);
            Assert.That(
                store.TryAppend(in impact, out _),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
        }

        private static void AddSimpleSample(
            ProjectileTrack track,
            double timeSeconds,
            long tickIndex)
        {
            Assert.That(
                track.TryAddSample(
                    timeSeconds,
                    tickIndex,
                    new Vector3((float)timeSeconds, 0f, 0f),
                    Quaternion.identity,
                    Vector3.right,
                    isActive: true),
                Is.True);
        }

        private static ReplayEventDraft CreateDraft(
            ReplayEventKind kind,
            in SimulationTimestamp timestamp,
            uint deterministicSeed,
            uint stableTargetId = 0u,
            uint stableProjectileId = 0u,
            uint stableSourceId = 0u,
            uint weaponId = 0u,
            Vector3 positionMeters = default,
            float magnitude = 0f,
            ReplayEventOrigin origin = ReplayEventOrigin.LiveSimulation)
        {
            return new ReplayEventDraft(
                kind,
                in timestamp,
                deterministicSeed,
                origin,
                stableTargetId,
                stableProjectileId,
                stableSourceId,
                weaponId,
                positionMeters: positionMeters,
                rotation: Quaternion.identity,
                velocityMetersPerSecond: Vector3.right,
                magnitude: magnitude);
        }

        private static SimulationTimestamp CreateTimestamp(
            double timeSeconds,
            long tickIndex,
            ulong sequenceId,
            uint deterministicSeed)
        {
            return new SimulationTimestamp(
                timeSeconds,
                tickIndex,
                sequenceId,
                deterministicSeed);
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual)
        {
            Assert.That(
                (actual - expected).magnitude,
                Is.LessThan(VectorTolerance));
        }

        private static void AssertNoUnityObjectOrInstanceIdRegistrySurface()
        {
            MethodInfo[] methods = typeof(RuntimeIdRegistry).GetMethods(
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.DeclaredOnly);
            for (int methodIndex = 0;
                 methodIndex < methods.Length;
                 methodIndex++)
            {
                MethodInfo method = methods[methodIndex];
                Assert.That(
                    method.Name.IndexOf(
                        "InstanceId",
                        StringComparison.OrdinalIgnoreCase),
                    Is.EqualTo(-1));
                ParameterInfo[] parameters = method.GetParameters();
                for (int parameterIndex = 0;
                     parameterIndex < parameters.Length;
                     parameterIndex++)
                {
                    Type parameterType = parameters[parameterIndex].ParameterType;
                    if (parameterType.IsByRef)
                    {
                        parameterType = parameterType.GetElementType();
                    }

                    Assert.That(parameterType, Is.Not.Null);
                    Assert.That(
                        typeof(UnityEngine.Object).IsAssignableFrom(parameterType),
                        Is.False,
                        method.Name);
                }
            }
        }
    }
}
