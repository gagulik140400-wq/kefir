using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Immutable uniform spatial hash over original displacement-group centers. Initialization may
    /// allocate; every query writes into a caller-owned buffer and performs no managed allocations.
    /// </summary>
    internal sealed class MeshSpatialGrid
    {
        internal const int DefaultLinearFallbackGroupThreshold = 24;
        internal const int DefaultMaximumCellVisits = 32768;

        private readonly Dictionary<CellKey, int[]> cells;
        private readonly int groupCount;
        private readonly float cellSizeMeters;
        private readonly int linearFallbackGroupThreshold;
        private readonly int maximumCellVisits;

        internal MeshSpatialGrid(
            SeamDisplacementMap displacementMap,
            float cellSizeMeters,
            int linearFallbackGroupThreshold = DefaultLinearFallbackGroupThreshold,
            int maximumCellVisits = DefaultMaximumCellVisits)
        {
            if (displacementMap == null)
            {
                throw new ArgumentNullException(nameof(displacementMap));
            }

            if (!IsFinite(cellSizeMeters) || cellSizeMeters <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cellSizeMeters),
                    cellSizeMeters,
                    "Spatial-grid cell size must be finite and positive.");
            }

            if (linearFallbackGroupThreshold < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(linearFallbackGroupThreshold));
            }

            if (maximumCellVisits <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumCellVisits));
            }

            groupCount = displacementMap.GroupCount;
            this.cellSizeMeters = cellSizeMeters;
            this.linearFallbackGroupThreshold = linearFallbackGroupThreshold;
            this.maximumCellVisits = maximumCellVisits;
            MaximumGroupExtentMeters = displacementMap.MaximumGroupExtentMeters;
            cells = BuildCells(displacementMap, cellSizeMeters);
        }

        internal int GroupCount => groupCount;

        internal float CellSizeMeters => cellSizeMeters;

        internal float MaximumGroupExtentMeters { get; }

        internal int LinearFallbackGroupThreshold => linearFallbackGroupThreshold;

        internal int MaximumCellVisits => maximumCellVisits;

        internal long QueryCount { get; private set; }

        internal int LastCandidateCount { get; private set; }

        internal long TotalCandidateCount { get; private set; }

        internal int LastVisitedCellCount { get; private set; }

        internal long TotalVisitedCellCount { get; private set; }

        internal int FullScanFallbackCount { get; private set; }

        internal int LinearFallbackCount { get; private set; }

        internal bool LastUsedFullScanFallback { get; private set; }

        internal bool LastUsedLinearFallback { get; private set; }

        internal long LastQueryStopwatchTicks { get; private set; }

        internal long TotalQueryStopwatchTicks { get; private set; }

        /// <summary>
        /// Returns candidate group IDs into <paramref name="destinationGroupIds"/>. Because the
        /// hash is intentionally not rebuilt after deformation, callers must query with a radius
        /// of at least impact radius + maximum cumulative displacement + MaximumGroupExtentMeters,
        /// then perform the exact distance test against current geometry.
        /// </summary>
        internal int Query(
            Vector3 localCenter,
            float conservativeRadiusMeters,
            int[] destinationGroupIds)
        {
            if (destinationGroupIds == null)
            {
                throw new ArgumentNullException(nameof(destinationGroupIds));
            }

            if (destinationGroupIds.Length < groupCount)
            {
                throw new ArgumentException(
                    "The spatial-query buffer must hold every displacement group for fallback.",
                    nameof(destinationGroupIds));
            }

            long startedAt = Stopwatch.GetTimestamp();
            int candidateCount;
            int visitedCellCount = 0;
            bool usedFullScan = false;
            bool usedLinearFallback = false;

            if (!IsFiniteVector(localCenter) ||
                !IsFinite(conservativeRadiusMeters) ||
                conservativeRadiusMeters < 0f)
            {
                candidateCount = CopyAllGroups(destinationGroupIds);
                usedFullScan = true;
            }
            else if (groupCount <= linearFallbackGroupThreshold)
            {
                // The explicit small-mesh threshold and counter make the linear path independently
                // measurable. The caller still performs the exact current-position distance test.
                candidateCount = CopyAllGroups(destinationGroupIds);
                usedLinearFallback = true;
            }
            else if (!TryGetCellRange(
                         localCenter,
                         conservativeRadiusMeters,
                         out CellRange range) ||
                     range.CellCount > maximumCellVisits)
            {
                candidateCount = CopyAllGroups(destinationGroupIds);
                usedFullScan = true;
            }
            else
            {
                candidateCount = QueryCells(in range, destinationGroupIds, out visitedCellCount);
            }

            long elapsedTicks = Stopwatch.GetTimestamp() - startedAt;
            CompleteQuery(
                candidateCount,
                visitedCellCount,
                usedFullScan,
                usedLinearFallback,
                elapsedTicks);
            return candidateCount;
        }

        internal void ResetDiagnostics()
        {
            QueryCount = 0L;
            LastCandidateCount = 0;
            TotalCandidateCount = 0L;
            LastVisitedCellCount = 0;
            TotalVisitedCellCount = 0L;
            FullScanFallbackCount = 0;
            LinearFallbackCount = 0;
            LastUsedFullScanFallback = false;
            LastUsedLinearFallback = false;
            LastQueryStopwatchTicks = 0L;
            TotalQueryStopwatchTicks = 0L;
        }

        private int QueryCells(
            in CellRange range,
            int[] destinationGroupIds,
            out int visitedCellCount)
        {
            int candidateCount = 0;
            visitedCellCount = 0;

            // Long loop variables avoid signed-int wrap at the extreme supported cell indices.
            for (long x = range.MinimumX; x <= range.MaximumX; x++)
            {
                for (long y = range.MinimumY; y <= range.MaximumY; y++)
                {
                    for (long z = range.MinimumZ; z <= range.MaximumZ; z++)
                    {
                        visitedCellCount++;
                        if (!cells.TryGetValue(
                                new CellKey((int)x, (int)y, (int)z),
                                out int[] groups))
                        {
                            continue;
                        }

                        for (int groupOffset = 0; groupOffset < groups.Length; groupOffset++)
                        {
                            destinationGroupIds[candidateCount++] = groups[groupOffset];
                        }
                    }
                }
            }

            return candidateCount;
        }

        private int CopyAllGroups(int[] destinationGroupIds)
        {
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                destinationGroupIds[groupIndex] = groupIndex;
            }

            return groupCount;
        }

        private void CompleteQuery(
            int candidateCount,
            int visitedCellCount,
            bool usedFullScan,
            bool usedLinearFallback,
            long elapsedTicks)
        {
            QueryCount++;
            LastCandidateCount = candidateCount;
            TotalCandidateCount += candidateCount;
            LastVisitedCellCount = visitedCellCount;
            TotalVisitedCellCount += visitedCellCount;
            LastUsedFullScanFallback = usedFullScan;
            LastUsedLinearFallback = usedLinearFallback;
            if (usedFullScan)
            {
                FullScanFallbackCount++;
            }

            if (usedLinearFallback)
            {
                LinearFallbackCount++;
            }

            LastQueryStopwatchTicks = elapsedTicks;
            TotalQueryStopwatchTicks += elapsedTicks;
        }

        private bool TryGetCellRange(
            Vector3 center,
            float radius,
            out CellRange range)
        {
            if (!TryFloorCell(center.x - radius, out int minimumX) ||
                !TryFloorCell(center.y - radius, out int minimumY) ||
                !TryFloorCell(center.z - radius, out int minimumZ) ||
                !TryFloorCell(center.x + radius, out int maximumX) ||
                !TryFloorCell(center.y + radius, out int maximumY) ||
                !TryFloorCell(center.z + radius, out int maximumZ))
            {
                range = default;
                return false;
            }

            range = new CellRange(
                minimumX,
                minimumY,
                minimumZ,
                maximumX,
                maximumY,
                maximumZ);
            return true;
        }

        private bool TryFloorCell(float coordinate, out int cell)
        {
            double scaled = coordinate / cellSizeMeters;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled) ||
                scaled < int.MinValue || scaled > int.MaxValue)
            {
                cell = 0;
                return false;
            }

            cell = (int)Math.Floor(scaled);
            return true;
        }

        private static Dictionary<CellKey, int[]> BuildCells(
            SeamDisplacementMap displacementMap,
            float cellSizeMeters)
        {
            var temporary = new Dictionary<CellKey, List<int>>(displacementMap.GroupCount);
            for (int groupIndex = 0; groupIndex < displacementMap.GroupCount; groupIndex++)
            {
                Vector3 center = displacementMap.GetOriginalCenter(groupIndex);
                var key = new CellKey(
                    FloorCellAtInitialization(center.x, cellSizeMeters),
                    FloorCellAtInitialization(center.y, cellSizeMeters),
                    FloorCellAtInitialization(center.z, cellSizeMeters));
                if (!temporary.TryGetValue(key, out List<int> groups))
                {
                    groups = new List<int>(4);
                    temporary.Add(key, groups);
                }

                groups.Add(groupIndex);
            }

            var result = new Dictionary<CellKey, int[]>(temporary.Count);
            foreach (KeyValuePair<CellKey, List<int>> pair in temporary)
            {
                result.Add(pair.Key, pair.Value.ToArray());
            }

            return result;
        }

        private static int FloorCellAtInitialization(float coordinate, float cellSizeMeters)
        {
            double scaled = coordinate / cellSizeMeters;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled) ||
                scaled < int.MinValue || scaled > int.MaxValue)
            {
                throw new InvalidOperationException(
                    "A displacement group lies outside the supported spatial-grid range.");
            }

            return (int)Math.Floor(scaled);
        }

        private static bool IsFiniteVector(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private readonly struct CellKey : IEquatable<CellKey>
        {
            internal CellKey(int x, int y, int z)
            {
                this.x = x;
                this.y = y;
                this.z = z;
            }

            private readonly int x;
            private readonly int y;
            private readonly int z;

            public bool Equals(CellKey other)
            {
                return x == other.x && y == other.y && z == other.z;
            }

            public override bool Equals(object obj)
            {
                return obj is CellKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = x * 73856093;
                    hash ^= y * 19349663;
                    hash ^= z * 83492791;
                    return hash;
                }
            }
        }

        private readonly struct CellRange
        {
            internal CellRange(
                int minimumX,
                int minimumY,
                int minimumZ,
                int maximumX,
                int maximumY,
                int maximumZ)
            {
                MinimumX = minimumX;
                MinimumY = minimumY;
                MinimumZ = minimumZ;
                MaximumX = maximumX;
                MaximumY = maximumY;
                MaximumZ = maximumZ;

                double xCount = (double)maximumX - minimumX + 1d;
                double yCount = (double)maximumY - minimumY + 1d;
                double zCount = (double)maximumZ - minimumZ + 1d;
                CellCount = xCount * yCount * zCount;
            }

            internal int MinimumX { get; }
            internal int MinimumY { get; }
            internal int MinimumZ { get; }
            internal int MaximumX { get; }
            internal int MaximumY { get; }
            internal int MaximumZ { get; }
            internal double CellCount { get; }
        }
    }
}
