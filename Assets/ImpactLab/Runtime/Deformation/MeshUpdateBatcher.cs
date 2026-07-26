using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>
    /// Bootstrap-owned render-frame gate. Phase 300 records a logical commit; LateUpdate performs
    /// at most one coalesced mesh-channel commit per dirty DeformableMesh for the rendered frame.
    /// </summary>
    [AddComponentMenu("Impact Lab/Deformation/Mesh Update Batcher")]
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public sealed class MeshUpdateBatcher : MonoBehaviour, ISimulationTickable
    {
        [SerializeField]
        [Range(16, 1024)]
        [Tooltip("Maximum simultaneously registered deformable shell instances. Memory is allocated once during Bootstrap initialization.")]
        private int targetCapacity = 256;

        private ISimulationClock clock;
        private DeformableMesh[] registeredTargets;
        private DeformableMesh[] pendingTargets;
        private int registeredTargetCount;
        private int pendingTargetCount;
        private int lastFlushFrameToken = int.MinValue;
        private long latestCommittedTick = -1L;
        private long plannedPositionUploadCount;
        private long completedPositionUploadCount;
        private long plannedNormalUploadCount;
        private long completedNormalUploadCount;
        private long plannedTangentRebuildCount;
        private long completedTangentRebuildCount;
        private uint lastDiagnosticTargetId;
        private int lastDirtyVertexCount;
        private int lastDirtyTriangleCount;
        private int lastNormalClosureVertexCount;
        private int lastNormalFullFallbackCount;
        private int lastSpatialFullScanFallbackCount;
        private long lastSpatialQueryStopwatchTicks;
        private long lastNormalSolveStopwatchTicks;
        private long lastMeshUploadStopwatchTicks;
        private long completedColliderRecookCount;
        private ColliderUpdatePolicy lastColliderPolicy;
        private bool lastColliderDirty;
        private double lastColliderSyncTimeSeconds = -1d;
        private long lastColliderRecookCount;
        private long lastColliderSyncStopwatchTicks;
        private long lastGeometryGeneration;
        private long lastColliderSyncedGeneration;
        private long colliderDeferralReleaseCount;
        private bool colliderWorkDeferred;
        private bool initialized;

        public SimulationTickPhase TickPhase => SimulationTickPhase.MeshUpload;
        public int TickOrder => 0;
        public bool IsInitialized =>
            initialized &&
            isActiveAndEnabled &&
            clock != null &&
            !clock.IsDisposed;
        public int RegisteredTargetCount => registeredTargetCount;
        public int PendingTargetCount => pendingTargetCount;
        public long LatestCommittedTick => latestCommittedTick;
        public long PlannedPositionUploadCount => plannedPositionUploadCount;
        public long CompletedPositionUploadCount => completedPositionUploadCount;
        public long PlannedNormalUploadCount => plannedNormalUploadCount;
        public long CompletedNormalUploadCount => completedNormalUploadCount;
        public long PlannedTangentRebuildCount => plannedTangentRebuildCount;
        public long CompletedTangentRebuildCount => completedTangentRebuildCount;
        public uint LastDiagnosticTargetId => lastDiagnosticTargetId;
        public int LastDirtyVertexCount => lastDirtyVertexCount;
        public int LastDirtyTriangleCount => lastDirtyTriangleCount;
        public int LastNormalClosureVertexCount => lastNormalClosureVertexCount;
        public int LastNormalFullFallbackCount => lastNormalFullFallbackCount;
        public int LastSpatialFullScanFallbackCount => lastSpatialFullScanFallbackCount;
        public long LastSpatialQueryStopwatchTicks => lastSpatialQueryStopwatchTicks;
        public long LastNormalSolveStopwatchTicks => lastNormalSolveStopwatchTicks;
        public long LastMeshUploadStopwatchTicks => lastMeshUploadStopwatchTicks;
        public long CompletedColliderRecookCount => completedColliderRecookCount;
        public ColliderUpdatePolicy LastColliderPolicy => lastColliderPolicy;
        public bool LastColliderDirty => lastColliderDirty;
        public double LastColliderSyncTimeSeconds => lastColliderSyncTimeSeconds;
        public long LastColliderRecookCount => lastColliderRecookCount;
        public long LastColliderSyncStopwatchTicks => lastColliderSyncStopwatchTicks;
        public long LastGeometryGeneration => lastGeometryGeneration;
        public long LastColliderSyncedGeneration => lastColliderSyncedGeneration;
        public bool ColliderWorkDeferred => colliderWorkDeferred;
        public long ColliderDeferralReleaseCount =>
            colliderDeferralReleaseCount;

        internal void SetColliderWorkDeferred(bool deferred)
        {
            if (colliderWorkDeferred == deferred)
            {
                return;
            }

            colliderWorkDeferred = deferred;
            if (!deferred)
            {
                colliderDeferralReleaseCount++;
            }
        }

        internal bool InitializeOwned(ISimulationClock ownerClock)
        {
            if (ownerClock == null || ownerClock.IsDisposed)
            {
                return false;
            }

            if (initialized && ReferenceEquals(clock, ownerClock))
            {
                enabled = true;
                return true;
            }

            ShutdownOwned();
            targetCapacity = Mathf.Clamp(targetCapacity, 16, 1024);
            registeredTargets = new DeformableMesh[targetCapacity];
            pendingTargets = new DeformableMesh[targetCapacity];
            clock = ownerClock;
            clock.Register(this);
            initialized = true;
            enabled = initialized;
            return initialized;
        }

        internal void ShutdownOwned()
        {
            if (clock != null && !clock.IsDisposed)
            {
                clock.Unregister(this);
            }

            if (pendingTargets != null)
            {
                for (int index = 0; index < pendingTargetCount; index++)
                {
                    if (pendingTargets[index] != null)
                    {
                        pendingTargets[index].SetUploadScheduled(false);
                    }

                    pendingTargets[index] = null;
                }
            }

            clock = null;
            registeredTargets = null;
            pendingTargets = null;
            registeredTargetCount = 0;
            pendingTargetCount = 0;
            latestCommittedTick = -1L;
            lastFlushFrameToken = int.MinValue;
            plannedPositionUploadCount = 0L;
            completedPositionUploadCount = 0L;
            plannedNormalUploadCount = 0L;
            completedNormalUploadCount = 0L;
            plannedTangentRebuildCount = 0L;
            completedTangentRebuildCount = 0L;
            lastDiagnosticTargetId = 0u;
            lastDirtyVertexCount = 0;
            lastDirtyTriangleCount = 0;
            lastNormalClosureVertexCount = 0;
            lastNormalFullFallbackCount = 0;
            lastSpatialFullScanFallbackCount = 0;
            lastSpatialQueryStopwatchTicks = 0L;
            lastNormalSolveStopwatchTicks = 0L;
            lastMeshUploadStopwatchTicks = 0L;
            completedColliderRecookCount = 0L;
            lastColliderPolicy = ColliderUpdatePolicy.StaticProxy;
            lastColliderDirty = false;
            lastColliderSyncTimeSeconds = -1d;
            lastColliderRecookCount = 0L;
            lastColliderSyncStopwatchTicks = 0L;
            lastGeometryGeneration = 0L;
            lastColliderSyncedGeneration = 0L;
            colliderDeferralReleaseCount = 0L;
            colliderWorkDeferred = false;
            initialized = false;
        }

        internal bool RegisterTarget(DeformableMesh target)
        {
            // Keep the registry while the behaviour is temporarily disabled. This lets OnEnable
            // rediscover dirty targets even if they were created while LateUpdate was suspended.
            if (registeredTargets == null ||
                clock == null ||
                clock.IsDisposed ||
                target == null)
            {
                return false;
            }

            for (int index = 0; index < registeredTargetCount; index++)
            {
                if (ReferenceEquals(registeredTargets[index], target))
                {
                    return true;
                }
            }

            if (registeredTargetCount >= registeredTargets.Length)
            {
                return false;
            }

            registeredTargets[registeredTargetCount++] = target;
            return true;
        }

        internal bool UnregisterTarget(DeformableMesh target)
        {
            if (target == null)
            {
                return false;
            }

            bool removed = RemoveTarget(registeredTargets, ref registeredTargetCount, target);
            bool removedPending = RemoveTarget(pendingTargets, ref pendingTargetCount, target);
            if (removedPending)
            {
                target.SetUploadScheduled(false);
            }

            return removed || removedPending;
        }

        internal bool ScheduleUpload(DeformableMesh target)
        {
            if (!IsInitialized || target == null || !target.IsInitialized)
            {
                return false;
            }

            if (!EnsureRegistered(target))
            {
                return false;
            }

            if (target.IsUploadScheduled)
            {
                CountNewPlannedChannels(target);
                return true;
            }

            if (pendingTargetCount >= pendingTargets.Length)
            {
                return false;
            }

            pendingTargets[pendingTargetCount++] = target;
            target.SetUploadScheduled(true);
            target.NotifyUploadPlanned();
            CountNewPlannedChannels(target);
            return true;
        }

        private void CountNewPlannedChannels(DeformableMesh target)
        {
            target.CollectNewPlannedChannels(
                out bool geometryChannels,
                out bool tangentChannel);
            if (geometryChannels)
            {
                plannedPositionUploadCount++;
                plannedNormalUploadCount++;
            }

            if (tangentChannel)
            {
                plannedTangentRebuildCount++;
            }
        }

        public void Tick(in SimulationTickContext context)
        {
            latestCommittedTick = context.TickIndex;
        }

        private void LateUpdate()
        {
            if (IsInitialized)
            {
                FlushPending(Time.frameCount);
            }
        }

        internal int FlushPendingForTests(int frameToken)
        {
            return FlushPending(frameToken);
        }

        private int FlushPending(int frameToken)
        {
            if (!IsInitialized || frameToken == lastFlushFrameToken)
            {
                return 0;
            }

            lastFlushFrameToken = frameToken;
            int completed = 0;
            int count = pendingTargetCount;
            pendingTargetCount = 0;
            for (int index = 0; index < count; index++)
            {
                DeformableMesh target = pendingTargets[index];
                pendingTargets[index] = null;
                if (target == null)
                {
                    continue;
                }

                target.SetUploadScheduled(false);
                try
                {
                    IRuntimeMeshDataView data = target.RuntimeData;
                    long positionsBefore = data.PositionUploadCount;
                    long normalsBefore = data.NormalUploadCount;
                    long tangentsBefore = data.TangentRebuildCount;
                    if (target.PerformScheduledUpload())
                    {
                        completed++;
                        completedPositionUploadCount += data.PositionUploadCount - positionsBefore;
                        completedNormalUploadCount += data.NormalUploadCount - normalsBefore;
                        completedTangentRebuildCount += data.TangentRebuildCount - tangentsBefore;
                        CaptureDiagnostics(target, data);
                    }
                }
                catch (System.Exception exception)
                {
                    // One corrupt/destroyed target must not strand later targets with their
                    // scheduled bit set. The exception remains visible in Console with context.
                    Debug.LogException(exception, target);
                }
            }

            // Collider work is deliberately a second pass: every policy sees the final visual
            // geometry after this frame's SetVertices/SetNormals commit. Throttled dirty targets
            // remain in the fixed registry and are reconsidered without allocations each frame.
            double unscaledTimeSeconds = Time.realtimeSinceStartupAsDouble;
            for (int index = 0;
                 !colliderWorkDeferred &&
                 index < registeredTargetCount;
                 index++)
            {
                DeformableMesh target = registeredTargets[index];
                if (target == null)
                {
                    continue;
                }

                try
                {
                    if (target.TryPerformColliderSync(unscaledTimeSeconds))
                    {
                        completedColliderRecookCount++;
                        CaptureColliderDiagnostics(target);
                    }
                }
                catch (System.Exception exception)
                {
                    // Keep the dirty bit set so a failed cook stays visible and may be retried
                    // after the invalid collider configuration is corrected.
                    Debug.LogException(exception, target);
                }
            }

            // A failed/full upload attempt must not strand CPU reset/deformation state. Keep the
            // retry inside the fixed registry and defer it to the next frame token.
            RescheduleDirtyTargets();

            return completed;
        }

        private void CaptureDiagnostics(DeformableMesh target, IRuntimeMeshDataView data)
        {
            lastDiagnosticTargetId = target.StableTargetId;
            lastDirtyVertexCount = data.LastDirtyVertexCount;
            lastDirtyTriangleCount = data.LastDirtyTriangleCount;
            lastNormalClosureVertexCount = data.LastNormalClosureVertexCount;
            lastNormalFullFallbackCount = data.NormalFullFallbackCount;
            lastSpatialFullScanFallbackCount = data.SpatialFullScanFallbackCount;
            lastSpatialQueryStopwatchTicks = data.LastSpatialQueryStopwatchTicks;
            lastNormalSolveStopwatchTicks = data.LastNormalSolveStopwatchTicks;
            lastMeshUploadStopwatchTicks = data.LastMeshUploadStopwatchTicks;
            CaptureColliderDiagnostics(target);
        }

        private void CaptureColliderDiagnostics(DeformableMesh target)
        {
            lastColliderPolicy = target.ColliderPolicy;
            lastColliderDirty = target.IsColliderDirty;
            lastColliderSyncTimeSeconds = target.LastColliderSyncTimeSeconds;
            lastColliderRecookCount = target.ColliderRecookCount;
            lastColliderSyncStopwatchTicks = target.LastColliderSyncStopwatchTicks;
            lastGeometryGeneration = target.GeometryGeneration;
            lastColliderSyncedGeneration = target.ColliderSyncedGeneration;
        }

        private bool EnsureRegistered(DeformableMesh target)
        {
            for (int index = 0; index < registeredTargetCount; index++)
            {
                if (ReferenceEquals(registeredTargets[index], target))
                {
                    return true;
                }
            }

            return RegisterTarget(target);
        }

        private static bool RemoveTarget(
            DeformableMesh[] targets,
            ref int count,
            DeformableMesh target)
        {
            if (targets == null)
            {
                return false;
            }

            for (int index = 0; index < count; index++)
            {
                if (!ReferenceEquals(targets[index], target))
                {
                    continue;
                }

                int moveCount = count - index - 1;
                if (moveCount > 0)
                {
                    System.Array.Copy(targets, index + 1, targets, index, moveCount);
                }

                targets[--count] = null;
                return true;
            }

            return false;
        }

        private void OnEnable()
        {
            if (!initialized &&
                clock != null &&
                !clock.IsDisposed &&
                registeredTargets != null)
            {
                clock.Register(this);
                initialized = true;
                RescheduleDirtyTargets();
                return;
            }

            ServiceBootstrap owner = GetComponent<ServiceBootstrap>();
            if (!initialized && owner != null && ServiceBootstrap.Instance == owner)
            {
                InitializeOwned(owner.SimulationClock);
            }
        }

        private void OnDisable()
        {
            if (!initialized)
            {
                return;
            }

            if (clock != null && !clock.IsDisposed)
            {
                clock.Unregister(this);
            }

            for (int index = 0; index < pendingTargetCount; index++)
            {
                if (pendingTargets[index] != null)
                {
                    pendingTargets[index].SetUploadScheduled(false);
                }

                pendingTargets[index] = null;
            }

            pendingTargetCount = 0;
            initialized = false;
        }

        private void RescheduleDirtyTargets()
        {
            for (int index = 0; index < registeredTargetCount; index++)
            {
                DeformableMesh target = registeredTargets[index];
                if (target != null &&
                    target.HasPendingMeshWork &&
                    !target.IsUploadScheduled)
                {
                    ScheduleUpload(target);
                }
            }
        }

        private void OnDestroy()
        {
            ShutdownOwned();
        }

        private void OnValidate()
        {
            targetCapacity = Mathf.Clamp(targetCapacity, 16, 1024);
        }
    }
}
