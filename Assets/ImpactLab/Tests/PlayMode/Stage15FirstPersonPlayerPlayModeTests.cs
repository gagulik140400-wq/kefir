using System;
using System.Collections;
using System.Reflection;
using ImpactLab.Player;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage15FirstPersonPlayerPlayModeTests
    {
        private const float StepSeconds = 1f / 60f;

        [UnityTest]
        public IEnumerator SafeSpawnWalkLookJumpAndFallRecoveryRemainStable()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Stage15 PlayMode Ground";
            floor.transform.position = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(30f, 0.5f, 30f);
            GameObject playerObject = null;
            try
            {
                // Keep the isolated movement lane away from whichever managed scene a preceding
                // PlayMode test left active (PerformanceLab has a solid ram fixture near z=2).
                playerObject = CreateControllerFixture(new Vector3(-10f, 1.5f, -10f));
                FirstPersonPlayerController controller =
                    playerObject.GetComponent<FirstPersonPlayerController>();
                Physics.SyncTransforms();
                Assert.That(controller.TryEnsureSafeSpawn(), Is.True);
                yield return null;

                CharacterController capsule = controller.CharacterController;
                float capsuleBottom =
                    playerObject.transform.position.y +
                    capsule.center.y -
                    capsule.height * 0.5f;
                Assert.That(capsuleBottom, Is.GreaterThan(0f));
                Assert.That(capsuleBottom, Is.LessThan(0.08f));

                Vector3 movementStart = playerObject.transform.position;
                for (int frame = 0; frame < 60; frame++)
                {
                    controller.ProcessFrame(
                        Vector2.up,
                        Vector2.zero,
                        jumpPressed: false,
                        sprintHeld: false,
                        lookInputIsPointerDelta: true,
                        gameplayInputAllowed: true,
                        StepSeconds);
                }

                Assert.That(
                    playerObject.transform.position.z - movementStart.z,
                    Is.GreaterThan(3.5f));

                controller.ProcessFrame(
                    Vector2.zero,
                    new Vector2(100f, -50f),
                    jumpPressed: false,
                    sprintHeld: false,
                    lookInputIsPointerDelta: true,
                    gameplayInputAllowed: true,
                    StepSeconds);
                Assert.That(
                    Mathf.DeltaAngle(0f, playerObject.transform.eulerAngles.y),
                    Is.EqualTo(8f).Within(0.1f));
                Assert.That(controller.PitchDegrees, Is.EqualTo(4f).Within(0.1f));

                float jumpStartY = playerObject.transform.position.y;
                float maximumJumpY = jumpStartY;
                controller.ProcessFrame(
                    Vector2.zero,
                    Vector2.zero,
                    jumpPressed: true,
                    sprintHeld: false,
                    lookInputIsPointerDelta: true,
                    gameplayInputAllowed: true,
                    StepSeconds);
                for (int frame = 0; frame < 45; frame++)
                {
                    controller.ProcessFrame(
                        Vector2.zero,
                        Vector2.zero,
                        jumpPressed: false,
                        sprintHeld: false,
                        lookInputIsPointerDelta: true,
                        gameplayInputAllowed: true,
                        StepSeconds);
                    maximumJumpY = Mathf.Max(maximumJumpY, playerObject.transform.position.y);
                }

                Assert.That(maximumJumpY - jumpStartY, Is.GreaterThan(0.55f));

                Vector3 safeSpawn = controller.SafeSpawnPosition;
                capsule.enabled = false;
                playerObject.transform.position = safeSpawn + Vector3.down * 30f;
                capsule.enabled = true;
                controller.ProcessFrame(
                    Vector2.zero,
                    Vector2.zero,
                    jumpPressed: false,
                    sprintHeld: false,
                    lookInputIsPointerDelta: true,
                    gameplayInputAllowed: true,
                    StepSeconds);
                Assert.That(
                    Vector3.Distance(playerObject.transform.position, safeSpawn),
                    Is.LessThan(0.001f));

                for (int frame = 0; frame < 240; frame++)
                {
                    controller.ProcessFrame(
                        Vector2.zero,
                        Vector2.zero,
                        jumpPressed: false,
                        sprintHeld: false,
                        lookInputIsPointerDelta: true,
                        gameplayInputAllowed: true,
                        StepSeconds);
                }

                Assert.That(playerObject.transform.position.y, Is.GreaterThan(-0.05f));
            }
            finally
            {
                if (playerObject != null)
                {
                    UnityEngine.Object.Destroy(playerObject);
                }

                UnityEngine.Object.Destroy(floor);
            }

            yield return null;
        }

        [Test]
        public void SimulationModesUiFocusAndSliderDragBlockWorldInput()
        {
            Assert.That(
                PlayerInputGate.Evaluate(
                    SimulationMode.LiveRecording,
                    uiHasFocus: false,
                    sliderIsDragging: false,
                    applicationHasFocus: true),
                Is.EqualTo(PlayerInputBlockReason.None));
            Assert.That(
                PlayerInputGate.Evaluate(
                    SimulationMode.Paused,
                    uiHasFocus: false,
                    sliderIsDragging: false,
                    applicationHasFocus: true) &
                PlayerInputBlockReason.Paused,
                Is.Not.EqualTo(PlayerInputBlockReason.None));
            Assert.That(
                PlayerInputGate.Evaluate(
                    SimulationMode.Playback,
                    uiHasFocus: false,
                    sliderIsDragging: false,
                    applicationHasFocus: true) &
                PlayerInputBlockReason.Playback,
                Is.Not.EqualTo(PlayerInputBlockReason.None));
            Assert.That(
                PlayerInputGate.Evaluate(
                    SimulationMode.Scrubbing,
                    uiHasFocus: false,
                    sliderIsDragging: false,
                    applicationHasFocus: true) &
                PlayerInputBlockReason.Scrubbing,
                Is.Not.EqualTo(PlayerInputBlockReason.None));

            PlayerInputBlockReason uiAndSlider = PlayerInputGate.Evaluate(
                SimulationMode.LiveRecording,
                uiHasFocus: true,
                sliderIsDragging: true,
                applicationHasFocus: true);
            Assert.That(
                uiAndSlider & PlayerInputBlockReason.UiFocus,
                Is.Not.EqualTo(PlayerInputBlockReason.None));
            Assert.That(
                uiAndSlider & PlayerInputBlockReason.SliderDrag,
                Is.Not.EqualTo(PlayerInputBlockReason.None));
            Assert.That(PlayerInputGate.AllowsGameplay(uiAndSlider), Is.False);
            Assert.That(PlayerInputGate.AllowsTimelineControls(uiAndSlider), Is.False);

            PlayerInputBlockReason paused = PlayerInputGate.Evaluate(
                SimulationMode.Paused,
                uiHasFocus: false,
                sliderIsDragging: false,
                applicationHasFocus: true);
            Assert.That(PlayerInputGate.AllowsGameplay(paused), Is.False);
            Assert.That(
                PlayerInputGate.AllowsTimelineControls(paused),
                Is.True,
                "Pause/Replay controls must remain able to leave a blocked timeline mode.");
        }

        [UnityTest]
        public IEnumerator CursorUiTransitionsAndFireDragLockUseTheSameGate()
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.Polygon17Scene);
            Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0));
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
            yield return null;

            PlayerInputRouter router =
                UnityEngine.Object.FindFirstObjectByType<PlayerInputRouter>(
                    FindObjectsInactive.Include);
            Assert.That(router, Is.Not.Null);
            Assert.That(router.InputActions.FindActionMap("UI", true).enabled, Is.True);

            router.RefreshBlockReasonsForTests(
                SimulationMode.LiveRecording,
                uiFocus: false,
                sliderDrag: false,
                applicationFocused: true);
            Assert.That(router.GameplayInputAllowed, Is.True);
            Assert.That(router.DesiredCursorLockMode, Is.EqualTo(CursorLockMode.Locked));
            Assert.That(router.DesiredCursorVisible, Is.False);

            long fireCount = router.FireRequestCount;
            Assert.That(
                router.TryDispatchCommandForTests(
                    PlayerCommandKind.Fire,
                    SimulationMode.LiveRecording,
                    uiFocus: true,
                    sliderDrag: true,
                    applicationFocused: true),
                Is.False,
                "Dragging a UI slider must never dispatch Fire.");
            Assert.That(router.FireRequestCount, Is.EqualTo(fireCount));
            Assert.That(router.GameplayInputAllowed, Is.False);
            Assert.That(router.DesiredCursorLockMode, Is.EqualTo(CursorLockMode.None));
            Assert.That(router.DesiredCursorVisible, Is.True);

            router.RefreshBlockReasonsForTests(
                SimulationMode.Paused,
                uiFocus: false,
                sliderDrag: false,
                applicationFocused: true);
            Assert.That(router.GameplayInputAllowed, Is.False);
            Assert.That(router.DesiredCursorLockMode, Is.EqualTo(CursorLockMode.None));
            Assert.That(router.InputActions.FindActionMap("UI", true).enabled, Is.True);

            router.RefreshBlockReasonsForTests(
                SimulationMode.LiveRecording,
                uiFocus: false,
                sliderDrag: false,
                applicationFocused: true);
            Assert.That(router.GameplayInputAllowed, Is.True);
            Assert.That(router.DesiredCursorLockMode, Is.EqualTo(CursorLockMode.Locked));
        }

        [UnityTest]
        public IEnumerator PolygonAndPerformanceLabEachHaveSafePlayerAndOneAudioListener()
        {
            string[] scenePaths =
            {
                ImpactLabProjectPaths.Polygon17Scene,
                ImpactLabProjectPaths.PerformanceLabScene
            };
            for (int sceneIndex = 0; sceneIndex < scenePaths.Length; sceneIndex++)
            {
                int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePaths[sceneIndex]);
                Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0), scenePaths[sceneIndex]);
                yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
                yield return null;
                yield return new WaitForFixedUpdate();

                Scene scene = SceneManager.GetActiveScene();
                FirstPersonPlayerController[] players =
                    GetSceneComponents<FirstPersonPlayerController>(scene);
                Camera[] cameras = GetSceneComponents<Camera>(scene);
                AudioListener[] listeners = GetSceneComponents<AudioListener>(scene);
                Assert.That(players, Has.Length.EqualTo(1), scenePaths[sceneIndex]);
                Assert.That(cameras, Has.Length.EqualTo(2), scenePaths[sceneIndex]);
                Assert.That(listeners, Has.Length.EqualTo(1), scenePaths[sceneIndex]);
                Assert.That(listeners[0].transform.IsChildOf(players[0].transform), Is.True);
                Assert.That(players[0].HasSafeSpawn, Is.True);
                Assert.That(players[0].transform.position.y, Is.GreaterThan(0f));
                Assert.That(players[0].GetComponent<Rigidbody>(), Is.Null);
            }
        }

        private static GameObject CreateControllerFixture(Vector3 position)
        {
            var root = new GameObject("Stage15 Controller Fixture");
            root.SetActive(false);
            root.transform.position = position;
            CharacterController capsule = root.AddComponent<CharacterController>();
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.height = 1.8f;
            capsule.radius = 0.32f;
            capsule.stepOffset = 0.3f;
            capsule.skinWidth = 0.03f;

            var pitchObject = new GameObject("Pitch Pivot");
            pitchObject.transform.SetParent(root.transform, false);
            pitchObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            FirstPersonPlayerController controller =
                root.AddComponent<FirstPersonPlayerController>();
            FieldInfo pitchField = typeof(FirstPersonPlayerController).GetField(
                "pitchPivot",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(pitchField, Is.Not.Null);
            pitchField.SetValue(controller, pitchObject.transform);
            root.SetActive(true);
            return root;
        }

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int count = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                count += roots[rootIndex].GetComponentsInChildren<T>(true).Length;
            }

            var result = new T[count];
            int writeIndex = 0;
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex].GetComponentsInChildren<T>(true);
                for (int index = 0; index < components.Length; index++)
                {
                    result[writeIndex++] = components[index];
                }
            }

            return result;
        }
    }
}
