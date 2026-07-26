using System;
using ImpactLab.Impacts;
using UnityEngine;

namespace ImpactLab.Projectiles
{
    [Serializable]
    public sealed class ProjectileDefinition
    {
        [SerializeField]
        [Tooltip("Logical projectile family used by weapons and replay samples.")]
        private ProjectileArchetype archetype = ProjectileArchetype.PistolBullet;

        [SerializeField]
        [Tooltip("First-party visual prefab. Its root must contain BallisticProjectile and may not contain a Collider or Rigidbody.")]
        private GameObject visualPrefab;

        [SerializeField]
        [Tooltip("Number of instances created during warm-up. Runtime shots never expand the pool.")]
        [Range(1, 512)]
        private int prewarmCapacity = 16;

        [SerializeField]
        [Tooltip("Physical swept-sphere radius in meters. This is independent of the visible mesh size.")]
        [Range(0.0001f, 1f)]
        private float physicalRadiusMeters = 0.0045f;

        [SerializeField]
        [Tooltip("Projectile mass in kilograms, used to calculate kinetic impact energy.")]
        [Range(0.0001f, 1000f)]
        private float massKilograms = 0.008f;

        [SerializeField]
        [Tooltip("Gravity multiplier applied to Physics.gravity. 1 is normal Earth-like scene gravity.")]
        [Range(0f, 10f)]
        private float gravityScale = 1f;

        [SerializeField]
        [Tooltip("Linear drag coefficient in inverse seconds. Integration is analytic for constant gravity and drag.")]
        [Range(0f, 10f)]
        private float linearDragPerSecond = 0.002f;

        [SerializeField]
        [Tooltip("Maximum physical flight time in seconds before this instance returns to the pool.")]
        [Range(0.01f, 60f)]
        private float maximumLifetimeSeconds = 3f;

        [SerializeField]
        [Tooltip("Maximum accumulated flight distance in meters before this instance returns to the pool.")]
        [Range(0.01f, 5000f)]
        private float maximumRangeMeters = 500f;

        [SerializeField]
        [Tooltip("Requested deformation response radius in meters passed through ImpactData.")]
        [Range(0.001f, 10f)]
        private float requestedImpactRadiusMeters = 0.08f;

        [SerializeField]
        [Tooltip("World layers eligible for swept collision. PlayerWeapon and ReplayGhost are always removed from this mask at runtime.")]
        private LayerMask collisionMask = ~0;

        [SerializeField]
        [Tooltip("Direct ballistic contact kind for bullet/pellet families. GrenadeShell bypasses this field and dispatches Explosion through ExplosionService.")]
        private ImpactKind impactKind = ImpactKind.Bullet;

        public ProjectileDefinition()
        {
        }

        public ProjectileDefinition(
            ProjectileArchetype archetype,
            GameObject visualPrefab,
            int prewarmCapacity,
            float physicalRadiusMeters,
            float massKilograms,
            float gravityScale,
            float linearDragPerSecond,
            float maximumLifetimeSeconds,
            float maximumRangeMeters,
            float requestedImpactRadiusMeters,
            int collisionMask,
            ImpactKind impactKind)
        {
            this.archetype = archetype;
            this.visualPrefab = visualPrefab;
            this.prewarmCapacity = prewarmCapacity;
            this.physicalRadiusMeters = physicalRadiusMeters;
            this.massKilograms = massKilograms;
            this.gravityScale = gravityScale;
            this.linearDragPerSecond = linearDragPerSecond;
            this.maximumLifetimeSeconds = maximumLifetimeSeconds;
            this.maximumRangeMeters = maximumRangeMeters;
            this.requestedImpactRadiusMeters = requestedImpactRadiusMeters;
            this.collisionMask = collisionMask;
            this.impactKind = impactKind;
        }

        public ProjectileArchetype Archetype => archetype;
        public GameObject VisualPrefab => visualPrefab;
        public int PrewarmCapacity => prewarmCapacity;
        public float PhysicalRadiusMeters => physicalRadiusMeters;
        public float MassKilograms => massKilograms;
        public float GravityScale => gravityScale;
        public float LinearDragPerSecond => linearDragPerSecond;
        public float MaximumLifetimeSeconds => maximumLifetimeSeconds;
        public float MaximumRangeMeters => maximumRangeMeters;
        public float RequestedImpactRadiusMeters => requestedImpactRadiusMeters;
        public int CollisionMask => collisionMask.value;
        public ImpactKind ImpactKind => impactKind;

        internal void ClampSerializedValues()
        {
            prewarmCapacity = Mathf.Clamp(prewarmCapacity, 1, 512);
            physicalRadiusMeters = ClampFinite(physicalRadiusMeters, 0.0001f, 1f, 0.0045f);
            massKilograms = ClampFinite(massKilograms, 0.0001f, 1000f, 0.008f);
            gravityScale = ClampFinite(gravityScale, 0f, 10f, 1f);
            linearDragPerSecond = ClampFinite(linearDragPerSecond, 0f, 10f, 0.002f);
            maximumLifetimeSeconds =
                ClampFinite(maximumLifetimeSeconds, 0.01f, 60f, 3f);
            maximumRangeMeters = ClampFinite(maximumRangeMeters, 0.01f, 5000f, 500f);
            requestedImpactRadiusMeters =
                ClampFinite(requestedImpactRadiusMeters, 0.001f, 10f, 0.08f);

            if (impactKind != ImpactKind.Bullet && impactKind != ImpactKind.Pellet)
            {
                impactKind = archetype == ProjectileArchetype.ShotgunPellet
                    ? ImpactKind.Pellet
                    : ImpactKind.Bullet;
            }
        }

        internal bool IsValid(out string error)
        {
            if (visualPrefab == null)
            {
                error = $"{archetype}: visual prefab is missing.";
                return false;
            }

            if (prewarmCapacity < 1 || prewarmCapacity > 512)
            {
                error = $"{archetype}: prewarm capacity is outside [1, 512].";
                return false;
            }

            if (!IsFiniteInRange(physicalRadiusMeters, 0.0001f, 1f) ||
                !IsFiniteInRange(massKilograms, 0.0001f, 1000f) ||
                !IsFiniteInRange(gravityScale, 0f, 10f) ||
                !IsFiniteInRange(linearDragPerSecond, 0f, 10f) ||
                !IsFiniteInRange(maximumLifetimeSeconds, 0.01f, 60f) ||
                !IsFiniteInRange(maximumRangeMeters, 0.01f, 5000f) ||
                !IsFiniteInRange(requestedImpactRadiusMeters, 0.001f, 10f))
            {
                error = $"{archetype}: one or more SI values are invalid.";
                return false;
            }

            if (impactKind != ImpactKind.Bullet && impactKind != ImpactKind.Pellet)
            {
                error =
                    $"{archetype}: stored direct-contact fallback must be Bullet or Pellet.";
                return false;
            }

            if (collisionMask.value == 0)
            {
                error = $"{archetype}: collision mask is empty.";
                return false;
            }

            error = null;
            return true;
        }

        private static bool IsFiniteInRange(float value, float minimum, float maximum)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   value >= minimum &&
                   value <= maximum;
        }

        private static float ClampFinite(
            float value,
            float minimum,
            float maximum,
            float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : Mathf.Clamp(value, minimum, maximum);
        }
    }
}
