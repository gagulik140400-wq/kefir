using System;
using System.IO;
using System.Reflection;
using ImpactLab.Deformation;
using ImpactLab.Player;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage22TargetGalleryTests
    {
        private const float PositionTolerance = 0.000001f;

        [Test]
        public void FiveSlotSelectionMovesExistingRootsAndPreservesTheirOwnedState()
        {
            GalleryFixture fixture = GalleryFixture.Create();
            try
            {
                Assert.That(
                    fixture.Controller.TryValidateConfiguration(out string error),
                    Is.True,
                    error);
                Assert.That(
                    fixture.Controller.LogicalTargetCount,
                    Is.EqualTo(
                        Polygon17TargetGalleryController
                            .RequiredLogicalTargetCount));
                Assert.That(fixture.Controller.StorageAnchorCount, Is.EqualTo(5));
                Assert.That(fixture.Controller.SelectedSlotIndex, Is.EqualTo(0));
                Assert.That(
                    fixture.Controller.SelectedPrimaryTargetId,
                    Is.EqualTo(1001u));
                AssertPose(
                    fixture.DeployedAnchor,
                    fixture.TargetRoots[0]);

                int[] instanceIds = new int[fixture.TargetRoots.Length];
                Mesh[] sharedMeshes = new Mesh[fixture.TargetRoots.Length];
                for (int index = 0; index < fixture.TargetRoots.Length; index++)
                {
                    instanceIds[index] =
                        fixture.TargetRoots[index].gameObject.GetInstanceID();
                    sharedMeshes[index] =
                        fixture.TargetRoots[index]
                            .GetComponent<MeshFilter>()
                            .sharedMesh;
                    Assert.That(
                        fixture.TargetRoots[index].gameObject.activeInHierarchy,
                        Is.True);
                }

                Assert.That(
                    fixture.Controller.TrySelectNext(out uint selectedId),
                    Is.True);
                Assert.That(selectedId, Is.EqualTo(2001u));
                AssertPose(
                    fixture.StorageAnchors[0],
                    fixture.TargetRoots[0]);
                AssertPose(
                    fixture.DeployedAnchor,
                    fixture.TargetRoots[1]);

                Assert.That(
                    fixture.Controller.TrySelectPrevious(out selectedId),
                    Is.True);
                Assert.That(selectedId, Is.EqualTo(1001u));
                Assert.That(fixture.Controller.SelectionCount, Is.EqualTo(2L));

                Assert.That(
                    fixture.Controller.TrySelectPrevious(out selectedId),
                    Is.True);
                Assert.That(selectedId, Is.EqualTo(5001u));
                Assert.That(fixture.Controller.SelectedSlotIndex, Is.EqualTo(4));
                AssertPose(
                    fixture.DeployedAnchor,
                    fixture.TargetRoots[4]);

                for (int index = 0; index < fixture.TargetRoots.Length; index++)
                {
                    Assert.That(
                        fixture.TargetRoots[index].gameObject.activeInHierarchy,
                        Is.True,
                        "Slot " + index + " was deactivated.");
                    Assert.That(
                        fixture.TargetRoots[index].gameObject.GetInstanceID(),
                        Is.EqualTo(instanceIds[index]),
                        "Slot " + index + " root was replaced.");
                    Assert.That(
                        fixture.TargetRoots[index]
                            .GetComponent<MeshFilter>()
                            .sharedMesh,
                        Is.SameAs(sharedMeshes[index]),
                        "Slot " + index + " Mesh reference changed.");
                }
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void LogicalSelectionSynchronizesRepresentativeIdsWithTargetService()
        {
            GalleryFixture fixture = GalleryFixture.Create();
            using (var clock = new SimulationClock(1d / 60d, 220022u))
            using (var service = new TargetService(clock))
            {
                try
                {
                    for (int index = 0;
                         index < fixture.PrimaryDeformables.Length;
                         index++)
                    {
                        Assert.That(
                            service.RegisterTarget(
                                fixture.PrimaryDeformables[index]),
                            Is.True);
                    }

                    Assert.That(
                        fixture.Controller
                            .TrySynchronizeTargetServiceForTests(service),
                        Is.True);
                    Assert.That(service.CurrentTargetId, Is.EqualTo(1001u));

                    Assert.That(
                        fixture.Controller.TrySelectSlot(
                            4,
                            out uint selectedId),
                        Is.True);
                    Assert.That(selectedId, Is.EqualTo(5001u));
                    Assert.That(
                        fixture.Controller
                            .TrySynchronizeTargetServiceForTests(service),
                        Is.True);
                    Assert.That(service.CurrentTargetId, Is.EqualTo(5001u));
                    Assert.That(
                        fixture.Controller.TargetServiceSynchronized,
                        Is.True);
                }
                finally
                {
                    fixture.Dispose();
                }
            }
        }

        [Test]
        public void PlayerRouterUsesOptionalGalleryForQAndECommands()
        {
            GalleryFixture fixture = GalleryFixture.Create();
            var routerObject = new GameObject("Stage22 Router Fixture");
            routerObject.SetActive(false);
            try
            {
                PlayerInputRouter router =
                    routerObject.AddComponent<PlayerInputRouter>();
                SetPrivateField(router, "targetGallery", fixture.Controller);
                MethodInfo selectMethod = typeof(PlayerInputRouter).GetMethod(
                    "TrySelectTarget",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(selectMethod, Is.Not.Null);

                Assert.That(
                    (bool)selectMethod.Invoke(router, new object[] { true }),
                    Is.True);
                Assert.That(fixture.Controller.SelectedSlotIndex, Is.EqualTo(1));
                Assert.That(
                    fixture.Controller.SelectedPrimaryTargetId,
                    Is.EqualTo(2001u));

                Assert.That(
                    (bool)selectMethod.Invoke(router, new object[] { false }),
                    Is.True);
                Assert.That(fixture.Controller.SelectedSlotIndex, Is.EqualTo(0));
                Assert.That(
                    fixture.Controller.SelectedPrimaryTargetId,
                    Is.EqualTo(1001u));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(routerObject);
                fixture.Dispose();
            }
        }

        [Test]
        public void SelectionHotPathContainsNoObjectLifecycleCalls()
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets(
                "Polygon17TargetGalleryController t:Script");
            Assert.That(guids, Has.Length.EqualTo(1));
            string assetPath =
                UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
            string source = File.ReadAllText(Path.GetFullPath(assetPath));
            Assert.That(source, Does.Not.Contain("Instantiate("));
            Assert.That(source, Does.Not.Contain("Destroy("));
            Assert.That(source, Does.Not.Contain(".SetActive("));
            Assert.That(source, Does.Not.Contain("System.Linq"));
        }

        private static void AssertPose(
            Transform expected,
            Transform actual)
        {
            Assert.That(
                Vector3.Distance(expected.position, actual.position),
                Is.LessThan(PositionTolerance));
            Assert.That(
                Quaternion.Angle(expected.rotation, actual.rotation),
                Is.LessThan(PositionTolerance));
        }

        private static void SetPrivateField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private sealed class GalleryFixture : IDisposable
        {
            private readonly GameObject root;
            private readonly Mesh[] meshes;

            private GalleryFixture(
                GameObject fixtureRoot,
                Polygon17TargetGalleryController controller,
                Transform deployedAnchor,
                Transform[] storageAnchors,
                Transform[] targetRoots,
                DeformableMesh[] primaryDeformables,
                Mesh[] ownedMeshes)
            {
                root = fixtureRoot;
                Controller = controller;
                DeployedAnchor = deployedAnchor;
                StorageAnchors = storageAnchors;
                TargetRoots = targetRoots;
                PrimaryDeformables = primaryDeformables;
                meshes = ownedMeshes;
            }

            public Polygon17TargetGalleryController Controller { get; }

            public Transform DeployedAnchor { get; }

            public Transform[] StorageAnchors { get; }

            public Transform[] TargetRoots { get; }

            public DeformableMesh[] PrimaryDeformables { get; }

            public static GalleryFixture Create()
            {
                var root = new GameObject("Stage22 Gallery Fixture");
                root.SetActive(false);
                Polygon17TargetGalleryController controller =
                    root.AddComponent<Polygon17TargetGalleryController>();

                var deployedObject = new GameObject("Deployed Anchor");
                deployedObject.transform.SetParent(root.transform, false);
                deployedObject.transform.position =
                    new Vector3(0f, 0f, 28f);

                var storageAnchors = new Transform[5];
                var targetRoots = new Transform[5];
                var deformables = new DeformableMesh[5];
                var meshes = new Mesh[5];
                var primaryIds =
                    new uint[] { 1001u, 2001u, 3001u, 4001u, 5001u };
                for (int index = 0; index < 5; index++)
                {
                    var anchorObject =
                        new GameObject("Storage Anchor " + index);
                    anchorObject.transform.SetParent(root.transform, false);
                    anchorObject.transform.position =
                        new Vector3(-6f + index * 3f, 0f, 10f);
                    anchorObject.transform.rotation =
                        Quaternion.Euler(0f, index * 7f, 0f);
                    storageAnchors[index] = anchorObject.transform;

                    var targetObject =
                        new GameObject("Target Root " + index);
                    MeshFilter filter =
                        targetObject.AddComponent<MeshFilter>();
                    targetObject.AddComponent<MeshRenderer>();
                    meshes[index] = new Mesh
                    {
                        name = "Stage22 Owned Test Mesh " + index
                    };
                    filter.sharedMesh = meshes[index];
                    DeformableMesh deformable =
                        targetObject.AddComponent<DeformableMesh>();
                    SetPrivateField(
                        deformable,
                        "stableTargetId",
                        primaryIds[index]);
                    targetRoots[index] = targetObject.transform;
                    deformables[index] = deformable;
                }

                SetPrivateField(
                    controller,
                    "deployedTargetAnchor",
                    deployedObject.transform);
                SetPrivateField(
                    controller,
                    "storageAnchors",
                    storageAnchors);
                SetPrivateField(controller, "targetRoots", targetRoots);
                SetPrivateField(controller, "primaryTargetIds", primaryIds);
                SetPrivateField(controller, "initialSelectedSlot", 0);
                root.SetActive(true);
                Assert.That(
                    controller.TrySelectSlot(0, out uint initializedTargetId),
                    Is.True);
                Assert.That(initializedTargetId, Is.EqualTo(1001u));
                return new GalleryFixture(
                    root,
                    controller,
                    deployedObject.transform,
                    storageAnchors,
                    targetRoots,
                    deformables,
                    meshes);
            }

            public void Dispose()
            {
                for (int index = 0; index < TargetRoots.Length; index++)
                {
                    if (TargetRoots[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(
                            TargetRoots[index].gameObject);
                    }
                }

                UnityEngine.Object.DestroyImmediate(root);
                for (int index = 0; index < meshes.Length; index++)
                {
                    if (meshes[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(meshes[index]);
                    }
                }
            }
        }
    }
}
