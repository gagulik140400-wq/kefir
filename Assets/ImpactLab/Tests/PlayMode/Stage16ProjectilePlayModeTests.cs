using System;
using System.Collections;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage16ProjectilePlayModeTests
    {
        private Scene testScene;
        private PhysicsScene physicsScene;
        private ProjectileFixture fixture;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testScene = SceneManager.CreateScene(
                "Stage16 Projectile Physics " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physicsScene = testScene.GetPhysicsScene();
            Assert.That(testScene.IsValid(), Is.True);
            Assert.That(physicsScene.IsValid(), Is.True);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (testScene.IsValid() && testScene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(testScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            fixture?.Dispose();
            fixture = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ProjectileTraversesObservableIntermediateFixedTickPositions()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.1d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 2f,
                maximumRangeMeters: 100f);
            ProjectileHandle handle = Spawn(
                fixture,
                Vector3.zero,
                new Vector3(10f, 0f, 0f),
                ownerRoot: null);

            Assert.That(fixture.Pool.TryGetVisual(in handle, out BallisticProjectile visual), Is.True);
            for (int tick = 1; tick <= 3; tick++)
            {
                Assert.That(fixture.Clock.Advance(0.1d), Is.EqualTo(1));
                Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
                Assert.That(sample.IsActive, Is.True);
                Assert.That(sample.SimulationTickIndex, Is.EqualTo(tick));
                AssertVectorApproximately(
                    new Vector3(tick - 1f, 0f, 0f),
                    sample.Previous.PositionMeters,
                    0.000001f);
                AssertVectorApproximately(
                    new Vector3(tick, 0f, 0f),
                    sample.Current.PositionMeters,
                    0.000001f);
                AssertVectorApproximately(
                    sample.Current.PositionMeters,
                    visual.transform.position,
                    0.000001f);
            }

            Assert.That(fixture.Pool.ActiveCount, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SweptSphereStopsHighSpeedProjectileAtThinWall()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                physicalRadiusMeters: 0.005f,
                maximumLifetimeSeconds: 1f,
                maximumRangeMeters: 1000f);
            Stage16ProjectileImpactReceiverSpy receiver =
                CreateReceiverWall(
                    "Stage16 Thin Wall",
                    Vector3.zero,
                    new Vector3(0.002f, 8f, 8f),
                    out BoxCollider wallCollider);
            Physics.SyncTransforms();

            ProjectileHandle handle = Spawn(
                fixture,
                new Vector3(-10f, 0f, 0f),
                new Vector3(1000f, 0f, 0f),
                ownerRoot: null);
            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));

            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            Assert.That(sample.IsActive, Is.False);
            Assert.That(sample.DespawnReason, Is.EqualTo(ProjectileDespawnReason.ReceiverHit));
            Assert.That(sample.ProcessedColliderInstanceId, Is.EqualTo(wallCollider.GetInstanceID()));
            Assert.That(sample.Previous.PositionMeters.x, Is.EqualTo(-10f).Within(0.000001f));
            Assert.That(
                sample.Current.PositionMeters.x,
                Is.LessThan(0f),
                "The physical projectile center passed through the thin wall.");
            Assert.That(sample.HitFraction, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(fixture.Pool.Diagnostics.ImpactCount, Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OwnerHierarchyIsIgnoredAndProjectileReachesNextReceiver()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 1f,
                maximumRangeMeters: 100f);

            GameObject owner = CreateSceneObject("Stage16 Shooter Root");
            owner.transform.position = Vector3.zero;
            BoxCollider ownerCollider = owner.AddComponent<BoxCollider>();
            ownerCollider.size = new Vector3(0.5f, 2f, 2f);

            Stage16ProjectileImpactReceiverSpy receiver =
                CreateReceiverWall(
                    "Stage16 Receiver Behind Shooter",
                    new Vector3(2f, 0f, 0f),
                    new Vector3(0.1f, 4f, 4f),
                    out BoxCollider receiverCollider);
            Physics.SyncTransforms();

            ProjectileHandle handle = Spawn(
                fixture,
                new Vector3(-2f, 0f, 0f),
                new Vector3(300f, 0f, 0f),
                owner.transform);
            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));

            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            Assert.That(sample.DespawnReason, Is.EqualTo(ProjectileDespawnReason.ReceiverHit));
            Assert.That(
                sample.ProcessedColliderInstanceId,
                Is.EqualTo(receiverCollider.GetInstanceID()));
            Assert.That(
                sample.ProcessedColliderInstanceId,
                Is.Not.EqualTo(ownerCollider.GetInstanceID()));
            yield return null;
        }

        [UnityTest]
        public IEnumerator LifetimeEndpointReturnsProjectileAtExactCappedState()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 0.05f,
                maximumRangeMeters: 100f);
            ProjectileHandle handle = Spawn(
                fixture,
                Vector3.zero,
                new Vector3(10f, 0f, 0f),
                ownerRoot: null);

            Assert.That(fixture.Clock.Advance(0.06d), Is.EqualTo(3));

            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            Assert.That(sample.IsActive, Is.False);
            Assert.That(sample.DespawnReason, Is.EqualTo(ProjectileDespawnReason.LifetimeExpired));
            Assert.That(sample.AgeSeconds, Is.EqualTo(0.05d).Within(0.000000001d));
            AssertVectorApproximately(new Vector3(0.5f, 0f, 0f), sample.Current.PositionMeters, 0.000001f);
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);
            Assert.That(fixture.Pool.Diagnostics.ReturnCount, Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DraggedProjectileStopsAtRangeWithoutHittingBeyondBoundary()
        {
            const float maximumRangeMeters = 2f;
            fixture = CreateFixture(
                fixedTickSeconds: 0.1d,
                prewarmCapacity: 1,
                linearDragPerSecond: 10f,
                maximumLifetimeSeconds: 2f,
                maximumRangeMeters: maximumRangeMeters);
            Stage16ProjectileImpactReceiverSpy beyondRange =
                CreateReceiverWall(
                    "Stage16 Receiver Beyond Range",
                    new Vector3(2.3f, 0f, 0f),
                    new Vector3(0.1f, 4f, 4f),
                    out _);
            Physics.SyncTransforms();

            ProjectileHandle handle = Spawn(
                fixture,
                Vector3.zero,
                new Vector3(100f, 0f, 0f),
                ownerRoot: null);
            Assert.That(fixture.Clock.Advance(0.1d), Is.EqualTo(1));

            Assert.That(beyondRange.ReceivedCount, Is.Zero);
            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            Assert.That(sample.IsActive, Is.False);
            Assert.That(sample.DespawnReason, Is.EqualTo(ProjectileDespawnReason.RangeExceeded));
            Assert.That(
                sample.DistanceMeters,
                Is.LessThanOrEqualTo(maximumRangeMeters + 0.000001f));
            Assert.That(
                sample.Current.PositionMeters.x,
                Is.LessThanOrEqualTo(maximumRangeMeters + 0.000001f));
            Assert.That(sample.DistanceMeters, Is.GreaterThan(1.999f));
            Assert.That(sample.AgeSeconds, Is.LessThan(0.1d));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerWeaponAndReplayGhostLayersAreExcludedFromSweep()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 1f,
                maximumRangeMeters: 100f);

            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            Assert.That(playerWeaponLayer, Is.EqualTo(8));
            Assert.That(replayGhostLayer, Is.EqualTo(9));

            GameObject weaponBlocker = CreateSceneObject("Stage16 PlayerWeapon Blocker");
            weaponBlocker.layer = playerWeaponLayer;
            weaponBlocker.transform.position = Vector3.zero;
            weaponBlocker.AddComponent<BoxCollider>().size = new Vector3(0.1f, 4f, 4f);

            GameObject ghostBlocker = CreateSceneObject("Stage16 ReplayGhost Blocker");
            ghostBlocker.layer = replayGhostLayer;
            ghostBlocker.transform.position = new Vector3(1f, 0f, 0f);
            ghostBlocker.AddComponent<BoxCollider>().size = new Vector3(0.1f, 4f, 4f);

            Stage16ProjectileImpactReceiverSpy receiver =
                CreateReceiverWall(
                    "Stage16 Receiver Behind Excluded Layers",
                    new Vector3(2f, 0f, 0f),
                    new Vector3(0.1f, 4f, 4f),
                    out BoxCollider receiverCollider);
            Physics.SyncTransforms();

            ProjectileHandle handle = Spawn(
                fixture,
                new Vector3(-2f, 0f, 0f),
                new Vector3(300f, 0f, 0f),
                ownerRoot: null);
            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));

            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            Assert.That(sample.DespawnReason, Is.EqualTo(ProjectileDespawnReason.ReceiverHit));
            Assert.That(
                sample.ProcessedColliderInstanceId,
                Is.EqualTo(receiverCollider.GetInstanceID()));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReturnedSlotReusesSameStableProjectileWithNewActivationIdentity()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 0.02f,
                maximumRangeMeters: 100f);
            ProjectileHandle firstHandle = Spawn(
                fixture,
                Vector3.zero,
                new Vector3(10f, 0f, 0f),
                ownerRoot: null);
            Assert.That(
                fixture.Pool.TryGetVisual(in firstHandle, out BallisticProjectile firstVisual),
                Is.True);
            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));
            Assert.That(firstVisual.gameObject.activeSelf, Is.False);

            ProjectileHandle secondHandle = Spawn(
                fixture,
                new Vector3(1f, 0f, 0f),
                new Vector3(20f, 0f, 0f),
                ownerRoot: null);
            Assert.That(
                fixture.Pool.TryGetVisual(in secondHandle, out BallisticProjectile secondVisual),
                Is.True);

            Assert.That(secondVisual, Is.SameAs(firstVisual));
            Assert.That(secondHandle.PoolSlotId, Is.EqualTo(firstHandle.PoolSlotId));
            Assert.That(secondHandle.ProjectileId, Is.EqualTo(firstHandle.ProjectileId));
            Assert.That(secondHandle.ActivationId, Is.Not.EqualTo(firstHandle.ActivationId));
            Assert.That(
                secondHandle.ActivationSequence,
                Is.GreaterThan(firstHandle.ActivationSequence));
            Assert.That(secondVisual.StablePoolSlotId, Is.EqualTo(firstHandle.PoolSlotId));
            Assert.That(secondVisual.ActivationSequence, Is.EqualTo(secondHandle.ActivationSequence));
            Assert.That(fixture.Pool.PrewarmedCount, Is.EqualTo(1));
            Assert.That(fixture.Pool.Diagnostics.SpawnCount, Is.EqualTo(2u));
            Assert.That(fixture.Pool.Diagnostics.ReturnCount, Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TrailIsClearedOnReturnAndBeforeReusedShot()
        {
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                maximumLifetimeSeconds: 0.02f,
                maximumRangeMeters: 100f);
            ProjectileHandle firstHandle = Spawn(
                fixture,
                Vector3.zero,
                new Vector3(10f, 0f, 0f),
                ownerRoot: null);
            Assert.That(
                fixture.Pool.TryGetVisual(in firstHandle, out BallisticProjectile visual),
                Is.True);
            Assert.That(visual.PrimaryTrail, Is.Not.Null);

            visual.PrimaryTrail.AddPosition(new Vector3(-2f, 0f, 0f));
            visual.PrimaryTrail.AddPosition(new Vector3(-1f, 0f, 0f));
            Assert.That(visual.TrailPositionCount, Is.GreaterThanOrEqualTo(2));

            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));
            Assert.That(visual.gameObject.activeSelf, Is.False);
            Assert.That(visual.TrailPositionCount, Is.Zero);

            ProjectileHandle secondHandle = Spawn(
                fixture,
                new Vector3(3f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                ownerRoot: null);
            Assert.That(
                fixture.Pool.TryGetVisual(in secondHandle, out BallisticProjectile reusedVisual),
                Is.True);
            Assert.That(reusedVisual, Is.SameAs(visual));
            Assert.That(reusedVisual.TrailPositionCount, Is.Zero);
            Assert.That(reusedVisual.PrimaryTrail.emitting, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReceiverImpactUsesVelocityAtContactAndCorrectKineticEnergy()
        {
            const float massKilograms = 0.02f;
            const float dragPerSecond = 0.5f;
            const float requestedRadiusMeters = 0.17f;
            fixture = CreateFixture(
                fixedTickSeconds: 0.02d,
                prewarmCapacity: 1,
                massKilograms: massKilograms,
                linearDragPerSecond: dragPerSecond,
                maximumLifetimeSeconds: 1f,
                maximumRangeMeters: 100f,
                requestedImpactRadiusMeters: requestedRadiusMeters);
            Stage16ProjectileImpactReceiverSpy receiver =
                CreateReceiverWall(
                    "Stage16 Impact Contract Wall",
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0.1f, 4f, 4f),
                    out _);
            Physics.SyncTransforms();

            var initial = new ProjectileKinematicState(
                Vector3.zero,
                new Vector3(100f, 0f, 0f));
            ProjectileHandle handle = Spawn(
                fixture,
                initial.PositionMeters,
                initial.VelocityMetersPerSecond,
                ownerRoot: null);
            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));

            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            ImpactData impact = receiver.LastImpact;
            Assert.That(fixture.Pool.TryGetSample(in handle, out ProjectileSample sample), Is.True);
            ProjectileIntegrator.Integrate(
                in initial,
                Vector3.zero,
                dragPerSecond,
                sample.AgeSeconds,
                out ProjectileKinematicState expectedAtContact);
            double expectedEnergy =
                0.5d * massKilograms *
                expectedAtContact.VelocityMetersPerSecond.sqrMagnitude;

            Assert.That(impact.IsValid, Is.True);
            Assert.That(impact.Kind, Is.EqualTo(ImpactKind.Bullet));
            Assert.That(impact.MagnitudeMode, Is.EqualTo(ImpactMagnitudeMode.KineticEnergy));
            AssertVectorApproximately(
                expectedAtContact.VelocityMetersPerSecond,
                impact.VelocityMetersPerSecond,
                0.0001f);
            AssertVectorApproximately(
                sample.Current.VelocityMetersPerSecond,
                impact.VelocityMetersPerSecond,
                0.000001f);
            Assert.That(impact.MassKilograms, Is.EqualTo(massKilograms));
            Assert.That(impact.EffectiveEnergyJoules, Is.EqualTo(expectedEnergy).Within(0.001d));
            Assert.That(impact.RequestedRadiusMeters, Is.EqualTo(requestedRadiusMeters));
            Assert.That(impact.SourceId, Is.EqualTo(handle.ActivationId));
            Assert.That(impact.HasOrderedSimulationTimestamp, Is.True);
            Assert.That(impact.SimulationTickIndex, Is.EqualTo(1L));
            Assert.That(impact.SimulationSequenceId, Is.EqualTo(1UL));
            Assert.That(
                Vector3.Dot(impact.IncomingDirectionWorld, impact.SurfaceNormalWorld),
                Is.LessThan(-0.999f));
            yield return null;
        }

        private ProjectileFixture CreateFixture(
            double fixedTickSeconds,
            int prewarmCapacity,
            float physicalRadiusMeters = 0.01f,
            float massKilograms = 0.01f,
            float linearDragPerSecond = 0f,
            float maximumLifetimeSeconds = 1f,
            float maximumRangeMeters = 100f,
            float requestedImpactRadiusMeters = 0.1f)
        {
            GameObject visualTemplate = CreateSceneObject("Stage16 Projectile Visual Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail = visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 10f;
            trail.minVertexDistance = 0.001f;
            trail.widthMultiplier = 0.01f;
            visualTemplate.SetActive(false);

            GameObject poolObject = CreateSceneObject("Stage16 Projectile Pool");
            ProjectilePool pool = poolObject.AddComponent<ProjectilePool>();
            var clock = new SimulationClock(
                fixedTickSeconds,
                initialDeterministicSeed: 16016u,
                maximumTicksPerAdvance: 256);
            var definition = new ProjectileDefinition(
                ProjectileArchetype.PistolBullet,
                visualTemplate,
                prewarmCapacity,
                physicalRadiusMeters,
                massKilograms,
                gravityScale: 0f,
                linearDragPerSecond,
                maximumLifetimeSeconds,
                maximumRangeMeters,
                requestedImpactRadiusMeters,
                collisionMask: ~0,
                ImpactKind.Bullet);
            Assert.That(pool.Initialize(clock, new[] { definition }), Is.True);
            Assert.That(pool.IsInitialized, Is.True);
            Assert.That(pool.PrewarmedCount, Is.EqualTo(prewarmCapacity));

            return new ProjectileFixture(clock, pool);
        }

        private ProjectileHandle Spawn(
            ProjectileFixture source,
            Vector3 position,
            Vector3 velocity,
            Transform ownerRoot)
        {
            var request = new ProjectileSpawnRequest(
                ProjectileArchetype.PistolBullet,
                position,
                velocity,
                ownerRoot);
            bool spawned = source.Pool.TrySpawn(
                in request,
                out ProjectileHandle handle,
                out ProjectileSpawnFailure failure);
            Assert.That(spawned, Is.True, failure.ToString());
            Assert.That(failure, Is.EqualTo(ProjectileSpawnFailure.None));
            Assert.That(handle.IsValid, Is.True);
            return handle;
        }

        private Stage16ProjectileImpactReceiverSpy CreateReceiverWall(
            string name,
            Vector3 position,
            Vector3 size,
            out BoxCollider collider)
        {
            GameObject target = CreateSceneObject(name);
            target.transform.position = position;
            collider = target.AddComponent<BoxCollider>();
            collider.size = size;
            return target.AddComponent<Stage16ProjectileImpactReceiverSpy>();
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
            float tolerance)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(tolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(tolerance));
        }

        private sealed class ProjectileFixture : IDisposable
        {
            public ProjectileFixture(SimulationClock clock, ProjectilePool pool)
            {
                Clock = clock;
                Pool = pool;
            }

            public SimulationClock Clock { get; }

            public ProjectilePool Pool { get; }

            public void Dispose()
            {
                if (!Clock.IsDisposed)
                {
                    Clock.Dispose();
                }
            }
        }
    }

    public sealed class Stage16ProjectileImpactReceiverSpy : MonoBehaviour, IImpactReceiver
    {
        public int ReceivedCount { get; private set; }

        public ImpactData LastImpact { get; private set; }

        public void ReceiveImpact(in ImpactData impact)
        {
            LastImpact = impact;
            ReceivedCount++;
        }
    }
}
