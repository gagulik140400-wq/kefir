using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage25IdentityAndDeformationTests
    {
        private const uint TargetId = 2201u;
        private const uint WeaponId = 1701u;
        private const int EffectId = 2401;

        [Test]
        public void MoreThanAuthoredSourceLimitProjectilesKeepSequentialRuntimeIds()
        {
            var registry = new RuntimeIdRegistry(
                initialProjectileCapacity: 1,
                maximumProjectileCount: 2048,
                initialAuthoredCapacity: 1,
                maximumAuthoredCountPerDomain:
                    RuntimeIdRegistry.DefaultMaximumAuthoredCountPerDomain);

            for (int ordinal = 1; ordinal <= 1025; ordinal++)
            {
                ProjectileSample sample = CreateProjectileSample(ordinal);
                ProjectileHandle handle = sample.Handle;
                ProjectileReplayIdentity replayIdentity =
                    sample.ReplayIdentity;
                Assert.That(
                    registry.TryGetOrRegisterProjectile(
                        in handle,
                        in replayIdentity,
                        out uint runtimeProjectileId,
                        out bool wasRegistered),
                    Is.True);
                Assert.That(wasRegistered, Is.True);
                Assert.That(
                    runtimeProjectileId,
                    Is.EqualTo((uint)ordinal));
            }

            Assert.That(registry.ProjectileCount, Is.EqualTo(1025));
            Assert.That(
                registry.SourceCount,
                Is.Zero,
                "Session-local projectile IDs must not consume the authored Source domain.");
            Assert.That(
                registry.TryRegisterSourceId(1u, out uint authoredSourceId),
                Is.True);
            Assert.That(authoredSourceId, Is.EqualTo(1u));
            Assert.That(registry.SourceCount, Is.EqualTo(1));
        }

        [Test]
        public void PerKindIdentityValidationRejectsWithoutConsumingSequence()
        {
            var store = new ReplayEventStore(
                historySeconds: 20d,
                initialCapacity: 2,
                maximumEventCount: 32);
            SimulationTimestamp timestamp =
                CreateTimestamp(1d, 10L, 10UL, 1010u);

            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.WeaponFired,
                    in timestamp,
                    stableSourceId: 0u,
                    weaponId: WeaponId));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.WeaponFired,
                    in timestamp,
                    stableSourceId: WeaponId,
                    weaponId: 0u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.ProjectileSpawn,
                    in timestamp,
                    stableProjectileId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.ProjectileSample,
                    in timestamp,
                    stableSourceId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.ProjectileDespawn,
                    in timestamp,
                    stableProjectileId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.ProjectileImpact,
                    in timestamp,
                    stableProjectileId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.DeformationPatch,
                    in timestamp,
                    stableTargetId: TargetId));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.Explosion,
                    in timestamp,
                    stableSourceId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.Restore,
                    in timestamp));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.SessionChanged,
                    in timestamp));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.SessionStarted,
                    in timestamp,
                    stableSourceId: 1u));
            AssertRejectedWithoutSequence(
                store,
                CreateEventDraft(
                    ReplayEventKind.SessionCleared,
                    in timestamp,
                    stableProjectileId: 1u,
                    stableSourceId: 1u));

            ReplayEventDraft genericProjectile = CreateEventDraft(
                ReplayEventKind.ProjectileSpawn,
                in timestamp,
                stableProjectileId: 7u,
                stableSourceId: 7u);
            Assert.That(
                store.TryAppend(
                    in genericProjectile,
                    out ReplayEventRecord accepted),
                Is.EqualTo(ReplayStoreWriteResult.Appended));
            Assert.That(accepted.SequenceId, Is.EqualTo(1UL));
            Assert.That(accepted.WeaponId, Is.Zero);
        }

        [Test]
        public void ProjectileAndAuthoredNumericSourceCollisionRemainDistinguishable()
        {
            ReplaySession session = CreateSession(
                historySeconds: 2d,
                maximumProjectileTracks: 1,
                maximumDeformationTracks: 1);
            Assert.That(
                session.BeginInitial(
                    1u,
                    250025u,
                    0d,
                    0L,
                    "Identity collision"),
                Is.True);

            ProjectileSample projectile = CreateProjectileSample(1);
            Assert.That(
                session.TryRegisterProjectile(
                    in projectile,
                    out uint runtimeProjectileId,
                    out bool wasRegistered),
                Is.True);
            Assert.That(wasRegistered, Is.True);
            Assert.That(runtimeProjectileId, Is.EqualTo(1u));
            Assert.That(
                session.TryResolveProjectileSource(
                    projectile.Handle.ActivationId,
                    out uint resolvedProjectileId),
                Is.True);
            Assert.That(resolvedProjectileId, Is.EqualTo(1u));

            Assert.That(
                session.RuntimeIds.TryRegisterSourceId(
                    1u,
                    out uint authoredSourceId),
                Is.True);
            Assert.That(authoredSourceId, Is.EqualTo(1u));
            Assert.That(session.RuntimeIds.SourceCount, Is.EqualTo(1));

            ImpactEffectEvent projectilePatch = CreateImpactEffectEvent(
                timeSeconds: 0.1d,
                tickIndex: 1L,
                sourceSequenceId: 11UL,
                deterministicSeed: 1111u,
                sourceId: projectile.Handle.ActivationId);
            ReplayEventDraft projectileDraft = CreateDeformationDraft(
                in projectilePatch,
                stableProjectileId: runtimeProjectileId,
                stableSourceId: runtimeProjectileId,
                geometryGeneration: 1L);
            Assert.That(
                session.TryAppend(
                    in projectileDraft,
                    out ReplayEventRecord projectileEvent),
                Is.True);
            Assert.That(
                session.TryAppendDeformationPatch(
                    in projectilePatch,
                    runtimeProjectileId,
                    runtimeProjectileId,
                    geometryGeneration: 1L,
                    replaySequenceId: projectileEvent.SequenceId),
                Is.True);

            ImpactEffectEvent authoredPatch = CreateImpactEffectEvent(
                timeSeconds: 0.2d,
                tickIndex: 2L,
                sourceSequenceId: 12UL,
                deterministicSeed: 1212u,
                sourceId: authoredSourceId);
            ReplayEventDraft authoredDraft = CreateDeformationDraft(
                in authoredPatch,
                stableProjectileId: 0u,
                stableSourceId: authoredSourceId,
                geometryGeneration: 2L);
            Assert.That(
                session.TryAppend(
                    in authoredDraft,
                    out ReplayEventRecord authoredEvent),
                Is.True);
            Assert.That(
                session.TryAppendDeformationPatch(
                    in authoredPatch,
                    stableProjectileId: 0u,
                    stableSourceId: authoredSourceId,
                    geometryGeneration: 2L,
                    replaySequenceId: authoredEvent.SequenceId),
                Is.True);

            Assert.That(projectileEvent.StableSourceId, Is.EqualTo(1u));
            Assert.That(projectileEvent.StableProjectileId, Is.EqualTo(1u));
            Assert.That(authoredEvent.StableSourceId, Is.EqualTo(1u));
            Assert.That(authoredEvent.StableProjectileId, Is.Zero);
            Assert.That(
                session.TryGetDeformationTrack(
                    TargetId,
                    out DeformationTrack track),
                Is.True);
            Assert.That(track.Count, Is.EqualTo(2));
            Assert.That(track[0].StableProjectileId, Is.EqualTo(1u));
            Assert.That(track[1].StableProjectileId, Is.Zero);
            Assert.That(track[0].StableSourceId, Is.EqualTo(1u));
            Assert.That(track[1].StableSourceId, Is.EqualTo(1u));
        }

        [Test]
        public void DeformationTrackStableSortsLateAndSameTimeRecords()
        {
            var track = new DeformationTrack(
                configuredHistorySeconds: 10d,
                configuredMaximumRecordCount: 5,
                initialCapacity: 1);
            DeformationPatchRecord timeTwoSequenceTwenty =
                CreatePatch(2d, 20UL);
            DeformationPatchRecord timeOne =
                CreatePatch(1d, 10UL);
            DeformationPatchRecord timeTwoSequenceTwentyOne =
                CreatePatch(2d, 21UL);
            DeformationPatchRecord timeTwoSequenceNineteen =
                CreatePatch(2d, 19UL);

            Assert.That(
                track.TryAppend(
                    in timeTwoSequenceTwenty,
                    out DeformationTrackAppendStatus firstStatus),
                Is.True);
            Assert.That(firstStatus, Is.EqualTo(
                DeformationTrackAppendStatus.Appended));
            Assert.That(track.TryAppend(in timeOne, out _), Is.True);
            Assert.That(
                track.TryAppend(in timeTwoSequenceTwentyOne, out _),
                Is.True);
            Assert.That(
                track.TryAppend(in timeTwoSequenceNineteen, out _),
                Is.True);

            Assert.That(track.Count, Is.EqualTo(4));
            AssertPatchKey(track[0], 1d, 10UL);
            AssertPatchKey(track[1], 2d, 19UL);
            AssertPatchKey(track[2], 2d, 20UL);
            AssertPatchKey(track[3], 2d, 21UL);
            Assert.That(
                track.TryAppend(
                    in timeTwoSequenceTwenty,
                    out DeformationTrackAppendStatus duplicateStatus),
                Is.False);
            Assert.That(
                duplicateStatus,
                Is.EqualTo(DeformationTrackAppendStatus.Duplicate));
            Assert.That(track.DuplicateRecordCount, Is.EqualTo(1L));
            Assert.That(track.RejectedRecordCount, Is.EqualTo(1L));
            Assert.That(
                track.EstimatedAllocatedPayloadBytes,
                Is.EqualTo(
                    (long)track.Capacity *
                    DeformationTrack.EstimatedRecordPayloadBytes));
            Assert.That(
                DeformationTrack.EstimatedRecordPayloadBytes,
                Is.EqualTo(112));
        }

        [Test]
        public void DeformationTrackKeepsNewestCapacityAndReportsHistoryRejection()
        {
            var track = new DeformationTrack(
                configuredHistorySeconds: 2d,
                configuredMaximumRecordCount: 3,
                initialCapacity: 3);
            DeformationPatchRecord timeTen = CreatePatch(10d, 100UL);
            DeformationPatchRecord timeEleven = CreatePatch(11d, 110UL);
            DeformationPatchRecord timeTwelve = CreatePatch(12d, 120UL);
            Assert.That(track.TryAppend(in timeTen, out _), Is.True);
            Assert.That(track.TryAppend(in timeEleven, out _), Is.True);
            Assert.That(track.TryAppend(in timeTwelve, out _), Is.True);

            DeformationPatchRecord olderThanCapacity =
                CreatePatch(10d, 90UL);
            Assert.That(
                track.TryAppend(
                    in olderThanCapacity,
                    out DeformationTrackAppendStatus capacityStatus),
                Is.False);
            Assert.That(
                capacityStatus,
                Is.EqualTo(DeformationTrackAppendStatus.CapacityRejected));
            Assert.That(track.CapacityRejectedRecordCount, Is.EqualTo(1L));

            DeformationPatchRecord retainedLate =
                CreatePatch(10.5d, 105UL);
            Assert.That(track.TryAppend(in retainedLate, out _), Is.True);
            Assert.That(track.Count, Is.EqualTo(3));
            AssertPatchKey(track[0], 10.5d, 105UL);
            AssertPatchKey(track[1], 11d, 110UL);
            AssertPatchKey(track[2], 12d, 120UL);
            Assert.That(track.CapacityEvictionCount, Is.EqualTo(1L));
            Assert.That(track.Capacity, Is.EqualTo(3));

            DeformationPatchRecord timeFifteen =
                CreatePatch(15d, 150UL);
            Assert.That(track.TryAppend(in timeFifteen, out _), Is.True);
            Assert.That(track.Count, Is.EqualTo(1));
            AssertPatchKey(track[0], 15d, 150UL);
            Assert.That(track.HistoryEvictionCount, Is.EqualTo(3L));

            DeformationPatchRecord outsideHistory =
                CreatePatch(12.999d, 160UL);
            Assert.That(
                track.TryAppend(
                    in outsideHistory,
                    out DeformationTrackAppendStatus historyStatus),
                Is.False);
            Assert.That(
                historyStatus,
                Is.EqualTo(
                    DeformationTrackAppendStatus.OutsideRetainedHistory));
            Assert.That(
                track.OutsideRetainedHistoryRejectedCount,
                Is.EqualTo(1L));
            Assert.That(track.RejectedRecordCount, Is.EqualTo(2L));
            Assert.That(track.Count, Is.EqualTo(1));
            Assert.That(track.Capacity, Is.EqualTo(3));
        }

        private static void AssertRejectedWithoutSequence(
            ReplayEventStore store,
            ReplayEventDraft draft)
        {
            int countBefore = store.Count;
            ulong sequenceBefore = store.LastIssuedSequenceId;
            Assert.That(
                store.TryAppend(in draft, out _),
                Is.EqualTo(ReplayStoreWriteResult.InvalidRecord));
            Assert.That(store.Count, Is.EqualTo(countBefore));
            Assert.That(
                store.LastIssuedSequenceId,
                Is.EqualTo(sequenceBefore));
        }

        private static void AssertPatchKey(
            in DeformationPatchRecord record,
            double expectedTimeSeconds,
            ulong expectedReplaySequence)
        {
            Assert.That(
                record.Timestamp.TimeSeconds,
                Is.EqualTo(expectedTimeSeconds));
            Assert.That(
                record.ReplaySequenceId,
                Is.EqualTo(expectedReplaySequence));
        }

        private static ReplaySession CreateSession(
            double historySeconds,
            int maximumProjectileTracks,
            int maximumDeformationTracks)
        {
            return new ReplaySession(
                fixedTickSeconds: 0.1d,
                historySeconds: historySeconds,
                memoryBudgetMiB: 8,
                maximumEventCount: 1024,
                maximumProjectileTracks: maximumProjectileTracks,
                maximumDeformationTracks: maximumDeformationTracks,
                initialProjectileTrackCapacity: 0,
                initialDeformationTrackCapacity: 1);
        }

        private static ProjectileSample CreateProjectileSample(int ordinal)
        {
            var handle = new ProjectileHandle(
                projectileId: (uint)ordinal,
                poolSlotId: ordinal,
                activationId: (uint)ordinal,
                activationSequence: 1u);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    WeaponId,
                    (ulong)ordinal,
                    pelletIndex: 0,
                    pelletSeed: 100000u + (uint)ordinal,
                    out ProjectileReplayIdentity replayIdentity),
                Is.True);
            var state = new ProjectileKinematicState(
                Vector3.zero,
                Vector3.forward);
            return new ProjectileSample(
                in handle,
                ProjectileArchetype.PistolBullet,
                in replayIdentity,
                in state,
                in state,
                ageSeconds: 0d,
                distanceMeters: 0f,
                simulationTickIndex: ordinal,
                isActive: true,
                despawnReason: ProjectileDespawnReason.None,
                processedColliderInstanceId: 0,
                hitFraction: 1f,
                visualRotation: Quaternion.identity,
                grenadeBounceCount: 0,
                grenadeDetonationConsumed: false);
        }

        private static ImpactEffectEvent CreateImpactEffectEvent(
            double timeSeconds,
            long tickIndex,
            ulong sourceSequenceId,
            uint deterministicSeed,
            uint sourceId)
        {
            SimulationTimestamp timestamp = CreateTimestamp(
                timeSeconds,
                tickIndex,
                sourceSequenceId,
                deterministicSeed);
            return new ImpactEffectEvent(
                in timestamp,
                TargetId,
                sourceId,
                ImpactKind.Bullet,
                EffectId,
                new Vector3(0f, 0f, 3f),
                Vector3.back,
                responseRadiusMeters: 0.08f,
                responseDepthMeters: 0.02f,
                affectedVertexCount: 12,
                contributingImpactCount: 1);
        }

        private static ReplayEventDraft CreateDeformationDraft(
            in ImpactEffectEvent impactEffect,
            uint stableProjectileId,
            uint stableSourceId,
            long geometryGeneration)
        {
            SimulationTimestamp timestamp = impactEffect.Timestamp;
            return new ReplayEventDraft(
                ReplayEventKind.DeformationPatch,
                in timestamp,
                timestamp.DeterministicSeed,
                stableTargetId: impactEffect.TargetId,
                stableProjectileId: stableProjectileId,
                stableSourceId: stableSourceId,
                impactKind: impactEffect.Kind,
                positionMeters: impactEffect.WorldPointMeters,
                surfaceNormalOrDirection:
                    impactEffect.DisplacementDirectionWorld,
                radiusMeters: impactEffect.ResponseRadiusMeters,
                magnitude: impactEffect.ResponseDepthMeters,
                count: impactEffect.AffectedVertexCount,
                secondaryCount: impactEffect.ContributingImpactCount,
                geometryGeneration: geometryGeneration);
        }

        private static DeformationPatchRecord CreatePatch(
            double timeSeconds,
            ulong replaySequenceId)
        {
            uint deterministicSeed =
                1000u + unchecked((uint)replaySequenceId);
            SimulationTimestamp timestamp = CreateTimestamp(
                timeSeconds,
                (long)(timeSeconds * 10d),
                1000UL + replaySequenceId,
                deterministicSeed);
            return new DeformationPatchRecord(
                in timestamp,
                replaySequenceId,
                TargetId,
                77u,
                deterministicSeed,
                ImpactKind.Bullet,
                EffectId,
                new Vector3(0f, 0f, 3f),
                Vector3.back,
                radiusMeters: 0.08f,
                depthMeters: 0.02f,
                affectedVertexCount: 12,
                contributingImpactCount: 1,
                geometryGeneration: 1L);
        }

        private static ReplayEventDraft CreateEventDraft(
            ReplayEventKind kind,
            in SimulationTimestamp timestamp,
            uint stableTargetId = 0u,
            uint stableProjectileId = 0u,
            uint stableSourceId = 0u,
            uint weaponId = 0u,
            uint relatedSessionId = 0u)
        {
            return new ReplayEventDraft(
                kind,
                in timestamp,
                deterministicSeed: 9001u,
                stableTargetId: stableTargetId,
                stableProjectileId: stableProjectileId,
                stableSourceId: stableSourceId,
                weaponId: weaponId,
                rotation: Quaternion.identity,
                relatedSessionId: relatedSessionId);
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
    }
}
