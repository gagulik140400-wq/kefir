using System;
using System.Collections;
using System.Diagnostics;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    /// <summary>Warm-up profiling evidence over authored Polygon17/PerformanceLab content only.</summary>
    public sealed class Stage32ProductionProfilePlayModeTests
    {
        private const float TimeoutSeconds = 8f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Full-suite neighbours may intentionally leave a persistent Bootstrap paused.
            // The production profile requires a fresh LIVE baseline rather than inheriting
            // another test's replay context or time scale.
            Time.timeScale = 1f;
            ServiceBootstrap previous = ServiceBootstrap.Instance;
            if (previous != null)
            {
                UnityEngine.Object.Destroy(previous.gameObject);
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            ServiceBootstrap current = ServiceBootstrap.Instance;
            if (current != null)
            {
                UnityEngine.Object.Destroy(current.gameObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator WarmedProductionScenesPublishFrameGcDeformationExplosionAndSeekMeasurements()
        {
            yield return SceneManager.LoadSceneAsync(
                SceneUtility.GetBuildIndexByScenePath(ImpactLabProjectPaths.BootstrapScene),
                LoadSceneMode.Single);
            yield return WaitForScene(ImpactLabProjectPaths.Polygon17Scene);
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            Assert.That(bootstrap, Is.Not.Null);
            yield return WarmUp(120);

            var polygonMeasurement = new FrameMeasurement();
            yield return MeasureFrames(polygonMeasurement);
            DeformableMesh target = FindFirstTarget();
            Assert.That(target, Is.Not.Null);
            Assert.That(target.IsInitialized, Is.True);
            ISimulationClock clock = bootstrap.SimulationClock;
            int vertexIndex = FindClosestVertex(target.RuntimeData);
            Vector3 point = target.transform.TransformPoint(target.RuntimeData.OriginalVertices[vertexIndex]);
            Vector3 normal = target.transform.TransformDirection(target.RuntimeData.OriginalNormals[vertexIndex]).normalized;
            if (normal.sqrMagnitude < 0.9f) normal = target.transform.forward;

            long normalsBefore = target.RuntimeData.NormalSolveCount;
            long uploadsBefore = target.CompletedUploadCount;
            long recooksBefore = target.ColliderRecookCount;
            Assert.That(QueueImpact(target, clock, ImpactKind.Debug, point, normal, 6000f, 0.32f, 32001u), Is.True);
            yield return WaitFor(() => target.CompletedUploadCount > uploadsBefore);
            long dentNormalTicks = target.RuntimeData.LastNormalSolveStopwatchTicks;
            long dentMeshTicks = target.RuntimeData.LastMeshUploadStopwatchTicks;

            normalsBefore = target.RuntimeData.NormalSolveCount;
            uploadsBefore = target.CompletedUploadCount;
            for (int index = 0; index < 10; index++)
            {
                Assert.That(QueueImpact(target, clock, ImpactKind.Pellet, point, normal, 1800f, 0.18f, (uint)(32100 + index)), Is.True);
            }

            yield return WaitFor(() => target.CompletedUploadCount > uploadsBefore);
            long shotgunNormals = target.RuntimeData.NormalSolveCount - normalsBefore;
            long shotgunUploads = target.CompletedUploadCount - uploadsBefore;
            Assert.That(shotgunNormals, Is.EqualTo(1));
            Assert.That(shotgunUploads, Is.EqualTo(1));
            Assert.That(target.ColliderRecookCount - recooksBefore, Is.Zero);

            Stopwatch explosionWatch = Stopwatch.StartNew();
            Assert.That(TryExplodeAt(bootstrap, point), Is.True);
            explosionWatch.Stop();
            yield return WaitFor(AreReplayTargetsSettled);

            ReplayController replay = bootstrap.ReplayController;
            yield return WaitFor(() => replay.LiveEndTimeSeconds > replay.RetainedStartTimeSeconds);
            Stopwatch seekWatch = Stopwatch.StartNew();
            Assert.That(replay.RequestSeek(replay.RetainedStartTimeSeconds), Is.True);
            yield return WaitFor(() => Math.Abs(replay.CurrentTimeSeconds - replay.RetainedStartTimeSeconds) < 0.0001d);
            seekWatch.Stop();
            Assert.That(replay.ReturnToLive(), Is.True);
            yield return null;

            yield return SceneManager.LoadSceneAsync(
                SceneUtility.GetBuildIndexByScenePath(ImpactLabProjectPaths.PerformanceLabScene),
                LoadSceneMode.Single);
            yield return WarmUp(90);
            var performanceMeasurement = new FrameMeasurement();
            yield return MeasureFrames(performanceMeasurement);
            DeformableMesh dynamicTarget = FindFirstDynamicColliderTarget();
            long performanceRecooks = dynamicTarget != null ? dynamicTarget.ColliderRecookCount : 0L;

            UnityEngine.Debug.Log(
                "[ImpactLab][Stage32Profile] " +
                "Polygon17FrameMs=" + polygonMeasurement.AverageFrameMs.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                " Polygon17Fps=" + (1000d / polygonMeasurement.AverageFrameMs).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                " Polygon17PeakGcBytes=" + polygonMeasurement.PeakGcBytes +
                " DentNormalTicks=" + dentNormalTicks +
                " DentMeshTicks=" + dentMeshTicks +
                " ShotgunNormalSolves=" + shotgunNormals +
                " ShotgunMeshUploads=" + shotgunUploads +
                " StaticProxyRecooks=" + (target.ColliderRecookCount - recooksBefore) +
                " ExplosionMs=" + explosionWatch.Elapsed.TotalMilliseconds.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                " ReplaySeekMs=" + seekWatch.Elapsed.TotalMilliseconds.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                " PerformanceLabFrameMs=" + performanceMeasurement.AverageFrameMs.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                " PerformanceLabFps=" + (1000d / performanceMeasurement.AverageFrameMs).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                " PerformanceLabPeakGcBytes=" + performanceMeasurement.PeakGcBytes +
                " PerformanceLabDynamicRecooks=" + performanceRecooks);
        }

        private static IEnumerator MeasureFrames(FrameMeasurement measurement)
        {
            const int sampleFrames = 90;
            double totalMilliseconds = 0d;
            measurement.PeakGcBytes = 0L;
            ProfilerRecorder gcRecorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Memory,
                "GC Allocated In Frame",
                1);
            for (int index = 0; index < sampleFrames; index++)
            {
                yield return null;
                totalMilliseconds += Time.unscaledDeltaTime * 1000d;
                if (gcRecorder.Valid && gcRecorder.LastValue > measurement.PeakGcBytes)
                    measurement.PeakGcBytes = gcRecorder.LastValue;
            }

            gcRecorder.Dispose();
            measurement.AverageFrameMs = totalMilliseconds / sampleFrames;
        }

        private static IEnumerator WarmUp(int frames)
        {
            for (int index = 0; index < frames; index++) yield return null;
        }

        private static IEnumerator WaitForScene(string path)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (SceneManager.GetActiveScene().path != path && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(path));
        }

        private static IEnumerator WaitFor(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(predicate(), Is.True);
        }

        private static DeformableMesh FindFirstTarget()
        {
            DeformableMesh[] targets = UnityEngine.Object.FindObjectsByType<DeformableMesh>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            return targets.Length > 0 ? targets[0] : null;
        }

        private static DeformableMesh FindFirstDynamicColliderTarget()
        {
            DeformableMesh[] targets = UnityEngine.Object.FindObjectsByType<DeformableMesh>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int index = 0; index < targets.Length; index++)
                if (targets[index].ColliderPolicy != ColliderUpdatePolicy.StaticProxy) return targets[index];
            return null;
        }

        private static bool AreReplayTargetsSettled()
        {
            DeformableMesh[] targets = UnityEngine.Object.FindObjectsByType<DeformableMesh>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            if (targets.Length == 0)
            {
                return false;
            }

            for (int index = 0; index < targets.Length; index++)
            {
                if (targets[index].PendingRequestCount > 0 ||
                    targets[index].IsRestoreActive)
                {
                    return false;
                }
            }

            return true;
        }

        private static int FindClosestVertex(IRuntimeMeshDataView data)
        {
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float distance = data.OriginalVertices[index].sqrMagnitude;
                if (distance < bestDistance) { best = index; bestDistance = distance; }
            }
            return best;
        }

        private static bool QueueImpact(DeformableMesh target, ISimulationClock clock, ImpactKind kind, Vector3 point, Vector3 normal, float energy, float radius, uint sourceId)
        {
            SimulationTimestamp timestamp = clock.CreateEventTimestamp();
            return ImpactData.TryCreateEnergy(kind, point, normal, -normal, -normal * 8f, energy, radius, in timestamp, sourceId, out ImpactData impact, out _) &&
                target.TryQueueImpact(impact, out _);
        }

        private static bool TryExplodeAt(ServiceBootstrap bootstrap, Vector3 point)
        {
            if (!ExplosionParameters.TryCreate(4.25f, 2400f, 1f, 0.24f, 100f, 0f, out ExplosionParameters explosion) ||
                !GrenadeFlightParameters.TryCreate(GrenadeDetonationMode.FuseOnly, 4f, 0f, 2, 0.4f, 0.2f, 720f, in explosion, out GrenadeFlightParameters grenade) ||
                !ProjectileLaunchParameters.TryCreate(0.23f, 1f, 0f, 5f, 200f, 0.024f, 1f, out ProjectileLaunchParameters launch) ||
                !ProjectileReplayIdentity.TryCreate(32021u, 1UL, 0, 32021u, out ProjectileReplayIdentity identity)) return false;
            var spawn = new ProjectileSpawnRequest(ProjectileArchetype.GrenadeShell, point, Vector3.forward * 32f, null, in launch, in identity, in grenade);
            if (!bootstrap.ProjectilePool.TrySpawn(in spawn, out ProjectileHandle handle, out _)) return false;
            return ExplosionRequest.TryCreate(point, Vector3.zero, null, in handle, in identity, GrenadeDetonationReason.Fuse, in explosion, out ExplosionRequest request) &&
                bootstrap.ExplosionService.TryExplode(in request, out ExplosionResult result) && result.Succeeded;
        }

        private sealed class FrameMeasurement
        {
            internal double AverageFrameMs;
            internal long PeakGcBytes;
        }
    }
}
