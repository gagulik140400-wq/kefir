using System;
using UnityEngine;

namespace ImpactLab.Impacts
{
    [Flags]
    public enum MaterialImpactEffectValidationError
    {
        None = 0,
        InvalidStableEffectId = 1 << 0,
        InvalidDebugColor = 1 << 1
    }

    /// <summary>
    /// Data-only material feedback reference. Stage 8 does not spawn VFX/audio/decals; later
    /// services may consume these typed references without inspecting asset or material names.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ImpactEffectProfile",
        menuName = "Impact Lab/Material Impact Effect Profile")]
    public sealed class MaterialImpactEffectProfile : ScriptableObject
    {
        public const int MinimumPoolCapacity = 1;
        public const int MaximumPoolCapacity = 32;
        public const float MinimumEffectLifetimeSeconds = 0.05f;
        public const float MaximumEffectLifetimeSeconds = 8f;
        public const float MinimumEffectScale = 0.1f;
        public const float MaximumEffectScale = 4f;
        public const float MaximumAudioPitchJitter = 0.25f;

        [SerializeField]
        [Min(1)]
        [Tooltip("Stable numeric effect ID. Runtime dispatch must not use asset or material names.")]
        private int stableEffectId = 1;

        [SerializeField]
        [Tooltip("Material-specific color used by diagnostics and future impact visualizations.")]
        private Color debugColor = Color.white;

        [SerializeField]
        [Tooltip("Stable presentation material identity. It routes VFX/audio and never changes deformation math.")]
        private ImpactMaterialKind materialKind = ImpactMaterialKind.Unspecified;

        [SerializeField]
        [Tooltip("Pooled first-party impact VFX prefab. Canonical Stage 24 profiles require an assignment.")]
        private GameObject impactVfxPrefab;

        [SerializeField]
        [Tooltip("Optional decal material. Assignment is deferred to a VFX/material content stage.")]
        private Material decalMaterial;

        [SerializeField]
        [Tooltip("Licensed material impact clip. Canonical Stage 24 profiles require an assignment.")]
        private AudioClip impactAudioClip;

        [SerializeField]
        [Range(MinimumPoolCapacity, MaximumPoolCapacity)]
        [Tooltip("Number of VFX/audio instances created for this material during presenter warm-up.")]
        private int poolCapacity = 8;

        [SerializeField]
        [Range(MinimumEffectLifetimeSeconds, MaximumEffectLifetimeSeconds)]
        [Tooltip("Unscaled presentation lifetime before the pooled instance is fully cleared, in seconds.")]
        private float effectLifetimeSeconds = 1.1f;

        [SerializeField]
        [Range(MinimumEffectScale, MaximumEffectScale)]
        [Tooltip("Uniform multiplier applied to the authored impact effect root.")]
        private float effectScale = 1f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Volume applied to the pooled three-dimensional material impact AudioSource.")]
        private float audioVolume = 0.8f;

        [SerializeField]
        [Range(0f, MaximumAudioPitchJitter)]
        [Tooltip("Maximum deterministic pitch offset around 1.0, used to reduce repetition without UnityEngine.Random.")]
        private float audioPitchJitter = 0.035f;

        public int StableEffectId => stableEffectId;

        public Color DebugColor => debugColor;

        public ImpactMaterialKind MaterialKind => materialKind;

        public ImpactEffectPresentationSignature PresentationSignature =>
            new ImpactEffectPresentationSignature(stableEffectId, materialKind);

        public GameObject ImpactVfxPrefab => impactVfxPrefab;

        public Material DecalMaterial => decalMaterial;

        public AudioClip ImpactAudioClip => impactAudioClip;

        public int PoolCapacity => poolCapacity;

        public float EffectLifetimeSeconds => effectLifetimeSeconds;

        public float EffectScale => effectScale;

        public float AudioVolume => audioVolume;

        public float AudioPitchJitter => audioPitchJitter;

        public MaterialImpactEffectValidationError Validate()
        {
            MaterialImpactEffectValidationError errors = MaterialImpactEffectValidationError.None;
            if (stableEffectId <= 0)
            {
                errors |= MaterialImpactEffectValidationError.InvalidStableEffectId;
            }

            if (!IsFinite(debugColor.r) ||
                !IsFinite(debugColor.g) ||
                !IsFinite(debugColor.b) ||
                !IsFinite(debugColor.a))
            {
                errors |= MaterialImpactEffectValidationError.InvalidDebugColor;
            }

            return errors;
        }

        /// <summary>
        /// Stage 24 presentation validation is intentionally separate from Validate(). Older
        /// deformation fixtures create data-only profiles with null VFX/audio, and their physical
        /// response contract must remain valid and bit-exact.
        /// </summary>
        public MaterialImpactEffectPresentationValidationError ValidatePresentation()
        {
            MaterialImpactEffectPresentationValidationError errors =
                MaterialImpactEffectPresentationValidationError.None;
            if (materialKind < ImpactMaterialKind.Wood ||
                materialKind > ImpactMaterialKind.SoftTarget)
            {
                errors |= MaterialImpactEffectPresentationValidationError.InvalidMaterialKind;
            }

            if (impactVfxPrefab == null)
            {
                errors |=
                    MaterialImpactEffectPresentationValidationError.MissingImpactVfxPrefab;
            }

            if (impactAudioClip == null)
            {
                errors |=
                    MaterialImpactEffectPresentationValidationError.MissingImpactAudioClip;
            }

            if (poolCapacity < MinimumPoolCapacity || poolCapacity > MaximumPoolCapacity)
            {
                errors |=
                    MaterialImpactEffectPresentationValidationError.InvalidPoolCapacity;
            }

            if (!IsFiniteInRange(
                    effectLifetimeSeconds,
                    MinimumEffectLifetimeSeconds,
                    MaximumEffectLifetimeSeconds))
            {
                errors |= MaterialImpactEffectPresentationValidationError
                    .InvalidEffectLifetimeSeconds;
            }

            if (!IsFiniteInRange(
                    effectScale,
                    MinimumEffectScale,
                    MaximumEffectScale))
            {
                errors |=
                    MaterialImpactEffectPresentationValidationError.InvalidEffectScale;
            }

            if (!IsFiniteInRange(audioVolume, 0f, 1f))
            {
                errors |=
                    MaterialImpactEffectPresentationValidationError.InvalidAudioVolume;
            }

            if (!IsFiniteInRange(audioPitchJitter, 0f, MaximumAudioPitchJitter))
            {
                errors |= MaterialImpactEffectPresentationValidationError
                    .InvalidAudioPitchJitter;
            }

            return errors;
        }

#if UNITY_EDITOR
        public void ConfigureForEditor(
            int configuredStableEffectId,
            Color configuredDebugColor,
            GameObject configuredImpactVfxPrefab = null,
            Material configuredDecalMaterial = null,
            AudioClip configuredImpactAudioClip = null)
        {
            stableEffectId = configuredStableEffectId;
            debugColor = configuredDebugColor;
            impactVfxPrefab = configuredImpactVfxPrefab;
            decalMaterial = configuredDecalMaterial;
            impactAudioClip = configuredImpactAudioClip;

            MaterialImpactEffectValidationError errors = Validate();
            if (errors != MaterialImpactEffectValidationError.None)
            {
                throw new ArgumentException("Invalid material impact effect profile: " + errors);
            }
        }

        public void ConfigurePresentationForEditor(
            ImpactMaterialKind configuredMaterialKind,
            GameObject configuredImpactVfxPrefab,
            AudioClip configuredImpactAudioClip,
            int configuredPoolCapacity,
            float configuredEffectLifetimeSeconds,
            float configuredEffectScale,
            float configuredAudioVolume,
            float configuredAudioPitchJitter,
            Material configuredDecalMaterial = null)
        {
            materialKind = configuredMaterialKind;
            impactVfxPrefab = configuredImpactVfxPrefab;
            impactAudioClip = configuredImpactAudioClip;
            poolCapacity = configuredPoolCapacity;
            effectLifetimeSeconds = configuredEffectLifetimeSeconds;
            effectScale = configuredEffectScale;
            audioVolume = configuredAudioVolume;
            audioPitchJitter = configuredAudioPitchJitter;
            decalMaterial = configuredDecalMaterial;

            MaterialImpactEffectPresentationValidationError errors =
                ValidatePresentation();
            if (errors != MaterialImpactEffectPresentationValidationError.None)
            {
                throw new ArgumentException(
                    "Invalid material impact presentation profile: " + errors);
            }
        }
#endif

        private void OnValidate()
        {
            stableEffectId = Mathf.Max(1, stableEffectId);
            if (Validate() != MaterialImpactEffectValidationError.None)
            {
                debugColor = Color.white;
            }

            poolCapacity = Mathf.Clamp(
                poolCapacity,
                MinimumPoolCapacity,
                MaximumPoolCapacity);
            effectLifetimeSeconds = ClampFinite(
                effectLifetimeSeconds,
                MinimumEffectLifetimeSeconds,
                MaximumEffectLifetimeSeconds,
                1.1f);
            effectScale = ClampFinite(
                effectScale,
                MinimumEffectScale,
                MaximumEffectScale,
                1f);
            audioVolume = ClampFinite(audioVolume, 0f, 1f, 0.8f);
            audioPitchJitter = ClampFinite(
                audioPitchJitter,
                0f,
                MaximumAudioPitchJitter,
                0.035f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFiniteInRange(
            float value,
            float minimum,
            float maximum)
        {
            return IsFinite(value) && value >= minimum && value <= maximum;
        }

        private static float ClampFinite(
            float value,
            float minimum,
            float maximum,
            float fallback)
        {
            return IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;
        }
    }
}
