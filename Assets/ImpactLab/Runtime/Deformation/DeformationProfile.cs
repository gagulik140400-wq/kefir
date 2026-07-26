using System;
using ImpactLab.Impacts;
using UnityEngine;

namespace ImpactLab.Deformation
{
    public enum DeformationFalloffMode
    {
        Linear = 0,
        SmoothStep = 1,
        Gaussian = 2,
        Sharp = 3
    }

    public enum DeformationRecoveryMode
    {
        None = 0,
        Instant = 1,
        Linear = 2,
        Exponential = 3,
        PartialLinear = 4,
        PartialExponential = 5
    }

    public enum TangentQualityMode
    {
        // Numeric values are a serialized contract. Existing Stage 8 assets store 1 for the
        // normal production policy and 2 for Basalt's full reference policy.
        Off = 0,
        Debounced = 1,
        FullReference = 2,
        OnImpactEnd = 3
    }

    [Flags]
    public enum DeformationProfileValidationError
    {
        None = 0,
        InvalidHardnessJoules = 1 << 0,
        InvalidRadiusMultiplier = 1 << 1,
        InvalidDepthMultiplier = 1 << 2,
        InvalidMaximumCumulativeDisplacementMeters = 1 << 3,
        InvalidFalloffMode = 1 << 4,
        InvalidRimStrength = 1 << 5,
        InvalidNoiseAmplitude = 1 << 6,
        InvalidNoiseFrequencyCyclesPerMeter = 1 << 7,
        InvalidAnisotropyAxisLocal = 1 << 8,
        InvalidAnisotropyAmount = 1 << 9,
        InvalidNormalDirectionBlend = 1 << 10,
        InvalidRecoveryMode = 1 << 11,
        InvalidRecoverySpeedMetersPerSecond = 1 << 12,
        InvalidRecoveryFraction = 1 << 13,
        InvalidTangentQualityMode = 1 << 14,
        InvalidColliderPolicy = 1 << 15,
        MissingEffectProfile = 1 << 16,
        InvalidEffectProfile = 1 << 17,
        InvalidColliderSyncIntervalSeconds = 1 << 18
    }

    /// <summary>
    /// Immutable primitive snapshot consumed by runtime calculations. It prevents a malformed
    /// or externally mutated ScriptableObject from entering an impact hot path unchecked.
    /// </summary>
    public readonly struct DeformationProfileSnapshot
    {
        private readonly byte snapshotMarker;

        internal DeformationProfileSnapshot(
            float hardnessJoules,
            float radiusMultiplier,
            float depthMultiplier,
            float maximumCumulativeDisplacementMeters,
            DeformationFalloffMode falloffMode,
            float rimStrength,
            float noiseAmplitudeFraction,
            float noiseFrequencyCyclesPerMeter,
            Vector3 anisotropyAxisLocal,
            float anisotropyAmount,
            float normalDirectionBlend,
            DeformationRecoveryMode recoveryMode,
            float recoverySpeedMetersPerSecond,
            float recoveryFraction,
            TangentQualityMode tangentQualityMode,
            ColliderUpdatePolicy colliderPolicy,
            float colliderSyncIntervalSeconds,
            MaterialImpactEffectProfile effectProfile)
        {
            HardnessJoules = hardnessJoules;
            RadiusMultiplier = radiusMultiplier;
            DepthMultiplier = depthMultiplier;
            MaximumCumulativeDisplacementMeters = maximumCumulativeDisplacementMeters;
            FalloffMode = falloffMode;
            RimStrength = rimStrength;
            NoiseAmplitudeFraction = noiseAmplitudeFraction;
            NoiseFrequencyCyclesPerMeter = noiseFrequencyCyclesPerMeter;
            AnisotropyAxisLocal = anisotropyAxisLocal;
            AnisotropyAmount = anisotropyAmount;
            NormalDirectionBlend = normalDirectionBlend;
            RecoveryMode = recoveryMode;
            RecoverySpeedMetersPerSecond = recoverySpeedMetersPerSecond;
            RecoveryFraction = recoveryFraction;
            TangentQualityMode = tangentQualityMode;
            ColliderPolicy = colliderPolicy;
            ColliderSyncIntervalSeconds = colliderSyncIntervalSeconds;
            EffectProfile = effectProfile;
            StableEffectId = effectProfile.StableEffectId;
            snapshotMarker = 1;
        }

        public float HardnessJoules { get; }
        public float RadiusMultiplier { get; }
        public float DepthMultiplier { get; }
        public float MaximumCumulativeDisplacementMeters { get; }
        public DeformationFalloffMode FalloffMode { get; }
        public float RimStrength { get; }
        public float NoiseAmplitudeFraction { get; }
        public float NoiseFrequencyCyclesPerMeter { get; }
        public Vector3 AnisotropyAxisLocal { get; }
        public float AnisotropyAmount { get; }
        public float NormalDirectionBlend { get; }
        public DeformationRecoveryMode RecoveryMode { get; }
        public float RecoverySpeedMetersPerSecond { get; }
        public float RecoveryFraction { get; }
        public TangentQualityMode TangentQualityMode { get; }
        public ColliderUpdatePolicy ColliderPolicy { get; }
        public float ColliderSyncIntervalSeconds { get; }
        public MaterialImpactEffectProfile EffectProfile { get; }
        public int StableEffectId { get; }

        internal bool IsCreated => snapshotMarker == 1;
    }

