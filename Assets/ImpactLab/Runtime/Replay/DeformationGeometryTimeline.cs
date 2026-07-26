using System;
using ImpactLab.Deformation;
using UnityEngine;

namespace ImpactLab.Replay
{
    public readonly struct DeformationGeometryMemoryCounters
    {
        internal DeformationGeometryMemoryCounters(
            int trackCount,
            int patchCount,
            int checkpointCount,
            long estimatedPayloadBytes,
            long memoryBudgetBytes,
            long historyEvictionCount,
            long budgetEvictionCount,
            long rejectedPatchCount)
        {
            TrackCount = trackCount;
            PatchCount = patchCount;
            CheckpointCount = checkpointCount;
            EstimatedPayloadBytes = estimatedPayloadBytes;
            MemoryBudgetBytes = memoryBudgetBytes;
            HistoryEvictionCount = historyEvictionCount;
            BudgetEvictionCount = budgetEvictionCount;
            RejectedPatchCount = rejectedPatchCount;
        }

        public int TrackCount { get; }

        public int PatchCount { get; }

        public int CheckpointCount { get; }

        public long EstimatedPayloadBytes { get; }

        public long MemoryBudgetBytes { get; }

        public long HistoryEvictionCount { get; }

        public long BudgetEvictionCount { get; }

        public long RejectedPatchCount { get; }

        public bool IsWithinBudget => EstimatedPayloadBytes <= MemoryBudgetBytes;
    }

    /// <summary>
    /// Per-target ordered geometry deltas plus absolute seek anchors. Other targets commute, so a
    /// global seek may choose the nearest checkpoint independently for each stable target.
    /// </summary>
    public sealed class DeformationGeometryTrack
    {
        internal const int DefaultCheckpointInterval = 16;
        internal const int DefaultMaximumPatches = 256;
        internal const int DefaultMaximumCheckpoints = 8;

        private readonly uint stableTargetId;
        private readonly string geometryFingerprint;
        private readonly int meshVertexCount;
        private readonly int checkpointInterval;
        private readonly int maximumPatches;
        private readonly int maximumCheckpoints;
        private DeformationPatch[] patches;
        private ReplayCheckpoint[] checkpoints;
        private int patchCount;
        private int checkpointCount;
        private int patchesSinceLastCheckpoint;
        private ReplayCheckpoint baseCheckpoint;
        private long historyEvictionCount;

        internal DeformationGeometryTrack(
            uint targetId,
            string fingerprint,
            int vertexCount,
            ReplayCheckpoint initialCheckpoint,
            int configuredCheckpointInterval = DefaultCheckpointInterval,
            int configuredMaximumPatches = DefaultMaximumPatches,
            int configuredMaximumCheckpoints = DefaultMaximumCheckpoints)
        {
            if (targetId == 0u ||
                string.IsNullOrEmpty(fingerprint) ||
                vertexCount < 1 ||
                initialCheckpoint == null ||
                initialCheckpoint.StableTargetId != targetId ||
                initialCheckpoint.VertexCount != vertexCount ||
                configuredCheckpointInterval < 1 ||
                configuredMaximumPatches < 1 ||
                configuredMaximumCheckpoints < 1)
            {
                throw new ArgumentException(
                    "Geometry track configuration is invalid.");
            }

            stableTargetId = targetId;
            geometryFingerprint = fingerprint;
            meshVertexCount = vertexCount;
            baseCheckpoint = initialCheckpoint;
            checkpointInterval = configuredCheckpointInterval;
            maximumPatches = configuredMaximumPatches;
            maximumCheckpoints = configuredMaximumCheckpoints;
            patches = new DeformationPatch[
                Math.Min(8, configuredMaximumPatches)];
            checkpoints = new ReplayCheckpoint[
                Math.Min(2, configuredMaximumCheckpoints)];
        }

        public uint StableTargetId => stableTargetId;

        public string GeometryFingerprint => geometryFingerprint;

        public int MeshVertexCount => meshVertexCount;

        public int PatchCount => patchCount;

        public int CheckpointCount => checkpointCount + 1;

        public ReplayCheckpoint BaseCheckpoint => baseCheckpoint;

        public double OldestTimeSeconds => baseCheckpoint.TimeSeconds;

        public double NewestTimeSeconds =>
            patchCount > 0
                ? patches[patchCount - 1].Timestamp.TimeSeconds
                : baseCheckpoint.TimeSeconds;

        public long HistoryEvictionCount => historyEvictionCount;

