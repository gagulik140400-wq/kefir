using System;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage11TangentPolicyTests
    {
        private const double FixedTickSeconds = 0.02d;

        [Test]
        public void OffUploadsPositionsAndNormalsOnceWithoutRebuildingTangents()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.Off))
            {
                fixture.QueueImpacts(1);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.Zero);

                Assert.That(fixture.Batcher.FlushPendingForTests(1101), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 0L);
                Assert.That(fixture.Batcher.CompletedTangentRebuildCount, Is.Zero);
                Assert.That(fixture.Component.RuntimeData.HasTangentRebuildRequested, Is.False);
            }
        }

        [Test]
        public void FullReferenceCoalescesThreeSameTickImpactsIntoOneAllChannelCommit()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.FullReference))
            {
                fixture.QueueImpacts(3);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Component.LastBatchResult.RequestCount, Is.EqualTo(3));
                Assert.That(fixture.Component.PlannedUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PendingTargetCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));

                Assert.That(fixture.Batcher.FlushPendingForTests(1102), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 1L);
                Assert.That(fixture.Batcher.CompletedTangentRebuildCount, Is.EqualTo(1));
                Assert.That(fixture.Component.CompletedUploadCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void OnImpactEndDefersOneTangentOnlyCommitUntilExplicitBoundary()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.OnImpactEnd))
            {
                fixture.QueueImpacts(3);
                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));

                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.Zero);
                Assert.That(fixture.Batcher.FlushPendingForTests(1103), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 0L);
                Assert.That(fixture.Batcher.CompletedTangentRebuildCount, Is.Zero);

                Assert.That(fixture.Component.NotifyImpactEnd(), Is.True);
                Assert.That(fixture.Batcher.PendingTargetCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));

                Assert.That(fixture.Batcher.FlushPendingForTests(1104), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 1L);
                Assert.That(fixture.Batcher.CompletedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.CompletedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.CompletedTangentRebuildCount, Is.EqualTo(1));
                Assert.That(fixture.Component.CompletedUploadCount, Is.EqualTo(2));

                Assert.That(fixture.Component.NotifyImpactEnd(), Is.False);
                Assert.That(fixture.Batcher.PendingTargetCount, Is.Zero);
                Assert.That(fixture.Batcher.FlushPendingForTests(1105), Is.Zero);
            }
        }

        [Test]
        public void OnImpactEndBoundaryBeforeSimulationTickIsLatchedIntoGeometryCommit()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.OnImpactEnd))
            {
                fixture.QueueImpacts(3);
                Assert.That(fixture.Component.NotifyImpactEnd(), Is.True);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));

                Assert.That(fixture.Batcher.FlushPendingForTests(1110), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 1L);
                Assert.That(fixture.Component.CompletedUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Component.NotifyImpactEnd(), Is.False);
            }
        }

        [Test]
        public void OnImpactEndZeroEffectBoundaryDoesNotLeakIntoNextBurst()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.OnImpactEnd))
            {
                SimulationTimestamp farTimestamp = fixture.Clock.CreateEventTimestamp();
                DeformationRequest farRequest = CreateRequest(
                    new Vector3(100f, 100f, 100f),
                    farTimestamp);
                Assert.That(fixture.Component.TryQueueRequest(farRequest, out _), Is.True);
                Assert.That(fixture.Component.NotifyImpactEnd(), Is.True);
                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Component.LastBatchResult.AffectedVertexCount, Is.Zero);
                Assert.That(fixture.Batcher.PendingTargetCount, Is.Zero);

                fixture.QueueImpacts(1);
                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.Zero);
                Assert.That(fixture.Batcher.FlushPendingForTests(1111), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 0L);
            }
        }

        [Test]
        public void OnImpactEndPreservesNewBoundaryWhileOlderTangentWorkUploads()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.OnImpactEnd))
            {
                fixture.QueueImpacts(1);
                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.FlushPendingForTests(1112), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 0L);

                // The first burst has dirty tangents, while the second burst is queued but has
                // not reached ImpactBatching. Closing the second burst must both schedule the old
                // tangent work and retain the second burst's sequence boundary.
                fixture.QueueImpacts(1);
                Assert.That(fixture.Component.NotifyImpactEnd(), Is.True);
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.FlushPendingForTests(1113), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 1L);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(2));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(2));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(2));
                Assert.That(fixture.Batcher.FlushPendingForTests(1114), Is.EqualTo(1));
                Assert.That(fixture.Component.RuntimeData.PositionUploadCount, Is.EqualTo(2));
                Assert.That(fixture.Component.RuntimeData.NormalUploadCount, Is.EqualTo(2));
                Assert.That(fixture.Component.RuntimeData.TangentRebuildCount, Is.EqualTo(2));
                Assert.That(fixture.Component.CompletedUploadCount, Is.EqualTo(3));
            }
        }

        [Test]
        public void DebouncedRebuildsOnceAfterThreeQuietTicksWithoutRepeatingGeometryUpload()
        {
            using (Fixture fixture = Fixture.Create(TangentQualityMode.Debounced))
            {
                Assert.That(fixture.Component.TangentDebounceTicks, Is.EqualTo(3));
                fixture.QueueImpacts(3);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.FlushPendingForTests(1106), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 0L);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PendingTargetCount, Is.Zero);
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.Zero);
                Assert.That(fixture.Component.RuntimeData.TangentRebuildCount, Is.Zero);

                Assert.That(fixture.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(fixture.Batcher.PendingTargetCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));

                Assert.That(fixture.Batcher.FlushPendingForTests(1107), Is.EqualTo(1));
                AssertGeometryCommitCounts(fixture, expectedTangents: 1L);
                Assert.That(fixture.Batcher.CompletedPositionUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.CompletedNormalUploadCount, Is.EqualTo(1));
                Assert.That(fixture.Batcher.CompletedTangentRebuildCount, Is.EqualTo(1));

                Assert.That(fixture.Clock.Advance(FixedTickSeconds * 3d), Is.EqualTo(3));
                Assert.That(fixture.Batcher.PendingTargetCount, Is.Zero);
                Assert.That(fixture.Batcher.PlannedTangentRebuildCount, Is.EqualTo(1));
                Assert.That(fixture.Component.RuntimeData.TangentRebuildCount, Is.EqualTo(1));
            }
        }

        private static void AssertGeometryCommitCounts(Fixture fixture, long expectedTangents)
        {
            Assert.That(fixture.Component.RuntimeData.PositionUploadCount, Is.EqualTo(1));
            Assert.That(fixture.Component.RuntimeData.NormalUploadCount, Is.EqualTo(1));
            Assert.That(fixture.Component.RuntimeData.TangentRebuildCount, Is.EqualTo(expectedTangents));
        }

        private static DeformationRequest CreateRequest(
            Vector3 worldPoint,
            in SimulationTimestamp timestamp)
        {
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    worldPoint,
                    Vector3.forward,
                    0.24f,
                    0.012f,
                    0.2f,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    timestamp,
                    timestamp.DeterministicSeed,
                    9111u,
                    ImpactKind.Debug,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            return request;
        }

        private static Mesh CreateReadableGridMesh(int side = 5, float spacing = 0.1f)
        {
            var mesh = new Mesh { name = "Stage11_TangentPolicyGrid" };
            int vertexCount = side * side;
            var vertices = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var tangents = new Vector4[vertexCount];
            var uv = new Vector2[vertexCount];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = (y * side) + x;
                    vertices[index] = new Vector3((x * spacing) - half, (y * spacing) - half, 0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                    uv[index] = new Vector2((float)x / (side - 1), (float)y / (side - 1));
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
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private sealed class Fixture : IDisposable
        {
            private Fixture(
                GameObject root,
                Mesh source,
                DeformationMeshBakeData bakeData,
                DeformationProfile profile,
                MaterialImpactEffectProfile effect,
                DeformableMesh component,
                GameObject batcherObject,
                MeshUpdateBatcher batcher,
                SimulationClock clock,
                int centerVertexIndex)
            {
                Root = root;
                Source = source;
                BakeData = bakeData;
                Profile = profile;
                Effect = effect;
                Component = component;
                BatcherObject = batcherObject;
                Batcher = batcher;
                Clock = clock;
                CenterVertexIndex = centerVertexIndex;
            }

            internal GameObject Root { get; }
            internal Mesh Source { get; }
            internal DeformationMeshBakeData BakeData { get; }
            internal DeformationProfile Profile { get; }
            internal MaterialImpactEffectProfile Effect { get; }
            internal DeformableMesh Component { get; }
            internal GameObject BatcherObject { get; }
            internal MeshUpdateBatcher Batcher { get; }
            internal SimulationClock Clock { get; }
            internal int CenterVertexIndex { get; }

            internal static Fixture Create(TangentQualityMode tangentQualityMode)
            {
                Mesh mesh = CreateReadableGridMesh();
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
                    "Stage11:tangent-policy-fixture",
                    0.0001f,
                    ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);

                var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effect.ConfigureForEditor(9110, Color.cyan);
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
                    tangentQualityMode,
                    ColliderUpdatePolicy.StaticProxy,
                    effect);

                var root = new GameObject("Stage11 Tangent Policy Fixture");
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>();
                DeformableMesh component = root.AddComponent<DeformableMesh>();
                component.ConfigureForEditor(profile, bakeData, 91101u + (uint)tangentQualityMode);
                Assert.That(component.TryInitialize(out DeformableMeshInitializationFailure failure),
                    Is.True,
                    failure.ToString());

                var clock = new SimulationClock(FixedTickSeconds, 0x11A11u);
                var batcherObject = new GameObject("Stage11 Tangent Policy Batcher");
                MeshUpdateBatcher batcher = batcherObject.AddComponent<MeshUpdateBatcher>();
                Assert.That(batcher.InitializeOwned(clock), Is.True);
                component.BindServicesForTests(clock, batcher);

                return new Fixture(
                    root,
                    mesh,
                    bakeData,
                    profile,
                    effect,
                    component,
                    batcherObject,
                    batcher,
                    clock,
                    vertexCount / 2);
            }

            internal void QueueImpacts(int count)
            {
                Vector3 center = Component.RuntimeData.GetOriginalVertex(CenterVertexIndex);
                for (int impactIndex = 0; impactIndex < count; impactIndex++)
                {
                    float xOffset = (impactIndex - ((count - 1) * 0.5f)) * 0.02f;
                    SimulationTimestamp timestamp = Clock.CreateEventTimestamp();
                    DeformationRequest request = CreateRequest(
                        Root.transform.TransformPoint(center + new Vector3(xOffset, 0f, 0f)),
                        timestamp);
                    Assert.That(Component.TryQueueRequest(request, out DeformationResult result),
                        Is.True,
                        result.Status.ToString());
                }
            }

            public void Dispose()
            {
                if (Root != null)
                    Object.DestroyImmediate(Root);
                if (BatcherObject != null)
                    Object.DestroyImmediate(BatcherObject);
                if (Clock != null && !Clock.IsDisposed)
                    Clock.Dispose();
                if (BakeData != null)
                    Object.DestroyImmediate(BakeData);
                if (Profile != null)
                    Object.DestroyImmediate(Profile);
                if (Effect != null)
                    Object.DestroyImmediate(Effect);
                if (Source != null)
                    Object.DestroyImmediate(Source);
            }
        }
    }
}