    /// <summary>
    /// Surface response authoring data. It contains no weapon names and no mutable deformation
    /// state; each receiver will later cache a validated DeformationProfileSnapshot.
    /// </summary>
    [CreateAssetMenu(fileName = "DeformationProfile", menuName = "Impact Lab/Deformation Profile")]
    public sealed class DeformationProfile : ScriptableObject
    {
        private const float MaximumHardnessJoules = 1000000f;
        private const float MaximumMultiplier = 4f;
        private const float MaximumDisplacementMeters = 0.5f;
        private const float MaximumNoiseFrequency = 200f;
        private const float MaximumRecoverySpeed = 2f;
        private const float MinimumColliderSyncIntervalSeconds = 0.05f;
        private const float MaximumColliderSyncIntervalSeconds = 1f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Effective surface resistance energy H in Joules for the requested impact footprint.")]
        private float hardnessJoules = 100f;

        [SerializeField]
        [Range(0.1f, MaximumMultiplier)]
        [Tooltip("Dimensionless multiplier applied to the requested radius in meters.")]
        private float radiusMultiplier = 1f;

        [SerializeField]
        [Range(0.01f, MaximumMultiplier)]
        [Tooltip("Dimensionless multiplier used to convert requested radius and normalized energy into depth.")]
        private float depthMultiplier = 0.25f;

        [SerializeField]
        [Range(0.001f, MaximumDisplacementMeters)]
        [Tooltip("Hard surface limit for total displacement magnitude, in meters. Stateful enforcement belongs to the solver.")]
        private float maximumCumulativeDisplacementMeters = 0.05f;

        [SerializeField]
        [Tooltip("Spatial falloff family for the future vertex solver.")]
        private DeformationFalloffMode falloffMode = DeformationFalloffMode.SmoothStep;

        [SerializeField]
        [Range(0f, 2f)]
        [Tooltip("Dimensionless raised-rim contribution around the future deformation footprint.")]
        private float rimStrength = 0.1f;

        [SerializeField]
        [Range(0f, 0.5f)]
        [Tooltip("Maximum deterministic noise amplitude as a fraction of calculated depth.")]
        private float noiseAmplitudeFraction = 0.05f;

        [SerializeField]
        [Range(0f, MaximumNoiseFrequency)]
        [Tooltip("Deterministic spatial noise frequency in cycles per meter.")]
        private float noiseFrequencyCyclesPerMeter = 10f;

        [SerializeField]
        [Tooltip("Preferred deformation axis in receiver-local space; normalized when anisotropy is non-zero.")]
        private Vector3 anisotropyAxisLocal = Vector3.right;

        [SerializeField]
        [Range(0f, 0.95f)]
        [Tooltip("Dimensionless footprint elongation amount: 0 is isotropic, 0.95 is strongly directional.")]
        private float anisotropyAmount;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Direction blend: 0 follows incoming travel, 1 follows inward negative surface normal.")]
        private float normalDirectionBlend = 0.8f;

        [SerializeField]
        [Tooltip("Passive recovery policy. Explicit instant/smooth restore remains an external command.")]
        private DeformationRecoveryMode recoveryMode = DeformationRecoveryMode.None;

        [SerializeField]
        [Range(0f, MaximumRecoverySpeed)]
        [Tooltip("Passive vertex recovery speed in meters per second; unused for None and Instant.")]
        private float recoverySpeedMetersPerSecond;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Fraction of displacement passively recovered by Partial modes; 0.35 means 35 percent.")]
        private float recoveryFraction;