        public long EstimatedPayloadBytes
        {
            get
            {
                long bytes = baseCheckpoint.EstimatedPayloadBytes;
                for (int index = 0; index < patchCount; index++)
                {
                    bytes += patches[index].EstimatedPayloadBytes;
                }

                for (int index = 0; index < checkpointCount; index++)
                {
                    bytes += checkpoints[index].EstimatedPayloadBytes;
                }

                return bytes;
            }
        }

        public bool TryGetPatch(int chronologicalIndex, out DeformationPatch patch)
        {
            if (chronologicalIndex < 0 || chronologicalIndex >= patchCount)
            {
                patch = null;
                return false;
            }

            patch = patches[chronologicalIndex];
            return patch != null;
        }

        public bool TryGetCheckpoint(
            int chronologicalIndex,
            out ReplayCheckpoint checkpoint)
        {
            if (chronologicalIndex == 0)
            {
                checkpoint = baseCheckpoint;
                return true;
            }

            int auxiliaryIndex = chronologicalIndex - 1;
            if (auxiliaryIndex < 0 || auxiliaryIndex >= checkpointCount)
            {
                checkpoint = null;
                return false;
            }

            checkpoint = checkpoints[auxiliaryIndex];
            return checkpoint != null;
        }

        public int FindPatchCountAt(double timeSeconds)
        {
            int low = 0;
            int high = patchCount;
            while (low < high)
            {
                int middle = low + ((high - low) >> 1);
                if (patches[middle].Timestamp.TimeSeconds <= timeSeconds)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        internal ReplayCheckpoint FindNearestCheckpoint(int desiredPatchCount)
        {
            ReplayCheckpoint nearest = baseCheckpoint;
            int nearestDistance = Math.Abs(
                desiredPatchCount - baseCheckpoint.AppliedPatchCount);
            for (int index = 0; index < checkpointCount; index++)
            {
                ReplayCheckpoint candidate = checkpoints[index];
                int distance = Math.Abs(
                    desiredPatchCount - candidate.AppliedPatchCount);
                if (distance < nearestDistance ||
                    (distance == nearestDistance &&
                     candidate.AppliedPatchCount <
                     nearest.AppliedPatchCount))
                {
                    nearest = candidate;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        internal bool Append(
            DeformationPatch patch,
            DeformableMesh target)
        {
            if (patch == null ||
                target == null ||
                patch.StableTargetId != stableTargetId ||
                patch.MeshVertexCount != meshVertexCount ||
                !string.Equals(
                    patch.GeometryFingerprint,
                    geometryFingerprint,
                    StringComparison.Ordinal) ||
                patch.MeshHashBefore !=
                (patchCount > 0
                    ? patches[patchCount - 1].MeshHashAfter
                    : baseCheckpoint.MeshHash) ||
                (patchCount > 0 &&
                 Compare(
                     patches[patchCount - 1],
                     patch) >= 0))
            {
                return false;
            }

            if (patchCount >= maximumPatches)
            {
                PromoteBase(1);
            }

            EnsurePatchCapacity(patchCount + 1);
            patches[patchCount++] = patch;
            patchesSinceLastCheckpoint++;
            if (patchesSinceLastCheckpoint >=
                checkpointInterval)
            {
                CaptureCheckpoint(target);
                patchesSinceLastCheckpoint = 0;
            }

            return true;
        }

        internal int PruneBefore(double minimumTimeSeconds)
        {
            int removeCount = 0;
            while (removeCount < patchCount &&
                   patches[removeCount].Timestamp.TimeSeconds <
                   minimumTimeSeconds)
            {
                removeCount++;
            }

            if (removeCount > 0)
            {
                PromoteBase(removeCount);
            }

            return removeCount;
        }

        internal bool PromoteOldestForBudget()
        {
            if (patchCount <= 0)
            {
                return false;
            }

            PromoteBase(1);
            return true;
        }

        internal bool DropOldestAuxiliaryCheckpoint()
        {
            if (checkpointCount <= 0)
            {
                return false;
            }

            for (int index = 1; index < checkpointCount; index++)
            {
                checkpoints[index - 1] = checkpoints[index];
            }

            checkpoints[--checkpointCount] = null;
            return true;
        }

        private void PromoteBase(int removeCount)
        {
            removeCount = Math.Min(removeCount, patchCount);
            if (removeCount <= 0)
            {
                return;
            }

            var promotedPositions =
                (Vector3[])baseCheckpoint.PositionsUnsafe.Clone();
            DeformationPatch lastRemoved = null;
            for (int patchIndex = 0;
                 patchIndex < removeCount;
                 patchIndex++)
            {
                DeformationPatch patch = patches[patchIndex];
                for (int vertexIndex = 0;
                     vertexIndex < patch.VertexCount;
                     vertexIndex++)
                {
                    promotedPositions[patch.GetVertexIndex(vertexIndex)] =
                        patch.GetAfterPosition(vertexIndex);
                }

                lastRemoved = patch;
            }

            if (lastRemoved == null ||
                !ReplayCheckpoint.TryCreate(
                    lastRemoved.SessionId,
                    stableTargetId,
                    geometryFingerprint,
                    lastRemoved.Timestamp.TimeSeconds,
                    lastRemoved.SequenceId,
                    0,
                    promotedPositions,
                    promotedPositions.Length,
                    out ReplayCheckpoint promoted))
            {
                throw new InvalidOperationException(
                    "A retained replay base checkpoint could not be promoted.");
            }

            baseCheckpoint = promoted;
            int remaining = patchCount - removeCount;
            if (remaining > 0)
            {
                Array.Copy(
                    patches,
                    removeCount,
                    patches,
                    0,
                    remaining);
            }

            Array.Clear(patches, remaining, removeCount);
            patchCount = remaining;
            historyEvictionCount += removeCount;

            int writeIndex = 0;
            for (int checkpointIndex = 0;
                 checkpointIndex < checkpointCount;
                 checkpointIndex++)
            {
                ReplayCheckpoint checkpoint = checkpoints[checkpointIndex];
                int adjustedCount =
                    checkpoint.AppliedPatchCount - removeCount;
                if (adjustedCount <= 0)
                {
                    checkpoints[checkpointIndex] = null;
                    continue;
                }

                checkpoints[writeIndex++] =
                    checkpoint.WithAppliedPatchCount(adjustedCount);
            }

            for (int index = writeIndex;
                 index < checkpointCount;
                 index++)
            {
                checkpoints[index] = null;
            }

            checkpointCount = writeIndex;
        }

        private void CaptureCheckpoint(DeformableMesh target)
        {
            var positions = new Vector3[meshVertexCount];
            if (!target.TryCopyReplayPositions(positions) ||
                !ReplayCheckpoint.TryCreate(
                    patches[patchCount - 1].SessionId,
                    stableTargetId,
                    geometryFingerprint,
                    patches[patchCount - 1].Timestamp.TimeSeconds,
                    patches[patchCount - 1].SequenceId,
                    patchCount,
                    positions,
                    positions.Length,
                    out ReplayCheckpoint checkpoint))
            {
                return;
            }

            if (checkpointCount >= maximumCheckpoints)
            {
                DropOldestAuxiliaryCheckpoint();
            }

            EnsureCheckpointCapacity(checkpointCount + 1);
            checkpoints[checkpointCount++] = checkpoint;
        }

        private void EnsurePatchCapacity(int required)
        {
            if (required <= patches.Length)
            {
                return;
            }

            int next = Math.Min(
                maximumPatches,
                Math.Max(required, patches.Length * 2));
            Array.Resize(ref patches, next);
        }

        private void EnsureCheckpointCapacity(int required)
        {
            if (required <= checkpoints.Length)
            {
                return;
            }

            int next = Math.Min(
                maximumCheckpoints,
                Math.Max(required, checkpoints.Length * 2));
            Array.Resize(ref checkpoints, next);
        }

        private static int Compare(
            DeformationPatch left,
            DeformationPatch right)
        {
            int time = left.Timestamp.TimeSeconds.CompareTo(
                right.Timestamp.TimeSeconds);
            return time != 0
                ? time
                : left.SequenceId.CompareTo(right.SequenceId);
        }
    }

    /// <summary>
    /// Session-owned bounded geometry history. Payload pressure advances target base checkpoints
    /// instead of retaining an unbounded list of vertex arrays.
    /// </summary>
    public sealed class DeformationGeometryTimeline
    {
        public const int DefaultMaximumTrackCount = 128;
        public const int MinimumMemoryBudgetMiB = 4;
        public const int MaximumMemoryBudgetMiB = 64;

        private readonly double historySeconds;
        private readonly long memoryBudgetBytes;
        private readonly DeformationGeometryTrack[] tracks;
        private int trackCount;
        private uint sessionId;
        private double sessionStartTimeSeconds;
        private ulong nextSequenceId;
        private double newestTimeSeconds;
        private long historyEvictionCount;
        private long budgetEvictionCount;
        private long rejectedPatchCount;

        public DeformationGeometryTimeline(
            double configuredHistorySeconds,
            int memoryBudgetMiB,
            int maximumTrackCount = DefaultMaximumTrackCount)
        {
            if (double.IsNaN(configuredHistorySeconds) ||
                double.IsInfinity(configuredHistorySeconds) ||
                configuredHistorySeconds <= 0d ||
                configuredHistorySeconds >
                DeformationTrack.MaximumHistorySeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(configuredHistorySeconds));
            }

            if (memoryBudgetMiB < MinimumMemoryBudgetMiB ||
                memoryBudgetMiB > MaximumMemoryBudgetMiB)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(memoryBudgetMiB));
            }

            if (maximumTrackCount < 1 ||
                maximumTrackCount > DefaultMaximumTrackCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumTrackCount));
            }

            historySeconds = configuredHistorySeconds;
            memoryBudgetBytes = (long)memoryBudgetMiB * 1024L * 1024L;
            tracks = new DeformationGeometryTrack[maximumTrackCount];
        }

