using System;
using System.Collections;
using System.Reflection;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage19SniperPlayModeTests
    {
        private const int SniperSlotIndex = 2;
        private const float SniperRoundsPerMinute = 40f;
        private const float SniperMuzzleVelocityMetersPerSecond = 900f;
        private const double SniperShotIntervalSeconds = 1.5d;
        private const float PositionTolerance = 0.00001f;

        private Scene testScene;
        private PhysicsScene physicsScene;
        private SniperFixture fixture;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testScene = SceneManager.CreateScene(
                "Stage19 Sniper Physics " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physicsScene = testScene.GetPhysicsScene();
            Assert.That(testScene.IsValid(), Is.True);
            Assert.That(physicsScene.IsValid(), Is.True);

            fixture = CreateFixture();
            yield return null;

            Assert.That(fixture.Controller.IsInitialized, Is.True);
            Assert.That(fixture.Inventory.SelectedSlotIndex, Is.EqualTo(SniperSlotIndex));
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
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
        public IEnumerator SniperCooldownBlocksEarlyRepeatsAndOpensAtExactDeadline()
        {
            WeaponDefinition definition = fixture.SniperDefinition;
            Assert.That(definition.FireMode, Is.EqualTo(WeaponFireMode.SemiAutomatic));
            Assert.That(definition.RoundsPerMinute, Is.EqualTo(SniperRoundsPerMinute));
            Assert.That(
                definition.ShotIntervalSeconds,
                Is.EqualTo(SniperShotIntervalSeconds).Within(0.000000001d));
            Assert.That(
                definition.MuzzleVelocityMetersPerSecond,
                Is.EqualTo(SniperMuzzleVelocityMetersPerSecond));
            Assert.That(definition.PelletsPerShot, Is.EqualTo(1));

            AmmoSnapshot before = fixture.Inventory.CurrentAmmunition;
            ProjectilePoolDiagnostics diagnosticsBefore = fixture.Pool.Diagnostics;
            int completedFireEvents = 0;
            fixture.Controller.FireCompleted += result =>
            {
                if (result.Accepted)
                {
                    completedFireEvents++;
                }
            };

            double firedAt = fixture.Clock.SimulationTimeSeconds;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Cooldown));
            Assert.That(fixture.Controller.TryFire(), Is.False);
            Assert.That(
                fixture.Controller.LastFireRejection,
                Is.EqualTo(WeaponFireRejection.WeaponBusy));

            fixture.Controller.TickForTests(
                firedAt + SniperShotIntervalSeconds - 0.000001d,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Cooldown));
            Assert.That(fixture.Controller.TryFire(), Is.False);

            double exactDeadline = firedAt + SniperShotIntervalSeconds;
            fixture.Controller.TickForTests(exactDeadline, 0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));

            Assert.That(completedFireEvents, Is.EqualTo(1));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds - 1));
            Assert.That(
                fixture.Pool.Diagnostics.SpawnCount,
                Is.EqualTo(diagnosticsBefore.SpawnCount + 1u));
            Assert.That(fixture.Pool.ActiveCount, Is.EqualTo(1));

            // Probe the exact state-machine boundary without intentionally emitting a second
            // physical projectile or consuming a second cartridge.
            Assert.That(
                fixture.Inventory.TryBeginFire(
                    exactDeadline,
                    out WeaponStateTransition exactBoundaryTransition),
                Is.True);
            Assert.That(
                exactBoundaryTransition.Current,
                Is.EqualTo(WeaponState.Firing));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds - 1));
            Assert.That(
                fixture.Pool.Diagnostics.SpawnCount,
                Is.EqualTo(diagnosticsBefore.SpawnCount + 1u));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScopeAimTransitionsExactlyAndInputLockReturnsHipPresentation()
        {
            WeaponDefinition definition = fixture.SniperDefinition;
            Assert.That(
                definition.AimPresentationMode,
                Is.EqualTo(WeaponAimPresentationMode.ScopeOverlay));
            Assert.That(fixture.ScopeOverlay, Is.Not.Null);
            Assert.That(fixture.ScopeOverlay.IsConfigured, Is.True);

            int cameraCountBefore =
                fixture.Root.GetComponentsInChildren<Camera>(includeInactive: true).Length;
            int listenerCountBefore =
                fixture.Root.GetComponentsInChildren<AudioListener>(
                    includeInactive: true).Length;
            Assert.That(cameraCountBefore, Is.EqualTo(2));
            Assert.That(listenerCountBefore, Is.EqualTo(1));

            float hipWorldFov = fixture.Controller.HipWorldFieldOfView;
            float hipWeaponFov = fixture.Controller.HipWeaponFieldOfView;
            float transitionSeconds = definition.AimTransitionSeconds;
            float expectedWeaponAimFov = Mathf.Max(
                10f,
                hipWeaponFov *
                definition.AimFieldOfViewDegrees /
                hipWorldFov);

            fixture.Controller.SetPresentationInput(
                wantsAim: true,
                lookInput: new Vector2(3f, -2f),
                wantsFireHeld: false);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                transitionSeconds * 0.5f);
            Assert.That(fixture.Controller.IsAiming, Is.True);
            Assert.That(
                fixture.CameraRig.WorldCamera.fieldOfView,
                Is.GreaterThan(definition.AimFieldOfViewDegrees)
                    .And.LessThan(hipWorldFov));
            Assert.That(
                fixture.ScopeOverlay.AppliedAlpha,
                Is.EqualTo(0.5f).Within(0.00001f));

            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                transitionSeconds * 0.5f);
            Assert.That(
                fixture.CameraRig.WorldCamera.fieldOfView,
                Is.EqualTo(definition.AimFieldOfViewDegrees));
            Assert.That(
                fixture.CameraRig.WeaponCamera.fieldOfView,
                Is.EqualTo(expectedWeaponAimFov).Within(0.00001f));
            Assert.That(fixture.ScopeOverlay.AppliedAlpha, Is.EqualTo(1f));
            Assert.That(fixture.ScopeOverlay.IsVisible, Is.True);
            Assert.That(fixture.ScopeOverlay.BlocksRaycasts, Is.False);
            Assert.That(fixture.ScopeOverlay.IsInteractable, Is.False);
            Assert.That(fixture.Viewmodel.IsScopeOccluded, Is.True);
            Assert.That(fixture.Controller.LookSensitivityScale, Is.LessThan(1f));

            // This is the same presentation input supplied by PlayerInputRouter while gameplay
            // is locked by Paused, Playback, Scrubbing, UI focus, or slider drag.
            fixture.Controller.SetPresentationInput(
                wantsAim: false,
                lookInput: Vector2.zero,
                wantsFireHeld: false);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds,
                transitionSeconds);

            Assert.That(fixture.Controller.AimRequested, Is.False);
            Assert.That(fixture.Controller.IsAiming, Is.False);
            Assert.That(
                fixture.CameraRig.WorldCamera.fieldOfView,
                Is.EqualTo(hipWorldFov));
            Assert.That(
                fixture.CameraRig.WeaponCamera.fieldOfView,
                Is.EqualTo(hipWeaponFov));
            Assert.That(fixture.Controller.LookSensitivityScale, Is.EqualTo(1f));
            Assert.That(fixture.ScopeOverlay.AppliedAlpha, Is.EqualTo(0f));
            Assert.That(fixture.ScopeOverlay.IsVisible, Is.False);
            Assert.That(fixture.Viewmodel.IsScopeOccluded, Is.False);
            Assert.That(fixture.Viewmodel.MotionRoot.gameObject.activeSelf, Is.True);
            Assert.That(fixture.Controller.AcceptedFireCount, Is.Zero);
            Assert.That(
                fixture.Root.GetComponentsInChildren<Camera>(
                    includeInactive: true).Length,
                Is.EqualTo(cameraCountBefore));
            Assert.That(
                fixture.Root.GetComponentsInChildren<AudioListener>(
                    includeInactive: true).Length,
                Is.EqualTo(listenerCountBefore));
            yield return null;
        }

        [UnityTest]
        public IEnumerator NineHundredMetersPerSecondSweepStopsOnTwoMillimeterReceiver()
        {
            Vector3 segmentOrigin = new Vector3(-10f, 8f, 0f);
            Stage19SniperImpactReceiverSpy frontReceiver =
                CreateReceiverWall(
                    "Stage19 2mm Front Receiver",
                    new Vector3(0f, 8f, 0f),
                    new Vector3(0.002f, 4f, 4f),
                    out BoxCollider frontCollider);
            Stage19SniperImpactReceiverSpy rearSentinel =
                CreateReceiverWall(
                    "Stage19 Rear Sentinel",
                    new Vector3(2f, 8f, 0f),
                    new Vector3(0.1f, 4f, 4f),
                    out _);
            Physics.SyncTransforms();

            ProjectileHandle handle = fixture.SpawnDirect(
                segmentOrigin,
                Vector3.right * SniperMuzzleVelocityMetersPerSecond);
            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));

            Assert.That(frontCollider.bounds.size.x, Is.EqualTo(0.002f).Within(0.000001f));
            Assert.That(frontReceiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(rearSentinel.ReceivedCount, Is.Zero);
            Assert.That(fixture.Pool.Diagnostics.ImpactCount, Is.EqualTo(1u));
            Assert.That(
                frontReceiver.LastImpact.SourceId,
                Is.EqualTo(handle.ActivationId));
            Assert.That(
                frontReceiver.LastImpact.VelocityMetersPerSecond.magnitude,
                Is.EqualTo(SniperMuzzleVelocityMetersPerSecond).Within(0.001f));

            Assert.That(
                fixture.Pool.TryGetSample(in handle, out ProjectileSample terminal),
                Is.True);
            Assert.That(terminal.IsActive, Is.False);
            Assert.That(
                terminal.DespawnReason,
                Is.EqualTo(ProjectileDespawnReason.ReceiverHit));
            Assert.That(
                terminal.ProcessedColliderInstanceId,
                Is.EqualTo(frontCollider.GetInstanceID()));
            Assert.That(terminal.Previous.PositionMeters.x, Is.EqualTo(-10f));
            Assert.That(
                terminal.Current.PositionMeters.x,
                Is.LessThan(0f),
                "The physical sphere center crossed the two-millimeter wall.");
            Assert.That(terminal.HitFraction, Is.GreaterThan(0f).And.LessThan(1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealAndDemonstrationScalesExposeMonotonicReplaySamples()
        {
            Vector3 origin = new Vector3(0f, 50f, 0f);
            Vector3 velocity =
                Vector3.right * SniperMuzzleVelocityMetersPerSecond;
            Assert.That(fixture.Pool.SetDemonstrationSpeedScale(1f), Is.True);

            ProjectileHandle realHandle = fixture.SpawnDirect(origin, velocity);
            Assert.That(
                fixture.Pool.TryGetSample(in realHandle, out ProjectileSample realInitial),
                Is.True);
            Assert.That(realInitial.IsActive, Is.True);
            Assert.That(realInitial.AgeSeconds, Is.Zero);
            AssertVectorApproximately(
                realInitial.Previous.PositionMeters,
                realInitial.Current.PositionMeters,
                PositionTolerance);

            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(in realHandle, out ProjectileSample realFirst),
                Is.True);
            AssertIntermediateSample(realInitial, realFirst);
            Assert.That(realFirst.IsActive, Is.True);
            Assert.That(
                realFirst.DistanceMeters,
                Is.EqualTo(15f).Within(0.0001f));
            AssertVisualHeadMatchesSample(fixture.Pool, in realHandle, in realFirst);

            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(in realHandle, out ProjectileSample realSecond),
                Is.True);
            AssertIntermediateSample(realFirst, realSecond);
            Assert.That(realSecond.IsActive, Is.True);
            AssertVisualHeadMatchesSample(fixture.Pool, in realHandle, in realSecond);

            ProjectileSample realTerminal = realSecond;
            for (int guard = 0; guard < 4 && realTerminal.IsActive; guard++)
            {
                Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
                Assert.That(
                    fixture.Pool.TryGetSample(in realHandle, out realTerminal),
                    Is.True);
            }

            Assert.That(realTerminal.IsActive, Is.False);
            Assert.That(
                realTerminal.DespawnReason,
                Is.EqualTo(ProjectileDespawnReason.LifetimeExpired));
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);

            Assert.That(fixture.Pool.SetDemonstrationSpeedScale(0.1f), Is.True);
            ProjectileHandle demoHandle = fixture.SpawnDirect(origin, velocity);
            Assert.That(demoHandle.ProjectileId, Is.EqualTo(realHandle.ProjectileId));
            Assert.That(demoHandle.PoolSlotId, Is.EqualTo(realHandle.PoolSlotId));
            Assert.That(demoHandle.ActivationId, Is.Not.EqualTo(realHandle.ActivationId));
            Assert.That(
                demoHandle.ActivationSequence,
                Is.GreaterThan(realHandle.ActivationSequence));
            Assert.That(
                fixture.Pool.TryGetSample(in realHandle, out _),
                Is.False,
                "A reused slot must not alias the previous replay activation.");
            Assert.That(
                fixture.Pool.TryGetSample(in demoHandle, out ProjectileSample demoInitial),
                Is.True);

            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(in demoHandle, out ProjectileSample demoFirst),
                Is.True);
            AssertIntermediateSample(demoInitial, demoFirst);
            Assert.That(demoFirst.IsActive, Is.True);
            Assert.That(
                demoFirst.DistanceMeters,
                Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(
                demoFirst.Handle.ActivationId,
                Is.EqualTo(demoHandle.ActivationId));
            Assert.That(
                demoFirst.Handle.ProjectileId,
                Is.EqualTo(realHandle.ProjectileId));
            AssertVisualHeadMatchesSample(fixture.Pool, in demoHandle, in demoFirst);

            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Pool.TryGetSample(in demoHandle, out ProjectileSample demoSecond),
                Is.True);
            AssertIntermediateSample(demoFirst, demoSecond);
            Assert.That(demoSecond.IsActive, Is.True);
            AssertVisualHeadMatchesSample(fixture.Pool, in demoHandle, in demoSecond);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CameraRecoilRecoversAndBoltUsesAbsoluteCooldownPhase()
        {
            WeaponDefinition definition = fixture.SniperDefinition;
            Transform boltHandle = fixture.Viewmodel.CurrentProceduralBoltHandle;
            Assert.That(definition.UsesProceduralBolt, Is.True);
            Assert.That(definition.CameraRecoilPitchDegrees, Is.EqualTo(5.2f));
            Assert.That(
                definition.CameraRecoilRecoveryDegreesPerSecond,
                Is.EqualTo(8f));
            Assert.That(definition.ReloadDurationSeconds, Is.EqualTo(2.35f));
            Assert.That(boltHandle, Is.Not.Null);

            Vector3 restPosition = boltHandle.localPosition;
            Quaternion restRotation = boltHandle.localRotation;
            double firedAt = fixture.Clock.SimulationTimeSeconds;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            Assert.That(
                fixture.PlayerController.CameraRecoilPitchOffsetDegrees,
                Is.EqualTo(definition.CameraRecoilPitchDegrees).Within(0.000001f));
            Assert.That(
                fixture.PlayerController.DisplayedPitchDegrees,
                Is.EqualTo(-definition.CameraRecoilPitchDegrees).Within(0.000001f));

            float recoveryDuration =
                definition.CameraRecoilPitchDegrees /
                definition.CameraRecoilRecoveryDegreesPerSecond;
            fixture.PlayerController.ProcessFrame(
                Vector2.zero,
                Vector2.zero,
                jumpPressed: false,
                sprintHeld: false,
                lookInputIsPointerDelta: true,
                gameplayInputAllowed: false,
                deltaTimeSeconds: recoveryDuration * 0.5f);
            Assert.That(
                fixture.PlayerController.CameraRecoilPitchOffsetDegrees,
                Is.EqualTo(definition.CameraRecoilPitchDegrees * 0.5f)
                    .Within(0.00001f));

            fixture.PlayerController.ProcessFrame(
                Vector2.zero,
                Vector2.zero,
                jumpPressed: false,
                sprintHeld: false,
                lookInputIsPointerDelta: true,
                gameplayInputAllowed: false,
                deltaTimeSeconds: recoveryDuration * 0.5f + 0.001f);
            Assert.That(
                fixture.PlayerController.CameraRecoilPitchOffsetDegrees,
                Is.EqualTo(0f));
            Assert.That(
                fixture.PlayerController.DisplayedPitchDegrees,
                Is.EqualTo(fixture.PlayerController.PitchDegrees));

            const float absoluteCooldownPhase = 0.36f;
            double phaseTime =
                firedAt +
                definition.ShotIntervalSeconds *
                absoluteCooldownPhase;
            fixture.Controller.TickForTests(phaseTime, 0.001f);

            float pullPhase = Mathf.InverseLerp(
                0.26f,
                0.46f,
                absoluteCooldownPhase);
            float expectedPull =
                pullPhase * pullPhase * (3f - 2f * pullPhase);
            Vector3 expectedPosition =
                restPosition +
                Vector3.back *
                (definition.BoltTravelMeters * expectedPull);
            Quaternion expectedRotation =
                restRotation *
                Quaternion.AngleAxis(
                    definition.BoltLiftDegrees,
                    Vector3.forward);
            AssertVectorApproximately(
                expectedPosition,
                boltHandle.localPosition,
                PositionTolerance);
            AssertQuaternionApproximately(
                expectedRotation,
                boltHandle.localRotation,
                0.001f);

            // Presentation delta changes recoil/sway recovery, but the mechanism phase remains
            // an absolute function of the clock-derived cooldown progress.
            fixture.Controller.TickForTests(phaseTime, 0.25f);
            AssertVectorApproximately(
                expectedPosition,
                boltHandle.localPosition,
                PositionTolerance);
            AssertQuaternionApproximately(
                expectedRotation,
                boltHandle.localRotation,
                0.001f);

            fixture.Controller.TickForTests(
                firedAt + definition.ShotIntervalSeconds,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            AssertVectorApproximately(
                restPosition,
                boltHandle.localPosition,
                0.000001f);
            AssertQuaternionApproximately(
                restRotation,
                boltHandle.localRotation,
                0.0001f);

            AmmoSnapshot beforeReload = fixture.Inventory.CurrentAmmunition;
            double reloadStartedAt = fixture.Clock.SimulationTimeSeconds;
            Assert.That(fixture.Controller.TryReload(), Is.True);
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Reloading));

            const float normalizedReloadPhase = 0.5f;
            double reloadPhaseTime =
                reloadStartedAt +
                definition.ReloadDurationSeconds *
                normalizedReloadPhase;
            fixture.Controller.TickForTests(reloadPhaseTime, 0.001f);
            Vector3 expectedReloadPosition =
                restPosition +
                Vector3.back *
                definition.BoltTravelMeters;
            Quaternion expectedReloadRotation =
                restRotation *
                Quaternion.AngleAxis(
                    definition.BoltLiftDegrees,
                    Vector3.forward);
            AssertVectorApproximately(
                expectedReloadPosition,
                boltHandle.localPosition,
                PositionTolerance);
            AssertQuaternionApproximately(
                expectedReloadRotation,
                boltHandle.localRotation,
                0.001f);

            // The same normalized phase must produce the same mechanism pose regardless of
            // presentation frame delta; only the SimulationClock-derived absolute time matters.
            fixture.Controller.TickForTests(reloadPhaseTime, 0.25f);
            AssertVectorApproximately(
                expectedReloadPosition,
                boltHandle.localPosition,
                PositionTolerance);
            AssertQuaternionApproximately(
                expectedReloadRotation,
                boltHandle.localRotation,
                0.001f);

            fixture.Controller.TickForTests(
                reloadStartedAt + definition.ReloadDurationSeconds,
                0.01f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            AssertVectorApproximately(
                restPosition,
                boltHandle.localPosition,
                0.000001f);
            AssertQuaternionApproximately(
                restRotation,
                boltHandle.localRotation,
                0.0001f);
            AmmoSnapshot afterReload = fixture.Inventory.CurrentAmmunition;
            int transferredRounds =
                beforeReload.MagazineCapacity -
                beforeReload.MagazineRounds;
            Assert.That(
                afterReload.MagazineRounds,
                Is.EqualTo(beforeReload.MagazineCapacity));
            Assert.That(
                afterReload.ReserveRounds,
                Is.EqualTo(beforeReload.ReserveRounds - transferredRounds));
            yield return null;
        }

        private SniperFixture CreateFixture()
        {
            const double fixedTickSeconds = 1d / 60d;
            const int playerWeaponLayer = 8;

            GameObject visualTemplate =
                CreateSceneObject("Stage19 Sniper Projectile Visual Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail = visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 2f;
            trail.minVertexDistance = 0.001f;
            trail.widthMultiplier = 0.01f;
            visualTemplate.SetActive(false);

            var clock = new SimulationClock(
                fixedTickSeconds,
                initialDeterministicSeed: 19019u,
                maximumTicksPerAdvance: 512);
            GameObject poolObject = CreateSceneObject("Stage19 Sniper Projectile Pool");
            ProjectilePool pool = poolObject.AddComponent<ProjectilePool>();
            var projectileDefinition = new ProjectileDefinition(
                ProjectileArchetype.SniperBullet,
                visualTemplate,
                prewarmCapacity: 1,
                physicalRadiusMeters: 0.0025f,
                massKilograms: 0.0113f,
                gravityScale: 0f,
                linearDragPerSecond: 0f,
                maximumLifetimeSeconds: 0.05f,
                maximumRangeMeters: 2000f,
                requestedImpactRadiusMeters: 0.11f,
                collisionMask: ~0,
                ImpactKind.Bullet);
            Assert.That(
                pool.Initialize(clock, new[] { projectileDefinition }),
                Is.True);

            GameObject root = CreateSceneObject("Stage19 Isolated Sniper Player");
            root.SetActive(false);
            root.transform.position = new Vector3(0f, 0.035f, 0f);

            CharacterController characterController =
                root.AddComponent<CharacterController>();
            characterController.height = 2f;
            characterController.radius = 0.3f;
            characterController.center = new Vector3(0f, 1f, 0f);

            Transform pitchPivot =
                CreateChild(root.transform, "PitchPivot", layer: 0).transform;
            pitchPivot.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject worldCameraObject =
                CreateChild(pitchPivot, "WorldCamera", layer: 0);
            Camera worldCamera = worldCameraObject.AddComponent<Camera>();
            worldCamera.fieldOfView = 68f;
            worldCamera.enabled = false;
            AudioListener listener =
                worldCameraObject.AddComponent<AudioListener>();
            listener.enabled = false;

            GameObject weaponCameraObject =
                CreateChild(pitchPivot, "WeaponCamera", layer: 0);
            Camera weaponCamera = weaponCameraObject.AddComponent<Camera>();
            weaponCamera.fieldOfView = 52f;
            weaponCamera.enabled = false;

            GameObject viewmodelHost =
                CreateChild(pitchPivot, "ViewmodelHost", playerWeaponLayer);
            GameObject motionRoot =
                CreateChild(viewmodelHost.transform, "MotionRoot", playerWeaponLayer);
            var slots = new GameObject[PlayerWeaponViewmodel.RequiredSlotCount];
            Transform sniperBoltHandle = null;
            for (int index = 0; index < slots.Length; index++)
            {
                string slotName = index == SniperSlotIndex
                    ? "VM_Stage19_SniperRifle"
                    : "VM_Stage19_Slot_" + (index + 1);
                GameObject slot =
                    CreateChild(motionRoot.transform, slotName, playerWeaponLayer);
                slots[index] = slot;

                GameObject muzzle =
                    CreateChild(slot.transform, "Muzzle", playerWeaponLayer);
                muzzle.transform.localPosition = new Vector3(0f, 0f, 0.65f);
                GameObject aimReference =
                    CreateChild(slot.transform, "AimReference", playerWeaponLayer);
                aimReference.transform.localPosition = new Vector3(0f, 0f, 1f);

                if (index == SniperSlotIndex)
                {
                    GameObject bolt = CreateChild(
                        slot.transform,
                        "ProceduralBoltHandle",
                        playerWeaponLayer);
                    bolt.transform.localPosition =
                        new Vector3(0.021f, 0.014f, 0.037f);
                    bolt.transform.localRotation =
                        Quaternion.Euler(5f, 7f, 11f);
                    sniperBoltHandle = bolt.transform;
                }
            }

            PlayerWeaponViewmodel viewmodel =
                viewmodelHost.AddComponent<PlayerWeaponViewmodel>();
            SetPrivateField(viewmodel, "motionRoot", motionRoot.transform);
            SetPrivateField(viewmodel, "weaponSlots", slots);

            GameObject scopeObject =
                CreateChild(pitchPivot, "Stage19 Scope Overlay", layer: 5);
            WeaponScopeOverlay scopeOverlay =
                scopeObject.AddComponent<WeaponScopeOverlay>();

            FirstPersonPlayerController playerController =
                root.AddComponent<FirstPersonPlayerController>();
            SetPrivateField(playerController, "pitchPivot", pitchPivot);
            SetPrivateField(playerController, "headBobEnabled", false);

            FirstPersonCameraRig cameraRig =
                root.AddComponent<FirstPersonCameraRig>();
            SetPrivateField(cameraRig, "worldCamera", worldCamera);
            SetPrivateField(cameraRig, "weaponCamera", weaponCamera);
            SetPrivateField(cameraRig, "playerWeaponLayer", playerWeaponLayer);

            var definitions =
                new WeaponDefinition[WeaponInventory.RequiredWeaponCount];
            for (int index = 0; index < definitions.Length; index++)
            {
                definitions[index] = CreateWeaponDefinition(
                    index,
                    slots[index],
                    visualTemplate);
            }

            WeaponInventory inventory = root.AddComponent<WeaponInventory>();
            inventory.ConfigureForTests(definitions, viewmodel);
            WeaponController controller = root.AddComponent<WeaponController>();
            controller.ConfigureForTests(
                inventory,
                cameraRig,
                clock,
                pool,
                root.transform,
                collisionMask: ~0,
                configuredPlayerController: playerController,
                configuredScopeOverlay: scopeOverlay);

            GameObject ground = CreateSceneObject("Stage19 Fixture Ground");
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            BoxCollider groundCollider = ground.AddComponent<BoxCollider>();
            groundCollider.size = new Vector3(100f, 0.2f, 100f);
            Physics.SyncTransforms();

            root.SetActive(true);
            Assert.That(controller.Initialize(), Is.True);
            var result = new SniperFixture(
                root,
                clock,
                pool,
                controller,
                inventory,
                cameraRig,
                playerController,
                viewmodel,
                scopeOverlay,
                definitions,
                sniperBoltHandle);
            result.AdvanceUntilIdle();
            Assert.That(controller.TrySelectSlot(SniperSlotIndex), Is.True);
            result.AdvanceUntilIdle();
            return result;
        }

        private static WeaponDefinition CreateWeaponDefinition(
            int slotIndex,
            GameObject viewmodelPrefab,
            GameObject projectilePrefab)
        {
            bool isSniper = slotIndex == SniperSlotIndex;
            WeaponDefinition definition =
                ScriptableObject.CreateInstance<WeaponDefinition>();
            definition.name = isSniper
                ? "WD_Stage19_ProductionLikeSniper"
                : "WD_Stage19_Fixture_" + (slotIndex + 1);

            SetPrivateField(definition, "stableId", (uint)(19101 + slotIndex));
            SetPrivateField(
                definition,
                "displayName",
                isSniper ? "Sniper Rifle" : "Fixture Weapon " + (slotIndex + 1));
            SetPrivateField(
                definition,
                "fireMode",
                WeaponFireMode.SemiAutomatic);
            SetPrivateField(
                definition,
                "roundsPerMinute",
                isSniper ? SniperRoundsPerMinute : 300f);
            SetPrivateField(
                definition,
                "magazineCapacity",
                isSniper ? 5 : 12);
            SetPrivateField(
                definition,
                "reserveRounds",
                isSniper ? 25 : 36);
            SetPrivateField(
                definition,
                "reloadDurationSeconds",
                isSniper ? 2.35f : 1f);
            SetPrivateField(
                definition,
                "equipDurationSeconds",
                isSniper ? 0.34f : 0.05f);
            SetPrivateField(
                definition,
                "projectileArchetype",
                ProjectileArchetype.SniperBullet);
            SetPrivateField(definition, "projectilePrefab", projectilePrefab);
            SetPrivateField(
                definition,
                "muzzleVelocityMetersPerSecond",
                isSniper ? SniperMuzzleVelocityMetersPerSecond : 300f);
            SetPrivateField(
                definition,
                "projectileMassKilograms",
                isSniper ? 0.0113f : 0.008f);
            SetPrivateField(definition, "gravityScale", isSniper ? 1f : 0f);
            SetPrivateField(
                definition,
                "linearDragPerSecond",
                isSniper ? 0.001f : 0f);
            SetPrivateField(
                definition,
                "maximumLifetimeSeconds",
                isSniper ? 4f : 1f);
            SetPrivateField(
                definition,
                "maximumRangeMeters",
                isSniper ? 1500f : 500f);
            SetPrivateField(
                definition,
                "requestedImpactRadiusMeters",
                isSniper ? 0.11f : 0.08f);
            SetPrivateField(definition, "pelletsPerShot", 1);
            SetPrivateField(
                definition,
                "spreadHalfAngleDegrees",
                isSniper ? 0.02f : 0f);
            SetPrivateField(
                definition,
                "spreadSeedPolicy",
                SpreadSeedPolicy.StableWeaponSequence);
            SetPrivateField(definition, "deformationEnergyMultiplier", 1f);
            SetPrivateField(definition, "deformationRadiusMultiplier", 1f);
            SetPrivateField(definition, "viewmodelPrefab", viewmodelPrefab);
            SetPrivateField(
                definition,
                "recoilDistanceMeters",
                isSniper ? 0.072f : 0.02f);
            SetPrivateField(
                definition,
                "recoilPitchDegrees",
                isSniper ? 11f : 3f);
            SetPrivateField(
                definition,
                "recoilReturnMetersPerSecond",
                isSniper ? 0.42f : 0.7f);
            SetPrivateField(
                definition,
                "swayDistanceMeters",
                isSniper ? 0.0035f : 0.008f);
            SetPrivateField(
                definition,
                "swayRotationDegrees",
                isSniper ? 0.75f : 1.5f);
            SetPrivateField(
                definition,
                "swayResponsePerSecond",
                isSniper ? 8.5f : 12f);
            SetPrivateField(
                definition,
                "aimFieldOfViewDegrees",
                isSniper ? 24f : 52f);
            SetPrivateField(
                definition,
                "aimTransitionSeconds",
                isSniper ? 0.22f : 0.14f);
            SetPrivateField(
                definition,
                "aimPresentationMode",
                isSniper
                    ? WeaponAimPresentationMode.ScopeOverlay
                    : WeaponAimPresentationMode.Standard);
            SetPrivateField(
                definition,
                "cameraRecoilPitchDegrees",
                isSniper ? 5.2f : 1f);
            SetPrivateField(
                definition,
                "cameraRecoilRecoveryDegreesPerSecond",
                isSniper ? 8f : 14f);
            SetPrivateField(definition, "usesProceduralBolt", isSniper);
            SetPrivateField(
                definition,
                "boltTravelMeters",
                isSniper ? 0.075f : 0f);
            SetPrivateField(
                definition,
                "boltLiftDegrees",
                isSniper ? 55f : 0f);

            Assert.That(
                definition.TryValidate(out string error),
                Is.True,
                error);
            return definition;
        }

        private Stage19SniperImpactReceiverSpy CreateReceiverWall(
            string name,
            Vector3 position,
            Vector3 size,
            out BoxCollider collider)
        {
            GameObject target = CreateSceneObject(name);
            target.transform.position = position;
            collider = target.AddComponent<BoxCollider>();
            collider.size = size;
            return target.AddComponent<Stage19SniperImpactReceiverSpy>();
        }

        private GameObject CreateSceneObject(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, testScene);
            return instance;
        }

        private static GameObject CreateChild(
            Transform parent,
            string name,
            int layer)
        {
            var child = new GameObject(name);
            child.layer = layer;
            child.transform.SetParent(parent, worldPositionStays: false);
            return child;
        }

        private static void SetPrivateField<T>(
            object target,
            string fieldName,
            T value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(
                field,
                Is.Not.Null,
                target.GetType().Name + "." + fieldName + " was not found.");
            field.SetValue(target, value);
        }

        private static void AssertIntermediateSample(
            in ProjectileSample previous,
            in ProjectileSample current)
        {
            Assert.That(current.IsActive, Is.True);
            Assert.That(
                current.SimulationTickIndex,
                Is.GreaterThan(previous.SimulationTickIndex));
            Assert.That(current.AgeSeconds, Is.GreaterThan(previous.AgeSeconds));
            Assert.That(current.DistanceMeters, Is.GreaterThan(previous.DistanceMeters));
            AssertVectorApproximately(
                previous.Current.PositionMeters,
                current.Previous.PositionMeters,
                PositionTolerance);
        }

        private static void AssertVisualHeadMatchesSample(
            ProjectilePool pool,
            in ProjectileHandle handle,
            in ProjectileSample sample)
        {
            Assert.That(
                pool.TryGetVisual(in handle, out BallisticProjectile visual),
                Is.True);
            Assert.That(visual, Is.Not.Null);
            AssertVectorApproximately(
                sample.Current.PositionMeters,
                visual.transform.position,
                PositionTolerance);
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

        private static void AssertQuaternionApproximately(
            Quaternion expected,
            Quaternion actual,
            float toleranceDegrees)
        {
            Assert.That(
                Quaternion.Angle(expected, actual),
                Is.LessThanOrEqualTo(toleranceDegrees));
        }

        private sealed class SniperFixture : IDisposable
        {
            private readonly WeaponDefinition[] definitions;

            public SniperFixture(
                GameObject root,
                SimulationClock clock,
                ProjectilePool pool,
                WeaponController controller,
                WeaponInventory inventory,
                FirstPersonCameraRig cameraRig,
                FirstPersonPlayerController playerController,
                PlayerWeaponViewmodel viewmodel,
                WeaponScopeOverlay scopeOverlay,
                WeaponDefinition[] definitions,
                Transform expectedSniperBoltHandle)
            {
                Root = root;
                Clock = clock;
                Pool = pool;
                Controller = controller;
                Inventory = inventory;
                CameraRig = cameraRig;
                PlayerController = playerController;
                Viewmodel = viewmodel;
                ScopeOverlay = scopeOverlay;
                this.definitions = definitions;
                ExpectedSniperBoltHandle = expectedSniperBoltHandle;
            }

            public GameObject Root { get; }
            public SimulationClock Clock { get; }
            public ProjectilePool Pool { get; }
            public WeaponController Controller { get; }
            public WeaponInventory Inventory { get; }
            public FirstPersonCameraRig CameraRig { get; }
            public FirstPersonPlayerController PlayerController { get; }
            public PlayerWeaponViewmodel Viewmodel { get; }
            public WeaponScopeOverlay ScopeOverlay { get; }
            public Transform ExpectedSniperBoltHandle { get; }
            public WeaponDefinition SniperDefinition =>
                definitions[SniperSlotIndex];

            public int AdvanceOneTick()
            {
                return Clock.Advance(Clock.FixedTickSeconds);
            }

            public void AdvanceUntilIdle()
            {
                const int guardLimit = 512;
                for (int guard = 0;
                     guard < guardLimit &&
                     Inventory.CurrentState != WeaponState.Idle;
                     guard++)
                {
                    Assert.That(AdvanceOneTick(), Is.EqualTo(1));
                    Controller.TickForTests(
                        Clock.SimulationTimeSeconds,
                        (float)Clock.FixedTickSeconds);
                }

                Assert.That(Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            }

            public ProjectileHandle SpawnDirect(
                Vector3 position,
                Vector3 velocity)
            {
                var request = new ProjectileSpawnRequest(
                    ProjectileArchetype.SniperBullet,
                    position,
                    velocity,
                    ownerRoot: null);
                Assert.That(
                    Pool.TrySpawn(
                        in request,
                        out ProjectileHandle handle,
                        out ProjectileSpawnFailure failure),
                    Is.True,
                    failure.ToString());
                Assert.That(handle.IsValid, Is.True);
                return handle;
            }

            public void Dispose()
            {
                if (!Clock.IsDisposed)
                {
                    Clock.Dispose();
                }

                for (int index = 0; index < definitions.Length; index++)
                {
                    if (definitions[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(definitions[index]);
                    }
                }
            }
        }
    }

    public sealed class Stage19SniperImpactReceiverSpy :
        MonoBehaviour,
        IImpactReceiver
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
