using System;
using System.Collections.Generic;

namespace ImpactLab.Simulation
{
    /// <summary>
    /// Fixed-step timeline owned by Bootstrap. It has no Unity singleton and never reads or
    /// writes Time.timeScale; its owner supplies an unscaled frame delta explicitly.
    /// </summary>
    public sealed class SimulationClock : ISimulationClock, IDisposable
    {
        public const double DefaultFixedTickSeconds = 1d / 60d;
        public const int DefaultMaximumTicksPerAdvance = 64;
        public const uint DefaultDeterministicSeed = 0x17C0FFEEu;

        private const double MinimumFixedTickSeconds = 0.000001d;
        private const double MaximumFixedTickSeconds = 1d;
        private const int MaximumAllowedTicksPerAdvance = 4096;

        private static readonly RegistrationComparer TickableComparer = new RegistrationComparer();

        private readonly List<TickableRegistration> registrations;
        private readonly List<TickableRegistration> pendingRegistrations;
        private readonly uint deterministicSeed;
        private readonly int maximumTicksPerAdvance;

        private SimulationMode mode;
        private SimulationMode modeBeforePause;
        private double simulationTimeSeconds;
        private double unscaledUiTimeSeconds;
        private double pendingSimulationSeconds;
        private double liveFrontierSeconds;
        private double playbackSpeed = 1d;
        private long tickIndex;
        private long liveFrontierTickIndex;
        private ulong lastIssuedSequenceId;
        private ulong nextRegistrationOrdinal;
        private bool isAdvancing;
        private bool isTicking;
        private bool deferredCompactionRequired;
        private bool disposeRequested;
        private bool isDisposed;
        private Action<SimulationModeChanged> modeChanged;

        public SimulationClock(
            double fixedTickSeconds = DefaultFixedTickSeconds,
            uint initialDeterministicSeed = DefaultDeterministicSeed,
            int maximumTicksPerAdvance = DefaultMaximumTicksPerAdvance,
            int initialTickableCapacity = 16)
        {
            if (!IsFinite(fixedTickSeconds) ||
                fixedTickSeconds < MinimumFixedTickSeconds ||
                fixedTickSeconds > MaximumFixedTickSeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fixedTickSeconds),
                    fixedTickSeconds,
                    $"Fixed tick must be finite and within [{MinimumFixedTickSeconds}, {MaximumFixedTickSeconds}] seconds.");
            }

