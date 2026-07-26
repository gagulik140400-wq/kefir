using System;

namespace ImpactLab.Simulation
{
    public enum SimulationMode
    {
        LiveRecording = 0,
        Paused = 1,
        Playback = 2,
        Scrubbing = 3
    }

    public readonly struct SimulationModeChanged
    {
        public SimulationModeChanged(
            SimulationMode previousMode,
            SimulationMode currentMode,
            double simulationTimeSeconds,
            long tickIndex)
        {
            PreviousMode = previousMode;
            CurrentMode = currentMode;
            SimulationTimeSeconds = simulationTimeSeconds;
            TickIndex = tickIndex;
        }

        public SimulationMode PreviousMode { get; }

        public SimulationMode CurrentMode { get; }

        public double SimulationTimeSeconds { get; }

        public long TickIndex { get; }
    }
}
