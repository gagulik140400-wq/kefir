using UnityEngine;

namespace ImpactLab.Impacts
{
    /// <summary>
    /// Integer-hash random samples for replayable impact noise and future pellet spread.
    /// It never reads or changes UnityEngine.Random state.
    /// </summary>
    public static class DeterministicImpactRandom
    {
        private const float Unit24 = 1f / 16777216f;

        public static uint Hash(uint seed, uint stream)
        {
            unchecked
            {
                uint value = seed + 0x9E3779B9u + (stream * 0x85EBCA6Bu);
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return value;
            }
        }

        public static float Value01(uint seed, uint stream)
        {
            return (Hash(seed, stream) >> 8) * Unit24;
        }

        public static float SignedValue(uint seed, uint stream)
        {
            return (Value01(seed, stream) * 2f) - 1f;
        }

        /// <summary>
        /// Returns a deterministic uniform-area disk sample. A future shotgun uses pelletIndex
        /// as the stream; response noise uses a separate fixed stream family.
        /// </summary>
        public static Vector2 SampleUnitDisk(uint seed, uint sampleIndex)
        {
            uint firstStream = unchecked((sampleIndex * 2u) + 0xA511E9B3u);
            uint secondStream = unchecked(firstStream + 1u);
            float radius = Mathf.Sqrt(Value01(seed, firstStream));
            float angleRadians = Value01(seed, secondStream) * (Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(angleRadians), Mathf.Sin(angleRadians)) * radius;
        }

        public static bool TrySampleConeDirection(
            Vector3 forward,
            float halfAngleDegrees,
            uint seed,
            uint sampleIndex,
            out Vector3 direction)
        {
            if (!ImpactUnitValidator.TryNormalizeDirection(forward, out Vector3 axis) ||
                !ImpactUnitValidator.IsFinite(halfAngleDegrees) ||
                halfAngleDegrees < 0f ||
                halfAngleDegrees > 89f)
            {
                direction = default;
                return false;
            }

            Vector3 reference = Mathf.Abs(axis.y) < 0.999f ? Vector3.up : Vector3.right;
            Vector3 tangent = Vector3.Cross(reference, axis).normalized;
            Vector3 bitangent = Vector3.Cross(axis, tangent);
            Vector2 disk = SampleUnitDisk(seed, sampleIndex);
            float tangentScale = Mathf.Tan(halfAngleDegrees * Mathf.Deg2Rad);
            direction = (axis + ((tangent * disk.x) + (bitangent * disk.y)) * tangentScale).normalized;
            return ImpactUnitValidator.IsFiniteVector(direction);
        }
    }
}
