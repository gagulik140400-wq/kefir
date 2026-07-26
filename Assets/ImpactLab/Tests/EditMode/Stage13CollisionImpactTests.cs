using System;
using ImpactLab.Deformation;
using ImpactLab.Editor;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage13CollisionImpactTests
    {
        private static readonly CollisionContactCandidate[] DefaultContacts =
        {
            new CollisionContactCandidate(new Vector3(1f, 2f, 3f), Vector3.left)
        };

        [Test]
        public void BelowThresholdSamplesDoNotDispatchOrConsumeClockSequence()
        {
            using (var fixture = new EmitterFixture(10f, 3f, 0.4f, 0.5f))
            using (var clock = new SimulationClock(0.02d, 13001u))
            {
                var receiver = new ReceiverSpy();
                ulong sequenceBefore = clock.LastIssuedSequenceId;

                Assert.That(
                    fixture.Emitter.TryEmitForTests(
                        receiver,
                        Vector3.right * 9f,
                        Vector3.right * 5f,
                        2f,
                        DefaultContacts,
                        DefaultContacts.Length,
                        clock,
                        out _,
                        out CollisionImpactRejection impulseRejection),
                    Is.False);
                Assert.That(
                    impulseRejection,
                    Is.EqualTo(CollisionImpactRejection.BelowImpulseThreshold));
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(sequenceBefore));
                Assert.That(receiver.ReceivedCount, Is.Zero);

                Assert.That(
                    fixture.Emitter.TryEmitForTests(
                        receiver,
                        Vector3.right * 12f,
                        Vector3.right * 2f,
                        2f,
                        DefaultContacts,
                        DefaultContacts.Length,
                        clock,
                        out _,
                        out CollisionImpactRejection speedRejection),
                    Is.False);
                Assert.That(
                    speedRejection,
                    Is.EqualTo(CollisionImpactRejection.BelowClosingSpeedThreshold));
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(sequenceBefore));
                Assert.That(receiver.ReceivedCount, Is.Zero);
                Assert.That(fixture.Emitter.DispatchedImpactCount, Is.Zero);
                Assert.That(fixture.Emitter.ThresholdRejectedCount, Is.EqualTo(2L));
                Assert.That(fixture.Emitter.HasLastImpact, Is.False);
                Assert.That(fixture.Emitter.LastTelemetry.HasSample, Is.True);
                Assert.That(fixture.Emitter.LastTelemetry.WasDispatched, Is.False);
            }
        }

        [Test]
        public void AcceptedSampleDispatchesExactlyOneCorrectCollisionImpulse()
        {
            using (var fixture = new EmitterFixture(5f, 2f, 0.4f, 0.5f))
            using (var clock = new SimulationClock(0.02d, 13002u))
            {
                var receiver = new ReceiverSpy();
                Vector3 collisionImpulse = new Vector3(6f, 8f, 0f);
                Vector3 relativeVelocity = Vector3.right * 4f;

                Assert.That(
                    fixture.Emitter.TryEmitForTests(
                        receiver,
                        collisionImpulse,
                        relativeVelocity,
                        3f,
                        DefaultContacts,
                        DefaultContacts.Length,
                        clock,
                        out ImpactData impact,
                        out CollisionImpactRejection rejection),
                    Is.True,
                    rejection.ToString());

                Assert.That(rejection, Is.EqualTo(CollisionImpactRejection.None));
                Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
                AssertImpactExactlyEqual(impact, receiver.LastImpact);
                Assert.That(fixture.Emitter.DispatchedImpactCount, Is.EqualTo(1L));
                Assert.That(fixture.Emitter.HasLastImpact, Is.True);
                AssertImpactExactlyEqual(impact, fixture.Emitter.LastImpact);
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(1UL));

                Assert.That(impact.Kind, Is.EqualTo(ImpactKind.Collision));
                Assert.That(impact.MagnitudeMode, Is.EqualTo(ImpactMagnitudeMode.Impulse));
                Assert.That(impact.WorldPointMeters, Is.EqualTo(DefaultContacts[0].WorldPointMeters));
                Assert.That(impact.SurfaceNormalWorld, Is.EqualTo(Vector3.left));
                Assert.That(impact.IncomingDirectionWorld, Is.EqualTo(Vector3.right));
                Assert.That(impact.VelocityMetersPerSecond, Is.EqualTo(relativeVelocity));
                Assert.That(impact.ImpulseNewtonSeconds, Is.EqualTo(10f));
                Assert.That(impact.RequestedRadiusMeters, Is.EqualTo(0.4f));
                Assert.That(impact.SourceId, Is.EqualTo(13013u));
                Assert.That(impact.SimulationSequenceId, Is.EqualTo(1UL));
                Assert.That(impact.HasOrderedSimulationTimestamp, Is.True);
                Assert.That(impact.IsValid, Is.True);
                Assert.That(
                    Vector3.Dot(impact.IncomingDirectionWorld, impact.SurfaceNormalWorld),
                    Is.LessThan(0f));
                Assert.That(impact.EffectiveEnergyJoules, Is.EqualTo(20d));

                CollisionImpactTelemetry telemetry = fixture.Emitter.LastTelemetry;
                Assert.That(telemetry.HasSample, Is.True);
                Assert.That(telemetry.WasDispatched, Is.True);
                Assert.That(telemetry.Rejection, Is.EqualTo(CollisionImpactRejection.None));
                Assert.That(telemetry.ImpulseNewtonSeconds, Is.EqualTo(10f));
                Assert.That(telemetry.ClosingSpeedMetersPerSecond, Is.EqualTo(4f));
                Assert.That(telemetry.SourceMassKilograms, Is.EqualTo(3f));
                Assert.That(telemetry.SourceKineticEnergyJoules, Is.EqualTo(24f));
                Assert.That(telemetry.EquivalentDeformationEnergyJoules, Is.EqualTo(20d));
            }
        }

        [Test]
        public void RepresentativeContactIsOrderIndependentAndOneEventPerSample()
        {
            var expected = new CollisionContactCandidate(
                new Vector3(-1f, 0.25f, 0f),
                Vector3.left);
            var sameClosingLaterPoint = new CollisionContactCandidate(
                new Vector3(2f, -4f, 0f),
                Vector3.left);
            var lowerClosing = new CollisionContactCandidate(
                new Vector3(-10f, 0f, 0f),
                Vector3.up);
            var forwardOrder = new[] { sameClosingLaterPoint, lowerClosing, expected };
            var reverseOrder = new[] { expected, lowerClosing, sameClosingLaterPoint };

            using (var fixture = new EmitterFixture(1f, 0.5f, 0.3f, 0f))
            using (var firstClock = new SimulationClock(0.02d, 13003u))
            using (var secondClock = new SimulationClock(0.02d, 13003u))
            {
                var firstReceiver = new ReceiverSpy();
                var secondReceiver = new ReceiverSpy();
                Vector3 relativeVelocity = new Vector3(5f, -1f, 0f);

                Assert.That(
                    fixture.Emitter.TryEmitForTests(
                        firstReceiver,
                        Vector3.right * 8f,
                        relativeVelocity,
                        2f,
                        forwardOrder,
                        forwardOrder.Length,
                        firstClock,
                        out ImpactData firstImpact,
                        out CollisionImpactRejection firstRejection),
                    Is.True,
                    firstRejection.ToString());
                Assert.That(
                    fixture.Emitter.TryEmitForTests(
                        secondReceiver,
                        Vector3.right * 8f,
                        relativeVelocity,
                        2f,
                        reverseOrder,
                        reverseOrder.Length,
                        secondClock,
                        out ImpactData secondImpact,
                        out CollisionImpactRejection secondRejection),
                    Is.True,
                    secondRejection.ToString());

                Assert.That(firstReceiver.ReceivedCount, Is.EqualTo(1));
                Assert.That(secondReceiver.ReceivedCount, Is.EqualTo(1));
                Assert.That(fixture.Emitter.DispatchedImpactCount, Is.EqualTo(2L));
                Assert.That(firstImpact.WorldPointMeters, Is.EqualTo(expected.WorldPointMeters));
                Assert.That(firstImpact.SurfaceNormalWorld, Is.EqualTo(Vector3.left));
                AssertImpactExactlyEqual(firstImpact, secondImpact);
            }
        }

        [Test]
        public void CooldownIsPerReceiverConsumesNoRejectedSequenceAndExpiresOnSimulationTime()
        {
            using (var fixture = new EmitterFixture(1f, 0.5f, 0.3f, 0.5f))
            using (var clock = new SimulationClock(
                       0.1d,
                       13004u,
                       maximumTicksPerAdvance: 16))
            {
                var firstReceiver = new ReceiverSpy();
                var secondReceiver = new ReceiverSpy();

                AssertAccepted(fixture.Emitter, firstReceiver, clock, 130401u, out ImpactData first);
                Assert.That(first.SimulationSequenceId, Is.EqualTo(1UL));
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(1UL));

                Assert.That(
                    TryEmitDefault(
                        fixture.Emitter,
                        firstReceiver,
                        clock,
                        out _,
                        out CollisionImpactRejection cooldownRejection),
                    Is.False);
                Assert.That(
                    cooldownRejection,
                    Is.EqualTo(CollisionImpactRejection.ReceiverCooldown));
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(1UL));
                Assert.That(firstReceiver.ReceivedCount, Is.EqualTo(1));

                AssertAccepted(fixture.Emitter, secondReceiver, clock, 130402u, out ImpactData second);
                Assert.That(second.SimulationSequenceId, Is.EqualTo(2UL));
                Assert.That(secondReceiver.ReceivedCount, Is.EqualTo(1));
                Assert.That(clock.LastIssuedSequenceId, Is.EqualTo(2UL));

                Assert.That(clock.Advance(0.600001d), Is.EqualTo(6));
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.6d).Within(1e-12d));
                AssertAccepted(fixture.Emitter, firstReceiver, clock, 130403u, out ImpactData afterCooldown);
                Assert.That(afterCooldown.SimulationSequenceId, Is.EqualTo(3UL));
                Assert.That(firstReceiver.ReceivedCount, Is.EqualTo(2));
                Assert.That(fixture.Emitter.CooldownRejectedCount, Is.EqualTo(1L));
                Assert.That(fixture.Emitter.DispatchedImpactCount, Is.EqualTo(3L));
            }
        }

        [Test]
        public void IdenticalSampleAndFreshSameSeedClocksAreBitExact()
        {
            var contacts = new[]
            {
                new CollisionContactCandidate(new Vector3(0.25f, -0.5f, 1f), new Vector3(-2f, 0f, 0f)),
                new CollisionContactCandidate(new Vector3(0.5f, 0.5f, 1f), Vector3.up)
            };

            using (var firstFixture = new EmitterFixture(1f, 0.5f, 0.45f, 0.25f))
            using (var secondFixture = new EmitterFixture(1f, 0.5f, 0.45f, 0.25f))
            using (var firstClock = new SimulationClock(0.02d, 777130u))
            using (var secondClock = new SimulationClock(0.02d, 777130u))
            {
                Assert.That(firstClock.Advance(0.040001d), Is.EqualTo(2));
                Assert.That(secondClock.Advance(0.040001d), Is.EqualTo(2));
                var firstReceiver = new ReceiverSpy();
                var secondReceiver = new ReceiverSpy();

                Assert.That(
                    firstFixture.Emitter.TryEmitForTests(
                        firstReceiver,
                        new Vector3(3f, 4f, 0f),
                        new Vector3(6f, -1f, 0.5f),
                        2.5f,
                        contacts,
                        contacts.Length,
                        firstClock,
                        out ImpactData firstImpact,
                        out CollisionImpactRejection firstRejection),
                    Is.True,
                    firstRejection.ToString());
                Assert.That(
                    secondFixture.Emitter.TryEmitForTests(
                        secondReceiver,
                        new Vector3(3f, 4f, 0f),
                        new Vector3(6f, -1f, 0.5f),
                        2.5f,
                        contacts,
                        contacts.Length,
                        secondClock,
                        out ImpactData secondImpact,
                        out CollisionImpactRejection secondRejection),
                    Is.True,
                    secondRejection.ToString());

                AssertImpactExactlyEqual(firstImpact, secondImpact);
                AssertTelemetryExactlyEqual(
                    firstFixture.Emitter.LastTelemetry,
                    secondFixture.Emitter.LastTelemetry);
                Assert.That(firstClock.LastIssuedSequenceId, Is.EqualTo(1UL));
                Assert.That(secondClock.LastIssuedSequenceId, Is.EqualTo(1UL));
            }
        }

        [Test]
        public void RelayDispatchDoesNotMutateForeignColliderOrRigidbody()
        {
            var target = new GameObject("Stage13 EditMode Foreign Target");
            try
            {
                var collider = target.AddComponent<BoxCollider>();
                collider.center = new Vector3(0.1f, 0.2f, 0.3f);
                collider.size = new Vector3(2f, 3f, 4f);
                collider.isTrigger = false;
                var body = target.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.mass = 7f;
                body.constraints = RigidbodyConstraints.FreezeAll;
                var receiver = target.AddComponent<Stage13EditModeImpactReceiverSpy>();
                var relay = target.AddComponent<DeformationCollisionReceiver>();
                relay.ConfigureForTests(receiver);

                Vector3 colliderCenter = collider.center;
                Vector3 colliderSize = collider.size;
                bool colliderEnabled = collider.enabled;
                bool colliderTrigger = collider.isTrigger;
                float bodyMass = body.mass;
                bool bodyKinematic = body.isKinematic;
                bool bodyGravity = body.useGravity;
                RigidbodyConstraints bodyConstraints = body.constraints;

                using (var fixture = new EmitterFixture(1f, 0.5f, 0.3f, 0f))
                using (var clock = new SimulationClock(0.02d, 13006u))
                {
                    Assert.That(
                        TryEmitDefault(
                            fixture.Emitter,
                            relay,
                            clock,
                            out ImpactData impact,
                            out CollisionImpactRejection rejection),
                        Is.True,
                        rejection.ToString());
                    Assert.That(relay.ForwardedImpactCount, Is.EqualTo(1L));
                    Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
                    AssertImpactExactlyEqual(impact, relay.LastImpact);
                    AssertImpactExactlyEqual(impact, receiver.LastImpact);
                }

                Assert.That(target.GetComponents<Collider>(), Has.Length.EqualTo(1));
                Assert.That(target.GetComponents<Rigidbody>(), Has.Length.EqualTo(1));
                Assert.That(collider.center, Is.EqualTo(colliderCenter));
                Assert.That(collider.size, Is.EqualTo(colliderSize));
                Assert.That(collider.enabled, Is.EqualTo(colliderEnabled));
                Assert.That(collider.isTrigger, Is.EqualTo(colliderTrigger));
                Assert.That(body.mass, Is.EqualTo(bodyMass));
                Assert.That(body.isKinematic, Is.EqualTo(bodyKinematic));
                Assert.That(body.useGravity, Is.EqualTo(bodyGravity));
                Assert.That(body.constraints, Is.EqualTo(bodyConstraints));
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void CollisionContactPointDeformsTheExpectedProductionMeshRegion()
        {
            const string targetPath =
                "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
            GameObject targetRoot = PrefabUtility.LoadPrefabContents(targetPath);
            Assert.That(targetRoot, Is.Not.Null, targetPath);
            try
            {
                DeformableMesh deformable =
                    targetRoot.GetComponentInChildren<DeformableMesh>(includeInactive: true);
                Assert.That(deformable, Is.Not.Null, targetPath);
                Assert.That(
                    deformable.TryInitialize(out DeformableMeshInitializationFailure failure),
                    Is.True,
                    failure.ToString());

                DeformationCollisionReceiver relay =
                    targetRoot.AddComponent<DeformationCollisionReceiver>();
                relay.ConfigureForTests(deformable);
                Assert.That(relay.IsInitialized, Is.True, relay.InitializationFailure.ToString());

                int contactVertex = FindVertexClosestToBoundsCenter(deformable.RuntimeData);
                int remoteVertex = FindMostDistantVertex(
                    deformable.RuntimeData,
                    deformable.RuntimeData.OriginalVertices[contactVertex]);
                Vector3 localPoint = deformable.RuntimeData.OriginalVertices[contactVertex];
                Vector3 localNormal =
                    deformable.RuntimeData.OriginalNormals[contactVertex].normalized;
                Assert.That(localNormal.sqrMagnitude, Is.GreaterThan(0.99f));
                Vector3 worldPoint = deformable.transform.TransformPoint(localPoint);
                Vector3 worldNormal =
                    deformable.transform.TransformDirection(localNormal).normalized;
                var contacts = new[]
                {
                    new CollisionContactCandidate(worldPoint, worldNormal)
                };

                using (var fixture = new EmitterFixture(1f, 0.5f, 0.36f, 0f))
                using (var clock = new SimulationClock(0.02d, 13007u))
                {
                    Assert.That(
                        fixture.Emitter.TryEmitForTests(
                            relay,
                            worldNormal * 120f,
                            -worldNormal * 8f,
                            80f,
                            contacts,
                            contacts.Length,
                            clock,
                            out ImpactData impact,
                            out CollisionImpactRejection rejection),
                        Is.True,
                        rejection.ToString());
                    Assert.That(impact.WorldPointMeters, Is.EqualTo(worldPoint));
                    Assert.That(deformable.PendingRequestCount, Is.EqualTo(1));

                    DeformationResult result =
                        deformable.ProcessPendingThroughTick(impact.SimulationTickIndex);
                    Assert.That(result.RequestCount, Is.EqualTo(1));
                    Assert.That(result.ChangedGeometry, Is.True, result.Status.ToString());
                    Assert.That(result.AffectedVertexCount, Is.GreaterThan(0));
                }

                float contactDisplacement = Vector3.Distance(
                    deformable.RuntimeData.OriginalVertices[contactVertex],
                    deformable.RuntimeData.CurrentVertices[contactVertex]);
                float remoteDisplacement = Vector3.Distance(
                    deformable.RuntimeData.OriginalVertices[remoteVertex],
                    deformable.RuntimeData.CurrentVertices[remoteVertex]);
                Assert.That(
                    contactDisplacement,
                    Is.GreaterThan(0.000001f),
                    "The vertex at the reported contact point did not deform.");
                Assert.That(
                    remoteDisplacement,
                    Is.LessThan(0.0000001f),
                    "A remote steel-door vertex changed outside the local impact region.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(targetRoot);
            }
        }

        [Test]
        public void PerformanceLabRamSetupIsIdempotentControlledAndKeepsTargetStatic()
        {
            const string scenePath = "Assets/ImpactLab/Scenes/PerformanceLab.unity";
            const string targetPath =
                "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string firstSignature = ImpactLabStage13CollisionSetup.RunForTests();
                string secondSignature = ImpactLabStage13CollisionSetup.RunForTests();
                Assert.That(firstSignature, Is.Not.Empty);
                Assert.That(secondSignature, Is.EqualTo(firstSignature));

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                CollisionRamDemoController[] controllers =
                    GetSceneComponents<CollisionRamDemoController>(scene);
                Assert.That(controllers, Has.Length.EqualTo(1));
                CollisionRamDemoController controller = controllers[0];
                Assert.That(controller.AutoLaunch, Is.False);
                Assert.That(controller.RamMassKilograms, Is.EqualTo(80f));
                Assert.That(controller.LaunchSpeedMetersPerSecond, Is.EqualTo(7f));
                Assert.That(controller.NominalKineticEnergyJoules, Is.EqualTo(1960d));
                Assert.That(controller.RamBody, Is.Not.Null);
                Assert.That(controller.RamBody.isKinematic, Is.True);
                Assert.That(controller.ImpactEmitter, Is.Not.Null);
                Assert.That(controller.TargetReceiver, Is.Not.Null);
                Assert.That(controller.DeformableTarget, Is.Not.Null);
                Assert.That(controller.TargetReceiver.ReceiverBehaviour,
                    Is.SameAs(controller.DeformableTarget));

                GameObject targetRoot = controller.TargetReceiver.gameObject;
                Assert.That(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(targetRoot),
                    Is.EqualTo(targetPath));
                Assert.That(targetRoot.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
                Assert.That(targetRoot.GetComponentsInChildren<MeshCollider>(true), Is.Empty);
                Assert.That(targetRoot.GetComponentsInChildren<Collider>(true), Has.Length.EqualTo(5));
                Assert.That(GetSceneComponents<CollisionImpactEmitter>(scene), Has.Length.EqualTo(1));
                DeformationCollisionReceiver[] sceneReceivers =
                    GetSceneComponents<DeformationCollisionReceiver>(scene);
                Assert.That(sceneReceivers, Does.Contain(controller.TargetReceiver));
                Assert.That(
                    controller.gameObject
                        .GetComponentsInChildren<DeformationCollisionReceiver>(true),
                    Has.Length.EqualTo(1),
                    "The managed Stage 13 subtree must still own exactly one receiver.");
            }
            finally
            {
                if (previousSetup != null && previousSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        private static void AssertAccepted(
            CollisionImpactEmitter emitter,
            IImpactReceiver receiver,
            ISimulationClock clock,
            uint assertionMarker,
            out ImpactData impact)
        {
            bool accepted = TryEmitDefault(
                emitter,
                receiver,
                clock,
                out impact,
                out CollisionImpactRejection rejection);
            Assert.That(accepted, Is.True, assertionMarker + ": " + rejection);
        }

        private static bool TryEmitDefault(
            CollisionImpactEmitter emitter,
            IImpactReceiver receiver,
            ISimulationClock clock,
            out ImpactData impact,
            out CollisionImpactRejection rejection)
        {
            return emitter.TryEmitForTests(
                receiver,
                Vector3.right * 8f,
                Vector3.right * 5f,
                2f,
                DefaultContacts,
                DefaultContacts.Length,
                clock,
                out impact,
                out rejection);
        }

        private static void AssertImpactExactlyEqual(in ImpactData expected, in ImpactData actual)
        {
            Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
            Assert.That(actual.MagnitudeMode, Is.EqualTo(expected.MagnitudeMode));
            Assert.That(actual.WorldPointMeters, Is.EqualTo(expected.WorldPointMeters));
            Assert.That(actual.SurfaceNormalWorld, Is.EqualTo(expected.SurfaceNormalWorld));
            Assert.That(actual.IncomingDirectionWorld, Is.EqualTo(expected.IncomingDirectionWorld));
            Assert.That(actual.VelocityMetersPerSecond, Is.EqualTo(expected.VelocityMetersPerSecond));
            Assert.That(actual.MassKilograms, Is.EqualTo(expected.MassKilograms));
            Assert.That(actual.SuppliedEnergyJoules, Is.EqualTo(expected.SuppliedEnergyJoules));
            Assert.That(actual.ImpulseNewtonSeconds, Is.EqualTo(expected.ImpulseNewtonSeconds));
            Assert.That(actual.RequestedRadiusMeters, Is.EqualTo(expected.RequestedRadiusMeters));
            Assert.That(actual.SimulationTimestampSeconds, Is.EqualTo(expected.SimulationTimestampSeconds));
            Assert.That(actual.Timestamp, Is.EqualTo(expected.Timestamp));
            Assert.That(actual.DeterministicSeed, Is.EqualTo(expected.DeterministicSeed));
            Assert.That(actual.SourceId, Is.EqualTo(expected.SourceId));
            Assert.That(actual.EffectiveEnergyJoules, Is.EqualTo(expected.EffectiveEnergyJoules));
        }

        private static void AssertTelemetryExactlyEqual(
            in CollisionImpactTelemetry expected,
            in CollisionImpactTelemetry actual)
        {
            Assert.That(actual.HasSample, Is.EqualTo(expected.HasSample));
            Assert.That(actual.WasDispatched, Is.EqualTo(expected.WasDispatched));
            Assert.That(actual.WorldPointMeters, Is.EqualTo(expected.WorldPointMeters));
            Assert.That(actual.SurfaceNormalWorld, Is.EqualTo(expected.SurfaceNormalWorld));
            Assert.That(actual.IncomingDirectionWorld, Is.EqualTo(expected.IncomingDirectionWorld));
            Assert.That(
                actual.RelativeVelocityMetersPerSecond,
                Is.EqualTo(expected.RelativeVelocityMetersPerSecond));
            Assert.That(actual.ImpulseNewtonSeconds, Is.EqualTo(expected.ImpulseNewtonSeconds));
            Assert.That(
                actual.ClosingSpeedMetersPerSecond,
                Is.EqualTo(expected.ClosingSpeedMetersPerSecond));
            Assert.That(actual.SourceMassKilograms, Is.EqualTo(expected.SourceMassKilograms));
            Assert.That(
                actual.SourceKineticEnergyJoules,
                Is.EqualTo(expected.SourceKineticEnergyJoules));
            Assert.That(
                actual.EquivalentDeformationEnergyJoules,
                Is.EqualTo(expected.EquivalentDeformationEnergyJoules));
            Assert.That(actual.Rejection, Is.EqualTo(expected.Rejection));
        }

        private static int FindVertexClosestToBoundsCenter(IRuntimeMeshDataView data)
        {
            Vector3 center = data.OriginalBounds.center;
            int selected = -1;
            float bestDistanceSquared = float.PositiveInfinity;
            for (int index = 0; index < data.VertexCount; index++)
            {
                Vector3 normal = data.OriginalNormals[index];
                if (normal.sqrMagnitude < 0.99f)
                {
                    continue;
                }

                float distanceSquared = (data.OriginalVertices[index] - center).sqrMagnitude;
                if (distanceSquared < bestDistanceSquared)
                {
                    bestDistanceSquared = distanceSquared;
                    selected = index;
                }
            }

            Assert.That(selected, Is.GreaterThanOrEqualTo(0));
            return selected;
        }

        private static int FindMostDistantVertex(IRuntimeMeshDataView data, Vector3 point)
        {
            int selected = 0;
            float largestDistanceSquared = -1f;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float distanceSquared = (data.OriginalVertices[index] - point).sqrMagnitude;
                if (distanceSquared > largestDistanceSquared)
                {
                    largestDistanceSquared = distanceSquared;
                    selected = index;
                }
            }

            Assert.That(largestDistanceSquared, Is.GreaterThan(1f));
            return selected;
        }

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                count += roots[rootIndex].GetComponentsInChildren<T>(true).Length;
            }

            var result = new T[count];
            int writeIndex = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex].GetComponentsInChildren<T>(true);
                for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
                {
                    result[writeIndex++] = components[componentIndex];
                }
            }

            return result;
        }

        private sealed class EmitterFixture : IDisposable
        {
            private readonly GameObject owner;

            public EmitterFixture(
                float minimumImpulse,
                float minimumClosingSpeed,
                float requestedRadius,
                float cooldownSeconds)
            {
                owner = new GameObject("Stage13 EditMode Collision Emitter");
                Rigidbody body = owner.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                Emitter = owner.AddComponent<CollisionImpactEmitter>();
                Emitter.ConfigureForTests(
                    13013u,
                    minimumImpulse,
                    minimumClosingSpeed,
                    requestedRadius,
                    cooldownSeconds,
                    8);
            }

            public CollisionImpactEmitter Emitter { get; }

            public void Dispose()
            {
                if (owner != null)
                {
                    Object.DestroyImmediate(owner);
                }
            }
        }

        private sealed class ReceiverSpy : IImpactReceiver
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

    public sealed class Stage13EditModeImpactReceiverSpy : MonoBehaviour, IImpactReceiver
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
