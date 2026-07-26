using System;
using System.IO;
using System.Security.Cryptography;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage10DeformableMeshTests
    {
        private const string GatePrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab";
        private const string GeneratedGateMeshPath =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes/WoodenGate/" +
            "SM_TGT_WoodenGate_DeformableShell.asset";

        private static readonly string[] TargetPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly string[] ProfilePaths =
        {
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Wood_Anisotropic.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Basalt_RigidNoisy.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Steel_WidePlastic.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Concrete_Granular.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset"
        };

        [Test]
        public void TwoInstancesOfOneProductionPrefabOwnIndependentRuntimeMeshes()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedGateMeshPath);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(source, Is.Not.Null);
            Vector3[] sourceBefore = source.vertices;

            GameObject first = Object.Instantiate(prefab);
            GameObject second = Object.Instantiate(prefab);
            try
            {
                DeformableMesh firstDeformable = first.GetComponentInChildren<DeformableMesh>(true);
                DeformableMesh secondDeformable = second.GetComponentInChildren<DeformableMesh>(true);
                Assert.That(firstDeformable.TryInitialize(out var firstFailure), Is.True, firstFailure.ToString());
                Assert.That(secondDeformable.TryInitialize(out var secondFailure), Is.True, secondFailure.ToString());
                Assert.That(firstDeformable.SourceMesh, Is.SameAs(source));
                Assert.That(secondDeformable.SourceMesh, Is.SameAs(source));
                Assert.That(firstDeformable.RuntimeMesh, Is.Not.SameAs(source));
                Assert.That(secondDeformable.RuntimeMesh, Is.Not.SameAs(source));
                Assert.That(firstDeformable.RuntimeMesh, Is.Not.SameAs(secondDeformable.RuntimeMesh));

                int centerCandidate = FindClosestVertex(
                    firstDeformable.RuntimeData,
                    firstDeformable.RuntimeData.OriginalBounds.center);
                Vector3 localPoint = firstDeformable.RuntimeData.GetOriginalVertex(centerCandidate);
                DeformationRequest request = CreateRawRequest(
                    firstDeformable.transform.TransformPoint(localPoint),
                    firstDeformable.transform.TransformDirection(Vector3.forward),
                    0.12f,
                    0.002f,
                    firstDeformable.DeformationProfile.MaximumCumulativeDisplacementMeters,
                    sequence: 1UL);
                Assert.That(firstDeformable.TryQueueRequest(request, out _), Is.True);
                DeformationResult result = firstDeformable.ProcessPendingThroughTick(0L);
                Assert.That(result.AffectedVertexCount, Is.GreaterThan(0));
                Assert.That(
                    firstDeformable.RuntimeData.GetCurrentVertex(centerCandidate),
                    Is.Not.EqualTo(firstDeformable.RuntimeData.GetOriginalVertex(centerCandidate)));
                AssertVectorArraysExactlyEqual(
                    secondDeformable.RuntimeData.OriginalVertices,
                    secondDeformable.RuntimeData.CurrentVertices);
                AssertVectorArraysExactlyEqual(sourceBefore, source.vertices);

                Mesh firstOwnedMesh = firstDeformable.RuntimeMesh;
                firstDeformable.DisposeRuntimeMesh();
                Object.DestroyImmediate(first);
                first = null;
                Assert.That(firstOwnedMesh == null, Is.True, "Owned runtime Mesh was not released.");
                Assert.That(secondDeformable.RuntimeMesh, Is.Not.Null);
                Assert.That(source, Is.Not.Null);
            }
            finally
            {
                if (first != null)
                    Object.DestroyImmediate(first);
                if (second != null)
                    Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void RotatedTranslatedTargetTransformsImpactPointAndDirectionCorrectly()
        {
            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                fixture.Root.transform.position = new Vector3(3f, -2f, 4f);
                fixture.Root.transform.rotation = Quaternion.Euler(21f, 47f, -13f);
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());

                int center = fixture.CenterVertexIndex + 1;
                Vector3 pointWorld = fixture.Root.transform.TransformPoint(
                    fixture.Component.RuntimeData.GetOriginalVertex(center));
                Vector3 directionWorld = fixture.Root.transform.TransformDirection(Vector3.forward);
                DeformationRequest request = CreateRawRequest(
                    pointWorld,
                    directionWorld,
                    0.28f,
                    0.04f,
                    0.2f,
                    sequence: 1UL);
                Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);

                // A moving receiver must not reinterpret an already accepted world-space hit
                // using its later pose. The queue captures receiver-local hit data atomically.
                fixture.Root.transform.position += new Vector3(-7f, 5f, 2f);
                fixture.Root.transform.rotation = Quaternion.Euler(-17f, 103f, 29f);
                fixture.Component.ProcessPendingThroughTick(0L);

                Vector3 localDelta =
                    fixture.Component.RuntimeData.GetCurrentVertex(center) -
                    fixture.Component.RuntimeData.GetOriginalVertex(center);
                Assert.That(localDelta.sqrMagnitude, Is.GreaterThan(0f));
                Assert.That(Vector3.Dot(localDelta.normalized, Vector3.forward), Is.GreaterThan(0.999f));
            }
        }

        [Test]
        public void VerticesOutsideRadiusRemainBitExactAndSmoothFalloffHasNoHardRing()
        {
            Assert.That(
                DeformationSolverMath.EvaluateFalloff(DeformationFalloffMode.SmoothStep, 1f),
                Is.EqualTo(1f));
            Assert.That(
                DeformationSolverMath.EvaluateFalloff(DeformationFalloffMode.SmoothStep, 0.5f),
                Is.EqualTo(0.5f).Within(0.000001f));
            Assert.That(
                DeformationSolverMath.EvaluateFalloff(DeformationFalloffMode.SmoothStep, 0f),
                Is.Zero);

            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Vector3[] before = CopyCurrentVertices(fixture.Component.RuntimeData);
                Vector3 centerPoint = fixture.Component.RuntimeData.GetOriginalVertex(
                    fixture.CenterVertexIndex);
                DeformationRequest request = CreateRawRequest(
                    centerPoint,
                    Vector3.forward,
                    0.50f,
                    0.04f,
                    0.2f,
                    sequence: 1UL);
                Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                fixture.Component.ProcessPendingThroughTick(0L);

                int halfRadiusVertex = fixture.CenterVertexIndex + 1;
                int edgeVertex = fixture.CenterVertexIndex + 2;
                float centerDepth =
                    (fixture.Component.RuntimeData.GetCurrentVertex(fixture.CenterVertexIndex) -
                     fixture.Component.RuntimeData.GetOriginalVertex(fixture.CenterVertexIndex)).z;
                float halfRadiusDepth =
                    (fixture.Component.RuntimeData.GetCurrentVertex(halfRadiusVertex) -
                     fixture.Component.RuntimeData.GetOriginalVertex(halfRadiusVertex)).z;
                float edgeDepth =
                    (fixture.Component.RuntimeData.GetCurrentVertex(edgeVertex) -
                     fixture.Component.RuntimeData.GetOriginalVertex(edgeVertex)).z;
                Assert.That(centerDepth, Is.EqualTo(0.04f).Within(0.000001f));
                Assert.That(halfRadiusDepth, Is.EqualTo(0.02f).Within(0.000001f));
                Assert.That(edgeDepth, Is.Zero.Within(0.000001f));

                for (int vertexIndex = 0;
                     vertexIndex < fixture.Component.RuntimeData.VertexCount;
                     vertexIndex++)
                {
                    Vector3 original = fixture.Component.RuntimeData.GetOriginalVertex(vertexIndex);
                    float distance = Vector3.Distance(original, centerPoint);
                    if (distance >= request.RadiusMeters)
                    {
                        Assert.That(
                            fixture.Component.RuntimeData.GetCurrentVertex(vertexIndex),
                            Is.EqualTo(before[vertexIndex]),
                            "Outside vertex " + vertexIndex);
                    }
                }
            }
        }

        [Test]
        public void CumulativeClampUsesMagnitudeFromOriginalAcrossRepeatedAndOrthogonalHits()
        {
            const float cap = 0.10f;
            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: cap))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Vector3 center = fixture.Component.RuntimeData.GetOriginalVertex(fixture.CenterVertexIndex);
                for (ulong sequence = 1UL; sequence <= 8UL; sequence++)
                {
                    DeformationRequest request = CreateRawRequest(
                        center,
                        Vector3.forward,
                        0.35f,
                        0.04f,
                        cap,
                        sequence);
                    Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                }

                DeformationResult firstBatch = fixture.Component.ProcessPendingThroughTick(0L);
                Vector3 displacement =
                    fixture.Component.RuntimeData.GetCurrentVertex(fixture.CenterVertexIndex) - center;
                Assert.That(displacement.magnitude, Is.EqualTo(cap).Within(0.00001f));
                Assert.That(firstBatch.CumulativeClampCount, Is.GreaterThan(0));

                DeformationRequest orthogonal = CreateRawRequest(
                    center,
                    Vector3.right,
                    0.35f,
                    0.04f,
                    cap,
                    sequence: 9UL);
                Assert.That(fixture.Component.TryQueueRequest(orthogonal, out _), Is.True);
                DeformationResult orthogonalResult =
                    fixture.Component.ProcessPendingThroughTick(0L);
                displacement =
                    fixture.Component.RuntimeData.GetCurrentVertex(fixture.CenterVertexIndex) - center;
                Assert.That(displacement.magnitude, Is.LessThanOrEqualTo(cap + 0.00001f));
                Assert.That(orthogonalResult.AffectedVertexCount, Is.GreaterThan(0));
                Assert.That(displacement.x, Is.GreaterThan(0f));
                Assert.That(displacement.z, Is.GreaterThan(0f));
            }
        }

        [Test]
        public void InvalidAndZeroRadiusRequestsFailClosedWithoutDirtyingGeometry()
        {
            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Vector3[] before = CopyCurrentVertices(fixture.Component.RuntimeData);
                Assert.That(
                    fixture.Component.TryQueueRequest(default, out DeformationResult defaultResult),
                    Is.False);
                Assert.That(defaultResult.Status, Is.EqualTo(DeformationResultStatus.InvalidRequest));
                Assert.That(fixture.Component.PendingRequestCount, Is.Zero);

                SimulationTimestamp timestamp = new SimulationTimestamp(0d, 0L, 1UL, 99u);
                Assert.That(
                    DeformationRequest.TryCreateRaw(
                        Vector3.zero,
                        Vector3.forward,
                        0f,
                        0.02f,
                        0.2f,
                        DeformationFalloffMode.SmoothStep,
                        0f,
                        0f,
                        0f,
                        0f,
                        Vector3.right,
                        0f,
                        timestamp,
                        99u,
                        1u,
                        ImpactKind.Debug,
                        out _,
                        out DeformationRequestValidationError zeroErrors),
                    Is.False);
                Assert.That(zeroErrors.HasFlag(DeformationRequestValidationError.InvalidRadius), Is.True);

                Assert.That(
                    DeformationRequest.TryCreateRaw(
                        new Vector3(float.NaN, 0f, 0f),
                        Vector3.forward,
                        float.PositiveInfinity,
                        0.02f,
                        0.2f,
                        DeformationFalloffMode.SmoothStep,
                        0f,
                        0f,
                        0f,
                        0f,
                        Vector3.right,
                        0f,
                        timestamp,
                        99u,
                        1u,
                        ImpactKind.Debug,
                        out _,
                        out _),
                    Is.False);
                AssertVectorArraysExactlyEqual(before, fixture.Component.RuntimeData.CurrentVertices);
                Assert.That(fixture.Component.RuntimeData.IsDirty, Is.False);
            }
        }

        [Test]
        public void MultipleImpactsInOneTickPlanAndExecuteOnePositionsNormalsCommit()
        {
            var clock = new SimulationClock(0.02d, 0x1234u);
            var batcherObject = new GameObject("Stage10 Test Mesh Batcher");
            MeshUpdateBatcher batcher = batcherObject.AddComponent<MeshUpdateBatcher>();
            Assert.That(batcher.InitializeOwned(clock), Is.True);
            try
            {
                using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
                {
                    Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                    fixture.Component.BindServicesForTests(clock, batcher);
                    Vector3 center = fixture.Component.RuntimeData.GetOriginalVertex(
                        fixture.CenterVertexIndex);
                    for (int index = 0; index < 3; index++)
                    {
                        SimulationTimestamp timestamp = clock.CreateEventTimestamp();
                        DeformationRequest request = CreateRawRequest(
                            center + new Vector3((index - 1) * 0.05f, 0f, 0f),
                            Vector3.forward,
                            0.30f,
                            0.015f,
                            0.2f,
                            timestamp);
                        Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                    }

                    Assert.That(clock.Advance(0.02d), Is.EqualTo(1));
                    Assert.That(fixture.Component.LastBatchResult.RequestCount, Is.EqualTo(3));
                    Assert.That(fixture.Component.LastBatchResult.UploadPlanned, Is.True);
                    Assert.That(fixture.Component.PlannedUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.PendingTargetCount, Is.EqualTo(1));
                    Assert.That(batcher.PlannedPositionUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.PlannedNormalUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.PlannedTangentRebuildCount, Is.Zero);
                    Assert.That(
                        fixture.Component.GetComponent<MeshFilter>().sharedMesh,
                        Is.SameAs(fixture.Component.RuntimeMesh));
                    Vector3[] renderedBeforeFlush = fixture.Component.RuntimeMesh.vertices;

                    DeformationRequest secondTick = CreateRawRequest(
                        center,
                        Vector3.forward,
                        0.30f,
                        0.01f,
                        0.2f,
                        new SimulationTimestamp(0.04d, 2L, 4UL, 2004u));
                    DeformationRequest thirdTick = CreateRawRequest(
                        center,
                        Vector3.forward,
                        0.30f,
                        0.01f,
                        0.2f,
                        new SimulationTimestamp(0.06d, 3L, 5UL, 2005u));
                    Assert.That(fixture.Component.TryQueueRequest(secondTick, out _), Is.True);
                    Assert.That(fixture.Component.TryQueueRequest(thirdTick, out _), Is.True);
                    Assert.That(clock.Advance(0.04d), Is.EqualTo(2));
                    Assert.That(fixture.Component.PlannedUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.PendingTargetCount, Is.EqualTo(1));
                    AssertVectorArraysExactlyEqual(
                        renderedBeforeFlush,
                        fixture.Component.RuntimeMesh.vertices);

                    Assert.That(batcher.FlushPendingForTests(100), Is.EqualTo(1));
                    Assert.That(fixture.Component.CompletedUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.CompletedPositionUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.CompletedNormalUploadCount, Is.EqualTo(1));
                    Assert.That(batcher.CompletedTangentRebuildCount, Is.Zero);
                    Assert.That(fixture.Component.RuntimeData.PositionUploadCount, Is.EqualTo(1));
                    Assert.That(fixture.Component.RuntimeData.NormalUploadCount, Is.EqualTo(1));
                    AssertVectorArraysExactlyEqual(
                        fixture.Component.RuntimeData.CurrentVertices,
                        fixture.Component.RuntimeMesh.vertices);
                    AssertVectorArraysExactlyEqual(
                        fixture.Component.RuntimeData.CurrentNormals,
                        fixture.Component.RuntimeMesh.normals);
                    Assert.That(batcher.FlushPendingForTests(100), Is.Zero);
                    Assert.That(batcher.FlushPendingForTests(101), Is.Zero);
                }
            }
            finally
            {
                Object.DestroyImmediate(batcherObject);
                clock.Dispose();
            }
        }

        [Test]
        public void CoincidentSeamVerticesReceiveIdenticalDisplacementAndSubmeshesStayIntact()
        {
            Mesh seamMesh = CreateSeamMesh();
            int[] vertexToGroup = { 0, 1, 2, 3, 1, 4, 3, 5 };
            int[] groupOffsets = { 0, 1, 3, 4, 6, 7, 8 };
            int[] groupVertices = { 0, 1, 4, 2, 3, 6, 5, 7 };
            using (Fixture fixture = Fixture.Create(
                       seamMesh,
                       vertexToGroup,
                       groupOffsets,
                       groupVertices,
                       maximumDisplacement: 0.2f,
                       centerVertexIndex: 1))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Assert.That(fixture.Component.RuntimeData.SubMeshCount, Is.EqualTo(2));
                Assert.That(fixture.Component.RuntimeData.GetSubmeshTriangles(0).Count, Is.EqualTo(6));
                Assert.That(fixture.Component.RuntimeData.GetSubmeshTriangles(1).Count, Is.EqualTo(6));
                Vector3 originalA = fixture.Component.RuntimeData.GetOriginalVertex(1);
                Vector3 originalB = fixture.Component.RuntimeData.GetOriginalVertex(4);
                DeformationRequest request = CreateRawRequest(
                    originalA,
                    Vector3.forward,
                    0.30f,
                    0.03f,
                    0.2f,
                    sequence: 1UL);
                Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                fixture.Component.ProcessPendingThroughTick(0L);
                Vector3 deltaA = fixture.Component.RuntimeData.GetCurrentVertex(1) - originalA;
                Vector3 deltaB = fixture.Component.RuntimeData.GetCurrentVertex(4) - originalB;
                Assert.That(deltaA, Is.EqualTo(deltaB));
                Assert.That(deltaA.sqrMagnitude, Is.GreaterThan(0f));
                Assert.That(fixture.Component.PerformScheduledUpload(), Is.True);
                Assert.That(
                    fixture.Component.RuntimeMesh.GetIndices(0, true),
                    Is.EqualTo(new[] { 0, 2, 1, 1, 2, 3 }));
                Assert.That(
                    fixture.Component.RuntimeMesh.GetIndices(1, true),
                    Is.EqualTo(new[] { 4, 6, 5, 5, 6, 7 }));
            }
        }

        [Test]
        public void AnisotropyAndRimShapeAreAppliedInsideTheBoundedFootprint()
        {
            float along = DeformationSolverMath.CalculateAnisotropicDistance(
                new Vector3(0.25f, 0f, 0f),
                Vector3.right,
                0.5f);
            float across = DeformationSolverMath.CalculateAnisotropicDistance(
                new Vector3(0f, 0.25f, 0f),
                Vector3.right,
                0.5f);
            Assert.That(along, Is.EqualTo(0.25f).Within(0.000001f));
            Assert.That(across, Is.EqualTo(0.50f).Within(0.000001f));
            Assert.That(DeformationSolverMath.EvaluateRimWeight(1f), Is.Zero);
            Assert.That(DeformationSolverMath.EvaluateRimWeight(0f), Is.Zero);
            Assert.That(DeformationSolverMath.EvaluateRimWeight(0.5f), Is.GreaterThan(0f));

            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Vector3 center = fixture.Component.RuntimeData.GetOriginalVertex(
                    fixture.CenterVertexIndex);
                DeformationRequest request = CreateShapedRawRequest(
                    center,
                    Vector3.forward,
                    radius: 0.5f,
                    depth: 0.04f,
                    maximumDisplacement: 0.2f,
                    rimStrength: 1f,
                    noiseDisplacement: 0f,
                    noiseFrequency: 0f,
                    noisePhase: 0f,
                    anisotropyAmount: 0f,
                    sequence: 1UL);
                Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                fixture.Component.ProcessPendingThroughTick(0L);
                float centerDepth =
                    (fixture.Component.RuntimeData.GetCurrentVertex(fixture.CenterVertexIndex) -
                     center).z;
                int outerBandVertex = fixture.CenterVertexIndex + 1;
                float rimDepth =
                    (fixture.Component.RuntimeData.GetCurrentVertex(outerBandVertex) -
                     fixture.Component.RuntimeData.GetOriginalVertex(outerBandVertex)).z;
                Assert.That(centerDepth, Is.GreaterThan(0f));
                Assert.That(rimDepth, Is.LessThan(0f));
            }

            using (Fixture anisotropic = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                Assert.That(
                    anisotropic.Component.TryInitialize(out var failure),
                    Is.True,
                    failure.ToString());
                Vector3 center = anisotropic.Component.RuntimeData.GetOriginalVertex(
                    anisotropic.CenterVertexIndex);
                DeformationRequest request = CreateShapedRawRequest(
                    center,
                    Vector3.forward,
                    radius: 0.5f,
                    depth: 0.04f,
                    maximumDisplacement: 0.2f,
                    rimStrength: 0f,
                    noiseDisplacement: 0f,
                    noiseFrequency: 0f,
                    noisePhase: 0f,
                    anisotropyAmount: 0.5f,
                    sequence: 1UL);
                Assert.That(anisotropic.Component.TryQueueRequest(request, out _), Is.True);
                anisotropic.Component.ProcessPendingThroughTick(0L);

                int alongAxisVertex = anisotropic.CenterVertexIndex + 1;
                int acrossAxisVertex = anisotropic.CenterVertexIndex + 5;
                float alongDepth =
                    (anisotropic.Component.RuntimeData.GetCurrentVertex(alongAxisVertex) -
                     anisotropic.Component.RuntimeData.GetOriginalVertex(alongAxisVertex)).z;
                float acrossDepth =
                    (anisotropic.Component.RuntimeData.GetCurrentVertex(acrossAxisVertex) -
                     anisotropic.Component.RuntimeData.GetOriginalVertex(acrossAxisVertex)).z;
                Assert.That(alongDepth, Is.GreaterThan(0f));
                Assert.That(acrossDepth, Is.Zero.Within(0.000001f));
            }
        }

        [Test]
        public void DeterministicSpatialNoiseProducesBitExactGeometry()
        {
            using (Fixture first = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            using (Fixture second = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            using (Fixture noNoise = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                Assert.That(first.Component.TryInitialize(out var firstFailure), Is.True, firstFailure.ToString());
                Assert.That(second.Component.TryInitialize(out var secondFailure), Is.True, secondFailure.ToString());
                Assert.That(noNoise.Component.TryInitialize(out var noNoiseFailure), Is.True, noNoiseFailure.ToString());
                Vector3 firstCenter = first.Component.RuntimeData.GetOriginalVertex(first.CenterVertexIndex);
                Vector3 secondCenter = second.Component.RuntimeData.GetOriginalVertex(second.CenterVertexIndex);
                Vector3 noNoiseCenter = noNoise.Component.RuntimeData.GetOriginalVertex(noNoise.CenterVertexIndex);
                DeformationRequest firstRequest = CreateShapedRawRequest(
                    firstCenter,
                    Vector3.forward,
                    0.5f,
                    0.03f,
                    0.2f,
                    0.2f,
                    0.01f,
                    7f,
                    0.37f,
                    0.25f,
                    1UL);
                DeformationRequest secondRequest = CreateShapedRawRequest(
                    secondCenter,
                    Vector3.forward,
                    0.5f,
                    0.03f,
                    0.2f,
                    0.2f,
                    0.01f,
                    7f,
                    0.37f,
                    0.25f,
                    1UL);
                DeformationRequest noNoiseRequest = CreateShapedRawRequest(
                    noNoiseCenter,
                    Vector3.forward,
                    0.5f,
                    0.03f,
                    0.2f,
                    0.2f,
                    0f,
                    0f,
                    0f,
                    0.25f,
                    1UL);
                Assert.That(first.Component.TryQueueRequest(firstRequest, out _), Is.True);
                Assert.That(second.Component.TryQueueRequest(secondRequest, out _), Is.True);
                Assert.That(noNoise.Component.TryQueueRequest(noNoiseRequest, out _), Is.True);
                first.Component.ProcessPendingThroughTick(0L);
                second.Component.ProcessPendingThroughTick(0L);
                noNoise.Component.ProcessPendingThroughTick(0L);
                AssertVectorArraysExactlyEqual(
                    first.Component.RuntimeData.CurrentVertices,
                    second.Component.RuntimeData.CurrentVertices);

                bool noiseChangedGeometry = false;
                for (int vertexIndex = 0;
                     vertexIndex < first.Component.RuntimeData.VertexCount;
                     vertexIndex++)
                {
                    if (first.Component.RuntimeData.GetCurrentVertex(vertexIndex) !=
                        noNoise.Component.RuntimeData.GetCurrentVertex(vertexIndex))
                    {
                        noiseChangedGeometry = true;
                        break;
                    }
                }

                Assert.That(noiseChangedGeometry, Is.True, "Noise path produced a no-op geometry result.");
            }
        }

        [Test]
        public void AggressiveTangentialDentCannotFlipOrCollapseTriangles()
        {
            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.5f))
            {
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                Vector3 center = fixture.Component.RuntimeData.GetOriginalVertex(fixture.CenterVertexIndex);
                DeformationRequest request = CreateRawRequest(
                    center,
                    Vector3.right,
                    0.4f,
                    0.5f,
                    0.5f,
                    sequence: 1UL);
                Assert.That(fixture.Component.TryQueueRequest(request, out _), Is.True);
                DeformationResult result = fixture.Component.ProcessPendingThroughTick(0L);
                Assert.That(result.AffectedVertexCount, Is.GreaterThan(0));
                Assert.That(result.TriangleBackoffCount, Is.GreaterThan(0));

                IRuntimeMeshDataView data = fixture.Component.RuntimeData;
                bool changedGeometry = false;
                for (int vertexIndex = 0; vertexIndex < data.VertexCount; vertexIndex++)
                {
                    if (data.GetCurrentVertex(vertexIndex) != data.GetOriginalVertex(vertexIndex))
                    {
                        changedGeometry = true;
                        break;
                    }
                }

                Assert.That(changedGeometry, Is.True);
                for (int submeshIndex = 0; submeshIndex < data.SubMeshCount; submeshIndex++)
                {
                    var triangles = data.GetSubmeshTriangles(submeshIndex);
                    for (int index = 0; index < triangles.Count; index += 3)
                    {
                        int ia = triangles[index];
                        int ib = triangles[index + 1];
                        int ic = triangles[index + 2];
                        Vector3 originalCross = Vector3.Cross(
                            data.GetOriginalVertex(ib) - data.GetOriginalVertex(ia),
                            data.GetOriginalVertex(ic) - data.GetOriginalVertex(ia));
                        Vector3 currentCross = Vector3.Cross(
                            data.GetCurrentVertex(ib) - data.GetCurrentVertex(ia),
                            data.GetCurrentVertex(ic) - data.GetCurrentVertex(ia));
                        Assert.That(currentCross.magnitude, Is.GreaterThanOrEqualTo(
                            originalCross.magnitude * 0.05f - 0.000001f));
                        Assert.That(Vector3.Dot(currentCross, originalCross.normalized),
                            Is.GreaterThanOrEqualTo(originalCross.magnitude * 0.05f - 0.000001f));
                    }
                }
            }
        }

        [Test]
        public void PausedSimulationRejectsPrebuiltDeformationRequest()
        {
            var clock = new SimulationClock(0.02d, 0x9876u);
            var batcherObject = new GameObject("Stage10 Paused Mesh Batcher");
            MeshUpdateBatcher batcher = batcherObject.AddComponent<MeshUpdateBatcher>();
            Assert.That(batcher.InitializeOwned(clock), Is.True);
            try
            {
                using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
                {
                    Assert.That(fixture.Component.TryInitialize(out var failure), Is.True, failure.ToString());
                    fixture.Component.BindServicesForTests(clock, batcher);
                    Assert.That(clock.SetMode(SimulationMode.Paused), Is.True);
                    DeformationRequest request = CreateRawRequest(
                        Vector3.zero,
                        Vector3.forward,
                        0.3f,
                        0.02f,
                        0.2f,
                        clock.CreateEventTimestamp());
                    Assert.That(
                        fixture.Component.TryQueueRequest(request, out DeformationResult result),
                        Is.False);
                    Assert.That(result.Status, Is.EqualTo(DeformationResultStatus.SimulationNotLive));
                    Assert.That(fixture.Component.PendingRequestCount, Is.Zero);
                }
            }
            finally
            {
                Object.DestroyImmediate(batcherObject);
                clock.Dispose();
            }
        }

        [Test]
        public void SourceAssetFileAndGeometryRemainUnchangedAfterRuntimeSolveAndUpload()
        {
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedGateMeshPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            string absolutePath = ProjectAbsolutePath(GeneratedGateMeshPath);
            string hashBefore = ComputeSha256(absolutePath);
            Vector3[] verticesBefore = source.vertices;
            Vector3[] normalsBefore = source.normals;
            Vector4[] tangentsBefore = source.tangents;
            int[][] submeshesBefore = CopySubmeshes(source);
            Bounds boundsBefore = source.bounds;
            bool sourceDirtyBefore = EditorUtility.IsDirty(source);

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                DeformableMesh deformable = instance.GetComponentInChildren<DeformableMesh>(true);
                Assert.That(deformable.TryInitialize(out var failure), Is.True, failure.ToString());
                Assert.That(deformable.SourceMesh, Is.SameAs(source));
                Assert.That(deformable.RuntimeMesh, Is.Not.SameAs(source));
                Assert.That(
                    deformable.GetComponent<MeshFilter>().sharedMesh,
                    Is.SameAs(deformable.RuntimeMesh));
                int vertex = FindClosestVertex(deformable.RuntimeData, deformable.RuntimeData.OriginalBounds.center);
                Vector3 point = deformable.transform.TransformPoint(
                    deformable.RuntimeData.GetOriginalVertex(vertex));
                DeformationRequest request = CreateRawRequest(
                    point,
                    deformable.transform.TransformDirection(Vector3.forward),
                    0.12f,
                    0.002f,
                    deformable.DeformationProfile.MaximumCumulativeDisplacementMeters,
                    sequence: 1UL);
                Assert.That(deformable.TryQueueRequest(request, out _), Is.True);
                deformable.ProcessPendingThroughTick(0L);
                Assert.That(deformable.PerformScheduledUpload(), Is.True);
            }
            finally
            {
                if (instance != null)
                {
                    DeformableMesh deformable =
                        instance.GetComponentInChildren<DeformableMesh>(true);
                    deformable?.DisposeRuntimeMesh();
                }
                Object.DestroyImmediate(instance);
            }

            Assert.That(ComputeSha256(absolutePath), Is.EqualTo(hashBefore));
            AssertVectorArraysExactlyEqual(verticesBefore, source.vertices);
            AssertVectorArraysExactlyEqual(normalsBefore, source.normals);
            AssertVector4ArraysExactlyEqual(tangentsBefore, source.tangents);
            AssertSubmeshesExactlyEqual(submeshesBefore, source);
            Assert.That(source.bounds, Is.EqualTo(boundsBefore));
            Assert.That(EditorUtility.IsDirty(source), Is.EqualTo(sourceDirtyBefore));
        }

        [Test]
        public void NonUnitMirroredOrShearedWorldBasisFailsInitialization()
        {
            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                fixture.Root.transform.localScale = new Vector3(2f, 1f, 1f);
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.False);
                Assert.That(
                    failure.HasFlag(DeformableMeshInitializationFailure.InvalidWorldTransform),
                    Is.True);
                Assert.That(fixture.Component.RuntimeMesh, Is.Null);
            }

            using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
            {
                fixture.Root.transform.localScale = new Vector3(-1f, 1f, 1f);
                Assert.That(fixture.Component.TryInitialize(out var failure), Is.False);
                Assert.That(
                    failure.HasFlag(DeformableMeshInitializationFailure.InvalidWorldTransform),
                    Is.True);
            }

            var shearedParent = new GameObject("Stage10 Sheared Parent");
            try
            {
                shearedParent.transform.localScale = new Vector3(2f, 1f, 1f);
                using (Fixture fixture = Fixture.CreateGrid(maximumDisplacement: 0.2f))
                {
                    fixture.Root.transform.SetParent(shearedParent.transform, false);
                    fixture.Root.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    float compensatingScale = 1f / Mathf.Sqrt(2.5f);
                    fixture.Root.transform.localScale = new Vector3(
                        compensatingScale,
                        compensatingScale,
                        1f);
                    Matrix4x4 world = fixture.Root.transform.localToWorldMatrix;
                    Vector3 worldX = world.GetColumn(0);
                    Vector3 worldY = world.GetColumn(1);
                    Vector3 worldZ = world.GetColumn(2);
                    Assert.That(worldX.magnitude, Is.EqualTo(1f).Within(0.00001f));
                    Assert.That(worldY.magnitude, Is.EqualTo(1f).Within(0.00001f));
                    Assert.That(worldZ.magnitude, Is.EqualTo(1f).Within(0.00001f));
                    Assert.That(
                        Mathf.Abs(Vector3.Dot(worldX.normalized, worldY.normalized)),
                        Is.EqualTo(0.6f).Within(0.00001f),
                        "Precondition must isolate shear from non-unit column lengths.");
                    Assert.That(fixture.Component.TryInitialize(out var failure), Is.False);
                    Assert.That(
                        failure.HasFlag(DeformableMeshInitializationFailure.InvalidWorldTransform),
                        Is.True);
                    Assert.That(fixture.Component.RuntimeMesh, Is.Null);
                }
            }
            finally
            {
                Object.DestroyImmediate(shearedParent);
            }
        }

        [Test]
        public void RuntimeMeshInitializationFailsClosedForInvalidTopologyFingerprintReadabilityAndTangentInputs()
        {
            Mesh emptyTopology = CreateGridMesh();
            emptyTopology.subMeshCount = 0;
            AssertRuntimeMeshCreationFails(
                emptyTopology,
                TangentQualityMode.Off,
                RuntimeMeshDataFailure.InvalidTriangles);

            Mesh fingerprintMismatch = CreateGridMesh();
            DeformationMeshBakeData staleBake = CreateIdentityBakeData(fingerprintMismatch);
            try
            {
                var changedVertices = fingerprintMismatch.vertices;
                changedVertices[0] += new Vector3(0.01f, 0f, 0f);
                fingerprintMismatch.vertices = changedVertices;
                AssertRuntimeMeshCreationFails(
                    fingerprintMismatch,
                    staleBake,
                    TangentQualityMode.Off,
                    RuntimeMeshDataFailure.BakeFingerprintMismatch);
            }
            finally
            {
                Object.DestroyImmediate(staleBake);
                Object.DestroyImmediate(fingerprintMismatch);
            }

            Mesh missingUv = CreateGridMesh();
            missingUv.uv = Array.Empty<Vector2>();
            AssertRuntimeMeshCreationFails(
                missingUv,
                TangentQualityMode.FullReference,
                RuntimeMeshDataFailure.MissingUvForTangentRecalculation);

            Mesh unreadable = CreateGridMesh();
            DeformationMeshBakeData unreadableBake = CreateIdentityBakeData(unreadable);
            var unreadableObject = new GameObject("Stage10 Unreadable Source");
            try
            {
                MeshFilter filter = unreadableObject.AddComponent<MeshFilter>();
                filter.sharedMesh = unreadable;
                unreadable.UploadMeshData(true);
                Assert.That(
                    RuntimeMeshData.TryCreate(
                        filter,
                        unreadableBake,
                        0.1f,
                        0.2f,
                        TangentQualityMode.Off,
                        unreadableObject.GetInstanceID(),
                        out RuntimeMeshData data,
                        out RuntimeMeshDataFailure failure),
                    Is.False);
                Assert.That(data, Is.Null);
                Assert.That(
                    failure.HasFlag(RuntimeMeshDataFailure.SourceMeshNotReadable),
                    Is.True);
                Assert.That(filter.sharedMesh, Is.SameAs(unreadable));
            }
            finally
            {
                Object.DestroyImmediate(unreadableObject);
                Object.DestroyImmediate(unreadableBake);
                Object.DestroyImmediate(unreadable);
            }

            Mesh noTangents = CreateGridMesh();
            noTangents.tangents = Array.Empty<Vector4>();
            DeformationMeshBakeData noTangentBake = CreateIdentityBakeData(noTangents);
            var noTangentObject = new GameObject("Stage10 No Tangent Source");
            try
            {
                MeshFilter filter = noTangentObject.AddComponent<MeshFilter>();
                filter.sharedMesh = noTangents;
                Assert.That(
                    RuntimeMeshData.TryCreate(
                        filter,
                        noTangentBake,
                        0.1f,
                        0.2f,
                        TangentQualityMode.Off,
                        noTangentObject.GetInstanceID(),
                        out RuntimeMeshData data,
                        out RuntimeMeshDataFailure failure),
                    Is.True,
                    failure.ToString());
                try
                {
                    Assert.That(data.OriginalTangents.Count, Is.Zero);
                    Assert.That(data.CurrentTangents.Count, Is.Zero);
                    Assert.That(data.RuntimeMesh.tangents, Is.Empty);
                }
                finally
                {
                    data.Dispose();
                }
            }
            finally
            {
                Object.DestroyImmediate(noTangentObject);
                Object.DestroyImmediate(noTangentBake);
                Object.DestroyImmediate(noTangents);
            }
        }

        [Test]
        public void ExactlyFiveProductionPrefabsHaveSixteenTypedBindingsAndUniqueAuthoredTrackIds()
        {
            var ids = new System.Collections.Generic.HashSet<uint>();
            var sourcePaths = new System.Collections.Generic.HashSet<string>(
                StringComparer.Ordinal);
            int total = 0;
            for (int targetIndex = 0; targetIndex < TargetPrefabPaths.Length; targetIndex++)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(TargetPrefabPaths[targetIndex]);
                try
                {
                    DeformationProfile expectedProfile =
                        AssetDatabase.LoadAssetAtPath<DeformationProfile>(ProfilePaths[targetIndex]);
                    DeformableMesh[] components = root.GetComponentsInChildren<DeformableMesh>(true);
                    int expectedCount = targetIndex == 4 ? 12 : 1;
                    Assert.That(components.Length, Is.EqualTo(expectedCount), TargetPrefabPaths[targetIndex]);
                    Assert.That(
                        root.GetComponentsInChildren<MonoBehaviour>(true).Length,
                        Is.EqualTo(expectedCount),
                        TargetPrefabPaths[targetIndex]);
                    for (int index = 0; index < components.Length; index++)
                    {
                        DeformableMesh component = components[index];
                        Mesh source = component.GetComponent<MeshFilter>().sharedMesh;
                        string sourcePath = AssetDatabase.GetAssetPath(source);
                        Assert.That(sourcePaths.Add(sourcePath), Is.True, sourcePath);
                        string sourceHashBefore = ComputeSha256(ProjectAbsolutePath(sourcePath));
                        Vector3[] sourceVertices = source.vertices;
                        Vector3[] sourceNormals = source.normals;
                        Vector4[] sourceTangents = source.tangents;
                        int[][] sourceSubmeshes = CopySubmeshes(source);
                        Bounds sourceBounds = source.bounds;
                        bool sourceWasDirty = EditorUtility.IsDirty(source);
                        Assert.That(component.DeformationProfile, Is.SameAs(expectedProfile));
                        Assert.That(component.BakeData, Is.Not.Null);
                        Assert.That(component.BakeData.Mesh, Is.SameAs(source));
                        Assert.That(component.BakeData.GeometryFingerprint, Is.Not.Empty);
                        Assert.That(component.StableTargetId, Is.Not.Zero);
                        Assert.That(ids.Add(component.StableTargetId), Is.True, component.StableTargetId.ToString());
                        Assert.That(component.transform.localScale, Is.EqualTo(Vector3.one));
                        Assert.That(component.gameObject.isStatic, Is.False);
                        Assert.That(
                            component.TryInitialize(out var initializationFailure),
                            Is.True,
                            component.name + ": " + initializationFailure);
                        try
                        {
                            Assert.That(component.SourceMesh, Is.SameAs(source));
                            Assert.That(component.RuntimeMesh, Is.Not.SameAs(source));
                            Assert.That(
                                component.GetComponent<MeshFilter>().sharedMesh,
                                Is.SameAs(component.RuntimeMesh));
                            AssertVectorArraysExactlyEqual(
                                sourceVertices,
                                component.RuntimeData.OriginalVertices);
                            AssertVectorArraysExactlyEqual(
                                sourceVertices,
                                component.RuntimeData.CurrentVertices);
                            AssertVectorArraysExactlyEqual(
                                sourceNormals,
                                component.RuntimeData.OriginalNormals);
                            AssertVectorArraysExactlyEqual(
                                sourceNormals,
                                component.RuntimeData.CurrentNormals);
                            AssertVector4ArraysExactlyEqual(
                                sourceTangents,
                                component.RuntimeData.OriginalTangents);
                            AssertVector4ArraysExactlyEqual(
                                sourceTangents,
                                component.RuntimeData.CurrentTangents);
                            Assert.That(component.RuntimeData.OriginalBounds, Is.EqualTo(sourceBounds));
                            Assert.That(
                                component.RuntimeMesh.bounds,
                                Is.EqualTo(component.RuntimeData.ConservativeBounds));
                        }
                        finally
                        {
                            component.DisposeRuntimeMesh();
                        }

                        Assert.That(component.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(source));
                        Assert.That(ComputeSha256(ProjectAbsolutePath(sourcePath)), Is.EqualTo(sourceHashBefore));
                        AssertVectorArraysExactlyEqual(sourceVertices, source.vertices);
                        AssertVectorArraysExactlyEqual(sourceNormals, source.normals);
                        AssertVector4ArraysExactlyEqual(sourceTangents, source.tangents);
                        AssertSubmeshesExactlyEqual(sourceSubmeshes, source);
                        Assert.That(source.bounds, Is.EqualTo(sourceBounds));
                        Assert.That(EditorUtility.IsDirty(source), Is.EqualTo(sourceWasDirty));
                        total++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            Assert.That(total, Is.EqualTo(16));
            Assert.That(sourcePaths.Count, Is.EqualTo(16));
        }

        private static DeformationRequest CreateRawRequest(
            Vector3 worldPoint,
            Vector3 worldDirection,
            float radius,
            float depth,
            float maximumDisplacement,
            ulong sequence)
        {
            var timestamp = new SimulationTimestamp(0d, 0L, sequence, (uint)(1000UL + sequence));
            return CreateRawRequest(
                worldPoint,
                worldDirection,
                radius,
                depth,
                maximumDisplacement,
                timestamp);
        }

        private static DeformationRequest CreateRawRequest(
            Vector3 worldPoint,
            Vector3 worldDirection,
            float radius,
            float depth,
            float maximumDisplacement,
            in SimulationTimestamp timestamp)
        {
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    worldPoint,
                    worldDirection,
                    radius,
                    depth,
                    maximumDisplacement,
                    DeformationFalloffMode.SmoothStep,
                    0f,
                    0f,
                    0f,
                    0f,
                    Vector3.right,
                    0f,
                    timestamp,
                    timestamp.DeterministicSeed,
                    9001u,
                    ImpactKind.Debug,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            return request;
        }

        private static DeformationRequest CreateShapedRawRequest(
            Vector3 worldPoint,
            Vector3 worldDirection,
            float radius,
            float depth,
            float maximumDisplacement,
            float rimStrength,
            float noiseDisplacement,
            float noiseFrequency,
            float noisePhase,
            float anisotropyAmount,
            ulong sequence)
        {
            var timestamp = new SimulationTimestamp(0d, 0L, sequence, (uint)(7000UL + sequence));
            Assert.That(
                DeformationRequest.TryCreateRaw(
                    worldPoint,
                    worldDirection,
                    radius,
                    depth,
                    maximumDisplacement,
                    DeformationFalloffMode.SmoothStep,
                    rimStrength,
                    noiseDisplacement,
                    noiseFrequency,
                    noisePhase,
                    Vector3.right,
                    anisotropyAmount,
                    timestamp,
                    timestamp.DeterministicSeed,
                    9002u,
                    ImpactKind.Debug,
                    out DeformationRequest request,
                    out DeformationRequestValidationError errors),
                Is.True,
                errors.ToString());
            return request;
        }

        private static int FindClosestVertex(IRuntimeMeshDataView data, Vector3 point)
        {
            int closest = 0;
            float best = float.PositiveInfinity;
            for (int index = 0; index < data.VertexCount; index++)
            {
                float distance = (data.GetOriginalVertex(index) - point).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    closest = index;
                }
            }

            return closest;
        }

        private static Vector3[] CopyCurrentVertices(IRuntimeMeshDataView data)
        {
            var copy = new Vector3[data.VertexCount];
            for (int index = 0; index < copy.Length; index++)
            {
                copy[index] = data.GetCurrentVertex(index);
            }

            return copy;
        }

        private static Mesh CreateGridMesh(int side = 5, float spacing = 0.25f)
        {
            var mesh = new Mesh { name = "Stage10_Grid" };
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            float half = (side - 1) * spacing * 0.5f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int index = y * side + x;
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
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateSeamMesh()
        {
            var mesh = new Mesh { name = "Stage10_Seam" };
            mesh.vertices = new[]
            {
                new Vector3(-0.25f, -0.25f, 0f),
                new Vector3(0f, -0.25f, 0f),
                new Vector3(-0.25f, 0.25f, 0f),
                new Vector3(0f, 0.25f, 0f),
                new Vector3(0f, -0.25f, 0f),
                new Vector3(0.25f, -0.25f, 0f),
                new Vector3(0f, 0.25f, 0f),
                new Vector3(0.25f, 0.25f, 0f)
            };
            var normals = new Vector3[8];
            var tangents = new Vector4[8];
            for (int index = 0; index < 8; index++)
            {
                normals[index] = Vector3.back;
                tangents[index] = new Vector4(1f, 0f, 0f, 1f);
            }

            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.SetTriangles(new[] { 4, 6, 5, 5, 6, 7 }, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static DeformationMeshBakeData CreateIdentityBakeData(Mesh mesh)
        {
            int vertexCount = mesh.vertexCount;
            var vertexToGroup = new int[vertexCount];
            var groupOffsets = new int[vertexCount + 1];
            var groupVertices = new int[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertexToGroup[index] = index;
                groupOffsets[index] = index;
                groupVertices[index] = index;
            }

            groupOffsets[vertexCount] = vertexCount;
            var bakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
            bakeData.SetBakedData(
                mesh,
                "Stage10:runtime-validation",
                0.0001f,
                ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                vertexToGroup,
                groupOffsets,
                groupVertices);
            return bakeData;
        }

        private static void AssertRuntimeMeshCreationFails(
            Mesh mesh,
            TangentQualityMode tangentQualityMode,
            RuntimeMeshDataFailure expectedFailure)
        {
            DeformationMeshBakeData bakeData = CreateIdentityBakeData(mesh);
            try
            {
                AssertRuntimeMeshCreationFails(mesh, bakeData, tangentQualityMode, expectedFailure);
            }
            finally
            {
                Object.DestroyImmediate(bakeData);
                Object.DestroyImmediate(mesh);
            }
        }

        private static void AssertRuntimeMeshCreationFails(
            Mesh mesh,
            DeformationMeshBakeData bakeData,
            TangentQualityMode tangentQualityMode,
            RuntimeMeshDataFailure expectedFailure)
        {
            var root = new GameObject("Stage10 Invalid Runtime Mesh");
            try
            {
                MeshFilter filter = root.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                Assert.That(
                    RuntimeMeshData.TryCreate(
                        filter,
                        bakeData,
                        0.1f,
                        0.2f,
                        tangentQualityMode,
                        root.GetInstanceID(),
                        out RuntimeMeshData data,
                        out RuntimeMeshDataFailure failure),
                    Is.False);
                Assert.That(data, Is.Null);
                Assert.That(failure.HasFlag(expectedFailure), Is.True, failure.ToString());
                Assert.That(filter.sharedMesh, Is.SameAs(mesh));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static int[][] CopySubmeshes(Mesh mesh)
        {
            var result = new int[mesh.subMeshCount][];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = mesh.GetIndices(index, true);
            }

            return result;
        }

        private static void AssertSubmeshesExactlyEqual(int[][] expected, Mesh actual)
        {
            Assert.That(actual.subMeshCount, Is.EqualTo(expected.Length));
            for (int submeshIndex = 0; submeshIndex < expected.Length; submeshIndex++)
            {
                int[] actualIndices = actual.GetIndices(submeshIndex, true);
                Assert.That(actualIndices, Is.EqualTo(expected[submeshIndex]));
            }
        }

        private static void AssertVectorArraysExactlyEqual(
            System.Collections.Generic.IReadOnlyList<Vector3> expected,
            System.Collections.Generic.IReadOnlyList<Vector3> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Vertex " + index);
            }
        }

        private static void AssertVector4ArraysExactlyEqual(
            System.Collections.Generic.IReadOnlyList<Vector4> expected,
            System.Collections.Generic.IReadOnlyList<Vector4> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.That(actual[index], Is.EqualTo(expected[index]), "Tangent " + index);
            }
        }

        private static string ProjectAbsolutePath(string assetPath)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fullPath = Path.GetFullPath(Path.Combine(
                root,
                assetPath.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullPath.StartsWith(
                    root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Path escaped project root: " + fullPath);
            }

            return fullPath;
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
            }
        }

        private sealed class Fixture : IDisposable
        {
            private Fixture(
                GameObject root,
                Mesh source,
                DeformationMeshBakeData bakeData,
                DeformationProfile profile,
                MaterialImpactEffectProfile effect,
                DeformableMesh component,
                int centerVertexIndex)
            {
                Root = root;
                Source = source;
                BakeData = bakeData;
                Profile = profile;
                Effect = effect;
                Component = component;
                CenterVertexIndex = centerVertexIndex;
            }

            internal GameObject Root { get; }
            internal Mesh Source { get; }
            internal DeformationMeshBakeData BakeData { get; }
            internal DeformationProfile Profile { get; }
            internal MaterialImpactEffectProfile Effect { get; }
            internal DeformableMesh Component { get; }
            internal int CenterVertexIndex { get; }

            internal static Fixture CreateGrid(float maximumDisplacement)
            {
                Mesh mesh = CreateGridMesh();
                int vertexCount = mesh.vertexCount;
                var vertexToGroup = new int[vertexCount];
                var offsets = new int[vertexCount + 1];
                var groupedVertices = new int[vertexCount];
                for (int index = 0; index < vertexCount; index++)
                {
                    vertexToGroup[index] = index;
                    offsets[index] = index;
                    groupedVertices[index] = index;
                }

                offsets[vertexCount] = vertexCount;
                return Create(
                    mesh,
                    vertexToGroup,
                    offsets,
                    groupedVertices,
                    maximumDisplacement,
                    centerVertexIndex: vertexCount / 2);
            }

            internal static Fixture Create(
                Mesh mesh,
                int[] vertexToGroup,
                int[] groupOffsets,
                int[] groupVertices,
                float maximumDisplacement,
                int centerVertexIndex)
            {
                var bakeData = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                bakeData.SetBakedData(
                    mesh,
                    "Stage10:test-fixture",
                    0.0001f,
                    ImpactLab.Editor.DeformationMeshAnalysis.ComputeGeometryFingerprint(mesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);

                var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effect.ConfigureForEditor(9901, Color.magenta);
                var profile = ScriptableObject.CreateInstance<DeformationProfile>();
                profile.ConfigureForEditor(
                    1f,
                    1f,
                    1f,
                    maximumDisplacement,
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
                    TangentQualityMode.Off,
                    ColliderUpdatePolicy.StaticProxy,
                    effect);

                var root = new GameObject("Stage10 Deformable Fixture");
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>();
                DeformableMesh component = root.AddComponent<DeformableMesh>();
                component.ConfigureForEditor(profile, bakeData, 99001u);
                return new Fixture(
                    root,
                    mesh,
                    bakeData,
                    profile,
                    effect,
                    component,
                    centerVertexIndex);
            }

            public void Dispose()
            {
                if (Component != null)
                    Component.DisposeRuntimeMesh();
                if (Root != null)
                    Object.DestroyImmediate(Root);
                if (BakeData != null)
                    Object.DestroyImmediate(BakeData);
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
