using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using ImpactLab.Simulation;

namespace ImpactLab.Replay
{
    /// <summary>
    /// Bounded, reusable event buffer. The normal recorder path is append-only; a stable
    /// insertion path handles callbacks whose authoritative timestamp precedes their arrival.
    /// </summary>
    public sealed class ReplayEventStore
    {
        public const int DefaultInitialCapacity = 256;
        public const int DefaultMaximumEventCount = 131072;
        public const int ConservativeBytesPerRecord = 256;
        private const int EstimatedArrayOverheadBytes = 32;
        private const ulong FnvOffsetBasis = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        private readonly int maximumEventCount;
        private readonly double historySeconds;
        private ReplayEventRecord[] records;
        private int head;
        private int count;
        private ulong nextSequenceId;
        private long droppedEventCount;
        private double latestTimeSeconds;
        private SimulationMode simulationMode;

        public ReplayEventStore(
            double historySeconds,
            int initialCapacity = DefaultInitialCapacity,
            int maximumEventCount = DefaultMaximumEventCount)
        {
            if (!IsFinite(historySeconds) ||
                historySeconds <= 0d ||
                historySeconds > 30d)
            {
                throw new ArgumentOutOfRangeException(nameof(historySeconds));
            }

            if (initialCapacity < 1 ||
                maximumEventCount < 1 ||
                initialCapacity > maximumEventCount)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            }

            this.historySeconds = historySeconds;
            this.maximumEventCount = maximumEventCount;
            records = new ReplayEventRecord[initialCapacity];
            simulationMode = SimulationMode.LiveRecording;
        }

        public int Count => count;
        public int Capacity => records.Length;
        public int MaximumEventCount => maximumEventCount;
        public double HistorySeconds => historySeconds;
        public ulong LastIssuedSequenceId => nextSequenceId;
        public long DroppedEventCount => droppedEventCount;
        public SimulationMode SimulationMode => simulationMode;

        public ReplayEventStoreMemoryCounters MemoryCounters =>
            new ReplayEventStoreMemoryCounters(
                count,
                records.Length,
                maximumEventCount,
                droppedEventCount,
                EstimatedArrayOverheadBytes +
                ((long)records.Length * ConservativeBytesPerRecord));

        internal bool SetSimulationMode(SimulationMode mode)
        {
            if (mode < SimulationMode.LiveRecording ||
                mode > SimulationMode.Scrubbing ||
                mode == simulationMode)
            {
                return false;
            }

            simulationMode = mode;
            return true;
        }

        internal ReplayStoreWriteResult TryAppend(
            in ReplayEventDraft draft,
            out ReplayEventRecord appended)
        {
            appended = default;
            if (!draft.IsValid)
            {
                return ReplayStoreWriteResult.InvalidRecord;
            }

            if (simulationMode == SimulationMode.Playback ||
                simulationMode == SimulationMode.Scrubbing)
            {
                return ReplayStoreWriteResult.ReplayModeRejected;
            }

            if (draft.Origin == ReplayEventOrigin.ReplayGenerated)
            {
                return ReplayStoreWriteResult.ReplayGeneratedRejected;
            }

            if (nextSequenceId == ulong.MaxValue)
            {
                return ReplayStoreWriteResult.SequenceExhausted;
            }

            double eventTime = draft.Timestamp.TimeSeconds;
            if (count > 0)
            {
                double retainedCutoff = latestTimeSeconds - historySeconds;
                if (eventTime < retainedCutoff)
                {
                    droppedEventCount++;
                    return ReplayStoreWriteResult.OutsideRetainedHistory;
                }
            }

            ulong sequenceId = nextSequenceId + 1UL;
            var record = new ReplayEventRecord(in draft, sequenceId);
            if (!EnsureInsertionCapacity(in record))
            {
                droppedEventCount++;
                return ReplayStoreWriteResult.CapacityRejected;
            }

            nextSequenceId = sequenceId;
            int insertionIndex = FindInsertionIndex(in record);
            for (int index = count; index > insertionIndex; index--)
            {
                SetLogical(index, GetLogical(index - 1));
            }

            SetLogical(insertionIndex, record);
            count++;
            if (count == 1 || eventTime > latestTimeSeconds)
            {
                latestTimeSeconds = eventTime;
            }

            PruneBefore(latestTimeSeconds - historySeconds);
            appended = record;
            return ReplayStoreWriteResult.Appended;
        }

