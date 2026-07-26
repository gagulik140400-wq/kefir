using System;
using ImpactLab.Impacts;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using UnityEngine;
using UnityEngine.Serialization;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Deformation
{
    [Flags]
    public enum DeformableMeshInitializationFailure
    {
        None = 0,
        MissingProfile = 1 << 0,
        InvalidProfile = 1 << 1,
        MissingBakeData = 1 << 2,
        InvalidStableTargetId = 1 << 3,
        InvalidWorldTransform = 1 << 4,
        InvalidQueueCapacity = 1 << 5,
        RuntimeMeshDataFailed = 1 << 6,
        MissingMeshCollider = 1 << 7,
        InvalidMeshColliderTransform = 1 << 8,
        NonKinematicRigidbody = 1 << 9,
        RuntimeColliderSyncFailed = 1 << 10
    }

    /// <summary>
    /// Per-renderer deformation owner. It clones sharedMesh once, batches ordered requests in
    /// simulation phase 200, and delegates the render-frame upload to MeshUpdateBatcher.
    /// </summary>
    [AddComponentMenu("Impact Lab/Deformation/Deformable Mesh")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DeformableMesh :
        MonoBehaviour,
        IImpactReceiver,
        IImpactReceiverIdentity,
        ISimulationTickable
    {
        private const float TransformTolerance = 0.001f;
        private const int MaximumEffectEmittersPerTickAndSignature = 4;
        private const float EffectCoalesceRadiusMultiplier = 2.5f;

        [SerializeField]
        [Tooltip("Surface-only response profile. Weapon and object names are never inspected by the solver.")]
        private DeformationProfile deformationProfile;

        [SerializeField]
        [Tooltip("Editor-baked displacement groups and topology fingerprint matching this rendering Mesh.")]
        private DeformationMeshBakeData bakeData;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Stable non-zero replay track ID authored for this deformable shell. Scene-level uniqueness is validated by the future TargetGallery.")]
        private uint stableTargetId = 1u;

        [SerializeField]
        [Range(0.01f, 0.5f)]
        [Tooltip("Sparse local-space spatial cache cell size in meters. Built once; no runtime remesh/subdivision occurs.")]
        private float spatialCellSizeMeters = 0.08f;

        [SerializeField]
        [Range(1, 256)]
        [Tooltip("Maximum ordered deformation requests retained before a simulation tick processes them. Fixed-capacity to avoid hot-path allocations.")]
        private int pendingRequestCapacity = 64;

        [SerializeField]
        [Range(0, 8)]
        [Tooltip("Maximum deterministic half-step retries used when a proposed dent would flip or collapse a triangle.")]
        private int maximumTriangleBackoffSteps = 4;

        [SerializeField]
        [Range(0.01f, 0.5f)]
        [Tooltip("Minimum allowed triangle area as a fraction of its original area during the Stage 10 safety check.")]
        private float minimumTriangleAreaRatio = 0.05f;

        [SerializeField]
        [HideInInspector]
        [FormerlySerializedAs("recalculateNormalsReference")]
        private bool stage10NormalUpdateCompatibility = true;

        [SerializeField]
        [Tooltip("Development diagnostic: compare the incremental normal result with a preallocated full CPU area-weighted reference. Disabled in non-development players.")]
        private bool compareNormalsWithFullReference;

        [SerializeField]
        [Range(1, 16)]
        [Tooltip("Quiet simulation ticks before the Debounced tangent policy permits one full tangent rebuild.")]
        private int tangentDebounceTicks = 3;

        [SerializeField]
        [Tooltip("Optional same-object MeshCollider used only by non-StaticProxy policies. A separate runtime collision Mesh is created; the visual runtime Mesh is never assigned here.")]
        private MeshCollider deformableMeshCollider;

        private MeshFilter meshFilter;
        private RuntimeMeshData runtimeMeshData;
        private RuntimeColliderSync runtimeColliderSync;
        private DeformationProfileSnapshot profileSnapshot;
        private QueuedRequest[] pendingRequests;
        private ImpactEffectEvent[] impactEffectBuffer;
        private int pendingRequestCount;
        private bool hasLastQueuedTimestamp;
        private SimulationTimestamp lastQueuedTimestamp;
        private ISimulationClock clock;
        private ISimulationClock timestampEpochClock;
        private MeshUpdateBatcher meshUpdateBatcher;
        private TargetService targetService;
        private bool clockRegistered;
        private bool batcherRegistered;
        private bool targetServiceRegistered;
        private bool uploadScheduled;
        private bool scheduledPlanIncludesGeometry;
        private bool scheduledPlanIncludesTangents;
        private long plannedUploadCount;
        private long completedUploadCount;
        private DeformationResult lastQueueResult;
        private DeformationResult lastBatchResult;
        private DeformableMeshInitializationFailure initializationFailure;
        private bool hasLastDeformationTick;
        private long lastDeformationTick;
        private bool hasLastProcessedBatchTick;
        private long lastProcessedBatchTick;
        private int lastProcessedBatchHitCount;
        private bool impactEndBoundaryPending;
        private ulong impactEndBoundarySequenceId;
        private bool colliderDirty;
        private bool forceColliderSync;
        private bool colliderEndBoundaryPending;
        private ulong colliderEndBoundarySequenceId;
        private bool colliderEndBoundaryReady;
        private long geometryGeneration;
        private long colliderSyncedGeneration;
        private long acceptedRequestCount;
        private long processedRequestCount;
        private long affectedVertexCount;
        private long cumulativeClampCount;
        private long triangleBackoffCount;
        private long triangleSafetyRejectionCount;
        private long completedImpactBatchCount;
        private int lastBatchRawEffectCount;
        private int lastBatchEmittedEffectCount;
        private bool restoreLifecycleActive;
        private bool smoothRestoreAnimating;
        private bool restoreGeometryPatchPublished;
        private bool replayGeometryUpdateActive;
        private bool replayGeometryForceFullNormals;
        private int replayGeometryChangedVertexCount;
        private RestoreCommand activeRestoreCommand;
        private RestoreStateSnapshot activeRestoreBeforeState;
        private double restoreStartTimeSeconds;
        private double restoreEffectiveDurationSeconds;
        private float restoreNormalizedProgress;
        private bool hasLastRestoreEvent;
        private RestoreEvent lastRestoreEvent;
        private long completedRestoreCount;
        private long cancelledRestoreCount;
#if UNITY_EDITOR
        // Editor-only previews use a separate monotonic timestamp domain. It is never recorded
        // into a live TimelineRecorder and exists solely to exercise the already-owned runtime
        // mesh copy in edit mode.
        private ulong editorPreviewSequenceId;
#endif

        public DeformationProfile DeformationProfile => deformationProfile;
        public DeformationMeshBakeData BakeData => bakeData;
        public uint StableTargetId => stableTargetId;
        public bool IsInitialized => runtimeMeshData != null && !runtimeMeshData.IsDisposed;
        public DeformableMeshInitializationFailure InitializationFailure => initializationFailure;
        public Mesh SourceMesh => runtimeMeshData != null ? runtimeMeshData.SourceMesh : null;
        public Mesh RuntimeMesh => runtimeMeshData != null ? runtimeMeshData.RuntimeMesh : null;
        public IRuntimeMeshDataView RuntimeData => runtimeMeshData;
        public int PendingRequestCount => pendingRequestCount;
        public bool IsUploadScheduled => uploadScheduled;
        internal bool HasDirtyGeometry => IsInitialized && runtimeMeshData.HasDirtyGeometry;
        internal bool HasPendingMeshWork => IsInitialized && runtimeMeshData.IsDirty;
        public long PlannedUploadCount => plannedUploadCount;
        public long CompletedUploadCount => completedUploadCount;
        public int TangentDebounceTicks => tangentDebounceTicks;
        public ColliderUpdatePolicy ColliderPolicy => profileSnapshot.IsCreated
            ? profileSnapshot.ColliderPolicy
            : deformationProfile != null
                ? deformationProfile.ColliderPolicy
                : ColliderUpdatePolicy.StaticProxy;
        public float ColliderSyncIntervalSeconds => profileSnapshot.IsCreated
            ? profileSnapshot.ColliderSyncIntervalSeconds
            : deformationProfile != null
                ? deformationProfile.ColliderSyncIntervalSeconds
                : 0.15f;
        public bool IsColliderDirty => colliderDirty;
        public bool IsColliderSyncPending =>
            colliderDirty && ColliderPolicy != ColliderUpdatePolicy.StaticProxy;
        public double LastColliderSyncTimeSeconds => runtimeColliderSync != null
            ? runtimeColliderSync.LastSyncTimeSeconds
            : -1d;
        public long ColliderRecookCount => runtimeColliderSync != null
            ? runtimeColliderSync.RecookCount
            : 0L;
        public long LastColliderSyncStopwatchTicks => runtimeColliderSync != null
            ? runtimeColliderSync.LastSyncStopwatchTicks
            : 0L;
        public long GeometryGeneration => geometryGeneration;
        public long ColliderSyncedGeneration => colliderSyncedGeneration;
        public Mesh RuntimeColliderMesh => runtimeColliderSync != null
            ? runtimeColliderSync.RuntimeColliderMesh
            : null;
        public MeshCollider RuntimeMeshCollider => runtimeColliderSync != null
            ? runtimeColliderSync.MeshCollider
            : null;
        public DeformationResult LastQueueResult => lastQueueResult;
        public DeformationResult LastBatchResult => lastBatchResult;
        public DeformationBatchDiagnostics BatchDiagnostics =>
            new DeformationBatchDiagnostics(
                hasLastProcessedBatchTick ? lastProcessedBatchTick : -1L,
                lastProcessedBatchHitCount,
                completedImpactBatchCount,
                runtimeMeshData != null
                    ? runtimeMeshData.PositionUploadCount
                    : 0L,
                runtimeMeshData != null
                    ? runtimeMeshData.NormalSolveCount
                    : 0L,
                runtimeMeshData != null
                    ? runtimeMeshData.NormalUploadCount
                    : 0L,
                ColliderRecookCount,
                lastBatchRawEffectCount,
                lastBatchEmittedEffectCount);
        public DeformationStatistics CurrentDeformationStatistics =>
            new DeformationStatistics(
                acceptedRequestCount,
                processedRequestCount,
                affectedVertexCount,
                cumulativeClampCount,
                triangleBackoffCount,
                triangleSafetyRejectionCount);
        public bool IsRestoreActive => restoreLifecycleActive;
        public bool IsSmoothRestoreAnimating => smoothRestoreAnimating;
        public float RestoreNormalizedProgress => restoreNormalizedProgress;
        public double RestoreEffectiveDurationSeconds => restoreEffectiveDurationSeconds;
        public bool HasLastRestoreEvent => hasLastRestoreEvent;
        public RestoreEvent LastRestoreEvent => lastRestoreEvent;
        public long CompletedRestoreCount => completedRestoreCount;
        public long CancelledRestoreCount => cancelledRestoreCount;
        public SimulationTickPhase TickPhase => SimulationTickPhase.ImpactBatching;
        public int TickOrder => (int)stableTargetId;
        internal bool CanAcceptRestoreCommand => IsInitialized && isActiveAndEnabled;

        public event Action<RestoreEvent> RestoreEventCompleted;
        public event Action<ImpactEffectEvent> ImpactEffectEmitted;
        internal event DeformationPatchCaptureHandler GeometryPatchCommitted;

        private void Awake()
        {
            if (!TryInitialize(out DeformableMeshInitializationFailure failure) &&
                Application.isPlaying)
            {
                Debug.LogError(
                    "[ImpactLab] DeformableMesh initialization failed: " + failure,
                    this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (IsInitialized || TryInitialize(out _))
            {
                TryBindServices();
                TryScheduleDirtyUpload();
            }
        }

        private void Start()
        {
            TryBindServices();
        }

        private void OnDisable()
        {
            UnbindServices();
        }

        private void OnDestroy()
        {
            UnbindServices();
            DisposeRuntimeMesh();
        }

        public bool TryInitialize(out DeformableMeshInitializationFailure failure)
        {
            if (IsInitialized)
            {
                failure = DeformableMeshInitializationFailure.None;
                return true;
            }

            using (DeformationProfiler.Initialize.Auto())
            {
                // Stage 10 serialized this switch as the old full-reference path. Stage 11 always
                // uses correct incremental normals; a legacy false value must not disable them.
                if (!stage10NormalUpdateCompatibility)
                {
                    stage10NormalUpdateCompatibility = true;
                }

                failure = DeformableMeshInitializationFailure.None;
                MeshCollider colliderCandidate = null;
                if (deformationProfile == null)
                    failure |= DeformableMeshInitializationFailure.MissingProfile;
                else if (!deformationProfile.TryBuildSnapshot(
                             out profileSnapshot,
                             out _))
                    failure |= DeformableMeshInitializationFailure.InvalidProfile;
                if (bakeData == null)
                    failure |= DeformableMeshInitializationFailure.MissingBakeData;
                if (stableTargetId == 0u || stableTargetId > int.MaxValue)
                    failure |= DeformableMeshInitializationFailure.InvalidStableTargetId;
                if (!HasUnitWorldBasis(transform))
                    failure |= DeformableMeshInitializationFailure.InvalidWorldTransform;
                if (pendingRequestCapacity < 1 || pendingRequestCapacity > 256)
                    failure |= DeformableMeshInitializationFailure.InvalidQueueCapacity;

                if ((failure & (DeformableMeshInitializationFailure.MissingProfile |
                                DeformableMeshInitializationFailure.InvalidProfile)) == 0 &&
                    profileSnapshot.ColliderPolicy != ColliderUpdatePolicy.StaticProxy)
                {
                    colliderCandidate = deformableMeshCollider != null
                        ? deformableMeshCollider
                        : GetComponent<MeshCollider>();
                    if (colliderCandidate == null)
                    {
                        failure |= DeformableMeshInitializationFailure.MissingMeshCollider;
                    }
                    else
                    {
                        if (colliderCandidate.transform != transform)
                        {
                            failure |= DeformableMeshInitializationFailure.InvalidMeshColliderTransform;
                        }

                        // attachedRigidbody may remain null in EditMode before the physics scene
                        // has integrated a newly authored component. The hierarchy lookup keeps
                        // validation fail-closed in both authoring and player lifecycles.
                        Rigidbody attachedBody = colliderCandidate.attachedRigidbody != null
                            ? colliderCandidate.attachedRigidbody
                            : colliderCandidate.GetComponentInParent<Rigidbody>(true);
                        if (attachedBody != null && !attachedBody.isKinematic)
                        {
                            failure |= DeformableMeshInitializationFailure.NonKinematicRigidbody;
                        }
                    }
                }

                if (failure != DeformableMeshInitializationFailure.None)
                {
                    initializationFailure = failure;
                    return false;
                }

                meshFilter = GetComponent<MeshFilter>();
                if (!RuntimeMeshData.TryCreate(
                        meshFilter,
                        bakeData,
                        spatialCellSizeMeters,
                        profileSnapshot.MaximumCumulativeDisplacementMeters,
                        profileSnapshot.TangentQualityMode,
                        GetInstanceID(),
                        out RuntimeMeshData createdData,
                        out _))
                {
                    failure |= DeformableMeshInitializationFailure.RuntimeMeshDataFailed;
                    initializationFailure = failure;
                    return false;
                }

                runtimeMeshData = createdData;
                meshFilter.sharedMesh = runtimeMeshData.RuntimeMesh;
                if (profileSnapshot.ColliderPolicy != ColliderUpdatePolicy.StaticProxy &&
                    !RuntimeColliderSync.TryCreate(
                        colliderCandidate,
                        runtimeMeshData.SourceMesh,
                        GetInstanceID(),
                        out runtimeColliderSync,
                        out _))
                {
                    meshFilter.sharedMesh = runtimeMeshData.SourceMesh;
                    runtimeMeshData.Dispose();
                    runtimeMeshData = null;
                    failure |= DeformableMeshInitializationFailure.RuntimeColliderSyncFailed;
                    initializationFailure = failure;
                    return false;
                }

                pendingRequests = new QueuedRequest[pendingRequestCapacity];
                impactEffectBuffer =
                    new ImpactEffectEvent[pendingRequestCapacity];
                pendingRequestCount = 0;
                initializationFailure = DeformableMeshInitializationFailure.None;
                TryBindServices();
                return true;
            }
        }

        public void ReceiveImpact(in ImpactData impact)
        {
            TryQueueImpact(impact, out _);
        }

        public bool TryQueueImpact(in ImpactData impact, out DeformationResult result)
        {
            using (DeformationProfiler.QueueImpact.Auto())
            {
                if (!IsInitialized && !TryInitialize(out _))
                {
                    result = DeformationResult.Failure(
                        DeformationResultStatus.NotInitialized,
                        stableTargetId,
                        impact.Timestamp);
                    lastQueueResult = result;
                    return false;
                }

                TryBindServices();
                if (clock != null && !clock.IsDisposed &&
                    clock.Mode != SimulationMode.LiveRecording)
                {
                    result = DeformationResult.Failure(
                        DeformationResultStatus.SimulationNotLive,
                        stableTargetId,
                        impact.Timestamp);
                    lastQueueResult = result;
                    return false;
                }

                if (!ImpactResponseCalculator.TryCalculate(
                        impact,
                        profileSnapshot,
                        out ImpactResponse response,
                        out _))
                {
                    result = DeformationResult.Failure(
                        DeformationResultStatus.InvalidRequest,
                        stableTargetId,
                        impact.Timestamp);
                    lastQueueResult = result;
                    return false;
                }

                if (!DeformationRequest.TryCreate(
                        impact,
                        response,
                        out DeformationRequest request,
                        out DeformationRequestValidationError errors))
                {
                    result = DeformationResult.Failure(
                        DeformationResultStatus.InvalidRequest,
                        stableTargetId,
                        impact.Timestamp,
                        errors);
                    lastQueueResult = result;
                    return false;
                }

                return TryQueueRequest(request, out result);
            }
        }

        public bool TryQueueRequest(in DeformationRequest request, out DeformationResult result)
        {
            TryBindServices();
            DeformationRequestValidationError errors = request.Validate();
            if (!IsInitialized)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.NotInitialized,
                    stableTargetId,
                    request.Timestamp,
                    errors);
                lastQueueResult = result;
                return false;
            }

            if (!isActiveAndEnabled)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.ReceiverInactive,
                    stableTargetId,
                    request.Timestamp,
                    errors);
                lastQueueResult = result;
                return false;
            }

            if (Application.isPlaying &&
                (!clockRegistered || clock == null || clock.IsDisposed))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.SimulationClockUnavailable,
                    stableTargetId,
                    request.Timestamp,
                    errors);
                lastQueueResult = result;
                return false;
            }

            if (clock != null && !clock.IsDisposed &&
                clock.Mode != SimulationMode.LiveRecording)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.SimulationNotLive,
                    stableTargetId,
                    request.Timestamp,
                    errors);
                lastQueueResult = result;
                return false;
            }

            if (errors != DeformationRequestValidationError.None)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.InvalidRequest,
                    stableTargetId,
                    request.Timestamp,
                    errors);
                lastQueueResult = result;
                return false;
            }

            if (Mathf.Abs(
                    request.MaximumCumulativeDisplacementMeters -
                    profileSnapshot.MaximumCumulativeDisplacementMeters) > 0.000001f)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.IncompatibleProfile,
                    stableTargetId,
                    request.Timestamp);
                lastQueueResult = result;
                return false;
            }

            if (hasLastQueuedTimestamp &&
                (request.Timestamp.TickIndex < lastQueuedTimestamp.TickIndex ||
                 request.Timestamp.SequenceId <= lastQueuedTimestamp.SequenceId))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.OutOfOrder,
                    stableTargetId,
                    request.Timestamp);
                lastQueueResult = result;
                return false;
            }

            if (!HasUnitWorldBasis(transform))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.InvalidTransform,
                    stableTargetId,
                    request.Timestamp);
                lastQueueResult = result;
                return false;
            }

            Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
            Vector3 localPoint = worldToLocal.MultiplyPoint3x4(request.WorldPointMeters);
            Vector3 localDirection = worldToLocal.MultiplyVector(
                request.DisplacementDirectionWorld);
            if (!ImpactUnitValidator.IsFiniteVector(localPoint) ||
                !ImpactUnitValidator.TryNormalizeDirection(localDirection, out localDirection))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.InvalidTransform,
                    stableTargetId,
                    request.Timestamp);
                lastQueueResult = result;
                return false;
            }

            if (pendingRequestCount >= pendingRequests.Length)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.QueueFull,
                    stableTargetId,
                    request.Timestamp);
                lastQueueResult = result;
                return false;
            }

            // Only a fully validated, order-compatible request may interrupt restore. Invalid,
            // out-of-order or queue-full inputs leave the animation untouched. Cancellation keeps
            // the factual partial CPU state; the accepted impact continues from that geometry.
            RestoreEvent cancelledRestoreEvent = default;
            bool publishCancelledRestore = false;
            if (restoreLifecycleActive)
            {
                TryPublishRestoreGeometryPatch(
                    request.Timestamp,
                    activeRestoreCommand.Timestamp.SequenceId);
                cancelledRestoreEvent = CompleteRestoreLifecycle(
                    RestoreOutcome.CancelledByImpact,
                    false);
                publishCancelledRestore = true;
            }

            pendingRequests[pendingRequestCount++] = new QueuedRequest(
                request,
                localPoint,
                localDirection);
            acceptedRequestCount++;
            lastQueuedTimestamp = request.Timestamp;
            hasLastQueuedTimestamp = true;
            result = new DeformationResult(
                DeformationResultStatus.Queued,
                stableTargetId,
                request.Timestamp,
                1,
                0,
                0,
                0,
                0,
                0,
                0,
                false,
                DeformationRequestValidationError.None);
            lastQueueResult = result;
            if (publishCancelledRestore)
            {
                PublishRestoreEvent(cancelledRestoreEvent);
            }

            return true;
        }

        public void Tick(in SimulationTickContext context)
        {
            if (context.Mode == SimulationMode.LiveRecording)
            {
                AdvanceSmoothRestore(in context);
                ProcessPendingThroughTick(context.TickIndex);
                TryScheduleDebouncedTangent(context.TickIndex);
            }
        }

        internal DeformationResult ProcessPendingThroughTick(long inclusiveTickIndex)
        {
            if (!IsInitialized)
            {
                lastBatchResult = DeformationResult.Failure(
                    DeformationResultStatus.NotInitialized,
                    stableTargetId,
                    default);
                return lastBatchResult;
            }

            int dueCount = 0;
            while (dueCount < pendingRequestCount &&
                   pendingRequests[dueCount].Request.Timestamp.TickIndex <= inclusiveTickIndex)
            {
                dueCount++;
            }

            if (dueCount == 0)
            {
                TryScheduleDirtyUpload();
                return lastBatchResult;
            }

            int candidateGroups = 0;
            int affectedGroups = 0;
            int affectedVertices = 0;
            int clamps = 0;
            int backoffs = 0;
            int safetyRejected = 0;
            int emittedEffectEventCount = 0;
            int finalTickRawEffectCount = 0;
            int finalTickEmittedEffectCount = 0;
            int finalTickHitCount = 0;
            SimulationTimestamp finalTimestamp =
                pendingRequests[dueCount - 1].Request.Timestamp;

            if (!HasUnitWorldBasis(transform))
            {
                // The hit pose was captured when each request was accepted. A transient invalid
                // current basis must defer, not silently consume, those already accepted hits.
                lastBatchResult = new DeformationResult(
                    DeformationResultStatus.InvalidTransform,
                    stableTargetId,
                    finalTimestamp,
                    dueCount,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    false,
                    DeformationRequestValidationError.None);
                return lastBatchResult;
            }

            using (DeformationProfiler.ApplyBatch.Auto())
            {
                int tickGroupStart = 0;
                while (tickGroupStart < dueCount)
                {
                    int tickGroupEnd = tickGroupStart + 1;
                    while (tickGroupEnd < dueCount &&
                           BelongsToSameGeometryPatch(
                               pendingRequests[tickGroupStart].Request,
                               pendingRequests[tickGroupEnd].Request))
                    {
                        tickGroupEnd++;
                    }

                    int tickHitCount = tickGroupEnd - tickGroupStart;
                    int rawEffectStart = emittedEffectEventCount;
                    int rawEffectCount = 0;
                    RuntimeDentBatchApplication batchApplication;
                    runtimeMeshData.BeginImpactBatch();
                    try
                    {
                        for (int requestIndex = tickGroupStart;
                             requestIndex < tickGroupEnd;
                             requestIndex++)
                        {
                            QueuedRequest queued = pendingRequests[requestIndex];
                            RuntimeDentAccumulation accumulation =
                                runtimeMeshData.AccumulateRequest(
                                    queued.Request,
                                    queued.LocalPoint,
                                    queued.LocalDirection);
                            candidateGroups += accumulation.CandidateGroups;

                            if (accumulation.AffectedVertices > 0)
                            {
                                SimulationTimestamp effectTimestamp =
                                    queued.Request.Timestamp;
                                impactEffectBuffer[
                                    rawEffectStart + rawEffectCount++] =
                                    new ImpactEffectEvent(
                                        in effectTimestamp,
                                        stableTargetId,
                                        queued.Request.SourceId,
                                        queued.Request.Kind,
                                        queued.Request.StableEffectId,
                                        queued.Request.WorldPointMeters,
                                        queued.Request.DisplacementDirectionWorld,
                                        queued.Request.RadiusMeters,
                                        queued.Request.DepthMeters,
                                        accumulation.AffectedVertices);
                            }
                        }

                        batchApplication =
                            runtimeMeshData.CommitImpactBatch(
                                maximumTriangleBackoffSteps,
                                minimumTriangleAreaRatio);
                    }
                    catch
                    {
                        runtimeMeshData.CancelImpactBatch();
                        throw;
                    }

                    affectedGroups += batchApplication.AffectedGroups;
                    affectedVertices += batchApplication.AffectedVertices;
                    clamps += batchApplication.CumulativeClamps;
                    backoffs += batchApplication.TriangleBackoffs;
                    if (batchApplication.RejectedByTriangleSafety)
                    {
                        safetyRejected += rawEffectCount > 0
                            ? rawEffectCount
                            : tickHitCount;
                        ClearImpactEffectBuffer(
                            rawEffectStart,
                            rawEffectCount);
                        rawEffectCount = 0;
                    }

                    int tickEmittedEffectCount = 0;
                    if (batchApplication.AffectedVertices > 0)
                    {
                        geometryGeneration++;
                        PublishImpactGeometryPatch(
                            tickGroupStart,
                            tickGroupEnd,
                            geometryGeneration);
                        hasLastDeformationTick = true;
                        // Debounce starts when this queued work actually mutates the mesh, not
                        // from the request's possibly older event tick. Otherwise a deferred
                        // request can consume some or all quiet ticks before it is even applied.
                        lastDeformationTick = inclusiveTickIndex;
                        completedImpactBatchCount++;
                        tickEmittedEffectCount =
                            CoalesceImpactEffects(
                                rawEffectStart,
                                rawEffectCount,
                                rawEffectStart);
                        emittedEffectEventCount += tickEmittedEffectCount;
                    }
                    else
                    {
                        ClearImpactEffectBuffer(
                            rawEffectStart,
                            rawEffectCount);
                        rawEffectCount = 0;
                    }

                    if (tickGroupEnd == dueCount)
                    {
                        finalTickHitCount = tickHitCount;
                        finalTickRawEffectCount = rawEffectCount;
                        finalTickEmittedEffectCount =
                            tickEmittedEffectCount;
                    }

                    tickGroupStart = tickGroupEnd;
                }
            }

            if (affectedVertices > 0)
            {
                bool compareReference = compareNormalsWithFullReference;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
                compareReference = false;
#endif
                runtimeMeshData.FinalizeNormalBatch(compareReference);
                // One conservative assignment covers the complete batch, including outward rim
                // contributions. No pellet invokes RecalculateBounds.
                runtimeMeshData.PrepareConservativeBounds();
                colliderDirty = true;
            }

            hasLastProcessedBatchTick = true;
            lastProcessedBatchTick = finalTimestamp.TickIndex;
            lastProcessedBatchHitCount = finalTickHitCount;
            lastBatchRawEffectCount = finalTickRawEffectCount;
            lastBatchEmittedEffectCount = finalTickEmittedEffectCount;

            if (profileSnapshot.TangentQualityMode == TangentQualityMode.OnImpactEnd &&
                impactEndBoundaryPending &&
                finalTimestamp.SequenceId >= impactEndBoundarySequenceId)
            {
                // The boundary belongs to this exact ordered burst. Even if its final request had
                // no nearby vertices, consume the latch here so it cannot leak into another burst.
                runtimeMeshData.RequestTangentRebuild();
                impactEndBoundaryPending = false;
                impactEndBoundarySequenceId = 0UL;
            }

            if (profileSnapshot.ColliderPolicy == ColliderUpdatePolicy.OnDeformationEnd &&
                colliderEndBoundaryPending &&
                finalTimestamp.SequenceId >= colliderEndBoundarySequenceId)
            {
                colliderEndBoundaryReady = colliderDirty;
                colliderEndBoundaryPending = false;
                colliderEndBoundarySequenceId = 0UL;
            }

            RemoveProcessedRequests(dueCount);

            processedRequestCount += dueCount;
            affectedVertexCount += affectedVertices;
            cumulativeClampCount += clamps;
            triangleBackoffCount += backoffs;
            triangleSafetyRejectionCount += safetyRejected;

            DeformationResultStatus status = affectedVertices > 0
                ? DeformationResultStatus.Applied
                : safetyRejected > 0
                    ? DeformationResultStatus.TriangleSafetyRejected
                    : DeformationResultStatus.NoVerticesAffected;
            lastBatchResult = new DeformationResult(
                status,
                stableTargetId,
                finalTimestamp,
                dueCount,
                candidateGroups,
                affectedGroups,
                affectedVertices,
                clamps,
                backoffs,
                safetyRejected,
                false,
                DeformationRequestValidationError.None);

            bool planned = TryScheduleDirtyUpload();
            lastBatchResult = lastBatchResult.WithUploadPlanned(
                planned,
                DeformationResultStatus.UploadQueueFull);
            for (int eventIndex = 0;
                 eventIndex < emittedEffectEventCount;
                 eventIndex++)
            {
                ImpactEffectEvent effectEvent =
                    impactEffectBuffer[eventIndex];
                impactEffectBuffer[eventIndex] = default;
                ImpactEffectEmitted?.Invoke(effectEvent);
            }
            for (int eventIndex = emittedEffectEventCount;
                 eventIndex < dueCount;
                 eventIndex++)
            {
                impactEffectBuffer[eventIndex] = default;
            }
            return lastBatchResult;
        }

        private int CoalesceImpactEffects(
            int rawStart,
            int rawCount,
            int outputStart)
        {
            int emittedCount = 0;
            int rawEnd = rawStart + rawCount;
            for (int rawIndex = rawStart; rawIndex < rawEnd; rawIndex++)
            {
                ImpactEffectEvent next = impactEffectBuffer[rawIndex];
                int nearbyMatchIndex = -1;
                int nearestMatchIndex = -1;
                float nearestDistanceSquared = float.PositiveInfinity;
                int matchingSignatureCount = 0;
                for (int emittedIndex = 0;
                     emittedIndex < emittedCount;
                     emittedIndex++)
                {
                    int outputIndex = outputStart + emittedIndex;
                    ImpactEffectEvent existing =
                        impactEffectBuffer[outputIndex];
                    if (existing.Kind != next.Kind ||
                        existing.StableEffectId != next.StableEffectId)
                    {
                        continue;
                    }

                    matchingSignatureCount++;
                    float distanceSquared =
                        (existing.WorldPointMeters - next.WorldPointMeters)
                        .sqrMagnitude;
                    if (distanceSquared < nearestDistanceSquared)
                    {
                        nearestDistanceSquared = distanceSquared;
                        nearestMatchIndex = outputIndex;
                    }

                    float coalesceRadius =
                        Mathf.Max(
                            existing.ResponseRadiusMeters,
                            next.ResponseRadiusMeters) *
                        EffectCoalesceRadiusMultiplier;
                    if (distanceSquared <= coalesceRadius * coalesceRadius)
                    {
                        nearbyMatchIndex = outputIndex;
                        break;
                    }
                }

                int matchIndex = nearbyMatchIndex;
                if (matchIndex < 0 &&
                    matchingSignatureCount >=
                    MaximumEffectEmittersPerTickAndSignature)
                {
                    matchIndex = nearestMatchIndex;
                }

                if (matchIndex >= 0)
                {
                    ImpactEffectEvent existing =
                        impactEffectBuffer[matchIndex];
                    impactEffectBuffer[matchIndex] =
                        ImpactEffectEvent.Coalesce(
                            in existing,
                            in next);
                }
                else
                {
                    impactEffectBuffer[outputStart + emittedCount++] = next;
                }
            }

            return emittedCount;
        }

        private void ClearImpactEffectBuffer(int start, int count)
        {
            int end = start + count;
            for (int index = start; index < end; index++)
            {
                impactEffectBuffer[index] = default;
            }
        }

        private void PublishImpactGeometryPatch(
            int tickGroupStart,
            int tickGroupEnd,
            long committedGeometryGeneration)
        {
            DeformationPatchCaptureHandler handler =
                GeometryPatchCommitted;
            if (handler == null ||
                tickGroupStart < 0 ||
                tickGroupEnd <= tickGroupStart ||
                !runtimeMeshData.TryGetLastCommittedPatch(
                    out int[] vertexIndices,
                    out Vector3[] beforePositions,
                    out Vector3[] afterPositions,
                    out int vertexCount,
                    out ulong meshHashBefore,
                    out ulong meshHashAfter))
            {
                return;
            }

            DeformationRequest representative =
                pendingRequests[tickGroupStart].Request;
            SimulationTimestamp timestamp =
                pendingRequests[tickGroupEnd - 1].Request.Timestamp;
            ulong eventGroupId =
                representative.Timestamp.SequenceId;
            var capture = new DeformationPatchCapture(
                in timestamp,
                eventGroupId,
                stableTargetId,
                representative.SourceId,
                representative.Kind,
                representative.StableEffectId,
                representative.WorldPointMeters,
                representative.DisplacementDirectionWorld,
                representative.RadiusMeters,
                representative.DepthMeters,
                tickGroupEnd - tickGroupStart,
                committedGeometryGeneration,
                runtimeMeshData.GeometryFingerprint,
                runtimeMeshData.VertexCount,
                vertexIndices,
                beforePositions,
                afterPositions,
                vertexCount,
                meshHashBefore,
                meshHashAfter,
                false);
            handler(in capture);
        }

        private static bool BelongsToSameGeometryPatch(
            in DeformationRequest first,
            in DeformationRequest candidate)
        {
            if (first.Timestamp.TickIndex !=
                candidate.Timestamp.TickIndex)
            {
                return false;
            }

            // ExplosionService deliberately sends one clock timestamp to every target in a
            // single explosion. Preserve that event group, while preventing an unrelated bullet
            // in the same fixed tick from being folded into it. Physical shotgun pellets own
            // separate projectile timestamps, but remain one atomic same-tick batch patch.
            return first.Timestamp.SequenceId ==
                   candidate.Timestamp.SequenceId ||
                   (first.Kind == ImpactKind.Pellet &&
                    candidate.Kind == ImpactKind.Pellet);
        }

        internal bool TryCopyReplayPositions(Vector3[] destination)
        {
            return IsInitialized &&
                   runtimeMeshData.TryCopyCurrentPositions(destination);
        }

        internal ulong CalculateReplayMeshHash()
        {
            return IsInitialized
                ? runtimeMeshData.CalculateCurrentPositionStateHash()
                : 0UL;
        }

        internal bool TryApplyReplayPatchStandalone(
            DeformationPatch patch,
            bool forward)
        {
            if (!BeginReplayGeometryUpdate())
            {
                return false;
            }

            bool applied = TryApplyReplayPatch(patch, forward);
            bool committed = CommitReplayGeometryUpdate();
            return applied && committed;
        }

        internal bool TryApplyReplayCheckpointStandalone(
            ReplayCheckpoint checkpoint)
        {
            if (!BeginReplayGeometryUpdate())
            {
                return false;
            }

            bool applied =
                TryApplyReplayCheckpoint(checkpoint);
            bool committed = CommitReplayGeometryUpdate();
            return applied && committed;
        }

        internal bool BeginReplayGeometryUpdate()
        {
            if (!IsInitialized ||
                replayGeometryUpdateActive ||
                restoreLifecycleActive ||
                pendingRequestCount > 0 ||
                (clock != null &&
                 !clock.IsDisposed &&
                 clock.Mode == SimulationMode.LiveRecording))
            {
                return false;
            }

            replayGeometryUpdateActive = true;
            replayGeometryForceFullNormals = false;
            replayGeometryChangedVertexCount = 0;
            return true;
        }

        internal bool TryApplyReplayPatch(
            DeformationPatch patch,
            bool forward)
        {
            if (!replayGeometryUpdateActive ||
                patch == null ||
                patch.StableTargetId != stableTargetId ||
                patch.MeshVertexCount != runtimeMeshData.VertexCount ||
                !string.Equals(
                    patch.GeometryFingerprint,
                    runtimeMeshData.GeometryFingerprint,
                    StringComparison.Ordinal))
            {
                return false;
            }

            Vector3[] expected = forward
                ? patch.BeforePositionsUnsafe
                : patch.AfterPositionsUnsafe;
            Vector3[] desired = forward
                ? patch.AfterPositionsUnsafe
                : patch.BeforePositionsUnsafe;
            ulong expectedHash = forward
                ? patch.MeshHashBefore
                : patch.MeshHashAfter;
            if (!runtimeMeshData.TryApplyIndexedVertexState(
                    patch.VertexIndicesUnsafe,
                    expected,
                    desired,
                    patch.VertexCount,
                    expectedHash,
                    out int changedVertexCount))
            {
                return false;
            }

            replayGeometryForceFullNormals = true;
            replayGeometryChangedVertexCount +=
                changedVertexCount;
            return true;
        }

        internal bool TryApplyReplayCheckpoint(
            ReplayCheckpoint checkpoint)
        {
            if (!replayGeometryUpdateActive ||
                checkpoint == null ||
                checkpoint.StableTargetId != stableTargetId ||
                checkpoint.VertexCount != runtimeMeshData.VertexCount ||
                !string.Equals(
                    checkpoint.GeometryFingerprint,
                    runtimeMeshData.GeometryFingerprint,
                    StringComparison.Ordinal) ||
                !runtimeMeshData.TryApplyFullVertexState(
                    checkpoint.PositionsUnsafe,
                    checkpoint.VertexCount,
                    out int changedVertexCount))
            {
                return false;
            }

            replayGeometryChangedVertexCount +=
                changedVertexCount;
            return true;
        }

        internal bool CommitReplayGeometryUpdate()
        {
            if (!replayGeometryUpdateActive)
            {
                return false;
            }

            replayGeometryUpdateActive = false;
            if (replayGeometryChangedVertexCount <= 0)
            {
                replayGeometryForceFullNormals = false;
                replayGeometryChangedVertexCount = 0;
                return true;
            }

            bool exactOriginal =
                runtimeMeshData.IsCurrentPositionStateExactOriginal();
            if (exactOriginal)
            {
                runtimeMeshData.FinalizeExactOriginalReplayState();
            }
            else
            {
                // Seek may cross many independently captured patches. One full-reference closure
                // is reserved for an absolute checkpoint. Nearby reversible patches keep the
                // dirty-triangle/normal-closure path used by factual deformation.
                runtimeMeshData.FinalizeNormalBatch(
                    compareWithFullReference: false,
                    forceFullRebuild:
                        replayGeometryForceFullNormals);
                runtimeMeshData.PrepareConservativeBounds();
            }

            geometryGeneration++;
            bool dynamicCollider =
                profileSnapshot.ColliderPolicy !=
                ColliderUpdatePolicy.StaticProxy;
            colliderDirty = dynamicCollider;
            forceColliderSync = dynamicCollider;
            colliderEndBoundaryReady = dynamicCollider;
            if (!dynamicCollider)
            {
                colliderSyncedGeneration = geometryGeneration;
            }

            replayGeometryForceFullNormals = false;
            replayGeometryChangedVertexCount = 0;
            TryScheduleDirtyUpload();
            return true;
        }

        internal bool PerformScheduledUpload()
        {
            if (!IsInitialized)
            {
                return false;
            }

            bool compareReference = compareNormalsWithFullReference;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            compareReference = false;
#endif
            if (runtimeMeshData.FinalizePendingNormalBatch(compareReference) &&
                !runtimeMeshData.IsResetPending)
            {
                runtimeMeshData.PrepareConservativeBounds();
            }

            bool uploaded = runtimeMeshData.UploadMeshChannels(
                profileSnapshot.TangentQualityMode);
            if (uploaded)
            {
                completedUploadCount++;
                TryCompleteSynchronizedRestore();
            }

            return uploaded;
        }

        internal bool TryPerformColliderSync(double unscaledTimeSeconds)
        {
            if (!IsInitialized ||
                profileSnapshot.ColliderPolicy == ColliderUpdatePolicy.StaticProxy ||
                runtimeColliderSync == null ||
                runtimeColliderSync.IsDisposed ||
                !colliderDirty ||
                runtimeMeshData.HasDirtyGeometry ||
                double.IsNaN(unscaledTimeSeconds) ||
                double.IsInfinity(unscaledTimeSeconds))
            {
                return false;
            }

            bool policyAllowsSync = forceColliderSync;
            if (!policyAllowsSync)
            {
                switch (profileSnapshot.ColliderPolicy)
                {
                    case ColliderUpdatePolicy.ThrottledMeshCollider:
                        policyAllowsSync =
                            unscaledTimeSeconds - runtimeColliderSync.ThrottleReferenceTimeSeconds >=
                            profileSnapshot.ColliderSyncIntervalSeconds;
                        break;
                    case ColliderUpdatePolicy.OnDeformationEnd:
                        policyAllowsSync = colliderEndBoundaryReady;
                        break;
                    case ColliderUpdatePolicy.ImmediateReference:
                        policyAllowsSync = true;
                        break;
                }
            }

            if (!policyAllowsSync ||
                !runtimeColliderSync.Synchronize(runtimeMeshData, unscaledTimeSeconds))
            {
                return false;
            }

            colliderDirty = false;
            forceColliderSync = false;
            colliderEndBoundaryReady = false;
            colliderSyncedGeneration = geometryGeneration;
            TryCompleteSynchronizedRestore();
            return true;
        }

        /// <summary>
        /// Clears queued impacts and restores the instance-owned geometry. Bounds are returned to
        /// the exact source Bounds in the same coalesced commit that uploads original vertices;
        /// dynamic collider policies then perform one forced post-upload synchronization.
        /// </summary>
        public bool ResetDeformation()
        {
            if (!IsInitialized && !TryInitialize(out _))
            {
                return false;
            }

            bool hasRestoreTimestamp =
                TryCreateLiveGeometryTimestamp(
                    out SimulationTimestamp restoreTimestamp);
            RestoreEvent supersededRestoreEvent = default;
            bool publishSupersededRestore = false;
            if (restoreLifecycleActive)
            {
                if (hasRestoreTimestamp)
                {
                    TryPublishRestoreGeometryPatch(
                        restoreTimestamp,
                        activeRestoreCommand.Timestamp.SequenceId);
                }

                supersededRestoreEvent = CompleteRestoreLifecycle(
                    RestoreOutcome.SupersededByRestore,
                    false);
                publishSupersededRestore = true;
            }

            ResetPendingTimestampEpoch();
            runtimeMeshData.CaptureRestoreStart();
            bool scheduled = ApplyExactRestoreState();
            if (hasRestoreTimestamp)
            {
                TryPublishRestoreGeometryPatch(
                    restoreTimestamp,
                    restoreTimestamp.SequenceId);
            }

            if (publishSupersededRestore)
            {
                PublishRestoreEvent(supersededRestoreEvent);
            }

            return scheduled;
        }

        internal bool TryStartRestore(in RestoreCommand command)
        {
            if (!CanAcceptRestoreCommand ||
                !command.Timestamp.IsClockIssued ||
                command.Options.Validate() != RestoreValidationError.None)
            {
                return false;
            }

            // Restore participates in the same strict per-target order as impacts. This matters
            // when RestoreAll event subscribers issue a newer command reentrantly while the
            // outer stable-ID loop is still visiting targets: the older outer command must not
            // clear or supersede the newer state of a not-yet-visited target.
            if (hasLastQueuedTimestamp &&
                (command.Timestamp.TickIndex < lastQueuedTimestamp.TickIndex ||
                 command.Timestamp.SequenceId <= lastQueuedTimestamp.SequenceId))
            {
                return false;
            }

            RestoreEvent supersededRestoreEvent = default;
            bool publishSupersededRestore = false;
            if (restoreLifecycleActive)
            {
                TryPublishRestoreGeometryPatch(
                    command.Timestamp,
                    activeRestoreCommand.Timestamp.SequenceId);
                supersededRestoreEvent = CompleteRestoreLifecycle(
                    RestoreOutcome.SupersededByRestore,
                    false);
                publishSupersededRestore = true;
            }

            RestoreStateSnapshot beforeState = CaptureRestoreState();
            ResetPendingTimestampEpoch();
            // The restore is an ordered state boundary. Older already-issued impacts cannot arrive
            // after it and be accepted merely because the pending queue was cleared.
            hasLastQueuedTimestamp = true;
            lastQueuedTimestamp = command.Timestamp;

            activeRestoreCommand = command;
            activeRestoreBeforeState = beforeState;
            restoreLifecycleActive = true;
            smoothRestoreAnimating = false;
            restoreStartTimeSeconds = command.Timestamp.TimeSeconds;
            restoreEffectiveDurationSeconds = 0d;
            restoreNormalizedProgress = 0f;
            restoreGeometryPatchPublished = false;

            if (command.Options.Mode == RestoreMode.Immediate)
            {
                runtimeMeshData.CaptureRestoreStart();
                restoreNormalizedProgress = 1f;
                ApplyExactRestoreState();
                TryPublishRestoreGeometryPatch(
                    command.Timestamp,
                    command.Timestamp.SequenceId);
                if (publishSupersededRestore)
                {
                    PublishRestoreEvent(supersededRestoreEvent);
                }

                return true;
            }

            float maximumStartDisplacement = runtimeMeshData.CaptureRestoreStart();
            if (maximumStartDisplacement <= 0.0000001f)
            {
                restoreNormalizedProgress = 1f;
                ApplyExactRestoreState();
                TryPublishRestoreGeometryPatch(
                    command.Timestamp,
                    command.Timestamp.SequenceId);
                if (publishSupersededRestore)
                {
                    PublishRestoreEvent(supersededRestoreEvent);
                }

                return true;
            }

            restoreEffectiveDurationSeconds =
                command.Options.TimingMode == RestoreTimingMode.Duration
                    ? command.Options.DurationSeconds
                    : maximumStartDisplacement /
                      (double)command.Options.SpeedMetersPerSecond;
            if (double.IsNaN(restoreEffectiveDurationSeconds) ||
                double.IsInfinity(restoreEffectiveDurationSeconds) ||
                restoreEffectiveDurationSeconds <= 0d)
            {
                restoreLifecycleActive = false;
                activeRestoreCommand = default;
                activeRestoreBeforeState = default;
                if (publishSupersededRestore)
                {
                    PublishRestoreEvent(supersededRestoreEvent);
                }

                return false;
            }

            smoothRestoreAnimating = true;
            if (publishSupersededRestore)
            {
                PublishRestoreEvent(supersededRestoreEvent);
            }

            return true;
        }

        private void AdvanceSmoothRestore(in SimulationTickContext context)
        {
            if (!restoreLifecycleActive || !smoothRestoreAnimating)
            {
                return;
            }

            double elapsed = context.SimulationTimeSeconds - restoreStartTimeSeconds;
            double normalized = elapsed <= 0d
                ? 0d
                : elapsed >= restoreEffectiveDurationSeconds
                    ? 1d
                    : elapsed / restoreEffectiveDurationSeconds;
            float progress = normalized >= 1d ? 1f : (float)normalized;
            if (progress <= restoreNormalizedProgress)
            {
                return;
            }

            using (DeformationProfiler.RestoreAdvance.Auto())
            {
                bool changed = runtimeMeshData.ApplyRestoreProgress(progress);
                restoreNormalizedProgress = progress;
                if (progress >= 1f)
                {
                    smoothRestoreAnimating = false;
                    FinalizeExactRestoreState();
                    SimulationTimestamp completionTimestamp =
                        activeRestoreCommand.Timestamp;
                    if (clock != null &&
                        !clock.IsDisposed &&
                        clock.Mode == SimulationMode.LiveRecording)
                    {
                        completionTimestamp =
                            clock.CreateEventTimestamp();
                    }

                    TryPublishRestoreGeometryPatch(
                        completionTimestamp,
                        activeRestoreCommand.Timestamp.SequenceId);
                    return;
                }

                if (!changed)
                {
                    return;
                }

                runtimeMeshData.PrepareConservativeBounds();
                geometryGeneration++;
                colliderDirty = true;
                forceColliderSync = false;
                colliderEndBoundaryReady = false;
                hasLastDeformationTick = true;
                lastDeformationTick = context.TickIndex;
                TryScheduleDirtyUpload();
            }
        }

        private bool ApplyExactRestoreState()
        {
            using (DeformationProfiler.RestoreFinalize.Auto())
            {
                runtimeMeshData.ResetToOriginal();
                return FinalizeExactRestoreState();
            }
        }

        private bool FinalizeExactRestoreState()
        {
            geometryGeneration++;
            hasLastDeformationTick = false;
            lastDeformationTick = 0L;
            impactEndBoundaryPending = false;
            impactEndBoundarySequenceId = 0UL;
            colliderEndBoundaryPending = false;
            colliderEndBoundarySequenceId = 0UL;
            colliderEndBoundaryReady = false;
            lastQueueResult = default;
            lastBatchResult = default;
            ResetDeformationStatistics();

            bool dynamicCollider =
                profileSnapshot.ColliderPolicy != ColliderUpdatePolicy.StaticProxy;
            colliderDirty = dynamicCollider;
            forceColliderSync = dynamicCollider;
            if (!dynamicCollider)
            {
                colliderSyncedGeneration = geometryGeneration;
            }

            // Returning true preserves the Stage 12 compatibility contract: the exact CPU state
            // is dirty either way, but true means the coalesced render commit was accepted now.
            return TryScheduleDirtyUpload();
        }

        private void TryCompleteSynchronizedRestore()
        {
            if (!restoreLifecycleActive ||
                smoothRestoreAnimating ||
                !runtimeMeshData.IsExactOriginalState ||
                runtimeMeshData.IsDirty ||
                runtimeMeshData.IsResetPending ||
                uploadScheduled)
            {
                return;
            }

            bool dynamicCollider =
                profileSnapshot.ColliderPolicy != ColliderUpdatePolicy.StaticProxy;
            if (dynamicCollider &&
                (colliderDirty || colliderSyncedGeneration != geometryGeneration))
            {
                return;
            }

            CompleteRestoreLifecycle(RestoreOutcome.Completed, true);
        }

        private RestoreEvent CompleteRestoreLifecycle(
            RestoreOutcome outcome,
            bool publishEvent)
        {
            if (!restoreLifecycleActive)
            {
                return default;
            }

            RestoreCommand command = activeRestoreCommand;
            RestoreStateSnapshot before = activeRestoreBeforeState;
            double effectiveDuration = restoreEffectiveDurationSeconds;
            restoreLifecycleActive = false;
            smoothRestoreAnimating = false;
            restoreGeometryPatchPublished = false;
            activeRestoreCommand = default;
            activeRestoreBeforeState = default;
            restoreStartTimeSeconds = 0d;
            restoreEffectiveDurationSeconds = 0d;
            if (outcome != RestoreOutcome.Completed)
            {
                cancelledRestoreCount++;
            }
            else
            {
                completedRestoreCount++;
                restoreNormalizedProgress = 1f;
            }

            RestoreStateSnapshot after = CaptureRestoreState();
            var restoreEvent = new RestoreEvent(
                command.Timestamp,
                command.Scope,
                command.RequestedTargetId,
                command.Options,
                effectiveDuration,
                outcome,
                new RestorePatch(before, after));
            lastRestoreEvent = restoreEvent;
            hasLastRestoreEvent = true;
            if (publishEvent)
            {
                PublishRestoreEvent(restoreEvent);
            }

            return restoreEvent;
        }

        private void PublishRestoreEvent(in RestoreEvent restoreEvent)
        {
            RestoreEventCompleted?.Invoke(restoreEvent);
        }

        private bool TryPublishRestoreGeometryPatch(
            in SimulationTimestamp timestamp,
            ulong eventGroupId)
        {
            if (restoreGeometryPatchPublished ||
                !timestamp.IsClockIssued ||
                eventGroupId == 0UL)
            {
                return false;
            }

            restoreGeometryPatchPublished = true;
            if (!runtimeMeshData.CaptureRestoreTransitionPatch() ||
                !runtimeMeshData.TryGetLastCommittedPatch(
                    out int[] vertexIndices,
                    out Vector3[] beforePositions,
                    out Vector3[] afterPositions,
                    out int vertexCount,
                    out ulong meshHashBefore,
                    out ulong meshHashAfter))
            {
                return false;
            }

            DeformationPatchCaptureHandler handler =
                GeometryPatchCommitted;
            if (handler == null)
            {
                return true;
            }

            var capture = new DeformationPatchCapture(
                in timestamp,
                eventGroupId,
                stableTargetId,
                0u,
                ImpactKind.Debug,
                0,
                transform.position,
                Vector3.up,
                0f,
                0f,
                1,
                geometryGeneration,
                runtimeMeshData.GeometryFingerprint,
                runtimeMeshData.VertexCount,
                vertexIndices,
                beforePositions,
                afterPositions,
                vertexCount,
                meshHashBefore,
                meshHashAfter,
                true);
            handler(in capture);
            return true;
        }

        private bool TryCreateLiveGeometryTimestamp(
            out SimulationTimestamp timestamp)
        {
            timestamp = default;
            if (clock == null ||
                clock.IsDisposed ||
                clock.Mode != SimulationMode.LiveRecording)
            {
                return false;
            }

            timestamp = clock.CreateEventTimestamp();
            return true;
        }

        private RestoreStateSnapshot CaptureRestoreState()
        {
            return new RestoreStateSnapshot(
                stableTargetId,
                geometryGeneration,
                runtimeMeshData.VertexCount,
                runtimeMeshData.CalculateCurrentPositionStateHash(),
                runtimeMeshData.CurrentRenderBounds,
                runtimeMeshData.IsExactOriginalState,
                runtimeMeshData.HasDirtyGeometry,
                colliderDirty,
                colliderSyncedGeneration,
                pendingRequestCount,
                CurrentDeformationStatistics);
        }

        private void ResetDeformationStatistics()
        {
            acceptedRequestCount = 0L;
            processedRequestCount = 0L;
            affectedVertexCount = 0L;
            cumulativeClampCount = 0L;
            triangleBackoffCount = 0L;
            triangleSafetyRejectionCount = 0L;
            completedImpactBatchCount = 0L;
            lastBatchRawEffectCount = 0;
            lastBatchEmittedEffectCount = 0;
            hasLastDeformationTick = false;
            lastDeformationTick = 0L;
            hasLastProcessedBatchTick = false;
            lastProcessedBatchTick = 0L;
            lastProcessedBatchHitCount = 0;
        }

        /// <summary>
        /// Explicit boundary for sources that know an impact burst has ended. It coalesces any
        /// pending OnImpactEnd tangent work with the already scheduled geometry commit.
        /// </summary>
        public bool NotifyImpactEnd()
        {
            if (!IsInitialized)
            {
                return false;
            }

            bool tangentBoundary = NotifyTangentImpactEnd();
            bool colliderBoundary = NotifyDeformationEnd();
            return tangentBoundary || colliderBoundary;
        }

        /// <summary>
        /// Explicitly closes a collider deformation batch. The latch is independent of tangent
        /// policy and may be issued immediately after enqueueing the final shotgun pellet.
        /// </summary>
        public bool NotifyDeformationEnd()
        {
            if (!IsInitialized ||
                profileSnapshot.ColliderPolicy != ColliderUpdatePolicy.OnDeformationEnd)
            {
                return false;
            }

            if (pendingRequestCount > 0)
            {
                colliderEndBoundaryPending = true;
                colliderEndBoundarySequenceId =
                    pendingRequests[pendingRequestCount - 1].Request.Timestamp.SequenceId;
                return true;
            }

            if (!colliderDirty)
            {
                return false;
            }

            colliderEndBoundaryReady = true;
            return true;
        }

        private bool NotifyTangentImpactEnd()
        {
            if (profileSnapshot.TangentQualityMode != TangentQualityMode.OnImpactEnd)
            {
                return false;
            }

            // A weapon commonly closes its burst immediately after enqueueing the last pellet,
            // before the ImpactBatching phase has produced dirty geometry. Preserve that boundary
            // and convert it into a tangent request after this pending batch is finalized. This
            // latch is independent of older tangent work: an upload for a previous burst must not
            // consume the boundary that belongs to the newest queued sequence.
            bool boundaryLatched = false;
            if (pendingRequestCount > 0)
            {
                impactEndBoundaryPending = true;
                impactEndBoundarySequenceId =
                    pendingRequests[pendingRequestCount - 1].Request.Timestamp.SequenceId;
                boundaryLatched = true;
            }
            else
            {
                impactEndBoundaryPending = false;
                impactEndBoundarySequenceId = 0UL;
            }

            bool existingTangentWorkScheduled =
                runtimeMeshData.RequestTangentRebuild() && TryScheduleDirtyUpload();
            return boundaryLatched || existingTangentWorkScheduled;
        }

        internal void SetUploadScheduled(bool value)
        {
            uploadScheduled = value;
            if (!value)
            {
                scheduledPlanIncludesGeometry = false;
                scheduledPlanIncludesTangents = false;
            }
        }

        internal void CollectNewPlannedChannels(
            out bool geometryChannels,
            out bool tangentChannel)
        {
            geometryChannels = runtimeMeshData.HasDirtyGeometry &&
                               !scheduledPlanIncludesGeometry;
            bool needsTangents = runtimeMeshData.HasTangentRebuildRequested ||
                                 (runtimeMeshData.HasDirtyGeometry &&
                                  profileSnapshot.TangentQualityMode ==
                                  TangentQualityMode.FullReference);
            tangentChannel = needsTangents && !scheduledPlanIncludesTangents;
            scheduledPlanIncludesGeometry |= geometryChannels;
            scheduledPlanIncludesTangents |= tangentChannel;
        }

        internal void NotifyUploadPlanned()
        {
            plannedUploadCount++;
        }

        internal void BindServicesForTests(
            ISimulationClock simulationClock,
            MeshUpdateBatcher batcher,
            TargetService restoreService = null)
        {
            bool clockChanged = !ReferenceEquals(timestampEpochClock, simulationClock);
            UnbindServices();
            if (clockChanged)
            {
                ResetPendingTimestampEpoch();
                timestampEpochClock = simulationClock;
            }

            clock = simulationClock;
            meshUpdateBatcher = batcher;
            targetService = restoreService;
            if (clock != null && !clock.IsDisposed)
            {
                clock.Register(this);
                clockRegistered = true;
            }

            if (meshUpdateBatcher != null && meshUpdateBatcher.IsInitialized)
            {
                batcherRegistered = meshUpdateBatcher.RegisterTarget(this);
            }

            if (targetService != null && !targetService.IsDisposed)
            {
                targetServiceRegistered = targetService.RegisterTarget(this);
            }
        }

        private bool TryScheduleDirtyUpload()
        {
            if (!IsInitialized || !runtimeMeshData.IsDirty)
            {
                return false;
            }

            if (meshUpdateBatcher == null || !meshUpdateBatcher.IsInitialized)
            {
                TryBindServices();
            }

            return meshUpdateBatcher != null && meshUpdateBatcher.ScheduleUpload(this);
        }

        private void TryScheduleDebouncedTangent(long currentTick)
        {
            if (!IsInitialized ||
                profileSnapshot.TangentQualityMode != TangentQualityMode.Debounced ||
                !hasLastDeformationTick ||
                currentTick - lastDeformationTick < tangentDebounceTicks ||
                !runtimeMeshData.RequestTangentRebuild())
            {
                return;
            }

            hasLastDeformationTick = false;
            TryScheduleDirtyUpload();
        }

        private void TryBindServices()
        {
            if (!IsInitialized || !isActiveAndEnabled)
            {
                return;
            }

            if (clock != null && clock.IsDisposed)
            {
                clockRegistered = false;
                clock = null;
            }

            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            if (bootstrap == null)
            {
                return;
            }

            ISimulationClock candidateClock = bootstrap.SimulationClock;
            MeshUpdateBatcher candidateBatcher = bootstrap.MeshUpdateBatcher;
            TargetService candidateTargetService = bootstrap.TargetService;
            if (!ReferenceEquals(timestampEpochClock, candidateClock))
            {
                ResetPendingTimestampEpoch();
                timestampEpochClock = candidateClock;
            }

            if (!ReferenceEquals(clock, candidateClock))
            {
                if (clockRegistered && clock != null && !clock.IsDisposed)
                {
                    clock.Unregister(this);
                }

                clock = candidateClock;
                if (clock != null && !clock.IsDisposed)
                {
                    clock.Register(this);
                    clockRegistered = true;
                }
                else
                {
                    clockRegistered = false;
                }
            }
            else if (!clockRegistered && clock != null && !clock.IsDisposed)
            {
                clock.Register(this);
                clockRegistered = true;
            }

            if (!ReferenceEquals(meshUpdateBatcher, candidateBatcher))
            {
                if (batcherRegistered && meshUpdateBatcher != null)
                {
                    meshUpdateBatcher.UnregisterTarget(this);
                }

                meshUpdateBatcher = candidateBatcher;
                batcherRegistered = meshUpdateBatcher != null &&
                                    meshUpdateBatcher.RegisterTarget(this);
            }
            else if (!batcherRegistered && meshUpdateBatcher != null)
            {
                batcherRegistered = meshUpdateBatcher.RegisterTarget(this);
            }

            if (!ReferenceEquals(targetService, candidateTargetService))
            {
                if (targetServiceRegistered && targetService != null)
                {
                    targetService.UnregisterTarget(this);
                }

                targetService = candidateTargetService;
                targetServiceRegistered = targetService != null &&
                                          targetService.RegisterTarget(this);
            }
            else if (!targetServiceRegistered && targetService != null)
            {
                targetServiceRegistered = targetService.RegisterTarget(this);
            }
        }

        private void UnbindServices()
        {
            if (clockRegistered && clock != null && !clock.IsDisposed)
            {
                clock.Unregister(this);
            }

            if (meshUpdateBatcher != null)
            {
                meshUpdateBatcher.UnregisterTarget(this);
            }

            if (targetService != null)
            {
                targetService.UnregisterTarget(this);
            }

            clockRegistered = false;
            batcherRegistered = false;
            targetServiceRegistered = false;
            clock = null;
            meshUpdateBatcher = null;
            targetService = null;
            uploadScheduled = false;
        }

        private void ResetPendingTimestampEpoch()
        {
            if (pendingRequests != null && pendingRequestCount > 0)
            {
                Array.Clear(pendingRequests, 0, pendingRequestCount);
            }

            pendingRequestCount = 0;
            hasLastQueuedTimestamp = false;
            lastQueuedTimestamp = default;
            impactEndBoundaryPending = false;
            impactEndBoundarySequenceId = 0UL;
            colliderEndBoundaryPending = false;
            colliderEndBoundarySequenceId = 0UL;
            colliderEndBoundaryReady = false;
        }

        internal void DisposeRuntimeMesh()
        {
            if (runtimeMeshData == null)
            {
                return;
            }

            if (runtimeColliderSync != null)
            {
                runtimeColliderSync.Dispose();
                runtimeColliderSync = null;
            }

            if (meshFilter != null && meshFilter.sharedMesh == runtimeMeshData.RuntimeMesh)
            {
                meshFilter.sharedMesh = runtimeMeshData.SourceMesh;
            }

            runtimeMeshData.Dispose();
            runtimeMeshData = null;
            pendingRequests = null;
            impactEffectBuffer = null;
            pendingRequestCount = 0;
            hasLastQueuedTimestamp = false;
            lastQueuedTimestamp = default;
            timestampEpochClock = null;
            hasLastDeformationTick = false;
            lastDeformationTick = 0L;
            impactEndBoundaryPending = false;
            impactEndBoundarySequenceId = 0UL;
            colliderDirty = false;
            forceColliderSync = false;
            colliderEndBoundaryPending = false;
            colliderEndBoundarySequenceId = 0UL;
            colliderEndBoundaryReady = false;
            geometryGeneration = 0L;
            colliderSyncedGeneration = 0L;
            ResetDeformationStatistics();
            restoreLifecycleActive = false;
            smoothRestoreAnimating = false;
            restoreGeometryPatchPublished = false;
            replayGeometryUpdateActive = false;
            replayGeometryForceFullNormals = false;
            replayGeometryChangedVertexCount = 0;
            activeRestoreCommand = default;
            activeRestoreBeforeState = default;
            restoreStartTimeSeconds = 0d;
            restoreEffectiveDurationSeconds = 0d;
            restoreNormalizedProgress = 0f;
            hasLastRestoreEvent = false;
            lastRestoreEvent = default;
            completedRestoreCount = 0L;
            cancelledRestoreCount = 0L;
            RestoreEventCompleted = null;
            ImpactEffectEmitted = null;
            GeometryPatchCommitted = null;
        }

        private static bool HasUnitWorldBasis(Transform candidate)
        {
            Matrix4x4 matrix = candidate.localToWorldMatrix;
            Vector3 x = matrix.GetColumn(0);
            Vector3 y = matrix.GetColumn(1);
            Vector3 z = matrix.GetColumn(2);
            float xLength = x.magnitude;
            float yLength = y.magnitude;
            float zLength = z.magnitude;
            if (!IsNearOne(xLength) || !IsNearOne(yLength) || !IsNearOne(zLength))
            {
                return false;
            }

            x /= xLength;
            y /= yLength;
            z /= zLength;
            if (Mathf.Abs(Vector3.Dot(x, y)) > TransformTolerance ||
                Mathf.Abs(Vector3.Dot(x, z)) > TransformTolerance ||
                Mathf.Abs(Vector3.Dot(y, z)) > TransformTolerance)
            {
                return false;
            }

            float determinant = Vector3.Dot(Vector3.Cross(x, y), z);
            return determinant > 1f - TransformTolerance &&
                   ImpactUnitValidator.IsFinite(determinant);
        }

        private static bool IsNearOne(float value)
        {
            return ImpactUnitValidator.IsFinite(value) &&
                   Mathf.Abs(value - 1f) <= TransformTolerance;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Applies one inspectable editor preview through the production deformation path. The
        /// source mesh is never touched: <see cref="RuntimeMeshData"/> owns the clone that is
        /// assigned to the MeshFilter. The caller is responsible for registering Unity Undo on
        /// the component, MeshFilter and runtime Mesh before calling this method.
        /// </summary>
        public bool TryApplyEditorTestDent(
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            float radiusMeters,
            float depthMeters,
            out DeformationResult result)
        {
            if (Application.isPlaying ||
                !ImpactUnitValidator.TryNormalizeDirection(
                    surfaceNormalWorld,
                    out Vector3 normalizedNormal) ||
                !ImpactUnitValidator.TryNormalizeDirection(
                    incomingDirectionWorld,
                    out Vector3 normalizedIncoming) ||
                !ImpactUnitValidator.IsFiniteVector(worldPointMeters) ||
                !ImpactUnitValidator.IsFinite(radiusMeters) ||
                !ImpactUnitValidator.IsFinite(depthMeters) ||
                radiusMeters <= 0f ||
                depthMeters <= 0f)
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.InvalidRequest,
                    stableTargetId,
                    default);
                return false;
            }

            if (!IsInitialized && !TryInitialize(out _))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.NotInitialized,
                    stableTargetId,
                    default);
                return false;
            }

            ulong sequenceId = editorPreviewSequenceId == ulong.MaxValue
                ? 1UL
                : editorPreviewSequenceId + 1UL;
            editorPreviewSequenceId = sequenceId;
            var timestamp = new SimulationTimestamp(
                0d,
                0L,
                sequenceId,
                stableTargetId == 0u ? 1u : stableTargetId);
            if (!DeformationRequest.TryCreateRaw(
                    worldPointMeters,
                    -normalizedNormal,
                    radiusMeters,
                    depthMeters,
                    profileSnapshot.MaximumCumulativeDisplacementMeters,
                    profileSnapshot.FalloffMode,
                    profileSnapshot.RimStrength,
                    0f,
                    profileSnapshot.NoiseFrequencyCyclesPerMeter,
                    0f,
                    profileSnapshot.AnisotropyAxisLocal,
                    profileSnapshot.AnisotropyAmount,
                    in timestamp,
                    timestamp.DeterministicSeed,
                    stableTargetId,
                    ImpactKind.Bullet,
                    out DeformationRequest request,
                    out _))
            {
                result = DeformationResult.Failure(
                    DeformationResultStatus.InvalidRequest,
                    stableTargetId,
                    timestamp);
                return false;
            }

            if (!TryQueueRequest(in request, out result))
            {
                return false;
            }

            result = ProcessPendingThroughTick(timestamp.TickIndex);
            // Edit mode intentionally has no bootstrap-owned MeshUpdateBatcher. The normal
            // production result therefore carries UploadQueueFull after geometry was applied;
            // upload the same owned data directly below and report the factual dent outcome.
            bool applied = result.AffectedVertexCount > 0;
            if (runtimeMeshData.HasDirtyGeometry || runtimeMeshData.IsDirty)
            {
                PerformScheduledUpload();
            }

            return applied;
        }

        /// <summary>
        /// Restores an edit-mode preview through the existing exact restore path and uploads the
        /// owned runtime mesh immediately. It is deliberately unavailable in a player build.
        /// </summary>
        public bool RestoreEditorPreview()
        {
            if (Application.isPlaying ||
                (!IsInitialized && !TryInitialize(out _)))
            {
                return false;
            }

            // ResetDeformation returns whether a production batcher accepted an upload plan.
            // Edit mode has no such owner, so its false return is not a failed reset.
            ResetDeformation();

            if (runtimeMeshData.HasDirtyGeometry || runtimeMeshData.IsDirty)
            {
                PerformScheduledUpload();
            }

            return runtimeMeshData.IsExactOriginalState;
        }

        public void ConfigureForEditor(
            DeformationProfile configuredProfile,
            DeformationMeshBakeData configuredBakeData,
            uint configuredStableTargetId)
        {
            if (configuredProfile == null)
                throw new ArgumentNullException(nameof(configuredProfile));
            if (configuredBakeData == null)
                throw new ArgumentNullException(nameof(configuredBakeData));
            if (configuredStableTargetId == 0u)
                throw new ArgumentOutOfRangeException(nameof(configuredStableTargetId));
            if (configuredStableTargetId > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(configuredStableTargetId));

            deformationProfile = configuredProfile;
            bakeData = configuredBakeData;
            stableTargetId = configuredStableTargetId;
            spatialCellSizeMeters = Mathf.Clamp(spatialCellSizeMeters, 0.01f, 0.5f);
            pendingRequestCapacity = Mathf.Clamp(pendingRequestCapacity, 1, 256);
            maximumTriangleBackoffSteps = Mathf.Clamp(maximumTriangleBackoffSteps, 0, 8);
            minimumTriangleAreaRatio = Mathf.Clamp(minimumTriangleAreaRatio, 0.01f, 0.5f);
            tangentDebounceTicks = Mathf.Clamp(tangentDebounceTicks, 1, 16);
        }
