using System;
using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Projectiles
{
    /// <summary>
    /// Central fixed-capacity ballistic service. It prewarms every visual, simulates all active
    /// slots in deterministic slot order, and is the only projectile object registered with the
    /// SimulationClock.
    /// </summary>
    [AddComponentMenu("Impact Lab/Projectiles/Projectile Pool")]
    [DefaultExecutionOrder(-9990)]
    [DisallowMultipleComponent]
    public sealed class ProjectilePool : MonoBehaviour, ISimulationTickable
    {
        private const int DefaultSweepBufferCapacity = 32;
        private const int MaximumDefinitions = 16;
        private const float MinimumDemonstrationSpeedScale = 0.01f;
        private const float MaximumDemonstrationSpeedScale = 1f;
        private const float MaximumSpawnSpeedMetersPerSecond = 20000f;
        private const double MaximumImpactEnergyJoules = 1000000000d;
        private const float HitTieEpsilonMeters = 0.000001f;
        private const float GrenadeSurfaceSkinMeters = 0.0005f;
        private const int MaximumGrenadeSweepIterationsPerTick = 4;
        private const int TimeOfFlightSolveIterations = 24;

        [SerializeField]
        [Tooltip("Prewarmed ballistic families. Archetypes must be unique and every prefab must use a physical-root BallisticProjectile.")]
        private ProjectileDefinition[] definitions = Array.Empty<ProjectileDefinition>();

        [SerializeField]
        [Tooltip("Local ballistic time multiplier. 1 is real speed; lower values provide a real swept slow-motion path instead of a hitscan substitute.")]
        [Range(MinimumDemonstrationSpeedScale, MaximumDemonstrationSpeedScale)]
        private float demonstrationSpeedScale = 1f;

        [SerializeField]
        [Tooltip("Maximum SphereCast results examined without allocation. Saturation fails closed and returns the projectile to the pool.")]
        [Range(4, 128)]
        private int sweepBufferCapacity = DefaultSweepBufferCapacity;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField]
        [Tooltip("Draw physical previous-to-current swept segments. This field and draw path are absent from release player builds.")]
        private bool drawDebugTrajectory;

        [SerializeField]
        [Tooltip("Development-only duration in seconds for physical trajectory segments.")]
        [Range(0f, 5f)]
        private float debugTrajectoryDuration = 0.25f;
#endif

        private ISimulationClock simulationClock;
        private ExplosionService explosionService;
        private PhysicsScene physicsScene;
        private ProjectileDefinition[] initializedDefinitions;
        private ProjectileDefinitionSignature[] initializedDefinitionSignatures;
        private int initializedSweepBufferCapacity;
        private GameObject[] pooledRoots;
        private ProjectileSlot[] slots;
        private ProjectileSample[] samples;
        private RaycastHit[] sweepHits;
        private int excludedLayerMask;
        private int activeCount;
        private uint nextActivationId = 1u;
        private bool isInitialized;
        private bool livePresentationSuppressed;

        private uint spawnCount;
        private uint returnCount;
        private uint impactCount;
        private uint poolMissCount;
        private uint sweepOverflowCount;
        private uint invalidImpactCount;
        private uint grenadeContactDetonationCount;
        private uint grenadeFuseDetonationCount;
        private uint grenadeBounceCount;
        private ProjectileSpawnFailure lastSpawnFailure;
        private ProjectileDespawnReason lastDespawnReason;

        public event Action<ProjectileImpactEvent> ImpactDispatched;

        public event Action<ExplosionEvent> GrenadeDetonated;

        public SimulationTickPhase TickPhase => SimulationTickPhase.ProjectileSimulation;

        public int TickOrder => 0;

        public bool IsInitialized => isInitialized;

        public bool IsConfigured =>
            isInitialized &&
            initializedDefinitions != null &&
            initializedDefinitions.Length > 0;

        public int PrewarmedCount => slots != null ? slots.Length : 0;

        public int ActiveCount => activeCount;

        public bool IsLivePresentationSuppressed =>
            livePresentationSuppressed;

        public float DemonstrationSpeedScale => demonstrationSpeedScale;

        public ExplosionService ExplosionService => explosionService;

        public ProjectilePoolDiagnostics Diagnostics =>
            new ProjectilePoolDiagnostics(
                PrewarmedCount,
                activeCount,
                spawnCount,
                returnCount,
                impactCount,
                poolMissCount,
                sweepOverflowCount,
                invalidImpactCount,
                grenadeContactDetonationCount,
                grenadeFuseDetonationCount,
                grenadeBounceCount,
                lastSpawnFailure,
                lastDespawnReason);

        /// <summary>
        /// Composition entry point for tests and standalone service fixtures. Runtime Bootstrap
        /// uses the serialized overload so concrete weapons can be added later without changing
        /// the ballistic core.
        /// </summary>
        public bool Initialize(
            ISimulationClock clock,
            ProjectileDefinition[] runtimeDefinitions)
        {
            return InitializeInternal(clock, runtimeDefinitions, null);
        }

        public bool Initialize(
            ISimulationClock clock,
            ProjectileDefinition[] runtimeDefinitions,
            ExplosionService runtimeExplosionService)
        {
            return InitializeInternal(
                clock,
                runtimeDefinitions,
                runtimeExplosionService);
        }

        internal bool InitializeOwned(ISimulationClock clock)
        {
            return InitializeInternal(clock, definitions, null);
        }

        internal bool InitializeOwned(
            ISimulationClock clock,
            ExplosionService runtimeExplosionService)
        {
            return InitializeInternal(
                clock,
                definitions,
                runtimeExplosionService);
        }

        public bool SetDemonstrationSpeedScale(float scale)
        {
            if (!IsFinite(scale) ||
                scale < MinimumDemonstrationSpeedScale ||
                scale > MaximumDemonstrationSpeedScale)
            {
                return false;
            }

            demonstrationSpeedScale = scale;
            return true;
        }

        public bool TrySpawn(
            in ProjectileSpawnRequest request,
            out ProjectileHandle handle,
            out ProjectileSpawnFailure failure)
        {
            using (ProjectileProfiler.PoolSpawn.Auto())
            {
                handle = default;
                failure = ValidateSpawnRequest(in request);
                if (failure != ProjectileSpawnFailure.None)
                {
                    lastSpawnFailure = failure;
                    if (failure == ProjectileSpawnFailure.PoolExhausted)
                    {
                        poolMissCount++;
                    }

                    return false;
                }

                int slotIndex = FindAvailableSlot(request.Archetype);
                if (slotIndex < 0)
                {
                    failure = ProjectileSpawnFailure.PoolExhausted;
                    lastSpawnFailure = failure;
                    poolMissCount++;
                    return false;
                }

                if (nextActivationId == 0u)
                {
                    failure = ProjectileSpawnFailure.ProjectileIdExhausted;
                    lastSpawnFailure = failure;
                    return false;
                }

                ref ProjectileSlot slot = ref slots[slotIndex];
                ProjectileLaunchParameters launchParameters =
                    request.LaunchParameters.HasOverrides
                        ? request.LaunchParameters
                        : ProjectileLaunchParameters.FromDefinition(slot.Definition);
                uint activationId = nextActivationId;
                nextActivationId++;
                slot.ActivationSequence++;
                if (slot.ActivationSequence == 0u)
                {
                    slot.ActivationSequence = 1u;
                }

                handle = new ProjectileHandle(
                    (uint)(slotIndex + 1),
                    slotIndex + 1,
                    activationId,
                    slot.ActivationSequence);
                slot.Handle = handle;
                slot.OwnerRoot = request.OwnerRoot;
                slot.LaunchParameters = launchParameters;
                slot.ReplayIdentity = request.ReplayIdentity;
                slot.GrenadeParameters = request.GrenadeParameters;
                slot.Previous = new ProjectileKinematicState(
                    request.PositionMeters,
                    request.VelocityMetersPerSecond);
                slot.Current = slot.Previous;
                slot.AgeSeconds = 0d;
                slot.DistanceMeters = 0f;
                slot.EarliestTickIndex = simulationClock.TickIndex + 1L;
                slot.ProcessedColliderInstanceId = 0;
                slot.GrenadeBounceCount = 0;
                slot.GrenadeDetonationConsumed = false;
                slot.GrenadeResting = false;
                ProjectileReplayIdentity replayIdentity =
                    request.ReplayIdentity;
                slot.SpinPhaseDegrees =
                    BuildSpinPhaseDegrees(in replayIdentity);
                slot.IsActive = true;
                float initialSpinDegrees = CalculateSpinDegrees(in slot);
                slot.Visual.PrepareForSpawn(
                    slot.ActivationSequence,
                    request.PositionMeters,
                    request.VelocityMetersPerSecond,
                    initialSpinDegrees);
                samples[slotIndex] = CreateSample(
                    in slot,
                    simulationClock.TickIndex,
                    isActive: true,
                    ProjectileDespawnReason.None,
                    hitFraction: 0f);

                activeCount++;
                spawnCount++;
                lastSpawnFailure = ProjectileSpawnFailure.None;
                return true;
            }
        }

        /// <summary>
        /// Allocation-free preflight used to keep a multi-pellet trigger atomic. It does not
        /// reserve slots; the controller performs the batch synchronously on the same main thread.
        /// </summary>
        public int GetAvailableCount(ProjectileArchetype archetype)
        {
            if (!isInitialized || slots == null)
            {
                return 0;
            }

            int available = 0;
            for (int index = 0; index < slots.Length; index++)
            {
                if (!slots[index].IsActive &&
                    slots[index].Definition.Archetype == archetype)
                {
                    available++;
                }
            }

            return available;
        }

        public bool CanSpawnBatch(ProjectileArchetype archetype, int count)
        {
            return count > 0 && GetAvailableCount(archetype) >= count;
        }

        public bool TryGetSample(in ProjectileHandle handle, out ProjectileSample sample)
        {
            if (handle.PoolSlotId <= 0 ||
                samples == null ||
                handle.PoolSlotId > samples.Length)
            {
                sample = default;
                return false;
            }

            sample = samples[handle.PoolSlotId - 1];
            return sample.Handle.ProjectileId == handle.ProjectileId &&
                   sample.Handle.ActivationId == handle.ActivationId &&
                   sample.Handle.ActivationSequence == handle.ActivationSequence;
        }

        public bool TryGetVisual(
            in ProjectileHandle handle,
            out BallisticProjectile visual)
        {
            if (handle.PoolSlotId <= 0 ||
                slots == null ||
                handle.PoolSlotId > slots.Length)
            {
                visual = null;
                return false;
            }

            ref ProjectileSlot slot = ref slots[handle.PoolSlotId - 1];
            if (slot.Handle.ProjectileId != handle.ProjectileId ||
                slot.Handle.ActivationId != handle.ActivationId ||
                slot.Handle.ActivationSequence != handle.ActivationSequence)
            {
                visual = null;
                return false;
            }

            visual = slot.Visual;
            return visual != null;
        }

        public int CopyLatestSamples(ProjectileSample[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (samples == null || destination.Length == 0)
            {
                return 0;
            }

            int copyCount = Mathf.Min(destination.Length, samples.Length);
            Array.Copy(samples, destination, copyCount);
            return copyCount;
        }

        internal void SetLivePresentationSuppressed(bool suppressed)
        {
            if (livePresentationSuppressed == suppressed)
            {
                return;
            }

            livePresentationSuppressed = suppressed;
            if (slots == null)
            {
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                slots[index].Visual?.SetPresentationSuppressed(
                    suppressed);
            }
        }

        public void Tick(in SimulationTickContext context)
        {
            if (!isInitialized || context.Mode != SimulationMode.LiveRecording)
            {
                return;
            }

            using (ProjectileProfiler.Tick.Auto())
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    ref ProjectileSlot slot = ref slots[i];
                    if (!slot.IsActive || context.TickIndex < slot.EarliestTickIndex)
                    {
                        continue;
                    }

                    SimulateSlot(i, ref slot, in context);
                }
            }
        }

        internal void ShutdownOwned()
        {
            if (simulationClock != null && !simulationClock.IsDisposed)
            {
                simulationClock.Unregister(this);
            }

            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    ref ProjectileSlot slot = ref slots[i];
                    if (slot.IsActive)
                    {
                        ReturnSlot(
                            i,
                            ref slot,
                            simulationClock != null ? simulationClock.TickIndex : -1L,
                            ProjectileDespawnReason.PoolShutdown,
                            hitFraction: 0f);
                    }
                }
            }

            simulationClock = null;
            explosionService = null;
            isInitialized = false;
        }

        private bool InitializeInternal(
            ISimulationClock clock,
            ProjectileDefinition[] sourceDefinitions,
            ExplosionService runtimeExplosionService)
        {
            if (isInitialized)
            {
                if (!ReferenceEquals(simulationClock, clock))
                {
                    return false;
                }

                explosionService = runtimeExplosionService ?? explosionService;
                return true;
            }

            if (clock == null || clock.IsDisposed ||
                sourceDefinitions == null ||
                sourceDefinitions.Length > MaximumDefinitions)
            {
                return false;
            }

            int totalCapacity = 0;
            for (int i = 0; i < sourceDefinitions.Length; i++)
            {
                ProjectileDefinition definition = sourceDefinitions[i];
                string error = definition == null
                    ? "Definition entry is null."
                    : null;
                if (definition == null || !definition.IsValid(out error))
                {
                    Debug.LogError($"[ImpactLab] Invalid projectile definition: {error}", this);
                    return false;
                }

                for (int previousIndex = 0; previousIndex < i; previousIndex++)
                {
                    if (sourceDefinitions[previousIndex].Archetype == definition.Archetype)
                    {
                        Debug.LogError(
                            $"[ImpactLab] Duplicate projectile archetype: {definition.Archetype}.",
                            this);
                        return false;
                    }
                }

                totalCapacity += definition.PrewarmCapacity;
            }

            if ((sourceDefinitions.Length > 0 && totalCapacity <= 0) ||
                totalCapacity > 2048)
            {
                return false;
            }

            PhysicsScene scenePhysics = gameObject.scene.GetPhysicsScene();
            if (!scenePhysics.IsValid())
            {
                return false;
            }

            if (!TryBuildExcludedLayerMask(out int requiredExcludedLayerMask))
            {
                Debug.LogError(
                    "[ImpactLab] ProjectilePool requires PlayerWeapon and ReplayGhost layers.",
                    this);
                return false;
            }

            // Shutdown unregisters and deactivates slots but deliberately keeps the warmed
            // instances. A retry with the same immutable configuration reuses them instead of
            // introducing a second Instantiate wave.
            if (slots != null || pooledRoots != null || initializedDefinitions != null)
            {
                if (!ConfigurationMatches(sourceDefinitions, totalCapacity))
                {
                    return false;
                }

                physicsScene = scenePhysics;
                excludedLayerMask = requiredExcludedLayerMask;
                explosionService = runtimeExplosionService;
                simulationClock = clock;
                if (!simulationClock.Register(this))
                {
                    simulationClock = null;
                    return false;
                }

                isInitialized = true;
                return true;
            }

            try
            {
                using (ProjectileProfiler.PoolWarmUp.Auto())
                {
                    slots = new ProjectileSlot[totalCapacity];
                    samples = new ProjectileSample[totalCapacity];
                    pooledRoots = new GameObject[totalCapacity];
                    initializedDefinitions =
                        (ProjectileDefinition[])sourceDefinitions.Clone();
                    initializedDefinitionSignatures =
                        new ProjectileDefinitionSignature[sourceDefinitions.Length];
                    for (int signatureIndex = 0;
                         signatureIndex < sourceDefinitions.Length;
                         signatureIndex++)
                    {
                        initializedDefinitionSignatures[signatureIndex] =
                            new ProjectileDefinitionSignature(
                                sourceDefinitions[signatureIndex]);
                    }

                    initializedSweepBufferCapacity =
                        Mathf.Clamp(sweepBufferCapacity, 4, 128);
                    sweepHits = new RaycastHit[initializedSweepBufferCapacity];
                    int slotIndex = 0;

                    for (int definitionIndex = 0;
                         definitionIndex < sourceDefinitions.Length;
                         definitionIndex++)
                    {
                        ProjectileDefinition definition = sourceDefinitions[definitionIndex];
                        for (int instanceIndex = 0;
                             instanceIndex < definition.PrewarmCapacity;
                             instanceIndex++)
                        {
                            GameObject instance =
                                Instantiate(definition.VisualPrefab, transform);
                            pooledRoots[slotIndex] = instance;
                            instance.name =
                                $"{definition.VisualPrefab.name} [POOL {slotIndex + 1:000}]";
                            if (!instance.TryGetComponent(out BallisticProjectile visual) ||
                                instance.GetComponentInChildren<Collider>(
                                    includeInactive: true) != null ||
                                instance.GetComponentInChildren<Rigidbody>(
                                    includeInactive: true) != null ||
                                !visual.Warm(slotIndex + 1))
                            {
                                Debug.LogError(
                                    $"[ImpactLab] Projectile visual " +
                                    $"'{definition.VisualPrefab.name}' must have a " +
                                    "physical-root BallisticProjectile, root trails with " +
                                    "autodestruct disabled, particle stopAction None, and no " +
                                    "Collider/Rigidbody.",
                                    this);
                                DestroyWarmUpInstances();
                                return false;
                            }

                            slots[slotIndex] = new ProjectileSlot(definition, visual);
                            slotIndex++;
                        }
                    }
                }
            }
            catch
            {
                DestroyWarmUpInstances();
                throw;
            }

            physicsScene = scenePhysics;
            excludedLayerMask = requiredExcludedLayerMask;
            explosionService = runtimeExplosionService;
            simulationClock = clock;
            if (!simulationClock.Register(this))
            {
                simulationClock = null;
                DestroyWarmUpInstances();
                return false;
            }

            isInitialized = true;
            return true;
        }

        private void SimulateSlot(
            int slotIndex,
            ref ProjectileSlot slot,
            in SimulationTickContext context)
        {
            if (slot.Definition.Archetype == ProjectileArchetype.GrenadeShell &&
                slot.GrenadeParameters.IsValid)
            {
                SimulateGrenadeSlot(slotIndex, ref slot, in context);
                return;
            }

            ProjectileDefinition definition = slot.Definition;
            ProjectileLaunchParameters launch = slot.LaunchParameters;
            double localDeltaSeconds =
                context.FixedDeltaSeconds * demonstrationSpeedScale;
            double remainingLifetime =
                launch.MaximumLifetimeSeconds - slot.AgeSeconds;
            float remainingRange =
                launch.MaximumRangeMeters - slot.DistanceMeters;

            if (remainingLifetime <= 0d)
            {
                ReturnSlot(
                    slotIndex,
                    ref slot,
                    context.TickIndex,
                    ProjectileDespawnReason.LifetimeExpired,
                    hitFraction: 0f);
                return;
            }

            if (remainingRange <= 0f)
            {
                ReturnSlot(
                    slotIndex,
                    ref slot,
                    context.TickIndex,
                    ProjectileDespawnReason.RangeExceeded,
                    hitFraction: 0f);
                return;
            }

            ProjectileDespawnReason endpointReason = ProjectileDespawnReason.None;
            double stepSeconds = localDeltaSeconds;
            if (stepSeconds >= remainingLifetime)
            {
                stepSeconds = remainingLifetime;
                endpointReason = ProjectileDespawnReason.LifetimeExpired;
            }

            slot.Previous = slot.Current;
            Vector3 gravity = Physics.gravity * launch.GravityScale;
            ProjectileIntegrator.Integrate(
                in slot.Previous,
                gravity,
                launch.LinearDragPerSecond,
                stepSeconds,
                out ProjectileKinematicState candidate);

            Vector3 displacement = candidate.PositionMeters - slot.Previous.PositionMeters;
            float segmentDistance = displacement.magnitude;
            if (segmentDistance > remainingRange && segmentDistance > 0f)
            {
                // A proportional time fraction is unsafe under drag/gravity because travel is
                // nonlinear. The bounded solver returns the latest state that cannot exceed the
                // remaining accumulated range.
                IntegrateToDisplacementDistance(
                    in slot.Previous,
                    gravity,
                    launch.LinearDragPerSecond,
                    stepSeconds,
                    remainingRange,
                    out candidate,
                    out stepSeconds);
                displacement = candidate.PositionMeters - slot.Previous.PositionMeters;
                segmentDistance = displacement.magnitude;
                endpointReason = ProjectileDespawnReason.RangeExceeded;
            }

            if (segmentDistance > 0.0000001f)
            {
                Vector3 direction = displacement / segmentDistance;
                int hitCount = SphereCastSegment(
                    in slot,
                    slot.Previous.PositionMeters,
                    direction,
                    segmentDistance);

                if (hitCount >= sweepHits.Length)
                {
                    sweepOverflowCount++;
                    slot.Current = slot.Previous;
                    ReturnSlot(
                        slotIndex,
                        ref slot,
                        context.TickIndex,
                        ProjectileDespawnReason.SweepBufferOverflow,
                        hitFraction: 0f);
                    return;
                }

                if (TrySelectNearestHit(
                        in slot,
                        hitCount,
                        segmentDistance,
                        out RaycastHit nearestHit))
                {
                    IntegrateToProjectedDistance(
                        in slot.Previous,
                        gravity,
                        launch.LinearDragPerSecond,
                        stepSeconds,
                        direction,
                        nearestHit.distance,
                        out ProjectileKinematicState impactState,
                        out double impactStepSeconds);
                    float hitFraction = stepSeconds > 0d
                        ? Mathf.Clamp01((float)(impactStepSeconds / stepSeconds))
                        : 0f;
                    Vector3 physicalHitCenter =
                        slot.Previous.PositionMeters +
                        (direction * nearestHit.distance);
                    slot.Current = new ProjectileKinematicState(
                        physicalHitCenter,
                        impactState.VelocityMetersPerSecond);
                    slot.AgeSeconds += impactStepSeconds;
                    slot.DistanceMeters += nearestHit.distance;
                    slot.ProcessedColliderInstanceId =
                        nearestHit.collider != null
                            ? nearestHit.collider.GetInstanceID()
                            : 0;
                    slot.Visual.SetPhysicalState(
                        slot.Current.PositionMeters,
                        slot.Current.VelocityMetersPerSecond,
                        CalculateSpinDegrees(in slot));

                    IImpactReceiver receiver = FindImpactReceiver(nearestHit.collider);
                    if (receiver == null)
                    {
                        ReturnSlot(
                            slotIndex,
                            ref slot,
                            context.TickIndex,
                            ProjectileDespawnReason.SolidHit,
                            hitFraction);
                        return;
                    }

                    DispatchImpact(
                        slotIndex,
                        ref slot,
                        in nearestHit,
                        receiver,
                        in context,
                        hitFraction);
                    return;
                }
            }

            slot.Current = candidate;
            slot.AgeSeconds += stepSeconds;
            slot.DistanceMeters += segmentDistance;
            slot.Visual.SetPhysicalState(
                candidate.PositionMeters,
                candidate.VelocityMetersPerSecond,
                CalculateSpinDegrees(in slot));
            samples[slotIndex] = CreateSample(
                in slot,
                context.TickIndex,
                isActive: true,
                ProjectileDespawnReason.None,
                hitFraction: 0f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (drawDebugTrajectory)
            {
                Debug.DrawLine(
                    slot.Previous.PositionMeters,
                    slot.Current.PositionMeters,
                    Color.cyan,
                    debugTrajectoryDuration,
                    depthTest: true);
            }
#endif

            if (endpointReason != ProjectileDespawnReason.None)
            {
                ReturnSlot(
                    slotIndex,
                    ref slot,
                    context.TickIndex,
                    endpointReason,
                    hitFraction: 0f);
            }
        }

        private void SimulateGrenadeSlot(
            int slotIndex,
            ref ProjectileSlot slot,
            in SimulationTickContext context)
        {
            using (ProjectileProfiler.Grenade.Auto())
            {
                GrenadeFlightParameters grenade = slot.GrenadeParameters;
                ProjectileLaunchParameters launch = slot.LaunchParameters;
                double localTickSeconds =
                    context.FixedDeltaSeconds * demonstrationSpeedScale;
                slot.Previous = slot.Current;

                if (slot.GrenadeResting)
                {
                    double restingStepSeconds = Math.Min(
                        localTickSeconds,
                        grenade.FuseSeconds - slot.AgeSeconds);
                    if (restingStepSeconds > 0d)
                    {
                        slot.AgeSeconds += restingStepSeconds;
                    }

                    slot.Visual.SetPhysicalState(
                        slot.Current.PositionMeters,
                        slot.Current.VelocityMetersPerSecond,
                        CalculateSpinDegrees(in slot));
                    if (slot.AgeSeconds + 0.000000001d >= grenade.FuseSeconds)
                    {
                        TryDetonateGrenade(
                            slotIndex,
                            ref slot,
                            in context,
                            GrenadeDetonationReason.Fuse,
                            slot.Current.PositionMeters,
                            Vector3.zero,
                            hitFraction: 1f);
                        return;
                    }

                    samples[slotIndex] = CreateSample(
                        in slot,
                        context.TickIndex,
                        isActive: true,
                        ProjectileDespawnReason.None,
                        hitFraction: 0f);
                    return;
                }

                double remainingTickSeconds = localTickSeconds;
                float hitFraction = 0f;
                for (int iteration = 0;
                     iteration < MaximumGrenadeSweepIterationsPerTick &&
                     remainingTickSeconds > 0.000000001d;
                     iteration++)
                {
                    double remainingFuseSeconds =
                        grenade.FuseSeconds - slot.AgeSeconds;
                    double remainingLifetimeSeconds =
                        launch.MaximumLifetimeSeconds - slot.AgeSeconds;
                    float remainingRangeMeters =
                        launch.MaximumRangeMeters - slot.DistanceMeters;
                    if (remainingFuseSeconds <= 0.000000001d)
                    {
                        TryDetonateGrenade(
                            slotIndex,
                            ref slot,
                            in context,
                            GrenadeDetonationReason.Fuse,
                            slot.Current.PositionMeters,
                            Vector3.zero,
                            hitFraction: 1f);
                        return;
                    }

                    if (remainingLifetimeSeconds <= 0d)
                    {
                        ReturnSlot(
                            slotIndex,
                            ref slot,
                            context.TickIndex,
                            ProjectileDespawnReason.LifetimeExpired,
                            hitFraction);
                        return;
                    }

                    if (remainingRangeMeters <= 0f)
                    {
                        ReturnSlot(
                            slotIndex,
                            ref slot,
                            context.TickIndex,
                            ProjectileDespawnReason.RangeExceeded,
                            hitFraction);
                        return;
                    }

                    double stepSeconds = Math.Min(
                        remainingTickSeconds,
                        Math.Min(
                            remainingFuseSeconds,
                            remainingLifetimeSeconds));
                    bool reachesFuse =
                        stepSeconds + 0.000000001d >= remainingFuseSeconds;
                    bool reachesLifetime =
                        stepSeconds + 0.000000001d >= remainingLifetimeSeconds;

                    ProjectileKinematicState substepStart = slot.Current;
                    Vector3 gravity = Physics.gravity * launch.GravityScale;
                    ProjectileIntegrator.Integrate(
                        in substepStart,
                        gravity,
                        launch.LinearDragPerSecond,
                        stepSeconds,
                        out ProjectileKinematicState candidate);

                    Vector3 displacement =
                        candidate.PositionMeters - substepStart.PositionMeters;
                    float segmentDistance = displacement.magnitude;
                    bool reachesRange = false;
                    if (segmentDistance > remainingRangeMeters &&
                        segmentDistance > 0f)
                    {
                        IntegrateToDisplacementDistance(
                            in substepStart,
                            gravity,
                            launch.LinearDragPerSecond,
                            stepSeconds,
                            remainingRangeMeters,
                            out candidate,
                            out stepSeconds);
                        displacement =
                            candidate.PositionMeters -
                            substepStart.PositionMeters;
                        segmentDistance = displacement.magnitude;
                        reachesRange = true;
                        reachesFuse = false;
                        reachesLifetime = false;
                    }

                    if (segmentDistance > 0.0000001f)
                    {
                        Vector3 direction = displacement / segmentDistance;
                        int hitCount = SphereCastSegment(
                            in slot,
                            substepStart.PositionMeters,
                            direction,
                            segmentDistance);

                        if (hitCount >= sweepHits.Length)
                        {
                            sweepOverflowCount++;
                            slot.Current = substepStart;
                            ReturnSlot(
                                slotIndex,
                                ref slot,
                                context.TickIndex,
                                ProjectileDespawnReason.SweepBufferOverflow,
                                hitFraction);
                            return;
                        }

                        if (TrySelectNearestHit(
                                in slot,
                                hitCount,
                                segmentDistance,
                                out RaycastHit nearestHit))
                        {
                            IntegrateToProjectedDistance(
                                in substepStart,
                                gravity,
                                launch.LinearDragPerSecond,
                                stepSeconds,
                                direction,
                                nearestHit.distance,
                                out ProjectileKinematicState impactState,
                                out double impactStepSeconds);
                            double elapsedBeforeSubstep =
                                localTickSeconds - remainingTickSeconds;
                            hitFraction = localTickSeconds > 0d
                                ? Mathf.Clamp01(
                                    (float)(
                                        (elapsedBeforeSubstep +
                                         impactStepSeconds) /
                                        localTickSeconds))
                                : 0f;
                            Vector3 hitNormal = nearestHit.normal.sqrMagnitude >
                                0.000000000001f
                                ? nearestHit.normal.normalized
                                : -direction;
                            Vector3 physicalHitCenter =
                                nearestHit.point +
                                hitNormal *
                                (slot.Definition.PhysicalRadiusMeters +
                                 GrenadeSurfaceSkinMeters);
                            slot.Current = new ProjectileKinematicState(
                                physicalHitCenter,
                                impactState.VelocityMetersPerSecond);
                            slot.AgeSeconds += impactStepSeconds;
                            slot.DistanceMeters += nearestHit.distance;
                            slot.ProcessedColliderInstanceId =
                                nearestHit.collider != null
                                    ? nearestHit.collider.GetInstanceID()
                                    : 0;
                            slot.Visual.SetPhysicalState(
                                slot.Current.PositionMeters,
                                slot.Current.VelocityMetersPerSecond,
                                CalculateSpinDegrees(in slot));

                            float speed =
                                slot.Current.VelocityMetersPerSecond.magnitude;
                            if (grenade.DetonationMode ==
                                    GrenadeDetonationMode.ContactOrFuse &&
                                speed >=
                                    grenade
                                        .MinimumContactSpeedMetersPerSecond)
                            {
                                TryDetonateGrenade(
                                    slotIndex,
                                    ref slot,
                                    in context,
                                    GrenadeDetonationReason.Contact,
                                    physicalHitCenter,
                                    hitNormal,
                                    hitFraction);
                                return;
                            }

                            remainingTickSeconds -= impactStepSeconds;
                            if (slot.GrenadeBounceCount <
                                    grenade.MaximumBounceCount &&
                                TryBuildBounceVelocity(
                                    slot.Current.VelocityMetersPerSecond,
                                    hitNormal,
                                    grenade.Restitution,
                                    grenade.Friction,
                                    out Vector3 bouncedVelocity))
                            {
                                slot.Current =
                                    new ProjectileKinematicState(
                                        physicalHitCenter,
                                        bouncedVelocity);
                                slot.GrenadeBounceCount++;
                                grenadeBounceCount++;
                                // Only an immediate zero-distance re-hit is ignored. A later
                                // return to the same floor remains eligible in this tick.
                                if (remainingTickSeconds <= 0.000000001d)
                                {
                                    slot.ProcessedColliderInstanceId = 0;
                                }

                                continue;
                            }

                            slot.Current = new ProjectileKinematicState(
                                physicalHitCenter,
                                Vector3.zero);
                            slot.GrenadeResting = true;
                            double untilFuse = Math.Max(
                                0d,
                                grenade.FuseSeconds - slot.AgeSeconds);
                            double consumedRestSeconds = Math.Min(
                                remainingTickSeconds,
                                untilFuse);
                            slot.AgeSeconds += consumedRestSeconds;
                            remainingTickSeconds -= consumedRestSeconds;
                            slot.ProcessedColliderInstanceId = 0;
                            slot.Visual.SetPhysicalState(
                                slot.Current.PositionMeters,
                                Vector3.zero,
                                CalculateSpinDegrees(in slot));
                            if (slot.AgeSeconds + 0.000000001d >=
                                grenade.FuseSeconds)
                            {
                                TryDetonateGrenade(
                                    slotIndex,
                                    ref slot,
                                    in context,
                                    GrenadeDetonationReason.Fuse,
                                    slot.Current.PositionMeters,
                                    hitNormal,
                                    hitFraction);
                                return;
                            }

                            break;
                        }
                    }

                    slot.Current = candidate;
                    slot.AgeSeconds += stepSeconds;
                    slot.DistanceMeters += segmentDistance;
                    remainingTickSeconds -= stepSeconds;
                    slot.ProcessedColliderInstanceId = 0;
                    slot.Visual.SetPhysicalState(
                        slot.Current.PositionMeters,
                        slot.Current.VelocityMetersPerSecond,
                        CalculateSpinDegrees(in slot));

                    if (reachesFuse)
                    {
                        TryDetonateGrenade(
                            slotIndex,
                            ref slot,
                            in context,
                            GrenadeDetonationReason.Fuse,
                            slot.Current.PositionMeters,
                            Vector3.zero,
                            hitFraction: 1f);
                        return;
                    }

                    if (reachesLifetime || reachesRange)
                    {
                        ReturnSlot(
                            slotIndex,
                            ref slot,
                            context.TickIndex,
                            reachesRange
                                ? ProjectileDespawnReason.RangeExceeded
                                : ProjectileDespawnReason.LifetimeExpired,
                            hitFraction);
                        return;
                    }
                }

                samples[slotIndex] = CreateSample(
                    in slot,
                    context.TickIndex,
                    isActive: true,
                    ProjectileDespawnReason.None,
                    hitFraction: 0f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (drawDebugTrajectory)
                {
                    Debug.DrawLine(
                        slot.Previous.PositionMeters,
                        slot.Current.PositionMeters,
                        new Color(1f, 0.42f, 0.08f, 1f),
                        debugTrajectoryDuration,
                        depthTest: true);
                }
#endif
            }
        }

        private bool TryDetonateGrenade(
            int slotIndex,
            ref ProjectileSlot slot,
            in SimulationTickContext context,
            GrenadeDetonationReason reason,
            Vector3 originMeters,
            Vector3 surfaceNormalHint,
            float hitFraction)
        {
            if (slot.GrenadeDetonationConsumed)
            {
                return false;
            }

            // Set the terminal latch before invoking user-facing receivers or events. A callback
            // cannot re-enter this activation and create a second explosion.
            slot.GrenadeDetonationConsumed = true;
            ExplosionParameters explosionParameters =
                slot.GrenadeParameters.Explosion;
            if (!ExplosionRequest.TryCreate(
                    originMeters,
                    surfaceNormalHint,
                    slot.OwnerRoot,
                    in slot.Handle,
                    in slot.ReplayIdentity,
                    reason,
                    in explosionParameters,
                    out ExplosionRequest request) ||
                explosionService == null ||
                !explosionService.TryExplode(
                    in request,
                    out ExplosionResult result) ||
                !result.Succeeded)
            {
                invalidImpactCount++;
                ReturnSlot(
                    slotIndex,
                    ref slot,
                    context.TickIndex,
                    ProjectileDespawnReason.InvalidImpact,
                    hitFraction);
                return false;
            }

            if (reason == GrenadeDetonationReason.Contact)
            {
                grenadeContactDetonationCount++;
            }
            else
            {
                grenadeFuseDetonationCount++;
            }

            ExplosionEvent explosionEvent = result.Event;
            ReturnSlot(
                slotIndex,
                ref slot,
                context.TickIndex,
                reason == GrenadeDetonationReason.Contact
                    ? ProjectileDespawnReason.GrenadeDetonatedContact
                    : reason == GrenadeDetonationReason.BounceLimit
                        ? ProjectileDespawnReason.GrenadeDetonatedBounceLimit
                        : ProjectileDespawnReason.GrenadeDetonatedFuse,
                hitFraction);
            GrenadeDetonated?.Invoke(explosionEvent);
            return true;
        }

        private static bool TryBuildBounceVelocity(
            Vector3 incomingVelocity,
            Vector3 surfaceNormal,
            float restitution,
            float friction,
            out Vector3 bouncedVelocity)
        {
            bouncedVelocity = Vector3.zero;
            if (surfaceNormal.sqrMagnitude <= 0.000000000001f)
            {
                return false;
            }

            Vector3 normal = surfaceNormal.normalized;
            float normalSpeed = Vector3.Dot(incomingVelocity, normal);
            if (normalSpeed >= -0.0001f)
            {
                return false;
            }

            Vector3 normalVelocity = normal * normalSpeed;
            Vector3 tangentVelocity = incomingVelocity - normalVelocity;
            bouncedVelocity =
                tangentVelocity * (1f - friction) -
                normalVelocity * restitution;
            return bouncedVelocity.sqrMagnitude > 0.04f;
        }

        private static float BuildSpinPhaseDegrees(
            in ProjectileReplayIdentity replayIdentity)
        {
            if (!replayIdentity.IsValid)
            {
                return 0f;
            }

            uint mixed = DeterministicImpactRandom.Hash(
                replayIdentity.PelletSeed,
                0x7F4A7C15u);
            return (mixed & 0x00FFFFFFu) *
                   (360f / 16777216f);
        }

        private static float CalculateSpinDegrees(in ProjectileSlot slot)
        {
            if (!slot.GrenadeParameters.IsValid)
            {
                return 0f;
            }

            double unwrapped =
                slot.SpinPhaseDegrees +
                slot.AgeSeconds *
                slot.GrenadeParameters.SpinDegreesPerSecond;
            return Mathf.Repeat((float)(unwrapped % 360d), 360f);
        }

        private int SphereCastSegment(
            in ProjectileSlot slot,
            Vector3 origin,
            Vector3 direction,
            float distanceMeters)
        {
            using (ProjectileProfiler.Sweep.Auto())
            {
                int effectiveMask =
                    slot.Definition.CollisionMask & ~excludedLayerMask;
                return physicsScene.SphereCast(
                    origin,
                    slot.Definition.PhysicalRadiusMeters,
                    direction,
                    sweepHits,
                    distanceMeters,
                    effectiveMask,
                    QueryTriggerInteraction.Ignore);
            }
        }

        private bool TrySelectNearestHit(
            in ProjectileSlot slot,
            int hitCount,
            float maximumDistance,
            out RaycastHit nearest)
        {
            nearest = default;
            float nearestDistance = float.PositiveInfinity;
            int nearestColliderId = int.MaxValue;
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = sweepHits[i];
                Collider collider = hit.collider;
                if (collider == null ||
                    hit.distance < 0f ||
                    hit.distance > maximumDistance + HitTieEpsilonMeters)
                {
                    continue;
                }

                int colliderId = collider.GetInstanceID();
                bool immediateRepeatedGrenadeSurface =
                    slot.Definition.Archetype ==
                        ProjectileArchetype.GrenadeShell &&
                    colliderId == slot.ProcessedColliderInstanceId &&
                    hit.distance <= GrenadeSurfaceSkinMeters * 2f;
                if (immediateRepeatedGrenadeSurface ||
                    IsOwnerCollider(collider, slot.OwnerRoot))
                {
                    continue;
                }

                if (!found ||
                    hit.distance < nearestDistance - HitTieEpsilonMeters ||
                    (Mathf.Abs(hit.distance - nearestDistance) <= HitTieEpsilonMeters &&
                     colliderId < nearestColliderId))
                {
                    found = true;
                    nearest = hit;
                    nearestDistance = hit.distance;
                    nearestColliderId = colliderId;
                }
            }

            return found;
        }

        private void DispatchImpact(
            int slotIndex,
            ref ProjectileSlot slot,
            in RaycastHit hit,
            IImpactReceiver receiver,
            in SimulationTickContext context,
            float hitFraction)
        {
            using (ProjectileProfiler.Impact.Auto())
            {
                Vector3 velocity = slot.Current.VelocityMetersPerSecond;
                float speedSquared = velocity.sqrMagnitude;
                Vector3 incomingDirection =
                    speedSquared > 0.000000000001f
                        ? velocity / Mathf.Sqrt(speedSquared)
                        : Vector3.zero;
                Vector3 normal = hit.normal;
                double energy =
                    0.5d *
                    slot.LaunchParameters.MassKilograms *
                    speedSquared *
                    slot.LaunchParameters.DeformationEnergyMultiplier;

                if (!IsFinite(hit.point) ||
                    !IsFinite(normal) ||
                    normal.sqrMagnitude <= 0.000000000001f ||
                    Vector3.Dot(incomingDirection, normal.normalized) >= -0.0001f ||
                    energy <= 0d ||
                    energy > MaximumImpactEnergyJoules)
                {
                    invalidImpactCount++;
                    ReturnSlot(
                        slotIndex,
                        ref slot,
                        context.TickIndex,
                        ProjectileDespawnReason.InvalidImpact,
                        hitFraction);
                    return;
                }

                SimulationTimestamp timestamp = simulationClock.CreateEventTimestamp();
                bool created;
                ImpactData impact;
                if (slot.LaunchParameters.DeformationEnergyMultiplier.Equals(1f))
                {
                    created = ImpactData.TryCreateKinetic(
                        slot.Definition.ImpactKind,
                        hit.point,
                        normal,
                        incomingDirection,
                        velocity,
                        slot.LaunchParameters.MassKilograms,
                        slot.LaunchParameters.RequestedImpactRadiusMeters,
                        in timestamp,
                        slot.Handle.ActivationId,
                        out impact,
                        out _);
                }
                else
                {
                    created = ImpactData.TryCreateEnergy(
                        slot.Definition.ImpactKind,
                        hit.point,
                        normal,
                        incomingDirection,
                        velocity,
                        (float)energy,
                        slot.LaunchParameters.RequestedImpactRadiusMeters,
                        in timestamp,
                        slot.Handle.ActivationId,
                        out impact,
                        out _);
                }
                if (!created)
                {
                    invalidImpactCount++;
                    ReturnSlot(
                        slotIndex,
                        ref slot,
                        context.TickIndex,
                        ProjectileDespawnReason.InvalidImpact,
                        hitFraction);
                    return;
                }

                receiver.ReceiveImpact(in impact);
                impactCount++;
                uint targetId = receiver is IImpactReceiverIdentity identity
                    ? identity.StableTargetId
                    : 0u;
                var impactEvent = new ProjectileImpactEvent(
                    in slot.Handle,
                    in slot.ReplayIdentity,
                    in impact,
                    targetId);
                ImpactDispatched?.Invoke(impactEvent);
                ReturnSlot(
                    slotIndex,
                    ref slot,
                    context.TickIndex,
                    ProjectileDespawnReason.ReceiverHit,
                    hitFraction);
            }
        }

        private IImpactReceiver FindImpactReceiver(Collider collider)
        {
            if (collider == null)
            {
                return null;
            }

            Transform current = collider.transform;
            while (current != null)
            {
                IImpactReceiver receiver = current.GetComponent<IImpactReceiver>();
                if (receiver is Behaviour behaviour && behaviour.isActiveAndEnabled)
                {
                    return receiver;
                }

                current = current.parent;
            }

            return null;
        }

        private void ReturnSlot(
            int slotIndex,
            ref ProjectileSlot slot,
            long simulationTickIndex,
            ProjectileDespawnReason reason,
            float hitFraction)
        {
            using (ProjectileProfiler.PoolReturn.Auto())
            {
                samples[slotIndex] = CreateSample(
                    in slot,
                    simulationTickIndex,
                    isActive: false,
                    reason,
                    hitFraction);
                slot.Visual.ReturnToPool();
                slot.OwnerRoot = null;
                slot.LaunchParameters = default;
                slot.ReplayIdentity = default;
                slot.GrenadeParameters = default;
                slot.GrenadeResting = false;
                slot.IsActive = false;
                activeCount--;
                returnCount++;
                lastDespawnReason = reason;
            }
        }

        private static ProjectileSample CreateSample(
            in ProjectileSlot slot,
            long simulationTickIndex,
            bool isActive,
            ProjectileDespawnReason despawnReason,
            float hitFraction)
        {
            return new ProjectileSample(
                in slot.Handle,
                slot.Definition.Archetype,
                in slot.ReplayIdentity,
                in slot.Previous,
                in slot.Current,
                slot.AgeSeconds,
                slot.DistanceMeters,
                simulationTickIndex,
                isActive,
                despawnReason,
                slot.ProcessedColliderInstanceId,
                hitFraction,
                slot.Visual != null
                    ? slot.Visual.VisualRotation
                    : Quaternion.identity,
                slot.GrenadeBounceCount,
                slot.GrenadeDetonationConsumed);
        }

        private ProjectileSpawnFailure ValidateSpawnRequest(
            in ProjectileSpawnRequest request)
        {
            if (!isInitialized || simulationClock == null || simulationClock.IsDisposed)
            {
                return ProjectileSpawnFailure.PoolNotInitialized;
            }

            if (simulationClock.Mode != SimulationMode.LiveRecording)
            {
                return ProjectileSpawnFailure.SimulationNotLive;
            }

            if (request.Archetype < ProjectileArchetype.PistolBullet ||
                request.Archetype > ProjectileArchetype.GrenadeShell ||
                !IsFinite(request.PositionMeters) ||
                !IsFinite(request.VelocityMetersPerSecond))
            {
                return ProjectileSpawnFailure.InvalidRequest;
            }

            if (request.Archetype == ProjectileArchetype.GrenadeShell)
            {
                if (!request.GrenadeParameters.IsValid ||
                    explosionService == null ||
                    !explosionService.IsInitialized)
                {
                    return ProjectileSpawnFailure.InvalidRequest;
                }
            }
            else if (request.GrenadeParameters.IsValid)
            {
                return ProjectileSpawnFailure.InvalidRequest;
            }

            double speedSquared =
                ((double)request.VelocityMetersPerSecond.x *
                 request.VelocityMetersPerSecond.x) +
                ((double)request.VelocityMetersPerSecond.y *
                 request.VelocityMetersPerSecond.y) +
                ((double)request.VelocityMetersPerSecond.z *
                 request.VelocityMetersPerSecond.z);
            double maximumSpeedSquared =
                (double)MaximumSpawnSpeedMetersPerSecond *
                MaximumSpawnSpeedMetersPerSecond;
            if (speedSquared <= 0.000000000001d ||
                speedSquared > maximumSpeedSquared)
            {
                return ProjectileSpawnFailure.InvalidRequest;
            }

            ProjectileDefinition definition = FindDefinition(request.Archetype);
            if (definition == null)
            {
                return ProjectileSpawnFailure.UnknownArchetype;
            }

            ProjectileLaunchParameters launch =
                request.LaunchParameters.HasOverrides
                    ? request.LaunchParameters
                    : ProjectileLaunchParameters.FromDefinition(definition);
            if (!launch.HasOverrides)
            {
                return ProjectileSpawnFailure.InvalidRequest;
            }

            if (request.Archetype == ProjectileArchetype.GrenadeShell &&
                request.GrenadeParameters.FuseSeconds >
                    launch.MaximumLifetimeSeconds)
            {
                return ProjectileSpawnFailure.InvalidRequest;
            }

            double energy =
                0.5d *
                launch.MassKilograms *
                speedSquared *
                launch.DeformationEnergyMultiplier;
            return energy > 0d && energy <= MaximumImpactEnergyJoules
                ? ProjectileSpawnFailure.None
                : ProjectileSpawnFailure.InvalidRequest;
        }

        private ProjectileDefinition FindDefinition(ProjectileArchetype archetype)
        {
            if (slots == null)
            {
                return null;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                ProjectileDefinition definition = slots[i].Definition;
                if (definition != null && definition.Archetype == archetype)
                {
                    return definition;
                }
            }

            return null;
        }

        private int FindAvailableSlot(ProjectileArchetype archetype)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsActive &&
                    slots[i].Definition.Archetype == archetype)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsOwnerCollider(Collider collider, Transform ownerRoot)
        {
            if (ownerRoot == null || collider == null)
            {
                return false;
            }

            Transform colliderTransform = collider.transform;
            return colliderTransform == ownerRoot ||
                   colliderTransform.IsChildOf(ownerRoot);
        }

        private static bool TryBuildExcludedLayerMask(out int mask)
        {
            mask = 0;
            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            if (playerWeaponLayer < 0 || replayGhostLayer < 0)
            {
                return false;
            }

            mask = (1 << playerWeaponLayer) | (1 << replayGhostLayer);
            return true;
        }

        private static void IntegrateToDisplacementDistance(
            in ProjectileKinematicState initial,
            Vector3 gravity,
            float linearDragPerSecond,
            double maximumStepSeconds,
            float maximumDistanceMeters,
            out ProjectileKinematicState result,
            out double resultStepSeconds)
        {
            const int bracketSubdivisions = 16;
            double lowerSeconds = 0d;
            double upperSeconds = maximumStepSeconds;
            bool bracketFound = false;

            // Find the first coarse interval that crosses the remaining range. This prevents a
            // later gravity/drag reversal from selecting a state after the first range boundary.
            for (int subdivision = 1; subdivision <= bracketSubdivisions; subdivision++)
            {
                double candidateSeconds =
                    maximumStepSeconds * subdivision / bracketSubdivisions;
                ProjectileIntegrator.Integrate(
                    in initial,
                    gravity,
                    linearDragPerSecond,
                    candidateSeconds,
                    out ProjectileKinematicState candidate);
                float candidateDistance =
                    (candidate.PositionMeters - initial.PositionMeters).magnitude;
                if (candidateDistance >= maximumDistanceMeters)
                {
                    upperSeconds = candidateSeconds;
                    bracketFound = true;
                    break;
                }

                lowerSeconds = candidateSeconds;
            }

            if (!bracketFound)
            {
                lowerSeconds = maximumStepSeconds;
                upperSeconds = maximumStepSeconds;
            }

            for (int iteration = 0; iteration < TimeOfFlightSolveIterations; iteration++)
            {
                double candidateSeconds = (lowerSeconds + upperSeconds) * 0.5d;
                ProjectileIntegrator.Integrate(
                    in initial,
                    gravity,
                    linearDragPerSecond,
                    candidateSeconds,
                    out ProjectileKinematicState candidate);
                float candidateDistance =
                    (candidate.PositionMeters - initial.PositionMeters).magnitude;
                if (candidateDistance <= maximumDistanceMeters)
                {
                    lowerSeconds = candidateSeconds;
                }
                else
                {
                    upperSeconds = candidateSeconds;
                }
            }

            resultStepSeconds = lowerSeconds;
            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond,
                resultStepSeconds,
                out result);
        }

        private static void IntegrateToProjectedDistance(
            in ProjectileKinematicState initial,
            Vector3 gravity,
            float linearDragPerSecond,
            double maximumStepSeconds,
            Vector3 sweepDirection,
            float projectedDistanceMeters,
            out ProjectileKinematicState result,
            out double resultStepSeconds)
        {
            const int bracketSubdivisions = 16;
            double lowerSeconds = 0d;
            double upperSeconds = maximumStepSeconds;
            bool bracketFound = false;

            // Find the first coarse interval that crosses the swept contact. This remains safe
            // when a very low-speed projectile reverses later in an unusually large fixed step.
            for (int subdivision = 1; subdivision <= bracketSubdivisions; subdivision++)
            {
                double candidateSeconds =
                    maximumStepSeconds * subdivision / bracketSubdivisions;
                ProjectileIntegrator.Integrate(
                    in initial,
                    gravity,
                    linearDragPerSecond,
                    candidateSeconds,
                    out ProjectileKinematicState candidate);
                float projectedDistance = Vector3.Dot(
                    candidate.PositionMeters - initial.PositionMeters,
                    sweepDirection);
                if (projectedDistance >= projectedDistanceMeters)
                {
                    upperSeconds = candidateSeconds;
                    bracketFound = true;
                    break;
                }

                lowerSeconds = candidateSeconds;
            }

            if (!bracketFound)
            {
                lowerSeconds = maximumStepSeconds;
                upperSeconds = maximumStepSeconds;
            }

            for (int iteration = 0; iteration < TimeOfFlightSolveIterations; iteration++)
            {
                double candidateSeconds = (lowerSeconds + upperSeconds) * 0.5d;
                ProjectileIntegrator.Integrate(
                    in initial,
                    gravity,
                    linearDragPerSecond,
                    candidateSeconds,
                    out ProjectileKinematicState candidate);
                float projectedDistance = Vector3.Dot(
                    candidate.PositionMeters - initial.PositionMeters,
                    sweepDirection);
                if (projectedDistance >= projectedDistanceMeters)
                {
                    upperSeconds = candidateSeconds;
                }
                else
                {
                    lowerSeconds = candidateSeconds;
                }
            }

            resultStepSeconds = (lowerSeconds + upperSeconds) * 0.5d;
            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond,
                resultStepSeconds,
                out result);
        }

        private bool ConfigurationMatches(
            ProjectileDefinition[] sourceDefinitions,
            int expectedCapacity)
        {
            if (initializedDefinitions == null ||
                initializedDefinitions.Length != sourceDefinitions.Length ||
                initializedDefinitionSignatures == null ||
                initializedDefinitionSignatures.Length != sourceDefinitions.Length ||
                initializedSweepBufferCapacity != Mathf.Clamp(sweepBufferCapacity, 4, 128) ||
                slots == null ||
                slots.Length != expectedCapacity ||
                samples == null ||
                samples.Length != expectedCapacity ||
                pooledRoots == null ||
                pooledRoots.Length != expectedCapacity ||
                sweepHits == null)
            {
                return false;
            }

            for (int i = 0; i < sourceDefinitions.Length; i++)
            {
                if (!ReferenceEquals(initializedDefinitions[i], sourceDefinitions[i]) ||
                    !initializedDefinitionSignatures[i].Matches(sourceDefinitions[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private void DestroyWarmUpInstances()
        {
            if (pooledRoots != null)
            {
                for (int i = 0; i < pooledRoots.Length; i++)
                {
                    GameObject root = pooledRoots[i];
                    if (root == null)
                    {
                        continue;
                    }

                    if (Application.isPlaying)
                    {
                        Destroy(root);
                    }
                    else
                    {
                        DestroyImmediate(root);
                    }
                }
            }

            initializedDefinitions = null;
            initializedDefinitionSignatures = null;
            initializedSweepBufferCapacity = 0;
            pooledRoots = null;
            slots = null;
            samples = null;
            sweepHits = null;
            livePresentationSuppressed = false;
        }

        private void OnDestroy()
        {
            ShutdownOwned();
            DestroyWarmUpInstances();
        }

        private void OnValidate()
        {
            demonstrationSpeedScale = ClampFinite(
                demonstrationSpeedScale,
                MinimumDemonstrationSpeedScale,
                MaximumDemonstrationSpeedScale,
                1f);
            sweepBufferCapacity = Mathf.Clamp(sweepBufferCapacity, 4, 128);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            debugTrajectoryDuration =
                ClampFinite(debugTrajectoryDuration, 0f, 5f, 0.25f);
#endif

            if (definitions == null)
            {
                definitions = Array.Empty<ProjectileDefinition>();
                return;
            }

            for (int i = 0; i < definitions.Length; i++)
            {
                definitions[i]?.ClampSerializedValues();
            }
        }

        private static float ClampFinite(
            float value,
            float minimum,
            float maximum,
            float fallback)
        {
            return !IsFinite(value) ? fallback : Mathf.Clamp(value, minimum, maximum);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private readonly struct ProjectileDefinitionSignature
        {
            public ProjectileDefinitionSignature(ProjectileDefinition definition)
            {
                Archetype = definition.Archetype;
                VisualPrefab = definition.VisualPrefab;
                PrewarmCapacity = definition.PrewarmCapacity;
                PhysicalRadiusMeters = definition.PhysicalRadiusMeters;
                MassKilograms = definition.MassKilograms;
                GravityScale = definition.GravityScale;
                LinearDragPerSecond = definition.LinearDragPerSecond;
                MaximumLifetimeSeconds = definition.MaximumLifetimeSeconds;
                MaximumRangeMeters = definition.MaximumRangeMeters;
                RequestedImpactRadiusMeters = definition.RequestedImpactRadiusMeters;
                CollisionMask = definition.CollisionMask;
                ImpactKind = definition.ImpactKind;
            }

            private ProjectileArchetype Archetype { get; }
            private GameObject VisualPrefab { get; }
            private int PrewarmCapacity { get; }
            private float PhysicalRadiusMeters { get; }
            private float MassKilograms { get; }
            private float GravityScale { get; }
            private float LinearDragPerSecond { get; }
            private float MaximumLifetimeSeconds { get; }
            private float MaximumRangeMeters { get; }
            private float RequestedImpactRadiusMeters { get; }
            private int CollisionMask { get; }
            private ImpactKind ImpactKind { get; }

            public bool Matches(ProjectileDefinition definition)
            {
                return definition != null &&
                       definition.Archetype == Archetype &&
                       ReferenceEquals(definition.VisualPrefab, VisualPrefab) &&
                       definition.PrewarmCapacity == PrewarmCapacity &&
                       definition.PhysicalRadiusMeters.Equals(PhysicalRadiusMeters) &&
                       definition.MassKilograms.Equals(MassKilograms) &&
                       definition.GravityScale.Equals(GravityScale) &&
                       definition.LinearDragPerSecond.Equals(LinearDragPerSecond) &&
                       definition.MaximumLifetimeSeconds.Equals(MaximumLifetimeSeconds) &&
                       definition.MaximumRangeMeters.Equals(MaximumRangeMeters) &&
                       definition.RequestedImpactRadiusMeters.Equals(
                           RequestedImpactRadiusMeters) &&
                       definition.CollisionMask == CollisionMask &&
                       definition.ImpactKind == ImpactKind;
            }
        }

        private struct ProjectileSlot
        {
            public ProjectileSlot(
                ProjectileDefinition definition,
                BallisticProjectile visual)
            {
                Definition = definition;
                Visual = visual;
                Handle = default;
                Previous = default;
                Current = default;
                OwnerRoot = null;
                LaunchParameters = default;
                ReplayIdentity = default;
                GrenadeParameters = default;
                AgeSeconds = 0d;
                DistanceMeters = 0f;
                EarliestTickIndex = 0L;
                ActivationSequence = 0u;
                ProcessedColliderInstanceId = 0;
                GrenadeBounceCount = 0;
                GrenadeDetonationConsumed = false;
                GrenadeResting = false;
                SpinPhaseDegrees = 0f;
                IsActive = false;
            }

            public ProjectileDefinition Definition;
            public BallisticProjectile Visual;
            public ProjectileHandle Handle;
            public ProjectileKinematicState Previous;
            public ProjectileKinematicState Current;
            public Transform OwnerRoot;
            public ProjectileLaunchParameters LaunchParameters;
            public ProjectileReplayIdentity ReplayIdentity;
            public GrenadeFlightParameters GrenadeParameters;
            public double AgeSeconds;
            public float DistanceMeters;
            public long EarliestTickIndex;
            public uint ActivationSequence;
            public int ProcessedColliderInstanceId;
            public int GrenadeBounceCount;
            public bool GrenadeDetonationConsumed;
            public bool GrenadeResting;
            public float SpinPhaseDegrees;
            public bool IsActive;
        }
    }
}