        public bool TryGet(int chronologicalIndex, out ReplayEventRecord record)
        {
            if (chronologicalIndex < 0 || chronologicalIndex >= count)
            {
                record = default;
                return false;
            }

            record = GetLogical(chronologicalIndex);
            return true;
        }

        internal int PruneBefore(double minimumTimeSeconds)
        {
            if (IsReplayMode(simulationMode) ||
                !IsFinite(minimumTimeSeconds))
            {
                return 0;
            }

            int removed = 0;
            while (count > 0 &&
                   GetLogical(0).Timestamp.TimeSeconds < minimumTimeSeconds)
            {
                records[head] = default;
                head = (head + 1) % records.Length;
                count--;
                removed++;
            }

            if (removed > 0)
            {
                droppedEventCount += removed;
            }

            if (count == 0)
            {
                head = 0;
                latestTimeSeconds = 0d;
            }

            return removed;
        }

        /// <summary>Resets logical state while retaining the allocated backing array.</summary>
        internal bool Clear()
        {
            if (IsReplayMode(simulationMode))
            {
                return false;
            }

            if (count > 0)
            {
                if (head + count <= records.Length)
                {
                    Array.Clear(records, head, count);
                }
                else
                {
                    int firstLength = records.Length - head;
                    Array.Clear(records, head, firstLength);
                    Array.Clear(records, 0, count - firstLength);
                }
            }

            head = 0;
            count = 0;
            nextSequenceId = 0UL;
            droppedEventCount = 0L;
            latestTimeSeconds = 0d;
            return true;
        }

        /// <summary>
        /// Canonical FNV-1a over numeric event data. It is independent of culture, JSON and
        /// runtime GetHashCode implementations.
        /// </summary>
        public ulong CalculateEventHash()
        {
            ulong hash = FnvOffsetBasis;
            for (int index = 0; index < count; index++)
            {
                ReplayEventRecord record = GetLogical(index);
                Add(ref hash, (int)record.Kind);
                Add(ref hash, (int)record.Origin);
                Add(ref hash, DoubleBits(record.Timestamp.TimeSeconds));
                Add(ref hash, record.Timestamp.TickIndex);
                Add(ref hash, record.SequenceId);
                Add(ref hash, record.SourceSequenceId);
                Add(ref hash, record.Timestamp.DeterministicSeed);
                Add(ref hash, record.StableTargetId);
                Add(ref hash, record.StableProjectileId);
                Add(ref hash, record.StableSourceId);
                Add(ref hash, record.DeterministicSeed);
                Add(ref hash, record.WeaponId);
                Add(ref hash, record.ShotSequence);
                Add(ref hash, record.PelletIndex);
                Add(ref hash, (int)record.ProjectileArchetype);
                Add(ref hash, FloatBits(record.PositionMeters.x));
                Add(ref hash, FloatBits(record.PositionMeters.y));
                Add(ref hash, FloatBits(record.PositionMeters.z));
                Add(ref hash, FloatBits(record.Rotation.x));
                Add(ref hash, FloatBits(record.Rotation.y));
                Add(ref hash, FloatBits(record.Rotation.z));
                Add(ref hash, FloatBits(record.Rotation.w));
                Add(ref hash, FloatBits(record.VelocityMetersPerSecond.x));
                Add(ref hash, FloatBits(record.VelocityMetersPerSecond.y));
                Add(ref hash, FloatBits(record.VelocityMetersPerSecond.z));
                Add(ref hash, record.Active ? 1u : 0u);
                Add(ref hash, (int)record.DespawnReason);
                Add(ref hash, (int)record.ImpactKind);
                Add(ref hash, FloatBits(record.SurfaceNormalOrDirection.x));
                Add(ref hash, FloatBits(record.SurfaceNormalOrDirection.y));
                Add(ref hash, FloatBits(record.SurfaceNormalOrDirection.z));
                Add(ref hash, FloatBits(record.RadiusMeters));
                Add(ref hash, FloatBits(record.Magnitude));
                Add(ref hash, record.Count);
                Add(ref hash, record.SecondaryCount);
                Add(ref hash, record.GeometryGeneration);
                Add(ref hash, record.StateHashBefore);
                Add(ref hash, record.StateHashAfter);
                Add(ref hash, (int)record.ExplosionReason);
                Add(ref hash, (int)record.RestoreScope);
                Add(ref hash, (int)record.RestoreMode);
                Add(ref hash, (int)record.RestoreOutcome);
                Add(ref hash, (int)record.SessionReason);
                Add(ref hash, record.RelatedSessionId);
            }

            return hash;
        }

