namespace ImpactLab.Simulation
{
    /// <summary>
    /// Canonical order of a simulation tick. Integer gaps are intentional so a later stage can
    /// insert a measured phase without changing the established producer/upload/record order.
    /// </summary>
    public enum SimulationTickPhase
    {
        ProjectileSimulation = 100,
        ImpactBatching = 200,
        // Logical dirty-state commit gate. A future Unity Mesh flush must still be coalesced
        // after catch-up and limited to once per object per render frame.
        MeshUpload = 300,
        Recorder = 400
    }

    public readonly struct SimulationTickContext
    {
        internal SimulationTickContext(
            SimulationMode mode,
            double simulationTimeSeconds,
            double fixedDeltaSeconds,
            long tickIndex)
        {
            Mode = mode;
            SimulationTimeSeconds = simulationTimeSeconds;
            FixedDeltaSeconds = fixedDeltaSeconds;
            TickIndex = tickIndex;
        }

        public SimulationMode Mode { get; }

        public double SimulationTimeSeconds { get; }

        public double FixedDeltaSeconds { get; }

        public long TickIndex { get; }
    }

    public interface ISimulationTickable
    {
        SimulationTickPhase TickPhase { get; }

        /// <summary>
        /// Stable ordering key inside a phase. Equal keys retain registration order.
        /// </summary>
        int TickOrder { get; }

        void Tick(in SimulationTickContext context);
    }
}
