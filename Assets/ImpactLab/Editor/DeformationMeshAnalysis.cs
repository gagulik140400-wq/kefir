using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpactLab.Editor
{
    public sealed class DeformationMeshAuditResult
    {
        public string MeshName { get; internal set; }

        public int VertexCount { get; internal set; }

        public int TriangleCount { get; internal set; }

        public int SubMeshCount { get; internal set; }

        public Bounds BoundsMeters { get; internal set; }

        public float MeanEdgeLength { get; internal set; }

        public float MedianEdgeLength { get; internal set; }

        public float MaxEdgeLength { get; internal set; }

        public float ConservativeRingEstimate { get; internal set; }

        public float TypicalRingEstimate { get; internal set; }

        public int CoincidentGroupCount { get; internal set; }

        public int CoincidentVertexCount { get; internal set; }

        public int DuplicateVertexCount { get; internal set; }

        public int UvSeamGroupCount { get; internal set; }

        public int HardNormalGroupCount { get; internal set; }

        public int DegenerateTriangleCount { get; internal set; }

        public int NonManifoldEdgeCount { get; internal set; }

        public int NonManifoldVertexCount { get; internal set; }

        public int BoundaryEdgeCount { get; internal set; }

        public bool IsReadable { get; internal set; }

        public string RendererType { get; internal set; }

        public bool IsStatic { get; internal set; }

        public bool HasNegativeScale { get; internal set; }

        public bool HasNonUniformScale { get; internal set; }

        public long NormalWorkUnits { get; internal set; }

        public long ColliderWorkUnits { get; internal set; }

        public string NormalCostBand { get; internal set; }

        public string ColliderCostBand { get; internal set; }

        public int UniqueGeometricEdgeCount { get; internal set; }

        public int NonTriangleSubMeshCount { get; internal set; }

        public bool HasUv0 { get; internal set; }

        public bool HasNormals { get; internal set; }

        public bool HasShear { get; internal set; }

        public Vector3 LocalScale { get; internal set; }

        public Vector3 WorldScale { get; internal set; }

        public StaticEditorFlags StaticFlags { get; internal set; }

        public float ImpactRadiusMeters { get; internal set; }

        public float PositionEpsilonMeters { get; internal set; }

        public DisplacementGroupBuildResult DisplacementGroups { get; internal set; }
    }

    public sealed class DisplacementGroupBuildResult
    {
        private readonly int[] vertexToGroup;
        private readonly int[] groupOffsets;
        private readonly int[] groupVertices;

        internal DisplacementGroupBuildResult(
            int[] vertexToGroup,
            int[] groupOffsets,
            int[] groupVertices,
            int coincidentGroupCount,
            int coincidentVertexCount)
        {
            this.vertexToGroup = vertexToGroup;
            this.groupOffsets = groupOffsets;
            this.groupVertices = groupVertices;
            CoincidentGroupCount = coincidentGroupCount;
            CoincidentVertexCount = coincidentVertexCount;
        }

        public IReadOnlyList<int> VertexToGroup => vertexToGroup;

        public IReadOnlyList<int> GroupOffsets => groupOffsets;

        public IReadOnlyList<int> GroupVertices => groupVertices;

        public int GroupCount => groupOffsets.Length > 0 ? groupOffsets.Length - 1 : 0;

        public int VertexCount => vertexToGroup.Length;

        public int CoincidentGroupCount { get; }

        public int CoincidentVertexCount { get; }

        public int DuplicateVertexCount => CoincidentVertexCount - CoincidentGroupCount;

        public int GetGroupForVertex(int vertexIndex)
        {
            if (vertexIndex < 0 || vertexIndex >= vertexToGroup.Length)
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

        internal int[] VertexToGroupArray => vertexToGroup;

        internal int[] GroupOffsetsArray => groupOffsets;

        internal int[] GroupVerticesArray => groupVertices;

        private void ValidateGroupIndex(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(groupIndex));
            }
        }
    }

    public static class DeformationMeshAnalysis
    {
        private const float ScaleTolerance = 0.0001f;
        private const float UvDifferenceSqrTolerance = 0.0000000001f;
        private const float HardNormalDotThreshold = 0.9995f;

        public static DeformationMeshAuditResult Analyze(
            Mesh mesh,
            float impactRadius,
            float epsilon)
        {
            ValidateAnalysisArguments(mesh, impactRadius, epsilon);
            return AnalyzeInternal(mesh, null, impactRadius, epsilon);
        }

        public static DeformationMeshAuditResult Analyze(
            MeshFilter filter,
            float impactRadius,
            float epsilon)
        {
            if (filter == null)
            {
                throw new ArgumentNullException(nameof(filter));
            }

            Mesh mesh = filter.sharedMesh;
            ValidateAnalysisArguments(mesh, impactRadius, epsilon);
            return AnalyzeInternal(mesh, filter, impactRadius, epsilon);
        }

        public static DisplacementGroupBuildResult BuildDisplacementGroups(
            Vector3[] vertices,
            float epsilon)
        {
            if (vertices == null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }

            if (!IsFinitePositive(epsilon))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(epsilon),
                    epsilon,
                    "Position epsilon must be finite and greater than zero.");
            }

            int vertexCount = vertices.Length;
            if (vertexCount == 0)
            {
                return new DisplacementGroupBuildResult(
                    Array.Empty<int>(),
                    new[] { 0 },
                    Array.Empty<int>(),
                    0,
                    0);
            }

            for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
            {
                if (!IsFinite(vertices[vertexIndex]))
                {
                    throw new ArgumentException(
                        "Vertex positions must contain only finite values.",
                        nameof(vertices));
                }

            }

            double epsilonSquared = (double)epsilon * epsilon;
            var cells = new Dictionary<GridKey, List<int>>();
            var groupedVertices = new List<List<int>>();
            var vertexToGroup = new int[vertexCount];
            var candidateGroups = new List<int>(8);
            for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
            {
                Vector3 vertex = vertices[vertexIndex];
                GridKey cell = GridKey.FromPosition(vertex, epsilon);
                candidateGroups.Clear();
                for (long xOffset = -1; xOffset <= 1; xOffset++)
                {
                    for (long yOffset = -1; yOffset <= 1; yOffset++)
                    {
                        for (long zOffset = -1; zOffset <= 1; zOffset++)
                        {
                            var neighbourKey = new GridKey(
                                cell.X + xOffset,
                                cell.Y + yOffset,
                                cell.Z + zOffset);
                            if (!cells.TryGetValue(neighbourKey, out List<int> candidates))
                            {
                                continue;
                            }

                            for (int candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
                            {
                                int otherVertexIndex = candidates[candidateIndex];
                                Vector3 delta = vertex - vertices[otherVertexIndex];
                                if ((double)delta.sqrMagnitude <= epsilonSquared)
                                {
                                    int candidateGroup = vertexToGroup[otherVertexIndex];
                                    if (!candidateGroups.Contains(candidateGroup))
                                    {
                                        candidateGroups.Add(candidateGroup);
                                    }
                                }
                            }
                        }
                    }
                }

                // A union-find would make epsilon transitive: A can join B and B can join C
                // even when A and C are farther apart than epsilon. UV/hard-edge displacement
                // groups instead use complete-link membership so every pair stays within the
                // authored tolerance and a dense surface can never collapse through a chain.
                candidateGroups.Sort();
                int selectedGroup = -1;
                for (int candidateIndex = 0; candidateIndex < candidateGroups.Count; candidateIndex++)
                {
                    int candidateGroup = candidateGroups[candidateIndex];
                    if (CanJoinDisplacementGroup(
                            vertices,
                            groupedVertices[candidateGroup],
                            vertex,
                            epsilonSquared))
                    {
                        selectedGroup = candidateGroup;
                        break;
                    }
                }

                if (selectedGroup < 0)
                {
                    selectedGroup = groupedVertices.Count;
                    groupedVertices.Add(new List<int>(2));
                }

                vertexToGroup[vertexIndex] = selectedGroup;
                groupedVertices[selectedGroup].Add(vertexIndex);

                if (!cells.TryGetValue(cell, out List<int> cellVertices))
                {
                    cellVertices = new List<int>();
                    cells.Add(cell, cellVertices);
                }

                cellVertices.Add(vertexIndex);
            }

            int groupCount = groupedVertices.Count;
            var groupOffsets = new int[groupCount + 1];
            int coincidentGroupCount = 0;
            int coincidentVertexCount = 0;
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                int groupSize = groupedVertices[groupIndex].Count;
                groupOffsets[groupIndex + 1] = groupOffsets[groupIndex] + groupSize;
                if (groupSize > 1)
                {
                    coincidentGroupCount++;
                    coincidentVertexCount += groupSize;
                }
            }

            var groupVertices = new int[vertexCount];
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                List<int> members = groupedVertices[groupIndex];
                int writeOffset = groupOffsets[groupIndex];
                for (int memberIndex = 0; memberIndex < members.Count; memberIndex++)
                {
                    groupVertices[writeOffset + memberIndex] = members[memberIndex];
                }
            }

            return new DisplacementGroupBuildResult(
                vertexToGroup,
                groupOffsets,
                groupVertices,
                coincidentGroupCount,
                coincidentVertexCount);
        }

        private static bool CanJoinDisplacementGroup(
            Vector3[] vertices,
            List<int> groupMembers,
            Vector3 candidate,
            double epsilonSquared)
        {
            for (int memberIndex = 0; memberIndex < groupMembers.Count; memberIndex++)
            {
                Vector3 delta = candidate - vertices[groupMembers[memberIndex]];
                if ((double)delta.sqrMagnitude > epsilonSquared)
                {
                    return false;
                }
            }

            return true;
        }

        public static string ComputeGeometryFingerprint(Mesh mesh)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            MeshSnapshot snapshot = ReadMeshSnapshot(mesh);
            byte[] serializedGeometry;
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
                {
                    writer.Write("ImpactLab.Geometry.v1");
                    writer.Write(snapshot.Vertices.Length);
                    for (int vertexIndex = 0; vertexIndex < snapshot.Vertices.Length; vertexIndex++)
                    {
                        Vector3 vertex = snapshot.Vertices[vertexIndex];
                        writer.Write(vertex.x);
                        writer.Write(vertex.y);
                        writer.Write(vertex.z);
                    }

                    writer.Write(snapshot.SubMeshIndices.Length);
                    for (int subMeshIndex = 0; subMeshIndex < snapshot.SubMeshIndices.Length; subMeshIndex++)
                    {
                        writer.Write((int)snapshot.Topologies[subMeshIndex]);
                        int[] indices = snapshot.SubMeshIndices[subMeshIndex];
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

            byte[] hash;
            using (SHA256 sha256 = SHA256.Create())
            {
                hash = sha256.ComputeHash(serializedGeometry);
            }

            var builder = new StringBuilder(hash.Length * 2);
            for (int index = 0; index < hash.Length; index++)
            {
                builder.Append(hash[index].ToString("x2"));
            }

            return builder.ToString();
        }

        public static void PopulateBakeData(
            DeformationMeshBakeData data,
            Mesh mesh,
            string sourceId,
            float epsilon)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (string.IsNullOrWhiteSpace(sourceId))
            {
                throw new ArgumentException("A non-empty source identifier is required.", nameof(sourceId));
            }

            if (!IsFinitePositive(epsilon))
            {
                throw new ArgumentOutOfRangeException(nameof(epsilon));
            }

            MeshSnapshot snapshot = ReadMeshSnapshot(mesh);
            if (snapshot.Vertices.Length == 0)
            {
                throw new InvalidOperationException("Cannot bake displacement groups for an empty mesh.");
            }

            DisplacementGroupBuildResult groups = BuildDisplacementGroups(snapshot.Vertices, epsilon);
            data.SetBakedData(
                mesh,
                sourceId,
                epsilon,
                ComputeGeometryFingerprint(mesh),
                groups.VertexToGroupArray,
                groups.GroupOffsetsArray,
                groups.GroupVerticesArray);
            EditorUtility.SetDirty(data);
        }

        private static DeformationMeshAuditResult AnalyzeInternal(
            Mesh mesh,
            MeshFilter filter,
            float impactRadius,
            float epsilon)
        {
            MeshSnapshot snapshot = ReadMeshSnapshot(mesh);
            Matrix4x4 meterMatrix = filter != null
                ? filter.transform.localToWorldMatrix
                : Matrix4x4.identity;
            Vector3[] meterVertices = TransformVertices(snapshot.Vertices, meterMatrix);
            DisplacementGroupBuildResult groups = BuildDisplacementGroups(meterVertices, epsilon);
            Vector3[] groupPositions = CalculateGroupPositions(meterVertices, groups);

            var edgeUses = new Dictionary<EdgeKey, EdgeUse>();
            var validTriangles = new List<TriangleGroups>();
            int triangleCount = 0;
            int degenerateTriangleCount = 0;
            int nonTriangleSubMeshCount = 0;
            Bounds bounds = CalculateBounds(meterVertices);
            float linearTolerance = Mathf.Max(epsilon, bounds.extents.magnitude * 0.0000001f);
            float crossMagnitudeTolerance = linearTolerance * linearTolerance;
            float crossSqrTolerance = crossMagnitudeTolerance * crossMagnitudeTolerance;

            for (int subMeshIndex = 0; subMeshIndex < snapshot.SubMeshIndices.Length; subMeshIndex++)
            {
                if (snapshot.Topologies[subMeshIndex] != MeshTopology.Triangles)
                {
                    nonTriangleSubMeshCount++;
                    continue;
                }

                int[] indices = snapshot.SubMeshIndices[subMeshIndex];
                triangleCount += indices.Length / 3;
                if (indices.Length % 3 != 0)
                {
                    degenerateTriangleCount++;
                }

                for (int index = 0; index + 2 < indices.Length; index += 3)
                {
                    int a = indices[index];
                    int b = indices[index + 1];
                    int c = indices[index + 2];
                    if (!IsValidVertexIndex(a, meterVertices.Length) ||
                        !IsValidVertexIndex(b, meterVertices.Length) ||
                        !IsValidVertexIndex(c, meterVertices.Length))
                    {
                        degenerateTriangleCount++;
                        continue;
                    }

                    int groupA = groups.VertexToGroupArray[a];
                    int groupB = groups.VertexToGroupArray[b];
                    int groupC = groups.VertexToGroupArray[c];
                    Vector3 cross = Vector3.Cross(meterVertices[b] - meterVertices[a], meterVertices[c] - meterVertices[a]);
                    if (groupA == groupB || groupB == groupC || groupC == groupA ||
                        cross.sqrMagnitude <= crossSqrTolerance)
                    {
                        degenerateTriangleCount++;
                        continue;
                    }

                    AddEdgeUse(edgeUses, groupA, groupB);
                    AddEdgeUse(edgeUses, groupB, groupC);
                    AddEdgeUse(edgeUses, groupC, groupA);
                    validTriangles.Add(new TriangleGroups(groupA, groupB, groupC));
                }
            }

            int boundaryEdgeCount = 0;
            int nonManifoldEdgeCount = 0;
            var edgeLengths = new List<float>(edgeUses.Count);
            foreach (KeyValuePair<EdgeKey, EdgeUse> pair in edgeUses)
            {
                if (pair.Value.Count == 1)
                {
                    boundaryEdgeCount++;
                }
                else if (pair.Value.Count > 2 ||
                         (pair.Value.Count == 2 && pair.Value.OrientationSum != 0))
                {
                    nonManifoldEdgeCount++;
                }

                edgeLengths.Add(Vector3.Distance(groupPositions[pair.Key.A], groupPositions[pair.Key.B]));
            }

            CalculateEdgeStatistics(
                edgeLengths,
                out float meanEdgeLength,
                out float medianEdgeLength,
                out float maxEdgeLength);
            int nonManifoldVertexCount = CountNonManifoldVertices(
                groups.GroupCount,
                validTriangles);
            CountSplitAttributeGroups(snapshot, groups, out int uvSeamGroupCount, out int hardNormalGroupCount);

            StaticEditorFlags staticFlags = filter != null
                ? GameObjectUtility.GetStaticEditorFlags(filter.gameObject)
                : 0;
            Vector3 localScale = filter != null ? filter.transform.localScale : Vector3.one;
            Vector3 worldScale = ExtractBasisScale(meterMatrix);
            bool hasNegativeScale = filter != null && HasNegativeScaleInHierarchy(filter.transform);
            bool hasNonUniformScale = !ApproximatelyUniform(worldScale);
            bool hasShear = HasShear(meterMatrix);
            Renderer renderer = filter != null ? filter.GetComponent<Renderer>() : null;
            string rendererType = filter == null
                ? "Mesh asset (no renderer context)"
                : renderer != null ? renderer.GetType().Name : "MeshFilter (no Renderer)";

            long normalWorkUnits = (long)triangleCount * 3L + snapshot.Vertices.Length;
            long colliderWorkUnits = (long)triangleCount * 3L + edgeUses.Count +
                                     (long)degenerateTriangleCount * 3L +
                                     (long)nonManifoldEdgeCount * 6L;

            return new DeformationMeshAuditResult
            {
                MeshName = mesh.name,
                VertexCount = snapshot.Vertices.Length,
                TriangleCount = triangleCount,
                SubMeshCount = snapshot.SubMeshIndices.Length,
                BoundsMeters = bounds,
                MeanEdgeLength = meanEdgeLength,
                MedianEdgeLength = medianEdgeLength,
                MaxEdgeLength = maxEdgeLength,
                ConservativeRingEstimate = maxEdgeLength > 0f ? impactRadius / maxEdgeLength : 0f,
                TypicalRingEstimate = medianEdgeLength > 0f ? impactRadius / medianEdgeLength : 0f,
                CoincidentGroupCount = groups.CoincidentGroupCount,
                CoincidentVertexCount = groups.CoincidentVertexCount,
                DuplicateVertexCount = groups.DuplicateVertexCount,
                UvSeamGroupCount = uvSeamGroupCount,
                HardNormalGroupCount = hardNormalGroupCount,
                DegenerateTriangleCount = degenerateTriangleCount,
                NonManifoldEdgeCount = nonManifoldEdgeCount,
                NonManifoldVertexCount = nonManifoldVertexCount,
                BoundaryEdgeCount = boundaryEdgeCount,
                IsReadable = mesh.isReadable,
                RendererType = rendererType,
                IsStatic = staticFlags != 0 || (filter != null && filter.gameObject.isStatic),
                HasNegativeScale = hasNegativeScale,
                HasNonUniformScale = hasNonUniformScale,
                NormalWorkUnits = normalWorkUnits,
                ColliderWorkUnits = colliderWorkUnits,
                NormalCostBand = DescribeCostBand(normalWorkUnits, 50000L, 200000L),
                ColliderCostBand = DescribeCostBand(colliderWorkUnits, 30000L, 120000L),
                UniqueGeometricEdgeCount = edgeUses.Count,
                NonTriangleSubMeshCount = nonTriangleSubMeshCount,
                HasUv0 = snapshot.Uv0 != null,
                HasNormals = snapshot.Normals != null,
                HasShear = hasShear,
                LocalScale = localScale,
                WorldScale = worldScale,
                StaticFlags = staticFlags,
                ImpactRadiusMeters = impactRadius,
                PositionEpsilonMeters = epsilon,
                DisplacementGroups = groups
            };
        }

        private static MeshSnapshot ReadMeshSnapshot(Mesh mesh)
        {
            Mesh.MeshDataArray meshDataArray = MeshUtility.AcquireReadOnlyMeshData(mesh);
            try
            {
                Mesh.MeshData meshData = meshDataArray[0];
                var vertices = new Vector3[meshData.vertexCount];
                using (var nativeVertices = new NativeArray<Vector3>(meshData.vertexCount, Allocator.Temp))
                {
                    meshData.GetVertices(nativeVertices);
                    nativeVertices.CopyTo(vertices);
                }

                Vector2[] uv0 = null;
                if (meshData.HasVertexAttribute(VertexAttribute.TexCoord0))
                {
                    uv0 = new Vector2[meshData.vertexCount];
                    using (var nativeUv = new NativeArray<Vector2>(meshData.vertexCount, Allocator.Temp))
                    {
                        meshData.GetUVs(0, nativeUv);
                        nativeUv.CopyTo(uv0);
                    }
                }

                Vector3[] normals = null;
                if (meshData.HasVertexAttribute(VertexAttribute.Normal))
                {
                    normals = new Vector3[meshData.vertexCount];
                    using (var nativeNormals = new NativeArray<Vector3>(meshData.vertexCount, Allocator.Temp))
                    {
                        meshData.GetNormals(nativeNormals);
                        nativeNormals.CopyTo(normals);
                    }
                }

                var subMeshIndices = new int[meshData.subMeshCount][];
                var topologies = new MeshTopology[meshData.subMeshCount];
                for (int subMeshIndex = 0; subMeshIndex < meshData.subMeshCount; subMeshIndex++)
                {
                    SubMeshDescriptor descriptor = meshData.GetSubMesh(subMeshIndex);
                    topologies[subMeshIndex] = descriptor.topology;
                    int indexCount = descriptor.indexCount;
                    var indices = new int[indexCount];
                    using (var nativeIndices = new NativeArray<int>(indexCount, Allocator.Temp))
                    {
                        meshData.GetIndices(nativeIndices, subMeshIndex, true);
                        nativeIndices.CopyTo(indices);
                    }

                    subMeshIndices[subMeshIndex] = indices;
                }

                return new MeshSnapshot(vertices, uv0, normals, subMeshIndices, topologies);
            }
            finally
            {
                meshDataArray.Dispose();
            }
        }

        private static Vector3[] TransformVertices(Vector3[] vertices, Matrix4x4 matrix)
        {
            var transformed = new Vector3[vertices.Length];
            for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
            {
                transformed[vertexIndex] = matrix.MultiplyPoint3x4(vertices[vertexIndex]);
            }

            return transformed;
        }

        private static Vector3[] CalculateGroupPositions(
            Vector3[] vertices,
            DisplacementGroupBuildResult groups)
        {
            var positions = new Vector3[groups.GroupCount];
            for (int groupIndex = 0; groupIndex < groups.GroupCount; groupIndex++)
            {
                int start = groups.GroupOffsetsArray[groupIndex];
                int end = groups.GroupOffsetsArray[groupIndex + 1];
                Vector3 sum = Vector3.zero;
                for (int itemIndex = start; itemIndex < end; itemIndex++)
                {
                    sum += vertices[groups.GroupVerticesArray[itemIndex]];
                }

                positions[groupIndex] = sum / (end - start);
            }

            return positions;
        }

        private static Bounds CalculateBounds(Vector3[] vertices)
        {
            if (vertices.Length == 0)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }

            var bounds = new Bounds(vertices[0], Vector3.zero);
            for (int vertexIndex = 1; vertexIndex < vertices.Length; vertexIndex++)
            {
                bounds.Encapsulate(vertices[vertexIndex]);
            }

            return bounds;
        }

        private static void CountSplitAttributeGroups(
            MeshSnapshot snapshot,
            DisplacementGroupBuildResult groups,
            out int uvSeamGroupCount,
            out int hardNormalGroupCount)
        {
            uvSeamGroupCount = 0;
            hardNormalGroupCount = 0;
            for (int groupIndex = 0; groupIndex < groups.GroupCount; groupIndex++)
            {
                int start = groups.GroupOffsetsArray[groupIndex];
                int end = groups.GroupOffsetsArray[groupIndex + 1];
                if (end - start <= 1)
                {
                    continue;
                }

                int firstVertex = groups.GroupVerticesArray[start];
                bool uvSplit = false;
                bool normalSplit = false;
                for (int itemIndex = start + 1; itemIndex < end; itemIndex++)
                {
                    int vertexIndex = groups.GroupVerticesArray[itemIndex];
                    if (!uvSplit && snapshot.Uv0 != null &&
                        (snapshot.Uv0[vertexIndex] - snapshot.Uv0[firstVertex]).sqrMagnitude >
                        UvDifferenceSqrTolerance)
                    {
                        uvSplit = true;
                    }

                    if (!normalSplit && snapshot.Normals != null &&
                        NormalsDiffer(snapshot.Normals[firstVertex], snapshot.Normals[vertexIndex]))
                    {
                        normalSplit = true;
                    }
                }

                if (uvSplit)
                {
                    uvSeamGroupCount++;
                }

                if (normalSplit)
                {
                    hardNormalGroupCount++;
                }
            }
        }

        private static bool NormalsDiffer(Vector3 first, Vector3 second)
        {
            float firstMagnitude = first.sqrMagnitude;
            float secondMagnitude = second.sqrMagnitude;
            if (firstMagnitude <= Mathf.Epsilon || secondMagnitude <= Mathf.Epsilon)
            {
                return (first - second).sqrMagnitude > ScaleTolerance * ScaleTolerance;
            }

            return Vector3.Dot(first / Mathf.Sqrt(firstMagnitude), second / Mathf.Sqrt(secondMagnitude)) <
                   HardNormalDotThreshold;
        }

        private static void CalculateEdgeStatistics(
            List<float> edgeLengths,
            out float mean,
            out float median,
            out float max)
        {
            if (edgeLengths.Count == 0)
            {
                mean = 0f;
                median = 0f;
                max = 0f;
                return;
            }

            double total = 0d;
            for (int index = 0; index < edgeLengths.Count; index++)
            {
                total += edgeLengths[index];
            }

            edgeLengths.Sort();
            int middle = edgeLengths.Count / 2;
            median = edgeLengths.Count % 2 == 0
                ? (edgeLengths[middle - 1] + edgeLengths[middle]) * 0.5f
                : edgeLengths[middle];
            mean = (float)(total / edgeLengths.Count);
            max = edgeLengths[edgeLengths.Count - 1];
        }

        private static void AddEdgeUse(
            Dictionary<EdgeKey, EdgeUse> edgeUses,
            int fromGroup,
            int toGroup)
        {
            var edge = new EdgeKey(fromGroup, toGroup);
            edgeUses.TryGetValue(edge, out EdgeUse use);
            use.Count++;
            use.OrientationSum += fromGroup <= toGroup ? 1 : -1;
            edgeUses[edge] = use;
        }

        private static int CountNonManifoldVertices(
            int groupCount,
            List<TriangleGroups> triangles)
        {
            var incidentTriangles = new List<int>[groupCount];
            for (int triangleIndex = 0; triangleIndex < triangles.Count; triangleIndex++)
            {
                TriangleGroups triangle = triangles[triangleIndex];
                AddIncidentTriangle(incidentTriangles, triangle.A, triangleIndex);
                AddIncidentTriangle(incidentTriangles, triangle.B, triangleIndex);
                AddIncidentTriangle(incidentTriangles, triangle.C, triangleIndex);
            }

            int suspiciousVertexCount = 0;
            for (int groupIndex = 0; groupIndex < incidentTriangles.Length; groupIndex++)
            {
                List<int> incident = incidentTriangles[groupIndex];
                if (incident == null || incident.Count < 2)
                {
                    continue;
                }

                var neighbourParents = new Dictionary<int, int>();
                for (int incidentIndex = 0; incidentIndex < incident.Count; incidentIndex++)
                {
                    TriangleGroups triangle = triangles[incident[incidentIndex]];
                    triangle.GetOtherGroups(groupIndex, out int first, out int second);
                    AddNeighbour(neighbourParents, first);
                    AddNeighbour(neighbourParents, second);
                    UnionNeighbours(neighbourParents, first, second);
                }

                var roots = new HashSet<int>();
                var neighbours = new List<int>(neighbourParents.Keys);
                for (int neighbourIndex = 0; neighbourIndex < neighbours.Count; neighbourIndex++)
                {
                    int neighbour = neighbours[neighbourIndex];
                    roots.Add(FindNeighbourRoot(neighbourParents, neighbour));
                    if (roots.Count > 1)
                    {
                        suspiciousVertexCount++;
                        break;
                    }
                }
            }

            return suspiciousVertexCount;
        }

        private static void AddIncidentTriangle(
            List<int>[] incidentTriangles,
            int groupIndex,
            int triangleIndex)
        {
            List<int> incident = incidentTriangles[groupIndex];
            if (incident == null)
            {
                incident = new List<int>();
                incidentTriangles[groupIndex] = incident;
            }

            incident.Add(triangleIndex);
        }

        private static void AddNeighbour(Dictionary<int, int> parents, int neighbour)
        {
            if (!parents.ContainsKey(neighbour))
            {
                parents.Add(neighbour, neighbour);
            }
        }

        private static int FindNeighbourRoot(Dictionary<int, int> parents, int neighbour)
        {
            int root = neighbour;
            while (parents[root] != root)
            {
                root = parents[root];
            }

            int current = neighbour;
            while (parents[current] != current)
            {
                int next = parents[current];
                parents[current] = root;
                current = next;
            }

            return root;
        }

        private static void UnionNeighbours(Dictionary<int, int> parents, int first, int second)
        {
            int firstRoot = FindNeighbourRoot(parents, first);
            int secondRoot = FindNeighbourRoot(parents, second);
            if (firstRoot == secondRoot)
            {
                return;
            }

            if (firstRoot < secondRoot)
            {
                parents[secondRoot] = firstRoot;
            }
            else
            {
                parents[firstRoot] = secondRoot;
            }
        }

        private static Vector3 ExtractBasisScale(Matrix4x4 matrix)
        {
            return new Vector3(
                GetColumnVector(matrix, 0).magnitude,
                GetColumnVector(matrix, 1).magnitude,
                GetColumnVector(matrix, 2).magnitude);
        }

        private static bool ApproximatelyUniform(Vector3 scale)
        {
            float largest = Mathf.Max(1f, Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));
            float tolerance = largest * ScaleTolerance;
            return Mathf.Abs(scale.x - scale.y) <= tolerance &&
                   Mathf.Abs(scale.x - scale.z) <= tolerance &&
                   Mathf.Abs(scale.y - scale.z) <= tolerance;
        }

        private static bool HasShear(Matrix4x4 matrix)
        {
            Vector3 x = GetColumnVector(matrix, 0);
            Vector3 y = GetColumnVector(matrix, 1);
            Vector3 z = GetColumnVector(matrix, 2);
            if (x.sqrMagnitude <= Mathf.Epsilon || y.sqrMagnitude <= Mathf.Epsilon || z.sqrMagnitude <= Mathf.Epsilon)
            {
                return true;
            }

            x.Normalize();
            y.Normalize();
            z.Normalize();
            return Mathf.Abs(Vector3.Dot(x, y)) > ScaleTolerance ||
                   Mathf.Abs(Vector3.Dot(x, z)) > ScaleTolerance ||
                   Mathf.Abs(Vector3.Dot(y, z)) > ScaleTolerance;
        }

        private static Vector3 GetColumnVector(Matrix4x4 matrix, int column)
        {
            Vector4 value = matrix.GetColumn(column);
            return new Vector3(value.x, value.y, value.z);
        }

        private static bool HasNegativeScaleInHierarchy(Transform transform)
        {
            Transform current = transform;
            while (current != null)
            {
                Vector3 scale = current.localScale;
                if (scale.x < 0f || scale.y < 0f || scale.z < 0f)
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static string DescribeCostBand(long units, long mediumThreshold, long highThreshold)
        {
            if (units < mediumThreshold)
            {
                return "Low (relative)";
            }

            if (units < highThreshold)
            {
                return "Medium (relative)";
            }

            return "High (relative)";
        }

        private static void ValidateAnalysisArguments(Mesh mesh, float impactRadius, float epsilon)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (!IsFinitePositive(impactRadius))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(impactRadius),
                    impactRadius,
                    "Impact radius must be finite and greater than zero.");
            }

            if (!IsFinitePositive(epsilon))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(epsilon),
                    epsilon,
                    "Position epsilon must be finite and greater than zero.");
            }
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        private static bool IsValidVertexIndex(int vertexIndex, int vertexCount)
        {
            return vertexIndex >= 0 && vertexIndex < vertexCount;
        }

        private sealed class MeshSnapshot
        {
            public MeshSnapshot(
                Vector3[] vertices,
                Vector2[] uv0,
                Vector3[] normals,
                int[][] subMeshIndices,
                MeshTopology[] topologies)
            {
                Vertices = vertices;
                Uv0 = uv0;
                Normals = normals;
                SubMeshIndices = subMeshIndices;
                Topologies = topologies;
            }

            public Vector3[] Vertices { get; }

            public Vector2[] Uv0 { get; }

            public Vector3[] Normals { get; }

            public int[][] SubMeshIndices { get; }

            public MeshTopology[] Topologies { get; }
        }

        private readonly struct EdgeKey : IEquatable<EdgeKey>
        {
            public EdgeKey(int first, int second)
            {
                if (first <= second)
                {
                    A = first;
                    B = second;
                }
                else
                {
                    A = second;
                    B = first;
                }
            }

            public int A { get; }

            public int B { get; }

            public bool Equals(EdgeKey other)
            {
                return A == other.A && B == other.B;
            }

            public override bool Equals(object obj)
            {
                return obj is EdgeKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (A * 397) ^ B;
                }
            }
        }

        private struct EdgeUse
        {
            public int Count;

            public int OrientationSum;
        }

        private readonly struct TriangleGroups
        {
            public TriangleGroups(int a, int b, int c)
            {
                A = a;
                B = b;
                C = c;
            }

            public int A { get; }

            public int B { get; }

            public int C { get; }

            public void GetOtherGroups(int group, out int first, out int second)
            {
                if (A == group)
                {
                    first = B;
                    second = C;
                    return;
                }

                if (B == group)
                {
                    first = C;
                    second = A;
                    return;
                }

                if (C == group)
                {
                    first = A;
                    second = B;
                    return;
                }

                throw new InvalidOperationException("Triangle is not incident to the requested group.");
            }
        }

        private readonly struct GridKey : IEquatable<GridKey>
        {
            public GridKey(long x, long y, long z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public long X { get; }

            public long Y { get; }

            public long Z { get; }

            public static GridKey FromPosition(Vector3 position, float epsilon)
            {
                return new GridKey(
                    ToCell(position.x, epsilon),
                    ToCell(position.y, epsilon),
                    ToCell(position.z, epsilon));
            }

            public bool Equals(GridKey other)
            {
                return X == other.X && Y == other.Y && Z == other.Z;
            }

            public override bool Equals(object obj)
            {
                return obj is GridKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = X.GetHashCode();
                    hash = (hash * 397) ^ Y.GetHashCode();
                    hash = (hash * 397) ^ Z.GetHashCode();
                    return hash;
                }
            }

            private static long ToCell(float value, float epsilon)
            {
                double cell = Math.Floor((double)value / epsilon);
                if (cell < long.MinValue || cell > long.MaxValue)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "Vertex position exceeds spatial hash range.");
                }

                return (long)cell;
            }
        }
    }
}
