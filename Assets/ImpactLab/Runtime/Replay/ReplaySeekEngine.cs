using System;
using ImpactLab.Deformation;
using ImpactLab.Targets;
using UnityEngine;

namespace ImpactLab.Replay
{
    public readonly struct ReplaySeekDiagnostics
    {
        internal ReplaySeekDiagnostics(
            long seekCount,
            long noOpSeekCount,
            long incrementalSeekCount,
            long checkpointSeekCount,
            long failedSeekCount,
            long appliedPatchCount,
            long appliedCheckpointCount,
            int lastAnchorPatchCount)
        {
            SeekCount = seekCount;
            NoOpSeekCount = noOpSeekCount;
            IncrementalSeekCount = incrementalSeekCount;
            CheckpointSeekCount = checkpointSeekCount;
            FailedSeekCount = failedSeekCount;
            AppliedPatchCount = appliedPatchCount;
            AppliedCheckpointCount = appliedCheckpointCount;
            LastAnchorPatchCount = lastAnchorPatchCount;
        }

        public long SeekCount { get; }
        public long NoOpSeekCount { get; }
        public long IncrementalSeekCount { get; }
        public long CheckpointSeekCount { get; }
        public long FailedSeekCount { get; }
        public long AppliedPatchCount { get; }
        public long AppliedCheckpointCount { get; }
        public int LastAnchorPatchCount { get; }
    }

    /// <summary>
    /// Deterministic geometry cursor. Nearby moves apply reversible deltas; discontinuous moves
    /// restore the nearest absolute checkpoint and then apply the short remaining delta chain.
    /// </summary>
    public sealed class ReplaySeekEngine
    {
        public const int DefaultIncrementalPatchThreshold = 8;

        private readonly DeformationGeometryTimeline timeline;
        private readonly TargetService targetService;
        private readonly int incrementalPatchThreshold;
        private readonly int[] appliedPatchCounts;
        private readonly int[] seekStartPatchCounts;
        private readonly ulong[] liveEndHashes;
        private int liveEndTrackCount;
        private bool hasLiveEnd;
        private double retainedStartTimeSeconds;
        private double liveEndTimeSeconds;
        private double currentTimeSeconds;
        private long seekCount;
        private long noOpSeekCount;
        private long incrementalSeekCount;
        private long checkpointSeekCount;
        private long failedSeekCount;
        private long appliedPatchCount;
        private long appliedCheckpointCount;
        private int lastAnchorPatchCount;

        internal ReplaySeekEngine(
            DeformationGeometryTimeline geometryTimeline,
            TargetService targets,
            int configuredIncrementalPatchThreshold =
                DefaultIncrementalPatchThreshold)
        {
            timeline = geometryTimeline ??
                       throw new ArgumentNullException(
                           nameof(geometryTimeline));
            targetService = targets ??
                            throw new ArgumentNullException(nameof(targets));
            if (configuredIncrementalPatchThreshold < 1 ||
                configuredIncrementalPatchThreshold > 64)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(configuredIncrementalPatchThreshold));
            }

