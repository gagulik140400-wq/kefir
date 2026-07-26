using ImpactLab.Simulation;
using Unity.Profiling;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Impacts
{
    public enum CollisionImpactRejection
    {
        None = 0,
        InvalidConfiguration = 1,
        InvalidCollision = 2,
        MissingReceiver = 3,
        BelowImpulseThreshold = 4,
        BelowClosingSpeedThreshold = 5,
        MissingSimulationClock = 6,
        SimulationNotLive = 7,
        ReceiverCooldown = 8,
        ImpactValidationFailed = 9
    }

    /// <summary>Last measured collision values, kept separately from deformation material response.</summary>
    public readonly struct CollisionImpactTelemetry
    {
        internal CollisionImpactTelemetry(
            bool hasSample,
            bool wasDispatched,
            Vector3 worldPointMeters,
            Vector3 surfaceNormalWorld,
            Vector3 incomingDirectionWorld,
            Vector3 relativeVelocityMetersPerSecond,
            float impulseNewtonSeconds,
            float closingSpeedMetersPerSecond,
            float sourceMassKilograms,
            float sourceKineticEnergyJoules,
            double equivalentDeformationEnergyJoules,
            CollisionImpactRejection rejection)
        {
            HasSample = hasSample;
            WasDispatched = wasDispatched;
            WorldPointMeters = worldPointMeters;
            SurfaceNormalWorld = surfaceNormalWorld;
            IncomingDirectionWorld = incomingDirectionWorld;
            RelativeVelocityMetersPerSecond = relativeVelocityMetersPerSecond;
            ImpulseNewtonSeconds = impulseNewtonSeconds;
            ClosingSpeedMetersPerSecond = closingSpeedMetersPerSecond;
            SourceMassKilograms = sourceMassKilograms;
            SourceKineticEnergyJoules = sourceKineticEnergyJoules;
            EquivalentDeformationEnergyJoules = equivalentDeformationEnergyJoules;
            Rejection = rejection;
        }

        public bool HasSample { get; }
        public bool WasDispatched { get; }
        public Vector3 WorldPointMeters { get; }
        public Vector3 SurfaceNormalWorld { get; }
        public Vector3 IncomingDirectionWorld { get; }
        public Vector3 RelativeVelocityMetersPerSecond { get; }
        public float ImpulseNewtonSeconds { get; }
        public float ClosingSpeedMetersPerSecond { get; }
        public float SourceMassKilograms { get; }
        public float SourceKineticEnergyJoules { get; }
        public double EquivalentDeformationEnergyJoules { get; }
        public CollisionImpactRejection Rejection { get; }
    }

    internal readonly struct CollisionContactCandidate
    {
        public CollisionContactCandidate(Vector3 worldPointMeters, Vector3 targetOutwardNormalWorld)
        {
            WorldPointMeters = worldPointMeters;
            TargetOutwardNormalWorld = targetOutwardNormalWorld;
        }

        public Vector3 WorldPointMeters { get; }
        public Vector3 TargetOutwardNormalWorld { get; }
    }

    /// <summary>
    /// Source-side bridge from a PhysX collision manifold to the common ordered ImpactData path.
    /// It never edits the target collider or either Rigidbody.
    /// </summary>
    [AddComponentMenu("Impact Lab/Impacts/Collision Impact Emitter")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CollisionImpactEmitter : MonoBehaviour
    {
        private const int MinimumCooldownCapacity = 1;
        private const int MaximumCooldownCapacity = 32;
        private static readonly ProfilerMarker EmitCollisionImpactMarker =
            new ProfilerMarker("ImpactLab.Impacts.EmitCollisionImpact");

        [SerializeField]
        [Min(1f)]
        [Tooltip("Stable non-zero ID of this physical impact source for replay and deterministic seeds.")]
        private uint stableSourceId = 13001u;

        [SerializeField]
        [Range(0.01f, 10000f)]
        [Tooltip("Minimum total collision impulse in newton-seconds (N*s). Lower impulses are ignored.")]
        private float minimumImpulseNewtonSeconds = 25f;

        [SerializeField]
        [Range(0.01f, 100f)]
        [Tooltip("Minimum velocity into the target surface in meters per second (m/s). Slow support contacts are ignored.")]
        private float minimumClosingSpeedMetersPerSecond = 2f;

        [SerializeField]
        [Range(0.01f, 2f)]
        [Tooltip("Requested deformation radius in meters (m). The target profile remains the only material-response authority.")]
        private float requestedRadiusMeters = 0.36f;

        [SerializeField]
        [Range(0f, 5f)]
        [Tooltip("Simulation-time cooldown in seconds for this source to hit the same receiver again.")]
        private float perReceiverCooldownSeconds = 0.35f;

        [SerializeField]
        [Range(MinimumCooldownCapacity, MaximumCooldownCapacity)]
        [Tooltip("Fixed number of receiver cooldown records. Oldest records are replaced deterministically when full.")]
        private int cooldownTargetCapacity = 8;

        private Rigidbody sourceBody;
        private CooldownSlot[] cooldownSlots;
        private ISimulationClock cooldownClock;
        private CollisionImpactTelemetry lastTelemetry;
        private CollisionImpactTelemetry lastDispatchedTelemetry;
        private ImpactData lastImpact;
        private bool hasLastImpact;
        private long dispatchedImpactCount;
        private long thresholdRejectedCount;
        private long cooldownRejectedCount;
        private long invalidRejectedCount;
        private long cooldownEvictionCount;

        public uint StableSourceId => stableSourceId;
        public float MinimumImpulseNewtonSeconds => minimumImpulseNewtonSeconds;
        public float MinimumClosingSpeedMetersPerSecond => minimumClosingSpeedMetersPerSecond;
        public float RequestedRadiusMeters => requestedRadiusMeters;
        public float PerReceiverCooldownSeconds => perReceiverCooldownSeconds;
        public int CooldownTargetCapacity => cooldownTargetCapacity;
        public CollisionImpactTelemetry LastTelemetry => lastTelemetry;
        public CollisionImpactTelemetry LastDispatchedTelemetry => lastDispatchedTelemetry;
        public ImpactData LastImpact => lastImpact;
        public bool HasLastImpact => hasLastImpact;
        public long DispatchedImpactCount => dispatchedImpactCount;
        public long ThresholdRejectedCount => thresholdRejectedCount;
        public long CooldownRejectedCount => cooldownRejectedCount;
        public long InvalidRejectedCount => invalidRejectedCount;
        public long CooldownEvictionCount => cooldownEvictionCount;

        private void Awake()
        {
            sourceBody = GetComponent<Rigidbody>();
            EnsureCooldownStorage();
        }

        private void OnValidate()
        {
            minimumImpulseNewtonSeconds = SanitizeRange(
                minimumImpulseNewtonSeconds,
                25f,
                0.01f,
                10000f);
            minimumClosingSpeedMetersPerSecond = SanitizeRange(
                minimumClosingSpeedMetersPerSecond,
                2f,
                0.01f,
                100f);
            requestedRadiusMeters = SanitizeRange(requestedRadiusMeters, 0.36f, 0.01f, 2f);
            perReceiverCooldownSeconds = SanitizeRange(
                perReceiverCooldownSeconds,
                0.35f,
                0f,
                5f);
            cooldownTargetCapacity = Mathf.Clamp(
                cooldownTargetCapacity,
                MinimumCooldownCapacity,
                MaximumCooldownCapacity);
        }

        private void OnCollisionEnter(Collision collision)
        {
            using (EmitCollisionImpactMarker.Auto())
            {
                if (collision == null)
                {
                    Reject(CollisionImpactRejection.InvalidCollision, default);
                    return;
                }

                Collider targetCollider = collision.collider;
                DeformationCollisionReceiver relay = targetCollider != null
                    ? targetCollider.GetComponentInParent<DeformationCollisionReceiver>()
                    : null;
                if (relay == null)
                {
                    Reject(CollisionImpactRejection.MissingReceiver, default);
                    return;
                }

                if (sourceBody == null)
                {
                    sourceBody = GetComponent<Rigidbody>();
                }

                if (!TryEvaluateCollision(collision, targetCollider, out EvaluatedCollision evaluated))
                {
                    Reject(evaluated.Rejection, evaluated.Telemetry);
                    return;
                }

                ISimulationClock clock = GetPrimaryLiveClock(out CollisionImpactRejection clockFailure);
                if (clock == null)
                {
                    Reject(clockFailure, evaluated.Telemetry);
                    return;
                }

                TryDispatch(relay, in evaluated, clock, out _);
            }
        }

        internal bool TryEmitForTests(
            IImpactReceiver receiver,
            Vector3 collisionImpulse,
            Vector3 relativeVelocity,
            float sourceMassKilograms,
            CollisionContactCandidate[] contacts,
            int contactCount,
            ISimulationClock clock,
            out ImpactData impact,
            out CollisionImpactRejection rejection)
        {
            EnsureCooldownStorage();
            if (!TryEvaluateSample(
                    collisionImpulse,
                    relativeVelocity,
                    sourceMassKilograms,
                    contacts,
                    contactCount,
                    out EvaluatedCollision evaluated))
            {
                Reject(evaluated.Rejection, evaluated.Telemetry);
                impact = default;
                rejection = evaluated.Rejection;
                return false;
            }

            if (!IsReceiverAlive(receiver))
            {
                Reject(CollisionImpactRejection.MissingReceiver, evaluated.Telemetry);
                impact = default;
                rejection = CollisionImpactRejection.MissingReceiver;
                return false;
            }

            if (clock == null || clock.IsDisposed)
            {
                Reject(CollisionImpactRejection.MissingSimulationClock, evaluated.Telemetry);
                impact = default;
                rejection = CollisionImpactRejection.MissingSimulationClock;
                return false;
            }

            if (clock.Mode != SimulationMode.LiveRecording)
            {
                Reject(CollisionImpactRejection.SimulationNotLive, evaluated.Telemetry);
                impact = default;
                rejection = CollisionImpactRejection.SimulationNotLive;
                return false;
            }

            bool dispatched = TryDispatch(receiver, in evaluated, clock, out impact);
            rejection = dispatched ? CollisionImpactRejection.None : lastTelemetry.Rejection;
            return dispatched;
        }

        internal void ConfigureForTests(
            uint sourceId,
            float minimumImpulse,
            float minimumClosingSpeed,
            float radius,
            float cooldownSeconds,
            int cooldownCapacity)
        {
            stableSourceId = sourceId;
            minimumImpulseNewtonSeconds = minimumImpulse;
            minimumClosingSpeedMetersPerSecond = minimumClosingSpeed;
            requestedRadiusMeters = radius;
            perReceiverCooldownSeconds = cooldownSeconds;
            cooldownTargetCapacity = cooldownCapacity;
            OnValidate();
            cooldownSlots = null;
            cooldownClock = null;
            EnsureCooldownStorage();
        }

        internal void ClearCooldownForTests()
        {
            ClearCooldownSlots();
        }

        private bool TryEvaluateCollision(
            Collision collision,
            Collider targetCollider,
            out EvaluatedCollision evaluated)
        {
            evaluated = default;
            if (!HasValidConfiguration() || sourceBody == null ||
                !IsFinitePositive(sourceBody.mass) || collision.contactCount <= 0)
            {
                evaluated = EvaluatedCollision.Failure(CollisionImpactRejection.InvalidConfiguration);
                return false;
            }

            ContactAccumulator accumulator = default;
            Vector3 relativeVelocity = collision.relativeVelocity;
            for (int index = 0; index < collision.contactCount; index++)
            {
                ContactPoint contact = collision.GetContact(index);
                Vector3 targetNormal = contact.normal;
                if (targetCollider != null && contact.thisCollider == targetCollider)
                {
                    targetNormal = -targetNormal;
                }

                accumulator.Consider(
                    contact.point,
                    targetNormal,
                    relativeVelocity);
            }

            return TryCompleteEvaluation(
                collision.impulse,
                relativeVelocity,
                sourceBody.mass,
                in accumulator,
                out evaluated);
        }

        private bool TryEvaluateSample(
            Vector3 collisionImpulse,
            Vector3 relativeVelocity,
            float sourceMassKilograms,
            CollisionContactCandidate[] contacts,
            int contactCount,
            out EvaluatedCollision evaluated)
        {
            evaluated = default;
            if (!HasValidConfiguration() || contacts == null || contactCount <= 0 ||
                contactCount > contacts.Length || !IsFinitePositive(sourceMassKilograms))
            {
                evaluated = EvaluatedCollision.Failure(CollisionImpactRejection.InvalidConfiguration);
                return false;
            }

            ContactAccumulator accumulator = default;
            for (int index = 0; index < contactCount; index++)
            {
                CollisionContactCandidate contact = contacts[index];
                accumulator.Consider(
                    contact.WorldPointMeters,
                    contact.TargetOutwardNormalWorld,
                    relativeVelocity);
            }

            return TryCompleteEvaluation(
                collisionImpulse,
                relativeVelocity,
                sourceMassKilograms,
                in accumulator,
                out evaluated);
        }

        private bool TryCompleteEvaluation(
            Vector3 collisionImpulse,
            Vector3 rawRelativeVelocity,
            float sourceMassKilograms,
            in ContactAccumulator accumulator,
            out EvaluatedCollision evaluated)
        {
            if (!accumulator.HasContact || !IsFinite(collisionImpulse) ||
                !IsFinite(rawRelativeVelocity))
            {
                evaluated = EvaluatedCollision.Failure(CollisionImpactRejection.InvalidCollision);
                return false;
            }

            float impulse = collisionImpulse.magnitude;
            if (!IsFinitePositive(impulse))
            {
                evaluated = EvaluatedCollision.Failure(CollisionImpactRejection.InvalidCollision);
                return false;
            }

            Vector3 signedVelocity = accumulator.SignedRelativeVelocity;
            float speed = signedVelocity.magnitude;
            if (!IsFinitePositive(speed))
            {
                evaluated = EvaluatedCollision.Failure(CollisionImpactRejection.InvalidCollision);
                return false;
            }

            Vector3 incoming = signedVelocity / speed;
            float kineticEnergy = 0.5f * sourceMassKilograms * speed * speed;
            double equivalentEnergy = 0.5d * impulse * speed;
            CollisionImpactTelemetry telemetry = new CollisionImpactTelemetry(
                true,
                false,
                accumulator.WorldPointMeters,
                accumulator.SurfaceNormalWorld,
                incoming,
                signedVelocity,
                impulse,
                accumulator.ClosingSpeedMetersPerSecond,
                sourceMassKilograms,
                kineticEnergy,
                equivalentEnergy,
                CollisionImpactRejection.None);

            if (impulse < minimumImpulseNewtonSeconds)
            {
                evaluated = EvaluatedCollision.Failure(
                    CollisionImpactRejection.BelowImpulseThreshold,
                    telemetry);
                return false;
            }

            if (accumulator.ClosingSpeedMetersPerSecond < minimumClosingSpeedMetersPerSecond)
            {
                evaluated = EvaluatedCollision.Failure(
                    CollisionImpactRejection.BelowClosingSpeedThreshold,
                    telemetry);
                return false;
            }

            evaluated = new EvaluatedCollision(
                accumulator.WorldPointMeters,
                accumulator.SurfaceNormalWorld,
                incoming,
                signedVelocity,
                impulse,
                telemetry);
            return true;
        }

        private bool TryDispatch(
            IImpactReceiver receiver,
            in EvaluatedCollision evaluated,
            ISimulationClock clock,
            out ImpactData impact)
        {
            EnsureCooldownStorage();
            if (!IsReceiverAlive(receiver))
            {
                Reject(CollisionImpactRejection.MissingReceiver, evaluated.Telemetry);
                impact = default;
                return false;
            }

            if (!ReferenceEquals(cooldownClock, clock))
            {
                ClearCooldownSlots();
                cooldownClock = clock;
            }

            double simulationTime = clock.SimulationTimeSeconds;
            int slotIndex = FindCooldownSlot(receiver);
            if (slotIndex >= 0)
            {
                double elapsed = simulationTime - cooldownSlots[slotIndex].LastEmissionTimeSeconds;
                if (elapsed >= 0d && elapsed < perReceiverCooldownSeconds)
                {
                    Reject(CollisionImpactRejection.ReceiverCooldown, evaluated.Telemetry);
                    impact = default;
                    return false;
                }
            }

            SimulationTimestamp timestamp = clock.CreateEventTimestamp();
            if (!ImpactData.TryCreateImpulse(
                    ImpactKind.Collision,
                    evaluated.WorldPointMeters,
                    evaluated.SurfaceNormalWorld,
                    evaluated.IncomingDirectionWorld,
                    evaluated.RelativeVelocityMetersPerSecond,
                    evaluated.ImpulseNewtonSeconds,
                    requestedRadiusMeters,
                    in timestamp,
                    stableSourceId,
                    out impact,
                    out _))
            {
                Reject(CollisionImpactRejection.ImpactValidationFailed, evaluated.Telemetry);
                return false;
            }

            StoreCooldown(receiver, simulationTime, slotIndex);
            receiver.ReceiveImpact(in impact);
            lastImpact = impact;
            hasLastImpact = true;
            dispatchedImpactCount++;
            lastTelemetry = new CollisionImpactTelemetry(
                true,
                true,
                evaluated.Telemetry.WorldPointMeters,
                evaluated.Telemetry.SurfaceNormalWorld,
                evaluated.Telemetry.IncomingDirectionWorld,
                evaluated.Telemetry.RelativeVelocityMetersPerSecond,
                evaluated.Telemetry.ImpulseNewtonSeconds,
                evaluated.Telemetry.ClosingSpeedMetersPerSecond,
                evaluated.Telemetry.SourceMassKilograms,
                evaluated.Telemetry.SourceKineticEnergyJoules,
                impact.EffectiveEnergyJoules,
                CollisionImpactRejection.None);
            lastDispatchedTelemetry = lastTelemetry;
            return true;
        }

        private ISimulationClock GetPrimaryLiveClock(out CollisionImpactRejection rejection)
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            ISimulationClock clock = bootstrap != null && bootstrap.IsPrimaryInstance
                ? bootstrap.SimulationClock
                : null;
            if (clock == null || clock.IsDisposed)
            {
                rejection = CollisionImpactRejection.MissingSimulationClock;
                return null;
            }

            if (clock.Mode != SimulationMode.LiveRecording)
            {
                rejection = CollisionImpactRejection.SimulationNotLive;
                return null;
            }

            rejection = CollisionImpactRejection.None;
            return clock;
        }

        private void Reject(
            CollisionImpactRejection rejection,
            in CollisionImpactTelemetry measuredTelemetry)
        {
            lastTelemetry = new CollisionImpactTelemetry(
                measuredTelemetry.HasSample,
                false,
                measuredTelemetry.WorldPointMeters,
                measuredTelemetry.SurfaceNormalWorld,
                measuredTelemetry.IncomingDirectionWorld,
                measuredTelemetry.RelativeVelocityMetersPerSecond,
                measuredTelemetry.ImpulseNewtonSeconds,
                measuredTelemetry.ClosingSpeedMetersPerSecond,
                measuredTelemetry.SourceMassKilograms,
                measuredTelemetry.SourceKineticEnergyJoules,
                measuredTelemetry.EquivalentDeformationEnergyJoules,
                rejection);

            switch (rejection)
            {
                case CollisionImpactRejection.BelowImpulseThreshold:
                case CollisionImpactRejection.BelowClosingSpeedThreshold:
                    thresholdRejectedCount++;
                    break;
                case CollisionImpactRejection.ReceiverCooldown:
                    cooldownRejectedCount++;
                    break;
                default:
                    invalidRejectedCount++;
                    break;
            }
        }

        private bool HasValidConfiguration()
        {
            return stableSourceId != 0u &&
                   IsFinitePositive(minimumImpulseNewtonSeconds) &&
                   IsFinitePositive(minimumClosingSpeedMetersPerSecond) &&
                   IsFinitePositive(requestedRadiusMeters) &&
                   IsFiniteNonNegative(perReceiverCooldownSeconds) &&
                   cooldownTargetCapacity >= MinimumCooldownCapacity &&
                   cooldownTargetCapacity <= MaximumCooldownCapacity;
        }

        private void EnsureCooldownStorage()
        {
            int capacity = Mathf.Clamp(
                cooldownTargetCapacity,
                MinimumCooldownCapacity,
                MaximumCooldownCapacity);
            if (cooldownSlots == null || cooldownSlots.Length != capacity)
            {
                cooldownSlots = new CooldownSlot[capacity];
                cooldownClock = null;
            }
        }

        private int FindCooldownSlot(IImpactReceiver receiver)
        {
            for (int index = 0; index < cooldownSlots.Length; index++)
            {
                if (cooldownSlots[index].IsOccupied &&
                    ReferenceEquals(cooldownSlots[index].Receiver, receiver))
                {
                    return index;
                }
            }

            return -1;
        }

        private void StoreCooldown(
            IImpactReceiver receiver,
            double simulationTimeSeconds,
            int existingSlotIndex)
        {
            int selected = existingSlotIndex;
            if (selected < 0)
            {
                selected = 0;
                bool foundFree = false;
                double oldestTime = double.PositiveInfinity;
                for (int index = 0; index < cooldownSlots.Length; index++)
                {
                    if (!cooldownSlots[index].IsOccupied)
                    {
                        selected = index;
                        foundFree = true;
                        break;
                    }

                    if (cooldownSlots[index].LastEmissionTimeSeconds < oldestTime)
                    {
                        oldestTime = cooldownSlots[index].LastEmissionTimeSeconds;
                        selected = index;
                    }
                }

                if (!foundFree)
                {
                    cooldownEvictionCount++;
                }
            }

            cooldownSlots[selected] = new CooldownSlot
            {
                Receiver = receiver,
                LastEmissionTimeSeconds = simulationTimeSeconds,
                IsOccupied = true
            };
        }

        private void ClearCooldownSlots()
        {
            if (cooldownSlots == null)
            {
                return;
            }

            for (int index = 0; index < cooldownSlots.Length; index++)
            {
                cooldownSlots[index] = default;
            }
        }

        private static bool IsReceiverAlive(IImpactReceiver receiver)
        {
            if (receiver == null)
            {
                return false;
            }

            return !(receiver is Object unityObject) || unityObject != null;
        }

        private static float SanitizeRange(float value, float fallback, float minimum, float maximum)
        {
            return IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinitePositive(float value)
        {
            return IsFinite(value) && value > 0f;
        }

        private static bool IsFiniteNonNegative(float value)
        {
            return IsFinite(value) && value >= 0f;
        }

        private struct CooldownSlot
        {
            public IImpactReceiver Receiver;
            public double LastEmissionTimeSeconds;
            public bool IsOccupied;
        }

        private struct ContactAccumulator
        {
            public bool HasContact;
            public Vector3 WorldPointMeters;
            public Vector3 SurfaceNormalWorld;
            public Vector3 SignedRelativeVelocity;
            public float ClosingSpeedMetersPerSecond;

            public void Consider(
                Vector3 worldPointMeters,
                Vector3 outwardNormal,
                Vector3 rawRelativeVelocity)
            {
                if (!IsFinite(worldPointMeters) || !IsFinite(outwardNormal) ||
                    !IsFinite(rawRelativeVelocity))
                {
                    return;
                }

                float normalMagnitude = outwardNormal.magnitude;
                if (!IsFinitePositive(normalMagnitude))
                {
                    return;
                }

                Vector3 normalizedNormal = outwardNormal / normalMagnitude;
                Vector3 signedVelocity = Vector3.Dot(rawRelativeVelocity, normalizedNormal) < 0f
                    ? rawRelativeVelocity
                    : -rawRelativeVelocity;
                float closingSpeed = -Vector3.Dot(signedVelocity, normalizedNormal);
                if (!IsFiniteNonNegative(closingSpeed))
                {
                    return;
                }

                if (!HasContact || closingSpeed > ClosingSpeedMetersPerSecond ||
                    (Mathf.Approximately(closingSpeed, ClosingSpeedMetersPerSecond) &&
                     IsLexicographicallyEarlier(worldPointMeters, WorldPointMeters)))
                {
                    HasContact = true;
                    WorldPointMeters = worldPointMeters;
                    SurfaceNormalWorld = normalizedNormal;
                    SignedRelativeVelocity = signedVelocity;
                    ClosingSpeedMetersPerSecond = closingSpeed;
                }
            }

            private static bool IsLexicographicallyEarlier(Vector3 left, Vector3 right)
            {
                if (left.x != right.x)
                {
                    return left.x < right.x;
                }

                if (left.y != right.y)
                {
                    return left.y < right.y;
                }

                return left.z < right.z;
            }
        }

        private readonly struct EvaluatedCollision
        {
            public EvaluatedCollision(
                Vector3 worldPointMeters,
                Vector3 surfaceNormalWorld,
                Vector3 incomingDirectionWorld,
                Vector3 relativeVelocityMetersPerSecond,
                float impulseNewtonSeconds,
                CollisionImpactTelemetry telemetry)
            {
                WorldPointMeters = worldPointMeters;
                SurfaceNormalWorld = surfaceNormalWorld;
                IncomingDirectionWorld = incomingDirectionWorld;
                RelativeVelocityMetersPerSecond = relativeVelocityMetersPerSecond;
                ImpulseNewtonSeconds = impulseNewtonSeconds;
                Telemetry = telemetry;
                Rejection = CollisionImpactRejection.None;
            }

            private EvaluatedCollision(
                CollisionImpactRejection rejection,
                CollisionImpactTelemetry telemetry)
            {
                WorldPointMeters = default;
                SurfaceNormalWorld = default;
                IncomingDirectionWorld = default;
                RelativeVelocityMetersPerSecond = default;
                ImpulseNewtonSeconds = 0f;
                Telemetry = telemetry;
                Rejection = rejection;
            }

            public Vector3 WorldPointMeters { get; }
            public Vector3 SurfaceNormalWorld { get; }
            public Vector3 IncomingDirectionWorld { get; }
            public Vector3 RelativeVelocityMetersPerSecond { get; }
            public float ImpulseNewtonSeconds { get; }
            public CollisionImpactTelemetry Telemetry { get; }
            public CollisionImpactRejection Rejection { get; }

            public static EvaluatedCollision Failure(CollisionImpactRejection rejection)
            {
                return new EvaluatedCollision(rejection, default);
            }

            public static EvaluatedCollision Failure(
                CollisionImpactRejection rejection,
                CollisionImpactTelemetry telemetry)
            {
                return new EvaluatedCollision(rejection, telemetry);
            }
        }
    }
}
