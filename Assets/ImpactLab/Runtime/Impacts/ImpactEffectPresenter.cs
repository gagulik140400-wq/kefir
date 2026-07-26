using System;
using ImpactLab.Deformation;
using ImpactLab.Simulation;
using Unity.Profiling;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// Presentation-only consumer of accepted deformation events. Physics and mesh response stay
    /// owned by DeformableMesh; this component only routes stable effect IDs into warmed pools.
    /// </summary>
    [AddComponentMenu("Impact Lab/Impacts/Impact Effect Presenter")]
    [DefaultExecutionOrder(-70)]
    [DisallowMultipleComponent]
    public sealed class ImpactEffectPresenter : MonoBehaviour
    {
        public const int RequiredMaterialProfileCount = 5;
        public const int MinimumSourceCount = 5;
        public const int MaximumSourceCount = 64;
        public const int MinimumRecordedDedupeCapacity = 8;
        public const int MaximumRecordedDedupeCapacity = 1024;

        private static readonly ProfilerMarker PresentMarker =
            new ProfilerMarker("ImpactLab.ImpactEffectPresenter.Present");
        private static readonly ProfilerMarker TickMarker =
            new ProfilerMarker("ImpactLab.ImpactEffectPresenter.Tick");

        [SerializeField]
        [Tooltip("All persistent Polygon 17 DeformableMesh tracks, including every segmented soft-target track. Accepted deformation events are subscribed without scene searches.")]
        private DeformableMesh[] sources = new DeformableMesh[0];

        [SerializeField]
        [Tooltip("Exactly one validated presentation profile for Wood, Basalt, Steel, Concrete and Soft Target.")]
        private MaterialImpactEffectProfile[] profiles =
            new MaterialImpactEffectProfile[0];

        [SerializeField]
        [Range(MinimumRecordedDedupeCapacity, MaximumRecordedDedupeCapacity)]
        [Tooltip("Fixed replay-event history used to suppress repeated slider callbacks without allocating collections.")]
        private int recordedDedupeCapacity = 128;

        private ProfilePool[] profilePools;
        private ReplayKey[] recordedKeys;
        private int recordedKeyCount;
        private int nextRecordedKeyIndex;
        private ISimulationClock clock;
        private bool initialized;
        private bool sourcesSubscribed;
        private bool clockSubscribed;
        private string lastInitializationError = string.Empty;
        private long liveRequestCount;
        private long recordedRequestCount;
        private long presentedCount;
        private long visualEmissionCount;
        private long audioEmissionCount;
        private long activeInstanceReuseCount;
        private long duplicateSuppressionCount;
        private long policySuppressionCount;
        private long scrubbingSuppressionCount;
        private long unknownProfileCount;

        public bool IsInitialized => initialized;

        public string LastInitializationError => lastInitializationError;

        public int ProfileCount => initialized && profilePools != null
            ? profilePools.Length
            : 0;

        public int SourceCount => initialized && sources != null
            ? sources.Length
            : 0;

        public event Action<ImpactEffectPresentationEvent> PresentationOccurred;

        public ImpactEffectPresenterDiagnostics Diagnostics
        {
            get
            {
                int prewarmedCount = 0;
                int activeCount = 0;
                if (profilePools != null)
                {
                    for (int index = 0; index < profilePools.Length; index++)
                    {
                        ProfilePool pool = profilePools[index];
                        if (pool == null)
                        {
                            continue;
                        }

                        prewarmedCount += pool.Capacity;
                        activeCount += pool.ActiveCount;
                    }
                }

                return new ImpactEffectPresenterDiagnostics(
                    ProfileCount,
                    SourceCount,
                    prewarmedCount,
                    activeCount,
                    liveRequestCount,
                    recordedRequestCount,
                    presentedCount,
                    visualEmissionCount,
                    audioEmissionCount,
                    activeInstanceReuseCount,
                    duplicateSuppressionCount,
                    policySuppressionCount,
                    scrubbingSuppressionCount,
                    unknownProfileCount);
            }
        }

        private void Awake()
        {
            if (!Initialize())
            {
                Debug.LogError(
                    "[ImpactLab] ImpactEffectPresenter initialization failed: " +
                    lastInitializationError,
                    this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (!initialized && !Initialize())
            {
                enabled = false;
                return;
            }

            SubscribeSources();
            TryBindClock();
        }

        private void OnDisable()
        {
            UnsubscribeSources();
            UnsubscribeClock();
            ClearActiveEffects();
            ClearRecordedDedupe();
        }

        private void Update()
        {
            if (!initialized)
            {
                return;
            }

            TryBindClock();
            using (TickMarker.Auto())
            {
                TickPools(ResolvePresentationTimeSeconds());
            }
        }

        private void OnDestroy()
        {
            UnsubscribeSources();
            UnsubscribeClock();
            ClearActiveEffects();
            DestroyPools();
            recordedKeys = null;
            recordedKeyCount = 0;
            nextRecordedKeyIndex = 0;
            clock = null;
            initialized = false;
            PresentationOccurred = null;
        }

        /// <summary>
        /// Validates all five material routes and creates every effect instance up front. Runtime
        /// shot/impact paths never call Instantiate or Destroy.
        /// </summary>
        public bool Initialize()
        {
            if (initialized)
            {
                return true;
            }

            lastInitializationError = string.Empty;
            if (!ValidateConfiguration())
            {
                return false;
            }

            recordedDedupeCapacity = Mathf.Clamp(
                recordedDedupeCapacity,
                MinimumRecordedDedupeCapacity,
                MaximumRecordedDedupeCapacity);
            profilePools = new ProfilePool[profiles.Length];
            int globalPoolSlotId = 1;
            for (int profileIndex = 0;
                 profileIndex < profiles.Length;
                 profileIndex++)
            {
                MaterialImpactEffectProfile profile = profiles[profileIndex];
                ProfilePool pool = new ProfilePool(profile);
                if (!pool.Warm(transform, ref globalPoolSlotId))
                {
                    lastInitializationError =
                        "Could not warm presentation profile '" + profile.name +
                        "'. Its prefab root must have ImpactEffectInstance, one " +
                        "non-playing AudioSource, and resettable visual components.";
                    pool.DestroyInstances();
                    DestroyPools();
                    return false;
                }

                profilePools[profileIndex] = pool;
            }

            recordedKeys = new ReplayKey[recordedDedupeCapacity];
            initialized = true;
            if (isActiveAndEnabled)
            {
                SubscribeSources();
                TryBindClock();
            }

            return true;
        }

        /// <summary>
        /// Presents an accepted event stored by replay. Full includes licensed one-shot audio,
        /// VisualOnly is silent, and Suppressed records no pooled work.
        /// </summary>
        public ImpactEffectPresentationResult PresentRecorded(
            in ImpactEffectEvent sourceEvent,
            ImpactEffectReplayPolicy policy)
        {
            recordedRequestCount++;
            return PresentInternal(in sourceEvent, policy, recordedReplay: true);
        }

        /// <summary>
        /// Clears every transient and the fixed replay history. Replay should call this when a new
        /// playback pass intentionally begins from a previously visited timestamp.
        /// </summary>
        public void ClearRecordedReplayState()
        {
            ClearActiveEffects();
            ClearRecordedDedupe();
        }

        /// <summary>Returns every live instance after fully clearing particles, trails and audio.</summary>
        public void ClearActiveEffects()
        {
            if (profilePools == null)
            {
                return;
            }

            for (int index = 0; index < profilePools.Length; index++)
            {
                profilePools[index]?.ReturnAll();
            }
        }

#if UNITY_EDITOR
        public void ConfigureForEditor(
            DeformableMesh[] configuredSources,
            MaterialImpactEffectProfile[] configuredProfiles,
            int configuredRecordedDedupeCapacity = 128)
        {
            if (Application.isPlaying)
            {
                throw new InvalidOperationException(
                    "ImpactEffectPresenter editor configuration is authoring-only.");
            }

            sources = configuredSources ??
                throw new ArgumentNullException(nameof(configuredSources));
            profiles = configuredProfiles ??
                throw new ArgumentNullException(nameof(configuredProfiles));
            recordedDedupeCapacity = Mathf.Clamp(
                configuredRecordedDedupeCapacity,
                MinimumRecordedDedupeCapacity,
                MaximumRecordedDedupeCapacity);
        }
#endif

        internal void ConfigureForTests(
            DeformableMesh[] configuredSources,
            MaterialImpactEffectProfile[] configuredProfiles,
            ISimulationClock configuredClock,
            int configuredRecordedDedupeCapacity = 16)
        {
            if (initialized)
            {
                throw new InvalidOperationException(
                    "ConfigureForTests must run before initialization.");
            }

            sources = configuredSources ??
                throw new ArgumentNullException(nameof(configuredSources));
            profiles = configuredProfiles ??
                throw new ArgumentNullException(nameof(configuredProfiles));
            clock = configuredClock;
            recordedDedupeCapacity = Mathf.Clamp(
                configuredRecordedDedupeCapacity,
                MinimumRecordedDedupeCapacity,
                MaximumRecordedDedupeCapacity);
        }

        internal ImpactEffectInstance GetPooledInstanceForTests(
            int profileIndex,
            int instanceIndex)
        {
            if (profilePools == null ||
                profileIndex < 0 ||
                profileIndex >= profilePools.Length)
            {
                return null;
            }

            return profilePools[profileIndex].GetInstance(instanceIndex);
        }

        internal void TickForTests(double presentationTimeSeconds)
        {
            TickPools(presentationTimeSeconds);
        }

        private ImpactEffectPresentationResult PresentInternal(
            in ImpactEffectEvent sourceEvent,
            ImpactEffectReplayPolicy policy,
            bool recordedReplay)
        {
            using (PresentMarker.Auto())
            {
                if (!initialized || !isActiveAndEnabled)
                {
                    return CreateResult(
                        ImpactEffectPresentationStatus.NotInitialized,
                        default,
                        policy);
                }

                if (!IsValidEvent(in sourceEvent))
                {
                    return CreateResult(
                        ImpactEffectPresentationStatus.InvalidEvent,
                        default,
                        policy);
                }

                if (policy < ImpactEffectReplayPolicy.Full ||
                    policy > ImpactEffectReplayPolicy.Suppressed)
                {
                    return CreateResult(
                        ImpactEffectPresentationStatus.InvalidPolicy,
                        default,
                        policy);
                }

                ProfilePool pool = FindPool(sourceEvent.StableEffectId);
                if (pool == null)
                {
                    unknownProfileCount++;
                    ImpactEffectPresentationSignature unresolvedSignature =
                        new ImpactEffectPresentationSignature(
                            sourceEvent.StableEffectId,
                            ImpactMaterialKind.Unspecified);
                    return CreateResult(
                        ImpactEffectPresentationStatus.UnknownEffectProfile,
                        in unresolvedSignature,
                        policy);
                }

                ImpactEffectPresentationSignature signature = pool.Signature;
                if (policy == ImpactEffectReplayPolicy.Suppressed)
                {
                    policySuppressionCount++;
                    return CreateResult(
                        ImpactEffectPresentationStatus.SuppressedByPolicy,
                        in signature,
                        policy);
                }

                if (IsScrubbing())
                {
                    scrubbingSuppressionCount++;
                    return CreateResult(
                        ImpactEffectPresentationStatus.SuppressedWhileScrubbing,
                        in signature,
                        policy);
                }

                ReplayKey replayKey = default;
                if (recordedReplay)
                {
                    replayKey = new ReplayKey(in sourceEvent);
                    if (ContainsRecordedKey(in replayKey))
                    {
                        duplicateSuppressionCount++;
                        return CreateResult(
                            ImpactEffectPresentationStatus.DuplicateRecordedEvent,
                            in signature,
                            policy);
                    }
                }

                bool includeAudio = policy == ImpactEffectReplayPolicy.Full;
                if (!pool.TryEmit(
                        in sourceEvent,
                        includeAudio,
                        ResolvePresentationTimeSeconds(),
                        out int poolSlotId,
                        out bool visualPlayed,
                        out bool audioPlayed,
                        out bool reusedActiveInstance))
                {
                    return CreateResult(
                        ImpactEffectPresentationStatus.PoolUnavailable,
                        in signature,
                        policy);
                }

                if (recordedReplay)
                {
                    AddRecordedKey(in replayKey);
                }

                ImpactEffectPresentationResult result =
                    new ImpactEffectPresentationResult(
                        ImpactEffectPresentationStatus.Presented,
                        in signature,
                        policy,
                        poolSlotId,
                        visualPlayed,
                        audioPlayed,
                        reusedActiveInstance);
                presentedCount++;
                if (visualPlayed)
                {
                    visualEmissionCount++;
                }

                if (audioPlayed)
                {
                    audioEmissionCount++;
                }

                if (reusedActiveInstance)
                {
                    activeInstanceReuseCount++;
                }

                PresentationOccurred?.Invoke(
                    new ImpactEffectPresentationEvent(
                        in sourceEvent,
                        in result,
                        recordedReplay));
                return result;
            }
        }

        private void HandleAcceptedImpact(ImpactEffectEvent sourceEvent)
        {
            liveRequestCount++;
            PresentInternal(
                in sourceEvent,
                ImpactEffectReplayPolicy.Full,
                recordedReplay: false);
        }

        private void HandleSimulationModeChanged(SimulationModeChanged change)
        {
            if (change.CurrentMode == SimulationMode.Scrubbing)
            {
                // Scrub callbacks can arrive many times per drag. Heavy one-shots are cleared and
                // never enqueued while the authoritative clock reports Scrubbing.
                ClearActiveEffects();
                ClearRecordedDedupe();
            }
            else if (change.PreviousMode == SimulationMode.Scrubbing)
            {
                // The first event of the subsequent playback pass is intentionally eligible.
                ClearRecordedDedupe();
            }
        }

        private bool ValidateConfiguration()
        {
            if (profiles == null ||
                profiles.Length != RequiredMaterialProfileCount)
            {
                lastInitializationError =
                    "Exactly five material presentation profiles are required.";
                return false;
            }

            if (sources == null ||
                sources.Length < MinimumSourceCount ||
                sources.Length > MaximumSourceCount)
            {
                lastInitializationError =
                    "Between five and 64 persistent DeformableMesh sources are required.";
                return false;
            }

            for (int profileIndex = 0;
                 profileIndex < profiles.Length;
                 profileIndex++)
            {
                MaterialImpactEffectProfile profile = profiles[profileIndex];
                if (profile == null)
                {
                    lastInitializationError =
                        "Material presentation profile slot " + profileIndex +
                        " is null.";
                    return false;
                }

                if (profile.Validate() != MaterialImpactEffectValidationError.None)
                {
                    lastInitializationError =
                        "Material profile '" + profile.name +
                        "' failed its legacy data validation.";
                    return false;
                }

                MaterialImpactEffectPresentationValidationError presentationErrors =
                    profile.ValidatePresentation();
                if (presentationErrors !=
                    MaterialImpactEffectPresentationValidationError.None)
                {
                    lastInitializationError =
                        "Material profile '" + profile.name +
                        "' failed presentation validation: " + presentationErrors;
                    return false;
                }

                for (int previousIndex = 0;
                     previousIndex < profileIndex;
                     previousIndex++)
                {
                    MaterialImpactEffectProfile previous = profiles[previousIndex];
                    if (ReferenceEquals(previous, profile) ||
                        previous.StableEffectId == profile.StableEffectId)
                    {
                        lastInitializationError =
                            "Presentation profiles must have unique stable effect IDs.";
                        return false;
                    }

                    if (previous.MaterialKind == profile.MaterialKind)
                    {
                        lastInitializationError =
                            "Presentation profiles must contain each material kind once.";
                        return false;
                    }
                }
            }

            for (int sourceIndex = 0;
                 sourceIndex < sources.Length;
                 sourceIndex++)
            {
                DeformableMesh source = sources[sourceIndex];
                if (source == null || source.StableTargetId == 0u)
                {
                    lastInitializationError =
                        "Deformable source slot " + sourceIndex +
                        " is null or has no stable target ID.";
                    return false;
                }

                for (int previousIndex = 0;
                     previousIndex < sourceIndex;
                     previousIndex++)
                {
                    DeformableMesh previous = sources[previousIndex];
                    if (ReferenceEquals(previous, source) ||
                        previous.StableTargetId == source.StableTargetId)
                    {
                        lastInitializationError =
                            "Deformable sources must have unique stable target IDs.";
                        return false;
                    }
                }

                DeformationProfile deformationProfile = source.DeformationProfile;
                MaterialImpactEffectProfile sourceEffectProfile =
                    deformationProfile != null
                        ? deformationProfile.EffectProfile
                        : null;
                if (sourceEffectProfile == null ||
                    FindConfiguredProfile(sourceEffectProfile.StableEffectId) == null)
                {
                    lastInitializationError =
                        "Every configured source must route to one of the five " +
                        "presentation profiles.";
                    return false;
                }
            }

            // Polygon 17 currently has 16 physical deformation tracks across five logical
            // targets. Requiring coverage (rather than exactly five components) keeps every soft
            // segment subscribed while proving that no material route is accidentally omitted.
            for (int profileIndex = 0;
                 profileIndex < profiles.Length;
                 profileIndex++)
            {
                int stableEffectId = profiles[profileIndex].StableEffectId;
                bool hasSource = false;
                for (int sourceIndex = 0;
                     sourceIndex < sources.Length;
                     sourceIndex++)
                {
                    DeformationProfile deformationProfile =
                        sources[sourceIndex].DeformationProfile;
                    MaterialImpactEffectProfile sourceEffectProfile =
                        deformationProfile != null
                            ? deformationProfile.EffectProfile
                            : null;
                    if (sourceEffectProfile != null &&
                        sourceEffectProfile.StableEffectId == stableEffectId)
                    {
                        hasSource = true;
                        break;
                    }
                }

                if (!hasSource)
                {
                    lastInitializationError =
                        "Every material presentation profile must be used by at least " +
                        "one configured deformation source.";
                    return false;
                }
            }

            return true;
        }

        private MaterialImpactEffectProfile FindConfiguredProfile(int stableEffectId)
        {
            for (int index = 0; index < profiles.Length; index++)
            {
                MaterialImpactEffectProfile profile = profiles[index];
                if (profile != null && profile.StableEffectId == stableEffectId)
                {
                    return profile;
                }
            }

            return null;
        }

        private ProfilePool FindPool(int stableEffectId)
        {
            if (profilePools == null)
            {
                return null;
            }

            for (int index = 0; index < profilePools.Length; index++)
            {
                ProfilePool pool = profilePools[index];
                if (pool != null && pool.Signature.StableEffectId == stableEffectId)
                {
                    return pool;
                }
            }

            return null;
        }

        private void SubscribeSources()
        {
            if (!initialized || sourcesSubscribed || !isActiveAndEnabled)
            {
                return;
            }

            for (int index = 0; index < sources.Length; index++)
            {
                sources[index].ImpactEffectEmitted += HandleAcceptedImpact;
            }

            sourcesSubscribed = true;
        }

        private void UnsubscribeSources()
        {
            if (!sourcesSubscribed || sources == null)
            {
                return;
            }

            for (int index = 0; index < sources.Length; index++)
            {
                DeformableMesh source = sources[index];
                if (source != null)
                {
                    source.ImpactEffectEmitted -= HandleAcceptedImpact;
                }
            }

            sourcesSubscribed = false;
        }

        private void TryBindClock()
        {
            if (clock != null && clock.IsDisposed)
            {
                UnsubscribeClock();
                clock = null;
            }

            if (clock == null)
            {
                ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
                clock = bootstrap != null ? bootstrap.SimulationClock : null;
            }

            if (!clockSubscribed &&
                clock != null &&
                !clock.IsDisposed &&
                isActiveAndEnabled)
            {
                clock.ModeChanged += HandleSimulationModeChanged;
                clockSubscribed = true;
            }
        }

        private void UnsubscribeClock()
        {
            if (clockSubscribed && clock != null && !clock.IsDisposed)
            {
                clock.ModeChanged -= HandleSimulationModeChanged;
            }

            clockSubscribed = false;
        }

        private bool IsScrubbing()
        {
            return clock != null &&
                   !clock.IsDisposed &&
                   clock.Mode == SimulationMode.Scrubbing;
        }

        private double ResolvePresentationTimeSeconds()
        {
            return clock != null && !clock.IsDisposed
                ? clock.UnscaledUiTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private void TickPools(double presentationTimeSeconds)
        {
            if (!initialized ||
                profilePools == null ||
                double.IsNaN(presentationTimeSeconds) ||
                double.IsInfinity(presentationTimeSeconds))
            {
                return;
            }

            for (int index = 0; index < profilePools.Length; index++)
            {
                profilePools[index].Tick(presentationTimeSeconds);
            }
        }

        private bool ContainsRecordedKey(in ReplayKey key)
        {
            for (int index = 0; index < recordedKeyCount; index++)
            {
                if (recordedKeys[index].Equals(key))
                {
                    return true;
                }
            }

            return false;
        }

        private void AddRecordedKey(in ReplayKey key)
        {
            if (recordedKeys == null || recordedKeys.Length == 0)
            {
                return;
            }

            recordedKeys[nextRecordedKeyIndex] = key;
            nextRecordedKeyIndex =
                (nextRecordedKeyIndex + 1) % recordedKeys.Length;
            if (recordedKeyCount < recordedKeys.Length)
            {
                recordedKeyCount++;
            }
        }

        private void ClearRecordedDedupe()
        {
            if (recordedKeys != null)
            {
                Array.Clear(recordedKeys, 0, recordedKeys.Length);
            }

            recordedKeyCount = 0;
            nextRecordedKeyIndex = 0;
        }

        private void DestroyPools()
        {
            if (profilePools == null)
            {
                return;
            }

            for (int index = 0; index < profilePools.Length; index++)
            {
                profilePools[index]?.DestroyInstances();
                profilePools[index] = null;
            }

            profilePools = null;
        }

        private static bool IsValidEvent(in ImpactEffectEvent sourceEvent)
        {
            return sourceEvent.IsValid &&
                   IsFinite(sourceEvent.WorldPointMeters) &&
                   IsFinite(sourceEvent.DisplacementDirectionWorld) &&
                   IsFiniteNonNegative(sourceEvent.ResponseRadiusMeters) &&
                   IsFiniteNonNegative(sourceEvent.ResponseDepthMeters);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) &&
                   IsFinite(value.y) &&
                   IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFiniteNonNegative(float value)
        {
            return IsFinite(value) && value >= 0f;
        }

        private static ImpactEffectPresentationResult CreateResult(
            ImpactEffectPresentationStatus status,
            in ImpactEffectPresentationSignature signature,
            ImpactEffectReplayPolicy policy)
        {
            return new ImpactEffectPresentationResult(
                status,
                in signature,
                policy,
                poolSlotId: 0,
                visualPlayed: false,
                audioPlayed: false,
                reusedActiveInstance: false);
        }

        private void OnValidate()
        {
            recordedDedupeCapacity = Mathf.Clamp(
                recordedDedupeCapacity,
                MinimumRecordedDedupeCapacity,
                MaximumRecordedDedupeCapacity);
        }

        private readonly struct ReplayKey : IEquatable<ReplayKey>
        {
            public ReplayKey(in ImpactEffectEvent sourceEvent)
            {
                SequenceId = sourceEvent.Timestamp.SequenceId;
                TargetId = sourceEvent.TargetId;
                SourceId = sourceEvent.SourceId;
                StableEffectId = sourceEvent.StableEffectId;
            }

            private ulong SequenceId { get; }
            private uint TargetId { get; }
            private uint SourceId { get; }
            private int StableEffectId { get; }

            public bool Equals(ReplayKey other)
            {
                return SequenceId == other.SequenceId &&
                       TargetId == other.TargetId &&
                       SourceId == other.SourceId &&
                       StableEffectId == other.StableEffectId;
            }
        }

        private sealed class ProfilePool
        {
            private readonly MaterialImpactEffectProfile profile;
            private ImpactEffectInstance[] instances;
            private double[] expiryTimes;
            private int nextInstanceIndex;

            public ProfilePool(MaterialImpactEffectProfile configuredProfile)
            {
                profile = configuredProfile;
                Signature = configuredProfile.PresentationSignature;
            }

            public ImpactEffectPresentationSignature Signature { get; }

            public int Capacity => instances != null ? instances.Length : 0;

            public int ActiveCount
            {
                get
                {
                    int count = 0;
                    if (instances == null)
                    {
                        return count;
                    }

                    for (int index = 0; index < instances.Length; index++)
                    {
                        if (instances[index] != null && instances[index].IsActive)
                        {
                            count++;
                        }
                    }

                    return count;
                }
            }

            public bool Warm(Transform owner, ref int nextGlobalPoolSlotId)
            {
                if (profile == null ||
                    profile.ImpactVfxPrefab == null ||
                    owner == null)
                {
                    return false;
                }

                int capacity = profile.PoolCapacity;
                instances = new ImpactEffectInstance[capacity];
                expiryTimes = new double[capacity];
                for (int index = 0; index < capacity; index++)
                {
                    GameObject clone = UnityEngine.Object.Instantiate(
                        profile.ImpactVfxPrefab,
                        owner);
                    clone.name =
                        profile.ImpactVfxPrefab.name + "_Pool_" + (index + 1);
                    clone.SetActive(false);
                    if (!clone.TryGetComponent(out ImpactEffectInstance instance) ||
                        !instance.WarmUp(nextGlobalPoolSlotId))
                    {
                        DestroyGameObject(clone);
                        return false;
                    }

                    nextGlobalPoolSlotId++;
                    instances[index] = instance;
                }

                return true;
            }

            public bool TryEmit(
                in ImpactEffectEvent sourceEvent,
                bool includeAudio,
                double nowSeconds,
                out int poolSlotId,
                out bool visualPlayed,
                out bool audioPlayed,
                out bool reusedActiveInstance)
            {
                poolSlotId = 0;
                visualPlayed = false;
                audioPlayed = false;
                reusedActiveInstance = false;
                if (instances == null ||
                    instances.Length == 0 ||
                    double.IsNaN(nowSeconds) ||
                    double.IsInfinity(nowSeconds))
                {
                    return false;
                }

                int instanceIndex = nextInstanceIndex;
                nextInstanceIndex = (nextInstanceIndex + 1) % instances.Length;
                ImpactEffectInstance instance = instances[instanceIndex];
                if (instance == null)
                {
                    return false;
                }

                reusedActiveInstance = instance.IsActive;
                if (!instance.Play(
                        in sourceEvent,
                        profile,
                        includeAudio,
                        out visualPlayed,
                        out audioPlayed))
                {
                    instance.ReturnToPool();
                    expiryTimes[instanceIndex] = 0d;
                    return false;
                }

                expiryTimes[instanceIndex] =
                    nowSeconds + profile.EffectLifetimeSeconds;
                poolSlotId = instance.StablePoolSlotId;
                return true;
            }

            public void Tick(double nowSeconds)
            {
                if (instances == null)
                {
                    return;
                }

                for (int index = 0; index < instances.Length; index++)
                {
                    ImpactEffectInstance instance = instances[index];
                    if (instance != null &&
                        instance.IsActive &&
                        nowSeconds >= expiryTimes[index])
                    {
                        instance.ReturnToPool();
                        expiryTimes[index] = 0d;
                    }
                }
            }

            public void ReturnAll()
            {
                if (instances == null)
                {
                    return;
                }

                for (int index = 0; index < instances.Length; index++)
                {
                    ImpactEffectInstance instance = instances[index];
                    if (instance != null)
                    {
                        instance.ReturnToPool();
                    }

                    expiryTimes[index] = 0d;
                }
            }

            public ImpactEffectInstance GetInstance(int instanceIndex)
            {
                return instances != null &&
                       instanceIndex >= 0 &&
                       instanceIndex < instances.Length
                    ? instances[instanceIndex]
                    : null;
            }

            public void DestroyInstances()
            {
                if (instances == null)
                {
                    return;
                }

                for (int index = 0; index < instances.Length; index++)
                {
                    ImpactEffectInstance instance = instances[index];
                    if (instance != null)
                    {
                        instance.ReturnToPool();
                        DestroyGameObject(instance.gameObject);
                        instances[index] = null;
                    }
                }

                instances = null;
                expiryTimes = null;
                nextInstanceIndex = 0;
            }

            private static void DestroyGameObject(GameObject candidate)
            {
                if (candidate == null)
                {
                    return;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(candidate);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(candidate);
                }
            }
        }
    }
}