            incrementalPatchThreshold =
                configuredIncrementalPatchThreshold;
            appliedPatchCounts = new int[
                DeformationGeometryTimeline.DefaultMaximumTrackCount];
            seekStartPatchCounts = new int[
                DeformationGeometryTimeline.DefaultMaximumTrackCount];
            liveEndHashes = new ulong[
                DeformationGeometryTimeline.DefaultMaximumTrackCount];
        }

        public bool HasLiveEnd => hasLiveEnd;

        public double RetainedStartTimeSeconds =>
            retainedStartTimeSeconds;

        public double LiveEndTimeSeconds => liveEndTimeSeconds;

        public double CurrentTimeSeconds => currentTimeSeconds;

        public ReplaySeekDiagnostics Diagnostics =>
            new ReplaySeekDiagnostics(
                seekCount,
                noOpSeekCount,
                incrementalSeekCount,
                checkpointSeekCount,
                failedSeekCount,
                appliedPatchCount,
                appliedCheckpointCount,
                lastAnchorPatchCount);

        internal bool CaptureLiveEnd(double timeSeconds)
        {
            if (!IsFinite(timeSeconds) ||
                timeSeconds < 0d ||
                timeline.SessionId == 0u ||
                !timeline.MemoryCounters.IsWithinBudget ||
                timeline.MemoryCounters.RejectedPatchCount > 0L)
            {
                return false;
            }

            ClearLiveEndState();
            for (int targetIndex = 0;
                 targetIndex < targetService.RegisteredTargetCount;
                 targetIndex++)
            {
                if (!targetService.TryGetRegisteredTargetAt(
                        targetIndex,
                        out DeformableMesh target) ||
                    target.RuntimeData == null ||
                    target.IsRestoreActive ||
                    target.PendingRequestCount > 0)
                {
                    ClearLiveEndState();
                    return false;
                }
            }

            Array.Clear(
                appliedPatchCounts,
                0,
                appliedPatchCounts.Length);
            Array.Clear(
                liveEndHashes,
                0,
                liveEndHashes.Length);
            for (int trackIndex = 0;
                 trackIndex < timeline.TrackCount;
                 trackIndex++)
            {
                if (!timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track) ||
                    !targetService.TryGetRegisteredTarget(
                        track.StableTargetId,
                        out DeformableMesh target))
                {
                    ClearLiveEndState();
                    return false;
                }

                int patchCount = track.PatchCount;
                ulong expectedHash =
                    GetExpectedHash(track, patchCount);
                if (expectedHash == 0UL ||
                    target.CalculateReplayMeshHash() !=
                    expectedHash)
                {
                    ClearLiveEndState();
                    return false;
                }

                appliedPatchCounts[trackIndex] = patchCount;
                liveEndHashes[trackIndex] = expectedHash;
                liveEndTrackCount++;
            }

            retainedStartTimeSeconds =
                Math.Min(timeSeconds, timeline.OldestTimeSeconds);
            liveEndTimeSeconds = timeSeconds;
            currentTimeSeconds = timeSeconds;
            hasLiveEnd = true;
            ResetDiagnostics();
            return true;
        }

        public bool Seek(double requestedTimeSeconds)
        {
            if (!hasLiveEnd ||
                !IsFinite(requestedTimeSeconds))
            {
                return false;
            }

            double targetTime = Math.Max(
                retainedStartTimeSeconds,
                Math.Min(liveEndTimeSeconds, requestedTimeSeconds));
            if (targetTime == currentTimeSeconds)
            {
                noOpSeekCount++;
                return true;
            }

            int totalPatchDistance = 0;
            for (int trackIndex = 0;
                 trackIndex < timeline.TrackCount;
                 trackIndex++)
            {
                if (!timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track))
                {
                    failedSeekCount++;
                    return false;
                }

                totalPatchDistance += Math.Abs(
                    track.FindPatchCountAt(targetTime) -
                    appliedPatchCounts[trackIndex]);
                if (totalPatchDistance >
                    incrementalPatchThreshold)
                {
                    break;
                }
            }

            bool incremental = totalPatchDistance <=
                               incrementalPatchThreshold;
            Array.Copy(
                appliedPatchCounts,
                seekStartPatchCounts,
                timeline.TrackCount);
            bool succeeded = true;
            int selectedAnchor = 0;
            int lastAttemptedTrackIndex = -1;
            for (int trackIndex = 0;
                 trackIndex < timeline.TrackCount;
                 trackIndex++)
            {
                lastAttemptedTrackIndex = trackIndex;
                if (!timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track) ||
                    !targetService.TryGetRegisteredTarget(
                        track.StableTargetId,
                        out DeformableMesh target))
                {
                    succeeded = false;
                    break;
                }

                int desiredPatchCount =
                    track.FindPatchCountAt(targetTime);
                int currentPatchCount =
                    appliedPatchCounts[trackIndex];
                if (desiredPatchCount == currentPatchCount)
                {
                    continue;
                }

                bool targetSucceeded = incremental
                    ? ApplyIncremental(
                        target,
                        track,
                        currentPatchCount,
                        desiredPatchCount)
                    : ApplyFromCheckpoint(
                        target,
                        track,
                        desiredPatchCount,
                        out selectedAnchor);
                if (!targetSucceeded ||
                    !HasExpectedHash(
                        target,
                        track,
                        desiredPatchCount))
                {
                    succeeded = false;
                    break;
                }

                appliedPatchCounts[trackIndex] =
                    desiredPatchCount;
            }

            if (!succeeded)
            {
                RollBackToSeekStart(
                    lastAttemptedTrackIndex);
                failedSeekCount++;
                return false;
            }

            currentTimeSeconds = targetTime;
            seekCount++;
            lastAnchorPatchCount = selectedAnchor;
            if (incremental)
            {
                incrementalSeekCount++;
            }
            else
            {
                checkpointSeekCount++;
            }

            return true;
        }

        internal bool RestoreLiveEnd()
        {
            if (!hasLiveEnd)
            {
                return false;
            }

            Array.Copy(
                appliedPatchCounts,
                seekStartPatchCounts,
                timeline.TrackCount);
            int lastAttemptedTrackIndex = -1;
            for (int trackIndex = 0;
                 trackIndex < liveEndTrackCount;
                 trackIndex++)
            {
                lastAttemptedTrackIndex = trackIndex;
                if (!timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track) ||
                    !targetService.TryGetRegisteredTarget(
                        track.StableTargetId,
                        out DeformableMesh target) ||
                    !RestoreTargetToPatchCount(
                        target,
                        track,
                        track.PatchCount,
                        countDiagnostics: true))
                {
                    RollBackToSeekStart(
                        lastAttemptedTrackIndex);
                    return false;
                }

                appliedPatchCounts[trackIndex] =
                    track.PatchCount;
            }

            currentTimeSeconds = liveEndTimeSeconds;
            return true;
        }

        internal bool IsLiveEndGeometrySynchronized()
        {
            if (!hasLiveEnd)
            {
                return false;
            }

            for (int index = 0;
                 index < liveEndTrackCount;
                 index++)
            {
                if (!timeline.TryGetTrackAt(
                        index,
                        out DeformationGeometryTrack track) ||
                    !targetService.TryGetRegisteredTarget(
                        track.StableTargetId,
                        out DeformableMesh target) ||
                    target.CalculateReplayMeshHash() !=
                    liveEndHashes[index])
                {
                    return false;
                }
            }

            return true;
        }

        internal bool TryGetAppliedPatchCount(
            uint stableTargetId,
            out int count)
        {
            for (int trackIndex = 0;
                 trackIndex < timeline.TrackCount;
                 trackIndex++)
            {
                if (timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track) &&
                    track.StableTargetId == stableTargetId)
                {
                    count = appliedPatchCounts[trackIndex];
                    return true;
                }
            }

            count = 0;
            return false;
        }

        private bool ApplyIncremental(
            DeformableMesh target,
            DeformationGeometryTrack track,
            int currentPatchCount,
            int desiredPatchCount)
        {
            if (!target.BeginReplayGeometryUpdate())
            {
                return false;
            }

            bool applied = true;
            if (desiredPatchCount > currentPatchCount)
            {
                for (int patchIndex = currentPatchCount;
                     patchIndex < desiredPatchCount;
                     patchIndex++)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: true))
                    {
                        applied = false;
                        break;
                    }

                    appliedPatchCount++;
                }
            }
            else
            {
                for (int patchIndex = currentPatchCount - 1;
                     patchIndex >= desiredPatchCount;
                     patchIndex--)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: false))
                    {
                        applied = false;
                        break;
                    }

                    appliedPatchCount++;
                }
            }

            bool committed =
                target.CommitReplayGeometryUpdate();
            return applied && committed;
        }

        private bool ApplyFromCheckpoint(
            DeformableMesh target,
            DeformationGeometryTrack track,
            int desiredPatchCount,
            out int anchorPatchCount)
        {
            ReplayCheckpoint checkpoint =
                track.FindNearestCheckpoint(desiredPatchCount);
            anchorPatchCount = checkpoint.AppliedPatchCount;
            if (!target.BeginReplayGeometryUpdate())
            {
                return false;
            }

            bool applied =
                target.TryApplyReplayCheckpoint(checkpoint);
            if (applied)
            {
                appliedCheckpointCount++;
            }

            if (applied &&
                anchorPatchCount < desiredPatchCount)
            {
                for (int patchIndex = anchorPatchCount;
                     patchIndex < desiredPatchCount;
                     patchIndex++)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: true))
                    {
                        applied = false;
                        break;
                    }

                    appliedPatchCount++;
                }
            }
            else if (applied &&
                     anchorPatchCount > desiredPatchCount)
            {
                for (int patchIndex = anchorPatchCount - 1;
                     patchIndex >= desiredPatchCount;
                     patchIndex--)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: false))
                    {
                        applied = false;
                        break;
                    }

                    appliedPatchCount++;
                }
            }

            bool committed =
                target.CommitReplayGeometryUpdate();
            return applied && committed;
        }

        private static bool HasExpectedHash(
            DeformableMesh target,
            DeformationGeometryTrack track,
            int appliedCount)
        {
            ulong expectedHash =
                GetExpectedHash(track, appliedCount);
            return target.CalculateReplayMeshHash() ==
                   expectedHash;
        }

        private void RollBackToSeekStart(
            int lastAttemptedTrackIndex)
        {
            for (int trackIndex = Math.Min(
                     lastAttemptedTrackIndex,
                     timeline.TrackCount - 1);
                 trackIndex >= 0;
                 trackIndex--)
            {
                if (!timeline.TryGetTrackAt(
                        trackIndex,
                        out DeformationGeometryTrack track) ||
                    !targetService.TryGetRegisteredTarget(
                        track.StableTargetId,
                        out DeformableMesh target))
                {
                    continue;
                }

                int previousPatchCount =
                    seekStartPatchCounts[trackIndex];
                if (RestoreTargetToPatchCount(
                        target,
                        track,
                        previousPatchCount,
                        countDiagnostics: false))
                {
                    appliedPatchCounts[trackIndex] =
                        previousPatchCount;
                }
            }
        }

        private bool RestoreTargetToPatchCount(
            DeformableMesh target,
            DeformationGeometryTrack track,
            int desiredPatchCount,
            bool countDiagnostics)
        {
            ulong expectedHash =
                GetExpectedHash(track, desiredPatchCount);
            if (expectedHash == 0UL)
            {
                return false;
            }

            if (target.CalculateReplayMeshHash() ==
                expectedHash)
            {
                return true;
            }

            ReplayCheckpoint checkpoint =
                track.FindNearestCheckpoint(desiredPatchCount);
            if (checkpoint == null ||
                !target.BeginReplayGeometryUpdate())
            {
                return false;
            }

            bool applied =
                target.TryApplyReplayCheckpoint(checkpoint);
            if (applied && countDiagnostics)
            {
                appliedCheckpointCount++;
            }

            int anchorPatchCount =
                checkpoint.AppliedPatchCount;
            if (applied &&
                anchorPatchCount < desiredPatchCount)
            {
                for (int patchIndex = anchorPatchCount;
                     patchIndex < desiredPatchCount;
                     patchIndex++)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: true))
                    {
                        applied = false;
                        break;
                    }

                    if (countDiagnostics)
                    {
                        appliedPatchCount++;
                    }
                }
            }
            else if (applied &&
                     anchorPatchCount > desiredPatchCount)
            {
                for (int patchIndex = anchorPatchCount - 1;
                     patchIndex >= desiredPatchCount;
                     patchIndex--)
                {
                    if (!track.TryGetPatch(
                            patchIndex,
                            out DeformationPatch patch) ||
                        !target.TryApplyReplayPatch(
                            patch,
                            forward: false))
                    {
                        applied = false;
                        break;
                    }

                    if (countDiagnostics)
                    {
                        appliedPatchCount++;
                    }
                }
            }

            bool committed =
                target.CommitReplayGeometryUpdate();
            return applied &&
                   committed &&
                   target.CalculateReplayMeshHash() ==
                   expectedHash;
        }

        private static ulong GetExpectedHash(
            DeformationGeometryTrack track,
            int appliedCount)
        {
            if (track == null ||
                appliedCount < 0 ||
                appliedCount > track.PatchCount)
            {
                return 0UL;
            }

            if (appliedCount == 0)
            {
                return track.BaseCheckpoint.MeshHash;
            }

            return track.TryGetPatch(
                appliedCount - 1,
                out DeformationPatch patch)
                ? patch.MeshHashAfter
                : 0UL;
        }

        private void ClearLiveEndState()
        {
            if (liveEndTrackCount > 0)
            {
                Array.Clear(
                    liveEndHashes,
                    0,
                    liveEndTrackCount);
            }

            liveEndTrackCount = 0;
            hasLiveEnd = false;
        }

        private void ResetDiagnostics()
        {
            seekCount = 0L;
            noOpSeekCount = 0L;
            incrementalSeekCount = 0L;
            checkpointSeekCount = 0L;
            failedSeekCount = 0L;
            appliedPatchCount = 0L;
            appliedCheckpointCount = 0L;
            lastAnchorPatchCount = 0;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) &&
                   !double.IsInfinity(value);
        }
    }
}
