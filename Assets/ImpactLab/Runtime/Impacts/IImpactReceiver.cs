namespace ImpactLab.Impacts
{
    /// <summary>
    /// Common receiver boundary for projectile, collision, explosion and diagnostic impacts.
    /// Implementations decide whether the event changes geometry, effects, telemetry or nothing.
    /// </summary>
    public interface IImpactReceiver
    {
        void ReceiveImpact(in ImpactData impact);
    }

    /// <summary>
    /// Optional stable identity exposed by receivers that participate in diagnostics/replay.
    /// Projectile and collision producers still depend only on IImpactReceiver for dispatch.
    /// </summary>
    public interface IImpactReceiverIdentity
    {
        uint StableTargetId { get; }
    }
}
