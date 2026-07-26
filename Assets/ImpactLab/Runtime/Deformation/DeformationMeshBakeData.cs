using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Immutable-at-runtime metadata produced by the editor-time deformation mesh baker.
    /// It contains no deformation behaviour and never modifies the referenced Mesh.
    /// </summary>
    public sealed class DeformationMeshBakeData : ScriptableObject
    {
        [SerializeField]
        private Mesh mesh;

        [SerializeField]
        private float positionEpsilonMeters = 0.0001f;

        [SerializeField]
        private string geometryFingerprint = string.Empty;

        [SerializeField]
        private string sourceId = string.Empty;

        [SerializeField]
        private int[] vertexToGroup = Array.Empty<int>();

        [SerializeField]
        private int[] groupOffsets = Array.Empty<int>();

        [SerializeField]
        private int[] groupVertices = Array.Empty<int>();

        [NonSerialized]
        private IReadOnlyList<int> vertexToGroupView;

        [NonSerialized]
        private IReadOnlyList<int> groupOffsetsView;

        [NonSerialized]
        private IReadOnlyList<int> groupVerticesView;

        public Mesh Mesh => mesh;

        public float PositionEpsilonMeters => positionEpsilonMeters;

        public string GeometryFingerprint => geometryFingerprint;

        public string SourceId => sourceId;

        public IReadOnlyList<int> VertexToGroup
        {
            get
            {
                EnsureReadOnlyViews();
                return vertexToGroupView;
            }
        }

        public IReadOnlyList<int> GroupOffsets
        {
            get
            {
                EnsureReadOnlyViews();
                return groupOffsetsView;
            }
        }

        public IReadOnlyList<int> GroupVertices
        {
            get
            {
                EnsureReadOnlyViews();
                return groupVerticesView;
            }
        }

        public int VertexCount => vertexToGroup != null ? vertexToGroup.Length : 0;

        public int GroupCount => groupOffsets != null && groupOffsets.Length > 0
            ? groupOffsets.Length - 1
            : 0;

#if UNITY_EDITOR
        /// <summary>
        /// Assigns validated editor-baked data. This authoring API is excluded from players,
        /// and arrays are copied so callers cannot mutate serialized topology after validation.
        /// </summary>
        public void SetBakedData(
            Mesh bakedMesh,
            string bakedSourceId,
            float epsilonMeters,
            string fingerprint,
            int[] bakedVertexToGroup,
            int[] bakedGroupOffsets,
            int[] bakedGroupVertices)
        {
            if (bakedMesh == null)
            {
                throw new ArgumentNullException(nameof(bakedMesh));
            }

            if (string.IsNullOrWhiteSpace(bakedSourceId))
            {
                throw new ArgumentException("A non-empty source identifier is required.", nameof(bakedSourceId));
            }

            if (string.IsNullOrWhiteSpace(fingerprint))
            {
                throw new ArgumentException("A non-empty geometry fingerprint is required.", nameof(fingerprint));
            }

            if (!IsFinitePositive(epsilonMeters))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(epsilonMeters),
                    epsilonMeters,
                    "Position epsilon must be finite and greater than zero.");
            }

            if (bakedVertexToGroup == null)
            {
                throw new ArgumentNullException(nameof(bakedVertexToGroup));
            }

            if (bakedGroupOffsets == null)
            {
                throw new ArgumentNullException(nameof(bakedGroupOffsets));
            }

            if (bakedGroupVertices == null)
            {
                throw new ArgumentNullException(nameof(bakedGroupVertices));
            }

            ValidateGroups(
                bakedMesh.vertexCount,
                bakedVertexToGroup,
                bakedGroupOffsets,
                bakedGroupVertices);

            mesh = bakedMesh;
            sourceId = bakedSourceId;
            positionEpsilonMeters = epsilonMeters;
            geometryFingerprint = fingerprint;
            vertexToGroup = (int[])bakedVertexToGroup.Clone();
            groupOffsets = (int[])bakedGroupOffsets.Clone();
            groupVertices = (int[])bakedGroupVertices.Clone();
            RefreshReadOnlyViews();
        }
