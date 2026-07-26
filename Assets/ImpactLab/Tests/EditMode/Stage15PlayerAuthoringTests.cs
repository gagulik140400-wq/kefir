using System;
using System.IO;
using ImpactLab.Player;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage15PlayerAuthoringTests
    {
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";

        private SceneSetup[] previousSceneSetup;

        [SetUp]
        public void SetUp()
        {
            previousSceneSetup = EditorSceneManager.GetSceneManagerSetup();
        }

        [TearDown]
        public void TearDown()
        {
            if (previousSceneSetup != null && previousSceneSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(previousSceneSetup);
            }
        }

        [Test]
        public void InputActionsContainCompleteGameplayAndPreservedUiMaps()
        {
            InputActionAsset asset =
                AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.actionMaps.Count, Is.EqualTo(2));

            InputActionMap gameplay = asset.FindActionMap("Gameplay", true);
            InputActionMap ui = asset.FindActionMap("UI", true);
            Assert.That(asset.FindActionMap("Player", false), Is.Null);
            string[] required =
            {
                "Move",
                "Look",
                "Jump",
                "Sprint",
                "Fire",
                "Aim",
                "Reload",
                "WeaponSlot1",
                "WeaponSlot2",
                "WeaponSlot3",
                "WeaponSlot4",
                "WeaponNext",
                "WeaponPrevious",
                "TargetNext",
                "TargetPrevious",
                "RestoreCurrent",
                "RestoreAll",
                "ToggleReplay",
                "TogglePause"
            };
            Assert.That(gameplay.actions.Count, Is.EqualTo(required.Length));
            for (int index = 0; index < required.Length; index++)
            {
                Assert.That(gameplay.FindAction(required[index], false), Is.Not.Null, required[index]);
            }

            Assert.That(HasBinding(gameplay.FindAction("Move"), "<Keyboard>/w"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("Move"), "<Keyboard>/a"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("Move"), "<Keyboard>/s"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("Move"), "<Keyboard>/d"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("Look"), "<Mouse>/delta"), Is.True);
            Assert.That(HasDirectionalWheelBinding(
                gameplay.FindAction("WeaponNext"),
                expectsNegativeDirection: false), Is.True);
            Assert.That(HasDirectionalWheelBinding(
                gameplay.FindAction("WeaponPrevious"),
                expectsNegativeDirection: true), Is.True);

            // Stage 15 must not regenerate the already wired UI map or its persistent references.
            Assert.That(ui.id, Is.EqualTo(new Guid("272f6d14-89ba-496f-b7ff-215263d3219f")));
            Assert.That(
                ui.FindAction("Click", true).id,
                Is.EqualTo(new Guid("3c7022bf-7922-4f7c-a998-c437916075ad")));
            Assert.That(ui.FindAction("Navigate", false), Is.Not.Null);
            Assert.That(ui.FindAction("Cancel", false), Is.Not.Null);
            Assert.That(ui.FindAction("ScrollWheel", false), Is.Not.Null);
        }

        [Test]
        public void PlayerPrefabUsesCharacterControllerFourFloatingSlotsAndUrpStack()
        {
            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            Assert.That(playerWeaponLayer, Is.GreaterThanOrEqualTo(8));
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Assert.That(root, Is.Not.Null);
            try
            {
                Assert.That(root.GetComponents<CharacterController>(), Has.Length.EqualTo(1));
                Assert.That(root.GetComponents<Rigidbody>(), Is.Empty);
                Assert.That(
                    root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    Is.Empty,
                    "No third-person body, legs or unapproved rigged hands may ship in Stage 15.");

                FirstPersonPlayerController controller =
                    root.GetComponent<FirstPersonPlayerController>();
                PlayerInputRouter router = root.GetComponent<PlayerInputRouter>();
                PlayerWeaponViewmodel viewmodel = root.GetComponent<PlayerWeaponViewmodel>();
                FirstPersonCameraRig rig = root.GetComponent<FirstPersonCameraRig>();
                Assert.That(controller, Is.Not.Null);
                Assert.That(router, Is.Not.Null);
                Assert.That(viewmodel, Is.Not.Null);
                Assert.That(rig, Is.Not.Null);
                Assert.That(router.InputActions,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath)));

                Assert.That(
                    root.GetComponentsInChildren<Camera>(true),
                    Has.Length.EqualTo(2));
                Assert.That(
                    root.GetComponentsInChildren<AudioListener>(true),
                    Has.Length.EqualTo(1));
                Assert.That(rig.WorldCamera.CompareTag("MainCamera"), Is.True);
                Assert.That(rig.WeaponCamera.CompareTag("MainCamera"), Is.False);
                Assert.That(rig.WeaponCamera.GetComponent<AudioListener>(), Is.Null);
                Assert.That(
                    rig.WorldCamera.cullingMask & (1 << playerWeaponLayer),
                    Is.EqualTo(0));
                Assert.That(
                    rig.WeaponCamera.cullingMask,
                    Is.EqualTo(1 << playerWeaponLayer));

                UniversalAdditionalCameraData worldData =
                    rig.WorldCamera.GetUniversalAdditionalCameraData();
                UniversalAdditionalCameraData weaponData =
                    rig.WeaponCamera.GetUniversalAdditionalCameraData();
                Assert.That(worldData.renderType, Is.EqualTo(CameraRenderType.Base));
                Assert.That(weaponData.renderType, Is.EqualTo(CameraRenderType.Overlay));
                Assert.That(worldData.cameraStack, Has.Count.EqualTo(1));
                Assert.That(worldData.cameraStack[0], Is.SameAs(rig.WeaponCamera));

                for (int index = 0; index < PlayerWeaponViewmodel.RequiredSlotCount; index++)
                {
                    GameObject slot = viewmodel.GetSlotRoot(index);
                    Assert.That(slot, Is.Not.Null, "slot " + (index + 1));
                    Assert.That(slot.activeSelf, Is.EqualTo(index == 0));
                    Assert.That(slot.GetComponentsInChildren<Renderer>(true), Is.Not.Empty);
                    Assert.That(slot.GetComponentsInChildren<Collider>(true), Is.Empty);
                    AssertLayerRecursively(slot, playerWeaponLayer);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void PlayerWeaponLayerIsExcludedFromEveryPhysicsLayer()
        {
            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            Assert.That(playerWeaponLayer, Is.GreaterThanOrEqualTo(8));
            for (int layer = 0; layer < 32; layer++)
            {
                Assert.That(
                    Physics.GetIgnoreLayerCollision(playerWeaponLayer, layer),
                    Is.True,
                    "PlayerWeapon must ignore layer " + layer);
            }
        }

        [Test]
        public void PlayerSetupIsIdempotentAndBothScenesValidate()
        {
            string first = ImpactLab.Editor.ImpactLabStage15PlayerSetup.RunForTests();
            string second = ImpactLab.Editor.ImpactLabStage15PlayerSetup.RunForTests();
            Assert.That(first, Is.Not.Empty);
            Assert.That(second, Is.EqualTo(first));
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage15PlayerSetup.ValidateForTests);
        }

        [TestCase(ImpactLabProjectPaths.Polygon17Scene)]
        [TestCase(ImpactLabProjectPaths.PerformanceLabScene)]
        public void ManagedSceneContainsPlayerDeckTwoCamerasAndOneListener(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            FirstPersonPlayerController[] players =
                GetSceneComponents<FirstPersonPlayerController>(scene);
            Camera[] cameras = GetSceneComponents<Camera>(scene);
            AudioListener[] listeners = GetSceneComponents<AudioListener>(scene);
            Rigidbody[] playerBodies =
                players[0].GetComponentsInChildren<Rigidbody>(includeInactive: true);
            Assert.That(players, Has.Length.EqualTo(1));
            Assert.That(cameras, Has.Length.EqualTo(2));
            Assert.That(listeners, Has.Length.EqualTo(1));
            Assert.That(playerBodies, Is.Empty);
            Assert.That(listeners[0].transform.IsChildOf(players[0].transform), Is.True);

            SceneIdentity identity = GetSceneComponents<SceneIdentity>(scene)[0];
            Transform deck = identity.transform.Find("Stage15 Player Navigation Deck");
            Assert.That(deck, Is.Not.Null);
            Assert.That(deck.GetComponent<BoxCollider>(), Is.Not.Null);
            Assert.That(players[0].transform.position.y, Is.GreaterThan(deck.position.y));
        }

        [Test]
        public void PlayerRuntimeSourcesDoNotUseDeprecatedLegacyInput()
        {
            string[] sourceGuids = AssetDatabase.FindAssets(
                "t:MonoScript",
                new[] { "Assets/ImpactLab/Runtime/Player" });
            Assert.That(sourceGuids, Is.Not.Empty);
            for (int index = 0; index < sourceGuids.Length; index++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(sourceGuids[index]);
                if (!assetPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string absolutePath = Path.GetFullPath(assetPath);
                string source = File.ReadAllText(absolutePath);
                Assert.That(source, Does.Not.Contain("UnityEngine.Input."));
                Assert.That(source, Does.Not.Contain("Input.GetAxis"));
                Assert.That(source, Does.Not.Contain("Input.GetButton"));
                Assert.That(source, Does.Not.Contain("Input.GetKey"));
                Assert.That(source, Does.Not.Contain("Input.mousePosition"));
            }
        }

        [Test]
        public void TargetSelectionWrapsInStableIdOrderWithoutAllocatingAList()
        {
            var firstObject = new GameObject("Stage15 Target 10");
            var secondObject = new GameObject("Stage15 Target 20");
            using (var clock = new SimulationClock(0.02d, 15015u))
            using (var service = new TargetService(clock))
            {
                try
                {
                    ImpactLab.Deformation.DeformableMesh first =
                        firstObject.AddComponent<ImpactLab.Deformation.DeformableMesh>();
                    ImpactLab.Deformation.DeformableMesh second =
                        secondObject.AddComponent<ImpactLab.Deformation.DeformableMesh>();
                    SetStableTargetId(first, 10u);
                    SetStableTargetId(second, 20u);
                    Assert.That(service.RegisterTarget(second), Is.True);
                    Assert.That(service.RegisterTarget(first), Is.True);
                    Assert.That(service.TrySetCurrentTarget(10u), Is.True);
                    Assert.That(service.CurrentTargetId, Is.EqualTo(10u));

                    Assert.That(service.TrySelectNextTarget(out uint selected), Is.True);
                    Assert.That(selected, Is.EqualTo(20u));
                    Assert.That(service.TrySelectNextTarget(out selected), Is.True);
                    Assert.That(selected, Is.EqualTo(10u));
                    Assert.That(service.TrySelectPreviousTarget(out selected), Is.True);
                    Assert.That(selected, Is.EqualTo(20u));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(firstObject);
                    UnityEngine.Object.DestroyImmediate(secondObject);
                }
            }
        }

        private static bool HasBinding(InputAction action, string path)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                if (string.Equals(
                        action.bindings[index].path,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasDirectionalWheelBinding(
            InputAction action,
            bool expectsNegativeDirection)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                if (!string.Equals(
                        binding.path,
                        "<Mouse>/scroll/y",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string processors = binding.processors ?? string.Empty;
                string expectedMinimum = expectsNegativeDirection
                    ? "min=-1"
                    : "min=0";
                string expectedMaximum = expectsNegativeDirection
                    ? "max=0"
                    : "max=1";
                return
                    binding.isPartOfComposite &&
                    processors.IndexOf(
                        "clamp",
                        StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMinimum,
                        StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMaximum,
                        StringComparison.OrdinalIgnoreCase) >= 0;
            }

            return false;
        }

        private static void AssertLayerRecursively(GameObject root, int expectedLayer)
        {
            Assert.That(root.layer, Is.EqualTo(expectedLayer), root.name);
            for (int index = 0; index < root.transform.childCount; index++)
            {
                AssertLayerRecursively(root.transform.GetChild(index).gameObject, expectedLayer);
            }
        }

        private static void SetStableTargetId(
            ImpactLab.Deformation.DeformableMesh target,
            uint targetId)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty("stableTargetId");
            Assert.That(property, Is.Not.Null);
            property.longValue = targetId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
