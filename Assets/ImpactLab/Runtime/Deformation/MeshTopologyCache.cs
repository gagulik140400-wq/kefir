using System;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Immutable triangle topology and area-weighted normal data for one runtime mesh layout.
    /// All arrays are built once; deformation hot paths use the internal flat arrays directly.
    /// </summary>
    public sealed class MeshTopologyCache
    {
        private const float MinimumFaceVectorSquared = 1e-24f;

        private readonly int[] triangleVertexIndices;
        private readonly Vector3[] initialFaceVectors;
        private readonly float[] originalTriangleDoubleAreas;
        private readonly int[] vertexIncidentTriangleOffsets;
        private readonly int[] vertexIncidentTriangles;
        private readonly Vector3[] initialVertexFaceSums;
        private readonly int degenerateTriangleCount;

        public MeshTopologyCache(Vector3[] vertices, int[][] submeshTriangles)
        {
            if (vertices == null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }

            if (submeshTriangles == null)
            {
                throw new ArgumentNullException(nameof(submeshTriangles));
            }

            VertexCount = vertices.Length;

            int totalIndexCount = 0;
            checked
            {
                for (int submeshIndex = 0; submeshIndex < submeshTriangles.Length; submeshIndex++)
                {
                    int[] indices = submeshTriangles[submeshIndex];
                    if (indices == null)
                    {
                        throw new ArgumentException(
                            $"Submesh {submeshIndex} has no triangle index array.",
                            nameof(submeshTriangles));
                    }

                    if ((indices.Length % 3) != 0)
                    {
                        throw new ArgumentException(
                            $"Submesh {submeshIndex} index count must be divisible by three.",
                            nameof(submeshTriangles));
                    }

                    totalIndexCount += indices.Length;
                }
            }

            triangleVertexIndices = new int[totalIndexCount];
            int writeIndex = 0;
            for (int submeshIndex = 0; submeshIndex < submeshTriangles.Length; submeshIndex++)
            {
                int[] indices = submeshTriangles[submeshIndex];
                for (int index = 0; index < indices.Length; index++)
                {
                    int vertexIndex = indices[index];
                    if ((uint)vertexIndex >= (uint)VertexCount)
                    {
                        throw new ArgumentException(
                            $"Submesh {submeshIndex} references vertex {vertexIndex}, " +
                            $"but the mesh contains {VertexCount} vertices.",
                            nameof(submeshTriangles));
                    }

                    triangleVertexIndices[writeIndex++] = vertexIndex;
                }
            }

            TriangleCount = triangleVertexIndices.Length / 3;
            initialFaceVectors = new Vector3[TriangleCount];
            originalTriangleDoubleAreas = new float[TriangleCount];
            initialVertexFaceSums = new Vector3[VertexCount];
            var adjacencyCounts = new int[VertexCount];

            int degenerateCount = 0;
            for (int triangleIndex = 0; triangleIndex < TriangleCount; triangleIndex++)
            {
                int offset = triangleIndex * 3;
                int vertexA = triangleVertexIndices[offset];
                int vertexB = triangleVertexIndices[offset + 1];
                int vertexC = triangleVertexIndices[offset + 2];

                if (!TryCalculateFaceVector(
                        vertices[vertexA],
                        vertices[vertexB],
                        vertices[vertexC],
                        out Vector3 faceVector))
                {
                    faceVector = Vector3.zero;
                    degenerateCount++;
                }

                initialFaceVectors[triangleIndex] = faceVector;
                originalTriangleDoubleAreas[triangleIndex] = SafeMagnitude(faceVector);

                AddFinite(initialVertexFaceSums, vertexA, faceVector);
                AddFinite(initialVertexFaceSums, vertexB, faceVector);
                AddFinite(initialVertexFaceSums, vertexC, faceVector);

                adjacencyCounts[vertexA]++;
                adjacencyCounts[vertexB]++;
                adjacencyCounts[vertexC]++;
            }

            degenerateTriangleCount = degenerateCount;
            vertexIncidentTriangleOffsets = new int[VertexCount + 1];
            for (int vertexIndex = 0; vertexIndex < VertexCount; vertexIndex++)
            {
                vertexIncidentTriangleOffsets[vertexIndex + 1] =
                    vertexIncidentTriangleOffsets[vertexIndex] + adjacencyCounts[vertexIndex];
            }

            vertexIncidentTriangles = new int[triangleVertexIndices.Length];
            int[] adjacencyCursors = (int[])vertexIncidentTriangleOffsets.Clone();
            for (int triangleIndex = 0; triangleIndex < TriangleCount; triangleIndex++)
            {
                int offset = triangleIndex * 3;
                for (int corner = 0; corner < 3; corner++)
                {
                    int vertexIndex = triangleVertexIndices[offset + corner];
                    vertexIncidentTriangles[adjacencyCursors[vertexIndex]++] = triangleIndex;
                }
            }
        }

        public int VertexCount { get; }
        public int TriangleCount { get; }
        public int IndexCount => triangleVertexIndices.Length;
        public int DegenerateTriangleCount => degenerateTriangleCount;

        internal int[] TriangleVertexIndicesUnsafe => triangleVertexIndices;
        internal Vector3[] InitialFaceVectorsUnsafe => initialFaceVectors;
        internal float[] OriginalTriangleDoubleAreasUnsafe => originalTriangleDoubleAreas;
        internal int[] VertexIncidentTriangleOffsetsUnsafe => vertexIncidentTriangleOffsets;
        internal int[] VertexIncidentTrianglesUnsafe => vertexIncidentTriangles;
        internal Vector3[] InitialVertexFaceSumsUnsafe => initialVertexFaceSums;

        public void GetTriangleVertices(
            int triangleIndex,
            out int vertexA,
            out int vertexB,
            out int vertexC)
        {
            ValidateTriangleIndex(triangleIndex);
            int offset = triangleIndex * 3;
            vertexA = triangleVertexIndices[offset];
            vertexB = triangleVertexIndices[offset + 1];
            vertexC = triangleVertexIndices[offset + 2];
        }

        public Vector3 GetInitialFaceVector(int triangleIndex)
        {
            ValidateTriangleIndex(triangleIndex);
            return initialFaceVectors[triangleIndex];
        }

        public float GetOriginalTriangleDoubleArea(int triangleIndex)
        {
            ValidateTriangleIndex(triangleIndex);
            return originalTriangleDoubleAreas[triangleIndex];
        }

        public int GetIncidentTriangleCount(int vertexIndex)
        {
            ValidateVertexIndex(vertexIndex);
            return vertexIncidentTriangleOffsets[vertexIndex + 1] -
                   vertexIncidentTriangleOffsets[vertexIndex];
        }

        public int GetIncidentTriangle(int vertexIndex, int incidentIndex)
        {
            ValidateVertexIndex(vertexIndex);
            int start = vertexIncidentTriangleOffsets[vertexIndex];
            int count = vertexIncidentTriangleOffsets[vertexIndex + 1] - start;
            if ((uint)incidentIndex >= (uint)count)
            {
                throw new ArgumentOutOfRangeException(nameof(incidentIndex));
            }

            return vertexIncidentTriangles[start + incidentIndex];
        }

        public Vector3 GetInitialVertexFaceSum(int vertexIndex)
        {
            ValidateVertexIndex(vertexIndex);
            return initialVertexFaceSums[vertexIndex];
        }

        public void CopyInitialFaceVectorsTo(Vector3[] destination)
        {
            ValidateDestination(destination, TriangleCount, nameof(destination));
            Array.Copy(initialFaceVectors, destination, TriangleCount);
        }

        public void CopyInitialVertexFaceSumsTo(Vector3[] destination)
        {
            ValidateDestination(destination, VertexCount, nameof(destination));
            Array.Copy(initialVertexFaceSums, destination, VertexCount);
        }

        /// <summary>
        /// Returns the unnormalized cross product. Its magnitude is twice the triangle area,
        /// so accumulating these vectors produces area-weighted vertex normals.
        /// </summary>
        public static bool TryCalculateFaceVector(
            Vector3 vertexA,
            Vector3 vertexB,
            Vector3 vertexC,
            out Vector3 faceVector)
        {
            faceVector = Vector3.Cross(vertexB - vertexA, vertexC - vertexA);
            float squaredMagnitude = faceVector.sqrMagnitude;
            if (!IsFinite(faceVector) ||
                !IsFinite(squaredMagnitude) ||
                squaredMagnitude <= MinimumFaceVectorSquared)
            {
                faceVector = Vector3.zero;
                return false;
            }

            return true;
        }

        internal static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        internal static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SafeMagnitude(Vector3 vector)
        {
            float squaredMagnitude = vector.sqrMagnitude;
            return IsFinite(squaredMagnitude) && squaredMagnitude > 0f
                ? Mathf.Sqrt(squaredMagnitude)
                : 0f;
        }

        private static void AddFinite(Vector3[] sums, int vertexIndex, Vector3 contribution)
        {
            Vector3 sum = sums[vertexIndex] + contribution;
            sums[vertexIndex] = IsFinite(sum) ? sum : Vector3.zero;
        }

        private static void ValidateDestination(Array destination, int expectedLength, string parameterName)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            if (destination.Length != expectedLength)
            {
                throw new ArgumentException(
                    $"Destination length must be {expectedLength}, but was {destination.Length}.",
                    parameterName);
            }
        }

        private void ValidateTriangleIndex(int triangleIndex)
        {
            if ((uint)triangleIndex >= (uint)TriangleCount)
            {
                throw new ArgumentOutOfRangeException(nameof(triangleIndex));
            }
        }

        private void ValidateVertexIndex(int vertexIndex)
        {
            if ((uint)vertexIndex >= (uint)VertexCount)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexIndex));
            }
        }
    }
}