#endif

        public int GetGroupForVertex(int vertexIndex)
        {
            if (vertexIndex < 0 || vertexIndex >= VertexCount)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexIndex));
            }

            return vertexToGroup[vertexIndex];
        }

        public int GetGroupVertexCount(int groupIndex)
        {
            ValidateGroupIndex(groupIndex);
            return groupOffsets[groupIndex + 1] - groupOffsets[groupIndex];
        }

        public int GetGroupVertex(int groupIndex, int vertexInGroupIndex)
        {
            ValidateGroupIndex(groupIndex);
            int start = groupOffsets[groupIndex];
            int count = groupOffsets[groupIndex + 1] - start;
            if (vertexInGroupIndex < 0 || vertexInGroupIndex >= count)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexInGroupIndex));
            }

            return groupVertices[start + vertexInGroupIndex];
        }

#if UNITY_EDITOR
        private static void ValidateGroups(
            int expectedVertexCount,
            int[] bakedVertexToGroup,
            int[] bakedGroupOffsets,
            int[] bakedGroupVertices)
        {
            if (expectedVertexCount <= 0)
            {
                throw new ArgumentException("A baked deformation mesh must contain vertices.");
            }

            if (bakedVertexToGroup.Length != expectedVertexCount)
            {
                throw new ArgumentException(
                    "Vertex-to-group data must contain exactly one entry per mesh vertex.",
                    nameof(bakedVertexToGroup));
            }

            if (bakedGroupOffsets.Length < 2 || bakedGroupOffsets[0] != 0)
            {
                throw new ArgumentException(
                    "Group offsets must start at zero and contain at least one group.",
                    nameof(bakedGroupOffsets));
            }

            if (bakedGroupVertices.Length != expectedVertexCount ||
                bakedGroupOffsets[bakedGroupOffsets.Length - 1] != bakedGroupVertices.Length)
            {
                throw new ArgumentException(
                    "Group vertices must cover every mesh vertex exactly once.",
                    nameof(bakedGroupVertices));
            }

            int groupCount = bakedGroupOffsets.Length - 1;
            var seenVertices = new bool[expectedVertexCount];
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                int start = bakedGroupOffsets[groupIndex];
                int end = bakedGroupOffsets[groupIndex + 1];
                if (start < 0 || end <= start || end > bakedGroupVertices.Length)
                {
                    throw new ArgumentException(
                        "Every displacement group must be non-empty and offsets must be monotonic.",
                        nameof(bakedGroupOffsets));
                }

                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    int vertexIndex = bakedGroupVertices[itemIndex];
                    if (vertexIndex < 0 || vertexIndex >= expectedVertexCount || seenVertices[vertexIndex])
                    {
                        throw new ArgumentException(
                            "Group vertices contain an invalid or duplicate vertex index.",
                            nameof(bakedGroupVertices));
                    }

                    if (bakedVertexToGroup[vertexIndex] != groupIndex)
                    {
                        throw new ArgumentException(
                            "Vertex-to-group lookup does not match the grouped vertex ranges.",
                            nameof(bakedVertexToGroup));
                    }

                    seenVertices[vertexIndex] = true;
                }
            }
        }
#endif

        private void OnEnable()
        {
            RefreshReadOnlyViews();
        }

        private void EnsureReadOnlyViews()
        {
            if (vertexToGroupView == null || groupOffsetsView == null || groupVerticesView == null)
            {
                RefreshReadOnlyViews();
            }
        }

        private void RefreshReadOnlyViews()
        {
            vertexToGroup = vertexToGroup ?? Array.Empty<int>();
            groupOffsets = groupOffsets ?? Array.Empty<int>();
            groupVertices = groupVertices ?? Array.Empty<int>();
            vertexToGroupView = Array.AsReadOnly(vertexToGroup);
            groupOffsetsView = Array.AsReadOnly(groupOffsets);
            groupVerticesView = Array.AsReadOnly(groupVertices);
        }

        private void ValidateGroupIndex(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(groupIndex));
            }
        }

#if UNITY_EDITOR
        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
#endif
    }
}
