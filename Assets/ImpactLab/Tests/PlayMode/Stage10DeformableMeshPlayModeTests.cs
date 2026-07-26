using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage10DeformableMeshPlayModeTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DirtyGeometryReschedulesAfterDisableUploadsInLateUpdateAndOwnedMeshDiesWithTarget()
        {
            GameObject bootstrapObject = null;
            GameObject targetObject = null;
            Mesh sourceMesh = null;
            DeformationMeshBakeData bakeData = null;
            MaterialImpactEffectProfile effectProfile = null;
            DeformationProfile deformationProfile = null;
            try
            {
                bootstrapObject = new GameObject("Stage10 PlayMode Bootstrap");
                ServiceBootstrap bootstrap = bootstrapObject.AddComponent<ServiceBootstrap>();
                Assert.That(bootstrap.SimulationClock, Is.Not.Null);
                Assert.That(bootstrap.MeshUpdateBatcher, Is.Not.Null);

                sourceMesh = CreateGridMesh();
                CreateOneVertexGroups(
                    sourceMesh.vertexCount,
                    out int[] vertexToGroup,
                    out int[] groupOffsets,
                    out int[] groupVertices);
                bakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                bakeData.SetBakedData(
                    sourceMesh,
                    "Stage10:playmode-lifecycle",
                    0.0001f,
                    ComputeGeometryFingerprint(sourceMesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);

                effectProfile = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effectProfile.ConfigureForEditor(9910, Color.cyan);
                deformationProfile = ScriptableObject.CreateInstance<DeformationProfile>();
                deformationProfile.ConfigureForEditor(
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
                    TangentQualityMode.Off,
                    ColliderUpdatePolicy.StaticProxy,
                    effectProfile);

                targetObject = new GameObject("Stage10 PlayMode Deformable");
                targetObject.SetActive(false);
                MeshFilter filter = targetObject.AddComponent<MeshFilter>();
                filter.sharedMesh = sourceMesh;
                targetObject.AddComponent<MeshRenderer>();
                DeformableMesh deformable = targetObject.AddComponent<DeformableMesh>();
                deformable.ConfigureForEditor(deformationProfile, bakeData, 99101u);
                targetObject.SetActive(true);
                yield return null;

                Assert.That(deformable.IsInitialized, Is.True, deformable.InitializationFailure.ToString());
                Assert.That(deformable.SourceMesh, Is.SameAs(sourceMesh));
                Mesh ownedRuntimeMesh = deformable.RuntimeMesh;
                Assert.That(ownedRuntimeMesh, Is.Not.Null);
                Assert.That(ownedRuntimeMesh, Is.Not.SameAs(sourceMesh));
                Assert.That(filter.sharedMesh, Is.SameAs(ownedRuntimeMesh));
                Assert.That(bootstrap.MeshUpdateBatcher.RegisteredTargetCount, Is.EqualTo(1));
                Vector3[] renderedBefore = ownedRuntimeMesh.vertices;

                // Force the CPU solve to happen while the render-frame uploader is suspended.
                // Re-enabling both services must rediscover the dirty geometry without a new hit.
                bootstrap.MeshUpdateBatcher.enabled = false;
                SimulationTimestamp timestamp = bootstrap.SimulationClock.CreateEventTimestamp();
                Assert.That(
                    ImpactData.TryCreateEnergy(
                        ImpactKind.Debug,
                        targetObject.transform.TransformPoint(Vector3.zero),
                        targetObject.transform.TransformDirection(Vector3.back),
                        targetObject.transform.TransformDirection(Vector3.forward),
                        targetObject.transform.TransformDirection(Vector3.forward * 10f),
                        10f,
                        0.5f,
                        timestamp,
                        9911u,
                        out ImpactData impact,
                        out ImpactValidationError impactErrors),
                    Is.True,
                    impactErrors.ToString());
                Assert.That(deformable.TryQueueImpact(impact, out _), Is.True);
                SimulationTimestamp secondTimestamp =
                    bootstrap.SimulationClock.CreateEventTimestamp();
                Assert.That(
                    ImpactData.TryCreateEnergy(
                        ImpactKind.Debug,
                        targetObject.transform.TransformPoint(new Vector3(0.1f, 0f, 0f)),
                        targetObject.transform.TransformDirection(Vector3.back),
                        targetObject.transform.TransformDirection(Vector3.forward),
                        targetObject.transform.TransformDirection(Vector3.forward * 10f),
                        10f,
                        0.5f,
                        secondTimestamp,
                        9912u,
                        out ImpactData secondImpact,
                        out ImpactValidationError secondImpactErrors),
                    Is.True,
                    secondImpactErrors.ToString());
                Assert.That(deformable.TryQueueImpact(secondImpact, out _), Is.True);

                float dirtyDeadline = Time.realtimeSinceStartup + 3f;
                while (!deformable.RuntimeData.IsDirty && Time.realtimeSinceStartup < dirtyDeadline)
                {
                    yield return null;
                }

                Assert.That(deformable.RuntimeData.IsDirty, Is.True);
                Assert.That(deformable.LastBatchResult.RequestCount, Is.EqualTo(2));
                Assert.That(deformable.CompletedUploadCount, Is.Zero);
                AssertVectorArraysExactlyEqual(renderedBefore, ownedRuntimeMesh.vertices);

                deformable.enabled = false;
                Assert.That(bootstrap.MeshUpdateBatcher.RegisteredTargetCount, Is.Zero);
                Assert.That(bootstrap.MeshUpdateBatcher.PendingTargetCount, Is.Zero);
                bootstrap.MeshUpdateBatcher.enabled = true;
                deformable.enabled = true;

                Assert.That(bootstrap.MeshUpdateBatcher.RegisteredTargetCount, Is.EqualTo(1));
                Assert.That(bootstrap.MeshUpdateBatcher.PendingTargetCount, Is.EqualTo(1));
                Assert.That(deformable.PlannedUploadCount, Is.EqualTo(1));
                // WaitForEndOfFrame is not pumped by Unity batchmode. A null yield advances one
                // complete player-loop frame, including the preceding frame's LateUpdate.
                yield return null;

                Assert.That(deformable.PlannedUploadCount, Is.EqualTo(1));
                Assert.That(deformable.CompletedUploadCount, Is.EqualTo(1));
                Assert.That(bootstrap.MeshUpdateBatcher.CompletedPositionUploadCount, Is.EqualTo(1));
                Assert.That(deformable.RuntimeData.IsDirty, Is.False);
                Assert.That(HasAnyDifference(renderedBefore, ownedRuntimeMesh.vertices), Is.True);
                AssertVectorArraysExactlyEqual(
                    deformable.RuntimeData.CurrentVertices,
                    ownedRuntimeMesh.vertices);
                yield return null;
                Assert.That(deformable.CompletedUploadCount, Is.EqualTo(1));
                Assert.That(bootstrap.MeshUpdateBatcher.CompletedPositionUploadCount, Is.EqualTo(1));

                Object.Destroy(targetObject);
                targetObject = null;
                yield return null;

                Assert.That(ownedRuntimeMesh == null, Is.True, "Owned runtime Mesh survived deferred OnDestroy.");
                Assert.That(sourceMesh, Is.Not.Null, "Destroying an instance destroyed its source Mesh.");
                Assert.That(bootstrap.MeshUpdateBatcher.RegisteredTargetCount, Is.Zero);
                Assert.That(bootstrap.MeshUpdateBatcher.PendingTargetCount, Is.Zero);
            }
            finally
            {
                if (targetObject != null)
                {
                    Object.Destroy(targetObject);
                }

                if (bootstrapObject != null)
                {
                    Object.Destroy(bootstrapObject);
                }

                if (bakeData != null)
                {
                    Object.Destroy(bakeData);
                }

                if (deformationProfile != null)
                {
                    Object.Destroy(deformationProfile);
                }

                if (effectProfile != null)
                {
                    Object.Destroy(effectProfile);
                }

                if (sourceMesh != null)
                {
                    Object.Destroy(sourceMesh);
                }
            }
        }

        private static Mesh CreateGridMesh()
        {
            const int side = 5;
            const float spacing = 0.25f;
            var mesh = new Mesh { name = "Stage10_PlayModeGrid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = (y * side) + x;
                    vertices[index] = new Vector3((x * spacing) - half, (y * spacing) - half, 0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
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
                        {
                            writer.Write(indices[index]);
                        }
                    }

                    writer.Flush();
                    serializedGeometry = memory.ToArray();
                }
            }

            byte[] digest;
            using (SHA256 sha256 = SHA256.Create())
            {
                digest = sha256.ComputeHash(serializedGeometry);
            }

            var builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
            {
                builder.Append(digest[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static bool HasAnyDifference(Vector3[] left, Vector3[] right)
        {
            if (left.Length != right.Length)
            {
                return true;
            }

            for (int index = 0; index < left.Length; index++)
            {
                if (left[index] != right[index])
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertVectorArraysExactlyEqual(
            System.Collections.Generic.IReadOnlyList<Vector3> expected,
            System.Collections.Generic.IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Vertex " + index);
            }
        }
#endif
    }
}
