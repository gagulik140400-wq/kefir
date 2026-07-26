using System;
using System.Collections.Generic;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage23GroupRestoreTests
    {
        private const double FixedTickSeconds = 0.02d;

        [Test]
        public void LogicalGroupUsesOneTimestampAndRegistryStableIdOrder()
        {
            using (var environment = new TestEnvironment(23001u))
            {
                TargetFixture third = environment.CreateTarget(23013u);
                TargetFixture outsider = environment.CreateTarget(23014u);
                TargetFixture first = environment.CreateTarget(23011u);
                TargetFixture second = environment.CreateTarget(23012u);
                var callerOwnedGroup = new[]
                {
                    third.Component,
                    first.Component,
                    second.Component
                };
                var completedTargetIds = new List<uint>();
                var completedEvents = new List<RestoreEvent>();
                environment.Service.RestoreEventRecorded += restoreEvent =>
                {
                    completedTargetIds.Add(restoreEvent.Patch.After.TargetId);
                    completedEvents.Add(restoreEvent);
                };

                RestoreCommandResult result = environment.Service.RestoreTargetGroup(
                    first.Component.StableTargetId,
                    callerOwnedGroup,
                    callerOwnedGroup.Length);

                Assert.That((int)RestoreCommandScope.TargetGroup, Is.EqualTo(3));
                Assert.That(result.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
                Assert.That(result.Scope, Is.EqualTo(RestoreCommandScope.TargetGroup));
                Assert.That(result.RequestedTargetId, Is.EqualTo(first.Component.StableTargetId));
                Assert.That(result.RequestedTargetCount, Is.EqualTo(3));
                Assert.That(result.AcceptedTargetCount, Is.EqualTo(3));
                Assert.That(result.CommandTimestamp.IsClockIssued, Is.True);
                Assert.That(environment.Flush(), Is.EqualTo(3));
                Assert.That(
                    completedTargetIds,
                    Is.EqualTo(new[] { 23011u, 23012u, 23013u }),
                    "Caller array order leaked into restore dispatch instead of stable-ID order.");
                Assert.That(outsider.Component.HasLastRestoreEvent, Is.False);
                for (int index = 0; index < completedEvents.Count; index++)
                {
                    Assert.That(completedEvents[index].Scope,
                        Is.EqualTo(RestoreCommandScope.TargetGroup));
                    Assert.That(completedEvents[index].RequestedTargetId,
                        Is.EqualTo(first.Component.StableTargetId));
                    Assert.That(completedEvents[index].CommandTimestamp,
                        Is.EqualTo(result.CommandTimestamp));
                }
            }
        }

        [Test]
        public void ZeroNamedGalleryGroupRestoresOnlyProvidedRegisteredMembers()
        {
            using (var environment = new TestEnvironment(23002u))
            {
                TargetFixture firstGalleryMesh = environment.CreateTarget(23101u);
                TargetFixture unrelatedRegistryTarget = environment.CreateTarget(23102u);
                TargetFixture secondGalleryMesh = environment.CreateTarget(23103u);
                var flattenedGallery = new[]
                {
                    secondGalleryMesh.Component,
                    firstGalleryMesh.Component
                };

                RestoreCommandResult result = environment.Service.RestoreTargetGroup(
                    0u,
                    flattenedGallery,
                    flattenedGallery.Length);

                Assert.That(result.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
                Assert.That(result.Scope, Is.EqualTo(RestoreCommandScope.TargetGroup));
                Assert.That(result.RequestedTargetId, Is.Zero);
                Assert.That(result.RequestedTargetCount, Is.EqualTo(2));
                Assert.That(result.AcceptedTargetCount, Is.EqualTo(2));
                Assert.That(environment.Flush(), Is.EqualTo(2));
                Assert.That(firstGalleryMesh.Component.HasLastRestoreEvent, Is.True);
                Assert.That(secondGalleryMesh.Component.HasLastRestoreEvent, Is.True);
                Assert.That(unrelatedRegistryTarget.Component.HasLastRestoreEvent, Is.False,
                    "TargetGroup(0) must not expand to every TargetService registry member.");
            }
        }

        [Test]
        public void InvalidGroupIsRejectedBeforeClockSequenceAndGeometryMutation()
        {
            using (var environment = new TestEnvironment(23003u))
            {
                TargetFixture first = environment.CreateTarget(23201u);
                TargetFixture second = environment.CreateTarget(23202u);
                TargetFixture removed = environment.CreateTarget(23203u);
                Assert.That(environment.Service.UnregisterTarget(removed.Component), Is.True);

                AssertInvalidWithoutClockIssue(
                    environment,
                    23201u,
                    null,
                    1);
                AssertInvalidWithoutClockIssue(
                    environment,
                    23201u,
                    new[] { first.Component },
                    0);
                AssertInvalidWithoutClockIssue(
                    environment,
                    23201u,
                    new[] { first.Component },
                    2);
                AssertInvalidWithoutClockIssue(
                    environment,
                    23202u,
                    new[] { first.Component },
                    1);
                AssertInvalidWithoutClockIssue(
                    environment,
                    23201u,
                    new[] { first.Component, first.Component },
                    2);
                AssertInvalidWithoutClockIssue(
                    environment,
                    23201u,
                    new[] { first.Component, removed.Component },
                    2);

                RestoreOptions invalidOptions = RestoreOptions.SmoothForDuration(double.NaN);
                ulong sequenceBefore = environment.Clock.LastIssuedSequenceId;
                RestoreCommandResult invalid = environment.Service.RestoreTargetGroup(
                    first.Component.StableTargetId,
                    new[] { first.Component, second.Component },
                    2,
                    in invalidOptions);
                Assert.That(invalid.Status, Is.EqualTo(RestoreCommandStatus.InvalidOptions));
                Assert.That(invalid.ValidationErrors,
                    Is.EqualTo(RestoreValidationError.InvalidDuration));
                Assert.That(environment.Clock.LastIssuedSequenceId, Is.EqualTo(sequenceBefore));
                Assert.That(first.Component.HasLastRestoreEvent, Is.False);
                Assert.That(second.Component.HasLastRestoreEvent, Is.False);
                Assert.That((int)RestoreCommandStatus.InvalidTargetGroup, Is.EqualTo(9));
            }
        }

        private static void AssertInvalidWithoutClockIssue(
            TestEnvironment environment,
            uint logicalTargetId,
            DeformableMesh[] groupTargets,
            int groupTargetCount)
        {
            ulong sequenceBefore = environment.Clock.LastIssuedSequenceId;
            RestoreCommandResult result = environment.Service.RestoreTargetGroup(
                logicalTargetId,
                groupTargets,
                groupTargetCount);
            Assert.That(result.Status, Is.EqualTo(RestoreCommandStatus.InvalidTargetGroup));
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.CommandTimestamp.IsClockIssued, Is.False);
            Assert.That(environment.Clock.LastIssuedSequenceId, Is.EqualTo(sequenceBefore));
        }

        private static Mesh CreateQuadMesh(uint targetId)
        {
            var mesh = new Mesh { name = "Stage23_GroupRestore_" + targetId };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.tangents = new[]
            {
                new Vector4(1f, 0f, 0f, 1f),
                new Vector4(1f, 0f, 0f, 1f),
                new Vector4(1f, 0f, 0f, 1f),
                new Vector4(1f, 0f, 0f, 1f)
            };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static DeformationMeshBakeData CreateBakeData(Mesh mesh, uint targetId)
        {
            int vertexCount = mesh.vertexCount;
            var vertexToGroup = new int[vertexCount];
            var groupOffsets = new int[vertexCount + 1];
            var groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                groupOffsets[index] = index;
                groupVertices[index] = index;
            }

            groupOffsets[vertexCount] = vertexCount;
            var bakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bakeData.SetBakedData(
                mesh,
                "Stage23:group:" + targetId,
                0.0001f,
                ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                vertexToGroup,
                groupOffsets,
                groupVertices);
            return bakeData;
        }

        private sealed class TestEnvironment : IDisposable
        {
            private readonly List<TargetFixture> fixtures = new List<TargetFixture>();
            private readonly GameObject batcherRoot;
            private int frameToken = 230000;

            internal TestEnvironment(uint seed)
            {
                Clock = new SimulationClock(FixedTickSeconds, seed);
                batcherRoot = new GameObject("Stage23 Group Restore Batcher");
                Batcher = batcherRoot.AddComponent<MeshUpdateBatcher>();
                Assert.That(Batcher.InitializeOwned(Clock), Is.True);
                Service = new TargetService(Clock);
            }

            internal SimulationClock Clock { get; }
            internal MeshUpdateBatcher Batcher { get; }
            internal TargetService Service { get; }

            internal TargetFixture CreateTarget(uint targetId)
            {
                TargetFixture fixture = TargetFixture.Create(this, targetId);
                fixtures.Add(fixture);
                return fixture;
            }

            internal int Flush()
            {
                return Batcher.FlushPendingForTests(++frameToken);
            }

            public void Dispose()
            {
                for (int index = fixtures.Count - 1; index >= 0; index--)
                {
                    fixtures[index].Dispose();
                }

                fixtures.Clear();
                Service.Dispose();
                Object.DestroyImmediate(batcherRoot);
                Clock.Dispose();
            }
        }

        private sealed class TargetFixture : IDisposable
        {
            private TargetFixture(
                GameObject root,
                Mesh source,
                DeformationMeshBakeData bakeData,
                MaterialImpactEffectProfile effectProfile,
                DeformationProfile profile,
                DeformableMesh component)
            {
                Root = root;
                Source = source;
                BakeData = bakeData;
                EffectProfile = effectProfile;
                Profile = profile;
                Component = component;
            }

            internal GameObject Root { get; }
            internal Mesh Source { get; }
            internal DeformationMeshBakeData BakeData { get; }
            internal MaterialImpactEffectProfile EffectProfile { get; }
            internal DeformationProfile Profile { get; }
            internal DeformableMesh Component { get; }

            internal static TargetFixture Create(TestEnvironment environment, uint targetId)
            {
                Mesh source = CreateQuadMesh(targetId);
                DeformationMeshBakeData bakeData = CreateBakeData(source, targetId);
                var effectProfile = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effectProfile.ConfigureForEditor(unchecked((int)targetId), Color.cyan);
                var profile = ScriptableObject.CreateInstance<DeformationProfile>();
                profile.ConfigureForEditor(
                    1f,
                    1f,
                    1f,
                    0.2f,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    1f,
                    DeformationRecoveryMode.None,
                    0f,
                    0f,
                    TangentQualityMode.FullReference,
                    ColliderUpdatePolicy.StaticProxy,
                    effectProfile);
                var root = new GameObject("Stage23 Group Target " + targetId);
                root.AddComponent<MeshFilter>().sharedMesh = source;
                root.AddComponent<MeshRenderer>();
                DeformableMesh component = root.AddComponent<DeformableMesh>();
                component.ConfigureForEditor(profile, bakeData, targetId);
                Assert.That(component.TryInitialize(out var failure), Is.True, failure.ToString());
                component.BindServicesForTests(
                    environment.Clock,
                    environment.Batcher,
                    environment.Service);
                Assert.That(environment.Service.TrySetCurrentTarget(targetId), Is.True);
                return new TargetFixture(
                    root,
                    source,
                    bakeData,
                    effectProfile,
                    profile,
                    component);
            }

            public void Dispose()
            {
                Component.DisposeRuntimeMesh();
                Object.DestroyImmediate(Root);
                Object.DestroyImmediate(BakeData);
                Object.DestroyImmediate(Profile);
                Object.DestroyImmediate(EffectProfile);
                Object.DestroyImmediate(Source);
            }
        }
    }
}