        [SerializeField]
        [Tooltip("Runtime tangent policy: Off, quiet-period Debounced, explicit OnImpactEnd, or measured FullReference rebuild.")]
        private TangentQualityMode tangentQualityMode = TangentQualityMode.Debounced;

        [SerializeField]
        [Tooltip("Collision update policy. StaticProxy is the production default and performs no runtime MeshCollider recook.")]
        private ColliderUpdatePolicy colliderPolicy = ColliderUpdatePolicy.StaticProxy;

        [SerializeField]
        [Range(MinimumColliderSyncIntervalSeconds, MaximumColliderSyncIntervalSeconds)]
        [Tooltip("Minimum unscaled seconds between ThrottledMeshCollider recooks. 0.10-0.20 seconds corresponds to 5-10 Hz.")]
        private float colliderSyncIntervalSeconds = 0.15f;

        [SerializeField]
        [Tooltip("Typed material-specific effect data; runtime must never infer effects from object/material names.")]
        private MaterialImpactEffectProfile effectProfile;

        public float HardnessJoules => hardnessJoules;
        public float RadiusMultiplier => radiusMultiplier;
        public float DepthMultiplier => depthMultiplier;
        public float MaximumCumulativeDisplacementMeters => maximumCumulativeDisplacementMeters;
        public DeformationFalloffMode FalloffMode => falloffMode;
        public float RimStrength => rimStrength;
        public float NoiseAmplitudeFraction => noiseAmplitudeFraction;
        public float NoiseFrequencyCyclesPerMeter => noiseFrequencyCyclesPerMeter;
        public Vector3 AnisotropyAxisLocal => anisotropyAxisLocal;
        public float AnisotropyAmount => anisotropyAmount;
        public float NormalDirectionBlend => normalDirectionBlend;
        public DeformationRecoveryMode RecoveryMode => recoveryMode;
        public float RecoverySpeedMetersPerSecond => recoverySpeedMetersPerSecond;
        public float RecoveryFraction => recoveryFraction;
        public TangentQualityMode TangentQualityMode => tangentQualityMode;
        public ColliderUpdatePolicy ColliderPolicy => colliderPolicy;
        public float ColliderSyncIntervalSeconds => colliderSyncIntervalSeconds;
        public MaterialImpactEffectProfile EffectProfile => effectProfile;

        public DeformationProfileValidationError Validate()
        {
            DeformationProfileValidationError errors = DeformationProfileValidationError.None;

            if (!IsInRange(hardnessJoules, 0.01f, MaximumHardnessJoules))
                errors |= DeformationProfileValidationError.InvalidHardnessJoules;
            if (!IsInRange(radiusMultiplier, 0.1f, MaximumMultiplier))
                errors |= DeformationProfileValidationError.InvalidRadiusMultiplier;
            if (!IsInRange(depthMultiplier, 0.01f, MaximumMultiplier))
                errors |= DeformationProfileValidationError.InvalidDepthMultiplier;
            if (!IsInRange(maximumCumulativeDisplacementMeters, 0.001f, MaximumDisplacementMeters))
                errors |= DeformationProfileValidationError.InvalidMaximumCumulativeDisplacementMeters;
            if (!IsValidFalloffMode(falloffMode))
                errors |= DeformationProfileValidationError.InvalidFalloffMode;
            if (!IsInRange(rimStrength, 0f, 2f))
                errors |= DeformationProfileValidationError.InvalidRimStrength;
            if (!IsInRange(noiseAmplitudeFraction, 0f, 0.5f))
                errors |= DeformationProfileValidationError.InvalidNoiseAmplitude;
            if (!IsInRange(noiseFrequencyCyclesPerMeter, 0f, MaximumNoiseFrequency) ||
                (noiseAmplitudeFraction > 0f && noiseFrequencyCyclesPerMeter <= 0f))
                errors |= DeformationProfileValidationError.InvalidNoiseFrequencyCyclesPerMeter;
            if (!ImpactUnitValidator.IsFiniteVector(anisotropyAxisLocal) ||
                (anisotropyAmount > 0f &&
                 !ImpactUnitValidator.TryNormalizeDirection(anisotropyAxisLocal, out _)))
                errors |= DeformationProfileValidationError.InvalidAnisotropyAxisLocal;
            if (!IsInRange(anisotropyAmount, 0f, 0.95f))
                errors |= DeformationProfileValidationError.InvalidAnisotropyAmount;
            if (!IsInRange(normalDirectionBlend, 0f, 1f))
                errors |= DeformationProfileValidationError.InvalidNormalDirectionBlend;
            if (!IsValidRecoveryMode(recoveryMode))
                errors |= DeformationProfileValidationError.InvalidRecoveryMode;

            bool recoveryNeedsSpeed = recoveryMode == DeformationRecoveryMode.Linear ||
                                      recoveryMode == DeformationRecoveryMode.Exponential ||
                                      recoveryMode == DeformationRecoveryMode.PartialLinear ||
                                      recoveryMode == DeformationRecoveryMode.PartialExponential;
            if (!IsInRange(recoverySpeedMetersPerSecond, 0f, MaximumRecoverySpeed) ||
                (recoveryNeedsSpeed && recoverySpeedMetersPerSecond <= 0f))
                errors |= DeformationProfileValidationError.InvalidRecoverySpeedMetersPerSecond;

            bool partialRecovery = recoveryMode == DeformationRecoveryMode.PartialLinear ||
                                   recoveryMode == DeformationRecoveryMode.PartialExponential;
            if (!IsInRange(recoveryFraction, 0f, 1f) ||
                (partialRecovery && (recoveryFraction <= 0f || recoveryFraction >= 1f)))
                errors |= DeformationProfileValidationError.InvalidRecoveryFraction;
            if (!IsValidTangentQualityMode(tangentQualityMode))
                errors |= DeformationProfileValidationError.InvalidTangentQualityMode;
            if (!IsValidColliderPolicy(colliderPolicy))
                errors |= DeformationProfileValidationError.InvalidColliderPolicy;
            if (!IsInRange(
                    colliderSyncIntervalSeconds,
                    MinimumColliderSyncIntervalSeconds,
                    MaximumColliderSyncIntervalSeconds))
                errors |= DeformationProfileValidationError.InvalidColliderSyncIntervalSeconds;
            if (effectProfile == null)
                errors |= DeformationProfileValidationError.MissingEffectProfile;
            else if (effectProfile.Validate() != MaterialImpactEffectValidationError.None)
                errors |= DeformationProfileValidationError.InvalidEffectProfile;

            return errors;
        }