        public string ExportDebugJson(
            uint sessionId,
            uint sessionSeed,
            string label)
        {
            var builder = new StringBuilder(Math.Max(512, count * 192));
            builder.Append('{');
            builder.Append("\"format\":\"impact-lab-timeline-1\",");
            builder.Append("\"sessionId\":").Append(sessionId).Append(',');
            builder.Append("\"sessionSeed\":").Append(sessionSeed).Append(',');
            builder.Append("\"label\":\"");
            AppendJsonEscaped(builder, label ?? string.Empty);
            builder.Append("\",");
            builder.Append("\"historySeconds\":")
                .Append(historySeconds.ToString("R", CultureInfo.InvariantCulture))
                .Append(',');
            builder.Append("\"eventCount\":").Append(count).Append(',');
            builder.Append("\"eventHash\":\"")
                .Append(CalculateEventHash().ToString(
                    "X16",
                    CultureInfo.InvariantCulture))
                .Append("\",");
            builder.Append("\"containsVertexSnapshots\":false,");
            builder.Append("\"events\":[");
            for (int index = 0; index < count; index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                ReplayEventRecord record = GetLogical(index);
                builder.Append('{');
                builder.Append("\"type\":\"").Append(record.Kind).Append("\",");
                builder.Append("\"time\":")
                    .Append(record.Timestamp.TimeSeconds.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append(',');
                builder.Append("\"tick\":\"").Append(record.Timestamp.TickIndex).Append("\",");
                builder.Append("\"sequence\":\"").Append(record.SequenceId).Append("\",");
                builder.Append("\"sourceSequence\":\"")
                    .Append(record.SourceSequenceId)
                    .Append("\",");
                builder.Append("\"sourceSeed\":")
                    .Append(record.Timestamp.DeterministicSeed)
                    .Append(',');
                builder.Append("\"seed\":").Append(record.DeterministicSeed).Append(',');
                builder.Append("\"targetId\":").Append(record.StableTargetId).Append(',');
                builder.Append("\"projectileId\":")
                    .Append(record.StableProjectileId)
                    .Append(',');
                builder.Append("\"sourceId\":").Append(record.StableSourceId).Append(',');
                builder.Append("\"weaponId\":").Append(record.WeaponId).Append(',');
                builder.Append("\"shotSequence\":\"").Append(record.ShotSequence).Append("\",");
                builder.Append("\"active\":").Append(record.Active ? "true" : "false").Append(',');
                builder.Append("\"position\":[")
                    .Append(record.PositionMeters.x.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(record.PositionMeters.y.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(record.PositionMeters.z.ToString("R", CultureInfo.InvariantCulture))
                    .Append("],");
                builder.Append("\"velocity\":[")
                    .Append(record.VelocityMetersPerSecond.x.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(record.VelocityMetersPerSecond.y.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(record.VelocityMetersPerSecond.z.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append("],");
                builder.Append("\"radius\":")
                    .Append(record.RadiusMeters.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append(',');
                builder.Append("\"magnitude\":")
                    .Append(record.Magnitude.ToString(
                        "R",
                        CultureInfo.InvariantCulture))
                    .Append(',');
                builder.Append("\"count\":").Append(record.Count).Append(',');
                builder.Append("\"geometryGeneration\":\"")
                    .Append(record.GeometryGeneration)
                    .Append("\",");
                builder.Append("\"stateHashBefore\":\"")
                    .Append(record.StateHashBefore.ToString(
                        "X16",
                        CultureInfo.InvariantCulture))
                    .Append("\",");
                builder.Append("\"stateHashAfter\":\"")
                    .Append(record.StateHashAfter.ToString(
                        "X16",
                        CultureInfo.InvariantCulture))
                    .Append("\"");
                builder.Append('}');
            }

            builder.Append("]}");
            return builder.ToString();
        }

        private bool EnsureInsertionCapacity(in ReplayEventRecord incoming)
        {
            if (count < records.Length)
            {
                return true;
            }

            if (records.Length < maximumEventCount)
            {
                int nextCapacity = Math.Min(
                    maximumEventCount,
                    Math.Max(records.Length + 1, records.Length * 2));
                var expanded = new ReplayEventRecord[nextCapacity];
                for (int index = 0; index < count; index++)
                {
                    expanded[index] = GetLogical(index);
                }

                records = expanded;
                head = 0;
                return true;
            }

            if (count == 0)
            {
                return true;
            }

            ReplayEventRecord oldest = GetLogical(0);
            if (Compare(in incoming, in oldest) < 0)
            {
                return false;
            }

            records[head] = default;
            head = (head + 1) % records.Length;
            count--;
            droppedEventCount++;
            return true;
        }

        private int FindInsertionIndex(in ReplayEventRecord record)
        {
            int low = 0;
            int high = count;
            while (low < high)
            {
                int middle = low + ((high - low) >> 1);
                ReplayEventRecord candidate = GetLogical(middle);
                // Upper-bound insertion retains existing order for fully equal keys.
                if (Compare(in candidate, in record) <= 0)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private ReplayEventRecord GetLogical(int logicalIndex)
        {
            return records[(head + logicalIndex) % records.Length];
        }

        private void SetLogical(int logicalIndex, ReplayEventRecord value)
        {
            records[(head + logicalIndex) % records.Length] = value;
        }

        private static int Compare(
            in ReplayEventRecord left,
            in ReplayEventRecord right)
        {
            int timeComparison =
                left.Timestamp.TimeSeconds.CompareTo(right.Timestamp.TimeSeconds);
            if (timeComparison != 0)
            {
                return timeComparison;
            }

            return left.SequenceId.CompareTo(right.SequenceId);
        }

        private static void Add(ref ulong hash, uint value)
        {
            hash = (hash ^ (byte)value) * FnvPrime;
            hash = (hash ^ (byte)(value >> 8)) * FnvPrime;
            hash = (hash ^ (byte)(value >> 16)) * FnvPrime;
            hash = (hash ^ (byte)(value >> 24)) * FnvPrime;
        }

        private static void Add(ref ulong hash, int value)
        {
            Add(ref hash, unchecked((uint)value));
        }

        private static void Add(ref ulong hash, ulong value)
        {
            Add(ref hash, (uint)value);
            Add(ref hash, (uint)(value >> 32));
        }

        private static void Add(ref ulong hash, long value)
        {
            Add(ref hash, unchecked((ulong)value));
        }

        private static uint FloatBits(float value)
        {
            var converter = new FloatBitConverter { Value = value };
            return converter.Bits;
        }

        private static ulong DoubleBits(double value)
        {
            var converter = new DoubleBitConverter { Value = value };
            return converter.Bits;
        }

        private static void AppendJsonEscaped(StringBuilder builder, string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                switch (character)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\b':
                        builder.Append("\\b");
                        break;
                    case '\f':
                        builder.Append("\\f");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (character < ' ')
                        {
                            builder.Append("\\u")
                                .Append(((int)character).ToString(
                                    "X4",
                                    CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(character);
                        }

                        break;
                }
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsReplayMode(SimulationMode mode)
        {
            return mode == SimulationMode.Playback ||
                   mode == SimulationMode.Scrubbing;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBitConverter
        {
            [FieldOffset(0)]
            public float Value;

            [FieldOffset(0)]
            public uint Bits;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct DoubleBitConverter
        {
            [FieldOffset(0)]
            public double Value;

            [FieldOffset(0)]
            public ulong Bits;
        }
    }
}
