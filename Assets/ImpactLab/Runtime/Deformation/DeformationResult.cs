using ImpactLab.Simulation;

namespace ImpactLab.Deformation
{
    public enum DeformationResultStatus
    {
        None = 0,
        Queued = 1,
        Applied = 2,
        NoVerticesAffected = 3,
        TriangleSafetyRejected = 4,
        InvalidRequest = 5,
        NotInitialized = 6,
        QueueFull = 7,
        OutOfOrder = 8,
        SimulationNotLive = 9,
        UploadQueueFull = 10,
        ReceiverInactive = 11,
        InvalidTransform = 12,
        IncompatibleProfile = 13,
        SimulationClockUnavailable = 14
    }

    /// <summary>Allocation-free diagnostics for queuing and one simulation-tick solve batch.</summary>
    public readonly struct DeformationResult
    {
        internal DeformationResult(
            DeformationResultStatus status,
            uint stableTargetId,
            in SimulationTimestamp timestamp,
            int requestCount,
            int candidateGroupCount,
            int affectedGroupCount,
            int affectedVertexCount,
            int cumulativeClampCount,
            int triangleBackoffCount,
            int triangleRejectedRequestCount,
            bool uploadPlanned,
            DeformationRequestValidationError requestErrors)
        {
            Status = status;
            StableTargetId = stableTargetId;
            Timestamp = timestamp;
            RequestCount = requestCount;
            CandidateGroupCount = candidateGroupCount;
            AffectedGroupCount = affectedGroupCount;
            AffectedVertexCount = affectedVertexCount;
            CumulativeClampCount = cumulativeClampCount;
            TriangleBackoffCount = triangleBackoffCount;
            TriangleRejectedRequestCount = triangleRejectedRequestCount;
            UploadPlanned = uploadPlanned;
            RequestErrors = requestErrors;
        }

        public DeformationResultStatus Status { get; }
        public uint StableTargetId { get; }
        public SimulationTimestamp Timestamp { get; }
        public int RequestCount { get; }
        public int CandidateGroupCount { get; }
        public int AffectedGroupCount { get; }
        public int AffectedVertexCount { get; }
        public int CumulativeClampCount { get; }
        public int TriangleBackoffCount { get; }
        public int TriangleRejectedRequestCount { get; }
        public bool UploadPlanned { get; }
        public DeformationRequestValidationError RequestErrors { get; }
        public bool ChangedGeometry => AffectedVertexCount > 0 && TriangleRejectedRequestCount < RequestCount;

        internal DeformationResult WithUploadPlanned(bool planned, DeformationResultStatus fallbackStatus)
        {
            DeformationResultStatus status = planned || !ChangedGeometry ? Status : fallbackStatus;
            return new DeformationResult(
                status,
                StableTargetId,
                Timestamp,
                RequestCount,
                CandidateGroupCount,
                AffectedGroupCount,
                AffectedVertexCount,
                CumulativeClampCount,
                TriangleBackoffCount,
                TriangleRejectedRequestCount,
                planned,
                RequestErrors);
        }

        internal static DeformationResult Failure(
            DeformationResultStatus status,
            uint stableTargetId,
            in SimulationTimestamp timestamp,
            DeformationRequestValidationError errors = DeformationRequestValidationError.None)
        {
            return new DeformationResult(
                status,
                stableTargetId,
                timestamp,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                false,
                errors);
        }
    }
}