        public bool TryBuildSnapshot(
            out DeformationProfileSnapshot snapshot,
            out DeformationProfileValidationError errors)
        {
            errors = Validate();
            if (errors != DeformationProfileValidationError.None)
            {
                snapshot = default;
                return false;
            }

            Vector3 normalizedAxis = Vector3.right;
            if (anisotropyAmount > 0f &&
                !ImpactUnitValidator.TryNormalizeDirection(anisotropyAxisLocal, out normalizedAxis))
            {
                snapshot = default;
                errors |= DeformationProfileValidationError.InvalidAnisotropyAxisLocal;
                return false;
            }
            snapshot = new DeformationProfileSnapshot(
                hardnessJoules,
                radiusMultiplier,
                depthMultiplier,
                maximumCumulativeDisplacementMeters,
                falloffMode,
                rimStrength,
                noiseAmplitudeFraction,
                noiseFrequencyCyclesPerMeter,
                normalizedAxis,
                anisotropyAmount,
                normalDirectionBlend,
                recoveryMode,
                recoverySpeedMetersPerSecond,
                recoveryFraction,
                tangentQualityMode,
                colliderPolicy,
                colliderSyncIntervalSeconds,
                effectProfile);
            return true;
        }

#if UNITY_EDITOR
        public void ConfigureForEditor(
            float configuredHardnessJoules,
            float configuredRadiusMultiplier,
            float configuredDepthMultiplier,
            float configuredMaximumCumulativeDisplacementMeters,
            DeformationFalloffMode configuredFalloffMode,
            float configuredRimStrength,
            float configuredNoiseAmplitudeFraction,
            float configuredNoiseFrequencyCyclesPerMeter,
            Vector3 configuredAnisotropyAxisLocal,
            float configuredAnisotropyAmount,
            float configuredNormalDirectionBlend,
            DeformationRecoveryMode configuredRecoveryMode,
            float configuredRecoverySpeedMetersPerSecond,
            float configuredRecoveryFraction,
            TangentQualityMode configuredTangentQualityMode,
            ColliderUpdatePolicy configuredColliderPolicy,
            MaterialImpactEffectProfile configuredEffectProfile,
            float configuredColliderSyncIntervalSeconds = 0.15f)
        {
            hardnessJoules = configuredHardnessJoules;
            radiusMultiplier = configuredRadiusMultiplier;
            depthMultiplier = configuredDepthMultiplier;
            maximumCumulativeDisplacementMeters = configuredMaximumCumulativeDisplacementMeters;
            falloffMode = configuredFalloffMode;
            rimStrength = configuredRimStrength;
            noiseAmplitudeFraction = configuredNoiseAmplitudeFraction;
            noiseFrequencyCyclesPerMeter = configuredNoiseFrequencyCyclesPerMeter;
            anisotropyAxisLocal = configuredAnisotropyAxisLocal;
            anisotropyAmount = configuredAnisotropyAmount;
            normalDirectionBlend = configuredNormalDirectionBlend;
            recoveryMode = configuredRecoveryMode;
            recoverySpeedMetersPerSecond = configuredRecoverySpeedMetersPerSecond;
            recoveryFraction = configuredRecoveryFraction;
            tangentQualityMode = configuredTangentQualityMode;
            colliderPolicy = configuredColliderPolicy;
            colliderSyncIntervalSeconds = configuredColliderSyncIntervalSeconds;
            effectProfile = configuredEffectProfile;

            DeformationProfileValidationError errors = Validate();
            if (errors != DeformationProfileValidationError.None)
            {
                throw new ArgumentException("Invalid deformation profile: " + errors);
            }
        }
#endif