        public uint SessionId => sessionId;

        public double HistorySeconds => historySeconds;

        public long MemoryBudgetBytes => memoryBudgetBytes;

        public int TrackCount => trackCount;

        public int PatchCount
        {
            get
            {
                int count = 0;
                for (int index = 0; index < trackCount; index++)
                {
                    count += tracks[index].PatchCount;
                }

                return count;
            }
        }

        public int CheckpointCount
        {
            get
            {
                int count = 0;
                for (int index = 0; index < trackCount; index++)
                {
                    count += tracks[index].CheckpointCount;
                }

                return count;
            }
        }

        public double OldestTimeSeconds
        {
            get
            {
                double oldest = sessionStartTimeSeconds;
                bool found = false;
                for (int index = 0; index < trackCount; index++)
                {
                    double candidate = tracks[index].OldestTimeSeconds;
                    if (!found || candidate > oldest)
                    {
                        oldest = candidate;
                        found = true;
                    }
                }

                return found ? oldest : sessionStartTimeSeconds;
            }
        }

        public double NewestTimeSeconds =>
            trackCount > 0 ? newestTimeSeconds : sessionStartTimeSeconds;

        public long EstimatedPayloadBytes
        {
            get
            {
                long bytes = 0L;
                for (int index = 0; index < trackCount; index++)
                {
                    bytes += tracks[index].EstimatedPayloadBytes;
                }

                return bytes;
            }
        }

