using UnityEngine;

namespace ImpactLab.Projectiles
{
    /// <summary>
    /// Pooled visual shell. It owns no physics and no Update loop: ProjectilePool is the single
    /// fixed-tick authority and places this root at the physical swept-sphere center.
    /// </summary>
    [AddComponentMenu("Impact Lab/Projectiles/Ballistic Projectile Visual")]
    [DisallowMultipleComponent]
    public sealed class BallisticProjectile : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Optional render-only child rolled around local +Z for deterministic grenade spin. The physical root and tracer head never leave the swept-sphere center.")]
        private Transform spinRoot;

        private TrailRenderer[] trails;
        private ParticleSystem[] particleSystems;
        private Renderer[] renderers;
        private bool[] rendererEnabledStates;
        private bool[] trailEmissionStates;
        private Quaternion spinRootRestRotation = Quaternion.identity;
        private Quaternion visualRotation = Quaternion.identity;
        private float visualSpinDegrees;
        private bool isWarmed;
        private int stablePoolSlotId;
        private uint activationSequence;
        private bool presentationSuppressed;

        public int StablePoolSlotId => stablePoolSlotId;

        public uint ActivationSequence => activationSequence;

        public bool IsWarmed => isWarmed;

        public Transform SpinRoot => spinRoot;

        public float VisualSpinDegrees => visualSpinDegrees;

        public Quaternion VisualRotation => visualRotation;

        public bool IsPresentationSuppressed =>
            presentationSuppressed;

        public int TrailPositionCount
        {
            get
            {
                int count = 0;
                if (trails == null)
                {
                    return count;
                }

                for (int i = 0; i < trails.Length; i++)
                {
                    if (trails[i] != null)
                    {
                        count += trails[i].positionCount;
                    }
                }

                return count;
            }
        }

        public TrailRenderer PrimaryTrail =>
            trails != null && trails.Length > 0 ? trails[0] : null;

        internal bool Warm(int poolSlotId)
        {
            if (poolSlotId <= 0)
            {
                return false;
            }

            stablePoolSlotId = poolSlotId;
            trails = GetComponentsInChildren<TrailRenderer>(includeInactive: true);
            particleSystems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
            renderers = GetComponentsInChildren<Renderer>(
                includeInactive: true);
            rendererEnabledStates = new bool[renderers.Length];
            trailEmissionStates = new bool[trails.Length];
            if (spinRoot == null)
            {
                spinRoot = FindNamedDescendant(transform, "SpinRoot");
            }

            if (spinRoot == transform)
            {
                return false;
            }

            spinRootRestRotation =
                spinRoot != null ? spinRoot.localRotation : Quaternion.identity;

            for (int i = 0; i < trails.Length; i++)
            {
                TrailRenderer trail = trails[i];
                if (trail == null || trail.transform != transform || trail.autodestruct)
                {
                    return false;
                }

                trail.emitting = false;
                trail.Clear();
            }

            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem particles = particleSystems[i];
                if (particles != null &&
                    particles.main.stopAction != ParticleSystemStopAction.None)
                {
                    return false;
                }
            }

            ClearParticles();
            isWarmed = true;
            gameObject.SetActive(false);
            return true;
        }

        internal void SetPresentationSuppressed(bool suppressed)
        {
            if (presentationSuppressed == suppressed)
            {
                return;
            }

            presentationSuppressed = suppressed;
            if (suppressed)
            {
                for (int index = 0;
                     index < renderers.Length;
                     index++)
                {
                    Renderer renderer = renderers[index];
                    rendererEnabledStates[index] =
                        renderer != null && renderer.enabled;
                    if (renderer != null)
                    {
                        renderer.enabled = false;
                    }
                }

                for (int index = 0;
                     index < trails.Length;
                     index++)
                {
                    TrailRenderer trail = trails[index];
                    trailEmissionStates[index] =
                        trail != null && trail.emitting;
                    if (trail != null)
                    {
                        trail.emitting = false;
                    }
                }

                return;
            }

            for (int index = 0;
                 index < renderers.Length;
                 index++)
            {
                if (renderers[index] != null)
                {
                    renderers[index].enabled =
                        rendererEnabledStates[index];
                }
            }

            for (int index = 0;
                 index < trails.Length;
                 index++)
            {
                if (trails[index] != null)
                {
                    trails[index].emitting =
                        trailEmissionStates[index];
                }
            }
        }

        internal void PrepareForSpawn(
            uint nextActivationSequence,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond)
        {
            PrepareForSpawn(
                nextActivationSequence,
                positionMeters,
                velocityMetersPerSecond,
                0f);
        }

        internal void PrepareForSpawn(
            uint nextActivationSequence,
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            float spinDegrees)
        {
            activationSequence = nextActivationSequence;
            SetPhysicalState(
                positionMeters,
                velocityMetersPerSecond,
                spinDegrees);
            gameObject.SetActive(true);

            for (int i = 0; i < trails.Length; i++)
            {
                trails[i].emitting = false;
                trails[i].Clear();
                trails[i].emitting = true;
            }

            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem particles = particleSystems[i];
                if (particles == null)
                {
                    continue;
                }

                particles.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Clear(withChildren: false);
                particles.Play(withChildren: false);
            }
        }

        internal void SetPhysicalState(
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond)
        {
            SetPhysicalState(
                positionMeters,
                velocityMetersPerSecond,
                visualSpinDegrees);
        }

        internal void SetPhysicalState(
            Vector3 positionMeters,
            Vector3 velocityMetersPerSecond,
            float spinDegrees)
        {
            Quaternion rotation = transform.rotation;
            if (velocityMetersPerSecond.sqrMagnitude > 0.000000000001f)
            {
                Vector3 forward = velocityMetersPerSecond.normalized;
                Vector3 up =
                    Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.999f
                        ? Vector3.forward
                        : Vector3.up;
                rotation = Quaternion.LookRotation(forward, up);
            }

            transform.SetPositionAndRotation(positionMeters, rotation);
            visualSpinDegrees = Mathf.Repeat(spinDegrees, 360f);
            if (spinRoot != null)
            {
                spinRoot.localRotation =
                    spinRootRestRotation *
                    Quaternion.AngleAxis(visualSpinDegrees, Vector3.forward);
            }

            visualRotation =
                rotation *
                Quaternion.AngleAxis(visualSpinDegrees, Vector3.forward);
        }

        internal void ReturnToPool()
        {
            for (int i = 0; i < trails.Length; i++)
            {
                TrailRenderer trail = trails[i];
                if (trail == null)
                {
                    continue;
                }

                trail.emitting = false;
                trail.Clear();
            }

            ClearParticles();
            visualSpinDegrees = 0f;
            visualRotation = Quaternion.identity;
            if (spinRoot != null)
            {
                spinRoot.localRotation = spinRootRestRotation;
            }

            gameObject.SetActive(false);
        }

        private static Transform FindNamedDescendant(
            Transform root,
            string requiredName)
        {
            if (root == null)
            {
                return null;
            }

            for (int index = 0; index < root.childCount; index++)
            {
                Transform child = root.GetChild(index);
                if (child.name == requiredName)
                {
                    return child;
                }

                Transform nested = FindNamedDescendant(child, requiredName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }

        private void ClearParticles()
        {
            if (particleSystems == null)
            {
                return;
            }

            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem particles = particleSystems[i];
                if (particles == null)
                {
                    continue;
                }

                particles.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Clear(withChildren: false);
            }
        }
    }
}
