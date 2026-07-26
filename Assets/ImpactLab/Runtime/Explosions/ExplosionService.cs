using System;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Explosions
{
    /// <summary>
    /// Fixed-capacity explosion query/dispatch service. One detonation performs one bounded
    /// overlap, deduplicates logical receivers and rigidbodies, then applies strict line of
    /// sight. Saturated LOS queries fail closed for that target instead of allowing force or
    /// deformation through unknown geometry.
    /// </summary>
    [AddComponentMenu("Impact Lab/Explosions/Explosion Service")]
    [DefaultExecutionOrder(-9985)]
    [DisallowMultipleComponent]
    public sealed class ExplosionService : MonoBehaviour
    {
        private const int MinimumQueryCapacity = 4;
        private const int MaximumQueryCapacity = 512;
        private const int MaximumLogicalCapacity = 256;
        private const float MinimumEffectLifetimeSeconds = 0.01f;
        private const float MaximumEffectLifetimeSeconds = 30f;
        private const float LineOfSightOriginOffsetMeters = 0.02f;
        private const float LineOfSightDistancePaddingMeters = 0.01f;
        private const float OcclusionDistanceToleranceMeters = 0.001f;
        private const float MinimumDirectionSquared = 0.000000000001f;

        [Header("Bounded queries")]
        [SerializeField]
        [Tooltip("Maximum colliders returned by the one non-allocating overlap query. Saturation is reported and fails closed to avoid an order-dependent partial blast.")]
        [Range(MinimumQueryCapacity, MaximumQueryCapacity)]
        private int overlapBufferCapacity = 96;

        [SerializeField]
        [Tooltip("Maximum ray hits examined for one target. Saturation rejects that target because visibility cannot be proven.")]
        [Range(MinimumQueryCapacity, MaximumQueryCapacity)]
        private int lineOfSightBufferCapacity = 32;

        [SerializeField]
        [Tooltip("Maximum unique impact receivers processed by one explosion.")]
        [Range(1, MaximumLogicalCapacity)]
        private int receiverCapacity = 32;

        [SerializeField]
        [Tooltip("Maximum unique Rigidbody instances considered by one explosion.")]
        [Range(1, MaximumLogicalCapacity)]
        private int rigidbodyCapacity = 32;

        [Header("Layers")]
        [SerializeField]
        [Tooltip("Layers included by Physics.OverlapSphereNonAlloc. Receiver and force masks further restrict the bounded result.")]
        private LayerMask overlapLayerMask = ~0;

        [SerializeField]
        [Tooltip("Layers whose IImpactReceiver hierarchy may receive Explosion ImpactData.")]
        private LayerMask receiverLayerMask = ~0;

        [SerializeField]
        [Tooltip("Solid layers that can occlude deformation and Rigidbody impulse. Triggers are always ignored.")]
        private LayerMask occlusionLayerMask = ~0;

        [SerializeField]
        [Tooltip("Explicit allow-list for dynamic Rigidbody explosion impulse. Zero is a safe visual/deformation-only default.")]
        private LayerMask rigidbodyForceLayerMask;

        [Header("Pooled presentation")]
        [SerializeField]
        [Tooltip("Optional first-party VFX/audio prefab. Every instance is created during Initialize, never during a detonation.")]
        private GameObject explosionEffectPrefab;

        [SerializeField]
        [Tooltip("Number of blast effects prewarmed when a prefab is assigned.")]
        [Range(1, 32)]
        private int effectPoolCapacity = 8;

        [SerializeField]
        [Tooltip("Unscaled presentation lifetime before a pooled effect is cleared and returned.")]
        [Range(MinimumEffectLifetimeSeconds, MaximumEffectLifetimeSeconds)]
        private float effectLifetimeSeconds = 1.2f;

        [SerializeField]
        [Tooltip("Optional approved explosion clip played by the pooled effect AudioSource.")]
        private AudioClip explosionAudioClip;

        [SerializeField]
        [Tooltip("Volume applied to the pooled explosion AudioSource.")]
        [Range(0f, 1f)]
        private float explosionAudioVolume = 0.9f;

        private ISimulationClock simulationClock;
        private Collider[] overlapBuffer;
        private RaycastHit[] lineOfSightBuffer;
        private ReceiverCandidate[] receiverCandidates;
        private RigidbodyCandidate[] rigidbodyCandidates;
        private ExplosionEffectInstance[] effectInstances;
        private double[] effectExpiryTimes;
        private GameObject initializedEffectPrefab;
        private int nextEffectIndex;
        private bool isInitialized;

        private uint explosionCount;
        private uint receiverImpactCount;
        private uint occludedReceiverCount;
        private uint rigidbodyImpulseCount;
        private uint invalidImpactCount;
        private uint overlapBufferSaturationCount;
        private uint receiverBufferSaturationCount;
        private uint rigidbodyBufferSaturationCount;
        private uint lineOfSightBufferSaturationCount;
        private uint effectEmissionCount;
        private uint effectReuseCount;

        public event Action<ExplosionEvent> ExplosionOccurred;

        public event Action<ExplosionTargetEvent> TargetImpacted;

        public bool IsInitialized => isInitialized;

        public bool IsConfigured =>
            isInitialized &&
            overlapBuffer != null &&
            lineOfSightBuffer != null &&
            receiverCandidates != null &&
            rigidbodyCandidates != null;

        public ExplosionDiagnostics Diagnostics =>
            new ExplosionDiagnostics(
                overlapBuffer != null ? overlapBuffer.Length : 0,
                lineOfSightBuffer != null ? lineOfSightBuffer.Length : 0,
                receiverCandidates != null ? receiverCandidates.Length : 0,
                rigidbodyCandidates != null ? rigidbodyCandidates.Length : 0,
                effectInstances != null ? effectInstances.Length : 0,
                explosionCount,
                receiverImpactCount,
                occludedReceiverCount,
                rigidbodyImpulseCount,
                invalidImpactCount,
                overlapBufferSaturationCount,
                receiverBufferSaturationCount,
                rigidbodyBufferSaturationCount,
                lineOfSightBufferSaturationCount,
                effectEmissionCount,
                effectReuseCount);

        public bool Initialize(ISimulationClock clock)
        {
            return InitializeInternal(clock);
        }

        internal bool InitializeOwned(ISimulationClock clock)
        {
            return InitializeInternal(clock);
        }

        /// <summary>
        /// Executes one complete blast synchronously. ProjectilePool owns the one-shot detonation
        /// gate; the service guarantees one receiver request for each unique stable target ID.
        /// </summary>
        public bool TryExplode(
            in ExplosionRequest request,
            out ExplosionResult result)
        {
            using (ExplosionProfiler.Explode.Auto())
            {
                if (!isInitialized ||
                    simulationClock == null ||
                    simulationClock.IsDisposed)
                {
                    result = new ExplosionResult(
                        false,
                        ExplosionFailure.ServiceNotInitialized,
                        default);
                    return false;
                }

                if (!request.IsValid)
                {
                    result = new ExplosionResult(
                        false,
                        ExplosionFailure.InvalidRequest,
                        default);
                    return false;
                }

                if (simulationClock.Mode != SimulationMode.LiveRecording)
                {
                    result = new ExplosionResult(
                        false,
                        ExplosionFailure.SimulationNotLive,
                        default);
                    return false;
                }

                int overlapCount;
                using (ExplosionProfiler.OverlapQuery.Auto())
                {
                    overlapCount = Physics.OverlapSphereNonAlloc(
                        request.OriginMeters,
                        request.Parameters.RadiusMeters,
                        overlapBuffer,
                        overlapLayerMask,
                        QueryTriggerInteraction.Ignore);
                }

                bool overlapSaturated = overlapCount >= overlapBuffer.Length;
                if (overlapSaturated)
                {
                    overlapBufferSaturationCount++;
                }

                int uniqueReceiverCount = 0;
                int uniqueRigidbodyCount = 0;
                bool receiverSaturated = false;
                bool rigidbodySaturated = false;
                if (!overlapSaturated)
                {
                    BuildCandidateBuffers(
                        in request,
                        overlapCount,
                        out uniqueReceiverCount,
                        out uniqueRigidbodyCount,
                        out receiverSaturated,
                        out rigidbodySaturated);
                }
                if (receiverSaturated)
                {
                    receiverBufferSaturationCount++;
                    uniqueReceiverCount = 0;
                }

                if (rigidbodySaturated)
                {
                    rigidbodyBufferSaturationCount++;
                    uniqueRigidbodyCount = 0;
                }

                SortReceiverCandidates(uniqueReceiverCount);
                SortRigidbodyCandidates(uniqueRigidbodyCount);
                SimulationTimestamp timestamp =
                    simulationClock.CreateEventTimestamp();
                ProjectileHandle projectile = request.Projectile;
                ProjectileReplayIdentity replayIdentity =
                    request.ReplayIdentity;
                ExplosionParameters parameters = request.Parameters;
                int dispatchedReceiverCount = 0;
                int blockedReceiverCount = 0;
                int appliedRigidbodyCount = 0;
                bool lineOfSightSaturated = false;

                using (ExplosionProfiler.Dispatch.Auto())
                {
                    for (int index = 0; index < uniqueReceiverCount; index++)
                    {
                        ref ReceiverCandidate candidate =
                            ref receiverCandidates[index];
                        if (!TryResolveReceiverContact(
                                in request,
                                in candidate,
                                out Vector3 worldPoint,
                                out Vector3 surfaceNormal,
                                out Vector3 incomingDirection,
                                out float distanceMeters,
                                ref lineOfSightSaturated))
                        {
                            blockedReceiverCount++;
                            continue;
                        }

                        float falloff =
                            request.Parameters.EvaluateFalloff(distanceMeters);
                        float energyJoules =
                            request.Parameters.PeakEnergyJoules * falloff;
                        if (falloff <= 0f || energyJoules <= 0f)
                        {
                            continue;
                        }

                        Vector3 propagationVelocity =
                            incomingDirection *
                            request.Parameters.PropagationSpeedMetersPerSecond;
                        if (!ImpactData.TryCreateEnergy(
                                ImpactKind.Explosion,
                                worldPoint,
                                surfaceNormal,
                                incomingDirection,
                                propagationVelocity,
                                energyJoules,
                                request.Parameters.DeformationRadiusMeters,
                                in timestamp,
                                request.SourceId,
                                out ImpactData impact,
                                out _))
                        {
                            invalidImpactCount++;
                            continue;
                        }

                        candidate.Receiver.ReceiveImpact(in impact);
                        dispatchedReceiverCount++;
                        receiverImpactCount++;
                        var targetEvent = new ExplosionTargetEvent(
                            in projectile,
                            in replayIdentity,
                            in impact,
                            candidate.StableTargetId,
                            distanceMeters,
                            falloff);
                        TargetImpacted?.Invoke(targetEvent);
                    }
                }

                if (request.Parameters.HasRigidbodyImpulse &&
                    rigidbodyForceLayerMask.value != 0)
                {
                    using (ExplosionProfiler.RigidbodyImpulse.Auto())
                    {
                        for (int index = 0;
                             index < uniqueRigidbodyCount;
                             index++)
                        {
                            ref RigidbodyCandidate candidate =
                                ref rigidbodyCandidates[index];
                            Rigidbody body = candidate.Body;
                            if (body == null ||
                                body.isKinematic ||
                                !body.gameObject.activeInHierarchy ||
                                !ContainsLayer(
                                    rigidbodyForceLayerMask,
                                    body.gameObject.layer) ||
                                !HasRigidbodyLineOfSight(
                                    in request,
                                    in candidate,
                                    out float distanceMeters,
                                    ref lineOfSightSaturated))
                            {
                                continue;
                            }

                            float falloff =
                                request.Parameters.EvaluateFalloff(
                                    distanceMeters);
                            float impulse =
                                request.Parameters
                                    .MaximumRigidbodyImpulseNewtonSeconds *
                                falloff;
                            if (impulse <= 0f)
                            {
                                continue;
                            }

                            Vector3 forceDirection =
                                body.worldCenterOfMass -
                                request.OriginMeters;
                            if (forceDirection.sqrMagnitude <=
                                MinimumDirectionSquared)
                            {
                                forceDirection =
                                    ResolveFallbackIncomingDirection(
                                        in request);
                            }
                            else
                            {
                                forceDirection.Normalize();
                            }

                            // Falloff is evaluated exactly once above. AddExplosionForce would
                            // apply Unity's own second distance falloff and make the documented
                            // ExplosionParameters curve inaccurate.
                            body.AddForceAtPosition(
                                forceDirection * impulse,
                                candidate.RepresentativePoint,
                                ForceMode.Impulse);
                            appliedRigidbodyCount++;
                            rigidbodyImpulseCount++;
                        }
                    }
                }

                EmitEffect(in request);
                explosionCount++;
                occludedReceiverCount += (uint)blockedReceiverCount;
                var explosionEvent = new ExplosionEvent(
                    in projectile,
                    in replayIdentity,
                    request.DetonationReason,
                    request.OriginMeters,
                    request.SurfaceNormalHintWorld,
                    request.HasSurfaceNormalHint,
                    in parameters,
                    in timestamp,
                    overlapCount,
                    dispatchedReceiverCount,
                    blockedReceiverCount,
                    appliedRigidbodyCount,
                    overlapSaturated,
                    receiverSaturated,
                    rigidbodySaturated,
                    lineOfSightSaturated);
                ExplosionOccurred?.Invoke(explosionEvent);
                result = new ExplosionResult(
                    true,
                    ExplosionFailure.None,
                    in explosionEvent);
                return true;
            }
        }

        internal bool ConfigureForTests(
            int configuredOverlapCapacity,
            int configuredLineOfSightCapacity,
            int configuredReceiverCapacity,
            int configuredRigidbodyCapacity,
            LayerMask configuredOverlapMask,
            LayerMask configuredReceiverMask,
            LayerMask configuredOcclusionMask,
            LayerMask configuredRigidbodyForceMask,
            GameObject configuredEffectPrefab,
            int configuredEffectCapacity,
            float configuredEffectLifetimeSeconds,
            AudioClip configuredAudioClip)
        {
            if (isInitialized ||
                configuredOverlapCapacity < MinimumQueryCapacity ||
                configuredOverlapCapacity > MaximumQueryCapacity ||
                configuredLineOfSightCapacity < MinimumQueryCapacity ||
                configuredLineOfSightCapacity > MaximumQueryCapacity ||
                configuredReceiverCapacity < 1 ||
                configuredReceiverCapacity > MaximumLogicalCapacity ||
                configuredRigidbodyCapacity < 1 ||
                configuredRigidbodyCapacity > MaximumLogicalCapacity ||
                configuredEffectCapacity < 0 ||
                configuredEffectCapacity > 32 ||
                !IsFiniteInRange(
                    configuredEffectLifetimeSeconds,
                    MinimumEffectLifetimeSeconds,
                    MaximumEffectLifetimeSeconds))
            {
                return false;
            }

            overlapBufferCapacity = configuredOverlapCapacity;
            lineOfSightBufferCapacity = configuredLineOfSightCapacity;
            receiverCapacity = configuredReceiverCapacity;
            rigidbodyCapacity = configuredRigidbodyCapacity;
            overlapLayerMask = configuredOverlapMask;
            receiverLayerMask = configuredReceiverMask;
            occlusionLayerMask = configuredOcclusionMask;
            rigidbodyForceLayerMask = configuredRigidbodyForceMask;
            explosionEffectPrefab = configuredEffectPrefab;
            effectPoolCapacity = configuredEffectCapacity;
            effectLifetimeSeconds = configuredEffectLifetimeSeconds;
            explosionAudioClip = configuredAudioClip;
            return configuredEffectPrefab == null ||
                   configuredEffectCapacity > 0;
        }

        internal void TickEffectsForTests(double presentationTimeSeconds)
        {
            TickEffects(presentationTimeSeconds);
        }

        internal void ShutdownOwned()
        {
            if (effectInstances != null)
            {
                for (int index = 0; index < effectInstances.Length; index++)
                {
                    ExplosionEffectInstance instance = effectInstances[index];
                    if (instance != null)
                    {
                        instance.StopAndClear();
                    }
                }
            }

            simulationClock = null;
            isInitialized = false;
        }

        private bool InitializeInternal(ISimulationClock clock)
        {
            if (isInitialized)
            {
                return ReferenceEquals(simulationClock, clock);
            }

            if (clock == null ||
                clock.IsDisposed ||
                overlapBufferCapacity < MinimumQueryCapacity ||
                overlapBufferCapacity > MaximumQueryCapacity ||
                lineOfSightBufferCapacity < MinimumQueryCapacity ||
                lineOfSightBufferCapacity > MaximumQueryCapacity ||
                receiverCapacity < 1 ||
                receiverCapacity > MaximumLogicalCapacity ||
                rigidbodyCapacity < 1 ||
                rigidbodyCapacity > MaximumLogicalCapacity)
            {
                return false;
            }

            using (ExplosionProfiler.WarmUp.Auto())
            {
                EnsureQueryBuffers();
                if (!EnsureEffectPool())
                {
                    return false;
                }
            }

            simulationClock = clock;
            isInitialized = true;
            return true;
        }

        private void EnsureQueryBuffers()
        {
            if (overlapBuffer == null ||
                overlapBuffer.Length != overlapBufferCapacity)
            {
                overlapBuffer = new Collider[overlapBufferCapacity];
            }

            if (lineOfSightBuffer == null ||
                lineOfSightBuffer.Length != lineOfSightBufferCapacity)
            {
                lineOfSightBuffer =
                    new RaycastHit[lineOfSightBufferCapacity];
            }

            if (receiverCandidates == null ||
                receiverCandidates.Length != receiverCapacity)
            {
                receiverCandidates =
                    new ReceiverCandidate[receiverCapacity];
            }

            if (rigidbodyCandidates == null ||
                rigidbodyCandidates.Length != rigidbodyCapacity)
            {
                rigidbodyCandidates =
                    new RigidbodyCandidate[rigidbodyCapacity];
            }
        }

        private bool EnsureEffectPool()
        {
            int requiredCapacity = explosionEffectPrefab != null
                ? effectPoolCapacity
                : 0;
            if (requiredCapacity < 0 || requiredCapacity > 32)
            {
                return false;
            }

            if (effectInstances != null &&
                effectInstances.Length == requiredCapacity &&
                initializedEffectPrefab == explosionEffectPrefab)
            {
                for (int index = 0; index < effectInstances.Length; index++)
                {
                    if (effectInstances[index] == null)
                    {
                        return false;
                    }

                    effectInstances[index].WarmUp();
                    effectExpiryTimes[index] = 0d;
                }

                nextEffectIndex = 0;
                return true;
            }

            DestroyEffectPool();
            effectInstances =
                requiredCapacity > 0
                    ? new ExplosionEffectInstance[requiredCapacity]
                    : Array.Empty<ExplosionEffectInstance>();
            effectExpiryTimes =
                requiredCapacity > 0
                    ? new double[requiredCapacity]
                    : Array.Empty<double>();
            initializedEffectPrefab = explosionEffectPrefab;
            nextEffectIndex = 0;

            for (int index = 0; index < requiredCapacity; index++)
            {
                GameObject instanceRoot = Instantiate(
                    explosionEffectPrefab,
                    transform);
                instanceRoot.name =
                    $"{explosionEffectPrefab.name}_Pooled_{index + 1:00}";
                ExplosionEffectInstance instance =
                    instanceRoot.GetComponent<ExplosionEffectInstance>();
                if (instance == null)
                {
                    instance =
                        instanceRoot.AddComponent<ExplosionEffectInstance>();
                }

                instance.WarmUp();
                effectInstances[index] = instance;
            }

            return true;
        }

        private void BuildCandidateBuffers(
            in ExplosionRequest request,
            int overlapCount,
            out int uniqueReceiverCount,
            out int uniqueRigidbodyCount,
            out bool receiverSaturated,
            out bool rigidbodySaturated)
        {
            uniqueReceiverCount = 0;
            uniqueRigidbodyCount = 0;
            receiverSaturated = false;
            rigidbodySaturated = false;

            for (int overlapIndex = 0;
                 overlapIndex < overlapCount;
                 overlapIndex++)
            {
                Collider collider = overlapBuffer[overlapIndex];
                if (collider == null ||
                    IsOwnedCollider(collider, request.OwnerRoot))
                {
                    continue;
                }

                Vector3 representativePoint =
                    ResolveRepresentativePoint(
                        collider,
                        request.OriginMeters);
                float distanceSquared =
                    (representativePoint - request.OriginMeters).sqrMagnitude;

                if (ContainsLayer(receiverLayerMask, collider.gameObject.layer))
                {
                    IImpactReceiver receiver = FindImpactReceiver(collider);
                    if (receiver != null)
                    {
                        uint stableTargetId =
                            receiver is IImpactReceiverIdentity identity
                                ? identity.StableTargetId
                                : 0u;
                        int candidateIndex = FindReceiverCandidate(
                            receiver,
                            stableTargetId,
                            uniqueReceiverCount);
                        if (candidateIndex >= 0)
                        {
                            if (distanceSquared <
                                receiverCandidates[candidateIndex]
                                    .DistanceSquared)
                            {
                                receiverCandidates[candidateIndex]
                                    .SetRepresentative(
                                        collider,
                                        representativePoint,
                                        distanceSquared);
                            }
                        }
                        else if (uniqueReceiverCount <
                                 receiverCandidates.Length)
                        {
                            int fallbackInstanceId =
                                receiver is UnityEngine.Object receiverObject
                                    ? receiverObject.GetInstanceID()
                                    : collider.GetInstanceID();
                            receiverCandidates[uniqueReceiverCount] =
                                new ReceiverCandidate(
                                    receiver,
                                    collider,
                                    stableTargetId,
                                    fallbackInstanceId,
                                    representativePoint,
                                    distanceSquared);
                            uniqueReceiverCount++;
                        }
                        else
                        {
                            receiverSaturated = true;
                        }
                    }
                }

                Rigidbody body = collider.attachedRigidbody;
                if (body == null ||
                    !ContainsLayer(
                        rigidbodyForceLayerMask,
                        body.gameObject.layer))
                {
                    continue;
                }

                int bodyIndex =
                    FindRigidbodyCandidate(body, uniqueRigidbodyCount);
                if (bodyIndex >= 0)
                {
                    if (distanceSquared <
                        rigidbodyCandidates[bodyIndex].DistanceSquared)
                    {
                        rigidbodyCandidates[bodyIndex]
                            .SetRepresentative(
                                collider,
                                representativePoint,
                                distanceSquared);
                    }
                }
                else if (uniqueRigidbodyCount <
                         rigidbodyCandidates.Length)
                {
                    rigidbodyCandidates[uniqueRigidbodyCount] =
                        new RigidbodyCandidate(
                            body,
                            collider,
                            representativePoint,
                            distanceSquared);
                    uniqueRigidbodyCount++;
                }
                else
                {
                    rigidbodySaturated = true;
                }
            }
        }

        private bool TryResolveReceiverContact(
            in ExplosionRequest request,
            in ReceiverCandidate candidate,
            out Vector3 worldPoint,
            out Vector3 surfaceNormal,
            out Vector3 incomingDirection,
            out float distanceMeters,
            ref bool lineOfSightSaturated)
        {
            worldPoint = candidate.RepresentativePoint;
            Vector3 radial = worldPoint - request.OriginMeters;
            distanceMeters = Mathf.Sqrt(
                Mathf.Max(0f, radial.sqrMagnitude));
            incomingDirection =
                radial.sqrMagnitude > MinimumDirectionSquared
                    ? radial.normalized
                    : ResolveFallbackIncomingDirection(in request);
            surfaceNormal = -incomingDirection;

            if (distanceMeters <= OcclusionDistanceToleranceMeters ||
                occlusionLayerMask.value == 0)
            {
                return true;
            }

            Vector3 queryOrigin =
                ResolveLineOfSightOrigin(in request);
            Vector3 queryVector = worldPoint - queryOrigin;
            float queryDistance = queryVector.magnitude;
            if (queryDistance <= OcclusionDistanceToleranceMeters)
            {
                return true;
            }

            int hitCount;
            using (ExplosionProfiler.LineOfSight.Auto())
            {
                hitCount = Physics.RaycastNonAlloc(
                    queryOrigin,
                    queryVector / queryDistance,
                    lineOfSightBuffer,
                    queryDistance + LineOfSightDistancePaddingMeters,
                    occlusionLayerMask,
                    QueryTriggerInteraction.Ignore);
            }

            if (hitCount >= lineOfSightBuffer.Length)
            {
                lineOfSightSaturated = true;
                lineOfSightBufferSaturationCount++;
                return false;
            }

            float nearestBlockerDistance = float.PositiveInfinity;
            float nearestTargetDistance = float.PositiveInfinity;
            RaycastHit nearestTargetHit = default;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                RaycastHit hit = lineOfSightBuffer[hitIndex];
                if (hit.collider == null ||
                    hit.distance < 0f ||
                    IsOwnedCollider(hit.collider, request.OwnerRoot))
                {
                    continue;
                }

                IImpactReceiver hitReceiver =
                    FindImpactReceiver(hit.collider);
                if (IsSameReceiver(
                        candidate.Receiver,
                        candidate.StableTargetId,
                        hitReceiver))
                {
                    if (hit.distance < nearestTargetDistance)
                    {
                        nearestTargetDistance = hit.distance;
                        nearestTargetHit = hit;
                    }
                }
                else if (hit.distance < nearestBlockerDistance)
                {
                    nearestBlockerDistance = hit.distance;
                }
            }

            float endpointDistance =
                nearestTargetDistance < float.PositiveInfinity
                    ? nearestTargetDistance
                    : queryDistance;
            if (nearestBlockerDistance + OcclusionDistanceToleranceMeters <
                endpointDistance)
            {
                return false;
            }

            if (nearestTargetDistance < float.PositiveInfinity)
            {
                worldPoint = nearestTargetHit.point;
                radial = worldPoint - request.OriginMeters;
                distanceMeters = radial.magnitude;
                incomingDirection =
                    radial.sqrMagnitude > MinimumDirectionSquared
                        ? radial.normalized
                        : ResolveFallbackIncomingDirection(in request);
                surfaceNormal =
                    nearestTargetHit.normal.sqrMagnitude >
                    MinimumDirectionSquared
                        ? nearestTargetHit.normal.normalized
                        : -incomingDirection;
                if (Vector3.Dot(incomingDirection, surfaceNormal) >=
                    -0.0001f)
                {
                    surfaceNormal = -incomingDirection;
                }
            }

            return true;
        }

        private bool HasRigidbodyLineOfSight(
            in ExplosionRequest request,
            in RigidbodyCandidate candidate,
            out float distanceMeters,
            ref bool lineOfSightSaturated)
        {
            Vector3 radial =
                candidate.RepresentativePoint - request.OriginMeters;
            distanceMeters = radial.magnitude;
            if (distanceMeters <= OcclusionDistanceToleranceMeters ||
                occlusionLayerMask.value == 0)
            {
                return true;
            }

            Vector3 queryOrigin =
                ResolveLineOfSightOrigin(in request);
            Vector3 queryVector =
                candidate.RepresentativePoint - queryOrigin;
            float queryDistance = queryVector.magnitude;
            if (queryDistance <= OcclusionDistanceToleranceMeters)
            {
                return true;
            }

            int hitCount;
            using (ExplosionProfiler.LineOfSight.Auto())
            {
                hitCount = Physics.RaycastNonAlloc(
                    queryOrigin,
                    queryVector / queryDistance,
                    lineOfSightBuffer,
                    queryDistance + LineOfSightDistancePaddingMeters,
                    occlusionLayerMask,
                    QueryTriggerInteraction.Ignore);
            }

            if (hitCount >= lineOfSightBuffer.Length)
            {
                lineOfSightSaturated = true;
                lineOfSightBufferSaturationCount++;
                return false;
            }

            float nearestTargetDistance = float.PositiveInfinity;
            float nearestBlockerDistance = float.PositiveInfinity;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                RaycastHit hit = lineOfSightBuffer[hitIndex];
                if (hit.collider == null ||
                    hit.distance < 0f ||
                    IsOwnedCollider(hit.collider, request.OwnerRoot))
                {
                    continue;
                }

                if (ReferenceEquals(
                        hit.collider.attachedRigidbody,
                        candidate.Body))
                {
                    if (hit.distance < nearestTargetDistance)
                    {
                        nearestTargetDistance = hit.distance;
                    }
                }
                else if (hit.distance < nearestBlockerDistance)
                {
                    nearestBlockerDistance = hit.distance;
                }
            }

            float endpointDistance =
                nearestTargetDistance < float.PositiveInfinity
                    ? nearestTargetDistance
                    : queryDistance;
            return nearestBlockerDistance +
                   OcclusionDistanceToleranceMeters >= endpointDistance;
        }

        private void EmitEffect(in ExplosionRequest request)
        {
            if (effectInstances == null || effectInstances.Length == 0)
            {
                return;
            }

            using (ExplosionProfiler.Effect.Auto())
            {
                int index = nextEffectIndex;
                nextEffectIndex =
                    (nextEffectIndex + 1) % effectInstances.Length;
                ExplosionEffectInstance instance = effectInstances[index];
                if (instance.HasPlayed)
                {
                    effectReuseCount++;
                }

                Vector3 presentationNormal =
                    request.HasSurfaceNormalHint
                        ? request.SurfaceNormalHintWorld
                        : Vector3.up;
                Quaternion rotation = Quaternion.FromToRotation(
                    Vector3.up,
                    presentationNormal);
                instance.Play(
                    request.OriginMeters,
                    rotation,
                    explosionAudioClip,
                    explosionAudioVolume);
                effectExpiryTimes[index] =
                    ResolvePresentationTimeSeconds() +
                    effectLifetimeSeconds;
                effectEmissionCount++;
            }
        }

        private void TickEffects(double presentationTimeSeconds)
        {
            if (!isInitialized ||
                effectInstances == null ||
                double.IsNaN(presentationTimeSeconds) ||
                double.IsInfinity(presentationTimeSeconds))
            {
                return;
            }

            for (int index = 0; index < effectInstances.Length; index++)
            {
                ExplosionEffectInstance instance = effectInstances[index];
                if (instance != null &&
                    instance.gameObject.activeSelf &&
                    presentationTimeSeconds >= effectExpiryTimes[index])
                {
                    instance.StopAndClear();
                }
            }
        }

        private double ResolvePresentationTimeSeconds()
        {
            return simulationClock != null && !simulationClock.IsDisposed
                ? simulationClock.UnscaledUiTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private Vector3 ResolveLineOfSightOrigin(
            in ExplosionRequest request)
        {
            return request.HasSurfaceNormalHint
                ? request.OriginMeters +
                  request.SurfaceNormalHintWorld *
                  Mathf.Min(
                      LineOfSightOriginOffsetMeters,
                      request.Parameters.RadiusMeters * 0.01f)
                : request.OriginMeters;
        }

        private static Vector3 ResolveFallbackIncomingDirection(
            in ExplosionRequest request)
        {
            return request.HasSurfaceNormalHint
                ? -request.SurfaceNormalHintWorld
                : Vector3.down;
        }

        private int FindReceiverCandidate(
            IImpactReceiver receiver,
            uint stableTargetId,
            int count)
        {
            for (int index = 0; index < count; index++)
            {
                ref ReceiverCandidate candidate =
                    ref receiverCandidates[index];
                if (ReferenceEquals(candidate.Receiver, receiver) ||
                    (stableTargetId != 0u &&
                     candidate.StableTargetId == stableTargetId))
                {
                    return index;
                }
            }

            return -1;
        }

        private int FindRigidbodyCandidate(Rigidbody body, int count)
        {
            for (int index = 0; index < count; index++)
            {
                if (ReferenceEquals(
                        rigidbodyCandidates[index].Body,
                        body))
                {
                    return index;
                }
            }

            return -1;
        }

        private void SortReceiverCandidates(int count)
        {
            for (int index = 1; index < count; index++)
            {
                ReceiverCandidate value = receiverCandidates[index];
                int insertionIndex = index - 1;
                while (insertionIndex >= 0 &&
                       Compare(
                           in value,
                           in receiverCandidates[insertionIndex]) < 0)
                {
                    receiverCandidates[insertionIndex + 1] =
                        receiverCandidates[insertionIndex];
                    insertionIndex--;
                }

                receiverCandidates[insertionIndex + 1] = value;
            }
        }

        private void SortRigidbodyCandidates(int count)
        {
            for (int index = 1; index < count; index++)
            {
                RigidbodyCandidate value = rigidbodyCandidates[index];
                int insertionIndex = index - 1;
                while (insertionIndex >= 0 &&
                       value.InstanceId <
                       rigidbodyCandidates[insertionIndex].InstanceId)
                {
                    rigidbodyCandidates[insertionIndex + 1] =
                        rigidbodyCandidates[insertionIndex];
                    insertionIndex--;
                }

                rigidbodyCandidates[insertionIndex + 1] = value;
            }
        }

        private static int Compare(
            in ReceiverCandidate left,
            in ReceiverCandidate right)
        {
            bool leftHasStableId = left.StableTargetId != 0u;
            bool rightHasStableId = right.StableTargetId != 0u;
            if (leftHasStableId != rightHasStableId)
            {
                return leftHasStableId ? -1 : 1;
            }

            if (leftHasStableId)
            {
                int stableComparison =
                    left.StableTargetId.CompareTo(right.StableTargetId);
                if (stableComparison != 0)
                {
                    return stableComparison;
                }
            }

            return left.FallbackInstanceId.CompareTo(
                right.FallbackInstanceId);
        }

        private static bool IsSameReceiver(
            IImpactReceiver expected,
            uint expectedStableTargetId,
            IImpactReceiver candidate)
        {
            if (candidate == null)
            {
                return false;
            }

            if (ReferenceEquals(expected, candidate))
            {
                return true;
            }

            return expectedStableTargetId != 0u &&
                   candidate is IImpactReceiverIdentity identity &&
                   identity.StableTargetId == expectedStableTargetId;
        }

        private static IImpactReceiver FindImpactReceiver(
            Collider collider)
        {
            if (collider == null)
            {
                return null;
            }

            Transform current = collider.transform;
            while (current != null)
            {
                IImpactReceiver receiver =
                    current.GetComponent<IImpactReceiver>();
                if (receiver != null &&
                    (!(receiver is Behaviour behaviour) ||
                     behaviour.isActiveAndEnabled))
                {
                    return receiver;
                }

                current = current.parent;
            }

            return null;
        }

        private static Vector3 ResolveRepresentativePoint(
            Collider collider,
            Vector3 origin)
        {
            Vector3 closestPoint = collider.ClosestPoint(origin);
            if (IsFinite(closestPoint) &&
                (closestPoint - origin).sqrMagnitude >
                MinimumDirectionSquared)
            {
                return closestPoint;
            }

            Vector3 boundsPoint = collider.bounds.ClosestPoint(origin);
            if (IsFinite(boundsPoint) &&
                (boundsPoint - origin).sqrMagnitude >
                MinimumDirectionSquared)
            {
                return boundsPoint;
            }

            Vector3 center = collider.bounds.center;
            return IsFinite(center) ? center : origin;
        }

        private static bool ContainsLayer(LayerMask mask, int layer)
        {
            return layer >= 0 &&
                   layer <= 31 &&
                   (mask.value & (1 << layer)) != 0;
        }

        private static bool IsOwnedCollider(
            Collider collider,
            Transform ownerRoot)
        {
            if (collider == null || ownerRoot == null)
            {
                return false;
            }

            Transform candidate = collider.transform;
            return candidate == ownerRoot || candidate.IsChildOf(ownerRoot);
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) &&
                   !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) &&
                   !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) &&
                   !float.IsInfinity(value.z);
        }

        private static bool IsFiniteInRange(
            float value,
            float minimum,
            float maximum)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   value >= minimum &&
                   value <= maximum;
        }

        private void Update()
        {
            if (isInitialized)
            {
                TickEffects(ResolvePresentationTimeSeconds());
            }
        }

        private void OnValidate()
        {
            overlapBufferCapacity = Mathf.Clamp(
                overlapBufferCapacity,
                MinimumQueryCapacity,
                MaximumQueryCapacity);
            lineOfSightBufferCapacity = Mathf.Clamp(
                lineOfSightBufferCapacity,
                MinimumQueryCapacity,
                MaximumQueryCapacity);
            receiverCapacity = Mathf.Clamp(
                receiverCapacity,
                1,
                MaximumLogicalCapacity);
            rigidbodyCapacity = Mathf.Clamp(
                rigidbodyCapacity,
                1,
                MaximumLogicalCapacity);
            effectPoolCapacity = Mathf.Clamp(effectPoolCapacity, 1, 32);
            effectLifetimeSeconds = Mathf.Clamp(
                effectLifetimeSeconds,
                MinimumEffectLifetimeSeconds,
                MaximumEffectLifetimeSeconds);
            explosionAudioVolume = Mathf.Clamp01(explosionAudioVolume);
        }

        private void OnDestroy()
        {
            ShutdownOwned();
            ExplosionOccurred = null;
            TargetImpacted = null;
        }

        private void DestroyEffectPool()
        {
            if (effectInstances == null)
            {
                return;
            }

            for (int index = 0; index < effectInstances.Length; index++)
            {
                ExplosionEffectInstance instance = effectInstances[index];
                if (instance == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(instance.gameObject);
                }
                else
                {
                    DestroyImmediate(instance.gameObject);
                }
            }

            effectInstances = null;
            effectExpiryTimes = null;
            initializedEffectPrefab = null;
        }

        private struct ReceiverCandidate
        {
            public ReceiverCandidate(
                IImpactReceiver receiver,
                Collider representativeCollider,
                uint stableTargetId,
                int fallbackInstanceId,
                Vector3 representativePoint,
                float distanceSquared)
            {
                Receiver = receiver;
                RepresentativeCollider = representativeCollider;
                StableTargetId = stableTargetId;
                FallbackInstanceId = fallbackInstanceId;
                RepresentativePoint = representativePoint;
                DistanceSquared = distanceSquared;
            }

            public IImpactReceiver Receiver;
            public Collider RepresentativeCollider;
            public uint StableTargetId;
            public int FallbackInstanceId;
            public Vector3 RepresentativePoint;
            public float DistanceSquared;

            public void SetRepresentative(
                Collider representativeCollider,
                Vector3 representativePoint,
                float distanceSquared)
            {
                RepresentativeCollider = representativeCollider;
                RepresentativePoint = representativePoint;
                DistanceSquared = distanceSquared;
            }
        }

        private struct RigidbodyCandidate
        {
            public RigidbodyCandidate(
                Rigidbody body,
                Collider representativeCollider,
                Vector3 representativePoint,
                float distanceSquared)
            {
                Body = body;
                RepresentativeCollider = representativeCollider;
                RepresentativePoint = representativePoint;
                DistanceSquared = distanceSquared;
                InstanceId = body != null ? body.GetInstanceID() : 0;
            }

            public Rigidbody Body;
            public Collider RepresentativeCollider;
            public Vector3 RepresentativePoint;
            public float DistanceSquared;
            public int InstanceId;

            public void SetRepresentative(
                Collider representativeCollider,
                Vector3 representativePoint,
                float distanceSquared)
            {
                RepresentativeCollider = representativeCollider;
                RepresentativePoint = representativePoint;
                DistanceSquared = distanceSquared;
            }
        }
    }
}
