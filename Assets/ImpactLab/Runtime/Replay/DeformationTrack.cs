using System;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Replay
{
    /// <summary>
    /// Compact factual metadata for one accepted deformation notification. The record deliberately
    /// owns no Mesh reference and no vertex array; exact geometry keyframes/deltas are a separate
    /// storage concern.
    /// </summary>
    public readonly struct DeformationPatchRecord
    {
        public DeformationPatchRecord(
            in SimulationTimestamp timestamp,
            ulong replaySequenceId,
            uint stableTargetId,
            uint stableSourceId,
            uint deterministicSeed,
            ImpactKind impactKind,
            int stableEffectId,
            Vector3 worldPointMeters,
            Vector3 displacementDirectionWorld,
            float radiusMeters,
            float depthMeters,
            int affectedVertexCount,
            int contributingImpactCount,
            long geometryGeneration,
            uint stableProjectileId = 0u)
        {
            Timestamp = timestamp;
            ReplaySequenceId = replaySequenceId;
            StableTargetId = stableTargetId;
            StableProjectileId = stableProjectileId;
            StableSourceId = stableSourceId;
            DeterministicSeed = deterministicSeed;
            Kind = impactKind;
            StableEffectId = stableEffectId;
            WorldPointMeters = worldPointMeters;
            DisplacementDirectionWorld = displacementDirectionWorld;
            RadiusMeters = radiusMeters;
            DepthMeters = depthMeters;
            AffectedVertexCount = affectedVertexCount;
            ContributingImpactCount = contributingImpactCount;
            GeometryGeneration = geometryGeneration;
        }

        public SimulationTimestamp Timestamp { get; }

        /// <summary>
        /// Session-local total order assigned by the recorder. It remains distinct from the
        /// source clock sequence because several derived records may share one clock timestamp.
        /// </summary>
        public ulong ReplaySequenceId { get; }

        public uint StableTargetId { get; }

        /// <summary>
        /// Session-local projectile ID when the deformation originated from a tracked projectile;
        /// zero identifies an authored/non-projectile source route.
        /// </summary>
        public uint StableProjectileId { get; }

        public uint StableSourceId { get; }

        public uint DeterministicSeed { get; }

        public ImpactKind Kind { get; }

        public int StableEffectId { get; }

        public Vector3 WorldPointMeters { get; }

        public Vector3 DisplacementDirectionWorld { get; }

        public float RadiusMeters { get; }

        public float DepthMeters { get; }

        public int AffectedVertexCount { get; }

        public int ContributingImpactCount { get; }

        public long GeometryGeneration { get; }

        public bool IsValid =>
            Timestamp.IsClockIssued &&
            ReplaySequenceId != 0UL &&
            StableTargetId != 0u &&
            StableSourceId != 0u &&
            DeterministicSeed != 0u &&
            Kind >= ImpactKind.Bullet &&
            Kind <= ImpactKind.Debug &&
            StableEffectId > 0 &&
            IsFinite(WorldPointMeters) &&
            IsFiniteNonZero(DisplacementDirectionWorld) &&
            IsFinitePositive(RadiusMeters) &&
            IsFinitePositive(DepthMeters) &&
            AffectedVertexCount > 0 &&
            ContributingImpactCount > 0 &&
            GeometryGeneration > 0L;

        public static bool TryCreate(
            in ImpactEffectEvent sourceEvent,
            ulong replaySequenceId,
            uint stableSourceId,
            long geometryGeneration,
            out DeformationPatchRecord record)
        {
            return TryCreate(
                in sourceEvent,
                replaySequenceId,
                0u,
                stableSourceId,
                geometryGeneration,
                out record);
        }

        public static bool TryCreate(
            in ImpactEffectEvent sourceEvent,
            ulong replaySequenceId,
            uint stableProjectileId,
            uint stableSourceId,
            long geometryGeneration,
            out DeformationPatchRecord record)
        {
            record = new DeformationPatchRecord(
                sourceEvent.Timestamp,
                replaySequenceId,
                sourceEvent.TargetId,
                stableSourceId,
                sourceEvent.Timestamp.DeterministicSeed,
                sourceEvent.Kind,
                sourceEvent.StableEffectId,
                sourceEvent.WorldPointMeters,
                sourceEvent.DisplacementDirectionWorld,
                sourceEvent.ResponseRadiusMeters,
                sourceEvent.ResponseDepthMeters,
                sourceEvent.AffectedVertexCount,
                sourceEvent.ContributingImpactCount,
                geometryGeneration,
                stableProjectileId);
            if (sourceEvent.IsValid && record.IsValid)
            {
                return true;
            }

            record = default;
            return false;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) &&
                   IsFinite(value.y) &&
                   IsFinite(value.z);
        }

        private static bool IsFiniteNonZero(Vector3 value)
        {
            return IsFinite(value) &&
                   value.sqrMagnitude > 0.000000000001f;
        }

        private static bool IsFinitePositive(float value)
        {
            return IsFinite(value) && value > 0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public enum DeformationTrackAppendStatus
    {
        Appended = 0,
        InvalidRecord = 1,
        // Retained for numeric compatibility with the initial Stage 25 contract. Sorted insertion
        // no longer rejects a valid record merely because it arrived late.
        OutOfOrder = 2,
        Duplicate = 3,
        OutsideRetainedHistory = 4,
        CapacityRejected = 5
    }

    /// <summary>
    /// Allocation-free diagnostics for the currently allocated deformation history storage.
    /// Byte values describe compact managed payload and intentionally exclude runtime-specific
    /// array/object headers.
    /// </summary>
    public readonly struct DeformationTrackMemoryCounters
    {
        internal DeformationTrackMemoryCounters(
            int recordCount,
            int allocatedCapacity,
            int maximumRecordCount,
            int highWatermark,
            long estimatedUsedPayloadBytes,
            long estimatedAllocatedPayloadBytes,
            long appendedRecordCount,
            long droppedRecordCount,
            long historyEvictionCount,
            long capacityEvictionCount,
            long rejectedRecordCount,
            long duplicateRecordCount,
            long outsideRetainedHistoryRejectedCount,
            long capacityRejectedRecordCount,
            long clearedRecordCount,
            int growthCount)
        {
            RecordCount = recordCount;
            AllocatedCapacity = allocatedCapacity;
            MaximumRecordCount = maximumRecordCount;
            HighWatermark = highWatermark;
            EstimatedUsedPayloadBytes = estimatedUsedPayloadBytes;
            EstimatedAllocatedPayloadBytes = estimatedAllocatedPayloadBytes;
            AppendedRecordCount = appendedRecordCount;
            DroppedRecordCount = droppedRecordCount;
            HistoryEvictionCount = historyEvictionCount;
            CapacityEvictionCount = capacityEvictionCount;
            RejectedRecordCount = rejectedRecordCount;
            DuplicateRecordCount = duplicateRecordCount;
            OutsideRetainedHistoryRejectedCount =
                outsideRetainedHistoryRejectedCount;
            CapacityRejectedRecordCount = capacityRejectedRecordCount;
            ClearedRecordCount = clearedRecordCount;
            GrowthCount = growthCount;
        }

        public int RecordCount { get; }

        public int AllocatedCapacity { get; }

        public int MaximumRecordCount { get; }

        public int HighWatermark { get; }

        public long EstimatedUsedPayloadBytes { get; }

        public long EstimatedAllocatedPayloadBytes { get; }

        public long AppendedRecordCount { get; }

        public long DroppedRecordCount { get; }

        public long HistoryEvictionCount { get; }

        public long CapacityEvictionCount { get; }

        public long RejectedRecordCount { get; }

        public long DuplicateRecordCount { get; }

        public long OutsideRetainedHistoryRejectedCount { get; }

        public long CapacityRejectedRecordCount { get; }

        public long ClearedRecordCount { get; }

        public int GrowthCount { get; }
    }

    /// <summary>
    /// Chronological bounded history for deformation metadata. Storage grows geometrically up to
    /// the configured hard record limit, then behaves as a ring. Clear retains that allocation so
    /// pooled tracks can be reused without another warm-up allocation.
    /// </summary>
    public sealed class DeformationTrack
    {
        public const double DefaultHistorySeconds = 25d;
        public const double MaximumHistorySeconds = 30d;
        public const int DefaultInitialCapacity = 64;
        public const int DefaultMaximumRecordCount = 4096;
        public const int AbsoluteMaximumRecordCount = 65536;

        // Sequential field layout remains 112 bytes on the supported managed runtime: the
        // projectile uint occupies the former four-byte alignment gap before GeometryGeneration.
        // This explicit estimate keeps diagnostics deterministic and avoids reflection/boxing.
        public const int EstimatedRecordPayloadBytes = 112;

        private readonly double historySeconds;
        private readonly int maximumRecordCount;
        private DeformationPatchRecord[] records;
        private int oldestIndex;
        private int recordCount;
        private int highWatermark;
        private long appendedRecordCount;
        private long historyEvictionCount;
        private long capacityEvictionCount;
        private long rejectedRecordCount;
        private long duplicateRecordCount;
        private long outsideRetainedHistoryRejectedCount;
        private long capacityRejectedRecordCount;
        private long clearedRecordCount;
        private int growthCount;

        public DeformationTrack()
            : this(
                DefaultHistorySeconds,
                DefaultMaximumRecordCount,
                DefaultInitialCapacity)
        {
        }

        public DeformationTrack(
            double configuredHistorySeconds,
            int configuredMaximumRecordCount,
            int initialCapacity = DefaultInitialCapacity)
        {
            if (double.IsNaN(configuredHistorySeconds) ||
                double.IsInfinity(configuredHistorySeconds) ||
                configuredHistorySeconds <= 0d ||
                configuredHistorySeconds > MaximumHistorySeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(configuredHistorySeconds));
            }

            if (configuredMaximumRecordCount < 1 ||
                configuredMaximumRecordCount > AbsoluteMaximumRecordCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(configuredMaximumRecordCount));
            }

            if (initialCapacity < 1 ||
                initialCapacity > configuredMaximumRecordCount)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            }

            historySeconds = configuredHistorySeconds;
            maximumRecordCount = configuredMaximumRecordCount;
            records = new DeformationPatchRecord[initialCapacity];
        }

        public double HistorySeconds => historySeconds;

        public int MaximumRecordCount => maximumRecordCount;

        public int Count => recordCount;

        public int Capacity => records.Length;

        public long AppendedRecordCount => appendedRecordCount;

        public long HistoryEvictionCount => historyEvictionCount;

        public long CapacityEvictionCount => capacityEvictionCount;

        public long DroppedRecordCount =>
            historyEvictionCount + capacityEvictionCount;

        public long RejectedRecordCount => rejectedRecordCount;

        public long DuplicateRecordCount => duplicateRecordCount;

        public long OutsideRetainedHistoryRejectedCount =>
            outsideRetainedHistoryRejectedCount;

        public long CapacityRejectedRecordCount =>
            capacityRejectedRecordCount;

        public long ClearedRecordCount => clearedRecordCount;

        public int GrowthCount => growthCount;

        public int HighWatermark => highWatermark;

        public long EstimatedUsedPayloadBytes =>
            (long)recordCount * EstimatedRecordPayloadBytes;

        public long EstimatedAllocatedPayloadBytes =>
            (long)records.Length * EstimatedRecordPayloadBytes;

        public double OldestTimeSeconds =>
            recordCount > 0
                ? records[oldestIndex].Timestamp.TimeSeconds
                : 0d;

        public double NewestTimeSeconds =>
            recordCount > 0
                ? GetRecordUnchecked(recordCount - 1).Timestamp.TimeSeconds
                : 0d;

        public DeformationTrackMemoryCounters MemoryCounters =>
            new DeformationTrackMemoryCounters(
                recordCount,
                records.Length,
                maximumRecordCount,
                highWatermark,
                EstimatedUsedPayloadBytes,
                EstimatedAllocatedPayloadBytes,
                appendedRecordCount,
                DroppedRecordCount,
                historyEvictionCount,
                capacityEvictionCount,
                rejectedRecordCount,
                duplicateRecordCount,
                outsideRetainedHistoryRejectedCount,
                capacityRejectedRecordCount,
                clearedRecordCount,
                growthCount);

        public DeformationPatchRecord this[int index]
        {
            get
            {
                if (index < 0 || index >= recordCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return GetRecordUnchecked(index);
            }
        }

        internal bool TryAppend(in DeformationPatchRecord record)
        {
            return TryAppend(in record, out _);
        }

        internal bool TryAppend(
            in DeformationPatchRecord record,
            out DeformationTrackAppendStatus status)
        {
            if (!record.IsValid)
            {
                rejectedRecordCount++;
                status = DeformationTrackAppendStatus.InvalidRecord;
                return false;
            }

            int insertionIndex =
                FindInsertionIndex(in record, out bool isDuplicate);
            if (isDuplicate)
            {
                rejectedRecordCount++;
                duplicateRecordCount++;
                status = DeformationTrackAppendStatus.Duplicate;
                return false;
            }

            double newestTimeSeconds = record.Timestamp.TimeSeconds;
            if (recordCount > 0)
            {
                newestTimeSeconds = Math.Max(
                    newestTimeSeconds,
                    GetRecordUnchecked(recordCount - 1)
                        .Timestamp.TimeSeconds);
            }

            double oldestAllowedTime =
                newestTimeSeconds - historySeconds;
            if (record.Timestamp.TimeSeconds < oldestAllowedTime)
            {
                rejectedRecordCount++;
                outsideRetainedHistoryRejectedCount++;
                status =
                    DeformationTrackAppendStatus.OutsideRetainedHistory;
                return false;
            }

            EvictExpired(newestTimeSeconds);
            if (recordCount >= maximumRecordCount)
            {
                DeformationPatchRecord oldest =
                    GetRecordUnchecked(0);
                if (CompareChronological(in record, in oldest) < 0)
                {
                    rejectedRecordCount++;
                    capacityRejectedRecordCount++;
                    status = DeformationTrackAppendStatus.CapacityRejected;
                    return false;
                }

                RemoveOldest();
                capacityEvictionCount++;
            }

            EnsureCapacity(recordCount + 1);
            insertionIndex =
                FindInsertionIndex(in record, out isDuplicate);
            for (int index = recordCount;
                 index > insertionIndex;
                 index--)
            {
                SetRecordUnchecked(
                    index,
                    GetRecordUnchecked(index - 1));
            }

            SetRecordUnchecked(insertionIndex, record);
            recordCount++;
            appendedRecordCount++;
            if (recordCount > highWatermark)
            {
                highWatermark = recordCount;
            }

            status = DeformationTrackAppendStatus.Appended;
            return true;
        }

        public bool TryGetRecord(
            int chronologicalIndex,
            out DeformationPatchRecord record)
        {
            if (chronologicalIndex < 0 ||
                chronologicalIndex >= recordCount)
            {
                record = default;
                return false;
            }

            record = GetRecordUnchecked(chronologicalIndex);
            return true;
        }

        /// <summary>
        /// Removes active records while preserving the allocated array and lifetime diagnostics.
        /// </summary>
        internal void Clear()
        {
            int countToClear = recordCount;
            for (int index = 0; index < countToClear; index++)
            {
                int physicalIndex =
                    (oldestIndex + index) % records.Length;
                records[physicalIndex] = default;
            }

            oldestIndex = 0;
            recordCount = 0;
            clearedRecordCount += countToClear;
        }

        /// <summary>
        /// Pool-reuse boundary: retains capacity but starts fresh lifetime diagnostics.
        /// </summary>
        internal void ResetForReuse()
        {
            Clear();
            highWatermark = 0;
            appendedRecordCount = 0L;
            historyEvictionCount = 0L;
            capacityEvictionCount = 0L;
            rejectedRecordCount = 0L;
            duplicateRecordCount = 0L;
            outsideRetainedHistoryRejectedCount = 0L;
            capacityRejectedRecordCount = 0L;
            clearedRecordCount = 0L;
            growthCount = 0;
        }

        private void EvictExpired(double newestTimeSeconds)
        {
            double oldestAllowedTime =
                newestTimeSeconds - historySeconds;
            while (recordCount > 0 &&
                   records[oldestIndex].Timestamp.TimeSeconds <
                   oldestAllowedTime)
            {
                RemoveOldest();
                historyEvictionCount++;
            }
        }

        private void RemoveOldest()
        {
            if (recordCount <= 0)
            {
                return;
            }

            records[oldestIndex] = default;
            oldestIndex = (oldestIndex + 1) % records.Length;
            recordCount--;
            if (recordCount == 0)
            {
                oldestIndex = 0;
            }
        }

        private void EnsureCapacity(int requiredCapacity)
        {
            if (requiredCapacity <= records.Length)
            {
                return;
            }

            int newCapacity = records.Length;
            while (newCapacity < requiredCapacity &&
                   newCapacity < maximumRecordCount)
            {
                int doubled = newCapacity <= maximumRecordCount / 2
                    ? newCapacity * 2
                    : maximumRecordCount;
                newCapacity = Math.Min(doubled, maximumRecordCount);
            }

            var grown = new DeformationPatchRecord[newCapacity];
            int firstCopyCount =
                Math.Min(recordCount, records.Length - oldestIndex);
            if (firstCopyCount > 0)
            {
                Array.Copy(
                    records,
                    oldestIndex,
                    grown,
                    0,
                    firstCopyCount);
            }

            int remaining = recordCount - firstCopyCount;
            if (remaining > 0)
            {
                Array.Copy(
                    records,
                    0,
                    grown,
                    firstCopyCount,
                    remaining);
            }

            records = grown;
            oldestIndex = 0;
            growthCount++;
        }

        private DeformationPatchRecord GetRecordUnchecked(
            int chronologicalIndex)
        {
            int physicalIndex =
                (oldestIndex + chronologicalIndex) % records.Length;
            return records[physicalIndex];
        }

        private void SetRecordUnchecked(
            int chronologicalIndex,
            in DeformationPatchRecord record)
        {
            int physicalIndex =
                (oldestIndex + chronologicalIndex) % records.Length;
            records[physicalIndex] = record;
        }

        private int FindInsertionIndex(
            in DeformationPatchRecord record,
            out bool isDuplicate)
        {
            int low = 0;
            int high = recordCount;
            while (low < high)
            {
                int middle = low + ((high - low) >> 1);
                DeformationPatchRecord candidate =
                    GetRecordUnchecked(middle);
                if (CompareChronological(in candidate, in record) < 0)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            isDuplicate =
                low < recordCount &&
                CompareChronological(
                    in record,
                    in records[
                        (oldestIndex + low) % records.Length]) == 0;
            return low;
        }

        private static int CompareChronological(
            in DeformationPatchRecord left,
            in DeformationPatchRecord right)
        {
            int timeComparison =
                left.Timestamp.TimeSeconds.CompareTo(
                    right.Timestamp.TimeSeconds);
            if (timeComparison != 0)
            {
                return timeComparison;
            }

            int sequenceComparison =
                left.ReplaySequenceId.CompareTo(
                    right.ReplaySequenceId);
            if (sequenceComparison != 0)
            {
                return sequenceComparison;
            }

            return 0;
        }
    }
}