            if (maximumTicksPerAdvance < 1 ||
                maximumTicksPerAdvance > MaximumAllowedTicksPerAdvance)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumTicksPerAdvance));
            }

            if (initialTickableCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialTickableCapacity));
            }

            FixedTickSeconds = fixedTickSeconds;
            deterministicSeed = initialDeterministicSeed;
            this.maximumTicksPerAdvance = maximumTicksPerAdvance;
            mode = SimulationMode.LiveRecording;
            modeBeforePause = SimulationMode.LiveRecording;
            registrations = new List<TickableRegistration>(initialTickableCapacity);
            pendingRegistrations = new List<TickableRegistration>(initialTickableCapacity);
        }

        public event Action<SimulationModeChanged> ModeChanged
        {
            add
            {
                ThrowIfDisposed();
                modeChanged += value;
            }
            remove
            {
                if (!isDisposed)
                {
                    modeChanged -= value;
                }
            }
        }

        public SimulationMode Mode => mode;

        public double FixedTickSeconds { get; }

        public double SimulationTimeSeconds => simulationTimeSeconds;

        public double UnscaledUiTimeSeconds => unscaledUiTimeSeconds;

        public double PendingSimulationSeconds => pendingSimulationSeconds;

        public double PlaybackSpeed => playbackSpeed;

        public long TickIndex => tickIndex;

        public ulong LastIssuedSequenceId => lastIssuedSequenceId;

        public int RegisteredTickableCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < registrations.Count; i++)
                {
                    if (registrations[i].IsActive)
                    {
                        count++;
                    }
                }

                for (int i = 0; i < pendingRegistrations.Count; i++)
                {
                    if (pendingRegistrations[i].IsActive)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool IsDisposed => isDisposed;

        /// <summary>
        /// Advances wall-facing UI time in every mode. Simulation ticks advance only while live
        /// recording or forward playback; paused/scrubbing time never accumulates catch-up debt.
        /// </summary>
        public int Advance(double unscaledDeltaSeconds)
        {
            ThrowIfDisposed();
            if (!IsFinite(unscaledDeltaSeconds) || unscaledDeltaSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(unscaledDeltaSeconds));
            }

            if (isAdvancing)
            {
                throw new InvalidOperationException("SimulationClock.Advance cannot be called reentrantly.");
            }

            double nextUiTime = unscaledUiTimeSeconds + unscaledDeltaSeconds;
            if (!IsFinite(nextUiTime))
            {
                throw new OverflowException("Unscaled UI time exceeded the supported range.");
            }

            if (unscaledDeltaSeconds > 0d && nextUiTime <= unscaledUiTimeSeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unscaledDeltaSeconds),
                    "Frame delta is too small to advance the current unscaled UI time precisely.");
            }

            bool advancesSimulation =
                mode == SimulationMode.LiveRecording || mode == SimulationMode.Playback;
            double simulationDeltaSeconds =
                mode == SimulationMode.Playback
                    ? unscaledDeltaSeconds * playbackSpeed
                    : unscaledDeltaSeconds;
            if (advancesSimulation &&
                simulationDeltaSeconds > 0d &&
                simulationDeltaSeconds + FixedTickSeconds <=
                simulationDeltaSeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unscaledDeltaSeconds),
                    "Frame delta is too large to preserve fixed-tick precision.");
            }

            double nextPendingTime = pendingSimulationSeconds;
            if (advancesSimulation)
            {
                nextPendingTime += simulationDeltaSeconds;
                if (!IsFinite(nextPendingTime))
                {
                    throw new OverflowException("Simulation accumulator exceeded the supported range.");
                }
            }

            unscaledUiTimeSeconds = nextUiTime;
            if (!advancesSimulation || unscaledDeltaSeconds == 0d)
            {
                return 0;
            }

            pendingSimulationSeconds = nextPendingTime;
            int executedTicks = 0;
            isAdvancing = true;
            try
            {
                double comparisonEpsilon = FixedTickSeconds * 0.000000001d;
                while (pendingSimulationSeconds + comparisonEpsilon >= FixedTickSeconds &&
                       executedTicks < maximumTicksPerAdvance &&
                       !isDisposed &&
                       (mode == SimulationMode.LiveRecording || mode == SimulationMode.Playback))
                {
                    double reducedPendingTime = pendingSimulationSeconds - FixedTickSeconds;
                    if (reducedPendingTime >= pendingSimulationSeconds)
                    {
                        throw new OverflowException(
                            "Simulation accumulator can no longer represent a fixed-tick decrement.");
                    }

                    pendingSimulationSeconds = reducedPendingTime;
                    if (pendingSimulationSeconds < 0d &&
                        pendingSimulationSeconds > -comparisonEpsilon)
                    {
                        pendingSimulationSeconds = 0d;
                    }

                    ExecuteFixedTick();
                    executedTicks++;
                }
            }
            finally
            {
                isAdvancing = false;
            }

            return executedTicks;
        }

        public bool SetPlaybackSpeed(double speed)
        {
            ThrowIfDisposed();
            if (speed != 0.25d &&
                speed != 0.5d &&
                speed != 1d &&
                speed != 2d)
            {
                return false;
            }

            if (playbackSpeed == speed)
            {
                return true;
            }

            playbackSpeed = speed;
            return true;
        }

        public bool SetMode(SimulationMode newMode)
        {
            ThrowIfDisposed();
            if (!IsValidMode(newMode))
            {
                throw new ArgumentOutOfRangeException(nameof(newMode));
            }

            // Mode transitions, like seek, are timeline-boundary operations. Changing mode from
            // an early phase could otherwise make Clock properties disagree with this tick's
            // immutable context and with timestamps issued by later phases.
            if (isAdvancing || isTicking)
            {
                return false;
            }

            if (newMode == mode)
            {
                return false;
            }

            SimulationMode previousMode = mode;
            bool preserveAccumulator = newMode == SimulationMode.Paused;
            if (previousMode == SimulationMode.Paused && newMode == modeBeforePause)
            {
                preserveAccumulator = true;
            }

            if (newMode == SimulationMode.Paused)
            {
                modeBeforePause = previousMode;
            }

            if (!preserveAccumulator)
            {
                pendingSimulationSeconds = 0d;
            }

            // Returning to live recording resumes at its previous frontier. Backward seek is a
            // replay cursor operation, not an implicit branch-recording operation.
            if (newMode == SimulationMode.LiveRecording &&
                simulationTimeSeconds < liveFrontierSeconds)
            {
                simulationTimeSeconds = liveFrontierSeconds;
                tickIndex = liveFrontierTickIndex;
                pendingSimulationSeconds = 0d;
            }

            if (newMode == SimulationMode.LiveRecording &&
                simulationTimeSeconds >= liveFrontierSeconds)
            {
                liveFrontierSeconds = simulationTimeSeconds;
                liveFrontierTickIndex = tickIndex;
            }

            mode = newMode;
            modeChanged?.Invoke(new SimulationModeChanged(
                previousMode,
                newMode,
                simulationTimeSeconds,
                tickIndex));
            return true;
        }

        public bool TrySetSimulationTime(double requestedTimeSeconds)
        {
            ThrowIfDisposed();
            if (mode != SimulationMode.Playback && mode != SimulationMode.Scrubbing)
            {
                return false;
            }

            // A seek between canonical phases would make the immutable tick context disagree
            // with timestamps issued by later phases. Cursor changes are therefore boundary-only.
            if (isAdvancing || isTicking)
            {
                return false;
            }

            if (!IsFinite(requestedTimeSeconds) || requestedTimeSeconds < 0d)
            {
                return false;
            }

            if (requestedTimeSeconds + FixedTickSeconds <= requestedTimeSeconds)
            {
                return false;
            }

            double tickValue = Math.Floor(requestedTimeSeconds / FixedTickSeconds);
            if (!IsFinite(tickValue) || tickValue > long.MaxValue)
            {
                return false;
            }

            // Match Advance's boundary tolerance without adding a tiny epsilon to a potentially
            // large absolute time (where that addition could be rounded away). Decimal inputs
            // such as 0.58 / 0.02 may divide to 28.999999999999996 even though they are exactly
            // on the intended 29th fixed-tick boundary.
            if (tickValue < long.MaxValue)
            {
                double nextBoundaryTick = tickValue + 1d;
                double nextBoundarySeconds = nextBoundaryTick * FixedTickSeconds;
                double boundaryDistance = Math.Abs(nextBoundarySeconds - requestedTimeSeconds);
                double boundaryTolerance = FixedTickSeconds * 0.000000001d;
                if (IsFinite(nextBoundarySeconds) && boundaryDistance <= boundaryTolerance)
                {
                    tickValue = nextBoundaryTick;
                }
            }

            simulationTimeSeconds = requestedTimeSeconds;
            tickIndex = (long)tickValue;
            pendingSimulationSeconds = 0d;
            return true;
        }

        public SimulationTimestamp CreateEventTimestamp()
        {
            ThrowIfDisposed();
            if (lastIssuedSequenceId == ulong.MaxValue)
            {
                throw new OverflowException("Simulation event sequence exhausted UInt64 range.");
            }

            lastIssuedSequenceId++;
            return new SimulationTimestamp(
                simulationTimeSeconds,
                tickIndex,
                lastIssuedSequenceId,
                CreateDeterministicSeed(deterministicSeed, lastIssuedSequenceId));
        }

        public bool Register(ISimulationTickable tickable)
        {
            ThrowIfDisposed();
            if (tickable == null)
            {
                throw new ArgumentNullException(nameof(tickable));
            }

            SimulationTickPhase phase = tickable.TickPhase;
            if (!IsValidPhase(phase))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tickable),
                    $"Unsupported simulation tick phase: {phase}.");
            }

            for (int index = 0; index < registrations.Count; index++)
            {
                TickableRegistration existing = registrations[index];
                if (!existing.IsActive ||
                    !ReferenceEquals(existing.Tickable, tickable))
                {
                    continue;
                }

                if (!existing.PendingRemoval)
                {
                    return false;
                }

                // OnDisable/OnEnable can legitimately happen inside another participant's Tick.
                // Cancelling the deferred removal preserves the canonical snapshot and prevents
                // the service from disappearing permanently at this tick boundary.
                existing.PendingRemoval = false;
                registrations[index] = existing;
                return true;
            }

            if (ContainsTickable(tickable))
            {
                return false;
            }

            if (nextRegistrationOrdinal == ulong.MaxValue)
            {
                throw new OverflowException("Simulation tick registration sequence exhausted UInt64 range.");
            }

            var registration = new TickableRegistration(
                tickable,
                phase,
                tickable.TickOrder,
                ++nextRegistrationOrdinal);

            if (isTicking)
            {
                pendingRegistrations.Add(registration);
            }
            else
            {
                registrations.Add(registration);
                registrations.Sort(TickableComparer);
            }

            return true;
        }

        public bool Unregister(ISimulationTickable tickable)
        {
            if (tickable == null || isDisposed)
            {
                return false;
            }

            for (int i = pendingRegistrations.Count - 1; i >= 0; i--)
            {
                if (pendingRegistrations[i].IsActive &&
                    ReferenceEquals(pendingRegistrations[i].Tickable, tickable))
                {
                    pendingRegistrations.RemoveAt(i);
                    return true;
                }
            }

            for (int i = 0; i < registrations.Count; i++)
            {
                TickableRegistration registration = registrations[i];
                if (!registration.IsActive ||
                    registration.PendingRemoval ||
                    !ReferenceEquals(registration.Tickable, tickable))
                {
                    continue;
                }

                if (isTicking)
                {
                    // Preserve the participant snapshot for the current canonical tick. A later
                    // phase still runs once, then compaction removes it at the tick boundary.
                    registration.PendingRemoval = true;
                    registrations[i] = registration;
                    deferredCompactionRequired = true;
                }
                else
                {
                    registrations.RemoveAt(i);
                }

                return true;
            }

            return false;
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            modeChanged = null;
            if (isTicking)
            {
                disposeRequested = true;
                for (int i = 0; i < registrations.Count; i++)
                {
                    TickableRegistration registration = registrations[i];
                    registration.IsActive = false;
                    registrations[i] = registration;
                }

                pendingRegistrations.Clear();
                deferredCompactionRequired = true;
                return;
            }

            CompleteDispose();
        }

        private void ExecuteFixedTick()
        {
            if (tickIndex == long.MaxValue)
            {
                throw new OverflowException("Simulation tick index exhausted Int64 range.");
            }

            double nextSimulationTime = simulationTimeSeconds + FixedTickSeconds;
            if (!IsFinite(nextSimulationTime) || nextSimulationTime <= simulationTimeSeconds)
            {
                throw new OverflowException("Simulation time exceeded the supported range.");
            }

            tickIndex++;
            simulationTimeSeconds = nextSimulationTime;
            SimulationMode tickMode = mode;
            if (tickMode == SimulationMode.LiveRecording)
            {
                liveFrontierSeconds = simulationTimeSeconds;
                liveFrontierTickIndex = tickIndex;
            }

            var context = new SimulationTickContext(
                tickMode,
                simulationTimeSeconds,
                FixedTickSeconds,
                tickIndex);

            isTicking = true;
            try
            {
                for (int i = 0; i < registrations.Count; i++)
                {
                    TickableRegistration registration = registrations[i];
                    if (!registration.IsActive)
                    {
                        continue;
                    }

                    registration.Tickable.Tick(in context);
                    if (disposeRequested)
                    {
                        break;
                    }
                }
            }
            finally
            {
                isTicking = false;
                ApplyDeferredRegistrationChanges();
            }
        }

        private void ApplyDeferredRegistrationChanges()
        {
            if (deferredCompactionRequired)
            {
                int writeIndex = 0;
                for (int readIndex = 0; readIndex < registrations.Count; readIndex++)
                {
                    TickableRegistration registration = registrations[readIndex];
                    if (!registration.IsActive || registration.PendingRemoval)
                    {
                        continue;
                    }

                    if (writeIndex != readIndex)
                    {
                        registrations[writeIndex] = registration;
                    }

                    writeIndex++;
                }

                if (writeIndex < registrations.Count)
                {
                    registrations.RemoveRange(writeIndex, registrations.Count - writeIndex);
                }

                deferredCompactionRequired = false;
            }

            if (!isDisposed && pendingRegistrations.Count > 0)
            {
                registrations.AddRange(pendingRegistrations);
                pendingRegistrations.Clear();
                registrations.Sort(TickableComparer);
            }

            if (disposeRequested)
            {
                CompleteDispose();
            }
        }

        private bool ContainsTickable(ISimulationTickable tickable)
        {
            for (int i = 0; i < registrations.Count; i++)
            {
                if (registrations[i].IsActive &&
                    ReferenceEquals(registrations[i].Tickable, tickable))
                {
                    return true;
                }
            }

            for (int i = 0; i < pendingRegistrations.Count; i++)
            {
                if (pendingRegistrations[i].IsActive &&
                    ReferenceEquals(pendingRegistrations[i].Tickable, tickable))
                {
                    return true;
                }
            }

            return false;
        }

        private void CompleteDispose()
        {
            registrations.Clear();
            pendingRegistrations.Clear();
            pendingSimulationSeconds = 0d;
            deferredCompactionRequired = false;
            disposeRequested = false;
        }

        private void ThrowIfDisposed()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException(nameof(SimulationClock));
            }
        }

        private static uint CreateDeterministicSeed(uint baseSeed, ulong sequenceId)
        {
            // SplitMix64 is an integer-only avalanche. It is independent of UnityEngine.Random
            // and gives the same event seed for the same clock seed and event sequence.
            ulong value = sequenceId + 0x9E3779B97F4A7C15UL + ((ulong)baseSeed << 1);
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            value ^= value >> 31;
            return (uint)(value ^ (value >> 32));
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsValidMode(SimulationMode value)
        {
            return value >= SimulationMode.LiveRecording && value <= SimulationMode.Scrubbing;
        }

        private static bool IsValidPhase(SimulationTickPhase value)
        {
            return value == SimulationTickPhase.ProjectileSimulation ||
                   value == SimulationTickPhase.ImpactBatching ||
                   value == SimulationTickPhase.MeshUpload ||
                   value == SimulationTickPhase.Recorder;
        }

        private struct TickableRegistration
        {
            public TickableRegistration(
                ISimulationTickable tickable,
                SimulationTickPhase phase,
                int order,
                ulong registrationOrdinal)
            {
                Tickable = tickable;
                Phase = phase;
                Order = order;
                RegistrationOrdinal = registrationOrdinal;
                IsActive = true;
                PendingRemoval = false;
            }

            public ISimulationTickable Tickable;
            public SimulationTickPhase Phase;
            public int Order;
            public ulong RegistrationOrdinal;
            public bool IsActive;
            public bool PendingRemoval;
        }

        private sealed class RegistrationComparer : IComparer<TickableRegistration>
        {
            public int Compare(TickableRegistration left, TickableRegistration right)
            {
                int phaseComparison = ((int)left.Phase).CompareTo((int)right.Phase);
                if (phaseComparison != 0)
                {
                    return phaseComparison;
                }

                int orderComparison = left.Order.CompareTo(right.Order);
                return orderComparison != 0
                    ? orderComparison
                    : left.RegistrationOrdinal.CompareTo(right.RegistrationOrdinal);
            }
        }
    }
}
