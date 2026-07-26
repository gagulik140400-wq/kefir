using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage13CollisionImpactPlayModeTests
    {
        private Scene physicsTestScene;
        private Scene performanceLabScene;
        private PhysicsScene physicsScene;
        private GameObject bootstrapObject;
        private UnexpectedPhysicsLogCapture logCapture;
        private readonly List<AudioListener> disabledAudioListeners = new List<AudioListener>();
        private bool performanceLabLoadedForTest;
        private AudioListener temporarilyEnabledPerformanceListener;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            disabledAudioListeners.Clear();
            performanceLabLoadedForTest = false;
            temporarilyEnabledPerformanceListener = null;
            DestroyAllBootstraps();
            yield return null;

            logCapture = new UnexpectedPhysicsLogCapture();
            physicsTestScene = SceneManager.CreateScene(
                "Stage13 Collision Physics " + GetHashCode(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physicsScene = physicsTestScene.GetPhysicsScene();
            Assert.That(physicsTestScene.IsValid(), Is.True);
            Assert.That(physicsScene.IsValid(), Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (performanceLabLoadedForTest &&
                performanceLabScene.IsValid() && performanceLabScene.isLoaded)
            {
                AsyncOperation performanceUnload =
                    SceneManager.UnloadSceneAsync(performanceLabScene);
                if (performanceUnload != null)
                {
                    yield return performanceUnload;
                }
            }

            if (temporarilyEnabledPerformanceListener != null)
            {
                temporarilyEnabledPerformanceListener.enabled = false;
                temporarilyEnabledPerformanceListener = null;
            }

            for (int index = 0; index < disabledAudioListeners.Count; index++)
            {
                AudioListener listener = disabledAudioListeners[index];
                if (listener != null)
                {
                    listener.enabled = true;
                }
            }

            disabledAudioListeners.Clear();

            if (physicsTestScene.IsValid() && physicsTestScene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(physicsTestScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            if (bootstrapObject != null)
            {
                Object.Destroy(bootstrapObject);
            }

            DestroyAllBootstraps();
            yield return null;

            string unexpectedLogs = logCapture != null
                ? logCapture.FormatMessages()
                : string.Empty;
            logCapture?.Dispose();
            logCapture = null;
            Assert.That(
                unexpectedLogs,
                Is.Empty,
                "Unexpected Physics/PhysX warning or error:\n" + unexpectedLogs);
        }

        [UnityTest]
        public IEnumerator RealPhysicsCollisionDispatchesOnceWithoutStaySpamAndPreservesTarget()
        {
            bootstrapObject = new GameObject("Stage13 Collision Bootstrap");
            ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();
            Assert.That(bootstrap.IsPrimaryInstance, Is.True);
            Assert.That(bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(bootstrap.SimulationClock.Mode, Is.EqualTo(ImpactLab.Simulation.SimulationMode.LiveRecording));

            GameObject target = CreatePhysicsObject("Stage13 Foreign Kinematic Target");
            target.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            BoxCollider targetCollider = target.AddComponent<BoxCollider>();
            targetCollider.center = Vector3.zero;
            targetCollider.size = new Vector3(4f, 0.5f, 4f);
            targetCollider.isTrigger = false;
            Rigidbody targetBody = target.AddComponent<Rigidbody>();
            targetBody.isKinematic = true;
            targetBody.useGravity = false;
            targetBody.mass = 9f;
            targetBody.constraints = RigidbodyConstraints.FreezeAll;
            targetBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            var receiver = target.AddComponent<Stage13PlayModeImpactReceiverSpy>();
            DeformationCollisionReceiver relay = target.AddComponent<DeformationCollisionReceiver>();
            relay.ConfigureForTests(receiver);
            Assert.That(relay.IsInitialized, Is.True, relay.InitializationFailure.ToString());

            Vector3 targetPosition = target.transform.position;
            Quaternion targetRotation = target.transform.rotation;
            Vector3 targetColliderCenter = targetCollider.center;
            Vector3 targetColliderSize = targetCollider.size;
            bool targetColliderEnabled = targetCollider.enabled;
            bool targetColliderTrigger = targetCollider.isTrigger;
            float targetMass = targetBody.mass;
            bool targetKinematic = targetBody.isKinematic;
            bool targetGravity = targetBody.useGravity;
            RigidbodyConstraints targetConstraints = targetBody.constraints;
            CollisionDetectionMode targetDetection = targetBody.collisionDetectionMode;

            GameObject source = CreatePhysicsObject("Stage13 Falling Collision Source");
            source.transform.SetPositionAndRotation(new Vector3(0f, 2f, 0f), Quaternion.identity);
            BoxCollider sourceCollider = source.AddComponent<BoxCollider>();
            sourceCollider.size = Vector3.one * 0.5f;
            Rigidbody sourceBody = source.AddComponent<Rigidbody>();
            sourceBody.mass = 2f;
            sourceBody.useGravity = true;
            sourceBody.isKinematic = false;
            sourceBody.constraints =
                RigidbodyConstraints.FreezePositionX |
                RigidbodyConstraints.FreezePositionZ |
                RigidbodyConstraints.FreezeRotation;
            sourceBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            sourceBody.interpolation = RigidbodyInterpolation.None;
            var stayProbe = source.AddComponent<Stage13CollisionStayProbe>();
            CollisionImpactEmitter emitter = source.AddComponent<CollisionImpactEmitter>();
            emitter.ConfigureForTests(
                13130u,
                0.01f,
                0.1f,
                0.3f,
                0f,
                4);

            yield return null;
            Physics.SyncTransforms();
            ulong sequenceBefore = bootstrap.SimulationClock.LastIssuedSequenceId;

            const float simulationStepSeconds = 0.01f;
            const int maximumApproachSteps = 300;
            int approachSteps = 0;
            while (receiver.ReceivedCount == 0 && approachSteps < maximumApproachSteps)
            {
                physicsScene.Simulate(simulationStepSeconds);
                approachSteps++;
            }

            Assert.That(
                receiver.ReceivedCount,
                Is.EqualTo(1),
                "No accepted OnCollisionEnter after " + maximumApproachSteps + " fixed simulation steps.");
            Assert.That(stayProbe.CollisionEnterCount, Is.EqualTo(1));
            Assert.That(emitter.DispatchedImpactCount, Is.EqualTo(1L));
            Assert.That(relay.ForwardedImpactCount, Is.EqualTo(1L));
            Assert.That(
                bootstrap.SimulationClock.LastIssuedSequenceId,
                Is.EqualTo(sequenceBefore + 1UL));

            ImpactData impact = receiver.LastImpact;
            Assert.That(impact.Kind, Is.EqualTo(ImpactKind.Collision));
            Assert.That(impact.MagnitudeMode, Is.EqualTo(ImpactMagnitudeMode.Impulse));
            Assert.That(impact.SourceId, Is.EqualTo(13130u));
            Assert.That(impact.ImpulseNewtonSeconds, Is.GreaterThan(0f));
            Assert.That(impact.HasOrderedSimulationTimestamp, Is.True);
            Assert.That(impact.IsValid, Is.True);
            Assert.That(impact.SurfaceNormalWorld.y, Is.GreaterThan(0.9f));
            Assert.That(impact.IncomingDirectionWorld.y, Is.LessThan(-0.9f));
            Assert.That(
                Vector3.Dot(impact.IncomingDirectionWorld, impact.SurfaceNormalWorld),
                Is.LessThan(-0.99f));
            Assert.That(
                Vector3.Dot(
                    impact.VelocityMetersPerSecond.normalized,
                    impact.IncomingDirectionWorld),
                Is.GreaterThan(0.999f));
            Assert.That(emitter.LastTelemetry.HasSample, Is.True);
            Assert.That(emitter.LastTelemetry.WasDispatched, Is.True);
            Assert.That(
                emitter.LastTelemetry.ClosingSpeedMetersPerSecond,
                Is.GreaterThanOrEqualTo(emitter.MinimumClosingSpeedMetersPerSecond));
            AssertImpactExactlyEqual(impact, relay.LastImpact);
            AssertImpactExactlyEqual(impact, emitter.LastImpact);

            const int restingContactSteps = 60;
            for (int step = 0; step < restingContactSteps; step++)
            {
                physicsScene.Simulate(simulationStepSeconds);
            }

            Assert.That(
                stayProbe.CollisionStayCount,
                Is.GreaterThan(0),
                "The fixture did not exercise a real OnCollisionStay callback.");
            Assert.That(stayProbe.CollisionEnterCount, Is.EqualTo(1));
            Assert.That(receiver.ReceivedCount, Is.EqualTo(1));
            Assert.That(relay.ForwardedImpactCount, Is.EqualTo(1L));
            Assert.That(emitter.DispatchedImpactCount, Is.EqualTo(1L));
            Assert.That(
                bootstrap.SimulationClock.LastIssuedSequenceId,
                Is.EqualTo(sequenceBefore + 1UL),
                "Resting contact consumed an additional ordered event sequence.");

            Assert.That(target.GetComponents<Collider>(), Has.Length.EqualTo(1));
            Assert.That(target.GetComponents<Rigidbody>(), Has.Length.EqualTo(1));
            Assert.That(targetCollider, Is.Not.Null);
            Assert.That(targetBody, Is.Not.Null);
            Assert.That(target.transform.position, Is.EqualTo(targetPosition));
            Assert.That(target.transform.rotation, Is.EqualTo(targetRotation));
            Assert.That(targetCollider.center, Is.EqualTo(targetColliderCenter));
            Assert.That(targetCollider.size, Is.EqualTo(targetColliderSize));
            Assert.That(targetCollider.enabled, Is.EqualTo(targetColliderEnabled));
            Assert.That(targetCollider.isTrigger, Is.EqualTo(targetColliderTrigger));
            Assert.That(targetBody.mass, Is.EqualTo(targetMass));
            Assert.That(targetBody.isKinematic, Is.EqualTo(targetKinematic));
            Assert.That(targetBody.useGravity, Is.EqualTo(targetGravity));
            Assert.That(targetBody.constraints, Is.EqualTo(targetConstraints));
            Assert.That(targetBody.collisionDetectionMode, Is.EqualTo(targetDetection));
        }

        [UnityTest]
        public IEnumerator PerformanceLabRamIsIdleUntilLaunchThenDeformsAndResetsT03()
        {
            const string scenePath = "Assets/ImpactLab/Scenes/PerformanceLab.unity";
            performanceLabScene = SceneManager.GetSceneByPath(scenePath);
            if (!performanceLabScene.IsValid() || !performanceLabScene.isLoaded)
            {
                DisableEnabledAudioListenersExcept(null);
                int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
                Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0), scenePath);
                AsyncOperation load = SceneManager.LoadSceneAsync(
                    buildIndex,
                    LoadSceneMode.Additive);
                Assert.That(load, Is.Not.Null);
                yield return load;
                performanceLabScene = SceneManager.GetSceneByPath(scenePath);
                performanceLabLoadedForTest = true;
            }

            Assert.That(performanceLabScene.IsValid() && performanceLabScene.isLoaded, Is.True);

            CollisionRamDemoController controller =
                FindSingleSceneComponent<CollisionRamDemoController>(performanceLabScene);
            AudioListener performanceListener =
                FindSingleSceneComponent<AudioListener>(performanceLabScene);
            DisableEnabledAudioListenersExcept(performanceListener);
            if (!performanceListener.enabled)
            {
                performanceListener.enabled = true;
                temporarilyEnabledPerformanceListener = performanceListener;
            }

            Assert.That(performanceListener.enabled, Is.True);
            Assert.That(controller.AutoLaunch, Is.False);
            Assert.That(controller.RamBody.isKinematic, Is.True);
            Assert.That(controller.RamBody.position, Is.EqualTo(controller.RamStart.position));
            Assert.That(controller.ImpactEmitter.DispatchedImpactCount, Is.Zero);
            Assert.That(controller.TargetReceiver.ForwardedImpactCount, Is.Zero);
            Assert.That(
                controller.TargetReceiver.gameObject.GetComponentsInChildren<Rigidbody>(true),
                Is.Empty);
            Assert.That(
                controller.TargetReceiver.gameObject.GetComponentsInChildren<MeshCollider>(true),
                Is.Empty);
            Assert.That(controller.DeformableTarget.ColliderPolicy,
                Is.EqualTo(ColliderUpdatePolicy.StaticProxy));

            yield return null;
            Assert.That(
                controller.ImpactEmitter.DispatchedImpactCount,
                Is.Zero,
                "The controlled PerformanceLab fixture auto-launched while idle.");

            bootstrapObject = new GameObject("Stage13 PerformanceLab Bootstrap");
            ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();
            Assert.That(bootstrap.IsPrimaryInstance, Is.True);
            Assert.That(bootstrap.SimulationClock, Is.Not.Null);
            yield return null;

            long baselineGeneration = controller.DeformableTarget.GeometryGeneration;
            long baselineUploads = controller.DeformableTarget.CompletedUploadCount;
            Assert.That(controller.TryLaunch(), Is.True, controller.Status);
            Assert.That(controller.RamBody.isKinematic, Is.False);
            Assert.That(controller.LaunchCount, Is.EqualTo(1L));
            Assert.That(controller.NominalKineticEnergyJoules, Is.EqualTo(1960d));

            yield return WaitForCondition(
                () => controller.ImpactEmitter.DispatchedImpactCount == 1L &&
                      controller.DeformableTarget.GeometryGeneration > baselineGeneration &&
                      controller.DeformableTarget.CompletedUploadCount > baselineUploads,
                5f,
                "The authored heavy ram did not produce one committed T03 deformation.");

            CollisionImpactTelemetry telemetry =
                controller.ImpactEmitter.LastDispatchedTelemetry;
            Assert.That(telemetry.WasDispatched, Is.True);
            Assert.That(telemetry.ImpulseNewtonSeconds, Is.GreaterThanOrEqualTo(25f));
            Assert.That(telemetry.ClosingSpeedMetersPerSecond, Is.GreaterThanOrEqualTo(2f));
            Assert.That(telemetry.SourceMassKilograms, Is.EqualTo(80f));
            Assert.That(telemetry.SourceKineticEnergyJoules, Is.GreaterThan(0f));
            Assert.That(telemetry.EquivalentDeformationEnergyJoules, Is.GreaterThan(0d));
            Assert.That(controller.DeformableTarget.LastBatchResult.ChangedGeometry, Is.True);
            Assert.That(controller.DeformableTarget.ColliderRecookCount, Is.Zero);

            float guardUntil = Time.realtimeSinceStartup + 0.2f;
            while (Time.realtimeSinceStartup < guardUntil)
            {
                yield return null;
            }

            Assert.That(
                controller.ImpactEmitter.DispatchedImpactCount,
                Is.EqualTo(1L),
                "The authored manifold/resting contact produced duplicate impacts.");

            Assert.That(controller.ResetRam(), Is.True);
            Assert.That(controller.RamBody.isKinematic, Is.True);
            Assert.That(controller.RamBody.position, Is.EqualTo(controller.RamStart.position));
            long deformedUploads = controller.DeformableTarget.CompletedUploadCount;
            Assert.That(controller.ResetTarget(), Is.True, controller.Status);
            yield return WaitForCondition(
                () => controller.DeformableTarget.CompletedUploadCount > deformedUploads &&
                      !controller.DeformableTarget.RuntimeData.IsDirty,
                3f,
                "The authored T03 target reset did not commit original geometry.");
            AssertVerticesExactlyReset(controller.DeformableTarget.RuntimeData);
            Assert.That(controller.DeformableTarget.ColliderRecookCount, Is.Zero);
        }

        private GameObject CreatePhysicsObject(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, physicsTestScene);
            return instance;
        }

        private static T FindSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T found = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex].GetComponentsInChildren<T>(true);
                for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
                {
                    Assert.That(found, Is.Null, "Scene contains multiple " + typeof(T).Name + ".");
                    found = components[componentIndex];
                }
            }

            Assert.That(found, Is.Not.Null, "Scene contains no " + typeof(T).Name + ".");
            return found;
        }

        private void DisableEnabledAudioListenersExcept(AudioListener preserved)
        {
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int index = 0; index < listeners.Length; index++)
            {
                AudioListener listener = listeners[index];
                if (listener != preserved && listener.enabled)
                {
                    listener.enabled = false;
                    disabledAudioListeners.Add(listener);
                }
            }
        }

        private static IEnumerator WaitForCondition(
            Func<bool> condition,
            float timeoutSeconds,
            string failureMessage)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, failureMessage);
        }

        private static void AssertVerticesExactlyReset(IRuntimeMeshDataView runtimeData)
        {
            Assert.That(runtimeData.OriginalVertices.Count,
                Is.EqualTo(runtimeData.CurrentVertices.Count));
            for (int index = 0; index < runtimeData.OriginalVertices.Count; index++)
            {
                Assert.That(
                    runtimeData.CurrentVertices[index],
                    Is.EqualTo(runtimeData.OriginalVertices[index]),
                    "Reset mismatch at vertex " + index + ".");
            }
        }

        private static void AssertImpactExactlyEqual(in ImpactData expected, in ImpactData actual)
        {
            Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
            Assert.That(actual.MagnitudeMode, Is.EqualTo(expected.MagnitudeMode));
            Assert.That(actual.WorldPointMeters, Is.EqualTo(expected.WorldPointMeters));
            Assert.That(actual.SurfaceNormalWorld, Is.EqualTo(expected.SurfaceNormalWorld));
            Assert.That(actual.IncomingDirectionWorld, Is.EqualTo(expected.IncomingDirectionWorld));
            Assert.That(actual.VelocityMetersPerSecond, Is.EqualTo(expected.VelocityMetersPerSecond));
            Assert.That(actual.ImpulseNewtonSeconds, Is.EqualTo(expected.ImpulseNewtonSeconds));
            Assert.That(actual.RequestedRadiusMeters, Is.EqualTo(expected.RequestedRadiusMeters));
            Assert.That(actual.Timestamp, Is.EqualTo(expected.Timestamp));
            Assert.That(actual.DeterministicSeed, Is.EqualTo(expected.DeterministicSeed));
            Assert.That(actual.SourceId, Is.EqualTo(expected.SourceId));
        }

        private static void DestroyAllBootstraps()
        {
            ServiceBootstrap[] bootstraps = Object.FindObjectsByType<ServiceBootstrap>(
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

        private sealed class UnexpectedPhysicsLogCapture : IDisposable
        {
            private readonly object gate = new object();
            private readonly List<string> messages = new List<string>();

            public UnexpectedPhysicsLogCapture()
            {
                Application.logMessageReceivedThreaded += HandleLog;
            }

            public string FormatMessages()
            {
                lock (gate)
                {
                    if (messages.Count == 0)
                    {
                        return string.Empty;
                    }

                    var builder = new StringBuilder();
                    for (int index = 0; index < messages.Count; index++)
                    {
                        if (index > 0)
                        {
                            builder.AppendLine();
                        }

                        builder.Append(messages[index]);
                    }

                    return builder.ToString();
                }
            }

            public void Dispose()
            {
                Application.logMessageReceivedThreaded -= HandleLog;
            }

            private void HandleLog(string condition, string stackTrace, LogType type)
            {
                bool unexpected = type == LogType.Error ||
                                  type == LogType.Assert ||
                                  type == LogType.Exception;
                if (!unexpected && type == LogType.Warning)
                {
                    unexpected = Contains(condition, "PhysX") ||
                                 Contains(condition, "Physics") ||
                                 Contains(condition, "Collider") ||
                                 Contains(condition, "collision") ||
                                 Contains(condition, "cooking") ||
                                 Contains(condition, "kinematic") ||
                                 Contains(condition, "Rigidbody");
                }

                if (!unexpected)
                {
                    return;
                }

                lock (gate)
                {
                    messages.Add(type + ": " + condition);
                }
            }

            private static bool Contains(string value, string fragment)
            {
                return !string.IsNullOrEmpty(value) &&
                       value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
    }

    public sealed class Stage13PlayModeImpactReceiverSpy : MonoBehaviour, IImpactReceiver
    {
        public int ReceivedCount { get; private set; }
        public ImpactData LastImpact { get; private set; }

        public void ReceiveImpact(in ImpactData impact)
        {
            LastImpact = impact;
            ReceivedCount++;
        }
    }

    public sealed class Stage13CollisionStayProbe : MonoBehaviour
    {
        public int CollisionEnterCount { get; private set; }
        public int CollisionStayCount { get; private set; }

        private void OnCollisionEnter(Collision collision)
        {
            CollisionEnterCount++;
        }

        private void OnCollisionStay(Collision collision)
        {
            CollisionStayCount++;
        }
    }
}
