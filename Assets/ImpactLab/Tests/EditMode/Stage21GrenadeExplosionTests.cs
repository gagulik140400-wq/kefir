using ImpactLab.Explosions;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using NUnit.Framework;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage21GrenadeExplosionTests
    {
        private const float Tolerance = 0.000001f;

        [Test]
        public void DetailedAuthoringIsIdempotentAndFullyWired()
        {
            ImpactLab.Editor.ImpactLabStage21GrenadeSetup.RunForTests();
            ImpactLab.Editor.ImpactLabStage21GrenadeSetup.ValidateForTests();
        }

        [Test]
        public void ExplosionFalloffIsDeterministicMonotonicAndBounded()
        {
            Assert.That(
                ExplosionParameters.TryCreate(
                    radiusMeters: 4f,
                    peakEnergyJoules: 2400f,
                    falloffExponent: 2f,
                    deformationRadiusMeters: 0.24f,
                    propagationSpeedMetersPerSecond: 45f,
                    maximumRigidbodyImpulseNewtonSeconds: 18f,
                    out ExplosionParameters parameters),
                Is.True);
            Assert.That(parameters.IsValid, Is.True);
            Assert.That(parameters.EvaluateFalloff(-1f), Is.EqualTo(1f));
            Assert.That(parameters.EvaluateFalloff(0f), Is.EqualTo(1f));
            Assert.That(parameters.EvaluateFalloff(1f), Is.EqualTo(0.5625f).Within(Tolerance));
            Assert.That(parameters.EvaluateFalloff(2f), Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(parameters.EvaluateFalloff(3f), Is.EqualTo(0.0625f).Within(Tolerance));
            Assert.That(parameters.EvaluateFalloff(4f), Is.Zero);
            Assert.That(parameters.EvaluateFalloff(40f), Is.Zero);
            Assert.That(parameters.EvaluateFalloff(float.NaN), Is.Zero);

            float first = parameters.EvaluateFalloff(1.375f);
            float repeated = parameters.EvaluateFalloff(1.375f);
            Assert.That(repeated, Is.EqualTo(first));
            Assert.That(
                parameters.PeakEnergyJoules * first,
                Is.InRange(0f, parameters.PeakEnergyJoules));

            Assert.That(
                ExplosionParameters.TryCreate(
                    radiusMeters: 0f,
                    peakEnergyJoules: 2400f,
                    falloffExponent: 2f,
                    deformationRadiusMeters: 0.24f,
                    propagationSpeedMetersPerSecond: 45f,
                    maximumRigidbodyImpulseNewtonSeconds: 18f,
                    out _),
                Is.False);
            Assert.That(
                ExplosionParameters.TryCreate(
                    radiusMeters: 4f,
                    peakEnergyJoules: float.PositiveInfinity,
                    falloffExponent: 2f,
                    deformationRadiusMeters: 0.24f,
                    propagationSpeedMetersPerSecond: 45f,
                    maximumRigidbodyImpulseNewtonSeconds: 18f,
                    out _),
                Is.False);
        }

        [Test]
        public void GrenadeContractAcceptsBoundedContactOrFuseAndRejectsInvalidPolicies()
        {
            Assert.That(
                ExplosionParameters.TryCreate(
                    radiusMeters: 3.6f,
                    peakEnergyJoules: 1800f,
                    falloffExponent: 1.6f,
                    deformationRadiusMeters: 0.22f,
                    propagationSpeedMetersPerSecond: 42f,
                    maximumRigidbodyImpulseNewtonSeconds: 14f,
                    out ExplosionParameters explosion),
                Is.True);
            Assert.That(
                GrenadeFlightParameters.TryCreate(
                    GrenadeDetonationMode.ContactOrFuse,
                    fuseSeconds: 2.4f,
                    minimumContactSpeedMetersPerSecond: 2f,
                    maximumBounceCount: 2,
                    restitution: 0.42f,
                    friction: 0.2f,
                    spinDegreesPerSecond: 720f,
                    in explosion,
                    out GrenadeFlightParameters grenade),
                Is.True);
            Assert.That(grenade.IsValid, Is.True);
            Assert.That(
                grenade.DetonationMode,
                Is.EqualTo(GrenadeDetonationMode.ContactOrFuse));
            Assert.That(grenade.MaximumBounceCount, Is.EqualTo(2));
            Assert.That(grenade.Explosion.IsValid, Is.True);

            Assert.That(
                GrenadeFlightParameters.TryCreate(
                    GrenadeDetonationMode.ContactOrFuse,
                    fuseSeconds: 2.4f,
                    minimumContactSpeedMetersPerSecond: 2f,
                    maximumBounceCount: 3,
                    restitution: 0.42f,
                    friction: 0.2f,
                    spinDegreesPerSecond: 720f,
                    in explosion,
                    out _),
                Is.False);
            Assert.That(
                GrenadeFlightParameters.TryCreate(
                    (GrenadeDetonationMode)99,
                    fuseSeconds: 2.4f,
                    minimumContactSpeedMetersPerSecond: 2f,
                    maximumBounceCount: 1,
                    restitution: 0.42f,
                    friction: 0.2f,
                    spinDegreesPerSecond: 720f,
                    in explosion,
                    out _),
                Is.False);

            var visual = new GameObject("Stage21 Grenade Definition Visual");
            try
            {
                visual.AddComponent<BallisticProjectile>();
                var grenadeDefinition = new ProjectileDefinition(
                    ProjectileArchetype.GrenadeShell,
                    visual,
                    prewarmCapacity: 4,
                    physicalRadiusMeters: 0.055f,
                    massKilograms: 0.23f,
                    gravityScale: 1f,
                    linearDragPerSecond: 0.08f,
                    maximumLifetimeSeconds: 4f,
                    maximumRangeMeters: 120f,
                    requestedImpactRadiusMeters: 0.22f,
                    collisionMask: ~0,
                    ImpactKind.Bullet);
                Assert.That(
                    grenadeDefinition.IsValid(out string error),
                    Is.True,
                    error);

                var invalidDirectExplosionDefinition =
                    new ProjectileDefinition(
                        ProjectileArchetype.GrenadeShell,
                        visual,
                        prewarmCapacity: 4,
                        physicalRadiusMeters: 0.055f,
                        massKilograms: 0.23f,
                        gravityScale: 1f,
                        linearDragPerSecond: 0.08f,
                        maximumLifetimeSeconds: 4f,
                        maximumRangeMeters: 120f,
                        requestedImpactRadiusMeters: 0.22f,
                        collisionMask: ~0,
                        ImpactKind.Explosion);
                Assert.That(
                    invalidDirectExplosionDefinition.IsValid(out error),
                    Is.False);
                Assert.That(error, Does.Contain("Bullet or Pellet"));
            }
            finally
            {
                Object.DestroyImmediate(visual);
            }
        }

        [Test]
        public void FixedTickIntegratorProducesAnExactRepeatableGravityArc()
        {
            var initial = new ProjectileKinematicState(
                new Vector3(3f, 10f, -2f),
                new Vector3(18f, 9f, 4f));
            Vector3 gravity = new Vector3(0f, -9.81f, 0f);
            const double elapsedSeconds = 0.35d;

            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond: 0f,
                elapsedSeconds,
                out ProjectileKinematicState first);
            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond: 0f,
                elapsedSeconds,
                out ProjectileKinematicState repeated);

            float elapsed = (float)elapsedSeconds;
            Vector3 expectedPosition =
                initial.PositionMeters +
                initial.VelocityMetersPerSecond * elapsed +
                gravity * (0.5f * elapsed * elapsed);
            Vector3 expectedVelocity =
                initial.VelocityMetersPerSecond + gravity * elapsed;
            AssertVectorApproximately(expectedPosition, first.PositionMeters);
            AssertVectorApproximately(expectedVelocity, first.VelocityMetersPerSecond);
            AssertVectorApproximately(first.PositionMeters, repeated.PositionMeters);
            AssertVectorApproximately(first.VelocityMetersPerSecond, repeated.VelocityMetersPerSecond);
            Assert.That(
                first.PositionMeters.y,
                Is.LessThan(
                    initial.PositionMeters.y +
                    initial.VelocityMetersPerSecond.y * elapsed));
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance));
        }
    }
}
