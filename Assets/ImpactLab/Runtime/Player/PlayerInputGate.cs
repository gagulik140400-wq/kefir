using System;
using ImpactLab.Simulation;

namespace ImpactLab.Player
{
    [Flags]
    public enum PlayerInputBlockReason
    {
        None = 0,
        UiFocus = 1 << 0,
        SliderDrag = 1 << 1,
        Paused = 1 << 2,
        Playback = 1 << 3,
        Scrubbing = 1 << 4,
        ApplicationUnfocused = 1 << 5
    }

    /// <summary>
    /// Pure policy shared by runtime input and tests. UI and timeline controls remain enabled;
    /// only world-facing player commands are rejected while any reason is active.
    /// </summary>
    public static class PlayerInputGate
    {
        public static PlayerInputBlockReason Evaluate(
            SimulationMode simulationMode,
            bool uiHasFocus,
            bool sliderIsDragging,
            bool applicationHasFocus)
        {
            PlayerInputBlockReason reasons = PlayerInputBlockReason.None;
            if (uiHasFocus)
            {
                reasons |= PlayerInputBlockReason.UiFocus;
            }

            if (sliderIsDragging)
            {
                reasons |= PlayerInputBlockReason.SliderDrag;
            }

            if (!applicationHasFocus)
            {
                reasons |= PlayerInputBlockReason.ApplicationUnfocused;
            }

            switch (simulationMode)
            {
                case SimulationMode.LiveRecording:
                    break;
                case SimulationMode.Paused:
                    reasons |= PlayerInputBlockReason.Paused;
                    break;
                case SimulationMode.Playback:
                    reasons |= PlayerInputBlockReason.Playback;
                    break;
                case SimulationMode.Scrubbing:
                    reasons |= PlayerInputBlockReason.Scrubbing;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(simulationMode),
                        simulationMode,
                        "Unsupported simulation mode.");
            }

            return reasons;
        }

        public static bool AllowsGameplay(PlayerInputBlockReason reasons)
        {
            return reasons == PlayerInputBlockReason.None;
        }

        public static bool AllowsTimelineControls(PlayerInputBlockReason reasons)
        {
            const PlayerInputBlockReason uiOrFocusReasons =
                PlayerInputBlockReason.UiFocus |
                PlayerInputBlockReason.SliderDrag |
                PlayerInputBlockReason.ApplicationUnfocused;
            return (reasons & uiOrFocusReasons) == PlayerInputBlockReason.None;
        }
    }
}
