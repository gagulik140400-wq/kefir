using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Runtime-owned copy of the editor-baked coincident-position groups. A group preserves
    /// separate vertex indices (and therefore UV seams and hard-edge normals), while providing
    /// one operation that applies the same absolute displacement to every member.
    /// </summary>
    internal sealed class SeamDisplacementMap
    {
        private readonly int[] vertexToGroup;
        private readonly int[] groupOffsets;
        private readonly int[] groupVertices;
        private readonly int[] representativeVertices;
        private readonly Vector3[] originalRepresentatives;
        private readonly Vector3[] originalCenters;
        private readonly float[] groupExtentsMeters;

        internal SeamDisplacementMap(
            DeformationMeshBakeData bakeData,
            Vector3[] originalVertices)
        {
            if (bakeData == null)
            {
                throw new ArgumentNullException(nameof(bakeData));
            }

            if (originalVertices == null)
            {
                throw new ArgumentNullException(nameof(originalVertices));
            }

            if (originalVertices.Length == 0)
            {
                throw new ArgumentException(
                    "A seam displacement map requires at least one vertex.",
                    nameof(originalVertices));
            }

            if (bakeData.VertexCount != originalVertices.Length || bakeData.GroupCount <= 0)
            {
                throw new InvalidOperationException(
                    "Baked displacement groups do not match the runtime vertex buffer.");
            }

            float epsilonMeters = bakeData.PositionEpsilonMeters;
            if (!IsFinite(epsilonMeters) || epsilonMeters <= 0f)
            {
                throw new InvalidOperationException(
                    "The baked displacement-group epsilon must be finite and positive.");
            }

            ValidateFiniteVertices(originalVertices);

            IReadOnlyList<int> bakedVertexToGroup = bakeData.VertexToGroup;
            IReadOnlyList<int> bakedGroupOffsets = bakeData.GroupOffsets;
            IReadOnlyList<int> bakedGroupVertices = bakeData.GroupVertices;
            int vertexCount = originalVertices.Length;
            int groupCount = bakeData.GroupCount;

            if (bakedVertexToGroup == null || bakedVertexToGroup.Count != vertexCount ||
                bakedGroupOffsets == null || bakedGroupOffsets.Count != groupCount + 1 ||
                bakedGroupVertices == null || bakedGroupVertices.Count != vertexCount)
            {
                throw new InvalidOperationException(
                    "Baked displacement-group arrays have incompatible lengths.");
            }

            vertexToGroup = new int[vertexCount];
            groupOffsets = new int[groupCount + 1];
            groupVertices = new int[vertexCount];
            representativeVertices = new int[groupCount];
            originalRepresentatives = new Vector3[groupCount];
            originalCenters = new Vector3[groupCount];
            groupExtentsMeters = new float[groupCount];

            for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
            {
                vertexToGroup[vertexIndex] = bakedVertexToGroup[vertexIndex];
                groupVertices[vertexIndex] = bakedGroupVertices[vertexIndex];
            }

            for (int offsetIndex = 0; offsetIndex < groupOffsets.Length; offsetIndex++)
            {
                groupOffsets[offsetIndex] = bakedGroupOffsets[offsetIndex];
            }

            ValidateCoverageAndBuildGeometry(originalVertices, epsilonMeters);
            PositionEpsilonMeters = epsilonMeters;
        }

        internal int VertexCount => vertexToGroup.Length;

        internal int GroupCount => groupOffsets.Length - 1;

        internal float PositionEpsilonMeters { get; }

        /// <summary>
        /// Greatest member-to-center distance over all groups. A spatial query against immutable
        /// original centers must include this extent in its conservative caller-supplied margin.
        /// </summary>
        internal float MaximumGroupExtentMeters { get; private set; }

        internal int GetGroupForVertex(int vertexIndex)
        {
            ValidateVertexIndex(vertexIndex);
            return vertexToGroup[vertexIndex];
        }

        internal void GetGroupRange(
            int groupIndex,
            out int startIndex,
            out int endIndexExclusive)
        {
            ValidateGroupIndex(groupIndex);
            startIndex = groupOffsets[groupIndex];
            endIndexExclusive = groupOffsets[groupIndex + 1];
        }

        internal int GetGroupVertexCount(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return groupOffsets[groupIndex + 1] - groupOffsets[groupIndex];
        }

        internal int GetGroupVertex(int groupIndex, int memberIndex)
        {
            ValidateGroupIndex(groupIndex);
            int start = groupOffsets[groupIndex];
            int count = groupOffsets[groupIndex + 1] - start;
            if (memberIndex < 0 || memberIndex >= count)
            {
                throw new ArgumentOutOfRangeException(nameof(memberIndex));
            }

            return groupVertices[start + memberIndex];
        }

        internal int GetRepresentativeVertex(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return representativeVertices[groupIndex];
        }

        internal Vector3 GetOriginalRepresentative(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return originalRepresentatives[groupIndex];
        }

        internal Vector3 GetOriginalCenter(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return originalCenters[groupIndex];
        }

        internal float GetGroupExtentMeters(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return groupExtentsMeters[groupIndex];
        }

        /// <summary>
        /// Writes original + one absolute displacement for every coincident member. Vertex indices
        /// remain distinct; this method deliberately has no normal or tangent behaviour.
        /// </summary>
        internal void ApplyAbsoluteDisplacement(
            int groupIndex,
            Vector3 absoluteDisplacement,
            Vector3[] originalVertices,
            Vector3[] destinationVertices)
        {
            ValidateGroupIndex(groupIndex);
            ValidateVertexBuffers(originalVertices, destinationVertices);
            if (!IsFiniteVector(absoluteDisplacement))
            {
                throw new ArgumentException(
                    "The absolute displacement must contain only finite components.",
                    nameof(absoluteDisplacement));
            }

            int start = groupOffsets[groupIndex];
            int end = groupOffsets[groupIndex + 1];
            for (int itemIndex = start; itemIndex < end; itemIndex++)
            {
                int vertexIndex = groupVertices[itemIndex];
                destinationVertices[vertexIndex] =
                    originalVertices[vertexIndex] + absoluteDisplacement;
            }
        }

        private void ValidateCoverageAndBuildGeometry(
            Vector3[] originalVertices,
            float epsilonMeters)
        {
            int vertexCount = originalVertices.Length;
            int groupCount = GroupCount;
            if (groupOffsets[0] != 0 || groupOffsets[groupCount] != vertexCount)
            {
                throw new InvalidOperationException(
                    "Displacement-group offsets must span the complete vertex array.");
            }

            var seenVertices = new bool[vertexCount];
            double epsilonSquared = (double)epsilonMeters * epsilonMeters;
            float maximumExtent = 0f;

            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                int start = groupOffsets[groupIndex];
                int end = groupOffsets[groupIndex + 1];
                if (start < 0 || end <= start || end > vertexCount)
                {
                    throw new InvalidOperationException(
                        "Every displacement group must be non-empty and offsets must be monotonic.");
                }

                double sumX = 0d;
                double sumY = 0d;
                double sumZ = 0d;
                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    int vertexIndex = groupVertices[itemIndex];
                    if (vertexIndex < 0 || vertexIndex >= vertexCount || seenVertices[vertexIndex])
                    {
                        throw new InvalidOperationException(
                            "Displacement groups contain an invalid or duplicate vertex index.");
                    }

                    if (vertexToGroup[vertexIndex] != groupIndex)
                    {
                        throw new InvalidOperationException(
                            "Vertex-to-group lookup does not match the grouped vertex ranges.");
                    }

                    seenVertices[vertexIndex] = true;
                    Vector3 position = originalVertices[vertexIndex];
                    sumX += position.x;
                    sumY += position.y;
                    sumZ += position.z;
                }

                // The bake contract uses complete-link grouping, not only distance to a centroid.
                // Rechecking every pair prevents a corrupted chain of near vertices from opening a seam.
                for (int left = start; left < end; left++)
                {
                    Vector3 leftPosition = originalVertices[groupVertices[left]];
                    for (int right = left + 1; right < end; right++)
                    {
                        Vector3 delta = leftPosition - originalVertices[groupVertices[right]];
                        if ((double)delta.sqrMagnitude > epsilonSquared)
                        {
                            throw new InvalidOperationException(
                                "A displacement group exceeds its baked complete-link epsilon.");
                        }
                    }
                }

                int memberCount = end - start;
                var center = new Vector3(
                    (float)(sumX / memberCount),
                    (float)(sumY / memberCount),
                    (float)(sumZ / memberCount));
                if (!IsFiniteVector(center))
                {
                    throw new InvalidOperationException(
                        "A displacement-group center is outside the supported finite range.");
                }

                int representativeVertex = groupVertices[start];
                representativeVertices[groupIndex] = representativeVertex;
                originalRepresentatives[groupIndex] = originalVertices[representativeVertex];
                originalCenters[groupIndex] = center;

                float extentSquared = 0f;
                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    Vector3 offset = originalVertices[groupVertices[itemIndex]] - center;
                    if (offset.sqrMagnitude > extentSquared)
                    {
                        extentSquared = offset.sqrMagnitude;
                    }
                }

                float extentMeters = Mathf.Sqrt(extentSquared);
                groupExtentsMeters[groupIndex] = extentMeters;
                if (extentMeters > maximumExtent)
                {
                    maximumExtent = extentMeters;
                }
            }

            for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
            {
                if (!seenVertices[vertexIndex])
                {
                    throw new InvalidOperationException(
                        "Displacement groups do not cover every vertex exactly once.");
                }
            }

            MaximumGroupExtentMeters = maximumExtent;
        }

        private void ValidateVertexBuffers(
            Vector3[] originalVertices,
            Vector3[] destinationVertices)
        {
            if (originalVertices == null)
            {
                throw new ArgumentNullException(nameof(originalVertices));
            }

            if (destinationVertices == null)
            {
                throw new ArgumentNullException(nameof(destinationVertices));
            }

            if (originalVertices.Length != VertexCount || destinationVertices.Length != VertexCount)
            {
                throw new ArgumentException(
                    "Vertex buffers must match the displacement-map vertex count.");
            }
        }

        private static void ValidateFiniteVertices(Vector3[] vertices)
        {
            for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
            {
                if (!IsFiniteVector(vertices[vertexIndex]))
                {
                    throw new InvalidOperationException(
                        "A displacement-group vertex contains a non-finite component.");
                }
            }
        }

        private void ValidateVertexIndex(int vertexIndex)
        {
            if (vertexIndex < 0 || vertexIndex >= VertexCount)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexIndex));
            }
        }

        private void ValidateGroupIndex(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(groupIndex));
            }
        }

        private static bool IsFiniteVector(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