#endif

        private void OnValidate()
        {
            if (stableTargetId == 0u || stableTargetId > int.MaxValue)
            {
                stableTargetId = 1u;
            }

            spatialCellSizeMeters = float.IsNaN(spatialCellSizeMeters) ||
                                    float.IsInfinity(spatialCellSizeMeters)
                ? 0.08f
                : Mathf.Clamp(spatialCellSizeMeters, 0.01f, 0.5f);
            pendingRequestCapacity = Mathf.Clamp(pendingRequestCapacity, 1, 256);
            maximumTriangleBackoffSteps = Mathf.Clamp(maximumTriangleBackoffSteps, 0, 8);
            tangentDebounceTicks = Mathf.Clamp(tangentDebounceTicks, 1, 16);
            minimumTriangleAreaRatio = float.IsNaN(minimumTriangleAreaRatio) ||
                                       float.IsInfinity(minimumTriangleAreaRatio)
                ? 0.05f
                : Mathf.Clamp(minimumTriangleAreaRatio, 0.01f, 0.5f);
        }

        private void RemoveProcessedRequests(int processedCount)
        {
            int remaining = pendingRequestCount - processedCount;
            if (remaining > 0)
            {
                Array.Copy(pendingRequests, processedCount, pendingRequests, 0, remaining);
            }

            Array.Clear(pendingRequests, remaining, processedCount);
            pendingRequestCount = remaining;
        }

        private readonly struct QueuedRequest
        {
            internal QueuedRequest(
                in DeformationRequest request,
                Vector3 localPoint,
                Vector3 localDirection)
            {
                Request = request;
                LocalPoint = localPoint;
                LocalDirection = localDirection;
            }

            internal DeformationRequest Request { get; }
            internal Vector3 LocalPoint { get; }
            internal Vector3 LocalDirection { get; }
        }
    }
}
