using Unity.Profiling;

namespace ImpactLab.Projectiles
{
    internal static class ProjectileProfiler
    {
        internal static readonly ProfilerMarker PoolWarmUp =
            new ProfilerMarker("ImpactLab.Projectiles.PoolWarmUp");
        internal static readonly ProfilerMarker PoolSpawn =
            new ProfilerMarker("ImpactLab.Projectiles.PoolSpawn");
        internal static readonly ProfilerMarker Tick =
            new ProfilerMarker("ImpactLab.Projectiles.Tick");
        internal static readonly ProfilerMarker Sweep =
            new ProfilerMarker("ImpactLab.Projectiles.Sweep");
        internal static readonly ProfilerMarker Impact =
            new ProfilerMarker("ImpactLab.Projectiles.Impact");
        internal static readonly ProfilerMarker Grenade =
            new ProfilerMarker("ImpactLab.Projectiles.Grenade");
        internal static readonly ProfilerMarker PoolReturn =
            new ProfilerMarker("ImpactLab.Projectiles.PoolReturn");
    }
}