        public DeformationGeometryMemoryCounters MemoryCounters =>
            new DeformationGeometryMemoryCounters(
                trackCount,
                PatchCount,
                CheckpointCount,
                EstimatedPayloadBytes,
                memoryBudgetBytes,
                historyEvictionCount,
                budgetEvictionCount,
                rejectedPatchCount);

        internal bool BeginSession(
            uint newSessionId,
            double startTimeSeconds)
        {
            if (newSessionId == 0u ||
                double.IsNaN(startTimeSeconds) ||
                double.IsInfinity(startTimeSeconds) ||
                startTimeSeconds < 0d)
            {
                return false;
            }

            Array.Clear(tracks, 0, trackCount);
            trackCount = 0;
            sessionId = newSessionId;
            sessionStartTimeSeconds = startTimeSeconds;
            newestTimeSeconds = startTimeSeconds;
            nextSequenceId = 0UL;
            historyEvictionCount = 0L;
            budgetEvictionCount = 0L;
            rejectedPatchCount = 0L;
            return true;
        }

        public bool TryGetTrack(
            uint stableTargetId,
            out DeformationGeometryTrack track)
        {
            int index = FindTrackIndex(stableTargetId);
            track = index >= 0 ? tracks[index] : null;
            return track != null;
        }

        public bool TryGetTrackAt(
            int stableOrderIndex,
            out DeformationGeometryTrack track)
        {
            if (stableOrderIndex < 0 ||
                stableOrderIndex >= trackCount)
            {
                track = null;
                return false;
            }

            track = tracks[stableOrderIndex];
            return track != null;
        }

        internal bool TryAppendCapture(
            in DeformationPatchCapture capture,
            DeformableMesh target,
            out DeformationPatch patch)
        {
            patch = null;
            if (sessionId == 0u ||
                !capture.IsValid ||
                target == null ||
                target.StableTargetId != capture.StableTargetId ||
                nextSequenceId == ulong.MaxValue)
            {
                rejectedPatchCount++;
                return false;
            }

            ulong candidateSequence = nextSequenceId + 1UL;
            if (!DeformationPatch.TryCreate(
                    sessionId,
                    candidateSequence,
                    in capture,
                    out patch))
            {
                rejectedPatchCount++;
                return false;
            }

            DeformationGeometryTrack track =
                FindOrCreateTrack(patch, target);
            if (track == null || !track.Append(patch, target))
            {
                patch = null;
                rejectedPatchCount++;
                return false;
            }

            nextSequenceId = candidateSequence;
            newestTimeSeconds = Math.Max(
                newestTimeSeconds,
                patch.Timestamp.TimeSeconds);
            PruneHistory();
            EnforceBudget();
            return true;
        }

