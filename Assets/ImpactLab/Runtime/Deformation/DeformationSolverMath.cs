using UnityEngine;

namespace ImpactLab.Deformation
{
    /// <summary>Pure reference math shared by the Stage 10 solver and deterministic tests.</summary>
    public static class DeformationSolverMath
    {
        public static float EvaluateFalloff(DeformationFalloffMode mode, float normalizedInfluence)
        {
            float t = Mathf.Clamp01(normalizedInfluence);
            switch (mode)
            {
                case DeformationFalloffMode.Linear:
                    return t;
                case DeformationFalloffMode.SmoothStep:
                    return t * t * (3f - (2f * t));
                case DeformationFalloffMode.Gaussian:
                {
                    // Normalized so both endpoints are exact: f(0)=0, f(1)=1.
                    const float edge = 0.0183156389f; // exp(-4)
                    float distanceFromCenter = 1f - t;
                    float value = Mathf.Exp(-4f * distanceFromCenter * distanceFromCenter);
                    return Mathf.Clamp01((value - edge) / (1f - edge));
                }
                case DeformationFalloffMode.Sharp:
                    return t * t * t * t;
                default:
                    return 0f;
            }
        }

        public static float EvaluateRimWeight(float normalizedInfluence)
        {
            float t = Mathf.Clamp01(normalizedInfluence);
            // Zero at the center and footprint edge; peak is in the outer third.
            float oneMinusT = 1f - t;
            return 6.75f * t * oneMinusT * oneMinusT;
        }

        public static float CalculateAnisotropicDistance(
            Vector3 localOffset,
            Vector3 anisotropyAxisLocal,
            float anisotropyAmount)
        {
            if (anisotropyAmount <= 0f)
            {
                return localOffset.magnitude;
            }

            Vector3 axis = anisotropyAxisLocal.normalized;
            float parallel = Vector3.Dot(localOffset, axis);
            Vector3 perpendicularVector = localOffset - (axis * parallel);
            float minorAxisScale = Mathf.Max(0.05f, 1f - Mathf.Clamp(anisotropyAmount, 0f, 0.95f));
            float scaledPerpendicularSquared =
                perpendicularVector.sqrMagnitude / (minorAxisScale * minorAxisScale);
            return Mathf.Sqrt((parallel * parallel) + scaledPerpendicularSquared);
        }
    }
}
