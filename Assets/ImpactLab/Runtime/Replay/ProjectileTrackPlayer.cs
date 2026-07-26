using System;
using UnityEngine;

namespace ImpactLab.Replay
{
    /// <summary>Evaluates retained projectile tracks at the selected replay cursor.</summary>
    public sealed class ProjectileTrackPlayer
    {
        private readonly ReplaySession session;
        private readonly ReplayGhostPool ghostPool;
        private readonly Vector3[] trailPositions;
        private double selectedTimeSeconds;

        internal ProjectileTrackPlayer(
            ReplaySession replaySession,
            ReplayGhostPool pool,
            int maximumTrailPositions = 2048)
        {
            session = replaySession ??
                      throw new ArgumentNullException(
                          nameof(replaySession));
            ghostPool = pool ??
                        throw new ArgumentNullException(nameof(pool));
            if (maximumTrailPositions < 2 ||
                maximumTrailPositions > 65536)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumTrailPositions));
            }

            trailPositions =
                new Vector3[maximumTrailPositions];
        }

        public double SelectedTimeSeconds =>
            selectedTimeSeconds;

        public int VisibleGhostCount =>
            ghostPool.VisibleCount;

        internal void Evaluate(double timeSeconds)
        {
            selectedTimeSeconds = timeSeconds;
            ghostPool.BeginFrame();
            for (int trackIndex = 0;
                 trackIndex < session.ProjectileTrackCount;
                 trackIndex++)
            {
                if (!session.TryGetProjectileTrackAt(
                        trackIndex,
                        out ProjectileTrack track) ||
                    !track.TryEvaluate(
                        timeSeconds,
                        out ProjectileTrackState state))
                {
                    continue;
                }

                int trailCount = BuildTrail(
                    track,
                    in state,
                    timeSeconds);
                ghostPool.Present(
                    track,
                    in state,
                    trailPositions,
                    trailCount);
            }

            ghostPool.EndFrame();
        }

        internal void HideAll()
        {
            ghostPool.HideAll();
        }

        private int BuildTrail(
            ProjectileTrack track,
            in ProjectileTrackState state,
            double selectedTime)
        {
            int count = 0;
            for (int sampleIndex = 0;
                 sampleIndex < track.Count &&
                 count < trailPositions.Length;
                 sampleIndex++)
            {
                if (!track.TryGetSample(
                        sampleIndex,
                        out ProjectileTrackSample sample) ||
                    sample.TimeSeconds > selectedTime)
                {
                    break;
                }

                if (sample.TimeSeconds <
                    track.SpawnTimeSeconds)
                {
                    continue;
                }

                trailPositions[count++] =
                    sample.PositionMeters;
            }

            if (count == 0 ||
                trailPositions[count - 1] !=
                state.PositionMeters)
            {
                if (count >= trailPositions.Length)
                {
                    trailPositions[count - 1] =
                        state.PositionMeters;
                }
                else
                {
                    trailPositions[count++] =
                        state.PositionMeters;
                }
            }

            return count;
        }
    }
}
