using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.UI;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage23GameplayHudPlayModeTests
    {
        private Scene polygonScene;
        private ServiceBootstrap bootstrap;
        private GameplayHudPresenter presenter;
        private Polygon17TargetGalleryController gallery;
        private PlayerInputRouter inputRouter;
        private WeaponInventory inventory;
        private WeaponController weaponController;
        private uint impactSourceId;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return LoadPolygon17ThroughBootstrap();
            polygonScene = SceneManager.GetActiveScene();
            Assert.That(polygonScene.name, Is.EqualTo("Polygon17"));
            bootstrap = ServiceBootstrap.Instance;
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(bootstrap.TargetService, Is.Not.Null);

            presenter = FindSingleActiveSceneBehaviour<GameplayHudPresenter>(
                polygonScene);
            gallery = FindSingleActiveSceneBehaviour<
                Polygon17TargetGalleryController>(polygonScene);
            inputRouter = FindSingleActiveSceneBehaviour<PlayerInputRouter>(
                polygonScene);
            inventory = presenter.WeaponInventory;
            weaponController = presenter.WeaponController;
            Assert.That(presenter.TargetGallery, Is.SameAs(gallery));
            Assert.That(presenter.InputRouter, Is.SameAs(inputRouter));
            Assert.That(inventory, Is.Not.Null);
            Assert.That(weaponController, Is.Not.Null);
            impactSourceId = 230000u;
            presenter.RefreshNow();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (inputRouter != null)
            {
                inputRouter.ClearUiFocus();
            }

            ServiceBootstrap current = ServiceBootstrap.Instance;
            if (current != null)
            {
                Object.Destroy(current.gameObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator ProductionButtonsSelectTargetsAndWeaponsWhileUiFocusLocksGameplay()
        {
            Assert.That(
                presenter.TargetButtons,
                Has.Length.EqualTo(
                    GameplayHudPresenter.RequiredTargetButtonCount));
            Assert.That(
                presenter.WeaponButtons,
                Has.Length.EqualTo(
                    GameplayHudPresenter.RequiredWeaponButtonCount));

            var stableIds = new HashSet<uint>();
            for (int slotIndex = 0;
                 slotIndex < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 slotIndex++)
            {
                uint expectedId = gallery.GetPrimaryTargetId(slotIndex);
                Assert.That(expectedId, Is.Not.Zero);
                Assert.That(stableIds.Add(expectedId), Is.True);
                presenter.TargetButtons[slotIndex].onClick.Invoke();
                yield return null;
                Assert.That(gallery.SelectedSlotIndex, Is.EqualTo(slotIndex));
                Assert.That(gallery.SelectedPrimaryTargetId, Is.EqualTo(expectedId));
            }

            int cycleStart = gallery.SelectedSlotIndex;
            for (int index = 0;
                 index < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 index++)
            {
                presenter.NextTargetButton.onClick.Invoke();
                yield return null;
            }

            Assert.That(gallery.SelectedSlotIndex, Is.EqualTo(cycleStart));
            presenter.PreviousTargetButton.onClick.Invoke();
            yield return null;
            Assert.That(
                gallery.SelectedSlotIndex,
                Is.EqualTo(
                    (cycleStart +
                     Polygon17TargetGalleryController.RequiredLogicalTargetCount - 1) %
                    Polygon17TargetGalleryController.RequiredLogicalTargetCount));

            for (int weaponSlot = 0;
                 weaponSlot < GameplayHudPresenter.RequiredWeaponButtonCount;
                 weaponSlot++)
            {
                presenter.WeaponButtons[weaponSlot].onClick.Invoke();
                yield return null;
                Assert.That(inventory.SelectedSlotIndex, Is.EqualTo(weaponSlot));
            }

            inputRouter.SetUiFocus(true);
            int lockedSlot = gallery.SelectedSlotIndex;
            Assert.That(
                inputRouter.TryDispatchCommandForTests(
                    PlayerCommandKind.TargetNext,
                    SimulationMode.LiveRecording,
                    uiFocus: true,
                    sliderDrag: false,
                    applicationFocused: true),
                Is.False);
            Assert.That(gallery.SelectedSlotIndex, Is.EqualTo(lockedSlot));
            Assert.That(inputRouter.GameplayInputAllowed, Is.False);

            presenter.NextTargetButton.onClick.Invoke();
            yield return null;
            Assert.That(
                gallery.SelectedSlotIndex,
                Is.EqualTo(
                    (lockedSlot + 1) %
                    Polygon17TargetGalleryController.RequiredLogicalTargetCount),
                "The deliberate HUD command did not bypass only the UI-focus gate.");
            Assert.That(
                inputRouter.TryIssueUiCommandForTests(
                    PlayerCommandKind.Fire,
                    SimulationMode.LiveRecording,
                    applicationFocused: true),
                Is.False,
                "Fire must never enter the intentional HUD-command whitelist.");
            Assert.That(
                inputRouter.TryIssueUiCommandForTests(
                    PlayerCommandKind.TargetNext,
                    SimulationMode.Playback,
                    applicationFocused: true),
                Is.False,
                "HUD commands must not mutate playback state.");

            InputSystemUIInputModule[] modules =
                Object.FindObjectsByType<InputSystemUIInputModule>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            EventSystem[] eventSystems =
                Object.FindObjectsByType<EventSystem>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            Assert.That(modules, Has.Length.EqualTo(1));
            Assert.That(eventSystems, Has.Length.EqualTo(1));
            Assert.That(modules[0].GetComponent<EventSystem>(), Is.SameAs(eventSystems[0]));

            presenter.WeaponButtons[2].onClick.Invoke();
            yield return null;
            Assert.That(inventory.SelectedSlotIndex, Is.EqualTo(2));
            WeaponScopeOverlay scope = weaponController.ScopeOverlay;
            Assert.That(scope, Is.Not.Null);
            scope.SetPresentation(visible: true, alpha: 1f);
            presenter.RefreshNow();
            Assert.That(presenter.CrosshairCanvasGroup.alpha, Is.Zero);
            scope.SetPresentation(visible: false, alpha: 0f);
            presenter.RefreshNow();
            Assert.That(presenter.CrosshairCanvasGroup.alpha, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator DirectAndCyclicSelectionPreserveRuntimeMeshAndExactHudStatistics()
        {
            presenter.TargetButtons[0].onClick.Invoke();
            yield return null;
            DeformableMesh target = FindRepresentativeDeformable(gallery, 0);
            Assert.That(target, Is.Not.Null);
            Mesh runtimeMesh = target.RuntimeMesh;
            int runtimeMeshId = runtimeMesh.GetInstanceID();
            int rootId = gallery.GetTargetRoot(0).gameObject.GetInstanceID();

            yield return DamageTarget(target);
            int expectedChanged = CountChangedVerticesInSlot(gallery, 0);
            int expectedTotal = CountVerticesInSlot(gallery, 0);
            Assert.That(expectedChanged, Is.GreaterThan(0));
            Assert.That(
                gallery.TryGetSlotMetrics(0, out TargetGallerySlotMetrics metrics),
                Is.True);
            Assert.That(metrics.ChangedVertexCount, Is.EqualTo(expectedChanged));
            Assert.That(metrics.TotalVertexCount, Is.EqualTo(expectedTotal));
            Assert.That(
                metrics.ChangedVertexPercent,
                Is.EqualTo(expectedChanged * 100f / expectedTotal).Within(0.00001f));
            Vector3[] damaged = CopyVertices(target.RuntimeData.CurrentVertices);

            presenter.TargetButtons[3].onClick.Invoke();
            yield return null;
            Assert.That(gallery.SelectedSlotIndex, Is.EqualTo(3));
            presenter.TargetButtons[0].onClick.Invoke();
            yield return null;
            for (int index = 0;
                 index < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 index++)
            {
                presenter.NextTargetButton.onClick.Invoke();
                yield return null;
            }

            Assert.That(gallery.SelectedSlotIndex, Is.Zero);
            Assert.That(gallery.GetTargetRoot(0).gameObject.GetInstanceID(), Is.EqualTo(rootId));
            Assert.That(target.RuntimeMesh, Is.SameAs(runtimeMesh));
            Assert.That(target.RuntimeMesh.GetInstanceID(), Is.EqualTo(runtimeMeshId));
            AssertVerticesExactlyEqual(damaged, target.RuntimeData.CurrentVertices);
            Assert.That(CountChangedVerticesInSlot(gallery, 0), Is.EqualTo(expectedChanged));

            presenter.RefreshNow();
            string expectedReadout = string.Format(
                CultureInfo.InvariantCulture,
                "{0} / {1}",
                expectedChanged,
                expectedTotal);
            Assert.That(presenter.TargetVerticesLabel.text, Does.Contain(expectedReadout));
        }

        [UnityTest]
        public IEnumerator RestoreCurrentCoversLogicalShellsAndRestoreAllCoversOnlyGalleryGroup()
        {
            presenter.TargetButtons[0].onClick.Invoke();
            yield return null;
            DeformableMesh otherSlot = FindRepresentativeDeformable(gallery, 0);
            yield return DamageTarget(otherSlot);
            Vector3[] otherSlotDamaged =
                CopyVertices(otherSlot.RuntimeData.CurrentVertices);

            presenter.TargetButtons[4].onClick.Invoke();
            yield return null;
            int selectedShellCount = gallery.GetDeformableCount(4);
            Assert.That(selectedShellCount, Is.GreaterThanOrEqualTo(1));
            for (int shellIndex = 0; shellIndex < selectedShellCount; shellIndex++)
            {
                yield return DamageTarget(gallery.GetDeformable(4, shellIndex));
            }

            presenter.ImmediateRestoreModeButton.onClick.Invoke();
            Assert.That(inputRouter.SelectedRestoreMode, Is.EqualTo(RestoreMode.Immediate));
            long acceptedBefore = inputRouter.AcceptedCommandCount;
            presenter.RestoreCurrentButton.onClick.Invoke();
            Assert.That(inputRouter.LastRestoreResult.Accepted, Is.True);
            Assert.That(
                inputRouter.LastRestoreResult.RequestedTargetCount,
                Is.EqualTo(selectedShellCount));
            presenter.RestoreCurrentButton.onClick.Invoke();
            Assert.That(
                inputRouter.AcceptedCommandCount,
                Is.EqualTo(acceptedBefore + 1),
                "Restore command spam was accepted during the busy/cooldown window.");
            yield return WaitForRestoreReady();

            for (int shellIndex = 0; shellIndex < selectedShellCount; shellIndex++)
            {
                Assert.That(
                    gallery.GetDeformable(4, shellIndex).RuntimeData.IsExactOriginalState,
                    Is.True,
                    "Selected logical shell " + shellIndex + " was not restored.");
            }

            Assert.That(otherSlot.RuntimeData.IsExactOriginalState, Is.False);
            AssertVerticesExactlyEqual(
                otherSlotDamaged,
                otherSlot.RuntimeData.CurrentVertices);

            int galleryMeshCount = CountGalleryDeformables(gallery);
            presenter.RestoreAllButton.onClick.Invoke();
            Assert.That(inputRouter.LastRestoreResult.Accepted, Is.True);
            Assert.That(
                inputRouter.LastRestoreResult.Scope,
                Is.EqualTo(RestoreCommandScope.TargetGroup));
            Assert.That(
                inputRouter.LastRestoreResult.RequestedTargetCount,
                Is.EqualTo(galleryMeshCount),
                "Restore All must issue the cached gallery group, not the global registry.");
            yield return WaitForRestoreReady();

            for (int slotIndex = 0;
                 slotIndex < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 slotIndex++)
            {
                for (int deformableIndex = 0;
                     deformableIndex < gallery.GetDeformableCount(slotIndex);
                     deformableIndex++)
                {
                    Assert.That(
                        gallery.GetDeformable(slotIndex, deformableIndex)
                            .RuntimeData.IsExactOriginalState,
                        Is.True,
                        "Gallery slot " + slotIndex + ", shell " + deformableIndex +
                        " was not restored.");
                }
            }
        }

        private IEnumerator DamageTarget(DeformableMesh target)
        {
            Assert.That(target, Is.Not.Null);
            Assert.That(target.IsInitialized, Is.True);
            IRuntimeMeshDataView data = target.RuntimeData;
            int vertexIndex = FindVertexClosestToBoundsCenter(data);
            Vector3 localNormal = data.OriginalNormals[vertexIndex];
            Vector3 worldNormal = target.transform.TransformDirection(localNormal).normalized;
            if (worldNormal.sqrMagnitude < 0.999f)
            {
                worldNormal = target.transform.forward;
            }

            Vector3 incoming = -worldNormal;
            long processedBefore =
                target.CurrentDeformationStatistics.ProcessedRequestCount;
            long uploadBefore = target.CompletedUploadCount;
            SimulationTimestamp timestamp =
                bootstrap.SimulationClock.CreateEventTimestamp();
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    target.transform.TransformPoint(
                        data.OriginalVertices[vertexIndex]),
                    worldNormal,
                    incoming,
                    incoming * 50f,
                    5000f,
                    0.35f,
                    timestamp,
                    ++impactSourceId,
                    out ImpactData impact,
                    out ImpactValidationError error),
                Is.True,
                error.ToString());
            Assert.That(
                target.TryQueueImpact(impact, out DeformationResult queued),
                Is.True,
                queued.Status.ToString());

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((target.CurrentDeformationStatistics.ProcessedRequestCount <=
                    processedBefore ||
                    target.CompletedUploadCount <= uploadBefore) &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                target.CurrentDeformationStatistics.ProcessedRequestCount,
                Is.GreaterThan(processedBefore));
            Assert.That(target.CompletedUploadCount, Is.GreaterThan(uploadBefore));
            Assert.That(target.RuntimeData.IsExactOriginalState, Is.False);
        }

        private IEnumerator WaitForRestoreReady()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (inputRouter.RestoreCommandBusy &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(inputRouter.RestoreCommandBusy, Is.False);
        }

        private static int CountGalleryDeformables(
            Polygon17TargetGalleryController targetGallery)
        {
            int count = 0;
            for (int slotIndex = 0;
                 slotIndex < Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 slotIndex++)
            {
                count += targetGallery.GetDeformableCount(slotIndex);
            }

            return count;
        }

        private static int CountVerticesInSlot(
            Polygon17TargetGalleryController targetGallery,
            int slotIndex)
        {
            int count = 0;
            for (int deformableIndex = 0;
                 deformableIndex < targetGallery.GetDeformableCount(slotIndex);
                 deformableIndex++)
            {
                count += targetGallery.GetDeformable(slotIndex, deformableIndex)
                    .RuntimeData.VertexCount;
            }

            return count;
        }

        private static int CountChangedVerticesInSlot(
            Polygon17TargetGalleryController targetGallery,
            int slotIndex)
        {
            int changed = 0;
            for (int deformableIndex = 0;
                 deformableIndex < targetGallery.GetDeformableCount(slotIndex);
                 deformableIndex++)
            {
                IRuntimeMeshDataView data =
                    targetGallery.GetDeformable(slotIndex, deformableIndex).RuntimeData;
                for (int vertexIndex = 0;
                     vertexIndex < data.VertexCount;
                     vertexIndex++)
                {
                    Vector3 current = data.CurrentVertices[vertexIndex];
                    Vector3 original = data.OriginalVertices[vertexIndex];
                    if (current.x != original.x ||
                        current.y != original.y ||
                        current.z != original.z)
                    {
                        changed++;
                    }
                }
            }

            return changed;
        }

        private static DeformableMesh FindRepresentativeDeformable(
            Polygon17TargetGalleryController targetGallery,
            int slotIndex)
        {
            uint primaryId = targetGallery.GetPrimaryTargetId(slotIndex);
            for (int index = 0;
                 index < targetGallery.GetDeformableCount(slotIndex);
                 index++)
            {
                DeformableMesh candidate =
                    targetGallery.GetDeformable(slotIndex, index);
                if (candidate != null && candidate.StableTargetId == primaryId)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static int FindVertexClosestToBoundsCenter(
            IRuntimeMeshDataView data)
        {
            Vector3 center = data.OriginalBounds.center;
            int closest = 0;
            float closestDistance = float.PositiveInfinity;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float distance =
                    (data.OriginalVertices[index] - center).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = index;
                }
            }

            return closest;
        }

        private static Vector3[] CopyVertices(
            IReadOnlyList<Vector3> vertices)
        {
            var copy = new Vector3[vertices.Count];
            for (int index = 0; index < copy.Length; index++)
            {
                copy[index] = vertices[index];
            }

            return copy;
        }

        private static void AssertVerticesExactlyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Vertex " + index);
            }
        }

        private static IEnumerator LoadPolygon17ThroughBootstrap()
        {
            yield return SceneManager.LoadSceneAsync(
                "Bootstrap",
                LoadSceneMode.Single);
            BootstrapSceneLoader loader =
                Object.FindFirstObjectByType<BootstrapSceneLoader>();
            if (loader != null)
            {
                loader.enabled = false;
            }

            Assert.That(ServiceBootstrap.Instance, Is.Not.Null);
            yield return SceneManager.LoadSceneAsync(
                "Polygon17",
                LoadSceneMode.Single);
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static T FindSingleActiveSceneBehaviour<T>(Scene scene)
            where T : Behaviour
        {
            T[] candidates = Object.FindObjectsByType<T>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            T found = null;
            int count = 0;
            for (int index = 0; index < candidates.Length; index++)
            {
                T candidate = candidates[index];
                if (candidate.gameObject.scene == scene &&
                    candidate.isActiveAndEnabled)
                {
                    found = candidate;
                    count++;
                }
            }

            Assert.That(
                count,
                Is.EqualTo(1),
                "Expected one active " + typeof(T).Name + " in Polygon17.");
            return found;
        }
    }
}
