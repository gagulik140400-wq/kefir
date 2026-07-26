using Unity.Profiling;

namespace ImpactLab.Explosions
{
    internal static class ExplosionProfiler
    {
        internal static readonly ProfilerMarker WarmUp =
            new ProfilerMarker("ImpactLab.Explosions.WarmUp");
        internal static readonly ProfilerMarker Explode =
            new ProfilerMarker("ImpactLab.Explosions.Explode");
        internal static readonly ProfilerMarker OverlapQuery =
            new ProfilerMarker("ImpactLab.Explosions.OverlapSphereNonAlloc");
        internal static readonly ProfilerMarker LineOfSight =
            new ProfilerMarker("ImpactLab.Explosions.LineOfSight");
        internal static readonly ProfilerMarker Dispatch =
            new ProfilerMarker("ImpactLab.Explosions.Dispatch");
        internal static readonly ProfilerMarker RigidbodyImpulse =
            new ProfilerMarker("ImpactLab.Explosions.RigidbodyImpulse");
        internal static readonly ProfilerMarker Effect =
            new ProfilerMarker("ImpactLab.Explosions.Effect");
    }
}
