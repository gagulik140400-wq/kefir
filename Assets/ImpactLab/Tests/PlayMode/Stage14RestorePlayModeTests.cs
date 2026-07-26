using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage14RestorePlayModeTests
    {
#if UNITY_EDITOR
        private const float TimeoutSeconds = 4f;
        private PlayRig activeRig;
        private RestoreLogCapture logCapture;

        [SetUp]
        public void SetUp()
        {
            logCapture = new RestoreLogCapture();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (activeRig != null)
            {
                activeRig.DestroySceneObjects();
                yield return null;
                activeRig.DestroyAssets();
                yield return null;
            }

            string failures = logCapture != null ? logCapture.FormatMessages() : string.Empty;
            logCapture?.Dispose();
            logCapture = null;
            activeRig = null;
            Assert.That(
                failures,
                Is.Empty,
                "Restore integration emitted Console/PhysX/collider failures:\n" + failures);
        }

        [UnityTest]
        public IEnumerator PublicImmediateRestoreCommitsExactRenderStateAndOneForcedColliderSync()
        {
            activeRig = PlayRig.Create(
                141401u,
                ColliderUpdatePolicy.ThrottledMeshCollider,
                0.05f);
            yield return null;
            AssertInitialized(activeRig);

            long uploadBefore = activeRig.Deformable.CompletedUploadCount;
            QueueImpact(activeRig, Vector3.zero, 0.045f, 1414011u);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount > uploadBefore &&
                      activeRig.Deformable.ColliderRecookCount >= 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "Initial deformation did not reach the throttled collider.");
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.False);
            long recooksBeforeRestore = activeRig.Deformable.ColliderRecookCount;
            long restoresBefore = activeRig.Deformable.CompletedRestoreCount;
            long uploadsBeforeRestore = activeRig.Deformable.CompletedUploadCount;

            RestoreCommandResult result = activeRig.Bootstrap.TargetService.RestoreTarget(
                activeRig.Deformable.StableTargetId);
            Assert.That(result.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
            Assert.That(result.CommandTimestamp.IsClockIssued, Is.True);
            AssertVector3ListsExactlyEqual(
                activeRig.Deformable.RuntimeData.OriginalVertices,
                activeRig.Deformable.RuntimeData.CurrentVertices);
            Assert.That(activeRig.Deformable.RuntimeData.IsResetPending, Is.True);

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedRestoreCount > restoresBefore &&
                      activeRig.Deformable.CompletedUploadCount > uploadsBeforeRestore &&
                      activeRig.Deformable.ColliderRecookCount > recooksBeforeRestore &&
                      !activeRig.Deformable.IsRestoreActive &&
                      !activeRig.Deformable.IsColliderDirty &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "Immediate restore never reached exact render/collider completion.");

            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(recooksBeforeRestore + 1L),
                "Immediate restore must force one post-upload collider sync, not wait for throttle or recook twice.");
            Assert.That(activeRig.Deformable.GeometryGeneration,
                Is.EqualTo(activeRig.Deformable.ColliderSyncedGeneration));
            Assert.That(activeRig.Deformable.CurrentDeformationStatistics.IsEmpty, Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.IsResetPending, Is.False);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.RuntimeColliderMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeMesh.vertices);
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalNormals,
                activeRig.Deformable.RuntimeMesh.normals);
            AssertVector4ListsExactlyEqual(
                activeRig.OriginalTangents,
                activeRig.Deformable.RuntimeMesh.tangents);
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeColliderMesh.vertices);
            Assert.That(activeRig.Deformable.LastRestoreEvent.Outcome,
                Is.EqualTo(RestoreOutcome.Completed));
            Assert.That(activeRig.Deformable.LastRestoreEvent.Patch.After.ColliderDirty, Is.False);
            Assert.That(
                activeRig.Deformable.LastRestoreEvent.Patch.After.ColliderSyncedGeneration,
                Is.EqualTo(activeRig.Deformable.LastRestoreEvent.Patch.After.GeometryGeneration));
        }

        [UnityTest]
        public IEnumerator SmoothRestoreKeepsOnEndColliderCoalescedAndForcesOneExactFinalSync()
        {
            activeRig = PlayRig.Create(
                141402u,
                ColliderUpdatePolicy.OnDeformationEnd,
                0.10f);
            yield return null;
            AssertInitialized(activeRig);

            QueueImpact(activeRig, Vector3.zero, 0.05f, 1414021u);
            Assert.That(activeRig.Deformable.NotifyDeformationEnd(), Is.True);
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "Initial OnDeformationEnd batch did not synchronize.");
            long recooksBeforeRestore = activeRig.Deformable.ColliderRecookCount;
            long completedBefore = activeRig.Deformable.CompletedRestoreCount;
            RestoreOptions options = RestoreOptions.SmoothForDuration(0.50d);
            RestoreCommandResult command = activeRig.Bootstrap.TargetService.RestoreTarget(
                activeRig.Deformable.StableTargetId,
                in options);
            Assert.That(command.Accepted, Is.True);

            yield return WaitForCondition(
                () => activeRig.Deformable.RestoreNormalizedProgress > 0.05f &&
                      activeRig.Deformable.RestoreNormalizedProgress < 0.95f,
                "Smooth restore did not expose an intermediate clock-driven state.");
            Assert.That(activeRig.Deformable.IsSmoothRestoreAnimating, Is.True);
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(recooksBeforeRestore),
                "OnDeformationEnd recooked during the smooth animation instead of at its exact end.");
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.ConservativeBounds));

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedRestoreCount > completedBefore &&
                      !activeRig.Deformable.IsRestoreActive &&
                      !activeRig.Deformable.RuntimeData.IsDirty &&
                      !activeRig.Deformable.IsColliderDirty,
                "Smooth restore did not reach synchronized terminal state.");

            Assert.That(activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(recooksBeforeRestore + 1L));
            Assert.That(activeRig.Deformable.RestoreNormalizedProgress, Is.EqualTo(1f));
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.True);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.RuntimeColliderMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeData.CurrentVertices);
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalNormals,
                activeRig.Deformable.RuntimeMesh.normals);
            AssertVector4ListsExactlyEqual(
                activeRig.OriginalTangents,
                activeRig.Deformable.RuntimeMesh.tangents);
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeColliderMesh.vertices);
            Assert.That(activeRig.Deformable.LastRestoreEvent.Options, Is.EqualTo(options));
            Assert.That(activeRig.Deformable.LastRestoreEvent.Outcome,
                Is.EqualTo(RestoreOutcome.Completed));
        }

        [UnityTest]
        public IEnumerator ImpactDuringSmoothRestoreCancelsThenSolverAndPublicRestoreRemainOperational()
        {
            activeRig = PlayRig.Create(
                141403u,
                ColliderUpdatePolicy.StaticProxy,
                0.15f);
            yield return null;
            AssertInitialized(activeRig);

            QueueImpact(activeRig, Vector3.zero, 0.045f, 1414031u);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount >= 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "Initial static-proxy deformation was not uploaded.");
            RestoreOptions options = RestoreOptions.SmoothForDuration(0.30d);
            Assert.That(
                activeRig.Bootstrap.TargetService.RestoreTarget(
                    activeRig.Deformable.StableTargetId,
                    in options).Accepted,
                Is.True);
            yield return WaitForCondition(
                () => activeRig.Deformable.RestoreNormalizedProgress > 0.1f &&
                      activeRig.Deformable.RestoreNormalizedProgress < 0.9f,
                "Smooth restore never reached a cancellable intermediate state.");
            Vector3[] partial = CopyVertices(activeRig.Deformable.RuntimeData.CurrentVertices);
            int remote = 0;
            long uploadsBeforeImpact = activeRig.Deformable.CompletedUploadCount;
            long processedBeforeImpact =
                activeRig.Deformable.CurrentDeformationStatistics.ProcessedRequestCount;
            bool callbackSawAcceptedQueue = false;
            activeRig.Bootstrap.TargetService.RestoreEventRecorded += restoreEvent =>
            {
                if (restoreEvent.Outcome == RestoreOutcome.CancelledByImpact)
                {
                    callbackSawAcceptedQueue =
                        activeRig.Deformable.PendingRequestCount == 1 &&
                        activeRig.Deformable.LastQueueResult.Status == DeformationResultStatus.Queued &&
                        !activeRig.Deformable.IsRestoreActive;
                }
            };

            QueueImpact(activeRig, Vector3.zero, 0.025f, 1414032u, 0.25f);
            Assert.That(activeRig.Deformable.IsRestoreActive, Is.False);
            Assert.That(activeRig.Deformable.LastRestoreEvent.Outcome,
                Is.EqualTo(RestoreOutcome.CancelledByImpact));
            Assert.That(callbackSawAcceptedQueue, Is.True);
            AssertVector3ListsExactlyEqual(partial, activeRig.Deformable.RuntimeData.CurrentVertices);

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount > uploadsBeforeImpact &&
                      activeRig.Deformable.CurrentDeformationStatistics.ProcessedRequestCount >
                      processedBeforeImpact &&
                      activeRig.Deformable.LastBatchResult.Status == DeformationResultStatus.Applied &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "Impact accepted during restore did not produce a valid subsequent solve/upload.");
            Assert.That(
                HasAnyVertexDifference(
                    partial,
                    activeRig.Deformable.RuntimeData.CurrentVertices),
                Is.True,
                "Applied impact left the complete factual partial geometry unchanged.");
            Assert.That(activeRig.Deformable.RuntimeData.CurrentVertices[remote],
                Is.EqualTo(partial[remote]));
            AssertFiniteNormals(activeRig.Deformable.RuntimeData.CurrentNormals);
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);

            long completedBefore = activeRig.Deformable.CompletedRestoreCount;
            Assert.That(
                activeRig.Bootstrap.TargetService.RestoreTarget(
                    activeRig.Deformable.StableTargetId).Accepted,
                Is.True);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedRestoreCount > completedBefore &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                "A second public restore failed after impact cancellation.");
            AssertVector3ListsExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeData.CurrentVertices);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);
        }

        private static void AssertInitialized(PlayRig rig)
        {
            Assert.That(rig.Bootstrap, Is.Not.Null);
            Assert.That(rig.Bootstrap.IsPrimaryInstance, Is.True);
            Assert.That(rig.Bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(rig.Bootstrap.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(rig.Bootstrap.TargetService, Is.Not.Null);
            Assert.That(rig.Deformable.IsInitialized, Is.True,
                rig.Deformable.InitializationFailure.ToString());
            Assert.That(rig.Deformable.SourceMesh, Is.SameAs(rig.SourceMesh));
            Assert.That(rig.Deformable.RuntimeMesh, Is.Not.SameAs(rig.SourceMesh));
            Assert.That(rig.Filter.sharedMesh, Is.SameAs(rig.Deformable.RuntimeMesh));
            Assert.That(rig.Bootstrap.TargetService.RestoreTarget(999998u).Status,
                Is.EqualTo(RestoreCommandStatus.TargetNotFound));
            if (rig.Policy == ColliderUpdatePolicy.StaticProxy)
            {
                Assert.That(rig.Deformable.RuntimeMeshCollider, Is.Null);
                Assert.That(rig.StaticProxy, Is.Not.Null);
            }
            else
            {
                Assert.That(rig.DynamicCollider, Is.Not.Null);
                Assert.That(rig.DynamicCollider.attachedRigidbody, Is.Null);
                Assert.That(rig.Deformable.RuntimeMeshCollider, Is.SameAs(rig.DynamicCollider));
                Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.Null);
                Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.SameAs(rig.SourceMesh));
                Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.SameAs(rig.Deformable.RuntimeMesh));
            }
        }

        private static void QueueImpact(
            PlayRig rig,
            Vector3 localPoint,
            float depthMeters,
            uint sourceId,
            float radiusMeters = 0.45f)
        {
            SimulationTimestamp timestamp = rig.Bootstrap.SimulationClock.CreateEventTimestamp();
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    rig.TargetObject.transform.TransformPoint(localPoint),
                    rig.TargetObject.transform.TransformDirection(Vector3.forward),
                    radiusMeters,
                    depthMeters,
                    rig.Profile.MaximumCumulativeDisplacementMeters,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    timestamp,
                    timestamp.DeterministicSeed,
                    sourceId,
                    ImpactKind.Pellet,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            Assert.That(
                rig.Deformable.TryQueueRequest(request, out DeformationResult result),
                Is.True,
                result.Status.ToString());
        }

        private static IEnumerator WaitForCondition(Func<bool> condition, string failureMessage)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(condition(), Is.True, failureMessage);
        }

        private static Vector3[] CopyVertices(IReadOnlyList<Vector3> source)
        {
            var copy = new Vector3[source.Count];
            for (int index = 0; index < copy.Length; index++)
                copy[index] = source[index];
            return copy;
        }

        private static bool HasAnyVertexDifference(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            if (expected.Count != actual.Count)
                return true;
            for (int index = 0; index < expected.Count; index++)
            {
                if (expected[index] != actual[index])
                    return true;
            }

            return false;
        }

        private static void AssertVector3ListsExactlyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
                Assert.That(actual[index], Is.EqualTo(expected[index]), "vertex/vector " + index);
        }

        private static void AssertVector4ListsExactlyEqual(
            IReadOnlyList<Vector4> expected,
            IReadOnlyList<Vector4> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
                Assert.That(actual[index], Is.EqualTo(expected[index]), "tangent " + index);
        }

        private static void AssertFiniteNormals(IReadOnlyList<Vector3> normals)
        {
            for (int index = 0; index < normals.Count; index++)
            {
                Vector3 normal = normals[index];
                Assert.That(float.IsNaN(normal.x) || float.IsInfinity(normal.x), Is.False);
                Assert.That(float.IsNaN(normal.y) || float.IsInfinity(normal.y), Is.False);
                Assert.That(float.IsNaN(normal.z) || float.IsInfinity(normal.z), Is.False);
                Assert.That(normal.sqrMagnitude, Is.EqualTo(1f).Within(0.0001f));
            }
        }

        private static Mesh CreateGridMesh(int side = 5, float spacing = 0.25f)
        {
            var mesh = new Mesh { name = "Stage14_PlayModeRestoreGrid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uv = new Vector2[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = y * side + x;
                    vertices[index] = new Vector3((x * spacing) - half, (y * spacing) - half, 0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                    uv[index] = new Vector2(x / (float)(side - 1), y / (float)(side - 1));
                }
            }

            var triangles = new int[(side - 1) * (side - 1) * 6];
            int output = 0;
            for (int y = 0; y < side - 1; y++)
            {
                for (int x = 0; x < side - 1; x++)
                {
                    int a = y * side + x;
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

        private static void CreateOneVertexGroups(
            int vertexCount,
            out int[] vertexToGroup,
            out int[] groupOffsets,
            out int[] groupVertices)
        {
            vertexToGroup = new int[vertexCount];
            groupOffsets = new int[vertexCount + 1];
            groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                groupOffsets[index] = index;
                groupVertices[index] = index;
            }

            groupOffsets[vertexCount] = vertexCount;
        }

        private static string ComputeGeometryFingerprint(Mesh mesh)
        {
            byte[] serializedGeometry;
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
                {
                    writer.Write("ImpactLab.Geometry.v1");
                    Vector3[] vertices = mesh.vertices;
                    writer.Write(vertices.Length);
                    for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
                    {
                        writer.Write(vertices[vertexIndex].x);
                        writer.Write(vertices[vertexIndex].y);
                        writer.Write(vertices[vertexIndex].z);
                    }

                    writer.Write(mesh.subMeshCount);
                    for (int submeshIndex = 0; submeshIndex < mesh.subMeshCount; submeshIndex++)
                    {
                        writer.Write((int)mesh.GetTopology(submeshIndex));
                        int[] indices = mesh.GetIndices(submeshIndex, true);
                        writer.Write(indices.Length);
                        for (int index = 0; index < indices.Length; index++)
                            writer.Write(indices[index]);
                    }

                    writer.Flush();
                    serializedGeometry = memory.ToArray();
                }
            }

            byte[] digest;
            using (SHA256 sha256 = SHA256.Create())
                digest = sha256.ComputeHash(serializedGeometry);
            var builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
                builder.Append(digest[index].ToString("x2"));
            return builder.ToString();
        }

        private sealed class PlayRig
        {
            private PlayRig()
            {
            }

            internal GameObject BootstrapObject { get; private set; }
            internal bool OwnsBootstrap { get; private set; }
            internal ServiceBootstrap Bootstrap { get; private set; }
            internal GameObject TargetObject { get; private set; }
            internal Mesh SourceMesh { get; private set; }
            internal Vector3[] OriginalVertices { get; private set; }
            internal Vector3[] OriginalNormals { get; private set; }
            internal Vector4[] OriginalTangents { get; private set; }
            internal DeformationMeshBakeData BakeData { get; private set; }
            internal MaterialImpactEffectProfile EffectProfile { get; private set; }
            internal DeformationProfile Profile { get; private set; }
            internal MeshFilter Filter { get; private set; }
            internal MeshCollider DynamicCollider { get; private set; }
            internal BoxCollider StaticProxy { get; private set; }
            internal DeformableMesh Deformable { get; private set; }
            internal ColliderUpdatePolicy Policy { get; private set; }

            internal static PlayRig Create(
                uint targetId,
                ColliderUpdatePolicy policy,
                float syncIntervalSeconds)
            {
                var rig = new PlayRig { Policy = policy };
                rig.Bootstrap = ServiceBootstrap.Instance;
                if (rig.Bootstrap == null)
                {
                    rig.BootstrapObject = new GameObject("Stage14 PlayMode Bootstrap");
                    rig.Bootstrap = rig.BootstrapObject.AddComponent<ServiceBootstrap>();
                    rig.OwnsBootstrap = true;
                }

                rig.SourceMesh = CreateGridMesh();
                rig.OriginalVertices = rig.SourceMesh.vertices;
                rig.OriginalNormals = rig.SourceMesh.normals;
                rig.OriginalTangents = rig.SourceMesh.tangents;
                CreateOneVertexGroups(
                    rig.SourceMesh.vertexCount,
                    out int[] vertexToGroup,
                    out int[] groupOffsets,
                    out int[] groupVertices);
                rig.BakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                rig.BakeData.SetBakedData(
                    rig.SourceMesh,
                    "Stage14:playmode:" + targetId,
                    0.0001f,
                    ComputeGeometryFingerprint(rig.SourceMesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);
                rig.EffectProfile = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                rig.EffectProfile.ConfigureForEditor(unchecked((int)targetId), Color.cyan);
                rig.Profile = ScriptableObject.CreateInstance<DeformationProfile>();
                rig.Profile.ConfigureForEditor(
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
                    policy,
                    rig.EffectProfile,
                    syncIntervalSeconds);

                rig.TargetObject = new GameObject("Stage14 Play Target " + targetId);
                rig.TargetObject.SetActive(false);
                rig.Filter = rig.TargetObject.AddComponent<MeshFilter>();
                rig.Filter.sharedMesh = rig.SourceMesh;
                rig.TargetObject.AddComponent<MeshRenderer>();
                if (policy == ColliderUpdatePolicy.StaticProxy)
                {
                    rig.StaticProxy = rig.TargetObject.AddComponent<BoxCollider>();
                    rig.StaticProxy.center = rig.SourceMesh.bounds.center;
                    rig.StaticProxy.size = new Vector3(
                        rig.SourceMesh.bounds.size.x,
                        rig.SourceMesh.bounds.size.y,
                        0.1f);
                }
                else
                {
                    rig.DynamicCollider = rig.TargetObject.AddComponent<MeshCollider>();
                    rig.DynamicCollider.sharedMesh = rig.SourceMesh;
                }

                rig.Deformable = rig.TargetObject.AddComponent<DeformableMesh>();
                rig.Deformable.ConfigureForEditor(rig.Profile, rig.BakeData, targetId);
                rig.TargetObject.SetActive(true);
                return rig;
            }

            internal void DestroySceneObjects()
            {
                if (TargetObject != null)
                    Object.Destroy(TargetObject);
                if (OwnsBootstrap && BootstrapObject != null)
                    Object.Destroy(BootstrapObject);
            }

            internal void DestroyAssets()
            {
                if (BakeData != null)
                    Object.Destroy(BakeData);
                if (Profile != null)
                    Object.Destroy(Profile);
                if (EffectProfile != null)
                    Object.Destroy(EffectProfile);
                if (SourceMesh != null)
                    Object.Destroy(SourceMesh);
            }
        }

        private sealed class RestoreLogCapture : IDisposable
        {
            private readonly List<string> messages = new List<string>();

            internal RestoreLogCapture()
            {
                Application.logMessageReceived += HandleLog;
            }

            internal string FormatMessages()
            {
                if (messages.Count == 0)
                    return string.Empty;
                var builder = new StringBuilder();
                for (int index = 0; index < messages.Count; index++)
                {
                    if (index > 0)
                        builder.AppendLine();
                    builder.Append(messages[index]);
                }

                return builder.ToString();
            }

            public void Dispose()
            {
                Application.logMessageReceived -= HandleLog;
            }

            private void HandleLog(string condition, string stackTrace, LogType type)
            {
                bool hardFailure = type == LogType.Error ||
                                   type == LogType.Assert ||
                                   type == LogType.Exception;
                bool relevantWarning = type == LogType.Warning &&
                                       (Contains(condition, "PhysX") ||
                                        Contains(condition, "MeshCollider") ||
                                        Contains(condition, "mesh collider") ||
                                        Contains(condition, "cooking") ||
                                        Contains(condition, "Rigidbody") ||
                                        Contains(condition, "kinematic"));
                if (hardFailure || relevantWarning)
                    messages.Add(type + ": " + condition);
            }

            private static bool Contains(string value, string fragment)
            {
                return !string.IsNullOrEmpty(value) &&
                       value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
#endif
    }
}
