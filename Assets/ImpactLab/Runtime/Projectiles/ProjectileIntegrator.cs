using System;
using UnityEngine;

namespace ImpactLab.Projectiles
{
    /// <summary>
    /// Deterministic fixed-step solution of dv/dt = gravity - drag * velocity. The analytic
    /// constant-coefficient solution avoids frame-rate-dependent Euler drift and remains exact
    /// for the zero-drag gravity parabola.
    /// </summary>
    public static class ProjectileIntegrator
    {
        private const double DragEpsilon = 0.0000001d;

        public static void Integrate(
            in ProjectileKinematicState initial,
            Vector3 gravityMetersPerSecondSquared,
            float linearDragPerSecond,
            double deltaSeconds,
            out ProjectileKinematicState result)
        {
            if (!IsFinite(deltaSeconds) || deltaSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            }

            if (!IsFinite(linearDragPerSecond) || linearDragPerSecond < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(linearDragPerSecond));
            }

            if (!IsFinite(initial.PositionMeters) ||
                !IsFinite(initial.VelocityMetersPerSecond) ||
                !IsFinite(gravityMetersPerSecondSquared))
            {
                throw new ArgumentException("Projectile state and gravity must be finite.");
            }

            if (deltaSeconds == 0d)
            {
                result = initial;
                return;
            }

            double drag = linearDragPerSecond;
            if (drag <= DragEpsilon)
            {
                float dt = (float)deltaSeconds;
                float halfDtSquared = 0.5f * dt * dt;
                Vector3 position =
                    initial.PositionMeters +
                    (initial.VelocityMetersPerSecond * dt) +
                    (gravityMetersPerSecondSquared * halfDtSquared);
                Vector3 velocity =
                    initial.VelocityMetersPerSecond +
                    (gravityMetersPerSecondSquared * dt);
                result = new ProjectileKinematicState(position, velocity);
                return;
            }

            double decay = Math.Exp(-drag * deltaSeconds);
            double oneMinusDecayOverDrag = (1d - decay) / drag;
            Vector3 terminalVelocity = gravityMetersPerSecondSquared / (float)drag;
            Vector3 relativeVelocity = initial.VelocityMetersPerSecond - terminalVelocity;
            Vector3 nextVelocity =
                terminalVelocity + (relativeVelocity * (float)decay);
            Vector3 displacement =
                (terminalVelocity * (float)deltaSeconds) +
                (relativeVelocity * (float)oneMinusDecayOverDrag);
            result = new ProjectileKinematicState(
                initial.PositionMeters + displacement,
                nextVelocity);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }
    }
}
