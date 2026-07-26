using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage12BoundsColliderPlayModeTests
    {
#if UNITY_EDITOR
        private const float DefaultTimeoutSeconds = 4f;
        private const int TargetLayer = 31;

        private TestRig activeRig;
        private PhysXCookingLogCapture cookingLogCapture;

        [SetUp]
        public void SetUp()
        {
            cookingLogCapture = new PhysXCookingLogCapture();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (activeRig != null)
            {
                activeRig.DestroySceneObjects();
                yield return null;
                activeRig.DestroyAssets();
                yield return null;
            }

            string cookingFailures = cookingLogCapture != null
                ? cookingLogCapture.FormatMessages()
                : string.Empty;
            cookingLogCapture?.Dispose();
            cookingLogCapture = null;
            activeRig = null;

            Assert.That(
                cookingFailures,
                Is.Empty,
                "PhysX/MeshCollider cooking emitted warnings or errors:\n" + cookingFailures);
        }

        [UnityTest]
        public IEnumerator MaximumDeformationRemainsInsideConservativeBoundsAndCameraFrustum()
        {
            const float maximumDisplacementMeters = 0.2f;
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.StaticProxy,
                0.1f,
                maximumDisplacementMeters,
                0.35f);
            yield return null;
            AssertInitialized(activeRig);

            long impactTick = activeRig.Bootstrap.SimulationClock.TickIndex;
            for (int pelletIndex = 0; pelletIndex < 10; pelletIndex++)
            {
                SimulationTimestamp timestamp = QueuePellet(
                    activeRig,
                    Vector3.zero,
                    120100u + (uint)pelletIndex,
                    1.5f);
                Assert.That(timestamp.TickIndex, Is.EqualTo(impactTick));
            }

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount == 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "The maximum-displacement batch was not committed in one render upload.");

            Assert.That(activeRig.Deformable.LastBatchResult.RequestCount, Is.EqualTo(10));
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.ConservativeBounds));

            IReadOnlyList<Vector3> original = activeRig.Deformable.RuntimeData.OriginalVertices;
            IReadOnlyList<Vector3> current = activeRig.Deformable.RuntimeData.CurrentVertices;
            Bounds runtimeBounds = activeRig.Deformable.RuntimeMesh.bounds;
            float largestDisplacement = 0f;
            for (int vertexIndex = 0; vertexIndex < current.Count; vertexIndex++)
            {
                Assert.That(
                    runtimeBounds.Contains(current[vertexIndex]),
                    Is.True,
                    "Deformed vertex escaped RuntimeMesh.bounds at index " + vertexIndex + ".");
                largestDisplacement = Mathf.Max(
                    largestDisplacement,
                    Vector3.Distance(original[vertexIndex], current[vertexIndex]));
            }

            Assert.That(
                largestDisplacement,
                Is.EqualTo(maximumDisplacementMeters).Within(0.0001f),
                "The test did not actually reach the profile displacement ceiling.");

            Camera camera = activeRig.CreateCamera();
            Plane[] frustumPlanes = GeometryUtility.CalculateFrustumPlanes(camera);
            Assert.That(
                GeometryUtility.TestPlanesAABB(frustumPlanes, activeRig.Renderer.bounds),
                Is.True,
                "A maximally deformed target was rejected by the camera frustum.");
        }

        [UnityTest]
        public IEnumerator TenSameTickPelletsProduceExactlyOneThrottledRecook()
        {
            const float syncIntervalSeconds = 1f;
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.ThrottledMeshCollider,
                syncIntervalSeconds,
                0.12f,
                0f);
            yield return null;
            AssertInitialized(activeRig);
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);

            long impactTick = activeRig.Bootstrap.SimulationClock.TickIndex;
            for (int pelletIndex = 0; pelletIndex < 10; pelletIndex++)
            {
                float x = ((pelletIndex % 5) - 2) * 0.06f;
                float y = ((pelletIndex / 5) - 0.5f) * 0.08f;
                SimulationTimestamp timestamp = QueuePellet(
                    activeRig,
                    new Vector3(x, y, 0f),
                    120200u + (uint)pelletIndex,
                    0.75f);
                Assert.That(timestamp.TickIndex, Is.EqualTo(impactTick));
            }

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount == 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "The throttled burst was not committed before its debounce window.");
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.Zero,
                "ThrottledMeshCollider behaved like ImmediateReference before its interval.");
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.True);

            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The throttled collider never synchronized.");

            Assert.That(activeRig.Deformable.LastBatchResult.RequestCount, Is.EqualTo(10));
            Assert.That(activeRig.Deformable.CompletedUploadCount, Is.EqualTo(1L));
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(1L));
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.False);
            Assert.That(activeRig.Deformable.RuntimeMeshCollider.sharedMesh,
                Is.SameAs(activeRig.Deformable.RuntimeColliderMesh));
            Assert.That(activeRig.Deformable.LastColliderSyncTimeSeconds, Is.GreaterThanOrEqualTo(0d));

            yield return WaitForRealtimeDuration(syncIntervalSeconds * 1.5f);
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(1L),
                "A clean throttled collider recooked again without new deformation.");
        }

        [UnityTest]
        public IEnumerator AHitAfterThrottledSyncRaycastsAndProducesASecondRecook()
        {
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.ThrottledMeshCollider,
                0.05f,
                0.12f,
                0f);
            yield return null;
            AssertInitialized(activeRig);

            Assert.That(TryRaycastTarget(activeRig, out RaycastHit baselineHit), Is.True);
            Assert.That(baselineHit.collider, Is.SameAs(activeRig.DynamicMeshCollider));
            QueuePellet(activeRig, Vector3.zero, 120300u, 0.75f);
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The first throttled collider synchronization did not occur.");
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(1L));
            double firstSyncTime = activeRig.Deformable.LastColliderSyncTimeSeconds;

            Assert.That(TryRaycastTarget(activeRig, out RaycastHit firstHit), Is.True);
            Assert.That(firstHit.collider, Is.SameAs(activeRig.DynamicMeshCollider));
            Assert.That(
                firstHit.distance,
                Is.GreaterThan(baselineHit.distance + 0.01f),
                "The PhysX hit surface did not move with the synchronized deformation.");
            Assert.That(
                firstHit.point.z,
                Is.GreaterThan(baselineHit.point.z + 0.01f),
                "The recook counter advanced without an observable collider-shape change.");
            AssertVectorArraysExactlyEqual(
                activeRig.Deformable.RuntimeData.CurrentVertices,
                activeRig.Deformable.RuntimeColliderMesh.vertices);
            Vector3 incomingDirection = -firstHit.normal;
            QueuePelletWorld(
                activeRig,
                firstHit.point,
                firstHit.normal,
                incomingDirection,
                120301u,
                0.65f);

            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 2L,
                DefaultTimeoutSeconds,
                "A repeated hit after the first throttled sync did not produce a second sync.");

            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(2L));
            Assert.That(activeRig.Deformable.LastBatchResult.RequestCount, Is.EqualTo(1));
            Assert.That(activeRig.Deformable.LastColliderSyncTimeSeconds, Is.GreaterThan(firstSyncTime));
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(TryRaycastTarget(activeRig, out RaycastHit secondHit), Is.True);
            Assert.That(secondHit.collider, Is.SameAs(activeRig.DynamicMeshCollider));
        }

        [UnityTest]
        public IEnumerator StaticProxyIsExplicitStableAndExposesVisualColliderDivergence()
        {
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.StaticProxy,
                0.1f,
                0.12f,
                0f);
            yield return null;
            AssertInitialized(activeRig);

            Assert.That(activeRig.Deformable.ColliderPolicy, Is.EqualTo(ColliderUpdatePolicy.StaticProxy));
            Assert.That(activeRig.StaticProxy, Is.Not.Null);
            Assert.That(activeRig.DynamicMeshCollider, Is.Null);
            Assert.That(activeRig.Deformable.RuntimeMeshCollider, Is.Null);
            Assert.That(activeRig.Deformable.RuntimeColliderMesh, Is.Null);
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);
            Assert.That(activeRig.Deformable.LastColliderSyncTimeSeconds, Is.EqualTo(-1d));

            Vector3 originalProxyCenter = activeRig.StaticProxy.center;
            Vector3 originalProxySize = activeRig.StaticProxy.size;
            Bounds originalProxyBounds = activeRig.StaticProxy.bounds;
            QueuePellet(activeRig, Vector3.zero, 120400u, 0.75f);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount == 1L &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "StaticProxy visual deformation was not uploaded.");

            Assert.That(
                HasAnyDifference(
                    activeRig.Deformable.RuntimeData.OriginalVertices,
                    activeRig.Deformable.RuntimeData.CurrentVertices),
                Is.True);
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.False);
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);

            yield return WaitForRealtimeDuration(0.2f);
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);
            Assert.That(activeRig.StaticProxy.center, Is.EqualTo(originalProxyCenter));
            Assert.That(activeRig.StaticProxy.size, Is.EqualTo(originalProxySize));
            Assert.That(activeRig.StaticProxy.bounds, Is.EqualTo(originalProxyBounds));
            Assert.That(TryRaycastTarget(activeRig, out RaycastHit proxyHit), Is.True);
            Assert.That(proxyHit.collider, Is.SameAs(activeRig.StaticProxy));

            SimulationClockStatusView statusView = activeRig.CreateStatusView();
            yield return WaitForCondition(
                () => statusView.StatusText.Contains("StaticProxy/INTENTIONAL"),
                DefaultTimeoutSeconds,
                "Development diagnostics did not expose intentional StaticProxy divergence.");
            Assert.That(statusView.StatusText, Does.Contain("DIRTY True"));
            Assert.That(statusView.StatusText, Does.Contain("SYNC Never"));
            Assert.That(statusView.StatusText, Does.Contain("RECOOK 0/0"));
        }

        [UnityTest]
        public IEnumerator ResetRestoresExactGeometryBoundsAndForcesColliderSync()
        {
            const float syncIntervalSeconds = 1f;
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.ThrottledMeshCollider,
                syncIntervalSeconds,
                0.12f,
                0.15f);
            yield return null;
            AssertInitialized(activeRig);

            QueuePellet(activeRig, Vector3.zero, 120500u, 0.8f);
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The pre-reset deformation never reached the collider.");
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(1L));
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.ConservativeBounds));

            double firstSyncTime = activeRig.Deformable.LastColliderSyncTimeSeconds;
            long uploadCountBeforeReset = activeRig.Deformable.CompletedUploadCount;
            Assert.That(activeRig.Deformable.ResetDeformation(), Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.IsResetPending, Is.True);
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.True);

            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 2L &&
                      activeRig.Deformable.CompletedUploadCount > uploadCountBeforeReset &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "Reset did not commit original geometry and force one post-upload collider sync.");

            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(2L));
            Assert.That(
                activeRig.Deformable.LastColliderSyncTimeSeconds - firstSyncTime,
                Is.LessThan(syncIntervalSeconds),
                "Reset waited for the throttle interval instead of forcing synchronization.");
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.RuntimeColliderMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            AssertVectorArraysExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeData.CurrentVertices);
            AssertVectorArraysExactlyEqual(
                activeRig.OriginalNormals,
                activeRig.Deformable.RuntimeData.CurrentNormals);
            AssertVectorArraysExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeMesh.vertices);
            AssertVectorArraysExactlyEqual(
                activeRig.OriginalNormals,
                activeRig.Deformable.RuntimeMesh.normals);
            AssertVectorArraysExactlyEqual(
                activeRig.OriginalVertices,
                activeRig.Deformable.RuntimeColliderMesh.vertices);
            Assert.That(TryRaycastTarget(activeRig, out RaycastHit resetHit), Is.True);
            Assert.That(resetHit.collider, Is.SameAs(activeRig.DynamicMeshCollider));

            long resetUploadCount = activeRig.Deformable.CompletedUploadCount;
            QueuePellet(activeRig, Vector3.zero, 120501u, 0.8f);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount > resetUploadCount &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "The first impact after reset was not uploaded.");
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.ConservativeBounds));
        }

        [UnityTest]
        public IEnumerator OnDeformationEndWaitsForBoundaryAndCoalescesOneRecook()
        {
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.OnDeformationEnd,
                0.1f,
                0.12f,
                0f);
            yield return null;
            AssertInitialized(activeRig);

            long impactTick = activeRig.Bootstrap.SimulationClock.TickIndex;
            for (int pelletIndex = 0; pelletIndex < 10; pelletIndex++)
            {
                SimulationTimestamp timestamp = QueuePellet(
                    activeRig,
                    new Vector3((pelletIndex - 4.5f) * 0.025f, 0f, 0f),
                    120600u + (uint)pelletIndex,
                    0.75f);
                Assert.That(timestamp.TickIndex, Is.EqualTo(impactTick));
            }

            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount == 1L &&
                      activeRig.Deformable.IsColliderDirty &&
                      !activeRig.Deformable.RuntimeData.IsDirty,
                DefaultTimeoutSeconds,
                "OnDeformationEnd geometry did not become dirty before its boundary.");
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.Zero);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.True);
            yield return WaitForRealtimeDuration(0.2f);
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.Zero,
                "OnDeformationEnd synchronized without an explicit boundary.");
            Assert.That(
                activeRig.Deformable.NotifyDeformationEnd(),
                Is.True,
                "The post-upload deformation-end boundary was not accepted.");

            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The bounded OnDeformationEnd batch did not synchronize its collider.");

            Assert.That(activeRig.Deformable.LastBatchResult.RequestCount, Is.EqualTo(10));
            Assert.That(activeRig.Deformable.CompletedUploadCount, Is.EqualTo(1L));
            Assert.That(activeRig.Deformable.ColliderRecookCount, Is.EqualTo(1L));
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(activeRig.Deformable.IsColliderSyncPending, Is.False);

            yield return WaitForRealtimeDuration(0.2f);
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(1L),
                "OnDeformationEnd recooked more than once for one latched batch.");
        }

        [UnityTest]
        public IEnumerator Stage14TargetServiceRestoreSynchronizesExactMeshBoundsAndDynamicCollider()
        {
            const float syncIntervalSeconds = 0.2f;
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.ThrottledMeshCollider,
                syncIntervalSeconds,
                0.12f,
                0.15f);
            yield return null;
            AssertInitialized(activeRig);
            Assert.That(activeRig.Bootstrap.TargetService, Is.Not.Null);
            Assert.That(activeRig.Bootstrap.TargetService.RegisteredTargetCount,
                Is.GreaterThanOrEqualTo(1));
            Assert.That(activeRig.DynamicMeshCollider.attachedRigidbody, Is.Null);

            Vector3[] sourceVertices = activeRig.SourceMesh.vertices;
            Vector3[] sourceNormals = activeRig.SourceMesh.normals;
            QueuePellet(activeRig, Vector3.zero, 121400u, 0.8f);
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The Stage 14 restore fixture did not first synchronize its deformation.");
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.False);
            Assert.That(activeRig.Deformable.CurrentDeformationStatistics.IsEmpty, Is.False);

            long immediateRecooksBefore = activeRig.Deformable.ColliderRecookCount;
            long immediateUploadsBefore = activeRig.Deformable.CompletedUploadCount;
            RestoreCommandResult immediate = activeRig.Bootstrap.TargetService.RestoreTarget(
                activeRig.Deformable.StableTargetId);
            Assert.That(immediate.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
            Assert.That(activeRig.Deformable.IsRestoreActive, Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.IsResetPending, Is.True);
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);

            yield return WaitForCondition(
                () => !activeRig.Deformable.IsRestoreActive &&
                      activeRig.Deformable.ColliderRecookCount > immediateRecooksBefore &&
                      activeRig.Deformable.CompletedUploadCount > immediateUploadsBefore,
                DefaultTimeoutSeconds,
                "Immediate TargetService restore did not reach exact render/collider synchronization.");

            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(immediateRecooksBefore + 1L),
                "Immediate restore performed more than one forced collider recook.");
            Assert.That(activeRig.Deformable.LastRestoreEvent.Outcome,
                Is.EqualTo(RestoreOutcome.Completed));
            Assert.That(activeRig.Deformable.CurrentDeformationStatistics.IsEmpty, Is.True);
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.RuntimeColliderMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            AssertVectorArraysExactlyEqual(
                activeRig.Deformable.RuntimeData.OriginalVertices,
                activeRig.Deformable.RuntimeData.CurrentVertices);
            AssertVectorArraysExactlyEqual(
                activeRig.Deformable.RuntimeData.OriginalNormals,
                activeRig.Deformable.RuntimeData.CurrentNormals);
            AssertVectorArraysExactlyEqual(
                activeRig.Deformable.RuntimeData.OriginalVertices,
                activeRig.Deformable.RuntimeColliderMesh.vertices);

            QueuePellet(activeRig, new Vector3(0.12f, 0f, 0f), 121401u, 0.7f);
            long postImmediateRecooks = activeRig.Deformable.ColliderRecookCount;
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount > postImmediateRecooks,
                DefaultTimeoutSeconds,
                "The deformation before smooth restore never reached the collider.");

            long smoothRecooksBefore = activeRig.Deformable.ColliderRecookCount;
            long smoothUploadsBefore = activeRig.Deformable.CompletedUploadCount;
            RestoreOptions smoothOptions = RestoreOptions.SmoothForDuration(0.08d);
            RestoreCommandResult smooth = activeRig.Bootstrap.TargetService.RestoreTarget(
                activeRig.Deformable.StableTargetId,
                in smoothOptions);
            Assert.That(smooth.Status, Is.EqualTo(RestoreCommandStatus.Accepted));
            Assert.That(activeRig.Deformable.IsSmoothRestoreAnimating, Is.True);

            yield return WaitForCondition(
                () => !activeRig.Deformable.IsRestoreActive &&
                      activeRig.Deformable.ColliderRecookCount > smoothRecooksBefore &&
                      activeRig.Deformable.CompletedUploadCount > smoothUploadsBefore,
                DefaultTimeoutSeconds,
                "Smooth TargetService restore did not finish its exact collider-synchronized sample.");

            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(smoothRecooksBefore + 1L),
                "Short throttled smooth restore recooked before its one forced terminal sync.");
            Assert.That(activeRig.Deformable.RestoreNormalizedProgress, Is.EqualTo(1f));
            Assert.That(activeRig.Deformable.RuntimeData.IsExactOriginalState, Is.True);
            Assert.That(activeRig.Deformable.RuntimeData.HasPendingNormalSolve, Is.False);
            Assert.That(activeRig.Deformable.RuntimeMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            Assert.That(activeRig.Deformable.RuntimeColliderMesh.bounds,
                Is.EqualTo(activeRig.Deformable.RuntimeData.OriginalBounds));
            AssertVectorArraysExactlyEqual(sourceVertices, activeRig.SourceMesh.vertices);
            AssertVectorArraysExactlyEqual(sourceNormals, activeRig.SourceMesh.normals);
            Assert.That(activeRig.Filter.sharedMesh, Is.SameAs(activeRig.Deformable.RuntimeMesh));
            Assert.That(activeRig.SourceMesh, Is.Not.SameAs(activeRig.Deformable.RuntimeMesh));
        }

        [UnityTest]
        public IEnumerator Stage27ScrubGeometryUploadsCoalesceColliderWorkUntilRelease()
        {
            activeRig = TestRig.Create(
                ColliderUpdatePolicy.ImmediateReference,
                0.1f,
                0.2f,
                0.35f);
            yield return null;
            AssertInitialized(activeRig);

            var timeline = new DeformationGeometryTimeline(20d, 4);
            Assert.That(timeline.BeginSession(12701u, 0d), Is.True);
            void Capture(in DeformationPatchCapture capture)
            {
                Assert.That(
                    timeline.TryAppendCapture(
                        in capture,
                        activeRig.Deformable,
                        out _),
                    Is.True);
            }

            activeRig.Deformable.GeometryPatchCommitted += Capture;
            QueuePellet(activeRig, Vector3.zero, 127010u, 0.75f);
            yield return WaitForCondition(
                () => activeRig.Deformable.CompletedUploadCount >= 1L &&
                      activeRig.Deformable.ColliderRecookCount >= 1L,
                DefaultTimeoutSeconds,
                "The factual dent did not reach both the render mesh and reference collider.");

            Assert.That(timeline.PatchCount, Is.EqualTo(1));
            Assert.That(
                timeline.TryGetTrack(
                    activeRig.Deformable.StableTargetId,
                    out DeformationGeometryTrack track),
                Is.True);
            Assert.That(
                track.TryGetPatch(0, out DeformationPatch patch),
                Is.True);
            Assert.That(
                activeRig.Bootstrap.SimulationClock.SetMode(
                    SimulationMode.Playback),
                Is.True);

            MeshUpdateBatcher batcher =
                activeRig.Bootstrap.MeshUpdateBatcher;
            long recooksBeforeScrub =
                activeRig.Deformable.ColliderRecookCount;
            long uploadsBeforeScrub =
                activeRig.Deformable.CompletedUploadCount;
            long releasesBefore =
                batcher.ColliderDeferralReleaseCount;
            batcher.SetColliderWorkDeferred(true);

            for (int cycle = 0; cycle < 5; cycle++)
            {
                Assert.That(
                    patch.ApplyBackward(activeRig.Deformable),
                    Is.True);
                yield return null;
                Assert.That(
                    patch.ApplyForward(activeRig.Deformable),
                    Is.True);
                yield return null;
            }

            Assert.That(
                activeRig.Deformable.CompletedUploadCount,
                Is.GreaterThanOrEqualTo(uploadsBeforeScrub + 10L),
                "Scrubbing must keep render geometry responsive.");
            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(recooksBeforeScrub),
                "No per-Slider-event MeshCollider work is allowed while scrubbing.");
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.True);
            Assert.That(
                activeRig.Deformable.ColliderSyncedGeneration,
                Is.LessThan(activeRig.Deformable.GeometryGeneration));

            batcher.SetColliderWorkDeferred(false);
            yield return WaitForCondition(
                () => activeRig.Deformable.ColliderRecookCount >
                      recooksBeforeScrub,
                DefaultTimeoutSeconds,
                "Releasing scrub did not perform the one deferred collider synchronization.");

            Assert.That(
                activeRig.Deformable.ColliderRecookCount,
                Is.EqualTo(recooksBeforeScrub + 1L));
            Assert.That(
                batcher.ColliderDeferralReleaseCount,
                Is.EqualTo(releasesBefore + 1L));
            Assert.That(activeRig.Deformable.IsColliderDirty, Is.False);
            Assert.That(
                activeRig.Deformable.ColliderSyncedGeneration,
                Is.EqualTo(activeRig.Deformable.GeometryGeneration));
            Assert.That(
                activeRig.Deformable.RuntimeMeshCollider.sharedMesh,
                Is.SameAs(activeRig.Deformable.RuntimeColliderMesh));
            Assert.That(
                activeRig.Bootstrap.SimulationClock.SetMode(
                    SimulationMode.LiveRecording),
                Is.True);
            activeRig.Deformable.GeometryPatchCommitted -= Capture;
        }

        private static void AssertInitialized(TestRig rig)
        {
            Assert.That(rig.Bootstrap, Is.Not.Null);
            Assert.That(rig.Bootstrap.SimulationClock, Is.Not.Null);
            Assert.That(rig.Bootstrap.MeshUpdateBatcher, Is.Not.Null);
            Assert.That(rig.Deformable.IsInitialized, Is.True, rig.Deformable.InitializationFailure.ToString());
            Assert.That(rig.Deformable.SourceMesh, Is.SameAs(rig.SourceMesh));
            Assert.That(rig.Deformable.RuntimeMesh, Is.Not.SameAs(rig.SourceMesh));
            Assert.That(rig.Filter.sharedMesh, Is.SameAs(rig.Deformable.RuntimeMesh));
            if (rig.Deformable.ColliderPolicy == ColliderUpdatePolicy.StaticProxy)
            {
                Assert.That(rig.Deformable.RuntimeMeshCollider, Is.Null);
                return;
            }

            Assert.That(rig.DynamicMeshCollider, Is.Not.Null);
            Assert.That(rig.DynamicMeshCollider.attachedRigidbody, Is.Null);
            Assert.That(rig.Deformable.RuntimeMeshCollider, Is.SameAs(rig.DynamicMeshCollider));
            Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.Null);
            Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.SameAs(rig.Deformable.RuntimeMesh));
            Assert.That(rig.Deformable.RuntimeColliderMesh, Is.Not.SameAs(rig.SourceMesh));
        }

        private static SimulationTimestamp QueuePellet(
            TestRig rig,
            Vector3 localPoint,
            uint sourceId,
            float requestedRadiusMeters)
        {
            Transform target = rig.TargetObject.transform;
            return QueuePelletWorld(
                rig,
                target.TransformPoint(localPoint),
                target.TransformDirection(Vector3.back),
                target.TransformDirection(Vector3.forward),
                sourceId,
                requestedRadiusMeters);
        }

        private static SimulationTimestamp QueuePelletWorld(
            TestRig rig,
            Vector3 worldPoint,
            Vector3 surfaceNormal,
            Vector3 incomingDirection,
            uint sourceId,
            float requestedRadiusMeters)
        {
            surfaceNormal.Normalize();
            incomingDirection.Normalize();
            SimulationTimestamp timestamp = rig.Bootstrap.SimulationClock.CreateEventTimestamp();
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Pellet,
                    worldPoint,
                    surfaceNormal,
                    incomingDirection,
                    incomingDirection * 50f,
                    10000f,
                    requestedRadiusMeters,
                    timestamp,
                    sourceId,
                    out ImpactData impact,
                    out ImpactValidationError impactErrors),
                Is.True,
                impactErrors.ToString());
            Assert.That(
                rig.Deformable.TryQueueImpact(impact, out DeformationResult queueResult),
                Is.True,
                queueResult.Status.ToString());
            return timestamp;
        }

        private static bool TryRaycastTarget(TestRig rig, out RaycastHit hit)
        {
            Physics.SyncTransforms();
            Transform target = rig.TargetObject.transform;
            var ray = new Ray(
                target.TransformPoint(new Vector3(0f, 0f, -2f)),
                target.TransformDirection(Vector3.forward));
            return Physics.Raycast(
                ray,
                out hit,
                4f,
                1 << TargetLayer,
                QueryTriggerInteraction.Ignore);
        }

        private static IEnumerator WaitForCondition(
            Func<bool> condition,
            float timeoutSeconds,
            string failureMessage)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, failureMessage);
        }

        private static IEnumerator WaitForRealtimeDuration(float durationSeconds)
        {
            float deadline = Time.realtimeSinceStartup + durationSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }

        private static Mesh CreateGridMesh()
        {
            const int side = 7;
            const float spacing = 0.2f;
            var mesh = new Mesh { name = "Stage12_PlayModeGrid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = (y * side) + x;
                    vertices[index] = new Vector3((x * spacing) - half, (y * spacing) - half, 0f);
                    normals[index] = Vector3.back;
                    tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                }
            }

            var triangles = new int[(side - 1) * (side - 1) * 6];
            int output = 0;
            for (int y = 0; y < side - 1; y++)
            {
                for (int x = 0; x < side - 1; x++)
                {
                    int a = (y * side) + x;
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
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateOneVertexGroups(
            int vertexCount,
            out int[] vertexToGroup,
            out int[] groupOffsets,
            out int[] groupVertices)
        {
            vertexToGroup = new int[vertexCount];
            groupOffsets = new int[vertexCount + 1];
            groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                groupOffsets[index] = index;
                groupVertices[index] = index;
            }

            groupOffsets[vertexCount] = vertexCount;
        }

        private static string ComputeGeometryFingerprint(Mesh mesh)
        {
            byte[] serializedGeometry;
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
                {
                    writer.Write("ImpactLab.Geometry.v1");
                    Vector3[] vertices = mesh.vertices;
                    writer.Write(vertices.Length);
                    for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
                    {
                        writer.Write(vertices[vertexIndex].x);
                        writer.Write(vertices[vertexIndex].y);
                        writer.Write(vertices[vertexIndex].z);
                    }

                    writer.Write(mesh.subMeshCount);
                    for (int submeshIndex = 0; submeshIndex < mesh.subMeshCount; submeshIndex++)
                    {
                        writer.Write((int)mesh.GetTopology(submeshIndex));
                        int[] indices = mesh.GetIndices(submeshIndex, true);
                        writer.Write(indices.Length);
                        for (int index = 0; index < indices.Length; index++)
                        {
                            writer.Write(indices[index]);
                        }
                    }

                    writer.Flush();
                    serializedGeometry = memory.ToArray();
                }
            }

            byte[] digest;
            using (SHA256 sha256 = SHA256.Create())
            {
                digest = sha256.ComputeHash(serializedGeometry);
            }

            var builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
            {
                builder.Append(digest[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static bool HasAnyDifference(
            IReadOnlyList<Vector3> left,
            IReadOnlyList<Vector3> right)
        {
            if (left.Count != right.Count)
            {
                return true;
            }

            for (int index = 0; index < left.Count; index++)
            {
                if (left[index] != right[index])
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertVectorArraysExactlyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Vertex " + index);
            }
        }

        private sealed class TestRig
        {
            private TestRig()
            {
            }

            public GameObject BootstrapObject { get; private set; }
            public bool OwnsBootstrap { get; private set; }
            public ServiceBootstrap Bootstrap { get; private set; }
            public GameObject TargetObject { get; private set; }
            public Mesh SourceMesh { get; private set; }
            public Vector3[] OriginalVertices { get; private set; }
            public Vector3[] OriginalNormals { get; private set; }
            public DeformationMeshBakeData BakeData { get; private set; }
            public MaterialImpactEffectProfile EffectProfile { get; private set; }
            public DeformationProfile Profile { get; private set; }
            public MeshFilter Filter { get; private set; }
            public MeshRenderer Renderer { get; private set; }
            public MeshCollider DynamicMeshCollider { get; private set; }
            public BoxCollider StaticProxy { get; private set; }
            public DeformableMesh Deformable { get; private set; }
            public GameObject CameraObject { get; private set; }
            public GameObject StatusViewObject { get; private set; }

            public static TestRig Create(
                ColliderUpdatePolicy policy,
                float colliderSyncIntervalSeconds,
                float maximumDisplacementMeters,
                float rimStrength)
            {
                var rig = new TestRig();
                rig.Bootstrap = ServiceBootstrap.Instance;
                if (rig.Bootstrap == null)
                {
                    rig.BootstrapObject = new GameObject("Stage12 PlayMode Bootstrap");
                    rig.Bootstrap = rig.BootstrapObject.AddComponent<ServiceBootstrap>();
                    rig.OwnsBootstrap = true;
                }

                rig.SourceMesh = CreateGridMesh();
                rig.OriginalVertices = rig.SourceMesh.vertices;
                rig.OriginalNormals = rig.SourceMesh.normals;
                CreateOneVertexGroups(
                    rig.SourceMesh.vertexCount,
                    out int[] vertexToGroup,
                    out int[] groupOffsets,
                    out int[] groupVertices);
                rig.BakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                rig.BakeData.SetBakedData(
                    rig.SourceMesh,
                    "Stage12:playmode:" + policy,
                    0.0001f,
                    ComputeGeometryFingerprint(rig.SourceMesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);

                rig.EffectProfile = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                rig.EffectProfile.ConfigureForEditor(12120 + (int)policy, Color.magenta);
                rig.Profile = ScriptableObject.CreateInstance<DeformationProfile>();
                rig.Profile.ConfigureForEditor(
                    1f,
                    1f,
                    4f,
                    maximumDisplacementMeters,
                    DeformationFalloffMode.SmoothStep,
                    rimStrength,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    1f,
                    DeformationRecoveryMode.None,
                    0f,
                    0f,
                    TangentQualityMode.Off,
                    policy,
                    rig.EffectProfile,
                    colliderSyncIntervalSeconds);

                rig.TargetObject = new GameObject("Stage12 " + policy + " Target");
                rig.TargetObject.layer = TargetLayer;
                rig.TargetObject.SetActive(false);
                rig.Filter = rig.TargetObject.AddComponent<MeshFilter>();
                rig.Filter.sharedMesh = rig.SourceMesh;
                rig.Renderer = rig.TargetObject.AddComponent<MeshRenderer>();
                if (policy == ColliderUpdatePolicy.StaticProxy)
                {
                    rig.StaticProxy = rig.TargetObject.AddComponent<BoxCollider>();
                    rig.StaticProxy.center = rig.SourceMesh.bounds.center;
                    rig.StaticProxy.size = new Vector3(
                        rig.SourceMesh.bounds.size.x,
                        rig.SourceMesh.bounds.size.y,
                        0.1f);
                }
                else
                {
                    rig.DynamicMeshCollider = rig.TargetObject.AddComponent<MeshCollider>();
                    rig.DynamicMeshCollider.sharedMesh = rig.SourceMesh;
                }

                rig.Deformable = rig.TargetObject.AddComponent<DeformableMesh>();
                rig.Deformable.ConfigureForEditor(
                    rig.Profile,
                    rig.BakeData,
                    12000u + (uint)policy);
                rig.TargetObject.SetActive(true);
                return rig;
            }

            public Camera CreateCamera()
            {
                CameraObject = new GameObject("Stage12 Bounds Camera");
                Camera camera = CameraObject.AddComponent<Camera>();
                camera.transform.position = new Vector3(0f, 0f, -3f);
                camera.transform.rotation = Quaternion.identity;
                camera.orthographic = true;
                camera.orthographicSize = 1.5f;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 10f;
                camera.cullingMask = 1 << TargetLayer;
                return camera;
            }

            public SimulationClockStatusView CreateStatusView()
            {
                StatusViewObject = new GameObject("Stage12 Collider Diagnostics");
                return StatusViewObject.AddComponent<SimulationClockStatusView>();
            }

            public void DestroySceneObjects()
            {
                if (StatusViewObject != null)
                {
                    UnityEngine.Object.Destroy(StatusViewObject);
                }

                if (CameraObject != null)
                {
                    UnityEngine.Object.Destroy(CameraObject);
                }

                if (TargetObject != null)
                {
                    UnityEngine.Object.Destroy(TargetObject);
                }

                if (OwnsBootstrap && BootstrapObject != null)
                {
                    UnityEngine.Object.Destroy(BootstrapObject);
                }
            }

            public void DestroyAssets()
            {
                if (BakeData != null)
                {
                    UnityEngine.Object.Destroy(BakeData);
                }

                if (Profile != null)
                {
                    UnityEngine.Object.Destroy(Profile);
                }

                if (EffectProfile != null)
                {
                    UnityEngine.Object.Destroy(EffectProfile);
                }

                if (SourceMesh != null)
                {
                    UnityEngine.Object.Destroy(SourceMesh);
                }
            }
        }

        private sealed class PhysXCookingLogCapture : IDisposable
        {
            private readonly List<string> messages = new List<string>();

            public PhysXCookingLogCapture()
            {
                Application.logMessageReceived += HandleLog;
            }

            public string FormatMessages()
            {
                if (messages.Count == 0)
                {
                    return string.Empty;
                }

                var builder = new StringBuilder();
                for (int index = 0; index < messages.Count; index++)
                {
                    if (index > 0)
                    {
                        builder.AppendLine();
                    }

                    builder.Append(messages[index]);
                }

                return builder.ToString();
            }

            public void Dispose()
            {
                Application.logMessageReceived -= HandleLog;
            }

            private void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type != LogType.Warning &&
                    type != LogType.Error &&
                    type != LogType.Assert &&
                    type != LogType.Exception)
                {
                    return;
                }

                if (Contains(condition, "PhysX") ||
                    Contains(condition, "MeshCollider") ||
                    Contains(condition, "mesh collider") ||
                    Contains(condition, "cooking") ||
                    Contains(condition, "cook convex") ||
                    Contains(condition, "failed to create convex mesh"))
                {
                    messages.Add(type + ": " + condition);
                }
            }

            private static bool Contains(string value, string fragment)
            {
                return !string.IsNullOrEmpty(value) &&
                       value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
#endif
    }
}
