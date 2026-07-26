using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.UI;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage28ReplayPlayModeTests
    {
        private const uint GhostProjectileId = 0x0F280001u;
        private const uint ImpactSourceId = 0x0F280002u;
        private const float TimeoutSeconds = 8f;
        private const string CaptureEnvironmentVariable =
            "IMPACTLAB_CAPTURE_STAGE28";

        private Scene polygonScene;
        private ServiceBootstrap bootstrap;
        private Polygon17TargetGalleryController gallery;
        private PlayerInputRouter inputRouter;
        private WeaponController weaponController;
        private TimelineSliderPresenter presenter;
        private Camera evidenceCamera;
        private Camera worldCamera;
        private Camera weaponCamera;
        private bool worldCameraWasEnabled;
        private bool weaponCameraWasEnabled;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            yield return LoadPolygon17ThroughBootstrap();
            polygonScene = SceneManager.GetActiveScene();
            Assert.That(polygonScene.name, Is.EqualTo("Polygon17"));

            bootstrap = ServiceBootstrap.Instance;
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.ReplayController, Is.Not.Null);
            Assert.That(bootstrap.TimelineRecorder, Is.Not.Null);
            presenter = bootstrap.TimelineSliderPresenter;
            Assert.That(presenter, Is.Not.Null);
            Assert.That(presenter.Slider, Is.Not.Null);

            gallery = FindSingleActiveSceneBehaviour<
                Polygon17TargetGalleryController>(polygonScene);
            inputRouter = FindSingleActiveSceneBehaviour<
                PlayerInputRouter>(polygonScene);
            GameplayHudPresenter hud =
                FindSingleActiveSceneBehaviour<
                    GameplayHudPresenter>(polygonScene);
            weaponController = hud.WeaponController;
            Assert.That(weaponController, Is.Not.Null);
            Assert.That(weaponController.CameraRig, Is.Not.Null);
            worldCamera =
                weaponController.CameraRig.WorldCamera;
            weaponCamera =
                weaponController.CameraRig.WeaponCamera;
            Assert.That(worldCamera, Is.Not.Null);
            Assert.That(weaponCamera, Is.Not.Null);
            worldCameraWasEnabled = worldCamera.enabled;
            weaponCameraWasEnabled = weaponCamera.enabled;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            RestoreProductionCameras();
            if (evidenceCamera != null)
            {
                UnityEngine.Object.Destroy(
                    evidenceCamera.gameObject);
            }

            ServiceBootstrap current =
                ServiceBootstrap.Instance;
            if (current != null)
            {
                UnityEngine.Object.Destroy(
                    current.gameObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Polygon17SliderKeepsProjectileDentAndLiveEndConsistent()
        {
            ISimulationClock clock =
                bootstrap.SimulationClock;
            ReplayController controller =
                bootstrap.ReplayController;
            TimelineRecorder recorder =
                bootstrap.TimelineRecorder;
            DeformableMesh target =
                FindRepresentativeDeformable(gallery, 0);
            Assert.That(target, Is.Not.Null);
            Assert.That(target.IsInitialized, Is.True);

            yield return WaitForCondition(
                () => clock.SimulationTimeSeconds >= 0.4d,
                TimeoutSeconds,
                "Polygon17 did not establish a useful live history interval.");

            IRuntimeMeshDataView data = target.RuntimeData;
            int vertexIndex =
                FindVertexClosestToBoundsCenter(data);
            Vector3 targetPoint =
                target.transform.TransformPoint(
                    data.OriginalVertices[vertexIndex]);
            Vector3 worldNormal =
                target.transform.TransformDirection(
                    data.OriginalNormals[vertexIndex]).normalized;
            if (!IsFiniteDirection(worldNormal))
            {
                worldNormal =
                    target.transform.forward.normalized;
            }

            Vector3 incoming = -worldNormal;
            Vector3 startPosition =
                targetPoint + worldNormal * 1.35f;
            Vector3 velocity = incoming * 6f;
            Quaternion rotation = Quaternion.LookRotation(
                incoming,
                Mathf.Abs(Vector3.Dot(incoming, Vector3.up)) >
                0.95f
                    ? Vector3.right
                    : Vector3.up);
            ulong originalHash =
                target.CalculateReplayMeshHash();
            Vector3[] sourceVertices =
                target.SourceMesh.vertices;

            SimulationTimestamp impactTimestamp =
                clock.CreateEventTimestamp();
            double impactTime =
                impactTimestamp.TimeSeconds;
            double spawnTime =
                Math.Max(0d, impactTime - 0.24d);
            double beforeImpactTime =
                spawnTime +
                ((impactTime - spawnTime) * 0.65d);
            double afterImpactTime =
                impactTime +
                (clock.FixedTickSeconds * 0.5d);
            long spawnTick = Math.Max(
                0L,
                (long)Math.Floor(
                    spawnTime / clock.FixedTickSeconds));

            ReplaySession session = recorder.Session;
            Assert.That(
                session.TryBeginProjectileTrack(
                    GhostProjectileId,
                    ImpactSourceId,
                    ProjectileArchetype.PistolBullet,
                    spawnTime,
                    spawnTick,
                    out ProjectileTrack track),
                Is.True);
            Assert.That(track, Is.Not.Null);
            Assert.That(
                session.TryAppendProjectileSample(
                    GhostProjectileId,
                    spawnTime,
                    spawnTick,
                    startPosition,
                    rotation,
                    velocity,
                    isActive: true),
                Is.True);
            Assert.That(
                session.TryAppendProjectileSample(
                    GhostProjectileId,
                    impactTime,
                    impactTimestamp.TickIndex,
                    targetPoint,
                    rotation,
                    velocity,
                    isActive: false),
                Is.True);
            Assert.That(
                session.TryEndProjectileTrack(
                    GhostProjectileId,
                    impactTime,
                    impactTimestamp.TickIndex),
                Is.True);

            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    targetPoint,
                    worldNormal,
                    incoming,
                    velocity,
                    5000f,
                    0.35f,
                    in impactTimestamp,
                    ImpactSourceId,
                    out ImpactData impact,
                    out ImpactValidationError impactError),
                Is.True,
                impactError.ToString());
            long processedBefore =
                target.CurrentDeformationStatistics
                    .ProcessedRequestCount;
            long uploadsBefore =
                target.CompletedUploadCount;
            Assert.That(
                target.TryQueueImpact(
                    impact,
                    out DeformationResult queued),
                Is.True,
                queued.Status.ToString());
            yield return WaitForCondition(
                () => target.CurrentDeformationStatistics
                          .ProcessedRequestCount >
                      processedBefore &&
                      target.CompletedUploadCount >
                      uploadsBefore &&
                      recorder.GeometryTimeline.PatchCount == 1,
                TimeoutSeconds,
                "The factual Polygon17 impact was not recorded and uploaded.");
            yield return null;

            ulong dentHash =
                target.CalculateReplayMeshHash();
            Assert.That(dentHash, Is.Not.EqualTo(originalHash));
            Assert.That(
                recorder.IsWithinMemoryBudget,
                Is.True);
            long processedAtLiveEnd =
                target.CurrentDeformationStatistics
                    .ProcessedRequestCount;
            int eventCountAtLiveEnd =
                session.Events.Count;
            int patchCountAtLiveEnd =
                recorder.GeometryTimeline.PatchCount;
            long acceptedAtLiveEnd =
                target.CurrentDeformationStatistics
                    .AcceptedRequestCount;
            UnityEngine.SimulationMode physicsBeforeReplay =
                Physics.simulationMode;

            yield return WaitForCondition(
                () => clock.SimulationTimeSeconds >
                      afterImpactTime +
                      clock.FixedTickSeconds,
                TimeoutSeconds,
                "Live end did not advance beyond the impact.");
            presenter.BeginDragForTests();
            Assert.That(presenter.IsDragging, Is.True);
            SetSliderTime(
                presenter,
                controller,
                beforeImpactTime);
            yield return null;
            yield return null;

            Assert.That(
                controller.Mode,
                Is.EqualTo(SimulationMode.Scrubbing));
            Assert.That(
                Physics.simulationMode,
                Is.EqualTo(
                    UnityEngine.SimulationMode.Script));
            Assert.That(
                bootstrap.ProjectilePool
                    .IsLivePresentationSuppressed,
                Is.True);
            Assert.That(inputRouter.GameplayInputAllowed, Is.False);
            Assert.That(
                inputRouter.TryDispatchCommandForTests(
                    PlayerCommandKind.Fire,
                    SimulationMode.Scrubbing,
                    uiFocus: false,
                    sliderDrag: true,
                    applicationFocused: true),
                Is.False);
            Assert.That(weaponController.TryFire(), Is.False);
            Assert.That(
                target.CalculateReplayMeshHash(),
                Is.EqualTo(originalHash),
                "A time before impact must not contain the dent.");
            Assert.That(
                controller.ProjectilePlayer.VisibleGhostCount,
                Is.EqualTo(1));
            Assert.That(
                controller.GhostPool.TryGetGhostForTests(
                    GhostProjectileId,
                    out GameObject ghost),
                Is.True);
            Assert.That(ghost.activeSelf, Is.True);
            float interpolation =
                (float)((beforeImpactTime - spawnTime) /
                        (impactTime - spawnTime));
            Vector3 expectedGhostPosition =
                Vector3.Lerp(
                    startPosition,
                    targetPoint,
                    interpolation);
            Assert.That(
                Vector3.Distance(
                    ghost.transform.position,
                    expectedGhostPosition),
                Is.LessThan(0.0001f));
            LineRenderer ghostTrail =
                ghost.GetComponent<LineRenderer>();
            Assert.That(ghostTrail, Is.Not.Null);
            Assert.That(
                ghostTrail.positionCount,
                Is.GreaterThanOrEqualTo(2));
            Assert.That(
                presenter.StateLabel.text,
                Does.Contain("SCRUBBING"));
            yield return CaptureEvidenceIfRequested(
                "polygon17_replay_before_impact.png",
                targetPoint,
                worldNormal);

            SetSliderTime(
                presenter,
                controller,
                afterImpactTime);
            yield return null;
            yield return null;
            Assert.That(
                target.CalculateReplayMeshHash(),
                Is.EqualTo(dentHash),
                "A time after impact must reproduce the saved dent.");
            Assert.That(
                controller.ProjectilePlayer.VisibleGhostCount,
                Is.Zero,
                "The ghost must be hidden at and after its despawn boundary.");
            Assert.That(
                controller.GhostPool.TryGetGhostForTests(
                    GhostProjectileId,
                    out _),
                Is.False);
            yield return CaptureEvidenceIfRequested(
                "polygon17_replay_after_impact.png",
                targetPoint,
                worldNormal);

            for (int cycle = 0; cycle < 5; cycle++)
            {
                SetSliderTime(
                    presenter,
                    controller,
                    beforeImpactTime);
                yield return null;
                Assert.That(
                    target.CalculateReplayMeshHash(),
                    Is.EqualTo(originalHash));
                SetSliderTime(
                    presenter,
                    controller,
                    afterImpactTime);
                yield return null;
                Assert.That(
                    target.CalculateReplayMeshHash(),
                    Is.EqualTo(dentHash));
            }

            AssertReplayDidNotRecordAgain(
                target,
                recorder,
                processedAtLiveEnd,
                acceptedAtLiveEnd,
                eventCountAtLiveEnd,
                patchCountAtLiveEnd);

            double unscaledUiBefore =
                clock.UnscaledUiTimeSeconds;
            Time.timeScale = 0f;
            SetSliderTime(
                presenter,
                controller,
                beforeImpactTime);
            yield return null;
            yield return null;
            Assert.That(
                clock.UnscaledUiTimeSeconds,
                Is.GreaterThan(unscaledUiBefore));
            Assert.That(
                target.CalculateReplayMeshHash(),
                Is.EqualTo(originalHash));
            Assert.That(
                presenter.CurrentTimeLabel.text,
                Is.Not.Empty);
            Assert.That(
                presenter.DurationLabel.text,
                Is.Not.Empty);
            Time.timeScale = 1f;

            presenter.EndDragForTests();
            yield return null;
            yield return null;
            Assert.That(
                controller.Mode,
                Is.EqualTo(SimulationMode.Paused));
            foreach (double speed in new[]
                     {
                         0.25d,
                         0.5d,
                         1d,
                         2d
                     })
            {
                Assert.That(
                    controller.SetPlaybackSpeed(speed),
                    Is.True);
                Assert.That(
                    controller.PlaybackSpeed,
                    Is.EqualTo(speed));
            }

            Assert.That(
                controller.SetPlaybackSpeed(1d),
                Is.True);
            Assert.That(controller.GoToStart(), Is.True);
            yield return null;
            yield return null;
            double retainedStart =
                controller.RetainedStartTimeSeconds;
            Assert.That(
                controller.CurrentTimeSeconds,
                Is.EqualTo(retainedStart).Within(0.0000001d));
            Assert.That(controller.StepForward(), Is.True);
            yield return null;
            yield return null;
            Assert.That(
                controller.CurrentTimeSeconds,
                Is.EqualTo(
                    Math.Min(
                        controller.LiveEndTimeSeconds,
                        retainedStart +
                        clock.FixedTickSeconds))
                    .Within(0.0000001d));
            Assert.That(controller.StepBackward(), Is.True);
            yield return null;
            yield return null;
            Assert.That(
                controller.CurrentTimeSeconds,
                Is.EqualTo(retainedStart).Within(0.0000001d));
            Assert.That(controller.GoToEnd(), Is.True);
            yield return null;
            yield return null;
            Assert.That(
                controller.CurrentTimeSeconds,
                Is.EqualTo(controller.LiveEndTimeSeconds)
                    .Within(0.0000001d));

            Assert.That(controller.GoToStart(), Is.True);
            yield return null;
            yield return null;
            bootstrap.enabled = false;
            double playbackStart =
                clock.SimulationTimeSeconds;
            Assert.That(controller.Play(), Is.True);
            Assert.That(
                bootstrap.AdvanceForTests(
                    clock.FixedTickSeconds * 0.5d),
                Is.Zero);
            controller.UpdateAfterClockAdvance();
            Assert.That(
                clock.SimulationTimeSeconds,
                Is.EqualTo(playbackStart)
                    .Within(0.0000001d));
            Assert.That(
                bootstrap.AdvanceForTests(
                    clock.FixedTickSeconds * 0.5d),
                Is.EqualTo(1));
            controller.UpdateAfterClockAdvance();
            Assert.That(
                clock.SimulationTimeSeconds,
                Is.EqualTo(
                    playbackStart +
                    clock.FixedTickSeconds)
                    .Within(0.0000001d),
                "Playback cleared the sub-tick accumulator at render cadence.");
            Assert.That(controller.Pause(), Is.True);
            bootstrap.enabled = true;

            double savedLiveEnd =
                controller.LiveEndTimeSeconds;
            Assert.That(controller.ReturnToLive(), Is.True);
            yield return WaitForCondition(
                () => !controller.IsReturningToLive &&
                      !controller.IsReplayContextActive,
                TimeoutSeconds,
                "Return to Live did not finish render/collider synchronization.");
            Assert.That(
                controller.Mode,
                Is.EqualTo(SimulationMode.LiveRecording));
            Assert.That(
                target.CalculateReplayMeshHash(),
                Is.EqualTo(dentHash));
            Assert.That(
                controller.ProjectilePlayer.VisibleGhostCount,
                Is.Zero);
            Assert.That(
                bootstrap.ProjectilePool
                    .IsLivePresentationSuppressed,
                Is.False);
            Assert.That(
                Physics.simulationMode,
                Is.EqualTo(physicsBeforeReplay));
            Assert.That(
                clock.SimulationTimeSeconds,
                Is.GreaterThanOrEqualTo(savedLiveEnd));
            Assert.That(
                clock.SimulationTimeSeconds,
                Is.LessThanOrEqualTo(
                    savedLiveEnd +
                    clock.FixedTickSeconds));
            AssertReplayDidNotRecordAgain(
                target,
                recorder,
                processedAtLiveEnd,
                acceptedAtLiveEnd,
                eventCountAtLiveEnd,
                patchCountAtLiveEnd);
            AssertVectorArraysExactlyEqual(
                sourceVertices,
                target.SourceMesh.vertices);
        }

        private static void SetSliderTime(
            TimelineSliderPresenter timelinePresenter,
            ReplayController controller,
            double timeSeconds)
        {
            double start =
                controller.RetainedStartTimeSeconds;
            double duration =
                controller.LiveEndTimeSeconds - start;
            float normalized = duration > 0d
                ? (float)((timeSeconds - start) / duration)
                : 1f;
            timelinePresenter.SetNormalizedForTests(
                Mathf.Clamp01(normalized));
        }

        private static void AssertReplayDidNotRecordAgain(
            DeformableMesh target,
            TimelineRecorder recorder,
            long processedRequestCount,
            long acceptedRequestCount,
            int eventCount,
            int patchCount)
        {
            Assert.That(
                target.CurrentDeformationStatistics
                    .ProcessedRequestCount,
                Is.EqualTo(processedRequestCount));
            Assert.That(
                target.CurrentDeformationStatistics
                    .AcceptedRequestCount,
                Is.EqualTo(acceptedRequestCount));
            Assert.That(
                recorder.Session.Events.Count,
                Is.EqualTo(eventCount));
            Assert.That(
                recorder.GeometryTimeline.PatchCount,
                Is.EqualTo(patchCount));
        }

        private IEnumerator CaptureEvidenceIfRequested(
            string fileName,
            Vector3 targetPoint,
            Vector3 worldNormal)
        {
            string enabled =
                Environment.GetEnvironmentVariable(
                    CaptureEnvironmentVariable);
            if (!string.Equals(
                    enabled,
                    "1",
                    StringComparison.Ordinal))
            {
                yield break;
            }

            EnsureEvidenceCamera(
                targetPoint,
                worldNormal);

            string projectRoot =
                Directory.GetParent(
                    Application.dataPath).FullName;
            string outputDirectory =
                Path.GetFullPath(
                    Path.Combine(
                        projectRoot,
                        "work",
                        "stage28",
                        "visual"));
            string requiredPrefix =
                projectRoot.TrimEnd(
                    Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            Assert.That(
                outputDirectory.StartsWith(
                    requiredPrefix,
                    StringComparison.OrdinalIgnoreCase),
                Is.True);
            Directory.CreateDirectory(
                outputDirectory);
            string path =
                Path.Combine(
                    outputDirectory,
                    fileName);
            Canvas canvas = presenter.GetComponent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            RenderMode previousRenderMode = canvas.renderMode;
            Camera previousCanvasCamera = canvas.worldCamera;
            float previousPlaneDistance = canvas.planeDistance;
            RenderTexture previousTarget = evidenceCamera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            bool previousCameraEnabled = evidenceCamera.enabled;
            var targetTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32);
            var image = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = evidenceCamera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                evidenceCamera.targetTexture = targetTexture;
                evidenceCamera.enabled = true;
                evidenceCamera.Render();
                RenderTexture.active = targetTexture;
                image.ReadPixels(
                    new Rect(0f, 0f, 1280f, 720f),
                    0,
                    0,
                    recalculateMipMaps: false);
                image.Apply(false, false);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                evidenceCamera.targetTexture = previousTarget;
                evidenceCamera.enabled = previousCameraEnabled;
                canvas.renderMode = previousRenderMode;
                canvas.worldCamera = previousCanvasCamera;
                canvas.planeDistance = previousPlaneDistance;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.Destroy(targetTexture);
                UnityEngine.Object.Destroy(image);
            }

            Assert.That(File.Exists(path), Is.True, path);
            Assert.That(
                new FileInfo(path).Length,
                Is.GreaterThan(4096L),
                "Polygon17 screenshot was unexpectedly empty.");
            yield break;
        }

        private void EnsureEvidenceCamera(
            Vector3 targetPoint,
            Vector3 worldNormal)
        {
            if (evidenceCamera == null)
            {
                var cameraObject =
                    new GameObject(
                        "Stage28 Polygon17 Replay Evidence Camera");
                evidenceCamera =
                    cameraObject.AddComponent<Camera>();
                evidenceCamera.clearFlags =
                    CameraClearFlags.Skybox;
                evidenceCamera.fieldOfView = 44f;
                evidenceCamera.nearClipPlane = 0.03f;
                evidenceCamera.farClipPlane = 80f;
                evidenceCamera.cullingMask = ~0;
                evidenceCamera.depth = 100f;
                evidenceCamera.enabled = false;
            }

            Vector3 cameraPosition =
                targetPoint +
                worldNormal * 1.15f +
                ResolveEvidenceLateral(worldNormal) * 0.48f +
                Vector3.up * 0.16f;
            evidenceCamera.transform.position =
                cameraPosition;
            evidenceCamera.transform.LookAt(
                targetPoint +
                Vector3.up * 0.03f);
        }

        private static Vector3 ResolveEvidenceLateral(
            Vector3 worldNormal)
        {
            Vector3 lateral = Vector3.Cross(
                Vector3.up,
                worldNormal);
            if (lateral.sqrMagnitude < 0.01f)
            {
                lateral = Vector3.right;
            }

            return lateral.normalized;
        }

        private void RestoreProductionCameras()
        {
            if (worldCamera != null)
            {
                worldCamera.enabled =
                    worldCameraWasEnabled;
            }

            if (weaponCamera != null)
            {
                weaponCamera.enabled =
                    weaponCameraWasEnabled;
            }
        }

        private static IEnumerator LoadPolygon17ThroughBootstrap()
        {
            yield return SceneManager.LoadSceneAsync(
                "Bootstrap",
                LoadSceneMode.Single);
            BootstrapSceneLoader loader =
                UnityEngine.Object
                    .FindFirstObjectByType<
                        BootstrapSceneLoader>();
            if (loader != null)
            {
                loader.enabled = false;
            }

            Assert.That(
                ServiceBootstrap.Instance,
                Is.Not.Null);
            yield return SceneManager.LoadSceneAsync(
                "Polygon17",
                LoadSceneMode.Single);
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static T FindSingleActiveSceneBehaviour<T>(
            Scene scene)
            where T : Behaviour
        {
            T[] candidates =
                UnityEngine.Object.FindObjectsByType<T>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            T found = null;
            int count = 0;
            for (int index = 0;
                 index < candidates.Length;
                 index++)
            {
                T candidate = candidates[index];
                if (candidate.gameObject.scene == scene &&
                    candidate.isActiveAndEnabled)
                {
                    found = candidate;
                    count++;
                }
            }

            Assert.That(
                count,
                Is.EqualTo(1),
                "Expected one active " +
                typeof(T).Name +
                " in Polygon17.");
            return found;
        }

        private static DeformableMesh
            FindRepresentativeDeformable(
                Polygon17TargetGalleryController targetGallery,
                int slotIndex)
        {
            uint primaryId =
                targetGallery.GetPrimaryTargetId(
                    slotIndex);
            for (int index = 0;
                 index <
                 targetGallery.GetDeformableCount(
                     slotIndex);
                 index++)
            {
                DeformableMesh candidate =
                    targetGallery.GetDeformable(
                        slotIndex,
                        index);
                if (candidate != null &&
                    candidate.StableTargetId ==
                    primaryId)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static int FindVertexClosestToBoundsCenter(
            IRuntimeMeshDataView data)
        {
            Vector3 center =
                data.OriginalBounds.center;
            int closest = 0;
            float closestDistance =
                float.PositiveInfinity;
            for (int index = 0;
                 index < data.VertexCount;
                 index++)
            {
                float distance =
                    (data.OriginalVertices[index] -
                     center).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = index;
                }
            }

            return closest;
        }

        private static bool IsFiniteDirection(
            Vector3 value)
        {
            return !float.IsNaN(value.x) &&
                   !float.IsNaN(value.y) &&
                   !float.IsNaN(value.z) &&
                   !float.IsInfinity(value.x) &&
                   !float.IsInfinity(value.y) &&
                   !float.IsInfinity(value.z) &&
                   value.sqrMagnitude > 0.99f;
        }

        private static void AssertVectorArraysExactlyEqual(
            IReadOnlyList<Vector3> expected,
            IReadOnlyList<Vector3> actual)
        {
            Assert.That(
                actual.Count,
                Is.EqualTo(expected.Count));
            for (int index = 0;
                 index < expected.Count;
                 index++)
            {
                Assert.That(
                    actual[index],
                    Is.EqualTo(expected[index]),
                    "Source vertex " + index);
            }
        }

        private static IEnumerator WaitForCondition(
            Func<bool> condition,
            float timeoutSeconds,
            string failureMessage)
        {
            float deadline =
                Time.realtimeSinceStartup +
                timeoutSeconds;
            while (!condition() &&
                   Time.realtimeSinceStartup <
                   deadline)
            {
                yield return null;
            }

            Assert.That(
                condition(),
                Is.True,
                failureMessage);
        }
    }
}
