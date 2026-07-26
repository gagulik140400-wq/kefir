using Unity.Profiling;

namespace ImpactLab.Deformation
{
    internal static class DeformationProfiler
    {
        internal static readonly ProfilerMarker Initialize =
            new ProfilerMarker("ImpactLab.Deformation.Initialize");
        internal static readonly ProfilerMarker QueueImpact =
            new ProfilerMarker("ImpactLab.Deformation.QueueImpact");
        internal static readonly ProfilerMarker SpatialQuery =
            new ProfilerMarker("ImpactLab.Deformation.SpatialQuery");
        internal static readonly ProfilerMarker SpatialGridCells =
            new ProfilerMarker("ImpactLab.Deformation.SpatialGridCells");
        internal static readonly ProfilerMarker DentSolve =
            new ProfilerMarker("ImpactLab.Deformation.DentSolve");
        internal static readonly ProfilerMarker TriangleSafety =
            new ProfilerMarker("ImpactLab.Deformation.TriangleSafety");
        internal static readonly ProfilerMarker ApplyBatch =
            new ProfilerMarker("ImpactLab.Deformation.ApplyBatch");
        internal static readonly ProfilerMarker RestoreCommand =
            new ProfilerMarker("ImpactLab.Deformation.RestoreCommand");
        internal static readonly ProfilerMarker RestoreAdvance =
            new ProfilerMarker("ImpactLab.Deformation.RestoreAdvance");
        internal static readonly ProfilerMarker RestoreFinalize =
            new ProfilerMarker("ImpactLab.Deformation.RestoreFinalize");
        internal static readonly ProfilerMarker DirtyNormalCollect =
            new ProfilerMarker("ImpactLab.Deformation.DirtyNormalCollect");
        internal static readonly ProfilerMarker DirtyNormalSolve =
            new ProfilerMarker("ImpactLab.Deformation.DirtyNormalSolve");
        internal static readonly ProfilerMarker UploadNormals =
            new ProfilerMarker("ImpactLab.Deformation.UploadNormals");
        internal static readonly ProfilerMarker UploadPositions =
            new ProfilerMarker("ImpactLab.Deformation.UploadPositions");
        internal static readonly ProfilerMarker ReferenceNormals =
            new ProfilerMarker("ImpactLab.Deformation.ReferenceNormals");
        internal static readonly ProfilerMarker TangentPolicy =
            new ProfilerMarker("ImpactLab.Deformation.TangentPolicy");
        internal static readonly ProfilerMarker ReferenceTangents =
            new ProfilerMarker("ImpactLab.Deformation.ReferenceTangents");
        internal static readonly ProfilerMarker ColliderSync =
            new ProfilerMarker("ImpactLab.Deformation.ColliderSync");
        internal static readonly ProfilerMarker Dispose =
            new ProfilerMarker("ImpactLab.Deformation.Dispose");
    }
}
