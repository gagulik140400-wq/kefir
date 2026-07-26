namespace ImpactLab.Deformation
{
    /// <summary>
    /// Allocation-free target snapshot. LastTickIndex/HitCount/effect counts describe the most
    /// recently processed tick; the remaining counters are lifetime totals for this runtime mesh.
    /// </summary>
    public readonly struct DeformationBatchDiagnostics
    {
        internal DeformationBatchDiagnostics(
            long lastTickIndex,
            int hitCount,
            long meshBatchCount,
            long positionUploadCount,
            long normalSolveCount,
            long normalUploadCount,
            long colliderRecookCount,
            int rawEffectCount,
            int emittedEffectCount)
        {
            LastTickIndex = lastTickIndex;
            HitCount = hitCount;
            MeshBatchCount = meshBatchCount;
            PositionUploadCount = positionUploadCount;
            NormalSolveCount = normalSolveCount;
            NormalUploadCount = normalUploadCount;
            ColliderRecookCount = colliderRecookCount;
            RawEffectCount = rawEffectCount;
            EmittedEffectCount = emittedEffectCount;
        }

        public long LastTickIndex { get; }
        public int HitCount { get; }
        public int HitsPerTarget => HitCount;
        public long MeshBatchCount { get; }
        public long PositionUploadCount { get; }
        public long NormalSolveCount { get; }
        public long NormalUploadCount { get; }
        public long ColliderRecookCount { get; }
        public int RawEffectCount { get; }
        public int EmittedEffectCount { get; }
    }
}
