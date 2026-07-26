using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage14RestoreTests
    {
        private const string GatePrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab";
        private const string GateMeshPath =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes/WoodenGate/SM_TGT_WoodenGate_DeformableShell.asset";
        private const double FixedTickSeconds = 0.02d;

        [Test]
        public void RestoreContractsAreStableValidatedAndRejectedWithoutIssuingClockSequence()
        {
            Assert.That((int)RestoreMode.Immediate, Is.Zero);
            Assert.That((int)RestoreMode.Smooth, Is.EqualTo(1));
            Assert.That((int)RestoreTimingMode.Duration, Is.Zero);
            Assert.That((int)RestoreTimingMode.Speed, Is.EqualTo(1));
            Assert.That(RestoreOptions.Immediate.Validate(), Is.EqualTo(RestoreValidationError.None));
            Assert.That(
                RestoreOptions.SmoothForDuration(RestoreOptions.MinimumDurationSeconds).Validate(),
                Is.EqualTo(RestoreValidationError.None));
            Assert.That(
                RestoreOptions.SmoothForDuration(RestoreOptions.MaximumDurationSeconds).Validate(),
                Is.EqualTo(RestoreValidationError.None));
            Assert.That(
                RestoreOptions.SmoothAtSpeed(RestoreOptions.MinimumSpeedMetersPerSecond).Validate(),
                Is.EqualTo(RestoreValidationError.None));
            Assert.That(
                RestoreOptions.SmoothAtSpeed(RestoreOptions.MaximumSpeedMetersPerSecond).Validate(),
                Is.EqualTo(RestoreValidationError.None));
            Assert.That(
                RestoreOptions.SmoothForDuration(double.NaN).Validate(),
                Is.EqualTo(RestoreValidationError.InvalidDuration));
            Assert.That(
                RestoreOptions.SmoothForDuration(0d).Validate(),
                Is.EqualTo(RestoreValidationError.InvalidDuration));
            Assert.That(
                RestoreOptions.SmoothAtSpeed(float.PositiveInfinity).Validate(),
                Is.EqualTo(RestoreValidationError.InvalidSpeed));
            Assert.That(
                RestoreOptions.SmoothAtSpeed(0f).Validate(),
                Is.EqualTo(RestoreValidationError.InvalidSpeed));

            using (var environment = new TestEnvironment(14001u))
            {
                TargetFixture target = environment.CreateTarget(14101u);
                ulong sequenceBefore = environment.Clock.LastIssuedSequenceId;
                RestoreOptions invalid = RestoreOptions.SmoothForDuration(double.NaN);
                RestoreCommandResult result = environment.Service.RestoreTarget(
                    target.Component.StableTargetId,
                    in invalid);

                Assert.That(result.Status, Is.EqualTo(RestoreCommandStatus.InvalidOptions));
                Assert.That(result.Accepted, Is.False);
                Assert.That(result.ValidationErrors, Is.EqualTo(RestoreValidationError.InvalidDuration));
                Assert.That(result.CommandTimestamp.IsClockIssued, Is.False);
                Assert.That(environment.Clock.LastIssuedSequenceId, Is.EqualTo(sequenceBefore));
                Assert.That(target.Component.RuntimeData.IsExactOriginalState, Is.True);
            }
        }

        [Test]
        public void ImmediateRestoreAfterMultipleImpactsRestoresExactOwnedMeshStateAndStatistics()
        {
            using (var environment = new TestEnvironment(14002u))
            {
                TargetFixture target = environment.CreateTarget(
                    14201u,
                    TangentQualityMode.FullReference);
                Vector3[] sourceVertices = target.Source.vertices;
                Vector3[] sourceNormals = target.Source.normals;
                Vector4[] sourceTangents = target.Source.tangents;

                QueueImpact(environment, target, new Vector3(-0.15f, 0f, 0f), 0.035f, 140201u);
                QueueImpact(environment, target, Vector3.zero, 0.045f, 140202u);
                QueueImpact(environment, target, new Vector3(0.15f, 0f, 0f), 0.025f, 140203u);
                Assert.That(environment.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(target.Component.LastBatchResult.RequestCount, Is.EqualTo(3));
                Assert.That(target.Component.LastBatchResult.AffectedVertexCount, Is.GreaterThan(0));
                Assert.That(environment.Flush(), Is.EqualTo(1));
                Assert.That(target.Component.CurrentDeformationStatistics.IsEmpty, Is.False);
                Assert.That(target.Component.RuntimeData.IsExactOriginalState, Is.False);
                Assert.That(target.Component.RuntimeData.LastSpatialCandidateCount, Is.GreaterThan(0));

                var events = new List<RestoreEvent>();
                environment.Service.RestoreEventRecorded += events.Add;
                RestoreCommandResult command = environment.Service.RestoreTarget(
                    target.Component.StableTargetId);

                Assert.That(command.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
                Assert.That(command.Scope, Is.EqualTo(RestoreCommandScope.SpecificTarget));
                Assert.That(command.CommandTimestamp.IsClockIssued, Is.True);
                Assert.That(target.Component.IsRestoreActive, Is.True);
                Assert.That(target.Component.PendingRequestCount, Is.Zero);
                Assert.That(target.Component.CurrentDeformationStatistics.IsEmpty, Is.True);
                Assert.That(target.Component.RuntimeData.IsResetPending, Is.True);
                AssertVector3ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalVertices,
                    target.Component.RuntimeData.CurrentVertices);
                AssertVector3ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalNormals,
                    target.Component.RuntimeData.CurrentNormals);
                AssertVector4ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalTangents,
                    target.Component.RuntimeData.CurrentTangents);

                Assert.That(environment.Flush(), Is.EqualTo(1));
                Assert.That(events.Count, Is.EqualTo(1));
                Assert.That(target.Component.IsRestoreActive, Is.False);
                Assert.That(target.Component.CompletedRestoreCount, Is.EqualTo(1L));
                Assert.That(target.Component.RuntimeData.IsDirty, Is.False);
                Assert.That(target.Component.RuntimeData.HasPendingNormalSolve, Is.False);
                Assert.That(target.Component.RuntimeData.HasTangentRebuildRequested, Is.False);
                Assert.That(target.Component.RuntimeData.IsResetPending, Is.False);
                Assert.That(target.Component.RuntimeData.IsExactOriginalState, Is.True);
                Assert.That(target.Component.RuntimeData.LastSpatialCandidateCount, Is.Zero);
                Assert.That(target.Component.RuntimeData.LastSpatialCellVisitCount, Is.Zero);
                Assert.That(target.Component.RuntimeData.LastDirtyVertexCount, Is.Zero);
                Assert.That(target.Component.RuntimeData.LastDirtyTriangleCount, Is.Zero);
                Assert.That(target.Component.RuntimeData.LastNormalClosureVertexCount, Is.Zero);
                Assert.That(target.Component.RuntimeMesh.bounds,
                    Is.EqualTo(target.Component.RuntimeData.OriginalBounds));
                AssertVector3ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalVertices,
                    target.Component.RuntimeMesh.vertices);
                AssertVector3ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalNormals,
                    target.Component.RuntimeMesh.normals);
                AssertVector4ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalTangents,
                    target.Component.RuntimeMesh.tangents);
                AssertVector3ListsExactlyEqual(sourceVertices, target.Source.vertices);
                AssertVector3ListsExactlyEqual(sourceNormals, target.Source.normals);
                AssertVector4ListsExactlyEqual(sourceTangents, target.Source.tangents);

                RestoreEvent restoreEvent = events[0];
                Assert.That(restoreEvent.Outcome, Is.EqualTo(RestoreOutcome.Completed));
                Assert.That(restoreEvent.IsClockOrdered, Is.True);
                Assert.That(restoreEvent.Patch.Before.TargetId, Is.EqualTo(target.Component.StableTargetId));
                Assert.That(restoreEvent.Patch.Before.IsExactOriginal, Is.False);
                Assert.That(restoreEvent.Patch.Before.DeformationStatistics.IsEmpty, Is.False);
                Assert.That(restoreEvent.Patch.After.IsExactOriginal, Is.True);
                Assert.That(restoreEvent.Patch.After.GeometryDirty, Is.False);
                Assert.That(restoreEvent.Patch.After.ColliderDirty, Is.False);
                Assert.That(restoreEvent.Patch.After.DeformationStatistics.IsEmpty, Is.True);
                Assert.That(
                    restoreEvent.Patch.After.PositionStateHash,
                    Is.Not.EqualTo(restoreEvent.Patch.Before.PositionStateHash));
            }
        }

        [Test]
        public void SmoothRestoreUsesCapturedStartAndClockProgressIndependentOfAdvanceChunking()
        {
            using (var first = new TestEnvironment(14003u))
            using (var second = new TestEnvironment(14003u))
            {
                TargetFixture firstTarget = first.CreateTarget(14301u);
                TargetFixture secondTarget = second.CreateTarget(14301u);
                ApplyOneImpact(first, firstTarget, 140301u);
                ApplyOneImpact(second, secondTarget, 140301u);
                Vector3[] firstStart = CopyVertices(firstTarget.Component.RuntimeData.CurrentVertices);
                Vector3[] secondStart = CopyVertices(secondTarget.Component.RuntimeData.CurrentVertices);
                AssertVector3ListsExactlyEqual(firstStart, secondStart);

                RestoreOptions options = RestoreOptions.SmoothForDuration(0.10d);
                Assert.That(first.Service.RestoreTarget(14301u, in options).Accepted, Is.True);
                Assert.That(second.Service.RestoreTarget(14301u, in options).Accepted, Is.True);
                long plannedBefore = firstTarget.Component.PlannedUploadCount;

                Assert.That(first.Clock.Advance(0.04d), Is.EqualTo(2));
                Assert.That(second.Clock.Advance(0.013d), Is.Zero);
                Assert.That(second.Clock.Advance(0.007d), Is.EqualTo(1));
                Assert.That(second.Clock.Advance(0.011d), Is.Zero);
                Assert.That(second.Clock.Advance(0.009d), Is.EqualTo(1));

                Assert.That(firstTarget.Component.RestoreNormalizedProgress, Is.EqualTo(0.4f).Within(0.000001f));
                Assert.That(secondTarget.Component.RestoreNormalizedProgress, Is.EqualTo(0.4f).Within(0.000001f));
                Assert.That(firstTarget.Component.PlannedUploadCount - plannedBefore, Is.EqualTo(1L));
                Assert.That(first.Batcher.PendingTargetCount, Is.EqualTo(1));
                AssertVector3ListsApproximatelyEqual(
                    firstTarget.Component.RuntimeData.CurrentVertices,
                    secondTarget.Component.RuntimeData.CurrentVertices,
                    0.0000001f);
                AssertCapturedProgress(firstTarget, firstStart, 0.4f);

                Vector3[] pausedState = CopyVertices(firstTarget.Component.RuntimeData.CurrentVertices);
                Assert.That(first.Clock.SetMode(SimulationMode.Paused), Is.True);
                Assert.That(first.Clock.Advance(0.5d), Is.Zero);
                Assert.That(firstTarget.Component.RestoreNormalizedProgress, Is.EqualTo(0.4f).Within(0.000001f));
                AssertVector3ListsExactlyEqual(pausedState, firstTarget.Component.RuntimeData.CurrentVertices);
                Assert.That(first.Clock.SetMode(SimulationMode.LiveRecording), Is.True);

                Assert.That(first.Flush(), Is.EqualTo(1));
                Assert.That(second.Flush(), Is.EqualTo(1));
                Assert.That(first.Clock.Advance(0.06d), Is.EqualTo(3));
                Assert.That(second.Clock.Advance(0.017d), Is.Zero);
                Assert.That(second.Clock.Advance(0.003d), Is.EqualTo(1));
                Assert.That(second.Clock.Advance(0.023d), Is.EqualTo(1));
                Assert.That(second.Clock.Advance(0.017d), Is.EqualTo(1));

                AssertVector3ListsExactlyEqual(
                    firstTarget.Component.RuntimeData.OriginalVertices,
                    firstTarget.Component.RuntimeData.CurrentVertices);
                AssertVector3ListsExactlyEqual(
                    secondTarget.Component.RuntimeData.OriginalVertices,
                    secondTarget.Component.RuntimeData.CurrentVertices);
                Assert.That(first.Flush(), Is.EqualTo(1));
                Assert.That(second.Flush(), Is.EqualTo(1));
                Assert.That(firstTarget.Component.IsRestoreActive, Is.False);
                Assert.That(secondTarget.Component.IsRestoreActive, Is.False);
                Assert.That(firstTarget.Component.LastRestoreEvent.Outcome,
                    Is.EqualTo(RestoreOutcome.Completed));
                Assert.That(firstTarget.Component.LastRestoreEvent.EffectiveDurationSeconds,
                    Is.EqualTo(0.10d));
                Assert.That(firstTarget.Component.RuntimeMesh.bounds,
                    Is.EqualTo(firstTarget.Component.RuntimeData.OriginalBounds));
                AssertVector3ListsExactlyEqual(
                    firstTarget.Component.RuntimeData.OriginalNormals,
                    firstTarget.Component.RuntimeMesh.normals);
                AssertVector4ListsExactlyEqual(
                    firstTarget.Component.RuntimeData.OriginalTangents,
                    firstTarget.Component.RuntimeMesh.tangents);
            }
        }

        [Test]
        public void SmoothSpeedModeDerivesDurationFromCapturedMaximumDisplacementAndCompletesExactly()
        {
            using (var environment = new TestEnvironment(14004u))
            {
                TargetFixture target = environment.CreateTarget(14401u);
                ApplyOneImpact(environment, target, 140401u);
                float maximumDistance = MaximumDistanceFromOriginal(target.Component.RuntimeData);
                Assert.That(maximumDistance, Is.GreaterThan(0f));
                const float speedMetersPerSecond = 0.5f;
                double expectedDuration = maximumDistance / (double)speedMetersPerSecond;
                RestoreOptions options = RestoreOptions.SmoothAtSpeed(speedMetersPerSecond);

                RestoreCommandResult result = environment.Service.RestoreTarget(14401u, in options);
                Assert.That(result.Accepted, Is.True);
                Assert.That(
                    target.Component.RestoreEffectiveDurationSeconds,
                    Is.EqualTo(expectedDuration).Within(0.0000001d));

                int ticks = Mathf.CeilToInt(
                    (float)(target.Component.RestoreEffectiveDurationSeconds / FixedTickSeconds)) + 1;
                for (int tick = 0; tick < ticks; tick++)
                {
                    environment.Clock.Advance(FixedTickSeconds);
                }

                AssertVector3ListsExactlyEqual(
                    target.Component.RuntimeData.OriginalVertices,
                    target.Component.RuntimeData.CurrentVertices);
                Assert.That(environment.Flush(), Is.EqualTo(1));
                Assert.That(target.Component.IsRestoreActive, Is.False);
                Assert.That(target.Component.LastRestoreEvent.Options.TimingMode,
                    Is.EqualTo(RestoreTimingMode.Speed));
                Assert.That(target.Component.LastRestoreEvent.EffectiveDurationSeconds,
                    Is.EqualTo(expectedDuration).Within(0.0000001d));
            }
        }

        [Test]
        public void TargetServiceRoutesCurrentSpecificAndAllWithoutMutatingOtherTargets()
        {
            using (var environment = new TestEnvironment(14005u))
            {
                TargetFixture first = environment.CreateTarget(14501u);
                TargetFixture second = environment.CreateTarget(14502u);
                TargetFixture third = environment.CreateTarget(14503u);
                QueueImpact(environment, first, Vector3.zero, 0.04f, 140501u);
                QueueImpact(environment, second, Vector3.zero, 0.04f, 140502u);
                QueueImpact(environment, third, Vector3.zero, 0.04f, 140503u);
                environment.Clock.Advance(FixedTickSeconds);
                Assert.That(environment.Flush(), Is.EqualTo(3));
                Vector3[] secondDamaged = CopyVertices(second.Component.RuntimeData.CurrentVertices);
                Vector3[] thirdDamaged = CopyVertices(third.Component.RuntimeData.CurrentVertices);

                Assert.That(environment.Service.RegisteredTargetCount, Is.EqualTo(3));
                Assert.That(environment.Service.TrySetCurrentTarget(first.Component.StableTargetId), Is.True);
                RestoreCommandResult current = environment.Service.RestoreCurrentTarget();
                Assert.That(current.Scope, Is.EqualTo(RestoreCommandScope.CurrentTarget));
                Assert.That(current.AcceptedTargetCount, Is.EqualTo(1));
                Assert.That(environment.Flush(), Is.EqualTo(1));
                AssertOriginal(first);
                AssertVector3ListsExactlyEqual(secondDamaged, second.Component.RuntimeData.CurrentVertices);
                AssertVector3ListsExactlyEqual(thirdDamaged, third.Component.RuntimeData.CurrentVertices);

                RestoreCommandResult specific = environment.Service.RestoreTarget(
                    second.Component.StableTargetId);
                Assert.That(specific.Scope, Is.EqualTo(RestoreCommandScope.SpecificTarget));
                Assert.That(environment.Flush(), Is.EqualTo(1));
                AssertOriginal(second);
                AssertVector3ListsExactlyEqual(thirdDamaged, third.Component.RuntimeData.CurrentVertices);

                QueueImpact(environment, first, Vector3.zero, 0.035f, 140504u);
                QueueImpact(environment, second, Vector3.zero, 0.035f, 140505u);
                environment.Clock.Advance(FixedTickSeconds);
                Assert.That(environment.Flush(), Is.EqualTo(2));
                var allEvents = new List<RestoreEvent>();
                environment.Service.RestoreEventRecorded += allEvents.Add;
                RestoreCommandResult all = environment.Service.RestoreAllTargets();
                Assert.That(all.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
                Assert.That(all.Scope, Is.EqualTo(RestoreCommandScope.AllTargets));
                Assert.That(all.RequestedTargetCount, Is.EqualTo(3));
                Assert.That(all.AcceptedTargetCount, Is.EqualTo(3));
                Assert.That(environment.Flush(), Is.EqualTo(3));
                AssertOriginal(first);
                AssertOriginal(second);
                AssertOriginal(third);
                Assert.That(allEvents.Count, Is.EqualTo(3));
                for (int index = 0; index < allEvents.Count; index++)
                {
                    Assert.That(allEvents[index].Scope, Is.EqualTo(RestoreCommandScope.AllTargets));
                    Assert.That(allEvents[index].CommandTimestamp, Is.EqualTo(all.CommandTimestamp));
                }

                ulong sequenceBeforeMissing = environment.Clock.LastIssuedSequenceId;
                RestoreCommandResult missing = environment.Service.RestoreTarget(999999u);
                Assert.That(missing.Status, Is.EqualTo(RestoreCommandStatus.TargetNotFound));
                Assert.That(missing.Accepted, Is.False);
                Assert.That(environment.Clock.LastIssuedSequenceId, Is.EqualTo(sequenceBeforeMissing));
            }
        }

        [Test]
        public void AcceptedImpactCancelsSmoothRestoreAndSolverContinuesFromFactualPartialState()
        {
            using (var environment = new TestEnvironment(14006u))
            {
                TargetFixture target = environment.CreateTarget(14601u);
                ApplyOneImpact(environment, target, 140601u);
                RestoreOptions options = RestoreOptions.SmoothForDuration(0.10d);
                Assert.That(environment.Service.RestoreTarget(14601u, in options).Accepted, Is.True);
                environment.Clock.Advance(0.04d);
                Assert.That(target.Component.RestoreNormalizedProgress,
                    Is.EqualTo(0.4f).Within(0.000001f));
                Vector3[] partial = CopyVertices(target.Component.RuntimeData.CurrentVertices);
                int center = target.Component.RuntimeData.VertexCount / 2;
                int remote = 0;
                bool callbackSawCommittedQueueMutation = false;
                environment.Service.RestoreEventRecorded += restoreEvent =>
                {
                    if (restoreEvent.Outcome == RestoreOutcome.CancelledByImpact)
                    {
                        callbackSawCommittedQueueMutation =
                            target.Component.PendingRequestCount == 1 &&
                            target.Component.LastQueueResult.Status == DeformationResultStatus.Queued &&
                            !target.Component.IsRestoreActive;
                    }
                };

                QueueImpact(environment, target, Vector3.zero, 0.025f, 140602u, 0.25f);
                Assert.That(target.Component.IsRestoreActive, Is.False);
                Assert.That(target.Component.CancelledRestoreCount, Is.EqualTo(1L));
                Assert.That(
                    callbackSawCommittedQueueMutation,
                    Is.True,
                    "RestoreEvent callback observed the target before the accepted impact queue mutation committed.");
                Assert.That(target.Component.LastRestoreEvent.Outcome,
                    Is.EqualTo(RestoreOutcome.CancelledByImpact));
                Assert.That(target.Component.LastRestoreEvent.Patch.After.IsExactOriginal, Is.False);
                AssertVector3ListsExactlyEqual(partial, target.Component.RuntimeData.CurrentVertices);

                environment.Clock.Advance(FixedTickSeconds);
                Assert.That(target.Component.LastBatchResult.Status,
                    Is.EqualTo(DeformationResultStatus.Applied));
                Assert.That(environment.Flush(), Is.EqualTo(1));
                Assert.That(
                    target.Component.RuntimeData.CurrentVertices[center],
                    Is.Not.EqualTo(partial[center]));
                Assert.That(
                    target.Component.RuntimeData.CurrentVertices[remote],
                    Is.EqualTo(partial[remote]));
                AssertFiniteNormals(target.Component.RuntimeData.CurrentNormals);

                Assert.That(environment.Service.RestoreTarget(14601u).Accepted, Is.True);
                Assert.That(environment.Flush(), Is.EqualTo(1));
                AssertOriginal(target);
            }
        }

        [Test]
        public void ReentrantNewerImpactMakesOlderRestoreAllPartialWithoutClearingNewState()
        {
            using (var environment = new TestEnvironment(14008u))
            {
                TargetFixture first = environment.CreateTarget(14801u);
                TargetFixture second = environment.CreateTarget(14802u);
                ApplyOneImpact(environment, first, 140801u);
                ApplyOneImpact(environment, second, 140802u);

                RestoreOptions initialSmooth = RestoreOptions.SmoothForDuration(0.5d);
                Assert.That(
                    environment.Service.RestoreTarget(first.Component.StableTargetId, in initialSmooth)
                        .Accepted,
                    Is.True);
                bool injectedNewerImpact = false;
                environment.Service.RestoreEventRecorded += restoreEvent =>
                {
                    if (injectedNewerImpact ||
                        restoreEvent.Patch.After.TargetId != first.Component.StableTargetId ||
                        restoreEvent.Outcome != RestoreOutcome.SupersededByRestore)
                    {
                        return;
                    }

                    injectedNewerImpact = true;
                    QueueImpact(
                        environment,
                        second,
                        new Vector3(0.1f, 0f, 0f),
                        0.03f,
                        140803u);
                };

                RestoreCommandResult olderAll = environment.Service.RestoreAllTargets();
                Assert.That(injectedNewerImpact, Is.True);
                Assert.That(olderAll.Status, Is.EqualTo(RestoreCommandStatus.PartiallyAccepted));
                Assert.That(olderAll.RequestedTargetCount, Is.EqualTo(2));
                Assert.That(olderAll.AcceptedTargetCount, Is.EqualTo(1));
                Assert.That(first.Component.IsRestoreActive, Is.True);
                Assert.That(second.Component.IsRestoreActive, Is.False);
                Assert.That(second.Component.PendingRequestCount, Is.EqualTo(1));
                Assert.That(
                    second.Component.LastQueueResult.Timestamp.SequenceId,
                    Is.GreaterThan(olderAll.CommandTimestamp.SequenceId));

                Assert.That(environment.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
                Assert.That(second.Component.LastBatchResult.Status,
                    Is.EqualTo(DeformationResultStatus.Applied));
                Assert.That(environment.Flush(), Is.EqualTo(2));

                RestoreCommandResult newerAll = environment.Service.RestoreAllTargets();
                Assert.That(newerAll.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
                Assert.That(newerAll.AcceptedTargetCount, Is.EqualTo(2));
                Assert.That(environment.Flush(), Is.EqualTo(2));
                AssertOriginal(first);
                AssertOriginal(second);
            }
        }

        [TestCase(TangentQualityMode.Debounced)]
        [TestCase(TangentQualityMode.OnImpactEnd)]
        public void ImpactBeforeExactRestoreUploadKeepsRequiredTangentRebuild(
            TangentQualityMode tangentPolicy)
        {
            using (var environment = new TestEnvironment(14009u + (uint)tangentPolicy))
            {
                TargetFixture target = environment.CreateTarget(
                    14901u + (uint)tangentPolicy,
                    tangentPolicy);
                QueueImpact(environment, target, new Vector3(-0.15f, 0f, 0f), 0.04f, 140901u);
                if (tangentPolicy == TangentQualityMode.OnImpactEnd)
                    Assert.That(target.Component.NotifyImpactEnd(), Is.True);
                environment.Clock.Advance(FixedTickSeconds);
                Assert.That(environment.Flush(), Is.EqualTo(1));
                if (tangentPolicy == TangentQualityMode.Debounced)
                {
                    environment.Clock.Advance(FixedTickSeconds * target.Component.TangentDebounceTicks);
                    environment.Flush();
                }

                Assert.That(
                    environment.Service.RestoreTarget(target.Component.StableTargetId).Accepted,
                    Is.True);
                Assert.That(target.Component.IsUploadScheduled, Is.True);
                // Do not flush the exact restore. A new valid impact must supersede its staged
                // original-tangent upload and preserve the policy-specific rebuild latch.
                QueueImpact(environment, target, new Vector3(0.15f, 0f, 0f), 0.055f, 140902u);
                if (tangentPolicy == TangentQualityMode.OnImpactEnd)
                    Assert.That(target.Component.NotifyImpactEnd(), Is.True);
                environment.Clock.Advance(FixedTickSeconds);
                Assert.That(environment.Flush(), Is.EqualTo(1));

                if (tangentPolicy == TangentQualityMode.Debounced)
                {
                    environment.Clock.Advance(FixedTickSeconds * target.Component.TangentDebounceTicks);
                    Assert.That(environment.Flush(), Is.EqualTo(1));
                }

                Vector4[] expectedTangents = CalculateReferenceTangents(target);
                AssertVector4ListsApproximatelyEqual(
                    expectedTangents,
                    target.Component.RuntimeMesh.tangents,
                    0.00001f);
                Assert.That(
                    HasAnyTangentDifference(
                        target.Component.RuntimeData.OriginalTangents,
                        target.Component.RuntimeMesh.tangents,
                        0.00001f),
                    Is.True,
                    "The delayed restore upload overwrote the new dent with stale original tangents.");
                Assert.That(target.Component.LastRestoreEvent.Outcome,
                    Is.EqualTo(RestoreOutcome.CancelledByImpact));
                Assert.That(target.Component.RuntimeData.HasTangentRebuildRequested, Is.False);
            }
        }

        [Test]
        public void RepeatedImpactRestoreCyclesAreDriftFreeAndLeaveSharedSourceUntouched()
        {
            using (var environment = new TestEnvironment(14007u))
            {
                TargetFixture target = environment.CreateTarget(14701u);
                Vector3[] sourceBefore = target.Source.vertices;
                Vector3[] referenceDent = null;
                for (int cycle = 0; cycle < 24; cycle++)
                {
                    QueueImpact(
                        environment,
                        target,
                        Vector3.zero,
                        0.035f,
                        140700u + (uint)cycle);
                    environment.Clock.Advance(FixedTickSeconds);
                    Assert.That(environment.Flush(), Is.EqualTo(1));
                    Vector3[] dent = CopyVertices(target.Component.RuntimeData.CurrentVertices);
                    if (referenceDent == null)
                    {
                        referenceDent = dent;
                    }
                    else
                    {
                        AssertVector3ListsExactlyEqual(referenceDent, dent);
                    }

                    if ((cycle & 1) == 0)
                    {
                        Assert.That(environment.Service.RestoreTarget(14701u).Accepted, Is.True);
                    }
                    else
                    {
                        RestoreOptions smooth = RestoreOptions.SmoothForDuration(FixedTickSeconds);
                        Assert.That(environment.Service.RestoreTarget(14701u, in smooth).Accepted, Is.True);
                        environment.Clock.Advance(FixedTickSeconds);
                    }

                    Assert.That(environment.Flush(), Is.EqualTo(1));
                    AssertOriginal(target);
                    Assert.That(target.Component.CurrentDeformationStatistics.IsEmpty, Is.True);
                }

                AssertVector3ListsExactlyEqual(sourceBefore, target.Source.vertices);
            }
        }

        [Test]
        public void ProductionSharedMeshAssetRemainsByteAndGeometryUnchangedAcrossSmoothRestore()
        {
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(GateMeshPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            string absolutePath = ProjectAbsolutePath(GateMeshPath);
            string hashBefore = ComputeSha256(absolutePath);
            Vector3[] verticesBefore = source.vertices;
            Vector3[] normalsBefore = source.normals;
            Vector4[] tangentsBefore = source.tangents;
            Bounds boundsBefore = source.bounds;
            bool dirtyBefore = EditorUtility.IsDirty(source);

            using (var environment = new TestEnvironment(14008u))
            {
                GameObject instance = Object.Instantiate(prefab);
                try
                {
                    DeformableMesh component = instance.GetComponentInChildren<DeformableMesh>(true);
                    Assert.That(component, Is.Not.Null);
                    Assert.That(component.TryInitialize(out var failure), Is.True, failure.ToString());
                    component.BindServicesForTests(environment.Clock, environment.Batcher, environment.Service);
                    Assert.That(component.SourceMesh, Is.SameAs(source));
                    Assert.That(component.RuntimeMesh, Is.Not.SameAs(source));
                    int center = FindClosestVertex(
                        component.RuntimeData,
                        component.RuntimeData.OriginalBounds.center);
                    QueueImpact(
                        environment,
                        component,
                        component.RuntimeData.OriginalVertices[center],
                        0.002f,
                        0.12f,
                        140801u);
                    environment.Clock.Advance(FixedTickSeconds);
                    Assert.That(environment.Flush(), Is.EqualTo(1));
                    RestoreOptions smooth = RestoreOptions.SmoothForDuration(0.04d);
                    Assert.That(
                        environment.Service.RestoreTarget(component.StableTargetId, in smooth).Accepted,
                        Is.True);
                    environment.Clock.Advance(0.04d);
                    Assert.That(environment.Flush(), Is.EqualTo(1));
                    AssertVector3ListsExactlyEqual(
                        component.RuntimeData.OriginalVertices,
                        component.RuntimeData.CurrentVertices);
                    component.DisposeRuntimeMesh();
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            Assert.That(ComputeSha256(absolutePath), Is.EqualTo(hashBefore));
            AssertVector3ListsExactlyEqual(verticesBefore, source.vertices);
            AssertVector3ListsExactlyEqual(normalsBefore, source.normals);
            AssertVector4ListsExactlyEqual(tangentsBefore, source.tangents);
            Assert.That(source.bounds, Is.EqualTo(boundsBefore));
            Assert.That(EditorUtility.IsDirty(source), Is.EqualTo(dirtyBefore));
        }

        [Test]
        public void Stage26GeometryPatchesRoundTripExactlyForTenCyclesAndRestoreIsReversible()
        {
            using (var environment = new TestEnvironment(14260u))
            {
                TargetFixture target =
                    environment.CreateTarget(14601u);
                var timeline =
                    new DeformationGeometryTimeline(20d, 4);
                Assert.That(
                    timeline.BeginSession(1u, 0d),
                    Is.True);
                void Capture(in DeformationPatchCapture capture)
                {
                    Assert.That(
                        timeline.TryAppendCapture(
                            in capture,
                            target.Component,
                            out _),
                        Is.True);
                }

                environment.Service.GeometryPatchRecorded +=
                    Capture;
                Vector3[] sourceVertices =
                    target.Source.vertices;
                ulong originalHash =
                    target.Component.CalculateReplayMeshHash();
                QueueImpact(
                    environment,
                    target,
                    Vector3.zero,
                    0.035f,
                    142601u);
                Assert.That(
                    environment.Clock.Advance(FixedTickSeconds),
                    Is.EqualTo(1));
                Assert.That(environment.Flush(), Is.EqualTo(1));
                ulong dentHash =
                    target.Component.CalculateReplayMeshHash();
                Assert.That(dentHash, Is.Not.EqualTo(originalHash));
                Assert.That(timeline.PatchCount, Is.EqualTo(1));
                Assert.That(
                    timeline.TryGetTrack(
                        target.Component.StableTargetId,
                        out DeformationGeometryTrack track),
                    Is.True);
                Assert.That(
                    track.TryGetPatch(
                        0,
                        out DeformationPatch impactPatch),
                    Is.True);
                Assert.That(
                    impactPatch.Kind,
                    Is.EqualTo(DeformationPatchKind.Impact));
                Assert.That(
                    impactPatch.MeshHashBefore,
                    Is.EqualTo(originalHash));
                Assert.That(
                    impactPatch.MeshHashAfter,
                    Is.EqualTo(dentHash));
                Assert.That(
                    impactPatch.ContributingImpactCount,
                    Is.EqualTo(1));
                for (int index = 1;
                     index < impactPatch.VertexCount;
                     index++)
                {
                    Assert.That(
                        impactPatch.GetVertexIndex(index),
                        Is.GreaterThan(
                            impactPatch.GetVertexIndex(index - 1)));
                }

                Assert.That(
                    environment.Clock.SetMode(
                        SimulationMode.Playback),
                    Is.True);
                for (int cycle = 0; cycle < 10; cycle++)
                {
                    Assert.That(
                        impactPatch.ApplyBackward(
                            target.Component),
                        Is.True);
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(originalHash));
                    Assert.That(
                        impactPatch.ApplyForward(
                            target.Component),
                        Is.True);
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(dentHash));
                    AssertFiniteNormals(
                        target.Component.RuntimeData.CurrentNormals);
                }

                Assert.That(
                    environment.Clock.SetMode(
                        SimulationMode.LiveRecording),
                    Is.True);
                RestoreCommandResult restore =
                    environment.Service.RestoreTarget(
                        target.Component.StableTargetId);
                Assert.That(restore.Accepted, Is.True);
                Assert.That(environment.Flush(), Is.EqualTo(1));
                ulong restoredHash =
                    target.Component.CalculateReplayMeshHash();
                Assert.That(restoredHash, Is.EqualTo(originalHash));
                Assert.That(timeline.PatchCount, Is.EqualTo(2));
                Assert.That(
                    track.TryGetPatch(
                        1,
                        out DeformationPatch restorePatch),
                    Is.True);
                Assert.That(
                    restorePatch.Kind,
                    Is.EqualTo(DeformationPatchKind.Restore));
                Assert.That(
                    environment.Clock.SetMode(
                        SimulationMode.Playback),
                    Is.True);
                Assert.That(
                    restorePatch.ApplyBackward(
                        target.Component),
                    Is.True);
                Assert.That(
                    target.Component.CalculateReplayMeshHash(),
                    Is.EqualTo(dentHash));
                Assert.That(
                    restorePatch.ApplyForward(
                        target.Component),
                    Is.True);
                Assert.That(
                    target.Component.CalculateReplayMeshHash(),
                    Is.EqualTo(originalHash));
                AssertFiniteNormals(
                    target.Component.RuntimeData.CurrentNormals);
                AssertVector3ListsExactlyEqual(
                    sourceVertices,
                    target.Source.vertices);
                environment.Service.GeometryPatchRecorded -=
                    Capture;
            }
        }

        [Test]
        public void Stage27RandomSeekIsDeterministicUsesCheckpointAndKeepsFiniteNormals()
        {
            using (var environment = new TestEnvironment(14270u))
            {
                TargetFixture target =
                    environment.CreateTarget(14701u);
                var timeline =
                    new DeformationGeometryTimeline(20d, 4);
                Assert.That(
                    timeline.BeginSession(1u, 0d),
                    Is.True);
                var patches =
                    new List<DeformationPatch>();
                void Capture(in DeformationPatchCapture capture)
                {
                    Assert.That(
                        timeline.TryAppendCapture(
                            in capture,
                            target.Component,
                            out DeformationPatch patch),
                        Is.True);
                    patches.Add(patch);
                }

                environment.Service.GeometryPatchRecorded +=
                    Capture;
                Assert.That(
                    environment.Clock.Advance(FixedTickSeconds),
                    Is.EqualTo(1));
                for (int impactIndex = 0;
                     impactIndex < 20;
                     impactIndex++)
                {
                    float x =
                        ((impactIndex % 5) - 2) * 0.24f;
                    float y =
                        (((impactIndex / 5) % 4) - 1.5f) *
                        0.24f;
                    QueueImpact(
                        environment,
                        target,
                        new Vector3(x, y, 0f),
                        0.0025f,
                        (uint)(142700 + impactIndex),
                        0.20f);
                    Assert.That(
                        environment.Clock.Advance(
                            FixedTickSeconds),
                        Is.EqualTo(1));
                }

                Assert.That(patches.Count, Is.EqualTo(20));
                Assert.That(
                    timeline.TryGetTrack(
                        target.Component.StableTargetId,
                        out DeformationGeometryTrack track),
                    Is.True);
                Assert.That(track.CheckpointCount, Is.GreaterThan(1));
                Assert.That(
                    environment.Clock.SetMode(
                        SimulationMode.Playback),
                    Is.True);
                var engine = new ReplaySeekEngine(
                    timeline,
                    environment.Service);
                Assert.That(
                    engine.CaptureLiveEnd(
                        environment.Clock.SimulationTimeSeconds),
                    Is.True);

                uint random = 0x27A11CEu;
                for (int seekIndex = 0;
                     seekIndex < 80;
                     seekIndex++)
                {
                    random ^= random << 13;
                    random ^= random >> 17;
                    random ^= random << 5;
                    int patchIndex =
                        (int)(random % (uint)patches.Count);
                    DeformationPatch expected =
                        patches[patchIndex];
                    double selectedTime =
                        expected.Timestamp.TimeSeconds +
                        0.000000001d;
                    Assert.That(
                        engine.Seek(selectedTime),
                        Is.True,
                        "seek " + seekIndex);
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(expected.MeshHashAfter),
                        "hash " + seekIndex);
                    ulong repeatHash =
                        target.Component.CalculateReplayMeshHash();
                    long noOpBefore =
                        engine.Diagnostics.NoOpSeekCount;
                    Assert.That(
                        engine.Seek(selectedTime),
                        Is.True);
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(repeatHash));
                    Assert.That(
                        engine.Diagnostics.NoOpSeekCount,
                        Is.EqualTo(noOpBefore + 1L));
                }

                for (int cycle = 0; cycle < 10; cycle++)
                {
                    Assert.That(engine.Seek(0d), Is.True);
                    ulong startHash =
                        track.BaseCheckpoint.MeshHash;
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(startHash));
                    Assert.That(
                        engine.Seek(engine.LiveEndTimeSeconds),
                        Is.True);
                    Assert.That(
                        target.Component.CalculateReplayMeshHash(),
                        Is.EqualTo(
                            patches[patches.Count - 1]
                                .MeshHashAfter));
                }

                Assert.That(
                    engine.Diagnostics.CheckpointSeekCount,
                    Is.GreaterThan(0L));
                Assert.That(
                    engine.Diagnostics.IncrementalSeekCount,
                    Is.GreaterThan(0L));
                AssertFiniteNormals(
                    target.Component.RuntimeData.CurrentNormals);
                Assert.That(
                    timeline.MemoryCounters.IsWithinBudget,
                    Is.True);
                environment.Flush();
                environment.Service.GeometryPatchRecorded -=
                    Capture;
            }
        }

        [TestCase(0.25d, 1)]
        [TestCase(0.5d, 2)]
        [TestCase(1d, 4)]
        [TestCase(2d, 8)]
        public void Stage28PlaybackRateScalesSimulationOnly(
            double speed,
            int expectedTicks)
        {
            using (var clock = new SimulationClock(0.02d, 14280u))
            {
                Assert.That(
                    clock.SetMode(SimulationMode.Playback),
                    Is.True);
                Assert.That(
                    clock.SetPlaybackSpeed(speed),
                    Is.True);
                Assert.That(clock.Advance(0.08d), Is.EqualTo(expectedTicks));
                Assert.That(
                    clock.UnscaledUiTimeSeconds,
                    Is.EqualTo(0.08d));
                Assert.That(
                    clock.SimulationTimeSeconds,
                    Is.EqualTo(expectedTicks * 0.02d)
                        .Within(0.0000000001d));
            }
        }

        private static void ApplyOneImpact(
            TestEnvironment environment,
            TargetFixture target,
            uint sourceId)
        {
            QueueImpact(environment, target, Vector3.zero, 0.04f, sourceId);
            Assert.That(environment.Clock.Advance(FixedTickSeconds), Is.EqualTo(1));
            Assert.That(target.Component.LastBatchResult.Status,
                Is.EqualTo(DeformationResultStatus.Applied));
            Assert.That(environment.Flush(), Is.EqualTo(1));
            Assert.That(target.Component.RuntimeData.IsExactOriginalState, Is.False);
        }

        private static void QueueImpact(
            TestEnvironment environment,
            TargetFixture target,
            Vector3 localPoint,
            float depthMeters,
            uint sourceId,
            float radiusMeters = 0.45f)
        {
            QueueImpact(
                environment,
                target.Component,
                target.Root.transform.TransformPoint(localPoint),
                depthMeters,
                radiusMeters,
                sourceId);
        }

        private static void QueueImpact(
            TestEnvironment environment,
            DeformableMesh target,
            Vector3 localPoint,
            float depthMeters,
            float radiusMeters,
            uint sourceId)
        {
            Vector3 worldPoint = target.transform.TransformPoint(localPoint);
            SimulationTimestamp timestamp = environment.Clock.CreateEventTimestamp();
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    worldPoint,
                    target.transform.TransformDirection(Vector3.forward),
                    radiusMeters,
                    depthMeters,
                    target.DeformationProfile.MaximumCumulativeDisplacementMeters,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    timestamp,
                    timestamp.DeterministicSeed,
                    sourceId,
                    ImpactKind.Pellet,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            Assert.That(
                target.TryQueueRequest(request, out DeformationResult result),
                Is.True,
                result.Status.ToString());
        }

        private static void AssertCapturedProgress(
            TargetFixture target,
            Vector3[] start,
            float progress)
        {
            IReadOnlyList<Vector3> original = target.Component.RuntimeData.OriginalVertices;
            IReadOnlyList<Vector3> current = target.Component.RuntimeData.CurrentVertices;
            float remaining = 1f - progress;
            for (int index = 0; index < current.Count; index++)
            {
                Vector3 expected = original[index] + (start[index] - original[index]) * remaining;
                Assert.That((current[index] - expected).sqrMagnitude,
                    Is.LessThanOrEqualTo(0.000000000001f),
                    "Captured-start progress mismatch at vertex " + index + ".");
            }
        }

        private static void AssertOriginal(TargetFixture target)
        {
            Assert.That(target.Component.RuntimeData.IsExactOriginalState, Is.True);
            Assert.That(target.Component.RuntimeData.IsDirty, Is.False);
            Assert.That(target.Component.RuntimeMesh.bounds,
                Is.EqualTo(target.Component.RuntimeData.OriginalBounds));
            AssertVector3ListsExactlyEqual(
                target.Component.RuntimeData.OriginalVertices,
                target.Component.RuntimeData.CurrentVertices);
            AssertVector3ListsExactlyEqual(
                target.Component.RuntimeData.OriginalNormals,
                target.Component.RuntimeData.CurrentNormals);
            AssertVector4ListsExactlyEqual(
                target.Component.RuntimeData.OriginalTangents,
                target.Component.RuntimeData.CurrentTangents);
        }

        private static void AssertFiniteNormals(IReadOnlyList<Vector3> normals)
        {
            for (int index = 0; index < normals.Count; index++)
            {
                Vector3 normal = normals[index];
                Assert.That(float.IsNaN(normal.x) || float.IsInfinity(normal.x), Is.False);
                Assert.That(float.IsNaN(normal.y) || float.IsInfinity(normal.y), Is.False);
                Assert.That(float.IsNaN(normal.z) || float.IsInfinity(normal.z), Is.False);
                Assert.That(normal.sqrMagnitude, Is.EqualTo(1f).Within(0.0001f));
            }
        }

        private static float MaximumDistanceFromOriginal(IRuntimeMeshDataView data)
        {
            float maximumSquared = 0f;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float squared = (data.CurrentVertices[index] - data.OriginalVertices[index]).sqrMagnitude;
                maximumSquared = Mathf.Max(maximumSquared, squared);
            }

            return Mathf.Sqrt(maximumSquared);
        }

        private static int FindClosestVertex(IRuntimeMeshDataView data, Vector3 point)
        {
            int closest = 0;
            float best = float.PositiveInfinity;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float distance = (data.OriginalVertices[index] - point).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    closest = index;
                }
            }

            return closest;
        }

        private static Vector3[] CopyVertices(IReadOnlyList<Vector3> source)
        {
            var copy = new Vector3[source.Count];
            for (int index = 0; index < copy.Length; index++)
                copy[index] = source[index];
            return copy;
        }

        private static void AssertVector3ListsExactlyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
                Assert.That(actual[index], Is.EqualTo(expected[index]), "vertex/vector " + index);
        }

        private static void AssertVector3ListsApproximatelyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual,
            float tolerance)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            float toleranceSquared = tolerance * tolerance;
            for (int index = 0; index < expected.Count; index++)
                Assert.That((actual[index] - expected[index]).sqrMagnitude,
                    Is.LessThanOrEqualTo(toleranceSquared), "vertex/vector " + index);
        }

        private static void AssertVector4ListsExactlyEqual(
            IReadOnlyList<Vector4> expected,
            IReadOnlyList<Vector4> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
                Assert.That(actual[index], Is.EqualTo(expected[index]), "tangent " + index);
        }

        private static void AssertVector4ListsApproximatelyEqual(
            IReadOnlyList<Vector4> expected,
            IReadOnlyList<Vector4> actual,
            float tolerance)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            float toleranceSquared = tolerance * tolerance;
            for (int index = 0; index < expected.Count; index++)
                Assert.That((actual[index] - expected[index]).sqrMagnitude,
                    Is.LessThanOrEqualTo(toleranceSquared), "tangent " + index);
        }

        private static bool HasAnyTangentDifference(
            IReadOnlyList<Vector4> left,
            IReadOnlyList<Vector4> right,
            float tolerance)
        {
            if (left.Count != right.Count)
                return true;
            float toleranceSquared = tolerance * tolerance;
            for (int index = 0; index < left.Count; index++)
            {
                if ((left[index] - right[index]).sqrMagnitude > toleranceSquared)
                    return true;
            }

            return false;
        }

        private static Vector4[] CalculateReferenceTangents(TargetFixture target)
        {
            Mesh reference = Object.Instantiate(target.Source);
            try
            {
                reference.vertices = CopyVertices(target.Component.RuntimeData.CurrentVertices);
                reference.normals = CopyVertices(target.Component.RuntimeData.CurrentNormals);
                reference.RecalculateTangents();
                return reference.tangents;
            }
            finally
            {
                Object.DestroyImmediate(reference);
            }
        }

        private static Mesh CreateGridMesh(int side = 5, float spacing = 0.25f)
        {
            var mesh = new Mesh { name = "Stage14_RestoreGrid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uv = new Vector2[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = y * side + x;
                    vertices[index] = new Vector3((x * spacing) - half, (y * spacing) - half, 0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                    uv[index] = new Vector2(x / (float)(side - 1), y / (float)(side - 1));
                }
            }

            var triangles = new int[(side - 1) * (side - 1) * 6];
            int output = 0;
            for (int y = 0; y < side - 1; y++)
            {
                for (int x = 0; x < side - 1; x++)
                {
                    int a = y * side + x;
                    int b = a + 1;
                    int c = a + side;
                    int d = c + 1;
                    triangles[output++] = a;
                    triangles[output++] = c;
                    triangles[output++] = b;
                    triangles[output++] = b;
                    triangles[output++] = c;
                    triangles[output++] = d;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static DeformationMeshBakeData CreateBakeData(Mesh mesh, uint targetId)
        {
            int vertexCount = mesh.vertexCount;
            var vertexToGroup = new int[vertexCount];
            var offsets = new int[vertexCount + 1];
            var groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                offsets[index] = index;
                groupVertices[index] = index;
            }

            offsets[vertexCount] = vertexCount;
            var bake = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bake.SetBakedData(
                mesh,
                "Stage14:test:" + targetId,
                0.0001f,
                ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                vertexToGroup,
                offsets,
                groupVertices);
            return bake;
        }

        private static string ProjectAbsolutePath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }

        private sealed class TestEnvironment : IDisposable
        {
            private readonly List<TargetFixture> targets = new List<TargetFixture>();
            private readonly GameObject batcherObject;
            private int frameToken = 140000;

            internal TestEnvironment(uint seed)
            {
                Clock = new SimulationClock(FixedTickSeconds, seed);
                batcherObject = new GameObject("Stage14 EditMode Mesh Batcher");
                Batcher = batcherObject.AddComponent<MeshUpdateBatcher>();
                Assert.That(Batcher.InitializeOwned(Clock), Is.True);
                Service = new TargetService(Clock);
            }

            internal SimulationClock Clock { get; }
            internal MeshUpdateBatcher Batcher { get; }
            internal TargetService Service { get; }

            internal TargetFixture CreateTarget(
                uint targetId,
                TangentQualityMode tangentPolicy = TangentQualityMode.FullReference)
            {
                TargetFixture fixture = TargetFixture.Create(
                    Clock,
                    Batcher,
                    Service,
                    targetId,
                    tangentPolicy);
                targets.Add(fixture);
                return fixture;
            }

            internal int Flush()
            {
                return Batcher.FlushPendingForTests(++frameToken);
            }

            public void Dispose()
            {
                for (int index = targets.Count - 1; index >= 0; index--)
                    targets[index].Dispose();
                targets.Clear();
                Service.Dispose();
                Object.DestroyImmediate(batcherObject);
                Clock.Dispose();
            }
        }

        private sealed class TargetFixture : IDisposable
        {
            private TargetFixture(
                GameObject root,
                Mesh source,
                DeformationMeshBakeData bake,
                MaterialImpactEffectProfile effect,
                DeformationProfile profile,
                DeformableMesh component)
            {
                Root = root;
                Source = source;
                Bake = bake;
                Effect = effect;
                Profile = profile;
                Component = component;
            }

            internal GameObject Root { get; }
            internal Mesh Source { get; }
            internal DeformationMeshBakeData Bake { get; }
            internal MaterialImpactEffectProfile Effect { get; }
            internal DeformationProfile Profile { get; }
            internal DeformableMesh Component { get; }

            internal static TargetFixture Create(
                SimulationClock clock,
                MeshUpdateBatcher batcher,
                TargetService service,
                uint targetId,
                TangentQualityMode tangentPolicy)
            {
                Mesh source = CreateGridMesh();
                DeformationMeshBakeData bake = CreateBakeData(source, targetId);
                var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effect.ConfigureForEditor(unchecked((int)targetId), Color.magenta);
                var profile = ScriptableObject.CreateInstance<DeformationProfile>();
                profile.ConfigureForEditor(
                    1f,
                    1f,
                    1f,
                    0.2f,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    1f,
                    DeformationRecoveryMode.None,
                    0f,
                    0f,
                    tangentPolicy,
                    ColliderUpdatePolicy.StaticProxy,
                    effect);
                var root = new GameObject("Stage14 Edit Target " + targetId);
                root.AddComponent<MeshFilter>().sharedMesh = source;
                root.AddComponent<MeshRenderer>();
                DeformableMesh component = root.AddComponent<DeformableMesh>();
                component.ConfigureForEditor(profile, bake, targetId);
                Assert.That(component.TryInitialize(out var failure), Is.True, failure.ToString());
                component.BindServicesForTests(clock, batcher, service);
                Assert.That(service.RegisteredTargetCount, Is.GreaterThan(0));
                return new TargetFixture(root, source, bake, effect, profile, component);
            }

            public void Dispose()
            {
                if (Root != null)
                    Root.SetActive(false);
                Component?.DisposeRuntimeMesh();
                if (Root != null)
                    Object.DestroyImmediate(Root);
                if (Bake != null)
                    Object.DestroyImmediate(Bake);
                if (Profile != null)
                    Object.DestroyImmediate(Profile);
                if (Effect != null)
                    Object.DestroyImmediate(Effect);
                if (Source != null)
                    Object.DestroyImmediate(Source);
            }
        }
    }
}