        private DeformationGeometryTrack FindOrCreateTrack(
            DeformationPatch patch,
            DeformableMesh target)
        {
            int existingIndex = FindTrackIndex(patch.StableTargetId);
            if (existingIndex >= 0)
            {
                return tracks[existingIndex];
            }

            if (trackCount >= tracks.Length)
            {
                return null;
            }

            var initialPositions = new Vector3[patch.MeshVertexCount];
            if (!target.TryCopyReplayPositions(initialPositions))
            {
                return null;
            }

            for (int index = 0; index < patch.VertexCount; index++)
            {
                initialPositions[patch.GetVertexIndex(index)] =
                    patch.GetBeforePosition(index);
            }

            if (!ReplayCheckpoint.TryCreate(
                    sessionId,
                    patch.StableTargetId,
                    patch.GeometryFingerprint,
                    sessionStartTimeSeconds,
                    0UL,
                    0,
                    initialPositions,
                    initialPositions.Length,
                    out ReplayCheckpoint initialCheckpoint))
            {
                return null;
            }

            var created = new DeformationGeometryTrack(
                patch.StableTargetId,
                patch.GeometryFingerprint,
                patch.MeshVertexCount,
                initialCheckpoint);
            int insertionIndex = 0;
            while (insertionIndex < trackCount &&
                   tracks[insertionIndex].StableTargetId <
                   patch.StableTargetId)
            {
                insertionIndex++;
            }

            int moveCount = trackCount - insertionIndex;
            if (moveCount > 0)
            {
                Array.Copy(
                    tracks,
                    insertionIndex,
                    tracks,
                    insertionIndex + 1,
                    moveCount);
            }

            tracks[insertionIndex] = created;
            trackCount++;
            return created;
        }

        private void PruneHistory()
        {
            double minimumTime = newestTimeSeconds - historySeconds;
            for (int index = 0; index < trackCount; index++)
            {
                int removed = tracks[index].PruneBefore(minimumTime);
                historyEvictionCount += removed;
            }
        }

        private void EnforceBudget()
        {
            int guard = 0;
            while (EstimatedPayloadBytes > memoryBudgetBytes &&
                   guard++ < 131072)
            {
                int checkpointTrack = FindOldestAuxiliaryCheckpointTrack();
                if (checkpointTrack >= 0 &&
                    tracks[checkpointTrack].DropOldestAuxiliaryCheckpoint())
                {
                    budgetEvictionCount++;
                    continue;
                }

                int patchTrack = FindOldestPatchTrack();
                if (patchTrack < 0 ||
                    !tracks[patchTrack].PromoteOldestForBudget())
                {
                    break;
                }

                budgetEvictionCount++;
            }
        }

        private int FindTrackIndex(uint stableTargetId)
        {
            int low = 0;
            int high = trackCount - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                uint candidate = tracks[middle].StableTargetId;
                if (candidate == stableTargetId)
                {
                    return middle;
                }

                if (candidate < stableTargetId)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return -1;
        }

        private int FindOldestPatchTrack()
        {
            int selected = -1;
            double oldestTime = double.PositiveInfinity;
            for (int index = 0; index < trackCount; index++)
            {
                if (!tracks[index].TryGetPatch(0, out DeformationPatch patch))
                {
                    continue;
                }

                if (patch.Timestamp.TimeSeconds < oldestTime)
                {
                    selected = index;
                    oldestTime = patch.Timestamp.TimeSeconds;
                }
            }

            return selected;
        }

        private int FindOldestAuxiliaryCheckpointTrack()
        {
            int selected = -1;
            double oldestTime = double.PositiveInfinity;
            for (int index = 0; index < trackCount; index++)
            {
                if (tracks[index].CheckpointCount <= 1 ||
                    !tracks[index].TryGetCheckpoint(
                        1,
                        out ReplayCheckpoint checkpoint))
                {
                    continue;
                }

                if (checkpoint.TimeSeconds < oldestTime)
                {
                    selected = index;
                    oldestTime = checkpoint.TimeSeconds;
                }
            }

            return selected;
        }
    }
}
