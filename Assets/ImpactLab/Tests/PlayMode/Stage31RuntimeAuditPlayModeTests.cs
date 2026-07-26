using System.Collections;
using ImpactLab.Deformation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage31RuntimeAuditPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            DestroyAllBootstraps();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DestroyAllBootstraps();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BootstrapToPolygon17KeepsOneClockUiAudioAndInstanceOwnedTargetMeshesAfterReload()
        {
            int bootstrapIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.BootstrapScene);
            int polygonIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.Polygon17Scene);
            Assert.That(bootstrapIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(polygonIndex, Is.GreaterThanOrEqualTo(0));

            yield return SceneManager.LoadSceneAsync(bootstrapIndex, LoadSceneMode.Single);
            yield return WaitForPolygon17();
            AssertRuntimeInfrastructure();
            AssertInstanceOwnedTargetMeshes();

            yield return SceneManager.LoadSceneAsync(polygonIndex, LoadSceneMode.Single);
            yield return null;
            AssertRuntimeInfrastructure();
            AssertInstanceOwnedTargetMeshes();
        }

        private static IEnumerator WaitForPolygon17()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().path != ImpactLabProjectPaths.Polygon17Scene &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                SceneManager.GetActiveScene().path,
                Is.EqualTo(ImpactLabProjectPaths.Polygon17Scene));
        }

        private static void AssertRuntimeInfrastructure()
        {
            ServiceBootstrap[] bootstraps = Object.FindObjectsByType<ServiceBootstrap>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            EventSystem[] eventSystems = Object.FindObjectsByType<EventSystem>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.That(bootstraps, Has.Length.EqualTo(1));
            Assert.That(bootstraps[0].SimulationClock, Is.Not.Null);
            Assert.That(bootstraps[0].ReplayController, Is.Not.Null);
            Assert.That(bootstraps[0].TimelineSliderPresenter, Is.Not.Null);
            Assert.That(eventSystems, Has.Length.EqualTo(1));
            Assert.That(listeners, Has.Length.EqualTo(1));
        }

        private static void AssertInstanceOwnedTargetMeshes()
        {
            DeformableMesh[] targets = Object.FindObjectsByType<DeformableMesh>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(targets.Length, Is.GreaterThanOrEqualTo(5));
            for (int index = 0; index < targets.Length; index++)
            {
                DeformableMesh target = targets[index];
                Assert.That(target.IsInitialized, Is.True, target.name);
                Assert.That(target.RuntimeMesh, Is.Not.Null, target.name);
                Assert.That(target.RuntimeMesh, Is.Not.SameAs(target.SourceMesh), target.name);
                Assert.That(
                    target.GetComponent<MeshFilter>().sharedMesh,
                    Is.SameAs(target.RuntimeMesh),
                    target.name);
            }
        }

        private static void DestroyAllBootstraps()
        {
            ServiceBootstrap[] bootstraps = Object.FindObjectsByType<ServiceBootstrap>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int index = 0; index < bootstraps.Length; index++)
            {
                if (bootstraps[index] != null)
                {
                    Object.Destroy(bootstraps[index].gameObject);
                }
            }
        }
    }
}
