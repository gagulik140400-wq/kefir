using System;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// Stable presentation-only material identity. Geometry continues to depend exclusively on
    /// DeformationProfile; these values route accepted effects and replay presentation.
    /// </summary>
    public enum ImpactMaterialKind
    {
        Unspecified = 0,
        Wood = 1,
        Basalt = 2,
        Steel = 3,
        Concrete = 4,
        SoftTarget = 5
    }

    [Flags]
    public enum MaterialImpactEffectPresentationValidationError
    {
        None = 0,
        InvalidMaterialKind = 1 << 0,
        MissingImpactVfxPrefab = 1 << 1,
        MissingImpactAudioClip = 1 << 2,
        InvalidPoolCapacity = 1 << 3,
        InvalidEffectLifetimeSeconds = 1 << 4,
        InvalidEffectScale = 1 << 5,
        InvalidAudioVolume = 1 << 6,
        InvalidAudioPitchJitter = 1 << 7
    }

    /// <summary>
    /// Compact routing signature stored independently from mutable Unity object references.
    /// StableEffectId remains the event key and MaterialKind makes replay filtering explicit.
    /// </summary>
    public readonly struct ImpactEffectPresentationSignature :
        IEquatable<ImpactEffectPresentationSignature>
    {
        public ImpactEffectPresentationSignature(
            int stableEffectId,
            ImpactMaterialKind materialKind)
        {
            StableEffectId = stableEffectId;
            MaterialKind = materialKind;
        }

        public int StableEffectId { get; }

        public ImpactMaterialKind MaterialKind { get; }

        public bool IsValid =>
            StableEffectId > 0 &&
            MaterialKind >= ImpactMaterialKind.Wood &&
            MaterialKind <= ImpactMaterialKind.SoftTarget;

        public bool Equals(ImpactEffectPresentationSignature other)
        {
            return StableEffectId == other.StableEffectId &&
                   MaterialKind == other.MaterialKind;
        }

        public override bool Equals(object obj)
        {
            return obj is ImpactEffectPresentationSignature other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (StableEffectId * 397) ^ (int)MaterialKind;
            }
        }

        public static bool operator ==(
            ImpactEffectPresentationSignature left,
            ImpactEffectPresentationSignature right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            ImpactEffectPresentationSignature left,
            ImpactEffectPresentationSignature right)
        {
            return !left.Equals(right);
        }
    }

    public enum ImpactEffectReplayPolicy
    {
        Full = 0,
        VisualOnly = 1,
        Suppressed = 2
    }

    public enum ImpactEffectPresentationStatus
    {
        None = 0,
        Presented = 1,
        NotInitialized = 2,
        InvalidEvent = 3,
        InvalidPolicy = 4,
        UnknownEffectProfile = 5,
        SuppressedByPolicy = 6,
        SuppressedWhileScrubbing = 7,
        DuplicateRecordedEvent = 8,
        PoolUnavailable = 9
    }

    public readonly struct ImpactEffectPresentationResult
    {
        internal ImpactEffectPresentationResult(
            ImpactEffectPresentationStatus status,
            in ImpactEffectPresentationSignature signature,
            ImpactEffectReplayPolicy policy,
            int poolSlotId,
            bool visualPlayed,
            bool audioPlayed,
            bool reusedActiveInstance)
        {
            Status = status;
            Signature = signature;
            Policy = policy;
            PoolSlotId = poolSlotId;
            VisualPlayed = visualPlayed;
            AudioPlayed = audioPlayed;
            ReusedActiveInstance = reusedActiveInstance;
        }

        public ImpactEffectPresentationStatus Status { get; }

        public ImpactEffectPresentationSignature Signature { get; }

        public ImpactEffectReplayPolicy Policy { get; }

        public int PoolSlotId { get; }

        public bool VisualPlayed { get; }

        public bool AudioPlayed { get; }

        public bool ReusedActiveInstance { get; }

        public bool Succeeded => Status == ImpactEffectPresentationStatus.Presented;
    }

    /// <summary>Replay-facing record of the presentation decision for one accepted impact.</summary>
    public readonly struct ImpactEffectPresentationEvent
    {
        internal ImpactEffectPresentationEvent(
            in ImpactEffectEvent sourceEvent,
            in ImpactEffectPresentationResult result,
            bool recordedReplay)
        {
            SourceEvent = sourceEvent;
            Result = result;
            RecordedReplay = recordedReplay;
        }

        public ImpactEffectEvent SourceEvent { get; }

        public ImpactEffectPresentationResult Result { get; }

        public bool RecordedReplay { get; }

        public ImpactEffectPresentationSignature Signature => Result.Signature;

        public ImpactEffectReplayPolicy Policy => Result.Policy;

        public bool IsValid => SourceEvent.IsValid && Result.Succeeded;
    }

    public readonly struct ImpactEffectPresenterDiagnostics
    {
        internal ImpactEffectPresenterDiagnostics(
            int profileCount,
            int sourceCount,
            int prewarmedInstanceCount,
            int activeInstanceCount,
            long liveRequestCount,
            long recordedRequestCount,
            long presentedCount,
            long visualEmissionCount,
            long audioEmissionCount,
            long activeInstanceReuseCount,
            long duplicateSuppressionCount,
            long policySuppressionCount,
            long scrubbingSuppressionCount,
            long unknownProfileCount)
        {
            ProfileCount = profileCount;
            SourceCount = sourceCount;
            PrewarmedInstanceCount = prewarmedInstanceCount;
            ActiveInstanceCount = activeInstanceCount;
            LiveRequestCount = liveRequestCount;
            RecordedRequestCount = recordedRequestCount;
            PresentedCount = presentedCount;
            VisualEmissionCount = visualEmissionCount;
            AudioEmissionCount = audioEmissionCount;
            ActiveInstanceReuseCount = activeInstanceReuseCount;
            DuplicateSuppressionCount = duplicateSuppressionCount;
            PolicySuppressionCount = policySuppressionCount;
            ScrubbingSuppressionCount = scrubbingSuppressionCount;
            UnknownProfileCount = unknownProfileCount;
        }

        public int ProfileCount { get; }
        public int SourceCount { get; }
        public int PrewarmedInstanceCount { get; }
        public int ActiveInstanceCount { get; }
        public long LiveRequestCount { get; }
        public long RecordedRequestCount { get; }
        public long PresentedCount { get; }
        public long VisualEmissionCount { get; }
        public long AudioEmissionCount { get; }
        public long ActiveInstanceReuseCount { get; }
        public long DuplicateSuppressionCount { get; }
        public long PolicySuppressionCount { get; }
        public long ScrubbingSuppressionCount { get; }
        public long UnknownProfileCount { get; }
    }
}
