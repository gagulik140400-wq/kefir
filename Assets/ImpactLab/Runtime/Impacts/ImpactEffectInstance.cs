using UnityEngine;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// One cached impact presentation instance. Component discovery and validation happen once
    /// during warm-up; every play/return path only visits preallocated arrays.
    /// </summary>
    [AddComponentMenu("Impact Lab/Impacts/Impact Effect Instance")]
    [DisallowMultipleComponent]
    public sealed class ImpactEffectInstance : MonoBehaviour
    {
        private ParticleSystem[] particleSystems;
        private bool[] particleAutoRandomSeed;
        private uint[] particleRandomSeeds;
        private TrailRenderer[] trails;
        private AudioSource[] audioSources;
        private float[] audioRestVolumes;
        private float[] audioRestPitches;
        private Renderer[] renderers;
        private int[] rendererMaterialCounts;
        private Vector3 restLocalPosition;
        private Quaternion restLocalRotation;
        private Vector3 restLocalScale;
        private int stablePoolSlotId;
        private bool isWarmed;
        private bool isActive;
        private bool hasPlayed;

        public int StablePoolSlotId => stablePoolSlotId;

        public bool IsWarmed => isWarmed;

        public bool IsActive => isActive;

        public bool HasPlayed => hasPlayed;

        public int ParticleSystemCount =>
            particleSystems != null ? particleSystems.Length : 0;

        public int TrailRendererCount => trails != null ? trails.Length : 0;

        public int AudioSourceCount => audioSources != null ? audioSources.Length : 0;

        public int LiveParticleCount
        {
            get
            {
                int count = 0;
                if (particleSystems == null)
                {
                    return count;
                }

                for (int index = 0; index < particleSystems.Length; index++)
                {
                    ParticleSystem particles = particleSystems[index];
                    if (particles != null)
                    {
                        count += particles.particleCount;
                    }
                }

                return count;
            }
        }

        public int TrailPositionCount
        {
            get
            {
                int count = 0;
                if (trails == null)
                {
                    return count;
                }

                for (int index = 0; index < trails.Length; index++)
                {
                    TrailRenderer trail = trails[index];
                    if (trail != null)
                    {
                        count += trail.positionCount;
                    }
                }

                return count;
            }
        }

        public int PlayingAudioSourceCount
        {
            get
            {
                int count = 0;
                if (audioSources == null)
                {
                    return count;
                }

                for (int index = 0; index < audioSources.Length; index++)
                {
                    AudioSource source = audioSources[index];
                    if (source != null && source.isPlaying)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        internal bool WarmUp(int poolSlotId)
        {
            if (poolSlotId <= 0)
            {
                return false;
            }

            if (isWarmed)
            {
                return stablePoolSlotId == poolSlotId;
            }

            stablePoolSlotId = poolSlotId;
            restLocalPosition = transform.localPosition;
            restLocalRotation = transform.localRotation;
            restLocalScale = transform.localScale;
            particleSystems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
            trails = GetComponentsInChildren<TrailRenderer>(includeInactive: true);
            audioSources = GetComponentsInChildren<AudioSource>(includeInactive: true);
            renderers = GetComponentsInChildren<Renderer>(includeInactive: true);

            // Every canonical profile owns licensed audio and therefore requires one cached voice
            // on its prefab. Failing warm-up is safer than silently dropping mandatory feedback.
            if (audioSources.Length != 1 ||
                (particleSystems.Length == 0 &&
                 trails.Length == 0 &&
                 renderers.Length == 0))
            {
                return false;
            }

            particleAutoRandomSeed = new bool[particleSystems.Length];
            particleRandomSeeds = new uint[particleSystems.Length];
            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particles = particleSystems[index];
                if (particles == null ||
                    particles.main.stopAction != ParticleSystemStopAction.None)
                {
                    return false;
                }

                particleAutoRandomSeed[index] = particles.useAutoRandomSeed;
                particleRandomSeeds[index] = particles.randomSeed;
            }

            for (int index = 0; index < trails.Length; index++)
            {
                TrailRenderer trail = trails[index];
                if (trail == null || trail.autodestruct)
                {
                    return false;
                }
            }

            audioRestVolumes = new float[audioSources.Length];
            audioRestPitches = new float[audioSources.Length];
            for (int index = 0; index < audioSources.Length; index++)
            {
                AudioSource source = audioSources[index];
                if (source == null || source.playOnAwake || source.loop)
                {
                    return false;
                }

                audioRestVolumes[index] = source.volume;
                audioRestPitches[index] = source.pitch;
            }

            rendererMaterialCounts = new int[renderers.Length];
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer cachedRenderer = renderers[index];
                rendererMaterialCounts[index] = cachedRenderer != null
                    ? cachedRenderer.sharedMaterials.Length
                    : 0;
            }

            isWarmed = true;
            ReturnToPool();
            return true;
        }

        internal bool Play(
            in ImpactEffectEvent sourceEvent,
            MaterialImpactEffectProfile profile,
            bool includeAudio,
            out bool visualPlayed,
            out bool audioPlayed)
        {
            visualPlayed = false;
            audioPlayed = false;
            if (!isWarmed || !sourceEvent.IsValid || profile == null)
            {
                return false;
            }

            ReturnToPool();
            Vector3 outwardDirection = -sourceEvent.DisplacementDirectionWorld;
            Quaternion rotation = Quaternion.identity;
            if (IsFinite(outwardDirection) &&
                outwardDirection.sqrMagnitude > 0.000000000001f)
            {
                rotation = Quaternion.FromToRotation(
                    Vector3.forward,
                    outwardDirection.normalized);
            }

            transform.SetPositionAndRotation(sourceEvent.WorldPointMeters, rotation);
            transform.localScale = restLocalScale * profile.EffectScale;
            gameObject.SetActive(true);
            isActive = true;

            uint baseSeed = sourceEvent.Timestamp.DeterministicSeed;
            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particles = particleSystems[index];
                particles.Stop(
                    withChildren: false,
                    ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Clear(withChildren: false);
                uint stream = unchecked(
                    ((uint)profile.StableEffectId * 397u) +
                    (uint)index +
                    1u);
                uint seed = DeterministicImpactRandom.Hash(baseSeed, stream);
                particles.useAutoRandomSeed = false;
                particles.randomSeed = seed != 0u ? seed : 1u;
                particles.Play(withChildren: false);
            }

            for (int index = 0; index < trails.Length; index++)
            {
                TrailRenderer trail = trails[index];
                trail.emitting = false;
                trail.Clear();
                trail.emitting = true;
            }

            visualPlayed =
                particleSystems.Length > 0 ||
                trails.Length > 0 ||
                renderers.Length > 0;

            if (includeAudio && profile.ImpactAudioClip != null)
            {
                AudioSource source = audioSources[0];
                source.Stop();
                source.clip = profile.ImpactAudioClip;
                source.loop = false;
                source.volume = profile.AudioVolume;
                float pitchOffset =
                    DeterministicImpactRandom.SignedValue(
                        baseSeed,
                        unchecked((uint)profile.StableEffectId + 0xD1B54A35u)) *
                    profile.AudioPitchJitter;
                source.pitch = Mathf.Clamp(1f + pitchOffset, 0.1f, 3f);
                source.Play();
                audioPlayed = true;
            }

            hasPlayed = true;
            return visualPlayed;
        }

        internal void ReturnToPool()
        {
            if (!isWarmed)
            {
                gameObject.SetActive(false);
                return;
            }

            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particles = particleSystems[index];
                particles.Stop(
                    withChildren: false,
                    ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Clear(withChildren: false);
                particles.useAutoRandomSeed = particleAutoRandomSeed[index];
                particles.randomSeed = particleRandomSeeds[index];
            }

            for (int index = 0; index < trails.Length; index++)
            {
                TrailRenderer trail = trails[index];
                trail.emitting = false;
                trail.Clear();
            }

            for (int index = 0; index < audioSources.Length; index++)
            {
                AudioSource source = audioSources[index];
                source.Stop();
                if (source.clip != null)
                {
                    source.time = 0f;
                }

                source.clip = null;
                source.loop = false;
                source.playOnAwake = false;
                source.volume = audioRestVolumes[index];
                source.pitch = audioRestPitches[index];
            }

            transform.localPosition = restLocalPosition;
            transform.localRotation = restLocalRotation;
            transform.localScale = restLocalScale;
            isActive = false;
            gameObject.SetActive(false);

            // Particle renderers can write their own property block while stopping or disabling.
            // Clear authored overrides only after deactivation so no tint/decal/outline value from
            // the previous event survives into a reused slot.
            for (int rendererIndex = 0;
                 rendererIndex < renderers.Length;
                 rendererIndex++)
            {
                Renderer cachedRenderer = renderers[rendererIndex];
                if (cachedRenderer == null)
                {
                    continue;
                }

                int materialCount = rendererMaterialCounts[rendererIndex];
                for (int materialIndex = 0;
                     materialIndex < materialCount;
                     materialIndex++)
                {
                    cachedRenderer.SetPropertyBlock(null, materialIndex);
                }

                cachedRenderer.SetPropertyBlock(null);
            }
        }

        public bool HasResidualTransientState()
        {
            if (!isWarmed)
            {
                return false;
            }

            if (isActive || LiveParticleCount != 0 || TrailPositionCount != 0 ||
                PlayingAudioSourceCount != 0)
            {
                return true;
            }

            for (int index = 0; index < audioSources.Length; index++)
            {
                if (audioSources[index] != null && audioSources[index].clip != null)
                {
                    return true;
                }
            }

            for (int index = 0; index < renderers.Length; index++)
            {
                if (renderers[index] != null && renderers[index].HasPropertyBlock())
                {
                    return true;
                }
            }

            return false;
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
    }
}
