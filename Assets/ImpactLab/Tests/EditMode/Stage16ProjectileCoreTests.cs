using ImpactLab.Projectiles;
using ImpactLab.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage16ProjectileCoreTests
    {
        private static readonly string[] ProjectileVisualPaths =
        {
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab"
        };

        [Test]
        public void IdenticalInitialStateAndFixedTicksProduceBitStableTrajectory()
        {
            var first = new ProjectileKinematicState(
                new Vector3(-3.25f, 1.75f, 8.5f),
                new Vector3(215.5f, 42.25f, -17.75f));
            ProjectileKinematicState second = first;
            var gravity = new Vector3(0f, -9.81f, 0f);

            const float dragPerSecond = 0.0375f;
            const double fixedTickSeconds = 1d / 60d;
            const int tickCount = 240;
            for (int tick = 0; tick < tickCount; tick++)
            {
                ProjectileIntegrator.Integrate(
                    in first,
                    gravity,
                    dragPerSecond,
                    fixedTickSeconds,
                    out ProjectileKinematicState firstNext);
                ProjectileIntegrator.Integrate(
                    in second,
                    gravity,
                    dragPerSecond,
                    fixedTickSeconds,
                    out ProjectileKinematicState secondNext);

                Assert.That(
                    secondNext.PositionMeters.Equals(firstNext.PositionMeters),
                    Is.True,
                    "Position diverged at deterministic tick " + tick + ".");
                Assert.That(
                    secondNext.VelocityMetersPerSecond.Equals(
                        firstNext.VelocityMetersPerSecond),
                    Is.True,
                    "Velocity diverged at deterministic tick " + tick + ".");

                first = firstNext;
                second = secondNext;
            }

            Assert.That(first.PositionMeters.Equals(new Vector3(-3.25f, 1.75f, 8.5f)), Is.False);
            Assert.That(first.VelocityMetersPerSecond.Equals(
                new Vector3(215.5f, 42.25f, -17.75f)), Is.False);
        }

        [Test]
        public void ZeroDragGravityProducesExpectedBallisticArc()
        {
            var initial = new ProjectileKinematicState(
                Vector3.zero,
                new Vector3(10f, 10f, 0f));
            var gravity = new Vector3(0f, -10f, 0f);

            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond: 0f,
                deltaSeconds: 1d,
                out ProjectileKinematicState apex);
            ProjectileIntegrator.Integrate(
                in initial,
                gravity,
                linearDragPerSecond: 0f,
                deltaSeconds: 2d,
                out ProjectileKinematicState end);

            AssertVectorApproximately(new Vector3(10f, 5f, 0f), apex.PositionMeters, 0.000001f);
            AssertVectorApproximately(new Vector3(10f, 0f, 0f), apex.VelocityMetersPerSecond, 0.000001f);
            AssertVectorApproximately(new Vector3(20f, 0f, 0f), end.PositionMeters, 0.000001f);
            AssertVectorApproximately(new Vector3(10f, -10f, 0f), end.VelocityMetersPerSecond, 0.000001f);
            Assert.That(apex.PositionMeters.y, Is.GreaterThan(initial.PositionMeters.y));
            Assert.That(apex.PositionMeters.y, Is.GreaterThan(end.PositionMeters.y));
        }

        [Test]
        public void FourProjectileVisualPrefabsArePoolSafePhysicalRootVisuals()
        {
            for (int index = 0; index < ProjectileVisualPaths.Length; index++)
            {
                string path = ProjectileVisualPaths[index];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, path);
                Assert.That(
                    prefab.GetComponent<BallisticProjectile>(),
                    Is.Not.Null,
                    path + " must expose BallisticProjectile at its physical root.");
                Assert.That(
                    prefab.GetComponent<TrailRenderer>(),
                    Is.Not.Null,
                    path + " must keep the tracer head on the physical root.");
                Assert.That(
                    prefab.GetComponent<TrailRenderer>().autodestruct,
                    Is.False,
                    path + " cannot autodestruct a pooled trail.");
                Assert.That(
                    prefab.GetComponentsInChildren<MeshRenderer>(includeInactive: true),
                    Is.Not.Empty,
                    path + " has no visible first-party mesh.");
                Assert.That(
                    prefab.GetComponentsInChildren<Collider>(includeInactive: true),
                    Is.Empty,
                    path + " visual must not own physical collision.");
                Assert.That(
                    prefab.GetComponentsInChildren<Rigidbody>(includeInactive: true),
                    Is.Empty,
                    path + " visual must not own a Rigidbody.");
            }
        }

        [Test]
        public void BootstrapHasFourConfiguredFamiliesAndExactWarmBudget()
        {
            ImpactLabStage16ProjectileSetup.ValidateForTests();
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual,
            float tolerance)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(tolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(tolerance));
        }
    }
}
