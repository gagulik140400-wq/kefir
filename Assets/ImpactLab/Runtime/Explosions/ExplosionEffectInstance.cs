using UnityEngine;

namespace ImpactLab.Explosions
{
    /// <summary>
    /// Cached presentation-only blast effect. Particle and audio arrays are discovered once
    /// during service warm-up, never during a detonation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExplosionEffectInstance : MonoBehaviour
    {
        private ParticleSystem[] particleSystems;
        private AudioSource[] audioSources;
        private bool isWarmed;

        public bool IsWarmed => isWarmed;

        public bool HasPlayed { get; private set; }

        internal void WarmUp()
        {
            if (!isWarmed)
            {
                particleSystems = GetComponentsInChildren<ParticleSystem>(true);
                audioSources = GetComponentsInChildren<AudioSource>(true);
                isWarmed = true;
            }

            StopAndClear();
        }

        internal void Play(
            Vector3 position,
            Quaternion rotation,
            AudioClip audioClip,
            float audioVolume)
        {
            if (!isWarmed)
            {
                WarmUp();
            }

            transform.SetPositionAndRotation(position, rotation);
            gameObject.SetActive(true);
            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particleSystem = particleSystems[index];
                if (particleSystem != null)
                {
                    particleSystem.Play(true);
                }
            }

            if (audioSources.Length > 0 && audioSources[0] != null)
            {
                AudioSource primaryAudioSource = audioSources[0];
                primaryAudioSource.Stop();
                primaryAudioSource.clip = audioClip;
                primaryAudioSource.volume = Mathf.Clamp01(audioVolume);
                if (audioClip != null)
                {
                    primaryAudioSource.Play();
                }
            }

            HasPlayed = true;
        }

        internal void StopAndClear()
        {
            if (particleSystems != null)
            {
                for (int index = 0; index < particleSystems.Length; index++)
                {
                    ParticleSystem particleSystem = particleSystems[index];
                    if (particleSystem != null)
                    {
                        particleSystem.Stop(
                            true,
                            ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }

            if (audioSources != null)
            {
                for (int index = 0; index < audioSources.Length; index++)
                {
                    AudioSource audioSource = audioSources[index];
                    if (audioSource != null)
                    {
                        audioSource.Stop();
                        audioSource.clip = null;
                    }
                }
            }

            gameObject.SetActive(false);
        }
    }
}
