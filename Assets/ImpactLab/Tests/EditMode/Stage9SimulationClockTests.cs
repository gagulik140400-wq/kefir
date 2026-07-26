using System;
using System.Collections.Generic;
using System.Reflection;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage9SimulationClockTests
    {
        [Test]
        public void LiveRecordingAdvancesByWholeFixedTicksMonotonically()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var times = new List<double>();
                var tickable = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    null,
                    context => times.Add(context.SimulationTimeSeconds));
                Assert.That(clock.Register(tickable), Is.True);

                Assert.That(clock.Advance(0.019d), Is.EqualTo(0));
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0d));
                Assert.That(clock.Advance(0.041001d), Is.EqualTo(3));
                Assert.That(times, Has.Count.EqualTo(3));
                Assert.That(times[0], Is.EqualTo(0.02d).Within(1e-12d));
                Assert.That(times[1], Is.GreaterThan(times[0]));
                Assert.That(times[2], Is.GreaterThan(times[1]));
                Assert.That(clock.TickIndex, Is.EqualTo(3L));
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.06d).Within(1e-12d));
            }
        }

        [Test]
        public void FramePartitionDoesNotChangeFixedTickResult()
        {
            using (var oneFrame = new SimulationClock(0.02d))
            using (var fourFrames = new SimulationClock(0.02d))
            {
                Assert.That(oneFrame.Advance(0.04d), Is.EqualTo(2));
                int partitionedTicks = 0;
                for (int i = 0; i < 4; i++)
                {
                    partitionedTicks += fourFrames.Advance(0.01d);
                }

                Assert.That(partitionedTicks, Is.EqualTo(2));
                Assert.That(fourFrames.TickIndex, Is.EqualTo(oneFrame.TickIndex));
                Assert.That(
                    fourFrames.SimulationTimeSeconds,
                    Is.EqualTo(oneFrame.SimulationTimeSeconds).Within(1e-12d));
                Assert.That(
                    fourFrames.PendingSimulationSeconds,
                    Is.EqualTo(oneFrame.PendingSimulationSeconds).Within(1e-12d));
            }
        }

        [Test]
        public void MaximumTicksPerAdvanceBoundsWorkAndRetainsCatchUpDebt()
        {
            using (var clock = new SimulationClock(
                       0.02d,
                       initialDeterministicSeed: 1u,
                       maximumTicksPerAdvance: 2))
            {
                Assert.That(clock.Advance(0.1d), Is.EqualTo(2));
                Assert.That(clock.TickIndex, Is.EqualTo(2L));
                Assert.That(clock.PendingSimulationSeconds, Is.EqualTo(0.06d).Within(1e-12d));

                Assert.That(clock.Advance(0.001d), Is.EqualTo(2));
                Assert.That(clock.TickIndex, Is.EqualTo(4L));
                Assert.That(clock.PendingSimulationSeconds, Is.EqualTo(0.021d).Within(1e-12d));

                Assert.That(clock.Advance(0.001d), Is.EqualTo(1));
                Assert.That(clock.TickIndex, Is.EqualTo(5L));
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.1d).Within(1e-12d));
                Assert.That(clock.PendingSimulationSeconds, Is.EqualTo(0.002d).Within(1e-12d));
            }
        }

        [Test]
        public void PausedDoesNotTickOrCatchUpButUnscaledUiTimeContinues()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                Assert.That(clock.Advance(0.01d), Is.Zero);
                Assert.That(clock.SetMode(SimulationMode.Paused), Is.True);
                Assert.That(clock.Advance(5d), Is.Zero);
                Assert.That(clock.SimulationTimeSeconds, Is.Zero);
                Assert.That(clock.TickIndex, Is.Zero);
                Assert.That(clock.PendingSimulationSeconds, Is.EqualTo(0.01d).Within(1e-12d));
                Assert.That(clock.UnscaledUiTimeSeconds, Is.EqualTo(5.01d).Within(1e-12d));

                Assert.That(clock.SetMode(SimulationMode.LiveRecording), Is.True);
                Assert.That(clock.Advance(0.010001d), Is.EqualTo(1));
                Assert.That(clock.TickIndex, Is.EqualTo(1L));
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.02d).Within(1e-12d));
            }
        }

        [Test]
        public void SetTimeIsAllowedOnlyInPlaybackAndScrubbingAndRejectsInvalidValues()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                Assert.That(clock.TrySetSimulationTime(3d), Is.False);
                Assert.That(clock.SetMode(SimulationMode.Paused), Is.True);
                Assert.That(clock.TrySetSimulationTime(3d), Is.False);

                Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
                Assert.That(clock.TrySetSimulationTime(0.58d), Is.True);
                Assert.That(clock.TickIndex, Is.EqualTo(29L));
                Assert.That(clock.TrySetSimulationTime(7.125d), Is.True);
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(7.125d));
                Assert.That(clock.TickIndex, Is.EqualTo(356L));
                Assert.That(clock.Advance(0.01d), Is.Zero);
                Assert.That(clock.PendingSimulationSeconds, Is.EqualTo(0.01d));

                Assert.That(clock.SetMode(SimulationMode.Scrubbing), Is.True);
                Assert.That(clock.PendingSimulationSeconds, Is.Zero);
                Assert.That(clock.TrySetSimulationTime(2.5d), Is.True);
                Assert.That(clock.TrySetSimulationTime(-1d), Is.False);
                Assert.That(clock.TrySetSimulationTime(double.NaN), Is.False);
                Assert.That(clock.TrySetSimulationTime(double.PositiveInfinity), Is.False);
                Assert.That(clock.TrySetSimulationTime(1e15d), Is.False);
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(2.5d));
                Assert.That(clock.TickIndex, Is.EqualTo(125L));
            }
        }

        [Test]
        public void ReturningToLiveRecordingCannotMoveBehindRecordedFrontier()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                Assert.That(clock.Advance(0.1d), Is.EqualTo(5));
                Assert.That(clock.SetMode(SimulationMode.Scrubbing), Is.True);
                Assert.That(clock.TrySetSimulationTime(0.02d), Is.True);
                Assert.That(clock.SetMode(SimulationMode.LiveRecording), Is.True);
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.1d).Within(1e-12d));
                Assert.That(clock.TickIndex, Is.EqualTo(5L));

                Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
                Assert.That(clock.TrySetSimulationTime(1.5d), Is.True);
                Assert.That(clock.SetMode(SimulationMode.LiveRecording), Is.True);
                _ = clock.CreateEventTimestamp();
                Assert.That(clock.SetMode(SimulationMode.Scrubbing), Is.True);
                Assert.That(clock.TrySetSimulationTime(0.2d), Is.True);
                Assert.That(clock.SetMode(SimulationMode.LiveRecording), Is.True);
                Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(1.5d));
            }
        }

        [Test]
        public void TickPhasesAreCanonicalAndStableRegardlessOfRegistrationOrder()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var order = new List<int>();
                var recorder = new RecordingTickable(
                    SimulationTickPhase.Recorder, 0, 4, order, null);
                var upload = new RecordingTickable(
                    SimulationTickPhase.MeshUpload, 0, 3, order, null);
                var impactLater = new RecordingTickable(
                    SimulationTickPhase.ImpactBatching, 10, 22, order, null);
                var impactEarlier = new RecordingTickable(
                    SimulationTickPhase.ImpactBatching, -10, 21, order, null);
                var projectile = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation, 0, 1, order, null);

                clock.Register(recorder);
                clock.Register(upload);
                clock.Register(impactLater);
                clock.Register(impactEarlier);
                clock.Register(projectile);
                clock.Advance(0.02d);

                CollectionAssert.AreEqual(new[] { 1, 21, 22, 3, 4 }, order);
            }
        }

        [Test]
        public void SeekDuringFixedTickIsRejectedAndDownstreamTimestampStaysConsistent()
        {
            using (var clock = new SimulationClock(0.02d, 917u))
            {
                bool seekAccepted = true;
                SimulationTimestamp issuedTimestamp = default;
                SimulationTickContext downstreamContext = default;
                var projectile = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    null,
                    context =>
                    {
                        seekAccepted = clock.TrySetSimulationTime(100d);
                        issuedTimestamp = clock.CreateEventTimestamp();
                    });
                var impactBatch = new RecordingTickable(
                    SimulationTickPhase.ImpactBatching,
                    0,
                    2,
                    null,
                    context => downstreamContext = context);

                Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
                Assert.That(clock.Register(projectile), Is.True);
                Assert.That(clock.Register(impactBatch), Is.True);
                Assert.That(clock.Advance(0.02d), Is.EqualTo(1));

                Assert.That(seekAccepted, Is.False);
                Assert.That(issuedTimestamp.TimeSeconds, Is.EqualTo(0.02d).Within(1e-12d));
                Assert.That(issuedTimestamp.TickIndex, Is.EqualTo(1L));
                Assert.That(
                    downstreamContext.SimulationTimeSeconds,
                    Is.EqualTo(issuedTimestamp.TimeSeconds).Within(1e-12d));
                Assert.That(downstreamContext.TickIndex, Is.EqualTo(issuedTimestamp.TickIndex));
            }
        }

        [Test]
        public void ModeChangeDuringFixedTickIsRejectedAndDownstreamTimestampStaysConsistent()
        {
            using (var clock = new SimulationClock(0.02d, 918u))
            {
                Assert.That(clock.Advance(0.1d), Is.EqualTo(5));
                Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
                Assert.That(clock.TrySetSimulationTime(0.02d), Is.True);

                bool modeChangeAccepted = true;
                SimulationTimestamp issuedTimestamp = default;
                SimulationTickContext downstreamContext = default;
                var projectile = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    null,
                    context =>
                    {
                        modeChangeAccepted = clock.SetMode(SimulationMode.LiveRecording);
                        issuedTimestamp = clock.CreateEventTimestamp();
                    });
                var recorder = new RecordingTickable(
                    SimulationTickPhase.Recorder,
                    0,
                    2,
                    null,
                    context => downstreamContext = context);
                clock.Register(projectile);
                clock.Register(recorder);

                Assert.That(clock.Advance(0.02d), Is.EqualTo(1));

                Assert.That(modeChangeAccepted, Is.False);
                Assert.That(clock.Mode, Is.EqualTo(SimulationMode.Playback));
                Assert.That(issuedTimestamp.TimeSeconds, Is.EqualTo(0.04d).Within(1e-12d));
                Assert.That(issuedTimestamp.TickIndex, Is.EqualTo(2L));
                Assert.That(
                    downstreamContext.SimulationTimeSeconds,
                    Is.EqualTo(issuedTimestamp.TimeSeconds).Within(1e-12d));
                Assert.That(downstreamContext.TickIndex, Is.EqualTo(issuedTimestamp.TickIndex));
            }
        }

        [Test]
        public void SameTimeEventsHaveDistinctSequenceAndDeterministicSeeds()
        {
            using (var firstClock = new SimulationClock(0.02d, 12345u))
            using (var secondClock = new SimulationClock(0.02d, 12345u))
            {
                SimulationTimestamp first = firstClock.CreateEventTimestamp();
                SimulationTimestamp second = firstClock.CreateEventTimestamp();
                SimulationTimestamp repeatedFirst = secondClock.CreateEventTimestamp();
                SimulationTimestamp repeatedSecond = secondClock.CreateEventTimestamp();

                Assert.That(first.TimeSeconds, Is.EqualTo(second.TimeSeconds));
                Assert.That(first.TickIndex, Is.EqualTo(second.TickIndex));
                Assert.That(first.SequenceId, Is.EqualTo(1UL));
                Assert.That(second.SequenceId, Is.EqualTo(2UL));
                Assert.That(first.CompareTo(second), Is.LessThan(0));
                Assert.That(first.DeterministicSeed, Is.Not.EqualTo(second.DeterministicSeed));
                Assert.That(repeatedFirst, Is.EqualTo(first));
                Assert.That(repeatedSecond, Is.EqualTo(second));
            }
        }

        [Test]
        public void TimestampComparisonDistinguishesDifferentClockSeedStreams()
        {
            using (var firstClock = new SimulationClock(0.02d, 100u))
            using (var secondClock = new SimulationClock(0.02d, 200u))
            {
                SimulationTimestamp first = firstClock.CreateEventTimestamp();
                SimulationTimestamp second = secondClock.CreateEventTimestamp();

                Assert.That(first.TimeSeconds, Is.EqualTo(second.TimeSeconds));
                Assert.That(first.TickIndex, Is.EqualTo(second.TickIndex));
                Assert.That(first.SequenceId, Is.EqualTo(second.SequenceId));
                Assert.That(first.DeterministicSeed, Is.Not.EqualTo(second.DeterministicSeed));
                Assert.That(first, Is.Not.EqualTo(second));
                Assert.That(first.CompareTo(second), Is.Not.Zero);
            }
        }

        [Test]
        public void SeedSequenceDoesNotConsumeUnityRandomState()
        {
            UnityEngine.Random.State originalState = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(99173);
                float expected = UnityEngine.Random.value;
                UnityEngine.Random.InitState(99173);

                using (var clock = new SimulationClock())
                {
                    _ = clock.CreateEventTimestamp();
                    _ = clock.CreateEventTimestamp();
                }

                float actual = UnityEngine.Random.value;
                Assert.That(actual, Is.EqualTo(expected));
            }
            finally
            {
                UnityEngine.Random.state = originalState;
            }
        }

        [Test]
        public void DuplicateRegistrationAndRepeatedUnregisterAreIdempotent()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var tickable = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation, 0, 1, null, null);
                Assert.That(clock.Register(tickable), Is.True);
                Assert.That(clock.Register(tickable), Is.False);
                Assert.That(clock.RegisteredTickableCount, Is.EqualTo(1));
                clock.Advance(0.02d);
                Assert.That(tickable.TickCount, Is.EqualTo(1));

                Assert.That(clock.Unregister(tickable), Is.True);
                Assert.That(clock.Unregister(tickable), Is.False);
                clock.Advance(0.02d);
                Assert.That(tickable.TickCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void RegistrationMutationDuringTickTakesEffectAtNextTickWithoutSkippingPeers()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var order = new List<int>();
                RecordingTickable added = new RecordingTickable(
                    SimulationTickPhase.Recorder, 0, 3, order, null);
                RecordingTickable mutator = null;
                mutator = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    order,
                    null,
                    context =>
                    {
                        Assert.That(clock.Unregister(mutator), Is.True);
                        Assert.That(clock.Register(added), Is.True);
                    });
                var peer = new RecordingTickable(
                    SimulationTickPhase.ImpactBatching, 0, 2, order, null);
                clock.Register(mutator);
                clock.Register(peer);

                clock.Advance(0.04d);
                CollectionAssert.AreEqual(new[] { 1, 2, 2, 3 }, order);
                Assert.That(mutator.TickCount, Is.EqualTo(1));
                Assert.That(peer.TickCount, Is.EqualTo(2));
                Assert.That(added.TickCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void UnregisteringLaterPhaseDuringTickTakesEffectOnlyAtTickBoundary()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var order = new List<int>();
                var laterPhase = new RecordingTickable(
                    SimulationTickPhase.Recorder, 0, 2, order, null);
                var earlierPhase = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    order,
                    null,
                    context => clock.Unregister(laterPhase));
                clock.Register(earlierPhase);
                clock.Register(laterPhase);

                clock.Advance(0.04d);

                CollectionAssert.AreEqual(new[] { 1, 2, 1 }, order);
                Assert.That(earlierPhase.TickCount, Is.EqualTo(2));
                Assert.That(laterPhase.TickCount, Is.EqualTo(1));
                Assert.That(clock.RegisteredTickableCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void RegisterDuringSameTickCancelsDeferredRemovalWithoutDuplicateTicks()
        {
            using (var clock = new SimulationClock(0.02d))
            {
                var order = new List<int>();
                var laterPhase = new RecordingTickable(
                    SimulationTickPhase.Recorder, 0, 2, order, null);
                var toggler = new RecordingTickable(
                    SimulationTickPhase.ProjectileSimulation,
                    0,
                    1,
                    order,
                    null,
                    context =>
                    {
                        Assert.That(clock.Unregister(laterPhase), Is.True);
                        Assert.That(clock.Register(laterPhase), Is.True);
                    });
                Assert.That(clock.Register(toggler), Is.True);
                Assert.That(clock.Register(laterPhase), Is.True);

                clock.Advance(0.04d);

                CollectionAssert.AreEqual(new[] { 1, 2, 1, 2 }, order);
                Assert.That(laterPhase.TickCount, Is.EqualTo(2));
                Assert.That(clock.RegisteredTickableCount, Is.EqualTo(2));
                Assert.That(clock.Register(laterPhase), Is.False);
            }
        }

        [Test]
        public void ModeChangedFiresOnlyForTransitionsAndUnsubscribeDisposeClearCallbacks()
        {
            var clock = new SimulationClock();
            int callCount = 0;
            bool handlerObservedNewMode = false;
            SimulationModeChanged lastChange = default;
            Action<SimulationModeChanged> handler = change =>
            {
                callCount++;
                lastChange = change;
                handlerObservedNewMode = clock.Mode == change.CurrentMode;
            };

            clock.ModeChanged += handler;
            Assert.That(clock.SetMode(SimulationMode.LiveRecording), Is.False);
            Assert.That(clock.SetMode(SimulationMode.Paused), Is.True);
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(lastChange.PreviousMode, Is.EqualTo(SimulationMode.LiveRecording));
            Assert.That(lastChange.CurrentMode, Is.EqualTo(SimulationMode.Paused));
            Assert.That(handlerObservedNewMode, Is.True);

            clock.ModeChanged -= handler;
            Assert.That(clock.SetMode(SimulationMode.Playback), Is.True);
            Assert.That(callCount, Is.EqualTo(1));
            clock.ModeChanged += handler;
            clock.Dispose();
            Assert.That(clock.IsDisposed, Is.True);
            Assert.That(clock.RegisteredTickableCount, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => clock.SetMode(SimulationMode.Scrubbing));
            Assert.That(callCount, Is.EqualTo(1));
        }

        [Test]
        public void InvalidConfigurationAndAdvanceFailBeforeChangingState()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(0d));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SimulationClock(0.02d, 1u, maximumTicksPerAdvance: 0));

            using (var clock = new SimulationClock(0.02d))
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1d));
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.NaN));
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(1e15d));
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => clock.SetMode((SimulationMode)99));
                Assert.That(clock.SimulationTimeSeconds, Is.Zero);
                Assert.That(clock.UnscaledUiTimeSeconds, Is.Zero);
                Assert.That(clock.TickIndex, Is.Zero);
            }

            using (var pausedClock = new SimulationClock(0.02d))
            {
                Assert.That(pausedClock.SetMode(SimulationMode.Paused), Is.True);
                Assert.That(pausedClock.Advance(1e300d), Is.Zero);
                double uiTime = pausedClock.UnscaledUiTimeSeconds;
                Assert.Throws<ArgumentOutOfRangeException>(() => pausedClock.Advance(1d));
                Assert.That(pausedClock.UnscaledUiTimeSeconds, Is.EqualTo(uiTime));
                Assert.That(pausedClock.SimulationTimeSeconds, Is.Zero);
            }
        }

        [Test]
        public void ClockPauseDoesNotMutateUnityTimeScaleAndHasNoMutableSingleton()
        {
            float timeScale = Time.timeScale;
            using (var clock = new SimulationClock())
            {
                clock.SetMode(SimulationMode.Paused);
                clock.Advance(1d);
                Assert.That(Time.timeScale, Is.EqualTo(timeScale));
            }

            PropertyInfo singletonProperty = typeof(SimulationClock).GetProperty(
                "Instance",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            FieldInfo singletonField = typeof(SimulationClock).GetField(
                "instance",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                BindingFlags.IgnoreCase);
            Assert.That(singletonProperty, Is.Null);
            Assert.That(singletonField, Is.Null);
        }

        [Test]
        public void ClockIssuedTimestampFlowsIntoImpactDataWithoutLosingOrderOrSeed()
        {
            using (var clock = new SimulationClock(0.02d, 7123u))
            {
                clock.Advance(0.02d);
                SimulationTimestamp timestamp = clock.CreateEventTimestamp();
                bool created = ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    Vector3.zero,
                    Vector3.up,
                    Vector3.down,
                    Vector3.down * 10f,
                    25f,
                    0.1f,
                    in timestamp,
                    91u,
                    out ImpactData impact,
                    out ImpactValidationError errors);

                Assert.That(created, Is.True, errors.ToString());
                Assert.That(impact.IsValid, Is.True);
                Assert.That(impact.HasOrderedSimulationTimestamp, Is.True);
                Assert.That(impact.Timestamp, Is.EqualTo(timestamp));
                Assert.That(impact.SimulationTimestampSeconds, Is.EqualTo(timestamp.TimeSeconds));
                Assert.That(impact.SimulationTickIndex, Is.EqualTo(timestamp.TickIndex));
                Assert.That(impact.SimulationSequenceId, Is.EqualTo(timestamp.SequenceId));
                Assert.That(impact.DeterministicSeed, Is.EqualTo(timestamp.DeterministicSeed));
            }
        }

        [Test]
        public void OrderedImpactOverloadRejectsDefaultTimestamp()
        {
            SimulationTimestamp timestamp = default;
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    Vector3.zero,
                    Vector3.up,
                    Vector3.down,
                    Vector3.down,
                    25f,
                    0.1f,
                    in timestamp,
                    91u,
                    out _,
                    out ImpactValidationError errors),
                Is.False);
            Assert.That(
                errors.HasFlag(ImpactValidationError.InvalidSimulationSequenceId),
                Is.True);
        }

        private sealed class RecordingTickable : ISimulationTickable
        {
            private readonly int marker;
            private readonly List<int> order;
            private readonly Action<SimulationTickContext> beforeRecord;
            private readonly Action<SimulationTickContext> afterRecord;

            public RecordingTickable(
                SimulationTickPhase phase,
                int tickOrder,
                int marker,
                List<int> order,
                Action<SimulationTickContext> afterRecord,
                Action<SimulationTickContext> beforeRecord = null)
            {
                TickPhase = phase;
                TickOrder = tickOrder;
                this.marker = marker;
                this.order = order;
                this.beforeRecord = beforeRecord;
                this.afterRecord = afterRecord;
            }

            public SimulationTickPhase TickPhase { get; }

            public int TickOrder { get; }

            public int TickCount { get; private set; }

            public void Tick(in SimulationTickContext context)
            {
                beforeRecord?.Invoke(context);
                TickCount++;
                order?.Add(marker);
                afterRecord?.Invoke(context);
            }
        }
    }
}
