namespace ImpactLab.Impacts
{
    public enum ImpactKind
    {
        Bullet = 0,
        Pellet = 1,
        Collision = 2,
        Explosion = 3,
        Debug = 4
    }

    /// <summary>
    /// Identifies which SI quantity is authoritative for an impact. The discriminant prevents
    /// mass, energy and impulse from being added together or interpreted twice.
    /// </summary>
    public enum ImpactMagnitudeMode
    {
        Invalid = 0,
        KineticEnergy = 1,
        ExplicitEnergy = 2,
        Impulse = 3
    }
}