        private void OnValidate()
        {
            hardnessJoules = Sanitize(hardnessJoules, 100f, 0.01f, MaximumHardnessJoules);
            radiusMultiplier = Sanitize(radiusMultiplier, 1f, 0.1f, MaximumMultiplier);
            depthMultiplier = Sanitize(depthMultiplier, 0.25f, 0.01f, MaximumMultiplier);
            maximumCumulativeDisplacementMeters = Sanitize(
                maximumCumulativeDisplacementMeters,
                0.05f,
                0.001f,
                MaximumDisplacementMeters);
            rimStrength = Sanitize(rimStrength, 0.1f, 0f, 2f);
            noiseAmplitudeFraction = Sanitize(noiseAmplitudeFraction, 0.05f, 0f, 0.5f);
            noiseFrequencyCyclesPerMeter = Sanitize(
                noiseFrequencyCyclesPerMeter,
                10f,
                noiseAmplitudeFraction > 0f ? 0.001f : 0f,
                MaximumNoiseFrequency);
            anisotropyAmount = Sanitize(anisotropyAmount, 0f, 0f, 0.95f);
            normalDirectionBlend = Sanitize(normalDirectionBlend, 0.8f, 0f, 1f);
            recoverySpeedMetersPerSecond = Sanitize(
                recoverySpeedMetersPerSecond,
                0f,
                0f,
                MaximumRecoverySpeed);
            recoveryFraction = Sanitize(recoveryFraction, 0f, 0f, 1f);
            colliderSyncIntervalSeconds = Sanitize(
                colliderSyncIntervalSeconds,
                0.15f,
                MinimumColliderSyncIntervalSeconds,
                MaximumColliderSyncIntervalSeconds);

            if (!ImpactUnitValidator.TryNormalizeDirection(
                    anisotropyAxisLocal,
                    out Vector3 normalizedAxis))
            {
                anisotropyAxisLocal = Vector3.right;
            }
            else
            {
                anisotropyAxisLocal = normalizedAxis;
            }
        }

        private static float Sanitize(float value, float fallback, float minimum, float maximum)
        {
            return ImpactUnitValidator.IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;
        }

        private static bool IsInRange(float value, float minimum, float maximum)
        {
            return ImpactUnitValidator.IsFinite(value) && value >= minimum && value <= maximum;
        }

        private static bool IsValidFalloffMode(DeformationFalloffMode value)
        {
            return value >= DeformationFalloffMode.Linear && value <= DeformationFalloffMode.Sharp;
        }

        private static bool IsValidRecoveryMode(DeformationRecoveryMode value)
        {
            return value >= DeformationRecoveryMode.None && value <= DeformationRecoveryMode.PartialExponential;
        }

        private static bool IsValidTangentQualityMode(TangentQualityMode value)
        {
            return value == TangentQualityMode.Off ||
                   value == TangentQualityMode.Debounced ||
                   value == TangentQualityMode.FullReference ||
                   value == TangentQualityMode.OnImpactEnd;
        }

        private static bool IsValidColliderPolicy(ColliderUpdatePolicy value)
        {
            return value == ColliderUpdatePolicy.StaticProxy ||
                   value == ColliderUpdatePolicy.ThrottledMeshCollider ||
                   value == ColliderUpdatePolicy.OnDeformationEnd ||
                   value == ColliderUpdatePolicy.ImmediateReference;
        }
    }
}
