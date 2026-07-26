using System;
using System.Collections;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage17WeaponPlayModeTests
    {
        private Scene physicsSceneContainer;
        private PhysicsScene physicsScene;
        private WeaponFixture fixture;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.Polygon17Scene);
            Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0));
            yield return SceneManager.LoadSceneAsync(
                buildIndex,
                LoadSceneMode.Single);
            yield return null;

            WeaponController controller =
                UnityEngine.Object.FindFirstObjectByType<WeaponController>(
                    FindObjectsInactive.Include);
            Assert.That(controller, Is.Not.Null);
            WeaponInventory inventory = controller.Inventory;
            Assert.That(inventory, Is.Not.Null);
            for (int frame = 0;
                 frame < 90 && inventory.CurrentState != WeaponState.Idle;
                 frame++)
            {
                yield return null;
            }

            Assert.That(inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            PlayerInputRouter router = controller.GetComponent<PlayerInputRouter>();
            Assert.That(router, Is.Not.Null);
            router.enabled = false;

            physicsSceneContainer = SceneManager.CreateScene(
                "Stage17 Weapon Physics " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physicsScene = physicsSceneContainer.GetPhysicsScene();
            Assert.That(physicsScene.IsValid(), Is.True);

            Transform playerRoot = controller.transform;
            playerRoot.SetParent(null, worldPositionStays: true);
            SceneManager.MoveGameObjectToScene(
                playerRoot.gameObject,
                physicsSceneContainer);
            CharacterController character =
                playerRoot.GetComponent<CharacterController>();
            bool characterWasEnabled = character.enabled;
            character.enabled = false;
            playerRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            character.enabled = characterWasEnabled;

            var clock = new SimulationClock(
                fixedTickSeconds: 0.02d,
                initialDeterministicSeed: 17017u,
                maximumTicksPerAdvance: 256);
            ProjectilePool pool = CreateProjectilePool(clock);
            controller.ConfigureForTests(
                inventory,
                controller.CameraRig,
                clock,
                pool,
                playerRoot,
                collisionMask: ~0);
            Assert.That(controller.Initialize(), Is.True);
            fixture = new WeaponFixture(
                clock,
                pool,
                controller,
                inventory,
                router);
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (physicsSceneContainer.IsValid() &&
                physicsSceneContainer.isLoaded)
            {
                AsyncOperation unload =
                    SceneManager.UnloadSceneAsync(physicsSceneContainer);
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
        public IEnumerator RouterIssuesOneFireEventAndOneAmmoDebitAfterReenable()
        {
            int fireRequests = 0;
            int commandEvents = 0;
            fixture.Controller.FireRequested += _ => fireRequests++;
            fixture.Router.CommandIssued += _ => commandEvents++;

            fixture.Controller.enabled = false;
            fixture.Controller.enabled = true;
            fixture.Controller.enabled = false;
            fixture.Controller.enabled = true;

            AmmoSnapshot before = fixture.Inventory.CurrentAmmunition;
            long presentationBefore =
                fixture.Inventory.WeaponViewmodel.FirePresentationCount;
            Assert.That(
                fixture.Router.TryDispatchCommandForTests(
                    PlayerCommandKind.Fire,
                    SimulationMode.LiveRecording,
                    uiFocus: false,
                    sliderDrag: false,
                    applicationFocused: true),
                Is.True);

            Assert.That(fireRequests, Is.EqualTo(1));
            Assert.That(commandEvents, Is.EqualTo(1));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds - 1));
            Assert.That(
                fixture.Inventory.WeaponViewmodel.FirePresentationCount,
                Is.EqualTo(presentationBefore + 1));
            Assert.That(fixture.Pool.Diagnostics.SpawnCount, Is.EqualTo(1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CooldownAndReloadAdvanceFromClockWithoutAnimationEvents()
        {
            WeaponDefinition definition = fixture.Inventory.CurrentDefinition;
            AmmoSnapshot full = fixture.Inventory.CurrentAmmunition;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            Assert.That(fixture.Controller.TryFire(), Is.False);
            Assert.That(
                fixture.Controller.LastFireRejection,
                Is.EqualTo(WeaponFireRejection.WeaponBusy));

            fixture.Controller.TickForTests(
                definition.ShotIntervalSeconds - 0.0001d,
                0.01f);
            Assert.That(fixture.Controller.TryFire(), Is.False);

            fixture.Clock.Advance(
                definition.ShotIntervalSeconds +
                fixture.Clock.FixedTickSeconds);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            Assert.That(fixture.Controller.TryReload(), Is.True);
            AmmoSnapshot beforeCompletion =
                fixture.Inventory.CurrentAmmunition;
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds +
                definition.ReloadDurationSeconds -
                0.0001d,
                0.01f);
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(beforeCompletion.MagazineRounds));

            fixture.Clock.Advance(
                definition.ReloadDurationSeconds +
                fixture.Clock.FixedTickSeconds);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(full.MagazineRounds));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.ReserveRounds,
                Is.EqualTo(full.ReserveRounds - 1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlaybackRejectsFireBeforeAmmoOrPoolMutation()
        {
            AmmoSnapshot before = fixture.Inventory.CurrentAmmunition;
            ProjectilePoolDiagnostics diagnostics = fixture.Pool.Diagnostics;
            Assert.That(
                fixture.Clock.SetMode(SimulationMode.Playback),
                Is.True);
            Assert.That(fixture.Controller.TryFire(), Is.False);
            Assert.That(
                fixture.Controller.LastFireRejection,
                Is.EqualTo(WeaponFireRejection.SimulationNotLive));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds));
            Assert.That(
                fixture.Pool.Diagnostics.SpawnCount,
                Is.EqualTo(diagnostics.SpawnCount));
            Assert.That(
                fixture.Clock.SetMode(SimulationMode.LiveRecording),
                Is.True);
            Assert.That(fixture.Controller.TryFire(), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FireStartsAtMuzzleConvergesOnAimAndUsesWeaponPhysics()
        {
            Camera camera = fixture.Controller.CameraRig.WorldCamera;
            Vector3 targetCenter =
                camera.transform.position +
                camera.transform.forward * 3f;
            Stage17ImpactReceiverSpy receiver =
                CreateReceiverWall(
                    "Stage17 Aim Receiver",
                    targetCenter,
                    new Vector3(5f, 5f, 0.08f));
            Physics.SyncTransforms();

            Assert.That(
                fixture.Controller.TryResolveAimForTests(
                    out Vector3 muzzle,
                    out Vector3 aimPoint,
                    out Vector3 direction,
                    out WeaponFireRejection aimFailure),
                Is.True,
                aimFailure.ToString());
            AssertVectorApproximately(
                fixture.Inventory.CurrentMuzzle.position,
                muzzle,
                0.000001f);
            Assert.That(
                Vector3.Dot(
                    direction,
                    (aimPoint - muzzle).normalized),
                Is.GreaterThan(0.999999f));

            WeaponFireResult fireResult = default;
            fixture.Controller.FireCompleted += result => fireResult = result;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            Assert.That(fireResult.Accepted, Is.True);
            ProjectileHandle firstProjectile = fireResult.FirstProjectile;
            Assert.That(
                fixture.Pool.TryGetSample(
                    in firstProjectile,
                    out ProjectileSample initial),
                Is.True);
            AssertVectorApproximately(
                muzzle,
                initial.Previous.PositionMeters,
                0.000001f);
            Assert.That(
                Vector3.Dot(
                    initial.Current.VelocityMetersPerSecond.normalized,
                    direction),
                Is.GreaterThan(0.999999f));

            Assert.That(fixture.Clock.Advance(0.02d), Is.EqualTo(1));
            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            WeaponDefinition definition = fixture.Inventory.CurrentDefinition;
            if (Mathf.Approximately(
                    definition.DeformationEnergyMultiplier,
                    1f))
            {
                Assert.That(
                    receiver.LastImpact.MassKilograms,
                    Is.EqualTo(definition.ProjectileMassKilograms));
            }
            else
            {
                Assert.That(
                    receiver.LastImpact.MagnitudeMode,
                    Is.EqualTo(ImpactMagnitudeMode.ExplicitEnergy));
                double expectedEnergy =
                    0.5d *
                    definition.ProjectileMassKilograms *
                    receiver.LastImpact.VelocityMetersPerSecond.sqrMagnitude *
                    definition.DeformationEnergyMultiplier;
                Assert.That(
                    receiver.LastImpact.EffectiveEnergyJoules,
                    Is.EqualTo(expectedEnergy).Within(0.01d));
            }
            Assert.That(
                receiver.LastImpact.RequestedRadiusMeters,
                Is.EqualTo(
                    definition.RequestedImpactRadiusMeters *
                    definition.DeformationRadiusMultiplier));
            Assert.That(
                receiver.LastImpact.VelocityMetersPerSecond.magnitude,
                Is.GreaterThan(0f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator WallBetweenCameraAndMuzzleFailsClosed()
        {
            Camera camera = fixture.Controller.CameraRig.WorldCamera;
            Vector3 muzzle = fixture.Inventory.CurrentMuzzle.position;
            Vector3 midpoint = Vector3.Lerp(
                camera.transform.position,
                muzzle,
                0.5f);
            CreateSolidBox(
                "Stage17 Muzzle Obstruction",
                midpoint,
                Vector3.one * 0.12f);
            Physics.SyncTransforms();
            AmmoSnapshot before = fixture.Inventory.CurrentAmmunition;

            Assert.That(
                fixture.Controller.TryResolveAimForTests(
                    out _,
                    out _,
                    out _,
                    out WeaponFireRejection rejection),
                Is.False);
            Assert.That(
                rejection,
                Is.EqualTo(WeaponFireRejection.MuzzleObstructed));
            Assert.That(fixture.Controller.TryFire(), Is.False);
            Assert.That(
                fixture.Controller.LastFireRejection,
                Is.EqualTo(WeaponFireRejection.MuzzleObstructed));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds));
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator InventorySwitchingUsesFourExistingViewmodelsAndEquipGate()
        {
            int selectionEvents = 0;
            fixture.Inventory.SelectionChanged += _ => selectionEvents++;
            PlayerWeaponViewmodel viewmodel =
                fixture.Inventory.WeaponViewmodel;
            Assert.That(fixture.Controller.TrySelectSlot(0), Is.True);
            Assert.That(selectionEvents, Is.Zero);

            Assert.That(fixture.Controller.TrySelectSlot(1), Is.True);
            Assert.That(selectionEvents, Is.EqualTo(1));
            Assert.That(fixture.Inventory.SelectedSlotIndex, Is.EqualTo(1));
            Assert.That(viewmodel.SelectedSlotIndex, Is.EqualTo(1));
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Equipping));
            Assert.That(fixture.Controller.TryFire(), Is.False);

            WeaponDefinition shotgun = fixture.Inventory.CurrentDefinition;
            fixture.Clock.Advance(
                shotgun.EquipDurationSeconds +
                fixture.Clock.FixedTickSeconds);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            Assert.That(fixture.Controller.SelectNext(), Is.True);
            Assert.That(fixture.Inventory.SelectedSlotIndex, Is.EqualTo(2));
            Assert.That(viewmodel.SelectedSlotIndex, Is.EqualTo(2));
            Assert.That(fixture.Controller.SelectPrevious(), Is.True);
            Assert.That(fixture.Inventory.SelectedSlotIndex, Is.EqualTo(1));

            for (int index = 0;
                 index < PlayerWeaponViewmodel.RequiredSlotCount;
                 index++)
            {
                GameObject slot = viewmodel.GetSlotRoot(index);
                Assert.That(slot, Is.Not.Null);
                Assert.That(
                    slot.activeSelf,
                    Is.EqualTo(index == fixture.Inventory.SelectedSlotIndex));
            }

            yield return null;
        }

        private ProjectilePool CreateProjectilePool(SimulationClock clock)
        {
            GameObject visualTemplate =
                CreateSceneObject("Stage17 Projectile Visual Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail = visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 2f;
            trail.minVertexDistance = 0.001f;
            trail.widthMultiplier = 0.01f;
            visualTemplate.SetActive(false);

            GameObject poolObject =
                CreateSceneObject("Stage17 Projectile Pool");
            ProjectilePool pool = poolObject.AddComponent<ProjectilePool>();
            var definitions = new[]
            {
                CreateDefinition(
                    ProjectileArchetype.PistolBullet,
                    visualTemplate,
                    capacity: 16,
                    ImpactKind.Bullet),
                CreateDefinition(
                    ProjectileArchetype.SniperBullet,
                    visualTemplate,
                    capacity: 4,
                    ImpactKind.Bullet),
                CreateDefinition(
                    ProjectileArchetype.ShotgunPellet,
                    visualTemplate,
                    capacity: 16,
                    ImpactKind.Pellet),
                CreateDefinition(
                    ProjectileArchetype.GrenadeShell,
                    visualTemplate,
                    capacity: 4,
                    ImpactKind.Bullet)
            };
            Assert.That(pool.Initialize(clock, definitions), Is.True);
            return pool;
        }

        private static ProjectileDefinition CreateDefinition(
            ProjectileArchetype archetype,
            GameObject visual,
            int capacity,
            ImpactKind impactKind)
        {
            return new ProjectileDefinition(
                archetype,
                visual,
                capacity,
                physicalRadiusMeters: 0.004f,
                massKilograms: 0.5f,
                gravityScale: 0f,
                linearDragPerSecond: 0f,
                maximumLifetimeSeconds: 10f,
                maximumRangeMeters: 2000f,
                requestedImpactRadiusMeters: 0.5f,
                collisionMask: ~0,
                impactKind);
        }

        private Stage17ImpactReceiverSpy CreateReceiverWall(
            string name,
            Vector3 position,
            Vector3 size)
        {
            GameObject wall = CreateSolidBox(name, position, size);
            return wall.AddComponent<Stage17ImpactReceiverSpy>();
        }

        private GameObject CreateSolidBox(
            string name,
            Vector3 position,
            Vector3 size)
        {
            GameObject instance = CreateSceneObject(name);
            instance.transform.position = position;
            BoxCollider collider = instance.AddComponent<BoxCollider>();
            collider.size = size;
            return instance;
        }

        private GameObject CreateSceneObject(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(
                instance,
                physicsSceneContainer);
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

        private sealed class WeaponFixture : IDisposable
        {
            public WeaponFixture(
                SimulationClock clock,
                ProjectilePool pool,
                WeaponController controller,
                WeaponInventory inventory,
                PlayerInputRouter router)
            {
                Clock = clock;
                Pool = pool;
                Controller = controller;
                Inventory = inventory;
                Router = router;
            }

            public SimulationClock Clock { get; }
            public ProjectilePool Pool { get; }
            public WeaponController Controller { get; }
            public WeaponInventory Inventory { get; }
            public PlayerInputRouter Router { get; }

            public void Dispose()
            {
                if (!Clock.IsDisposed)
                {
                    Clock.Dispose();
                }
            }
        }
    }

    public sealed class Stage17ImpactReceiverSpy : MonoBehaviour, IImpactReceiver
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
