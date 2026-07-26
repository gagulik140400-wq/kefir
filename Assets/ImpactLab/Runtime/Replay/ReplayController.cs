using System;
using ImpactLab.Deformation;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Replay
{
    /// <summary>
    /// Owns the single non-branching replay cursor. Return to Live always restores the snapshot
    /// captured at the last live frontier; no camera, NPC, PhysX or gameplay state is rewound.
    /// </summary>
    public sealed class ReplayController : IDisposable
    {
        private readonly ISimulationClock clock;
        private readonly MeshUpdateBatcher meshUpdateBatcher;
        private readonly ProjectilePool projectilePool;
        private readonly TargetService targetService;
        private readonly TimelineRecorder recorder;
        private readonly ReplaySeekEngine seekEngine;
        private readonly ReplayGhostPool ghostPool;
        private readonly ProjectileTrackPlayer projectilePlayer;

        private UnityEngine.SimulationMode savedPhysicsSimulationMode;
        private SimulationMode modeBeforeScrubbing =
            SimulationMode.Paused;
        private double retainedStartTimeSeconds;
        private double liveEndTimeSeconds;
        private double pendingSeekTimeSeconds;
        private bool replayContextActive;
        private bool physicsModeSaved;
        private bool hasPendingSeek;
        private bool endScrubAfterPendingSeek;
        private bool pauseAfterPendingSeek;
        private bool returningToLive;
        private bool disposed;

        internal ReplayController(
            ISimulationClock simulationClock,
            MeshUpdateBatcher batcher,
            ProjectilePool liveProjectilePool,
            TargetService targets,
            TimelineRecorder timelineRecorder,
            Transform presentationOwner)
        {
            clock = simulationClock ??
                    throw new ArgumentNullException(
                        nameof(simulationClock));
            meshUpdateBatcher = batcher ??
                                throw new ArgumentNullException(
                                    nameof(batcher));
            projectilePool = liveProjectilePool ??
                             throw new ArgumentNullException(
                                 nameof(liveProjectilePool));
            targetService = targets ??
                            throw new ArgumentNullException(
                                nameof(targets));
            recorder = timelineRecorder ??
                       throw new ArgumentNullException(
                           nameof(timelineRecorder));
            seekEngine = new ReplaySeekEngine(
                recorder.GeometryTimeline,
                targetService);
            ghostPool = new ReplayGhostPool(
                presentationOwner,
                Mathf.Max(1, projectilePool.PrewarmedCount));
            projectilePlayer = new ProjectileTrackPlayer(
                recorder.Session,
                ghostPool);
        }

        public SimulationMode Mode => clock.Mode;

        public bool IsReplayContextActive =>
            replayContextActive;

        public bool IsReturningToLive =>
            returningToLive;

        public double RetainedStartTimeSeconds =>
            replayContextActive
                ? retainedStartTimeSeconds
                : Math.Max(
                    0d,
                    clock.SimulationTimeSeconds -
                    recorder.Session.HistorySeconds);

        public double LiveEndTimeSeconds =>
            replayContextActive
                ? liveEndTimeSeconds
                : clock.SimulationTimeSeconds;

        public double CurrentTimeSeconds =>
            replayContextActive
                ? seekEngine.CurrentTimeSeconds
                : clock.SimulationTimeSeconds;

        public double DurationSeconds =>
            Math.Max(
                0d,
                LiveEndTimeSeconds -
                RetainedStartTimeSeconds);

        public double PlaybackSpeed =>
            clock.PlaybackSpeed;

        public ReplaySeekEngine SeekEngine =>
            seekEngine;

        public ReplayGhostPool GhostPool =>
            ghostPool;

        public ProjectileTrackPlayer ProjectilePlayer =>
            projectilePlayer;

        public bool Play()
        {
            if (disposed || returningToLive)
            {
                return false;
            }

            if (!replayContextActive)
            {
                if (!EnterReplayContext(
                        SimulationMode.Scrubbing))
                {
                    return false;
                }

                if (!ApplySeek(retainedStartTimeSeconds))
                {
                    ReturnToLive();
                    return false;
                }
            }

            if (clock.Mode == SimulationMode.Playback)
            {
                return true;
            }

            return clock.SetMode(SimulationMode.Playback);
        }

        public bool Pause()
        {
            if (disposed || returningToLive)
            {
                return false;
            }

            if (!replayContextActive)
            {
                return EnterReplayContext(
                    SimulationMode.Paused);
            }

            if (clock.Mode == SimulationMode.Paused)
            {
                return true;
            }

            return clock.SetMode(SimulationMode.Paused);
        }

        public bool TogglePause()
        {
            return clock.Mode == SimulationMode.Paused
                ? Play()
                : Pause();
        }

        public bool ToggleReplay()
        {
            return replayContextActive
                ? ReturnToLive()
                : Play();
        }

        public bool BeginScrubbing()
        {
            if (disposed || returningToLive)
            {
                return false;
            }

            if (!replayContextActive)
            {
                modeBeforeScrubbing =
                    SimulationMode.Paused;
                return EnterReplayContext(
                    SimulationMode.Scrubbing);
            }

            if (clock.Mode == SimulationMode.Scrubbing)
            {
                return true;
            }

            modeBeforeScrubbing =
                clock.Mode == SimulationMode.Playback
                    ? SimulationMode.Playback
                    : SimulationMode.Paused;
            return clock.SetMode(SimulationMode.Scrubbing);
        }

        public bool EndScrubbing()
        {
            if (!replayContextActive ||
                clock.Mode != SimulationMode.Scrubbing ||
                returningToLive)
            {
                return false;
            }

            if (hasPendingSeek)
            {
                endScrubAfterPendingSeek = true;
                return true;
            }

            SimulationMode destination =
                modeBeforeScrubbing == SimulationMode.Playback
                    ? SimulationMode.Playback
                    : SimulationMode.Paused;
            return clock.SetMode(destination);
        }

        public bool RequestSeek(double timeSeconds)
        {
            if (disposed ||
                returningToLive ||
                double.IsNaN(timeSeconds) ||
                double.IsInfinity(timeSeconds))
            {
                return false;
            }

            if (!replayContextActive &&
                !EnterReplayContext(
                    SimulationMode.Scrubbing))
            {
                return false;
            }

            if (clock.Mode != SimulationMode.Scrubbing &&
                !BeginScrubbing())
            {
                return false;
            }

            pendingSeekTimeSeconds = timeSeconds;
            hasPendingSeek = true;
            return true;
        }

        public bool GoToStart()
        {
            bool requested =
                RequestSeek(RetainedStartTimeSeconds);
            pauseAfterPendingSeek |= requested;
            return requested;
        }

        public bool GoToEnd()
        {
            bool requested =
                RequestSeek(LiveEndTimeSeconds);
            pauseAfterPendingSeek |= requested;
            return requested;
        }

        public bool StepBackward()
        {
            bool requested = RequestSeek(
                CurrentTimeSeconds -
                clock.FixedTickSeconds);
            pauseAfterPendingSeek |= requested;
            return requested;
        }

        public bool StepForward()
        {
            bool requested = RequestSeek(
                CurrentTimeSeconds +
                clock.FixedTickSeconds);
            pauseAfterPendingSeek |= requested;
            return requested;
        }

        public bool SetPlaybackSpeed(double speed)
        {
            return !disposed &&
                   clock.SetPlaybackSpeed(speed);
        }

        public bool ReturnToLive()
        {
            if (disposed)
            {
                return false;
            }

            if (!replayContextActive)
            {
                return clock.Mode ==
                       SimulationMode.LiveRecording;
            }

            if (returningToLive)
            {
                return true;
            }

            hasPendingSeek = false;
            endScrubAfterPendingSeek = false;
            pauseAfterPendingSeek = false;
            if (clock.Mode != SimulationMode.Scrubbing &&
                !clock.SetMode(SimulationMode.Scrubbing))
            {
                return false;
            }

            if (!clock.TrySetSimulationTime(liveEndTimeSeconds) ||
                !seekEngine.RestoreLiveEnd())
            {
                return false;
            }

            projectilePlayer.HideAll();
            returningToLive = true;
            meshUpdateBatcher.SetColliderWorkDeferred(false);
            TryFinishReturnToLive();
            return true;
        }

        internal void UpdateAfterClockAdvance()
        {
            if (disposed)
            {
                return;
            }

            if (returningToLive)
            {
                TryFinishReturnToLive();
                return;
            }

            if (!replayContextActive)
            {
                return;
            }

            if (hasPendingSeek)
            {
                double requested = pendingSeekTimeSeconds;
                hasPendingSeek = false;
                bool applied = ApplySeek(requested);
                if (applied &&
                    (pauseAfterPendingSeek ||
                     endScrubAfterPendingSeek))
                {
                    SimulationMode destination =
                        !pauseAfterPendingSeek &&
                        modeBeforeScrubbing ==
                        SimulationMode.Playback
                            ? SimulationMode.Playback
                            : SimulationMode.Paused;
                    clock.SetMode(destination);
                }

                pauseAfterPendingSeek = false;
                endScrubAfterPendingSeek = false;
                return;
            }

            if (clock.Mode == SimulationMode.Playback)
            {
                double requested = clock.SimulationTimeSeconds;
                if (requested >= liveEndTimeSeconds)
                {
                    ApplySeek(liveEndTimeSeconds);
                    clock.SetMode(SimulationMode.Paused);
                    return;
                }

                ApplyPlaybackCursor(requested);
            }
            else
            {
                projectilePlayer.Evaluate(
                    seekEngine.CurrentTimeSeconds);
            }
        }

        internal bool SeekImmediatelyForTests(double timeSeconds)
        {
            if (!RequestSeek(timeSeconds))
            {
                return false;
            }

            hasPendingSeek = false;
            endScrubAfterPendingSeek = false;
            pauseAfterPendingSeek = false;
            return ApplySeek(timeSeconds);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            hasPendingSeek = false;
            returningToLive = false;
            projectilePlayer.HideAll();
            projectilePool.SetLivePresentationSuppressed(false);
            meshUpdateBatcher.SetColliderWorkDeferred(false);
            RestorePhysicsSimulationMode();
            ghostPool.Dispose();
            replayContextActive = false;
        }

        private bool EnterReplayContext(
            SimulationMode initialMode)
        {
            if (replayContextActive)
            {
                return true;
            }

            if (clock.Mode != SimulationMode.LiveRecording ||
                (initialMode != SimulationMode.Paused &&
                 initialMode != SimulationMode.Playback &&
                 initialMode != SimulationMode.Scrubbing))
            {
                return false;
            }

            for (int index = 0;
                 index < targetService.RegisteredTargetCount;
                 index++)
            {
                if (!targetService.TryGetRegisteredTargetAt(
                        index,
                        out DeformableMesh target) ||
                    target.IsRestoreActive ||
                    target.PendingRequestCount > 0)
                {
                    return false;
                }
            }

            liveEndTimeSeconds =
                clock.SimulationTimeSeconds;
            retainedStartTimeSeconds =
                ResolveRetainedStart(liveEndTimeSeconds);
            SaveAndFreezePhysics();
            if (!clock.SetMode(initialMode))
            {
                RestorePhysicsSimulationMode();
                return false;
            }

            if (!seekEngine.CaptureLiveEnd(
                    liveEndTimeSeconds))
            {
                clock.SetMode(SimulationMode.LiveRecording);
                RestorePhysicsSimulationMode();
                return false;
            }

            retainedStartTimeSeconds = Math.Max(
                retainedStartTimeSeconds,
                seekEngine.RetainedStartTimeSeconds);
            projectilePool.SetLivePresentationSuppressed(true);
            meshUpdateBatcher.SetColliderWorkDeferred(true);
            replayContextActive = true;
            projectilePlayer.Evaluate(liveEndTimeSeconds);
            return true;
        }

        private bool ApplySeek(double requestedTimeSeconds)
        {
            double selected = Math.Max(
                retainedStartTimeSeconds,
                Math.Min(
                    liveEndTimeSeconds,
                    requestedTimeSeconds));
            if (clock.Mode != SimulationMode.Playback &&
                clock.Mode != SimulationMode.Scrubbing)
            {
                return false;
            }

            if (!clock.TrySetSimulationTime(selected) ||
                !seekEngine.Seek(selected))
            {
                return false;
            }

            projectilePlayer.Evaluate(selected);
            return true;
        }

        private bool ApplyPlaybackCursor(
            double requestedTimeSeconds)
        {
            if (clock.Mode != SimulationMode.Playback)
            {
                return false;
            }

            double selected = Math.Max(
                retainedStartTimeSeconds,
                Math.Min(
                    liveEndTimeSeconds,
                    requestedTimeSeconds));
            // The clock already advanced this cursor and owns its fractional fixed-step
            // accumulator. Calling TrySetSimulationTime every render frame would clear that
            // accumulator and stall playback whenever render FPS exceeds the fixed tick rate.
            if (!seekEngine.Seek(selected))
            {
                return false;
            }

            projectilePlayer.Evaluate(selected);
            return true;
        }

        private void TryFinishReturnToLive()
        {
            if (!returningToLive ||
                !seekEngine.IsLiveEndGeometrySynchronized())
            {
                return;
            }

            for (int index = 0;
                 index < targetService.RegisteredTargetCount;
                 index++)
            {
                if (!targetService.TryGetRegisteredTargetAt(
                        index,
                        out DeformableMesh target) ||
                    target.HasPendingMeshWork ||
                    target.IsUploadScheduled ||
                    (target.ColliderPolicy !=
                     ColliderUpdatePolicy.StaticProxy &&
                     (target.IsColliderSyncPending ||
                      target.ColliderSyncedGeneration !=
                      target.GeometryGeneration)))
                {
                    return;
                }
            }

            if (!clock.SetMode(SimulationMode.LiveRecording))
            {
                return;
            }

            projectilePool.SetLivePresentationSuppressed(false);
            RestorePhysicsSimulationMode();
            returningToLive = false;
            replayContextActive = false;
            retainedStartTimeSeconds = 0d;
            liveEndTimeSeconds = 0d;
        }

        private double ResolveRetainedStart(double liveEnd)
        {
            return Math.Min(
                liveEnd,
                Math.Max(
                0d,
                liveEnd -
                recorder.Session.HistorySeconds));
        }

        private void SaveAndFreezePhysics()
        {
            if (!physicsModeSaved)
            {
                savedPhysicsSimulationMode =
                    Physics.simulationMode;
                physicsModeSaved = true;
            }

            Physics.simulationMode =
                UnityEngine.SimulationMode.Script;
        }

        private void RestorePhysicsSimulationMode()
        {
            if (!physicsModeSaved)
            {
                return;
            }

            Physics.simulationMode =
                savedPhysicsSimulationMode;
            physicsModeSaved = false;
        }
    }
}
