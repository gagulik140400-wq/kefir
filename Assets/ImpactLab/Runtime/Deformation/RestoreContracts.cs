using System;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Explicit target restore behaviour. Numeric values are serialized/future-timeline stable.
    /// </summary>
    public enum RestoreMode
    {
        Immediate = 0,
        Smooth = 1
    }

    /// <summary>
    /// Selects how a smooth restore derives its effective duration.
    /// </summary>
    public enum RestoreTimingMode
    {
        Duration = 0,
        Speed = 1
    }

    [Flags]
    public enum RestoreValidationError
    {
        None = 0,
        InvalidMode = 1 << 0,
        InvalidTimingMode = 1 << 1,
        InvalidDuration = 1 << 2,
        InvalidSpeed = 1 << 3
    }

    /// <summary>
    /// Immutable restore command options. default(RestoreOptions) is a valid Immediate request.
    /// Smooth factories retain invalid values so the service can reject malformed external input
    /// without throwing or silently repairing it.
    /// </summary>
    public readonly struct RestoreOptions : IEquatable<RestoreOptions>
    {
        public const double MinimumDurationSeconds = 0.001d;
        public const double MaximumDurationSeconds = 120d;
        public const float MinimumSpeedMetersPerSecond = 0.0001f;
        public const float MaximumSpeedMetersPerSecond = 100f;

        private RestoreOptions(
            RestoreMode mode,
            RestoreTimingMode timingMode,
            double durationSeconds,
            float speedMetersPerSecond)
        {
            Mode = mode;
            TimingMode = timingMode;
            DurationSeconds = durationSeconds;
            SpeedMetersPerSecond = speedMetersPerSecond;
        }

        public RestoreMode Mode { get; }

        public RestoreTimingMode TimingMode { get; }

        public double DurationSeconds { get; }

        public float SpeedMetersPerSecond { get; }

        public static RestoreOptions Immediate => default;

        public static RestoreOptions SmoothForDuration(double durationSeconds)
        {
            return new RestoreOptions(
                RestoreMode.Smooth,
                RestoreTimingMode.Duration,
                durationSeconds,
                0f);
        }

        public static RestoreOptions SmoothAtSpeed(float speedMetersPerSecond)
        {
            return new RestoreOptions(
                RestoreMode.Smooth,
                RestoreTimingMode.Speed,
                0d,
                speedMetersPerSecond);
        }

        public RestoreValidationError Validate()
        {
            RestoreValidationError errors = RestoreValidationError.None;
            if (Mode != RestoreMode.Immediate && Mode != RestoreMode.Smooth)
            {
                errors |= RestoreValidationError.InvalidMode;
                return errors;
            }

            if (Mode == RestoreMode.Immediate)
            {
                return errors;
            }

            if (TimingMode != RestoreTimingMode.Duration &&
                TimingMode != RestoreTimingMode.Speed)
            {
                errors |= RestoreValidationError.InvalidTimingMode;
                return errors;
            }

            if (TimingMode == RestoreTimingMode.Duration)
            {
                if (!IsFinite(DurationSeconds) ||
                    DurationSeconds < MinimumDurationSeconds ||
                    DurationSeconds > MaximumDurationSeconds)
                {
                    errors |= RestoreValidationError.InvalidDuration;
                }
            }
            else if (!IsFinite(SpeedMetersPerSecond) ||
                     SpeedMetersPerSecond < MinimumSpeedMetersPerSecond ||
                     SpeedMetersPerSecond > MaximumSpeedMetersPerSecond)
            {
                errors |= RestoreValidationError.InvalidSpeed;
            }

            return errors;
        }

        public bool Equals(RestoreOptions other)
        {
            return Mode == other.Mode &&
                   TimingMode == other.TimingMode &&
                   DurationSeconds.Equals(other.DurationSeconds) &&
                   SpeedMetersPerSecond.Equals(other.SpeedMetersPerSecond);
        }

        public override bool Equals(object obj)
        {
            return obj is RestoreOptions other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Mode;
                hash = (hash * 397) ^ (int)TimingMode;
                hash = (hash * 397) ^ DurationSeconds.GetHashCode();
                hash = (hash * 397) ^ SpeedMetersPerSecond.GetHashCode();
                return hash;
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public enum RestoreCommandScope
    {
        CurrentTarget = 0,
        SpecificTarget = 1,
        AllTargets = 2,
        TargetGroup = 3
    }

    public enum RestoreOutcome
    {
        Completed = 0,
        CancelledByImpact = 1,
        SupersededByRestore = 2
    }

    public enum RestoreCommandStatus
    {
        Accepted = 0,
        InvalidOptions = 1,
        ClockUnavailable = 2,
        TimelineModeRejected = 3,
        NoCurrentTarget = 4,
        TargetNotFound = 5,
        RegistryEmpty = 6,
        TargetUnavailable = 7,
        PartiallyAccepted = 8,
        InvalidTargetGroup = 9
    }

    /// <summary>
    /// Statistics for the current deformation epoch. Lifetime profiler/upload/recook counters are
    /// deliberately separate and remain monotonic when this value returns to default on restore.
    /// </summary>
    public readonly struct DeformationStatistics : IEquatable<DeformationStatistics>
    {
        internal DeformationStatistics(
            long acceptedRequestCount,
            long processedRequestCount,
            long affectedVertexCount,
            long cumulativeClampCount,
            long triangleBackoffCount,
            long triangleSafetyRejectionCount)
        {
            AcceptedRequestCount = acceptedRequestCount;
            ProcessedRequestCount = processedRequestCount;
            AffectedVertexCount = affectedVertexCount;
            CumulativeClampCount = cumulativeClampCount;
            TriangleBackoffCount = triangleBackoffCount;
            TriangleSafetyRejectionCount = triangleSafetyRejectionCount;
        }

        public long AcceptedRequestCount { get; }
        public long ProcessedRequestCount { get; }
        public long AffectedVertexCount { get; }
        public long CumulativeClampCount { get; }
        public long TriangleBackoffCount { get; }
        public long TriangleSafetyRejectionCount { get; }

        public bool IsEmpty =>
            AcceptedRequestCount == 0L &&
            ProcessedRequestCount == 0L &&
            AffectedVertexCount == 0L &&
            CumulativeClampCount == 0L &&
            TriangleBackoffCount == 0L &&
            TriangleSafetyRejectionCount == 0L;

        public bool Equals(DeformationStatistics other)
        {
            return AcceptedRequestCount == other.AcceptedRequestCount &&
                   ProcessedRequestCount == other.ProcessedRequestCount &&
                   AffectedVertexCount == other.AffectedVertexCount &&
                   CumulativeClampCount == other.CumulativeClampCount &&
                   TriangleBackoffCount == other.TriangleBackoffCount &&
                   TriangleSafetyRejectionCount == other.TriangleSafetyRejectionCount;
        }

        public override bool Equals(object obj)
        {
            return obj is DeformationStatistics other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = AcceptedRequestCount.GetHashCode();
                hash = (hash * 397) ^ ProcessedRequestCount.GetHashCode();
                hash = (hash * 397) ^ AffectedVertexCount.GetHashCode();
                hash = (hash * 397) ^ CumulativeClampCount.GetHashCode();
                hash = (hash * 397) ^ TriangleBackoffCount.GetHashCode();
                hash = (hash * 397) ^ TriangleSafetyRejectionCount.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>
    /// Immutable descriptor of factual target state at a restore boundary. Geometry arrays stay
    /// owned by DeformableMesh; a future GeometryTrack can resolve the exact state by generation
    /// and hash without RestorePatch aliasing mutable vertex buffers.
    /// </summary>
    public readonly struct RestoreStateSnapshot
    {
        internal RestoreStateSnapshot(
            uint targetId,
            long geometryGeneration,
            int vertexCount,
            ulong positionStateHash,
            Bounds renderBounds,
            bool isExactOriginal,
            bool geometryDirty,
            bool colliderDirty,
            long colliderSyncedGeneration,
            int pendingRequestCount,
            DeformationStatistics deformationStatistics)
        {
            TargetId = targetId;
            GeometryGeneration = geometryGeneration;
            VertexCount = vertexCount;
            PositionStateHash = positionStateHash;
            RenderBounds = renderBounds;
            IsExactOriginal = isExactOriginal;
            GeometryDirty = geometryDirty;
            ColliderDirty = colliderDirty;
            ColliderSyncedGeneration = colliderSyncedGeneration;
            PendingRequestCount = pendingRequestCount;
            DeformationStatistics = deformationStatistics;
        }

        public uint TargetId { get; }
        public long GeometryGeneration { get; }
        public int VertexCount { get; }
        public ulong PositionStateHash { get; }
        public Bounds RenderBounds { get; }
        public bool IsExactOriginal { get; }
        public bool GeometryDirty { get; }
        public bool ColliderDirty { get; }
        public long ColliderSyncedGeneration { get; }
        public int PendingRequestCount { get; }
        public DeformationStatistics DeformationStatistics { get; }
    }

    public readonly struct RestorePatch
    {
        internal RestorePatch(
            RestoreStateSnapshot before,
            RestoreStateSnapshot after)
        {
            Before = before;
            After = after;
        }

        public RestoreStateSnapshot Before { get; }
        public RestoreStateSnapshot After { get; }
    }

    /// <summary>
    /// Terminal, recordable restore event. Recorder/replay UI is intentionally outside Stage 14.
    /// </summary>
    public readonly struct RestoreEvent
    {
        internal RestoreEvent(
            SimulationTimestamp commandTimestamp,
            RestoreCommandScope scope,
            uint requestedTargetId,
            RestoreOptions options,
            double effectiveDurationSeconds,
            RestoreOutcome outcome,
            RestorePatch patch)
        {
            CommandTimestamp = commandTimestamp;
            Scope = scope;
            RequestedTargetId = requestedTargetId;
            Options = options;
            EffectiveDurationSeconds = effectiveDurationSeconds;
            Outcome = outcome;
            Patch = patch;
        }

        public SimulationTimestamp CommandTimestamp { get; }
        public RestoreCommandScope Scope { get; }
        public uint RequestedTargetId { get; }
        public RestoreOptions Options { get; }
        public double EffectiveDurationSeconds { get; }
        public RestoreOutcome Outcome { get; }
        public RestorePatch Patch { get; }

        public bool IsClockOrdered => CommandTimestamp.IsClockIssued;
    }

    public readonly struct RestoreCommandResult
    {
        internal RestoreCommandResult(
            RestoreCommandStatus status,
            RestoreCommandScope scope,
            uint requestedTargetId,
            int requestedTargetCount,
            int acceptedTargetCount,
            SimulationTimestamp commandTimestamp,
            RestoreValidationError validationErrors)
        {
            Status = status;
            Scope = scope;
            RequestedTargetId = requestedTargetId;
            RequestedTargetCount = requestedTargetCount;
            AcceptedTargetCount = acceptedTargetCount;
            CommandTimestamp = commandTimestamp;
            ValidationErrors = validationErrors;
        }

        public RestoreCommandStatus Status { get; }
        public RestoreCommandScope Scope { get; }
        public uint RequestedTargetId { get; }
        public int RequestedTargetCount { get; }
        public int AcceptedTargetCount { get; }
        public SimulationTimestamp CommandTimestamp { get; }
        public RestoreValidationError ValidationErrors { get; }

        public bool Accepted =>
            Status == RestoreCommandStatus.Accepted ||
            Status == RestoreCommandStatus.PartiallyAccepted;
    }

    internal readonly struct RestoreCommand
    {
        internal RestoreCommand(
            SimulationTimestamp timestamp,
            RestoreCommandScope scope,
            uint requestedTargetId,
            RestoreOptions options)
        {
            Timestamp = timestamp;
            Scope = scope;
            RequestedTargetId = requestedTargetId;
            Options = options;
        }

        internal SimulationTimestamp Timestamp { get; }
        internal RestoreCommandScope Scope { get; }
        internal uint RequestedTargetId { get; }
        internal RestoreOptions Options { get; }
    }
}
