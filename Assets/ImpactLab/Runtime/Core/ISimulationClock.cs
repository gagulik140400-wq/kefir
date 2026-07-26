using System;

namespace ImpactLab.Simulation
{
    /// <summary>
    /// Consumer-facing timeline API. Bootstrap retains the concrete owner operations
    /// SimulationClock.Advance and IDisposable.Dispose behind a private facade.
    /// </summary>
    public interface ISimulationClock
    {
        event Action<SimulationModeChanged> ModeChanged;

        SimulationMode Mode { get; }

        double FixedTickSeconds { get; }

        double SimulationTimeSeconds { get; }

        double UnscaledUiTimeSeconds { get; }

        double PendingSimulationSeconds { get; }

        double PlaybackSpeed { get; }

        long TickIndex { get; }

        ulong LastIssuedSequenceId { get; }

        int RegisteredTickableCount { get; }

        bool IsDisposed { get; }

        bool SetMode(SimulationMode newMode);

        bool SetPlaybackSpeed(double speed);

        bool TrySetSimulationTime(double requestedTimeSeconds);

        SimulationTimestamp CreateEventTimestamp();

        bool Register(ISimulationTickable tickable);

        bool Unregister(ISimulationTickable tickable);
    }
}
