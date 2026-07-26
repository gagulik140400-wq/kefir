using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage21GrenadeExplosionPlayModeTests
    {
        private const double FixedTickSeconds = 0.02d;
        private const uint ClockSeed = 21021u;
        private const uint WeaponId = 1704u;
        private const uint ReplaySeed = 0x21A021u;
        private const float PositionTolerance = 0.002f;
        private static readonly Vector3 TestOrigin =
            new Vector3(9000f, 9000f, 9000f);

        private readonly ExplosionFixture[] trackedFixtures =
            new ExplosionFixture[12];
        private int trackedFixtureCount;
        private Scene previousActiveScene;
        private Scene testScene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            trackedFixtureCount = 0;
            previousActiveScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene(
                "Stage21 Grenade Explosion " +
                Guid.NewGuid().ToString("N"));
            Assert.That(testScene.IsValid(), Is.True);
            Assert.That(SceneManager.SetActiveScene(testScene), Is.True);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (previousActiveScene.IsValid() &&
                previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }

            if (testScene.IsValid() && testScene.isLoaded)
            {
                AsyncOperation unload =
                    SceneManager.UnloadSceneAsync(testScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            for (int index = 0;
                 index < trackedFixtureCount;
                 index++)
            {
                trackedFixtures[index]?.Dispose();
                trackedFixtures[index] = null;
            }

            trackedFixtureCount = 0;
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PhysicalGrenadeSamplesIntermediateArcSpinAndReplayIdentity()
        {
            ExplosionFixture fixture = CreateFixture();
            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin,
                new Vector3(14f, 8f, 3f),
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 720f);
            ProjectileHandle handle = launch.Handle;
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample initial),
                Is.True);
            Assert.That(
                fixture.Pool.TryGetVisual(
                    in handle,
                    out BallisticProjectile visual),
                Is.True);
            float initialSpin = visual.VisualSpinDegrees;

            Assert.That(
                fixture.Clock.Advance(FixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample first),
                Is.True);
            var initialState = new ProjectileKinematicState(
                TestOrigin,
                new Vector3(14f, 8f, 3f));
            ProjectileIntegrator.Integrate(
                in initialState,
                Physics.gravity,
                linearDragPerSecond: 0f,
                FixedTickSeconds,
                out ProjectileKinematicState expectedFirst);

            Assert.That(first.IsActive, Is.True);
            Assert.That(first.AgeSeconds, Is.EqualTo(FixedTickSeconds).Within(0.0000001d));
            AssertVectorApproximately(
                expectedFirst.PositionMeters,
                first.Current.PositionMeters);
            AssertVectorApproximately(
                expectedFirst.VelocityMetersPerSecond,
                first.Current.VelocityMetersPerSecond);
            AssertVectorApproximately(
                initial.Current.PositionMeters,
                first.Previous.PositionMeters);
            Assert.That(
                Mathf.Abs(Mathf.DeltaAngle(initialSpin, visual.VisualSpinDegrees)),
                Is.EqualTo(14.4f).Within(0.01f));
            Assert.That(
                Quaternion.Angle(
                    initial.VisualRotation,
                    first.VisualRotation),
                Is.GreaterThan(1f));
            Assert.That(first.Archetype, Is.EqualTo(ProjectileArchetype.GrenadeShell));
            Assert.That(first.ReplayIdentity.IsValid, Is.True);
            Assert.That(first.ReplayIdentity.WeaponId, Is.EqualTo(WeaponId));
            Assert.That(first.ReplayIdentity.ShotSequence, Is.EqualTo(1UL));
            Assert.That(first.ReplayIdentity.PelletSeed, Is.EqualTo(ReplaySeed));
            AssertVectorApproximately(
                first.Current.PositionMeters,
                visual.transform.position);

            Assert.That(
                fixture.Clock.Advance(FixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample second),
                Is.True);
            Assert.That(second.IsActive, Is.True);
            Assert.That(
                second.Current.PositionMeters,
                Is.Not.EqualTo(first.Current.PositionMeters));
            Assert.That(
                second.Current.PositionMeters.y - first.Current.PositionMeters.y,
                Is.LessThan(
                    first.Current.PositionMeters.y -
                    initial.Current.PositionMeters.y));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FuseCreatesOneReplayReadyExplosionAndNoBallisticImpact()
        {
            ExplosionFixture fixture = CreateFixture();
            int serviceEventCount = 0;
            int poolDetonationCount = 0;
            int ballisticImpactCount = 0;
            ExplosionEvent observed = default;
            fixture.Service.ExplosionOccurred += explosionEvent =>
            {
                observed = explosionEvent;
                serviceEventCount++;
            };
            fixture.Pool.GrenadeDetonated += _ => poolDetonationCount++;
            fixture.Pool.ImpactDispatched += _ => ballisticImpactCount++;

            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin,
                new Vector3(3f, 5f, 0f),
                fuseSeconds: 0.05f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 600f);
            ProjectileHandle handle = launch.Handle;
            Assert.That(fixture.Clock.Advance(0.04d), Is.EqualTo(2));
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample beforeFuse),
                Is.True);
            Assert.That(beforeFuse.IsActive, Is.True);
            Assert.That(serviceEventCount, Is.Zero);

            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));
            Assert.That(fixture.Clock.Advance(0.20d), Is.EqualTo(10));
            Assert.That(serviceEventCount, Is.EqualTo(1));
            Assert.That(poolDetonationCount, Is.EqualTo(1));
            Assert.That(ballisticImpactCount, Is.Zero);
            Assert.That(observed.IsReplayReady, Is.True);
            Assert.That(
                observed.DetonationReason,
                Is.EqualTo(GrenadeDetonationReason.Fuse));
            Assert.That(observed.Projectile.ActivationId, Is.EqualTo(launch.Handle.ActivationId));
            Assert.That(observed.ReplayIdentity.WeaponId, Is.EqualTo(WeaponId));
            Assert.That(observed.ReplayIdentity.PelletSeed, Is.EqualTo(ReplaySeed));
            Assert.That(observed.Timestamp.TickIndex, Is.EqualTo(3L));
            Assert.That(observed.Timestamp.SequenceId, Is.EqualTo(1UL));
            Assert.That(observed.DeterministicSeed, Is.Not.Zero);
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample terminal),
                Is.True);
            Assert.That(terminal.IsActive, Is.False);
            Assert.That(terminal.GrenadeDetonationConsumed, Is.True);
            Assert.That(
                terminal.DespawnReason,
                Is.EqualTo(ProjectileDespawnReason.GrenadeDetonatedFuse));
            Assert.That(terminal.AgeSeconds, Is.EqualTo(0.05d).Within(0.000001d));
            AssertVectorApproximately(
                observed.OriginMeters,
                terminal.Current.PositionMeters);
            Assert.That(fixture.Service.Diagnostics.ExplosionCount, Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SweptContactCreatesOneExplosionWithoutDirectBulletImpact()
        {
            ExplosionFixture fixture = CreateFixture();
            Stage21ExplosionReceiverSpy receiver = CreateReceiver(
                "Stage21 Swept Contact Receiver",
                stableTargetId: 21001u,
                TestOrigin + new Vector3(2f, 0f, 0f),
                colliderCount: 1);
            BoxCollider wall =
                receiver.GetComponent<BoxCollider>();
            wall.size = new Vector3(0.08f, 2f, 2f);
            Physics.SyncTransforms();

            int serviceEventCount = 0;
            int poolDetonationCount = 0;
            int directBallisticImpactCount = 0;
            ExplosionEvent observed = default;
            fixture.Service.ExplosionOccurred += explosionEvent =>
            {
                observed = explosionEvent;
                serviceEventCount++;
            };
            fixture.Pool.GrenadeDetonated += _ => poolDetonationCount++;
            fixture.Pool.ImpactDispatched += _ => directBallisticImpactCount++;

            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin,
                Vector3.right * 220f,
                fuseSeconds: 2f,
                minimumContactSpeed: 1f,
                detonationMode: GrenadeDetonationMode.ContactOrFuse,
                spinDegreesPerSecond: 720f);
            ProjectileHandle handle = launch.Handle;
            Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
            Assert.That(fixture.Clock.Advance(0.20d), Is.EqualTo(10));

            Assert.That(serviceEventCount, Is.EqualTo(1));
            Assert.That(poolDetonationCount, Is.EqualTo(1));
            Assert.That(directBallisticImpactCount, Is.Zero);
            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(receiver.LastImpact.IsValid, Is.True);
            Assert.That(receiver.LastImpact.Kind, Is.EqualTo(ImpactKind.Explosion));
            Assert.That(
                receiver.LastImpact.SourceId,
                Is.EqualTo(launch.Handle.ActivationId));
            Assert.That(
                observed.DetonationReason,
                Is.EqualTo(GrenadeDetonationReason.Contact));
            Assert.That(observed.ReceiverImpactCount, Is.EqualTo(1));
            Assert.That(observed.IsReplayReady, Is.True);
            Assert.That(
                fixture.Pool.TryGetSample(
                    in handle,
                    out ProjectileSample terminal),
                Is.True);
            Assert.That(terminal.IsActive, Is.False);
            Assert.That(terminal.HitFraction, Is.InRange(0f, 1f));
            Assert.That(
                terminal.DespawnReason,
                Is.EqualTo(ProjectileDespawnReason.GrenadeDetonatedContact));
            Assert.That(
                fixture.Pool.Diagnostics.GrenadeContactDetonationCount,
                Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator StrictOcclusionChildDedupAndMultipleTargetsShareOneBlast()
        {
            ExplosionFixture fixture = CreateFixture();
            Stage21ExplosionReceiverSpy visible = CreateReceiver(
                "Stage21 Visible",
                stableTargetId: 30u,
                TestOrigin + new Vector3(2f, 0f, 0f),
                colliderCount: 1);
            Stage21ExplosionReceiverSpy compound = CreateReceiver(
                "Stage21 Compound",
                stableTargetId: 10u,
                TestOrigin + new Vector3(0f, 2f, 0f),
                colliderCount: 2);
            Stage21ExplosionReceiverSpy secondVisible = CreateReceiver(
                "Stage21 Second Visible",
                stableTargetId: 20u,
                TestOrigin + new Vector3(-2f, 0f, 0f),
                colliderCount: 1);
            Stage21ExplosionReceiverSpy occluded = CreateReceiver(
                "Stage21 Occluded",
                stableTargetId: 40u,
                TestOrigin + new Vector3(0f, 0f, 2.6f),
                colliderCount: 1);
            CreateBox(
                "Stage21 Occluder",
                TestOrigin + new Vector3(0f, 0f, 1.15f),
                new Vector3(0.8f, 0.8f, 0.25f),
                layer: 0);
            Physics.SyncTransforms();

            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);
            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent explosionEvent),
                Is.True);

            Assert.That(visible.ReceivedCount, Is.EqualTo(1));
            Assert.That(compound.ReceivedCount, Is.EqualTo(1));
            Assert.That(secondVisible.ReceivedCount, Is.EqualTo(1));
            Assert.That(occluded.ReceivedCount, Is.Zero);
            Assert.That(explosionEvent.ReceiverImpactCount, Is.EqualTo(3));
            Assert.That(explosionEvent.OccludedReceiverCount, Is.EqualTo(1));
            Assert.That(explosionEvent.OverlapBufferSaturated, Is.False);
            Assert.That(explosionEvent.ReceiverBufferSaturated, Is.False);
            Assert.That(explosionEvent.LineOfSightBufferSaturated, Is.False);
            Assert.That(fixture.Service.Diagnostics.ReceiverImpactCount, Is.EqualTo(3u));
            Assert.That(fixture.Service.Diagnostics.OccludedReceiverCount, Is.EqualTo(1u));
            Assert.That(visible.LastImpact.Kind, Is.EqualTo(ImpactKind.Explosion));
            Assert.That(compound.LastImpact.Kind, Is.EqualTo(ImpactKind.Explosion));
            Assert.That(secondVisible.LastImpact.Kind, Is.EqualTo(ImpactKind.Explosion));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ExplosionDeformsSeveralRealMeshesAndLeavesOutsideMeshUntouched()
        {
            const float maximumDisplacementMeters = 0.08f;
            ExplosionFixture fixture = CreateFixture();
            DeformableMesh[] targets = CreateDeformableTargetSet(
                fixture,
                maximumDisplacementMeters);
            var timeline =
                new DeformationGeometryTimeline(20d, 4);
            Assert.That(timeline.BeginSession(1u, 0d), Is.True);
            var capturedPatches =
                new DeformationPatch[3];
            int capturedPatchCount = 0;
            void Capture(in DeformationPatchCapture capture)
            {
                DeformableMesh capturedTarget = null;
                for (int targetIndex = 0;
                     targetIndex < targets.Length;
                     targetIndex++)
                {
                    if (targets[targetIndex].StableTargetId ==
                        capture.StableTargetId)
                    {
                        capturedTarget = targets[targetIndex];
                        break;
                    }
                }

                Assert.That(capturedTarget, Is.Not.Null);
                Assert.That(
                    timeline.TryAppendCapture(
                        in capture,
                        capturedTarget,
                        out DeformationPatch patch),
                    Is.True);
                if (capturedPatchCount < capturedPatches.Length)
                {
                    capturedPatches[capturedPatchCount] =
                        patch;
                }

                capturedPatchCount++;
            }

            var beforeHashes = new ulong[targets.Length];
            for (int index = 0; index < targets.Length; index++)
            {
                beforeHashes[index] =
                    targets[index].CalculateReplayMeshHash();
                targets[index].GeometryPatchCommitted +=
                    Capture;
            }
            yield return null;
            for (int index = 0; index < targets.Length; index++)
            {
                Assert.That(
                    targets[index].IsInitialized,
                    Is.True,
                    targets[index].InitializationFailure.ToString());
            }

            Physics.SyncTransforms();
            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);
            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent explosionEvent),
                Is.True);
            Assert.That(explosionEvent.ReceiverImpactCount, Is.EqualTo(3));
            for (int index = 0; index < 3; index++)
            {
                Assert.That(
                    targets[index].LastQueueResult.Status,
                    Is.EqualTo(DeformationResultStatus.Queued));
                Assert.That(targets[index].PendingRequestCount, Is.EqualTo(1));
            }

            Assert.That(targets[3].PendingRequestCount, Is.Zero);
            Assert.That(
                targets[3].LastQueueResult.Status,
                Is.EqualTo(DeformationResultStatus.None));
            Assert.That(
                fixture.Clock.Advance(FixedTickSeconds),
                Is.EqualTo(1));
            Assert.That(
                fixture.Batcher.FlushPendingForTests(
                    frameToken: -21021),
                Is.EqualTo(3));
            Assert.That(capturedPatchCount, Is.EqualTo(3));
            Assert.That(timeline.PatchCount, Is.EqualTo(3));
            ulong sharedEventGroup =
                capturedPatches[0].EventGroupId;
            Assert.That(sharedEventGroup, Is.Not.Zero);
            Assert.That(
                sharedEventGroup,
                Is.EqualTo(
                    explosionEvent.Timestamp.SequenceId));
            for (int index = 0;
                 index < capturedPatches.Length;
                 index++)
            {
                Assert.That(capturedPatches[index], Is.Not.Null);
                Assert.That(
                    capturedPatches[index].ImpactKind,
                    Is.EqualTo(ImpactKind.Explosion));
                Assert.That(
                    capturedPatches[index].EventGroupId,
                    Is.EqualTo(sharedEventGroup));
            }

            var afterHashes = new ulong[3];
            for (int index = 0; index < 3; index++)
            {
                DeformableMesh target = targets[index];
                afterHashes[index] =
                    target.CalculateReplayMeshHash();
                DeformationResult result = target.LastBatchResult;
                Assert.That(
                    result.Status,
                    Is.EqualTo(DeformationResultStatus.Applied));
                Assert.That(result.RequestCount, Is.EqualTo(1));
                Assert.That(result.AffectedVertexCount, Is.GreaterThan(0));
                Assert.That(result.UploadPlanned, Is.True);
                Assert.That(
                    target.BatchDiagnostics.MeshBatchCount,
                    Is.EqualTo(1L));
                Assert.That(
                    target.BatchDiagnostics.PositionUploadCount,
                    Is.EqualTo(1L));
                float maximumObserved =
                    CalculateMaximumVertexDisplacement(target);
                Assert.That(maximumObserved, Is.GreaterThan(0.00001f));
                Assert.That(
                    maximumObserved,
                    Is.LessThanOrEqualTo(
                        maximumDisplacementMeters + 0.00001f));
            }

            Assert.That(
                targets[3].BatchDiagnostics.MeshBatchCount,
                Is.Zero);
            Assert.That(
                targets[3].BatchDiagnostics.PositionUploadCount,
                Is.Zero);
            Assert.That(
                CalculateMaximumVertexDisplacement(targets[3]),
                Is.Zero.Within(0.0000001f));

            Assert.That(
                fixture.Clock.SetMode(
                    ImpactLab.Simulation.SimulationMode.Playback),
                Is.True);
            for (int index = 0; index < 3; index++)
            {
                Assert.That(
                    timeline.TryGetTrack(
                        targets[index].StableTargetId,
                        out DeformationGeometryTrack track),
                    Is.True);
                Assert.That(
                    track.TryGetPatch(
                        0,
                        out DeformationPatch patch),
                    Is.True);
                Assert.That(
                    patch.ApplyBackward(targets[index]),
                    Is.True);
                Assert.That(
                    targets[index].CalculateReplayMeshHash(),
                    Is.EqualTo(beforeHashes[index]));
            }

            fixture.Batcher.FlushPendingForTests(-26101);
            for (int index = 0; index < 3; index++)
            {
                Assert.That(
                    timeline.TryGetTrack(
                        targets[index].StableTargetId,
                        out DeformationGeometryTrack track),
                    Is.True);
                Assert.That(
                    track.TryGetPatch(
                        0,
                        out DeformationPatch patch),
                    Is.True);
                Assert.That(
                    patch.ApplyForward(targets[index]),
                    Is.True);
                Assert.That(
                    targets[index].CalculateReplayMeshHash(),
                    Is.EqualTo(afterHashes[index]));
                AssertFiniteNormals(targets[index]);
            }

            fixture.Batcher.FlushPendingForTests(-26102);
            for (int index = 0; index < targets.Length; index++)
            {
                targets[index].GeometryPatchCommitted -=
                    Capture;
            }
        }

        [UnityTest]
        public IEnumerator EffectPoolAndBuffersAreReusedAndOverlapOverflowIsObservable()
        {
            GameObject effectTemplate =
                CreateSceneObject("Stage21 Effect Template");
            effectTemplate.AddComponent<ExplosionEffectInstance>();
            effectTemplate.SetActive(false);
            ExplosionFixture fixture = CreateFixture(
                overlapCapacity: 4,
                effectPrefab: effectTemplate,
                effectCapacity: 1,
                effectLifetimeSeconds: 0.1f);
            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);

            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out _),
                Is.True);
            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out _),
                Is.True);
            ExplosionDiagnostics beforeOverflow =
                fixture.Service.Diagnostics;
            Assert.That(beforeOverflow.EffectCapacity, Is.EqualTo(1));
            Assert.That(beforeOverflow.EffectEmissionCount, Is.EqualTo(2u));
            Assert.That(beforeOverflow.EffectReuseCount, Is.EqualTo(1u));
            Assert.That(
                fixture.Service.GetComponentsInChildren<ExplosionEffectInstance>(
                    includeInactive: true).Length,
                Is.EqualTo(1));

            for (int index = 0; index < 5; index++)
            {
                float angle = index * Mathf.PI * 0.4f;
                CreateBox(
                    "Stage21 Overflow Collider " + index,
                    TestOrigin +
                    new Vector3(
                        Mathf.Cos(angle),
                        Mathf.Sin(angle),
                        0f),
                    Vector3.one * 0.2f,
                    layer: 0);
            }

            Physics.SyncTransforms();
            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent overflowEvent),
                Is.True);
            ExplosionDiagnostics afterOverflow =
                fixture.Service.Diagnostics;
            Assert.That(overflowEvent.OverlapBufferSaturated, Is.True);
            Assert.That(overflowEvent.OverlapCount, Is.EqualTo(4));
            Assert.That(overflowEvent.ReceiverImpactCount, Is.Zero);
            Assert.That(afterOverflow.OverlapCapacity, Is.EqualTo(4));
            Assert.That(afterOverflow.OverlapBufferSaturationCount, Is.EqualTo(1u));
            Assert.That(afterOverflow.EffectEmissionCount, Is.EqualTo(3u));
            Assert.That(afterOverflow.EffectReuseCount, Is.EqualTo(2u));

            ExplosionEffectInstance pooledEffect =
                fixture.Service.GetComponentInChildren<ExplosionEffectInstance>(
                    includeInactive: true);
            Assert.That(pooledEffect, Is.Not.Null);
            Assert.That(pooledEffect.gameObject.activeSelf, Is.True);
            fixture.Service.TickEffectsForTests(1d);
            Assert.That(pooledEffect.gameObject.activeSelf, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EqualSeedAndTickProduceEqualOrderedReplayEvents()
        {
            Vector3 secondOrigin = TestOrigin + Vector3.right * 100f;
            ExplosionFixture firstFixture =
                CreateFixture(initialClockSeed: ClockSeed);
            ExplosionFixture secondFixture =
                CreateFixture(initialClockSeed: ClockSeed);
            GrenadeLaunch firstLaunch = SpawnGrenade(
                firstFixture,
                TestOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);
            GrenadeLaunch secondLaunch = SpawnGrenade(
                secondFixture,
                secondOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);

            uint[] stableIds = { 33u, 11u, 22u };
            for (int index = 0; index < stableIds.Length; index++)
            {
                Vector3 offset =
                    Quaternion.Euler(0f, 0f, index * 120f) *
                    Vector3.right * 2f;
                CreateReceiver(
                    "Stage21 Deterministic A " + stableIds[index],
                    stableIds[index],
                    TestOrigin + offset,
                    colliderCount: 1);
                CreateReceiver(
                    "Stage21 Deterministic B " + stableIds[index],
                    stableIds[index],
                    secondOrigin + offset,
                    colliderCount: 1);
            }

            var firstTargets = new ExplosionTargetEvent[3];
            var secondTargets = new ExplosionTargetEvent[3];
            int firstCount = 0;
            int secondCount = 0;
            firstFixture.Service.TargetImpacted += targetEvent =>
            {
                if (firstCount < firstTargets.Length)
                {
                    firstTargets[firstCount] = targetEvent;
                }

                firstCount++;
            };
            secondFixture.Service.TargetImpacted += targetEvent =>
            {
                if (secondCount < secondTargets.Length)
                {
                    secondTargets[secondCount] = targetEvent;
                }

                secondCount++;
            };
            Physics.SyncTransforms();

            Assert.That(
                TryDirectExplosion(
                    firstFixture,
                    in firstLaunch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent firstEvent),
                Is.True);
            Assert.That(
                TryDirectExplosion(
                    secondFixture,
                    in secondLaunch,
                    secondOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent secondEvent),
                Is.True);
            Assert.That(firstCount, Is.EqualTo(3));
            Assert.That(secondCount, Is.EqualTo(3));
            Assert.That(firstEvent.IsReplayReady, Is.True);
            Assert.That(secondEvent.IsReplayReady, Is.True);
            Assert.That(firstEvent.Timestamp, Is.EqualTo(secondEvent.Timestamp));
            Assert.That(firstEvent.DeterministicSeed, Is.EqualTo(secondEvent.DeterministicSeed));
            Assert.That(firstEvent.Projectile.ActivationId, Is.EqualTo(1u));
            Assert.That(secondEvent.Projectile.ActivationId, Is.EqualTo(1u));
            Assert.That(firstEvent.ReplayIdentity.WeaponId, Is.EqualTo(WeaponId));
            Assert.That(firstEvent.ReplayIdentity.ShotSequence, Is.EqualTo(1UL));

            uint[] expectedOrder = { 11u, 22u, 33u };
            for (int index = 0; index < expectedOrder.Length; index++)
            {
                ExplosionTargetEvent first = firstTargets[index];
                ExplosionTargetEvent second = secondTargets[index];
                Assert.That(first.IsReplayReady, Is.True);
                Assert.That(second.IsReplayReady, Is.True);
                Assert.That(first.StableTargetId, Is.EqualTo(expectedOrder[index]));
                Assert.That(second.StableTargetId, Is.EqualTo(expectedOrder[index]));
                Assert.That(first.Impact.Timestamp, Is.EqualTo(second.Impact.Timestamp));
                Assert.That(first.Falloff, Is.EqualTo(second.Falloff).Within(0.0001f));
                Assert.That(
                    first.Impact.EffectiveEnergyJoules,
                    Is.EqualTo(second.Impact.EffectiveEnergyJoules).Within(0.02d));
                AssertVectorApproximately(
                    first.Impact.WorldPointMeters - TestOrigin,
                    second.Impact.WorldPointMeters - secondOrigin,
                    tolerance: 0.01f);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator RigidbodyAllowMaskAppliesOneImpulsePerBodyAndRejectsOtherLayers()
        {
            int allowedLayer = LayerMask.NameToLayer("Ignore Raycast");
            Assert.That(allowedLayer, Is.GreaterThanOrEqualTo(0));
            ExplosionFixture fixture = CreateFixture(
                receiverMask: 0,
                rigidbodyForceMask: 1 << allowedLayer);
            Rigidbody allowed = CreateRigidbodyCompound(
                "Stage21 Allowed Rigidbody",
                TestOrigin + new Vector3(2f, 0f, 0f),
                allowedLayer,
                childColliderCount: 2);
            Rigidbody disallowed = CreateRigidbodyCompound(
                "Stage21 Disallowed Rigidbody",
                TestOrigin + new Vector3(-2f, 0f, 0f),
                layer: 0,
                childColliderCount: 1);
            Physics.SyncTransforms();

            GrenadeLaunch launch = SpawnGrenade(
                fixture,
                TestOrigin + Vector3.up * 20f,
                Vector3.forward,
                fuseSeconds: 2f,
                minimumContactSpeed: 1000f,
                detonationMode: GrenadeDetonationMode.FuseOnly,
                spinDegreesPerSecond: 500f);
            Assert.That(
                TryDirectExplosion(
                    fixture,
                    in launch,
                    TestOrigin,
                    GrenadeDetonationReason.Fuse,
                    out ExplosionEvent explosionEvent),
                Is.True);
            Assert.That(explosionEvent.RigidbodyImpulseCount, Is.EqualTo(1));
            Assert.That(explosionEvent.RigidbodyBufferSaturated, Is.False);
            Assert.That(
                fixture.Service.Diagnostics.RigidbodyImpulseCount,
                Is.EqualTo(1u));

            yield return new WaitForFixedUpdate();
            Assert.That(allowed.linearVelocity.sqrMagnitude, Is.GreaterThan(0.0001f));
            Assert.That(disallowed.linearVelocity.sqrMagnitude, Is.LessThan(0.000001f));
        }

        private ExplosionFixture CreateFixture(
            int overlapCapacity = 64,
            int lineOfSightCapacity = 32,
            int receiverCapacity = 16,
            int rigidbodyCapacity = 16,
            int overlapMask = ~0,
            int receiverMask = ~0,
            int occlusionMask = ~0,
            int rigidbodyForceMask = 0,
            GameObject effectPrefab = null,
            int effectCapacity = 0,
            float effectLifetimeSeconds = 0.2f,
            uint initialClockSeed = ClockSeed)
        {
            Assert.That(trackedFixtureCount, Is.LessThan(trackedFixtures.Length));
            var clock = new SimulationClock(
                FixedTickSeconds,
                initialClockSeed,
                maximumTicksPerAdvance: 256);
            GameObject serviceObject =
                CreateSceneObject("Stage21 Explosion Service");
            MeshUpdateBatcher batcher =
                serviceObject.AddComponent<MeshUpdateBatcher>();
            Assert.That(batcher.InitializeOwned(clock), Is.True);
            ExplosionService service =
                serviceObject.AddComponent<ExplosionService>();
            Assert.That(
                service.ConfigureForTests(
                    overlapCapacity,
                    lineOfSightCapacity,
                    receiverCapacity,
                    rigidbodyCapacity,
                    overlapMask,
                    receiverMask,
                    occlusionMask,
                    rigidbodyForceMask,
                    effectPrefab,
                    effectCapacity,
                    effectLifetimeSeconds,
                    configuredAudioClip: null),
                Is.True);
            Assert.That(service.Initialize(clock), Is.True);

            GameObject visualTemplate =
                CreateSceneObject("Stage21 Grenade Visual Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail =
                visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 0.25f;
            trail.minVertexDistance = 0.001f;
            trail.widthMultiplier = 0.02f;
            GameObject spinRoot = new GameObject("SpinRoot");
            SceneManager.MoveGameObjectToScene(spinRoot, testScene);
            spinRoot.transform.SetParent(
                visualTemplate.transform,
                worldPositionStays: false);
            visualTemplate.SetActive(false);

            GameObject poolObject =
                CreateSceneObject("Stage21 Projectile Pool");
            ProjectilePool pool =
                poolObject.AddComponent<ProjectilePool>();
            var definition = new ProjectileDefinition(
                ProjectileArchetype.GrenadeShell,
                visualTemplate,
                prewarmCapacity: 2,
                physicalRadiusMeters: 0.05f,
                massKilograms: 0.23f,
                gravityScale: 1f,
                linearDragPerSecond: 0f,
                maximumLifetimeSeconds: 5f,
                maximumRangeMeters: 200f,
                requestedImpactRadiusMeters: 0.22f,
                collisionMask: ~0,
                ImpactKind.Bullet);
            Assert.That(
                pool.Initialize(
                    clock,
                    new[] { definition },
                    service),
                Is.True);

            Assert.That(
                ExplosionParameters.TryCreate(
                    radiusMeters: 4f,
                    peakEnergyJoules: 1800f,
                    falloffExponent: 1.5f,
                    deformationRadiusMeters: 0.22f,
                    propagationSpeedMetersPerSecond: 42f,
                    maximumRigidbodyImpulseNewtonSeconds: 16f,
                    out ExplosionParameters explosion),
                Is.True);
            var fixture = new ExplosionFixture(
                clock,
                batcher,
                service,
                pool,
                explosion);
            trackedFixtures[trackedFixtureCount] = fixture;
            trackedFixtureCount++;
            return fixture;
        }

        private GrenadeLaunch SpawnGrenade(
            ExplosionFixture fixture,
            Vector3 position,
            Vector3 velocity,
            float fuseSeconds,
            float minimumContactSpeed,
            GrenadeDetonationMode detonationMode,
            float spinDegreesPerSecond,
            ulong shotSequence = 1UL,
            uint replaySeed = ReplaySeed)
        {
            Assert.That(
                ProjectileLaunchParameters.TryCreate(
                    massKilograms: 0.23f,
                    gravityScale: 1f,
                    linearDragPerSecond: 0f,
                    maximumLifetimeSeconds: 5f,
                    maximumRangeMeters: 200f,
                    requestedImpactRadiusMeters: 0.22f,
                    deformationEnergyMultiplier: 1f,
                    out ProjectileLaunchParameters launchParameters),
                Is.True);
            ExplosionParameters explosionParameters =
                fixture.Explosion;
            Assert.That(
                GrenadeFlightParameters.TryCreate(
                    detonationMode,
                    fuseSeconds,
                    minimumContactSpeed,
                    maximumBounceCount: 2,
                    restitution: 0.4f,
                    friction: 0.2f,
                    spinDegreesPerSecond,
                    in explosionParameters,
                    out GrenadeFlightParameters grenadeParameters),
                Is.True);
            Assert.That(
                ProjectileReplayIdentity.TryCreate(
                    WeaponId,
                    shotSequence,
                    pelletIndex: 0,
                    replaySeed,
                    out ProjectileReplayIdentity replayIdentity),
                Is.True);
            var request = new ProjectileSpawnRequest(
                ProjectileArchetype.GrenadeShell,
                position,
                velocity,
                ownerRoot: null,
                in launchParameters,
                in replayIdentity,
                in grenadeParameters);
            Assert.That(
                fixture.Pool.TrySpawn(
                    in request,
                    out ProjectileHandle handle,
                    out ProjectileSpawnFailure failure),
                Is.True,
                failure.ToString());
            Assert.That(failure, Is.EqualTo(ProjectileSpawnFailure.None));
            Assert.That(handle.IsValid, Is.True);
            return new GrenadeLaunch(in handle, in replayIdentity);
        }

        private static bool TryDirectExplosion(
            ExplosionFixture fixture,
            in GrenadeLaunch launch,
            Vector3 origin,
            GrenadeDetonationReason reason,
            out ExplosionEvent explosionEvent)
        {
            ProjectileHandle handle = launch.Handle;
            ProjectileReplayIdentity replayIdentity =
                launch.ReplayIdentity;
            ExplosionParameters explosion = fixture.Explosion;
            if (!ExplosionRequest.TryCreate(
                    origin,
                    Vector3.zero,
                    ownerRoot: null,
                    in handle,
                    in replayIdentity,
                    reason,
                    in explosion,
                    out ExplosionRequest request) ||
                !fixture.Service.TryExplode(
                    in request,
                    out ExplosionResult result) ||
                !result.Succeeded)
            {
                explosionEvent = default;
                return false;
            }

            explosionEvent = result.Event;
            return true;
        }

        private DeformableMesh[] CreateDeformableTargetSet(
            ExplosionFixture fixture,
            float maximumDisplacementMeters)
        {
            Mesh sourceMesh = CreateDeformationGridMesh();
            CreateOneVertexGroups(
                sourceMesh.vertexCount,
                out int[] vertexToGroup,
                out int[] groupOffsets,
                out int[] groupVertices);
            DeformationMeshBakeData bakeData =
                ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bakeData.SetBakedData(
                sourceMesh,
                "Stage21:explosion-multi-target",
                0.0001f,
                ComputeGeometryFingerprint(sourceMesh),
                vertexToGroup,
                groupOffsets,
                groupVertices);
            MaterialImpactEffectProfile effectProfile =
                ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
            effectProfile.ConfigureForEditor(21021, new Color(1f, 0.42f, 0.08f, 1f));
            DeformationProfile profile =
                ScriptableObject.CreateInstance<DeformationProfile>();
            profile.ConfigureForEditor(
                configuredHardnessJoules: 20f,
                configuredRadiusMultiplier: 1f,
                configuredDepthMultiplier: 0.08f,
                configuredMaximumCumulativeDisplacementMeters:
                    maximumDisplacementMeters,
                configuredFalloffMode: DeformationFalloffMode.SmoothStep,
                configuredRimStrength: 0f,
                configuredNoiseAmplitudeFraction: 0f,
                configuredNoiseFrequencyCyclesPerMeter: 0f,
                configuredAnisotropyAxisLocal: Vector3.right,
                configuredAnisotropyAmount: 0f,
                configuredNormalDirectionBlend: 1f,
                configuredRecoveryMode: DeformationRecoveryMode.None,
                configuredRecoverySpeedMetersPerSecond: 0f,
                configuredRecoveryFraction: 0f,
                configuredTangentQualityMode: TangentQualityMode.Off,
                configuredColliderPolicy: ColliderUpdatePolicy.StaticProxy,
                configuredEffectProfile: effectProfile,
                configuredColliderSyncIntervalSeconds: 0.15f);
            fixture.TrackOwnedAsset(sourceMesh);
            fixture.TrackOwnedAsset(bakeData);
            fixture.TrackOwnedAsset(effectProfile);
            fixture.TrackOwnedAsset(profile);

            Vector3[] offsets =
            {
                new Vector3(-1.4f, 0f, 2.5f),
                new Vector3(0f, 0f, 2.5f),
                new Vector3(1.4f, 0f, 2.5f),
                new Vector3(0f, 0f, 5.2f)
            };
            var targets = new DeformableMesh[offsets.Length];
            for (int index = 0; index < targets.Length; index++)
            {
                GameObject targetObject =
                    CreateSceneObject("Stage21 Real Deformable " + index);
                targetObject.SetActive(false);
                targetObject.transform.position =
                    TestOrigin + offsets[index];
                MeshFilter filter =
                    targetObject.AddComponent<MeshFilter>();
                filter.sharedMesh = sourceMesh;
                MeshRenderer renderer =
                    targetObject.AddComponent<MeshRenderer>();
                renderer.enabled = false;
                BoxCollider proxy =
                    targetObject.AddComponent<BoxCollider>();
                proxy.center = sourceMesh.bounds.center;
                proxy.size = new Vector3(
                    sourceMesh.bounds.size.x,
                    sourceMesh.bounds.size.y,
                    0.02f);
                DeformableMesh target =
                    targetObject.AddComponent<DeformableMesh>();
                target.ConfigureForEditor(
                    profile,
                    bakeData,
                    21100u + (uint)index);
                targetObject.SetActive(true);
                Assert.That(target.IsInitialized, Is.True);
                target.BindServicesForTests(
                    fixture.Clock,
                    fixture.Batcher);
                targets[index] = target;
            }

            return targets;
        }

        private static Mesh CreateDeformationGridMesh()
        {
            const int side = 31;
            const float spacing = 0.04f;
            var mesh = new Mesh
            {
                name = "Stage21_ExplosionGrid"
            };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = y * side + x;
                    vertices[index] = new Vector3(
                        x * spacing - half,
                        y * spacing - half,
                        0f);
                    normals[index] = Vector3.back;
                    tangents[index] =
                        new Vector4(1f, 0f, 0f, 1f);
                }
            }

            var triangles =
                new int[(side - 1) * (side - 1) * 6];
            int output = 0;
            for (int y = 0; y < side - 1; y++)
            {
                for (int x = 0; x < side - 1; x++)
                {
                    int a = y * side + x;
                    int b = a + 1;
                    int c = a + side;
                    int d = c + 1;
                    triangles[output++] = a;
                    triangles[output++] = c;
                    triangles[output++] = b;
                    triangles[output++] = b;
                    triangles[output++] = c;
                    triangles[output++] = d;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateOneVertexGroups(
            int vertexCount,
            out int[] vertexToGroup,
            out int[] groupOffsets,
            out int[] groupVertices)
        {
            vertexToGroup = new int[vertexCount];
            groupOffsets = new int[vertexCount + 1];
            groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                groupOffsets[index] = index;
                groupVertices[index] = index;
            }

            groupOffsets[vertexCount] = vertexCount;
        }

        private static string ComputeGeometryFingerprint(Mesh mesh)
        {
            byte[] serializedGeometry;
            using (var memory = new MemoryStream())
            {
                using (var writer =
                       new BinaryWriter(memory, Encoding.UTF8, true))
                {
                    writer.Write("ImpactLab.Geometry.v1");
                    Vector3[] vertices = mesh.vertices;
                    writer.Write(vertices.Length);
                    for (int vertexIndex = 0;
                         vertexIndex < vertices.Length;
                         vertexIndex++)
                    {
                        writer.Write(vertices[vertexIndex].x);
                        writer.Write(vertices[vertexIndex].y);
                        writer.Write(vertices[vertexIndex].z);
                    }

                    writer.Write(mesh.subMeshCount);
                    for (int submeshIndex = 0;
                         submeshIndex < mesh.subMeshCount;
                         submeshIndex++)
                    {
                        writer.Write(
                            (int)mesh.GetTopology(submeshIndex));
                        int[] indices =
                            mesh.GetIndices(submeshIndex, true);
                        writer.Write(indices.Length);
                        for (int index = 0;
                             index < indices.Length;
                             index++)
                        {
                            writer.Write(indices[index]);
                        }
                    }

                    writer.Flush();
                    serializedGeometry = memory.ToArray();
                }
            }

            byte[] digest;
            using (SHA256 sha256 = SHA256.Create())
            {
                digest = sha256.ComputeHash(serializedGeometry);
            }

            var builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
            {
                builder.Append(digest[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static float CalculateMaximumVertexDisplacement(
            DeformableMesh target)
        {
            float maximum = 0f;
            var original = target.RuntimeData.OriginalVertices;
            var current = target.RuntimeData.CurrentVertices;
            Assert.That(current.Count, Is.EqualTo(original.Count));
            for (int index = 0; index < current.Count; index++)
            {
                maximum = Mathf.Max(
                    maximum,
                    Vector3.Distance(
                        original[index],
                        current[index]));
            }

            return maximum;
        }

        private static void AssertFiniteNormals(
            DeformableMesh target)
        {
            var normals =
                target.RuntimeData.CurrentNormals;
            for (int index = 0;
                 index < normals.Count;
                 index++)
            {
                Vector3 normal = normals[index];
                Assert.That(float.IsNaN(normal.x), Is.False);
                Assert.That(float.IsInfinity(normal.x), Is.False);
                Assert.That(float.IsNaN(normal.y), Is.False);
                Assert.That(float.IsInfinity(normal.y), Is.False);
                Assert.That(float.IsNaN(normal.z), Is.False);
                Assert.That(float.IsInfinity(normal.z), Is.False);
            }
        }

        private Stage21ExplosionReceiverSpy CreateReceiver(
            string name,
            uint stableTargetId,
            Vector3 position,
            int colliderCount)
        {
            GameObject root = CreateSceneObject(name);
            root.transform.position = position;
            Stage21ExplosionReceiverSpy receiver =
                root.AddComponent<Stage21ExplosionReceiverSpy>();
            receiver.Configure(stableTargetId);
            if (colliderCount == 1)
            {
                BoxCollider collider = root.AddComponent<BoxCollider>();
                collider.size = Vector3.one * 0.5f;
                return receiver;
            }

            for (int index = 0; index < colliderCount; index++)
            {
                GameObject child =
                    CreateSceneObject(name + " Collider " + index);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition =
                    Vector3.right *
                    ((index - (colliderCount - 1) * 0.5f) * 0.22f);
                SphereCollider collider =
                    child.AddComponent<SphereCollider>();
                collider.radius = 0.24f;
            }

            return receiver;
        }

        private Rigidbody CreateRigidbodyCompound(
            string name,
            Vector3 position,
            int layer,
            int childColliderCount)
        {
            GameObject root = CreateSceneObject(name);
            root.layer = layer;
            root.transform.position = position;
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 3f;
            body.useGravity = false;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            for (int index = 0;
                 index < childColliderCount;
                 index++)
            {
                GameObject child =
                    CreateSceneObject(name + " Collider " + index);
                child.layer = layer;
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition =
                    Vector3.up *
                    ((index - (childColliderCount - 1) * 0.5f) * 0.25f);
                SphereCollider collider =
                    child.AddComponent<SphereCollider>();
                collider.radius = 0.28f;
            }

            return body;
        }

        private BoxCollider CreateBox(
            string name,
            Vector3 position,
            Vector3 size,
            int layer)
        {
            GameObject root = CreateSceneObject(name);
            root.layer = layer;
            root.transform.position = position;
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        private GameObject CreateSceneObject(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, testScene);
            return instance;
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual,
            float tolerance = PositionTolerance)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(tolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(tolerance));
        }

        private readonly struct GrenadeLaunch
        {
            public GrenadeLaunch(
                in ProjectileHandle handle,
                in ProjectileReplayIdentity replayIdentity)
            {
                Handle = handle;
                ReplayIdentity = replayIdentity;
            }

            public ProjectileHandle Handle { get; }

            public ProjectileReplayIdentity ReplayIdentity { get; }
        }

        private sealed class ExplosionFixture : IDisposable
        {
            private readonly UnityEngine.Object[] ownedTestAssets =
                new UnityEngine.Object[8];
            private int ownedTestAssetCount;

            public ExplosionFixture(
                SimulationClock clock,
                MeshUpdateBatcher batcher,
                ExplosionService service,
                ProjectilePool pool,
                in ExplosionParameters explosion)
            {
                Clock = clock;
                Batcher = batcher;
                Service = service;
                Pool = pool;
                Explosion = explosion;
            }

            public SimulationClock Clock { get; }

            public MeshUpdateBatcher Batcher { get; }

            public ExplosionService Service { get; }

            public ProjectilePool Pool { get; }

            public ExplosionParameters Explosion { get; }

            public void TrackOwnedAsset(UnityEngine.Object asset)
            {
                Assert.That(asset, Is.Not.Null);
                Assert.That(
                    ownedTestAssetCount,
                    Is.LessThan(ownedTestAssets.Length));
                ownedTestAssets[ownedTestAssetCount] = asset;
                ownedTestAssetCount++;
            }

            public void Dispose()
            {
                if (!Clock.IsDisposed)
                {
                    Clock.Dispose();
                }

                for (int index = ownedTestAssetCount - 1;
                     index >= 0;
                     index--)
                {
                    UnityEngine.Object asset =
                        ownedTestAssets[index];
                    if (asset != null)
                    {
                        UnityEngine.Object.DestroyImmediate(asset);
                    }

                    ownedTestAssets[index] = null;
                }

                ownedTestAssetCount = 0;
            }
        }
    }

    public sealed class Stage21ExplosionReceiverSpy :
        MonoBehaviour,
        IImpactReceiver,
        IImpactReceiverIdentity
    {
        public uint StableTargetId { get; private set; }

        public int ReceivedCount { get; private set; }

        public ImpactData LastImpact { get; private set; }

        internal void Configure(uint stableTargetId)
        {
            StableTargetId = stableTargetId;
        }

        public void ReceiveImpact(in ImpactData impact)
        {
            LastImpact = impact;
            ReceivedCount++;
        }
    }
}
