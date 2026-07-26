using System;

namespace ImpactLab.Simulation
{
    /// <summary>
    /// Ordered event stamp produced by SimulationClock. SequenceId is global for one clock
    /// lifetime, so two events at the same simulation time remain strictly ordered.
    /// </summary>
    public readonly struct SimulationTimestamp :
        IComparable<SimulationTimestamp>,
        IEquatable<SimulationTimestamp>
    {
        internal SimulationTimestamp(
            double timeSeconds,
            long tickIndex,
            ulong sequenceId,
            uint deterministicSeed)
        {
            TimeSeconds = timeSeconds;
            TickIndex = tickIndex;
            SequenceId = sequenceId;
            DeterministicSeed = deterministicSeed;
        }

        public double TimeSeconds { get; }

        public long TickIndex { get; }

        public ulong SequenceId { get; }

        public uint DeterministicSeed { get; }

        public bool IsClockIssued =>
            !double.IsNaN(TimeSeconds) &&
            !double.IsInfinity(TimeSeconds) &&
            TimeSeconds >= 0d &&
            TickIndex >= 0L &&
            SequenceId != 0UL;

        public int CompareTo(SimulationTimestamp other)
        {
            int timeComparison = TimeSeconds.CompareTo(other.TimeSeconds);
            if (timeComparison != 0)
            {
                return timeComparison;
            }

            int sequenceComparison = SequenceId.CompareTo(other.SequenceId);
            if (sequenceComparison != 0)
            {
                return sequenceComparison;
            }

            int tickComparison = TickIndex.CompareTo(other.TickIndex);
            return tickComparison != 0
                ? tickComparison
                : DeterministicSeed.CompareTo(other.DeterministicSeed);
        }

        public bool Equals(SimulationTimestamp other)
        {
            return TimeSeconds.Equals(other.TimeSeconds) &&
                   TickIndex == other.TickIndex &&
                   SequenceId == other.SequenceId &&
                   DeterministicSeed == other.DeterministicSeed;
        }

        public override bool Equals(object obj)
        {
            return obj is SimulationTimestamp other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = TimeSeconds.GetHashCode();
                hash = (hash * 397) ^ TickIndex.GetHashCode();
                hash = (hash * 397) ^ SequenceId.GetHashCode();
                hash = (hash * 397) ^ (int)DeterministicSeed;
                return hash;
            }
        }

        public static bool operator ==(SimulationTimestamp left, SimulationTimestamp right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(SimulationTimestamp left, SimulationTimestamp right)
        {
            return !left.Equals(right);
        }
    }
}
