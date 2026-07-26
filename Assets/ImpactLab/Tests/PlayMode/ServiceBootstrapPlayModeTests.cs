using System.Collections;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class ServiceBootstrapPlayModeTests
    {
        private float previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            DestroyAllBootstraps();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = previousTimeScale;
            DestroyAllBootstraps();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BootstrapRejectsDuplicateServices()
        {
            var primaryObject = new GameObject("Primary Bootstrap");
            ServiceBootstrap primary = primaryObject.AddComponent<ServiceBootstrap>();
            ISimulationClock primaryClock = primary.SimulationClock;

            var duplicateObject = new GameObject("Duplicate Bootstrap");
            ServiceBootstrap duplicate = duplicateObject.AddComponent<ServiceBootstrap>();

            yield return null;

            ServiceBootstrap[] activeBootstraps = Object.FindObjectsByType<ServiceBootstrap>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            BootstrapHealthReport health = ServiceBootstrap.GetHealthReport();

            Assert.That(activeBootstraps, Has.Length.EqualTo(1));
            Assert.That(ServiceBootstrap.Instance, Is.SameAs(primary));
            Assert.That(primaryClock, Is.Not.Null);
            Assert.That(primaryClock, Is.Not.InstanceOf<SimulationClock>());
            Assert.That(primaryClock, Is.Not.InstanceOf<System.IDisposable>());
            Assert.That(primary.SimulationClock, Is.SameAs(primaryClock));
            Assert.That(duplicate == null || duplicate.SimulationClock == null, Is.True);
            Assert.That(health.IsHealthy, Is.True);
            Assert.That(health.RegisteredServiceCount, Is.EqualTo(1));
            Assert.That(health.SimulationClockReady, Is.True);
            Assert.That(health.MeshUpdateBatcherReady, Is.True);
            Assert.That(primary.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(primary.MeshUpdateBatcher.IsInitialized, Is.True);
        }

        [UnityTest]
        public IEnumerator BootstrapSceneTransitionsToPolygon17WithPersistentServices()
        {
            int bootstrapBuildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.BootstrapScene);
            Assert.That(bootstrapBuildIndex, Is.GreaterThanOrEqualTo(0));

            AsyncOperation bootstrapLoad = SceneManager.LoadSceneAsync(
                bootstrapBuildIndex,
                LoadSceneMode.Single);
            Assert.That(bootstrapLoad, Is.Not.Null);
            yield return bootstrapLoad;

            float timeout = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().path != ImpactLabProjectPaths.Polygon17Scene &&
                   Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            BootstrapHealthReport health = ServiceBootstrap.GetHealthReport();
            BootstrapStatusView statusView = Object.FindFirstObjectByType<BootstrapStatusView>(
                FindObjectsInactive.Exclude);
            Assert.That(
                SceneManager.GetActiveScene().path,
                Is.EqualTo(ImpactLabProjectPaths.Polygon17Scene));
            Assert.That(ServiceBootstrap.Instance, Is.Not.Null);
            Assert.That(ServiceBootstrap.Instance.SimulationClock, Is.Not.Null);
            Assert.That(health.IsHealthy, Is.True);
            Assert.That(health.RegisteredServiceCount, Is.EqualTo(1));
            Assert.That(health.SimulationClockReady, Is.True);
            Assert.That(health.MeshUpdateBatcherReady, Is.True);
            Assert.That(ServiceBootstrap.Instance.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(ServiceBootstrap.Instance.MeshUpdateBatcher.IsInitialized, Is.True);
            Assert.That(statusView, Is.Not.Null);
            Assert.That(statusView.StatusLabel, Is.Not.Null);
            Assert.That(statusView.StatusLabel.isActiveAndEnabled, Is.True);
            Assert.That(statusView.StatusLabel.font, Is.Not.Null);
            Assert.That(statusView.StatusLabel.text, Is.EqualTo("SYSTEM // READY"));
            statusView.StatusLabel.ForceMeshUpdate();
            Assert.That(statusView.StatusLabel.textInfo.characterCount, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator BootstrapClockUsesUnscaledTimeWhenUnityTimeScaleIsZero()
        {
            var bootstrapObject = new GameObject("Unscaled Clock Bootstrap");
            ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();
            ISimulationClock clock = bootstrap.SimulationClock;
            Assert.That(clock, Is.Not.Null);

            double initialUiTime = clock.UnscaledUiTimeSeconds;
            long initialTick = clock.TickIndex;
            Time.timeScale = 0f;

            float timeout = Time.realtimeSinceStartup + 2f;
            while (clock.TickIndex == initialTick && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            Assert.That(clock.UnscaledUiTimeSeconds, Is.GreaterThan(initialUiTime));
            Assert.That(clock.TickIndex, Is.GreaterThan(initialTick));
            Assert.That(clock.SimulationTimeSeconds, Is.GreaterThan(0d));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BootstrapRetryAfterInvalidHierarchyReEnablesClockDriver()
        {
            var parent = new GameObject("Invalid Bootstrap Parent");
            var bootstrapObject = new GameObject("Retryable Bootstrap");
            bootstrapObject.transform.SetParent(parent.transform, worldPositionStays: false);
            ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();

            Assert.That(bootstrap.IsPrimaryInstance, Is.False);
            Assert.That(bootstrap.HealthStatus, Is.EqualTo(BootstrapHealthStatus.InvalidHierarchy));
            Assert.That(bootstrap.enabled, Is.False);
            Assert.That(bootstrap.SimulationClock, Is.Null);

            bootstrapObject.transform.SetParent(null, worldPositionStays: false);
            Assert.That(bootstrap.Initialize(), Is.True);
            Assert.That(bootstrap.enabled, Is.True);
            Assert.That(ServiceBootstrap.Instance, Is.SameAs(bootstrap));
            ISimulationClock clock = bootstrap.SimulationClock;
            long initialTick = clock.TickIndex;

            float timeout = Time.realtimeSinceStartup + 2f;
            while (clock.TickIndex == initialTick && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            Assert.That(clock.TickIndex, Is.GreaterThan(initialTick));
            Object.Destroy(parent);
        }

        [UnityTest]
        public IEnumerator PerformanceLabStatusBindsToPersistentBootstrapClock()
        {
            int bootstrapBuildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.BootstrapScene);
            AsyncOperation bootstrapLoad = SceneManager.LoadSceneAsync(
                bootstrapBuildIndex,
                LoadSceneMode.Single);
            Assert.That(bootstrapLoad, Is.Not.Null);
            yield return bootstrapLoad;

            float timeout = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().path != ImpactLabProjectPaths.Polygon17Scene &&
                   Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            Assert.That(ServiceBootstrap.Instance, Is.Not.Null);
            ISimulationClock persistentClock = ServiceBootstrap.Instance.SimulationClock;
            Assert.That(persistentClock, Is.Not.Null);

            int performanceBuildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.PerformanceLabScene);
            Assert.That(performanceBuildIndex, Is.GreaterThanOrEqualTo(0));
            AsyncOperation performanceLoad = SceneManager.LoadSceneAsync(
                performanceBuildIndex,
                LoadSceneMode.Single);
            Assert.That(performanceLoad, Is.Not.Null);
            yield return performanceLoad;
            yield return null;

            SimulationClockStatusView clockStatus =
                Object.FindFirstObjectByType<SimulationClockStatusView>(FindObjectsInactive.Include);
            Assert.That(ServiceBootstrap.Instance.SimulationClock, Is.SameAs(persistentClock));
            Assert.That(clockStatus, Is.Not.Null);
            Assert.That(clockStatus.ClockAvailable, Is.True);
            Assert.That(clockStatus.StatusText, Does.StartWith("CLOCK //"));
            Assert.That(clockStatus.StatusText, Does.Contain("SIM"));

            clockStatus.enabled = false;
            yield return null;
            string disabledStatus = clockStatus.StatusText;
            Assert.That(clockStatus.ClockAvailable, Is.False);
            Assert.That(persistentClock.SetMode(SimulationMode.Paused), Is.True);
            yield return null;
            Assert.That(clockStatus.StatusText, Is.EqualTo(disabledStatus));

            clockStatus.enabled = true;
            yield return null;
            Assert.That(clockStatus.ClockAvailable, Is.True);
            Assert.That(clockStatus.StatusText, Does.Contain("Paused"));
            Assert.That(persistentClock.SetMode(SimulationMode.Playback), Is.True);
            Assert.That(clockStatus.StatusText, Does.Contain("Playback"));
        }

        [UnityTest]
        public IEnumerator DirectPerformanceLabLaunchReportsBootstrapRequiredWithoutCreatingClock()
        {
            int performanceBuildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.PerformanceLabScene);
            Assert.That(performanceBuildIndex, Is.GreaterThanOrEqualTo(0));
            AsyncOperation performanceLoad = SceneManager.LoadSceneAsync(
                performanceBuildIndex,
                LoadSceneMode.Single);
            Assert.That(performanceLoad, Is.Not.Null);
            yield return performanceLoad;
            yield return null;

            SimulationClockStatusView clockStatus =
                Object.FindFirstObjectByType<SimulationClockStatusView>(FindObjectsInactive.Include);
            Assert.That(ServiceBootstrap.Instance, Is.Null);
            Assert.That(clockStatus, Is.Not.Null);
            Assert.That(clockStatus.ClockAvailable, Is.False);
            Assert.That(clockStatus.StatusText, Is.EqualTo("CLOCK // BOOTSTRAP REQUIRED"));
        }

        [UnityTest]
        public IEnumerator PerformanceLabStatusRefreshesImmediatelyWhenBootstrapClockIsReplaced()
        {
            int performanceBuildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.PerformanceLabScene);
            AsyncOperation performanceLoad = SceneManager.LoadSceneAsync(
                performanceBuildIndex,
                LoadSceneMode.Single);
            Assert.That(performanceLoad, Is.Not.Null);
            yield return performanceLoad;

            var firstBootstrapObject = new GameObject("First Status Clock Bootstrap");
            ServiceBootstrap firstBootstrap = firstBootstrapObject.AddComponent<ServiceBootstrap>();
            yield return null;

            SimulationClockStatusView clockStatus =
                Object.FindFirstObjectByType<SimulationClockStatusView>(FindObjectsInactive.Include);
            Assert.That(clockStatus, Is.Not.Null);
            Assert.That(firstBootstrap.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(firstBootstrap.MeshUpdateBatcher.IsInitialized, Is.True);
            Assert.That(clockStatus.MeshBatcherAvailable, Is.True);
            Assert.That(clockStatus.StatusText, Does.Contain("MESH READY"));
            Assert.That(firstBootstrap.SimulationClock.SetMode(SimulationMode.Playback), Is.True);
            Assert.That(clockStatus.StatusText, Does.Contain("Playback"));

            System.Reflection.FieldInfo nextRefreshField = typeof(SimulationClockStatusView).GetField(
                "nextRefreshUiTime",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(nextRefreshField, Is.Not.Null);
            nextRefreshField.SetValue(clockStatus, 1e6d);

            Object.Destroy(firstBootstrapObject);
            yield return null;
            var replacementObject = new GameObject("Replacement Status Clock Bootstrap");
            ServiceBootstrap replacement = replacementObject.AddComponent<ServiceBootstrap>();
            yield return null;

            Assert.That(clockStatus.ClockAvailable, Is.True);
            Assert.That(ServiceBootstrap.Instance, Is.SameAs(replacement));
            Assert.That(replacement.SimulationClock.Mode, Is.EqualTo(SimulationMode.LiveRecording));
            Assert.That(clockStatus.StatusText, Does.Contain("LiveRecording"));
        }

        [UnityTest]
        public IEnumerator DestroyingPrimaryBootstrapDisposesOwnedClock()
        {
            var bootstrapObject = new GameObject("Disposable Clock Bootstrap");
            ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();
            ISimulationClock clock = bootstrap.SimulationClock;
            Assert.That(clock, Is.Not.Null);

            Object.Destroy(bootstrapObject);
            yield return null;

            Assert.That(clock.IsDisposed, Is.True);
            Assert.That(clock.RegisteredTickableCount, Is.Zero);
            Assert.That(ServiceBootstrap.Instance, Is.Null);
        }

        private static void DestroyAllBootstraps()
        {
            ServiceBootstrap[] bootstraps = Object.FindObjectsByType<ServiceBootstrap>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < bootstraps.Length; i++)
            {
                if (bootstraps[i] != null)
                {
                    Object.Destroy(bootstraps[i].gameObject);
                }
            }
        }
    }
}
