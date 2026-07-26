namespace ImpactLab
{
    public enum BootstrapHealthStatus
    {
        NotInitialized = 0,
        Healthy = 1,
        DuplicateRejected = 2,
        InvalidHierarchy = 3,
        SimulationClockInitializationFailed = 4,
        MeshUpdateBatcherInitializationFailed = 5,
        TargetServiceInitializationFailed = 6,
        ProjectilePoolInitializationFailed = 7,
        ExplosionServiceInitializationFailed = 8,
        TimelineRecorderInitializationFailed = 9
    }

    public readonly struct BootstrapHealthReport
    {
        public BootstrapHealthReport(
            BootstrapHealthStatus status,
            int registeredServiceCount,
            int primaryInstanceId,
            bool simulationClockReady,
            bool meshUpdateBatcherReady,
            bool targetServiceReady,
            bool projectilePoolReady,
            bool explosionServiceReady,
            bool timelineRecorderReady)
        {
            Status = status;
            RegisteredServiceCount = registeredServiceCount;
            PrimaryInstanceId = primaryInstanceId;
            SimulationClockReady = simulationClockReady;
            MeshUpdateBatcherReady = meshUpdateBatcherReady;
            TargetServiceReady = targetServiceReady;
            ProjectilePoolReady = projectilePoolReady;
            ExplosionServiceReady = explosionServiceReady;
            TimelineRecorderReady = timelineRecorderReady;
        }

        public BootstrapHealthStatus Status { get; }

        public int RegisteredServiceCount { get; }

        public int PrimaryInstanceId { get; }

        public bool SimulationClockReady { get; }

        public bool MeshUpdateBatcherReady { get; }

        public bool TargetServiceReady { get; }

        public bool ProjectilePoolReady { get; }

        public bool ExplosionServiceReady { get; }

        public bool TimelineRecorderReady { get; }

        public bool IsHealthy =>
            Status == BootstrapHealthStatus.Healthy &&
            RegisteredServiceCount == 1 &&
            SimulationClockReady &&
            MeshUpdateBatcherReady &&
            TargetServiceReady &&
            ProjectilePoolReady &&
            ExplosionServiceReady &&
            TimelineRecorderReady;
    }
}
