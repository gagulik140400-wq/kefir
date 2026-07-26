using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage20ShotgunBatchingPlayModeTests
    {
        private const int ShotgunSlotIndex = 1;
        private const int PelletCount = 10;
        private const int PlayerWeaponLayer = 8;
        private const uint ShotgunWeaponId = 20022u;
        private const uint TargetId = 200200u;
        private const uint ClockSeed = 20020u;
        private const double FixedTickSeconds = 1d / 60d;
        private const float PositionTolerance = 0.0001f;

        private Scene previousActiveScene;
        private Scene testScene;
        private PhysicsScene physicsScene;
        private ShotgunFixture fixture;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousActiveScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene(
                "Stage20 Shotgun Batching " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            Assert.That(testScene.IsValid(), Is.True);
            Assert.That(SceneManager.SetActiveScene(testScene), Is.True);
            physicsScene = testScene.GetPhysicsScene();
            Assert.That(physicsScene.IsValid(), Is.True);

            fixture = CreateFixture();
            yield return null;

            Assert.That(fixture.Controller.IsInitialized, Is.True);
            Assert.That(
                fixture.Inventory.SelectedSlotIndex,
                Is.EqualTo(ShotgunSlotIndex));
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Idle));
            Assert.That(
                fixture.Viewmodel.CurrentProceduralPumpHandle,
                Is.SameAs(fixture.PumpHandle));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }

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
        public IEnumerator FixedSeedTenPhysicalPelletsProduceOneMeshBatch()
        {
            DeformationBatchDiagnostics before =
                fixture.Target.BatchDiagnostics;
            ProjectilePoolDiagnostics poolBefore = fixture.Pool.Diagnostics;
            int ballisticObjectCountBefore =
                CountAllBallisticProjectileObjects();
            var impactEvents = new ProjectileImpactEvent[PelletCount];
            int impactEventCount = 0;
            int effectEventCount = 0;
            int fireRequestEventCount = 0;
            FireRequest firedRequest = default;
            fixture.Pool.ImpactDispatched += impactEvent =>
            {
                if (impactEventCount < impactEvents.Length)
                {
                    impactEvents[impactEventCount] = impactEvent;
                }

                impactEventCount++;
            };
            fixture.Target.ImpactEffectEmitted += _ => effectEventCount++;
            fixture.Controller.FireRequested += request =>
            {
                firedRequest = request;
                fireRequestEventCount++;
            };

            long tickBeforeFire = fixture.Clock.TickIndex;
            AmmoSnapshot ammoBefore = fixture.Inventory.CurrentAmmunition;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            Assert.That(fireRequestEventCount, Is.EqualTo(1));
            Assert.That(firedRequest.IsValid, Is.True);

            WeaponShotDiagnostics shot =
                fixture.Controller.LastShotDiagnostics;
            Assert.That(shot.Accepted, Is.True);
            Assert.That(shot.Rejection, Is.EqualTo(WeaponFireRejection.None));
            Assert.That(shot.WeaponId, Is.EqualTo(ShotgunWeaponId));
            Assert.That(shot.ShotSequence, Is.EqualTo(1UL));
            Assert.That(shot.ShotSeed, Is.EqualTo(firedRequest.SpreadSeed));
            Assert.That(
                shot.ShotSeed,
                Is.EqualTo(firedRequest.Timestamp.DeterministicSeed));
            Assert.That(shot.RequestedProjectileCount, Is.EqualTo(PelletCount));
            Assert.That(shot.SpawnedProjectileCount, Is.EqualTo(PelletCount));
            Assert.That(
                fixture.Controller.LastSpawnedProjectileCount,
                Is.EqualTo(PelletCount));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(ammoBefore.MagazineRounds - 1));
            Assert.That(
                fixture.Pool.Diagnostics.SpawnCount,
                Is.EqualTo(poolBefore.SpawnCount + PelletCount));
            AssertFixedClockSeed(
                tickBeforeFire,
                firedRequest.Timestamp,
                shot.ShotSeed);

            var handles = new ProjectileHandle[PelletCount];
            var pelletSeeds = new uint[PelletCount];
            uint previousActivationId = 0u;
            for (int pelletIndex = 0; pelletIndex < PelletCount; pelletIndex++)
            {
                Assert.That(
                    fixture.Controller.TryGetLastSpawnedProjectile(
                        pelletIndex,
                        out ProjectileHandle handle,
                        out uint pelletSeed),
                    Is.True);
                handles[pelletIndex] = handle;
                pelletSeeds[pelletIndex] = pelletSeed;
                Assert.That(handle.ActivationId, Is.GreaterThan(previousActivationId));
                previousActivationId = handle.ActivationId;
                Assert.That(
                    firedRequest.TryGetPelletSeed(
                        pelletIndex,
                        out uint requestPelletSeed),
                    Is.True);
                Assert.That(pelletSeed, Is.EqualTo(requestPelletSeed));

                for (int earlier = 0; earlier < pelletIndex; earlier++)
                {
                    Assert.That(
                        pelletSeed,
                        Is.Not.EqualTo(pelletSeeds[earlier]),
                        "Each physical pellet must retain a unique derived seed.");
                }

                Assert.That(
                    fixture.Pool.TryGetSample(
                        in handle,
                        out ProjectileSample initial),
                    Is.True);
                Assert.That(initial.IsActive, Is.True);
                Assert.That(
                    initial.Archetype,
                    Is.EqualTo(ProjectileArchetype.ShotgunPellet));
                AssertReplayIdentity(
                    initial.ReplayIdentity,
                    pelletIndex,
                    pelletSeed);
                AssertVectorApproximately(
                    firedRequest.MuzzlePositionMeters,
                    initial.Current.PositionMeters,
                    PositionTolerance);
                Assert.That(
                    fixture.Pool.TryGetVisual(
                        in handle,
                        out BallisticProjectile visual),
                    Is.True);
                Assert.That(visual.gameObject.activeSelf, Is.True);
                Assert.That(visual.PrimaryTrail, Is.Not.Null);
                Assert.That(visual.PrimaryTrail.emitting, Is.True);
            }

            Assert.That(
                fixture.Controller.TryGetLastSpawnedProjectile(
                    PelletCount,
                    out _,
                    out _),
                Is.False);

            // Let the active TrailRenderers sample the common muzzle position without advancing
            // the manual SimulationClock. The following fixed tick then produces a factual streak
            // whose head is still asserted against the projectile sample.
            yield return null;
            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            for (int pelletIndex = 0; pelletIndex < PelletCount; pelletIndex++)
            {
                ProjectileHandle handle = handles[pelletIndex];
                Assert.That(
                    fixture.Pool.TryGetSample(
                        in handle,
                        out ProjectileSample intermediate),
                    Is.True);
                Assert.That(intermediate.IsActive, Is.True);
                Assert.That(intermediate.DistanceMeters, Is.GreaterThan(0f));
                Assert.That(intermediate.DistanceMeters, Is.LessThan(9f));
                AssertReplayIdentity(
                    intermediate.ReplayIdentity,
                    pelletIndex,
                    pelletSeeds[pelletIndex]);
                AssertVisualHeadMatchesSample(
                    fixture.Pool,
                    in handle,
                    in intermediate);
            }

            // The manual clock remains stopped while one render frame records the ten physical
            // head positions into their TrailRenderers. This is evidence of live pooled flight,
            // not a separate raycast/pattern preview.
            yield return null;
            CapturePhysicalPelletEvidence(fixture.WorldCamera);

            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Batcher.FlushPendingForTests(frameToken: -20020),
                Is.EqualTo(1));

            DeformationBatchDiagnostics diagnostics =
                fixture.Target.BatchDiagnostics;
            Assert.That(
                fixture.Target.LastBatchResult.Status,
                Is.EqualTo(DeformationResultStatus.Applied));
            Assert.That(
                fixture.Target.LastBatchResult.RequestCount,
                Is.EqualTo(PelletCount));
            Assert.That(fixture.Target.LastBatchResult.UploadPlanned, Is.True);
            Assert.That(diagnostics.LastTickIndex, Is.GreaterThanOrEqualTo(0L));
            Assert.That(diagnostics.HitCount, Is.EqualTo(PelletCount));
            Assert.That(
                diagnostics.MeshBatchCount,
                Is.EqualTo(before.MeshBatchCount + 1L));
            Assert.That(
                diagnostics.PositionUploadCount,
                Is.EqualTo(before.PositionUploadCount + 1L));
            Assert.That(
                diagnostics.NormalSolveCount,
                Is.EqualTo(before.NormalSolveCount + 1L));
            Assert.That(
                diagnostics.NormalUploadCount,
                Is.EqualTo(before.NormalUploadCount + 1L));
            Assert.That(
                diagnostics.ColliderRecookCount,
                Is.EqualTo(before.ColliderRecookCount));
            Assert.That(diagnostics.RawEffectCount, Is.EqualTo(PelletCount));
            Assert.That(diagnostics.EmittedEffectCount, Is.InRange(1, 4));
            Assert.That(
                effectEventCount,
                Is.EqualTo(diagnostics.EmittedEffectCount));
            Assert.That(fixture.Batcher.CompletedPositionUploadCount, Is.EqualTo(1L));
            Assert.That(fixture.Batcher.CompletedNormalUploadCount, Is.EqualTo(1L));
            Assert.That(fixture.Target.ColliderPolicy, Is.EqualTo(ColliderUpdatePolicy.StaticProxy));
            Assert.That(fixture.Target.ColliderRecookCount, Is.Zero);

            Assert.That(impactEventCount, Is.EqualTo(PelletCount));
            Assert.That(fixture.Pool.ActiveCount, Is.Zero);
            Assert.That(
                fixture.Pool.Diagnostics.ImpactCount,
                Is.EqualTo(poolBefore.ImpactCount + PelletCount));
            Assert.That(
                fixture.Pool.Diagnostics.ReturnCount,
                Is.EqualTo(poolBefore.ReturnCount + PelletCount));
            ulong previousImpactSequence = 0UL;
            for (int pelletIndex = 0; pelletIndex < PelletCount; pelletIndex++)
            {
                ProjectileHandle handle = handles[pelletIndex];
                ProjectileImpactEvent impactEvent = impactEvents[pelletIndex];
                Assert.That(impactEvent.IsValid, Is.True);
                Assert.That(
                    impactEvent.Handle.ActivationId,
                    Is.EqualTo(handle.ActivationId));
                Assert.That(impactEvent.TargetId, Is.EqualTo(TargetId));
                Assert.That(
                    impactEvent.Impact.SourceId,
                    Is.EqualTo(handle.ActivationId));
                Assert.That(
                    impactEvent.Impact.Kind,
                    Is.EqualTo(ImpactKind.Pellet));
                Assert.That(
                    impactEvent.Impact.SimulationTickIndex,
                    Is.EqualTo(diagnostics.LastTickIndex));
                Assert.That(
                    impactEvent.Impact.SimulationSequenceId,
                    Is.GreaterThan(previousImpactSequence));
                previousImpactSequence =
                    impactEvent.Impact.SimulationSequenceId;
                AssertReplayIdentity(
                    impactEvent.ReplayIdentity,
                    pelletIndex,
                    pelletSeeds[pelletIndex]);

                Assert.That(
                    fixture.Pool.TryGetSample(
                        in handle,
                        out ProjectileSample terminal),
                    Is.True);
                Assert.That(terminal.IsActive, Is.False);
                Assert.That(
                    terminal.DespawnReason,
                    Is.EqualTo(ProjectileDespawnReason.ReceiverHit));
                Assert.That(
                    terminal.SimulationTickIndex,
                    Is.EqualTo(diagnostics.LastTickIndex));
                AssertReplayIdentity(
                    terminal.ReplayIdentity,
                    pelletIndex,
                    pelletSeeds[pelletIndex]);
                Assert.That(
                    fixture.Pool.TryGetVisual(
                        in handle,
                        out BallisticProjectile visual),
                    Is.True);
                Assert.That(visual.gameObject.activeSelf, Is.False);
                Assert.That(visual.PrimaryTrail.emitting, Is.False);
                Assert.That(visual.TrailPositionCount, Is.Zero);
            }

            Assert.That(
                CountAllBallisticProjectileObjects(),
                Is.EqualTo(ballisticObjectCountBefore),
                "The warmed pellet pool must not instantiate or destroy on trigger pull.");

            fixture.AdvanceControllerUntilIdle();
            System.GC.Collect();
            long allocatedBeforeSecondShot =
                System.GC.GetAllocatedBytesForCurrentThread();
            bool secondShotAccepted = fixture.Controller.TryFire();
            long allocatedAfterSecondShot =
                System.GC.GetAllocatedBytesForCurrentThread();
            Assert.That(secondShotAccepted, Is.True);
            Assert.That(
                allocatedAfterSecondShot - allocatedBeforeSecondShot,
                Is.Zero,
                "A warmed ten-pellet trigger transaction allocated managed memory.");
            Assert.That(
                CountAllBallisticProjectileObjects(),
                Is.EqualTo(ballisticObjectCountBefore));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Stage26TenPhysicalPelletsCaptureOneReversibleBatchPatch()
        {
            var timeline =
                new DeformationGeometryTimeline(20d, 4);
            Assert.That(timeline.BeginSession(1u, 0d), Is.True);
            int captureCount = 0;
            DeformationPatch captured = null;
            void Capture(in DeformationPatchCapture capture)
            {
                captureCount++;
                Assert.That(
                    timeline.TryAppendCapture(
                        in capture,
                        fixture.Target,
                        out captured),
                    Is.True);
            }

            fixture.Target.GeometryPatchCommitted += Capture;
            ulong beforeHash =
                fixture.Target.CalculateReplayMeshHash();
            Vector3[] sourceBefore =
                fixture.Target.SourceMesh.vertices;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            yield return null;
            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            yield return null;
            Assert.That(fixture.AdvanceOneTick(), Is.EqualTo(1));
            Assert.That(
                fixture.Batcher.FlushPendingForTests(-26001),
                Is.EqualTo(1));

            Assert.That(captureCount, Is.EqualTo(1));
            Assert.That(timeline.PatchCount, Is.EqualTo(1));
            Assert.That(captured, Is.Not.Null);
            Assert.That(
                captured.ImpactKind,
                Is.EqualTo(ImpactKind.Pellet));
            Assert.That(
                captured.ContributingImpactCount,
                Is.EqualTo(PelletCount));
            Assert.That(
                captured.MeshHashBefore,
                Is.EqualTo(beforeHash));
            ulong afterHash =
                fixture.Target.CalculateReplayMeshHash();
            Assert.That(
                captured.MeshHashAfter,
                Is.EqualTo(afterHash));
            for (int index = 1;
                 index < captured.VertexCount;
                 index++)
            {
                Assert.That(
                    captured.GetVertexIndex(index),
                    Is.GreaterThan(
                        captured.GetVertexIndex(index - 1)));
            }

            Assert.That(
                fixture.Clock.SetMode(
                    SimulationMode.Playback),
                Is.True);
            Assert.That(
                captured.ApplyBackward(fixture.Target),
                Is.True);
            Assert.That(
                fixture.Target.CalculateReplayMeshHash(),
                Is.EqualTo(beforeHash));
            fixture.Batcher.FlushPendingForTests(-26002);
            Assert.That(
                captured.ApplyForward(fixture.Target),
                Is.True);
            Assert.That(
                fixture.Target.CalculateReplayMeshHash(),
                Is.EqualTo(afterHash));
            fixture.Batcher.FlushPendingForTests(-26003);
            Assert.That(
                fixture.Target.SourceMesh.vertices,
                Is.EqualTo(sourceBefore));
            fixture.Target.GeometryPatchCommitted -= Capture;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PumpAndPerShellReloadUseClockNormalizedProgress()
        {
            WeaponDefinition definition = fixture.ShotgunDefinition;
            Transform pump = fixture.Viewmodel.CurrentProceduralPumpHandle;
            Assert.That(definition.ReloadMode, Is.EqualTo(WeaponReloadMode.PerShell));
            Assert.That(definition.UsesProceduralPump, Is.True);
            Assert.That(pump, Is.SameAs(fixture.PumpHandle));
            Vector3 restPosition = pump.localPosition;
            Quaternion restRotation = pump.localRotation;
            AmmoSnapshot before = fixture.Inventory.CurrentAmmunition;

            double firedAt = fixture.Clock.SimulationTimeSeconds;
            Assert.That(fixture.Controller.TryFire(), Is.True);
            double cooldownDuration = definition.ShotIntervalSeconds;
            fixture.AdvanceControllerToAtLeast(
                firedAt + (cooldownDuration * 0.5d));
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Cooldown));
            Assert.That(
                Vector3.Distance(restPosition, pump.localPosition),
                Is.GreaterThan(definition.PumpTravelMeters * 0.5f));
            Assert.That(
                Quaternion.Angle(restRotation, pump.localRotation),
                Is.LessThanOrEqualTo(0.0001f));

            fixture.AdvanceControllerToAtLeast(firedAt + cooldownDuration);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            AssertVectorApproximately(
                restPosition,
                pump.localPosition,
                0.000001f);
            Assert.That(
                Quaternion.Angle(restRotation, pump.localRotation),
                Is.LessThanOrEqualTo(0.0001f));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds - 1));

            for (int additionalShot = 0; additionalShot < 2; additionalShot++)
            {
                Assert.That(fixture.Controller.TryFire(), Is.True);
                fixture.AdvanceControllerUntilIdle();
            }

            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds - 3));
            int reserveBeforeReload =
                fixture.Inventory.CurrentAmmunition.ReserveRounds;
            double reloadStartedAt = fixture.Clock.SimulationTimeSeconds;
            Assert.That(fixture.Controller.TryReload(), Is.True);
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Reloading));
            fixture.Controller.TickForTests(
                reloadStartedAt + (definition.ReloadDurationSeconds * 3d) + 0.001d,
                0.001f);
            Assert.That(fixture.Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(before.MagazineRounds));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.ReserveRounds,
                Is.EqualTo(reserveBeforeReload - 3));

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator StableWeaponSequenceSeedsAreDistinctAndReplayRepeatable()
        {
            SetPrivateField(
                fixture.ShotgunDefinition,
                "spreadSeedPolicy",
                SpreadSeedPolicy.StableWeaponSequence);

            Assert.That(fixture.Controller.TryFire(), Is.True);
            WeaponShotDiagnostics first =
                fixture.Controller.LastShotDiagnostics;
            fixture.AdvanceControllerUntilIdle();
            Assert.That(fixture.Controller.TryFire(), Is.True);
            WeaponShotDiagnostics second =
                fixture.Controller.LastShotDiagnostics;

            Assert.That(first.Accepted, Is.True);
            Assert.That(second.Accepted, Is.True);
            Assert.That(first.ShotSequence, Is.EqualTo(1UL));
            Assert.That(second.ShotSequence, Is.EqualTo(2UL));
            Assert.That(first.ShotSeed, Is.Not.EqualTo(second.ShotSeed));
            Assert.That(
                first.ShotSeed,
                Is.EqualTo(
                    CalculateStableWeaponSeed(
                        ShotgunWeaponId,
                        first.ShotSequence)));
            Assert.That(
                second.ShotSeed,
                Is.EqualTo(
                    CalculateStableWeaponSeed(
                        ShotgunWeaponId,
                        second.ShotSequence)));
            Assert.That(
                CalculateStableWeaponSeed(ShotgunWeaponId, first.ShotSequence),
                Is.EqualTo(
                    CalculateStableWeaponSeed(
                        ShotgunWeaponId,
                        first.ShotSequence)));

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TwoDueTickGroupsCommitSeparatelyButUploadNormalsOnce()
        {
            DeformationBatchDiagnostics before =
                fixture.Target.BatchDiagnostics;
            long firstTick = fixture.Clock.TickIndex + 10L;
            long secondTick = firstTick + 1L;
            ulong sequence = 1000UL;

            QueueDirectImpact(firstTick, ++sequence, 0u, -0.12f);
            QueueDirectImpact(firstTick, ++sequence, 1u, 0.12f);
            QueueDirectImpact(secondTick, ++sequence, 2u, -0.16f);
            QueueDirectImpact(secondTick, ++sequence, 3u, 0f);
            QueueDirectImpact(secondTick, ++sequence, 4u, 0.16f);

            DeformationResult result =
                fixture.Target.ProcessPendingThroughTick(secondTick);
            Assert.That(result.Status, Is.EqualTo(DeformationResultStatus.Applied));
            Assert.That(result.RequestCount, Is.EqualTo(5));
            Assert.That(
                fixture.Batcher.FlushPendingForTests(frameToken: -20021),
                Is.EqualTo(1));

            DeformationBatchDiagnostics diagnostics =
                fixture.Target.BatchDiagnostics;
            Assert.That(
                diagnostics.MeshBatchCount,
                Is.EqualTo(before.MeshBatchCount + 2L),
                "Each SimulationTimestamp.TickIndex must own a separate accumulation/clamp commit.");
            Assert.That(
                diagnostics.NormalSolveCount,
                Is.EqualTo(before.NormalSolveCount + 1L));
            Assert.That(
                diagnostics.PositionUploadCount,
                Is.EqualTo(before.PositionUploadCount + 1L));
            Assert.That(
                diagnostics.NormalUploadCount,
                Is.EqualTo(before.NormalUploadCount + 1L));
            Assert.That(diagnostics.LastTickIndex, Is.EqualTo(secondTick));
            Assert.That(diagnostics.HitCount, Is.EqualTo(3));

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlaybackTickDoesNotCompleteReloadOrTransferShells()
        {
            Assert.That(fixture.Controller.TryFire(), Is.True);
            fixture.AdvanceControllerUntilIdle();
            Assert.That(fixture.Controller.TryReload(), Is.True);
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Reloading));
            AmmoSnapshot beforePlayback =
                fixture.Inventory.CurrentAmmunition;

            Assert.That(
                fixture.Clock.SetMode(SimulationMode.Playback),
                Is.True);
            fixture.Controller.TickForTests(
                fixture.Clock.SimulationTimeSeconds +
                (fixture.ShotgunDefinition.ReloadDurationSeconds * 10d),
                1f);
            Assert.That(
                fixture.Inventory.CurrentState,
                Is.EqualTo(WeaponState.Reloading));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(beforePlayback.MagazineRounds));
            Assert.That(
                fixture.Inventory.CurrentAmmunition.ReserveRounds,
                Is.EqualTo(beforePlayback.ReserveRounds));
            Assert.That(
                fixture.Clock.SetMode(SimulationMode.LiveRecording),
                Is.True);

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        private ShotgunFixture CreateFixture()
        {
            Shader projectileShader =
                Shader.Find("Universal Render Pipeline/Unlit");
            if (projectileShader == null)
            {
                projectileShader = Shader.Find("Unlit/Color");
            }

            Assert.That(projectileShader, Is.Not.Null);
            var projectileMaterial = new Material(projectileShader)
            {
                name = "Stage20_PhysicalPelletEvidence"
            };
            Color projectileColor = new Color(1f, 0.48f, 0.06f, 1f);
            if (projectileMaterial.HasProperty("_BaseColor"))
            {
                projectileMaterial.SetColor("_BaseColor", projectileColor);
            }

            if (projectileMaterial.HasProperty("_Color"))
            {
                projectileMaterial.SetColor("_Color", projectileColor);
            }

            Mesh visualHeadMesh = CreatePelletHeadMesh();
            GameObject visualTemplate =
                CreateSceneObject("Stage20 Pellet Visual Template");
            visualTemplate.AddComponent<BallisticProjectile>();
            TrailRenderer trail = visualTemplate.AddComponent<TrailRenderer>();
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 0.04f;
            trail.minVertexDistance = 0.001f;
            trail.startWidth = 0.008f;
            trail.endWidth = 0.002f;
            trail.startColor = projectileColor;
            trail.endColor = new Color(
                projectileColor.r,
                projectileColor.g,
                projectileColor.b,
                0f);
            trail.sharedMaterial = projectileMaterial;
            GameObject visualHead =
                CreateChild(visualTemplate.transform, "PhysicalPelletHead", layer: 0);
            MeshFilter visualHeadFilter = visualHead.AddComponent<MeshFilter>();
            visualHeadFilter.sharedMesh = visualHeadMesh;
            MeshRenderer visualHeadRenderer =
                visualHead.AddComponent<MeshRenderer>();
            visualHeadRenderer.sharedMaterial = projectileMaterial;
            visualTemplate.SetActive(false);

            var clock = new SimulationClock(
                FixedTickSeconds,
                ClockSeed,
                maximumTicksPerAdvance: 512);
            GameObject services = CreateSceneObject("Stage20 Isolated Services");
            MeshUpdateBatcher batcher =
                services.AddComponent<MeshUpdateBatcher>();
            Assert.That(batcher.InitializeOwned(clock), Is.True);
            ProjectilePool pool = services.AddComponent<ProjectilePool>();
            var projectileDefinition = new ProjectileDefinition(
                ProjectileArchetype.ShotgunPellet,
                visualTemplate,
                prewarmCapacity: 16,
                physicalRadiusMeters: 0.0035f,
                massKilograms: 0.0032f,
                gravityScale: 1f,
                linearDragPerSecond: 0.035f,
                maximumLifetimeSeconds: 0.55f,
                maximumRangeMeters: 45f,
                requestedImpactRadiusMeters: 0.0405f,
                collisionMask: ~0,
                ImpactKind.Pellet);
            Assert.That(
                pool.Initialize(clock, new[] { projectileDefinition }),
                Is.True);

            Mesh sourceMesh = CreateGridMesh();
            CreateOneVertexGroups(
                sourceMesh.vertexCount,
                out int[] vertexToGroup,
                out int[] groupOffsets,
                out int[] groupVertices);
            DeformationMeshBakeData bakeData =
                ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bakeData.SetBakedData(
                sourceMesh,
                "Stage20:shotgun-batching",
                0.0001f,
                ComputeGeometryFingerprint(sourceMesh),
                vertexToGroup,
                groupOffsets,
                groupVertices);
            MaterialImpactEffectProfile effectProfile =
                ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
            effectProfile.ConfigureForEditor(20020, Color.yellow);
            DeformationProfile profile =
                ScriptableObject.CreateInstance<DeformationProfile>();
            profile.ConfigureForEditor(
                configuredHardnessJoules: 20f,
                configuredRadiusMultiplier: 1f,
                configuredDepthMultiplier: 0.08f,
                configuredMaximumCumulativeDisplacementMeters: 0.08f,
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

            GameObject targetObject =
                CreateSceneObject("Stage20 Shotgun Batch Target");
            targetObject.SetActive(false);
            targetObject.transform.position = new Vector3(0f, 1.6f, 10f);
            MeshFilter filter = targetObject.AddComponent<MeshFilter>();
            filter.sharedMesh = sourceMesh;
            MeshRenderer targetRenderer =
                targetObject.AddComponent<MeshRenderer>();
            targetRenderer.enabled = false;
            BoxCollider proxy = targetObject.AddComponent<BoxCollider>();
            proxy.center = sourceMesh.bounds.center;
            proxy.size = new Vector3(
                sourceMesh.bounds.size.x,
                sourceMesh.bounds.size.y,
                0.002f);
            DeformableMesh target =
                targetObject.AddComponent<DeformableMesh>();
            target.ConfigureForEditor(profile, bakeData, TargetId);
            targetObject.SetActive(true);
            Assert.That(target.IsInitialized, Is.True);
            target.BindServicesForTests(clock, batcher);

            GameObject playerRoot =
                CreateSceneObject("Stage20 Isolated Shotgun Player");
            playerRoot.SetActive(false);
            Transform pitchPivot =
                CreateChild(playerRoot.transform, "PitchPivot", layer: 0).transform;
            pitchPivot.localPosition = new Vector3(0f, 1.6f, 0f);
            GameObject worldCameraObject =
                CreateChild(pitchPivot, "WorldCamera", layer: 0);
            Camera worldCamera = worldCameraObject.AddComponent<Camera>();
            worldCamera.fieldOfView = 68f;
            worldCamera.nearClipPlane = 0.05f;
            worldCamera.farClipPlane = 100f;
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = new Color(0.008f, 0.012f, 0.02f, 1f);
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
                CreateChild(pitchPivot, "ViewmodelHost", PlayerWeaponLayer);
            GameObject motionRoot =
                CreateChild(viewmodelHost.transform, "MotionRoot", PlayerWeaponLayer);
            var slots = new GameObject[PlayerWeaponViewmodel.RequiredSlotCount];
            Transform pumpHandle = null;
            for (int index = 0; index < slots.Length; index++)
            {
                string slotName = index == ShotgunSlotIndex
                    ? "VM_Stage20_PumpShotgun"
                    : "VM_Stage20_Fixture_" + (index + 1);
                GameObject slot =
                    CreateChild(motionRoot.transform, slotName, PlayerWeaponLayer);
                slots[index] = slot;
                GameObject muzzle =
                    CreateChild(slot.transform, "Muzzle", PlayerWeaponLayer);
                muzzle.transform.localPosition = new Vector3(0f, 0f, 0.65f);
                GameObject aimReference =
                    CreateChild(slot.transform, "AimReference", PlayerWeaponLayer);
                aimReference.transform.localPosition = new Vector3(0f, 0f, 1f);
                if (index == ShotgunSlotIndex)
                {
                    GameObject pump = CreateChild(
                        slot.transform,
                        "ProceduralPumpHandle",
                        PlayerWeaponLayer);
                    pump.transform.localPosition =
                        new Vector3(0f, -0.06f, 0.25f);
                    pump.transform.localRotation =
                        Quaternion.Euler(0f, 0f, 0f);
                    pumpHandle = pump.transform;
                }
            }

            PlayerWeaponViewmodel viewmodel =
                viewmodelHost.AddComponent<PlayerWeaponViewmodel>();
            SetPrivateField(viewmodel, "motionRoot", motionRoot.transform);
            SetPrivateField(viewmodel, "weaponSlots", slots);
            SetPrivateField(viewmodel, "hipLocalPosition", Vector3.zero);
            SetPrivateField(viewmodel, "aimLocalPosition", Vector3.zero);
            SetPrivateField(viewmodel, "restLocalEulerDegrees", Vector3.zero);

            FirstPersonCameraRig cameraRig =
                playerRoot.AddComponent<FirstPersonCameraRig>();
            SetPrivateField(cameraRig, "worldCamera", worldCamera);
            SetPrivateField(cameraRig, "weaponCamera", weaponCamera);
            SetPrivateField(cameraRig, "playerWeaponLayer", PlayerWeaponLayer);

            var definitions =
                new WeaponDefinition[WeaponInventory.RequiredWeaponCount];
            for (int index = 0; index < definitions.Length; index++)
            {
                definitions[index] = CreateWeaponDefinition(
                    index,
                    slots[index],
                    visualTemplate);
            }

            WeaponInventory inventory =
                playerRoot.AddComponent<WeaponInventory>();
            inventory.ConfigureForTests(definitions, viewmodel);
            WeaponController controller =
                playerRoot.AddComponent<WeaponController>();
            controller.ConfigureForTests(
                inventory,
                cameraRig,
                clock,
                pool,
                playerRoot.transform,
                collisionMask: ~0);
            playerRoot.SetActive(true);
            Assert.That(controller.Initialize(), Is.True);
            Physics.SyncTransforms();

            var result = new ShotgunFixture(
                clock,
                pool,
                batcher,
                target,
                controller,
                inventory,
                viewmodel,
                pumpHandle,
                worldCamera,
                definitions,
                sourceMesh,
                visualHeadMesh,
                projectileMaterial,
                bakeData,
                effectProfile,
                profile);
            result.AdvanceControllerUntilIdle();
            Assert.That(controller.TrySelectSlot(ShotgunSlotIndex), Is.True);
            result.AdvanceControllerUntilIdle();
            Physics.SyncTransforms();
            return result;
        }

        private static WeaponDefinition CreateWeaponDefinition(
            int slotIndex,
            GameObject viewmodelPrefab,
            GameObject projectilePrefab)
        {
            bool isShotgun = slotIndex == ShotgunSlotIndex;
            WeaponDefinition definition =
                ScriptableObject.CreateInstance<WeaponDefinition>();
            definition.name = isShotgun
                ? "WD_Stage20_PumpShotgun"
                : "WD_Stage20_Fixture_" + (slotIndex + 1);
            SetPrivateField(definition, "stableId", (uint)(20021 + slotIndex));
            SetPrivateField(
                definition,
                "displayName",
                isShotgun
                    ? "Pump Shotgun"
                    : "Fixture Weapon " + (slotIndex + 1));
            SetPrivateField(
                definition,
                "fireMode",
                WeaponFireMode.SemiAutomatic);
            SetPrivateField(definition, "roundsPerMinute", isShotgun ? 70f : 300f);
            SetPrivateField(definition, "magazineCapacity", isShotgun ? 6 : 12);
            SetPrivateField(definition, "reserveRounds", isShotgun ? 30 : 36);
            SetPrivateField(
                definition,
                "reloadMode",
                isShotgun
                    ? WeaponReloadMode.PerShell
                    : WeaponReloadMode.Magazine);
            SetPrivateField(
                definition,
                "reloadDurationSeconds",
                isShotgun ? 0.62f : 1f);
            SetPrivateField(definition, "equipDurationSeconds", 0.05f);
            SetPrivateField(
                definition,
                "projectileArchetype",
                ProjectileArchetype.ShotgunPellet);
            SetPrivateField(definition, "projectilePrefab", projectilePrefab);
            SetPrivateField(
                definition,
                "muzzleVelocityMetersPerSecond",
                isShotgun ? 320f : 300f);
            SetPrivateField(
                definition,
                "projectileMassKilograms",
                isShotgun ? 0.0032f : 0.003f);
            SetPrivateField(definition, "gravityScale", isShotgun ? 1f : 0f);
            SetPrivateField(
                definition,
                "linearDragPerSecond",
                isShotgun ? 0.035f : 0f);
            SetPrivateField(
                definition,
                "maximumLifetimeSeconds",
                isShotgun ? 0.55f : 1f);
            SetPrivateField(
                definition,
                "maximumRangeMeters",
                isShotgun ? 45f : 100f);
            SetPrivateField(
                definition,
                "requestedImpactRadiusMeters",
                isShotgun ? 0.045f : 0.04f);
            SetPrivateField(definition, "pelletsPerShot", isShotgun ? PelletCount : 1);
            SetPrivateField(
                definition,
                "spreadHalfAngleDegrees",
                isShotgun ? 2.75f : 0f);
            SetPrivateField(
                definition,
                "spreadSeedPolicy",
                SpreadSeedPolicy.SimulationEvent);
            SetPrivateField(
                definition,
                "deformationEnergyMultiplier",
                isShotgun ? 0.72f : 1f);
            SetPrivateField(
                definition,
                "deformationRadiusMultiplier",
                isShotgun ? 0.9f : 1f);
            SetPrivateField(definition, "viewmodelPrefab", viewmodelPrefab);
            SetPrivateField(
                definition,
                "recoilDistanceMeters",
                isShotgun ? 0.09f : 0.02f);
            SetPrivateField(
                definition,
                "recoilPitchDegrees",
                isShotgun ? 13f : 3f);
            SetPrivateField(
                definition,
                "recoilReturnMetersPerSecond",
                isShotgun ? 0.48f : 0.7f);
            SetPrivateField(
                definition,
                "swayDistanceMeters",
                isShotgun ? 0.0065f : 0.008f);
            SetPrivateField(
                definition,
                "swayRotationDegrees",
                isShotgun ? 1.25f : 1.5f);
            SetPrivateField(
                definition,
                "swayResponsePerSecond",
                isShotgun ? 9.5f : 12f);
            SetPrivateField(
                definition,
                "aimFieldOfViewDegrees",
                isShotgun ? 56f : 52f);
            SetPrivateField(
                definition,
                "aimTransitionSeconds",
                isShotgun ? 0.13f : 0.14f);
            SetPrivateField(
                definition,
                "cameraRecoilPitchDegrees",
                isShotgun ? 3.8f : 1f);
            SetPrivateField(
                definition,
                "cameraRecoilRecoveryDegreesPerSecond",
                isShotgun ? 13f : 14f);
            SetPrivateField(definition, "usesProceduralPump", isShotgun);
            SetPrivateField(
                definition,
                "pumpTravelMeters",
                isShotgun ? 0.105f : 0f);

            Assert.That(
                definition.TryValidate(out string error),
                Is.True,
                error);
            return definition;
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

        private void QueueDirectImpact(
            long tickIndex,
            ulong sequenceId,
            uint pelletIndex,
            float localX)
        {
            var timestamp = new SimulationTimestamp(
                tickIndex * FixedTickSeconds,
                tickIndex,
                sequenceId,
                unchecked(0x20B000u + pelletIndex));
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    new Vector3(localX, 1.6f, 10f),
                    Vector3.forward,
                    0.12f,
                    0.018f,
                    0.08f,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    in timestamp,
                    timestamp.DeterministicSeed,
                    22000u + pelletIndex,
                    ImpactKind.Pellet,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            Assert.That(
                fixture.Target.TryQueueRequest(in request, out _),
                Is.True);
        }

        private static uint CalculateStableWeaponSeed(
            uint weaponId,
            ulong shotSequence)
        {
            uint sequenceLow = unchecked((uint)shotSequence);
            uint sequenceHigh = unchecked((uint)(shotSequence >> 32));
            uint seed = DeterministicImpactRandom.Hash(
                weaponId,
                sequenceLow ^ 0xA511E9B3u);
            seed = DeterministicImpactRandom.Hash(
                seed,
                sequenceHigh ^ 0x63D83595u);
            return seed != 0u ? seed : 1u;
        }

        private static Mesh CreatePelletHeadMesh()
        {
            const float radius = 0.014f;
            var mesh = new Mesh { name = "Stage20_PhysicalPelletHead" };
            mesh.vertices = new[]
            {
                new Vector3(0f, radius, 0f),
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, -radius),
                new Vector3(0f, -radius, 0f)
            };
            mesh.triangles = new[]
            {
                0, 2, 1,
                0, 3, 2,
                0, 4, 3,
                0, 1, 4,
                5, 1, 2,
                5, 2, 3,
                5, 3, 4,
                5, 4, 1
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CapturePhysicalPelletEvidence(Camera camera)
        {
            Assert.That(camera, Is.Not.Null);
            Vector3 cameraPosition = new Vector3(2.6f, 2.2f, 3.1f);
            Vector3 pelletCloudCenter = new Vector3(0f, 1.58f, 5.82f);
            camera.transform.SetPositionAndRotation(
                cameraPosition,
                Quaternion.LookRotation(
                    pelletCloudCenter - cameraPosition,
                    Vector3.up));
            camera.fieldOfView = 34f;
            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;
            string outputPath = Path.GetFullPath(
                Path.Combine(
                    projectRoot,
                    "work",
                    "stage20",
                    "visual",
                    "shotgun_physical_pellets.png"));
            string rootedPrefix =
                projectRoot.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            Assert.That(
                outputPath.StartsWith(
                    rootedPrefix,
                    StringComparison.OrdinalIgnoreCase),
                Is.True,
                "Visual evidence path escaped the Unity project root.");
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var renderTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32);
            var readback = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = renderTexture;
                renderTexture.Create();
                camera.Render();
                RenderTexture.active = renderTexture;
                readback.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
                readback.Apply(false, false);
                File.WriteAllBytes(outputPath, readback.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                renderTexture.Release();
                UnityEngine.Object.DestroyImmediate(readback);
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }

            Assert.That(File.Exists(outputPath), Is.True);
            Assert.That(new FileInfo(outputPath).Length, Is.GreaterThan(1024L));
        }

        private static Mesh CreateGridMesh()
        {
            const int side = 51;
            const float spacing = 0.04f;
            var mesh = new Mesh { name = "Stage20_ShotgunBatchGrid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = (y * side) + x;
                    vertices[index] = new Vector3(
                        (x * spacing) - half,
                        (y * spacing) - half,
                        0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                }
            }

            var triangles = new int[(side - 1) * (side - 1) * 6];
            int output = 0;
            for (int y = 0; y < side - 1; y++)
            {
                for (int x = 0; x < side - 1; x++)
                {
                    int a = (y * side) + x;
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
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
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
                        writer.Write((int)mesh.GetTopology(submeshIndex));
                        int[] indices = mesh.GetIndices(submeshIndex, true);
                        writer.Write(indices.Length);
                        for (int index = 0; index < indices.Length; index++)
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

        private static void AssertFixedClockSeed(
            long tickBeforeFire,
            in SimulationTimestamp actualTimestamp,
            uint actualShotSeed)
        {
            using (var referenceClock = new SimulationClock(
                       FixedTickSeconds,
                       ClockSeed,
                       maximumTicksPerAdvance: 512))
            {
                for (long tick = 0; tick < tickBeforeFire; tick++)
                {
                    Assert.That(
                        referenceClock.Advance(referenceClock.FixedTickSeconds),
                        Is.EqualTo(1));
                }

                SimulationTimestamp expected =
                    referenceClock.CreateEventTimestamp();
                Assert.That(actualTimestamp.TickIndex, Is.EqualTo(expected.TickIndex));
                Assert.That(
                    actualTimestamp.SequenceId,
                    Is.EqualTo(expected.SequenceId));
                Assert.That(
                    actualShotSeed,
                    Is.EqualTo(expected.DeterministicSeed));
            }
        }

        private static void AssertReplayIdentity(
            in ProjectileReplayIdentity identity,
            int expectedPelletIndex,
            uint expectedPelletSeed)
        {
            Assert.That(identity.IsValid, Is.True);
            Assert.That(identity.WeaponId, Is.EqualTo(ShotgunWeaponId));
            Assert.That(identity.ShotSequence, Is.EqualTo(1UL));
            Assert.That(identity.PelletIndex, Is.EqualTo(expectedPelletIndex));
            Assert.That(identity.PelletSeed, Is.EqualTo(expectedPelletSeed));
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

        private static int CountAllBallisticProjectileObjects()
        {
            return UnityEngine.Object.FindObjectsByType<BallisticProjectile>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None).Length;
        }

        private sealed class ShotgunFixture : IDisposable
        {
            private readonly WeaponDefinition[] definitions;
            private readonly Mesh sourceMesh;
            private readonly Mesh visualHeadMesh;
            private readonly Material projectileMaterial;
            private readonly DeformationMeshBakeData bakeData;
            private readonly MaterialImpactEffectProfile effectProfile;
            private readonly DeformationProfile profile;

            public ShotgunFixture(
                SimulationClock clock,
                ProjectilePool pool,
                MeshUpdateBatcher batcher,
                DeformableMesh target,
                WeaponController controller,
                WeaponInventory inventory,
                PlayerWeaponViewmodel viewmodel,
                Transform pumpHandle,
                Camera worldCamera,
                WeaponDefinition[] definitions,
                Mesh sourceMesh,
                Mesh visualHeadMesh,
                Material projectileMaterial,
                DeformationMeshBakeData bakeData,
                MaterialImpactEffectProfile effectProfile,
                DeformationProfile profile)
            {
                Clock = clock;
                Pool = pool;
                Batcher = batcher;
                Target = target;
                Controller = controller;
                Inventory = inventory;
                Viewmodel = viewmodel;
                PumpHandle = pumpHandle;
                WorldCamera = worldCamera;
                this.definitions = definitions;
                this.sourceMesh = sourceMesh;
                this.visualHeadMesh = visualHeadMesh;
                this.projectileMaterial = projectileMaterial;
                this.bakeData = bakeData;
                this.effectProfile = effectProfile;
                this.profile = profile;
            }

            public SimulationClock Clock { get; }
            public ProjectilePool Pool { get; }
            public MeshUpdateBatcher Batcher { get; }
            public DeformableMesh Target { get; }
            public WeaponController Controller { get; }
            public WeaponInventory Inventory { get; }
            public PlayerWeaponViewmodel Viewmodel { get; }
            public Transform PumpHandle { get; }
            public Camera WorldCamera { get; }
            public WeaponDefinition ShotgunDefinition =>
                definitions[ShotgunSlotIndex];

            public int AdvanceOneTick()
            {
                return Clock.Advance(Clock.FixedTickSeconds);
            }

            public void AdvanceControllerUntilIdle()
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

            public void AdvanceControllerToAtLeast(double targetSeconds)
            {
                const int guardLimit = 1024;
                int guard = 0;
                while (Clock.SimulationTimeSeconds + 0.000000001d <
                       targetSeconds &&
                       guard++ < guardLimit)
                {
                    Assert.That(AdvanceOneTick(), Is.EqualTo(1));
                    Controller.TickForTests(
                        Clock.SimulationTimeSeconds,
                        (float)Clock.FixedTickSeconds);
                }

                Assert.That(
                    Clock.SimulationTimeSeconds,
                    Is.GreaterThanOrEqualTo(targetSeconds - 0.000000001d));
                Controller.TickForTests(
                    Clock.SimulationTimeSeconds,
                    (float)Clock.FixedTickSeconds);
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

                if (profile != null)
                {
                    UnityEngine.Object.DestroyImmediate(profile);
                }

                if (effectProfile != null)
                {
                    UnityEngine.Object.DestroyImmediate(effectProfile);
                }

                if (bakeData != null)
                {
                    UnityEngine.Object.DestroyImmediate(bakeData);
                }

                if (sourceMesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(sourceMesh);
                }

                if (visualHeadMesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(visualHeadMesh);
                }

                if (projectileMaterial != null)
                {
                    UnityEngine.Object.DestroyImmediate(projectileMaterial);
                }
            }
        }
    }
}
