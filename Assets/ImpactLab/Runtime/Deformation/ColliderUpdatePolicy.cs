namespace ImpactLab.Deformation
{
    /// <summary>
    /// Controls how an optional runtime MeshCollider follows the visual deformation.
    /// Numeric values are serialized in DeformationProfile assets and must remain stable.
    /// </summary>
    public enum ColliderUpdatePolicy
    {
        /// <summary>
        /// The visual shell deforms while authored primitive/compound collision stays unchanged.
        /// This is the production default and performs no runtime MeshCollider recooks.
        /// </summary>
        StaticProxy = 0,

        /// <summary>
        /// Dirty collider state is coalesced and synchronized no more often than the configured
        /// unscaled-time interval.
        /// </summary>
        ThrottledMeshCollider = 1,

        /// <summary>
        /// Dirty collider state is synchronized once after an explicit deformation-end boundary.
        /// </summary>
        OnDeformationEnd = 2,

        /// <summary>
        /// Synchronizes once after every coalesced geometry commit. Debug/reference only.
        /// </summary>
        ImmediateReference = 3
    }
}
