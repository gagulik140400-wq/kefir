using System.Collections;
using System.Collections.Generic;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage22PolygonWalkthroughPlayModeTests
    {
        private const string ProductionRootName =
            "Stage 22 Polygon17 Production";
        private const string PlayerRouteName = "Player Route";
        private const string BoundariesName = "Closed Boundaries";
        private const string BlastCellName = "Grenade Arc & Blast Cell";
        private const string BlastReferenceName =
            "Blast Detonation Reference";
        private const float PositionToleranceMeters = 0.08f;
        private const float WalkStepMeters = 0.3f;
        private const int MaximumStepsPerLeg = 360;

        private static readonly string[] WalkthroughNames =
        {
            "Walkthrough 01 Spawn",
            "Walkthrough 02 Shelter",
            "Walkthrough 03 Material Bay",
            "Walkthrough 04 Blast Cell",
            "Walkthrough 05 Collision Service"
        };

        private readonly RaycastHit[] raycastBuffer = new RaycastHit[64];

        [UnityTest]
        public IEnumerator Polygon17WalkthroughPreservesGalleryStateAndContainsPlay()
        {
            yield return LoadPolygon17ThroughBootstrap();

            Scene polygonScene = SceneManager.GetActiveScene();
            Assert.That(polygonScene.name, Is.EqualTo("Polygon17"));
            Transform productionRoot =
                FindSceneRoot(polygonScene, ProductionRootName);
            Assert.That(productionRoot, Is.Not.Null);

            FirstPersonPlayerController player =
                FindSingleActiveSceneBehaviour<FirstPersonPlayerController>(
                    polygonScene);
            Assert.That(player, Is.Not.Null);
            Assert.That(
                CountActiveSceneBehaviours<Camera>(polygonScene),
                Is.EqualTo(2),
                "Polygon17 must expose one world camera and one viewmodel overlay camera.");
            Assert.That(
                CountActiveSceneBehaviours<AudioListener>(polygonScene),
                Is.EqualTo(1),
                "Exactly one active AudioListener is allowed.");

            Polygon17TargetGalleryController gallery =
                FindSingleActiveSceneBehaviour<Polygon17TargetGalleryController>(
                    polygonScene);
            Assert.That(gallery, Is.Not.Null);
            Assert.That(gallery.transform.parent, Is.SameAs(productionRoot));
            Assert.That(gallery.name, Is.EqualTo("Target Gallery"));
            Assert.That(
                gallery.TryValidateConfiguration(out string galleryError),
                Is.True,
                galleryError);
            Assert.That(
                gallery.LogicalTargetCount,
                Is.EqualTo(
                    Polygon17TargetGalleryController
                        .RequiredLogicalTargetCount));

            for (int slotIndex = 0;
                 slotIndex <
                 Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform targetRoot = gallery.GetTargetRoot(slotIndex);
                Assert.That(targetRoot, Is.Not.Null, "Missing slot " + slotIndex);
                Assert.That(
                    targetRoot.gameObject.activeSelf &&
                    targetRoot.gameObject.activeInHierarchy,
                    Is.True,
                    "Stored target root " + slotIndex + " is inactive.");
            }

            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(bootstrap.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(bootstrap.TargetService, Is.Not.Null);

            int selectedSlot = gallery.SelectedSlotIndex;
            Assert.That(
                selectedSlot,
                Is.InRange(
                    0,
                    Polygon17TargetGalleryController
                        .RequiredLogicalTargetCount - 1));
            DeformableMesh selectedDeformable =
                FindRepresentativeDeformable(gallery, selectedSlot);
            Assert.That(selectedDeformable, Is.Not.Null);
            Assert.That(selectedDeformable.IsInitialized, Is.True);
            Assert.That(selectedDeformable.RuntimeData, Is.Not.Null);
            Assert.That(selectedDeformable.RuntimeMesh, Is.Not.Null);

            Transform selectedRoot = gallery.GetTargetRoot(selectedSlot);
            int selectedRootInstanceId = selectedRoot.gameObject.GetInstanceID();
            Mesh selectedRuntimeMesh = selectedDeformable.RuntimeMesh;
            int selectedRuntimeMeshInstanceId =
                selectedRuntimeMesh.GetInstanceID();
            long processedBefore = selectedDeformable
                .CurrentDeformationStatistics
                .ProcessedRequestCount;
            long uploadBefore = selectedDeformable.CompletedUploadCount;
            Vector3[] verticesBefore =
                CopyVertices(selectedDeformable.RuntimeData.CurrentVertices);

            int requestedVertexIndex =
                FindVertexClosestToBoundsCenter(selectedDeformable.RuntimeData);
            Vector3 localNormal = selectedDeformable
                .RuntimeData
                .OriginalNormals[requestedVertexIndex];
            Vector3 worldNormal = selectedDeformable.transform
                .TransformDirection(localNormal)
                .normalized;
            if (worldNormal.sqrMagnitude < 0.999f)
            {
                worldNormal = selectedDeformable.transform.forward;
            }

            Vector3 incomingDirection = -worldNormal;
            SimulationTimestamp timestamp =
                bootstrap.SimulationClock.CreateEventTimestamp();
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    selectedDeformable.transform.TransformPoint(
                        selectedDeformable
                            .RuntimeData
                            .OriginalVertices[requestedVertexIndex]),
                    worldNormal,
                    incomingDirection,
                    incomingDirection * 50f,
                    5000f,
                    0.35f,
                    timestamp,
                    220022001u,
                    out ImpactData impact,
                    out ImpactValidationError impactError),
                Is.True,
                impactError.ToString());
            Assert.That(
                selectedDeformable.TryQueueImpact(
                    impact,
                    out DeformationResult queueResult),
                Is.True,
                queueResult.Status.ToString());
            Assert.That(
                queueResult.Status,
                Is.EqualTo(DeformationResultStatus.Queued));

            float deformationDeadline = Time.realtimeSinceStartup + 5f;
            while ((selectedDeformable
                        .CurrentDeformationStatistics
                        .ProcessedRequestCount <= processedBefore ||
                    selectedDeformable.CompletedUploadCount <= uploadBefore) &&
                   Time.realtimeSinceStartup < deformationDeadline)
            {
                yield return null;
            }

            Assert.That(
                selectedDeformable
                    .CurrentDeformationStatistics
                    .ProcessedRequestCount,
                Is.GreaterThan(processedBefore));
            Assert.That(
                selectedDeformable
                    .CurrentDeformationStatistics
                    .AffectedVertexCount,
                Is.GreaterThan(0));
            Assert.That(
                selectedDeformable.CompletedUploadCount,
                Is.GreaterThan(uploadBefore));
            int changedVertexIndex = FindChangedVertexIndex(
                verticesBefore,
                selectedDeformable.RuntimeData.CurrentVertices);
            Assert.That(
                changedVertexIndex,
                Is.GreaterThanOrEqualTo(0),
                "The queued scene-target impact did not change a vertex.");
            Vector3 deformedVertex = selectedDeformable
                .RuntimeData
                .CurrentVertices[changedVertexIndex];
            long processedAfterImpact = selectedDeformable
                .CurrentDeformationStatistics
                .ProcessedRequestCount;

            int objectCountBeforeSelection =
                CountSceneGameObjects(polygonScene);
            for (int switchIndex = 0;
                 switchIndex <
                 Polygon17TargetGalleryController.RequiredLogicalTargetCount;
                 switchIndex++)
            {
                Assert.That(
                    gallery.TrySelectNext(out uint selectedTargetId),
                    Is.True);
                Assert.That(selectedTargetId, Is.Not.Zero);
                Assert.That(
                    gallery.GetTargetRoot(gallery.SelectedSlotIndex)
                        .gameObject
                        .activeInHierarchy,
                    Is.True);
            }

            Assert.That(gallery.SelectedSlotIndex, Is.EqualTo(selectedSlot));
            Assert.That(
                CountSceneGameObjects(polygonScene),
                Is.EqualTo(objectCountBeforeSelection),
                "Target switching created or destroyed scene objects.");
            Assert.That(
                selectedRoot.gameObject.GetInstanceID(),
                Is.EqualTo(selectedRootInstanceId));
            Assert.That(
                selectedDeformable.RuntimeMesh,
                Is.SameAs(selectedRuntimeMesh));
            Assert.That(
                selectedDeformable.RuntimeMesh.GetInstanceID(),
                Is.EqualTo(selectedRuntimeMeshInstanceId));
            Assert.That(
                selectedDeformable
                    .RuntimeData
                    .CurrentVertices[changedVertexIndex],
                Is.EqualTo(deformedVertex),
                "Local deformed state changed during gallery pose swaps.");
            Assert.That(
                selectedDeformable
                    .CurrentDeformationStatistics
                    .ProcessedRequestCount,
                Is.EqualTo(processedAfterImpact));
            Assert.That(
                Vector3.Distance(
                    selectedRoot.position,
                    gallery.DeployedTargetAnchor.position),
                Is.LessThan(PositionToleranceMeters));
            Assert.That(
                bootstrap.TargetService.CurrentTargetId,
                Is.EqualTo(gallery.SelectedPrimaryTargetId));

            Transform playerRoute =
                FindDirectChild(productionRoot, PlayerRouteName);
            Assert.That(playerRoute, Is.Not.Null);
            Transform[] walkthrough = ResolveWalkthrough(playerRoute);
            yield return WalkCharacterController(player, walkthrough);

            Transform boundaries =
                FindDirectChild(productionRoot, BoundariesName);
            AssertBoundaryContract(boundaries);

            Transform blastCell =
                FindDirectChild(productionRoot, BlastCellName);
            AssertBlastCellContract(blastCell);

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            if (bootstrap != null)
            {
                Object.Destroy(bootstrap.gameObject);
            }

            yield return null;
        }

        private static IEnumerator LoadPolygon17ThroughBootstrap()
        {
            yield return SceneManager.LoadSceneAsync(
                "Bootstrap",
                LoadSceneMode.Single);
            BootstrapSceneLoader automaticLoader =
                Object.FindFirstObjectByType<BootstrapSceneLoader>();
            if (automaticLoader != null)
            {
                automaticLoader.enabled = false;
            }

            Assert.That(ServiceBootstrap.Instance, Is.Not.Null);
            yield return SceneManager.LoadSceneAsync(
                "Polygon17",
                LoadSceneMode.Single);
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private IEnumerator WalkCharacterController(
            FirstPersonPlayerController player,
            Transform[] walkthrough)
        {
            CharacterController characterController =
                player.GetComponent<CharacterController>();
            Assert.That(characterController, Is.Not.Null);
            Assert.That(characterController.enabled, Is.True);

            PlayerInputRouter inputRouter =
                player.GetComponent<PlayerInputRouter>();
            if (inputRouter != null)
            {
                inputRouter.enabled = false;
            }

            player.enabled = false;
            for (int waypointIndex = 0;
                 waypointIndex < walkthrough.Length;
                 waypointIndex++)
            {
                Transform waypoint = walkthrough[waypointIndex];
                int stepCount = 0;
                while (HorizontalDistance(
                           player.transform.position,
                           waypoint.position) >
                       PositionToleranceMeters &&
                       stepCount++ < MaximumStepsPerLeg)
                {
                    Vector3 toWaypoint =
                        waypoint.position - player.transform.position;
                    toWaypoint.y = 0f;
                    float stepLength =
                        Mathf.Min(WalkStepMeters, toWaypoint.magnitude);
                    Vector3 movement =
                        toWaypoint.normalized * stepLength +
                        Vector3.down * 0.025f;
                    characterController.Move(movement);
                    Assert.That(
                        player.transform.position.y,
                        Is.GreaterThan(-0.5f),
                        "Player fell below the map en route to " +
                        waypoint.name + ".");
                    yield return null;
                }

                Assert.That(
                    stepCount,
                    Is.LessThan(MaximumStepsPerLeg),
                    "CharacterController could not reach " + waypoint.name +
                    "; remaining horizontal distance=" +
                    HorizontalDistance(
                        player.transform.position,
                        waypoint.position));
                Assert.That(
                    HorizontalDistance(
                        player.transform.position,
                        waypoint.position),
                    Is.LessThanOrEqualTo(PositionToleranceMeters));
                AssertFloorBelow(player.transform, waypoint.name);
            }
        }

        private void AssertFloorBelow(
            Transform player,
            string waypointName)
        {
            Vector3 origin = player.position + Vector3.up * 1.5f;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                raycastBuffer,
                4f,
                ~0,
                QueryTriggerInteraction.Ignore);
            bool foundFloor = false;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                Collider collider = raycastBuffer[hitIndex].collider;
                if (collider == null ||
                    collider.transform == player ||
                    collider.transform.IsChildOf(player))
                {
                    continue;
                }

                if (raycastBuffer[hitIndex].normal.y >= 0.6f)
                {
                    foundFloor = true;
                    break;
                }
            }

            Assert.That(
                foundFloor,
                Is.True,
                "No upward-facing floor was found below " + waypointName + ".");
        }

        private void AssertBoundaryContract(Transform boundaries)
        {
            Assert.That(boundaries, Is.Not.Null);
            Collider[] colliders =
                boundaries.GetComponentsInChildren<Collider>(
                    includeInactive: true);
            Assert.That(colliders.Length, Is.GreaterThanOrEqualTo(4));
            for (int colliderIndex = 0;
                 colliderIndex < colliders.Length;
                 colliderIndex++)
            {
                Assert.That(
                    colliders[colliderIndex],
                    Is.TypeOf<BoxCollider>(),
                    "Closed boundaries must use primitive BoxColliders.");
                Assert.That(colliders[colliderIndex].isTrigger, Is.False);
            }

            Physics.SyncTransforms();
            AssertRayFindsDescendant(
                new Vector3(0f, 1f, 20f),
                Vector3.left,
                120f,
                boundaries,
                "west boundary");
            AssertRayFindsDescendant(
                new Vector3(0f, 1f, 20f),
                Vector3.right,
                120f,
                boundaries,
                "east boundary");
            AssertRayFindsDescendant(
                new Vector3(0f, 1f, 5f),
                Vector3.back,
                120f,
                boundaries,
                "south boundary");
            AssertRayFindsDescendant(
                new Vector3(-12f, 1f, 20f),
                Vector3.forward,
                120f,
                boundaries,
                "rear boundary beside the sniper aperture");
        }

        private void AssertBlastCellContract(Transform blastCell)
        {
            Assert.That(blastCell, Is.Not.Null);
            Transform detonationReference =
                FindDescendant(blastCell, BlastReferenceName);
            Assert.That(detonationReference, Is.Not.Null);
            Assert.That(
                Vector3.Distance(
                    detonationReference.position,
                    new Vector3(18f, 1.25f, 29f)),
                Is.LessThan(0.01f));

            Collider[] colliders =
                blastCell.GetComponentsInChildren<Collider>(
                    includeInactive: true);
            Assert.That(colliders.Length, Is.GreaterThanOrEqualTo(4));
            for (int colliderIndex = 0;
                 colliderIndex < colliders.Length;
                 colliderIndex++)
            {
                Assert.That(
                    colliders[colliderIndex],
                    Is.TypeOf<BoxCollider>(),
                    "Blast-cell containment must use primitive BoxColliders.");
                Assert.That(colliders[colliderIndex].isTrigger, Is.False);
            }

            Physics.SyncTransforms();
            Vector3 origin = detonationReference.position;
            AssertRayFindsDescendant(
                origin,
                Vector3.left,
                20f,
                blastCell,
                "blast-cell left wall");
            AssertRayFindsDescendant(
                origin,
                Vector3.right,
                20f,
                blastCell,
                "blast-cell right wall");
            AssertRayFindsDescendant(
                origin,
                Vector3.forward,
                20f,
                blastCell,
                "blast-cell rear wall");
            AssertRayFindsDescendant(
                origin,
                Vector3.down,
                5f,
                blastCell,
                "blast-cell floor");
            Assert.That(
                RayFindsDescendant(
                    origin,
                    Vector3.back,
                    6.5f,
                    blastCell),
                Is.False,
                "The documented south entry of the blast cell is obstructed.");
        }

        private void AssertRayFindsDescendant(
            Vector3 origin,
            Vector3 direction,
            float distance,
            Transform expectedRoot,
            string description)
        {
            Assert.That(
                RayFindsDescendant(
                    origin,
                    direction,
                    distance,
                    expectedRoot),
                Is.True,
                "Ray did not find " + description + ".");
        }

        private bool RayFindsDescendant(
            Vector3 origin,
            Vector3 direction,
            float distance,
            Transform expectedRoot)
        {
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                direction,
                raycastBuffer,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore);
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                Collider collider = raycastBuffer[hitIndex].collider;
                if (collider != null &&
                    (collider.transform == expectedRoot ||
                     collider.transform.IsChildOf(expectedRoot)))
                {
                    return true;
                }
            }

            return false;
        }

        private static Transform[] ResolveWalkthrough(Transform playerRoute)
        {
            var walkthrough = new Transform[WalkthroughNames.Length];
            for (int index = 0; index < WalkthroughNames.Length; index++)
            {
                walkthrough[index] =
                    FindDirectChild(playerRoute, WalkthroughNames[index]);
                Assert.That(
                    walkthrough[index],
                    Is.Not.Null,
                    "Missing route waypoint " + WalkthroughNames[index] + ".");
                Assert.That(walkthrough[index].childCount, Is.Zero);
                Assert.That(
                    walkthrough[index].GetComponents<Component>().Length,
                    Is.EqualTo(1),
                    WalkthroughNames[index] +
                    " must remain a Transform-only reference.");
            }

            return walkthrough;
        }

        private static DeformableMesh FindRepresentativeDeformable(
            Polygon17TargetGalleryController gallery,
            int slotIndex)
        {
            uint primaryId = gallery.GetPrimaryTargetId(slotIndex);
            int count = gallery.GetDeformableCount(slotIndex);
            for (int deformableIndex = 0;
                 deformableIndex < count;
                 deformableIndex++)
            {
                DeformableMesh candidate =
                    gallery.GetDeformable(slotIndex, deformableIndex);
                if (candidate != null &&
                    candidate.StableTargetId == primaryId)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static int FindVertexClosestToBoundsCenter(
            IRuntimeMeshDataView runtimeData)
        {
            Vector3 center = runtimeData.OriginalBounds.center;
            int closestIndex = 0;
            float closestDistanceSquared = float.PositiveInfinity;
            for (int vertexIndex = 0;
                 vertexIndex < runtimeData.VertexCount;
                 vertexIndex++)
            {
                float distanceSquared =
                    (runtimeData.OriginalVertices[vertexIndex] - center)
                    .sqrMagnitude;
                if (distanceSquared < closestDistanceSquared)
                {
                    closestDistanceSquared = distanceSquared;
                    closestIndex = vertexIndex;
                }
            }

            return closestIndex;
        }

        private static Vector3[] CopyVertices(
            IReadOnlyList<Vector3> vertices)
        {
            var copy = new Vector3[vertices.Count];
            for (int index = 0; index < vertices.Count; index++)
            {
                copy[index] = vertices[index];
            }

            return copy;
        }

        private static int FindChangedVertexIndex(
            IReadOnlyList<Vector3> before,
            IReadOnlyList<Vector3> after)
        {
            Assert.That(after.Count, Is.EqualTo(before.Count));
            for (int index = 0; index < before.Count; index++)
            {
                if ((before[index] - after[index]).sqrMagnitude >
                    0.000000000001f)
                {
                    return index;
                }
            }

            return -1;
        }

        private static float HorizontalDistance(
            Vector3 first,
            Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }

        private static int CountSceneGameObjects(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                count += roots[rootIndex]
                    .GetComponentsInChildren<Transform>(
                        includeInactive: true)
                    .Length;
            }

            return count;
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

        private static int CountActiveSceneBehaviours<T>(Scene scene)
            where T : Behaviour
        {
            T[] candidates = Object.FindObjectsByType<T>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            int count = 0;
            for (int index = 0; index < candidates.Length; index++)
            {
                T candidate = candidates[index];
                if (candidate.gameObject.scene == scene &&
                    candidate.isActiveAndEnabled)
                {
                    count++;
                }
            }

            return count;
        }

        private static Transform FindSceneRoot(
            Scene scene,
            string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                if (roots[index].name == rootName)
                {
                    return roots[index].transform;
                }
            }

            return null;
        }

        private static Transform FindDirectChild(
            Transform parent,
            string childName)
        {
            if (parent == null)
            {
                return null;
            }

            for (int index = 0; index < parent.childCount; index++)
            {
                Transform child = parent.GetChild(index);
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }

        private static Transform FindDescendant(
            Transform parent,
            string descendantName)
        {
            if (parent == null)
            {
                return null;
            }

            Transform[] descendants =
                parent.GetComponentsInChildren<Transform>(
                    includeInactive: true);
            for (int index = 0; index < descendants.Length; index++)
            {
                if (descendants[index].name == descendantName)
                {
                    return descendants[index];
                }
            }

            return null;
        }
    }
}
