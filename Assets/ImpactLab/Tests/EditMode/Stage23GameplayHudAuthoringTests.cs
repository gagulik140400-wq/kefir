using System;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Player;
using ImpactLab.Targets;
using ImpactLab.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage23GameplayHudAuthoringTests
    {
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";

        [Test]
        public void ProductionScenesContainOneFullyWiredHudAndOneUiInputModule()
        {
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene bootstrap = EnsureSceneLoaded(BootstrapScenePath);
                Scene polygon = EnsureSceneLoaded(PolygonScenePath);
                GameplayHudPresenter presenter =
                    FindSingleSceneComponent<GameplayHudPresenter>(polygon);

                Assert.That(presenter.InputRouter, Is.Not.Null);
                Assert.That(presenter.TargetGallery, Is.Not.Null);
                Assert.That(presenter.WeaponInventory, Is.Not.Null);
                Assert.That(presenter.WeaponController, Is.Not.Null);
                Assert.That(
                    presenter.TargetGallery,
                    Is.SameAs(
                        FindSingleSceneComponent<
                            Polygon17TargetGalleryController>(polygon)));
                Assert.That(
                    presenter.InputRouter,
                    Is.SameAs(
                        FindSingleSceneComponent<PlayerInputRouter>(polygon)));

                Assert.That(
                    presenter.TargetButtons,
                    Has.Length.EqualTo(
                        GameplayHudPresenter.RequiredTargetButtonCount));
                Assert.That(
                    presenter.WeaponButtons,
                    Has.Length.EqualTo(
                        GameplayHudPresenter.RequiredWeaponButtonCount));
                AssertRequiredButtonsAreAssignedOnce(presenter);
                Assert.That(
                    presenter.GetComponentsInChildren<Button>(true),
                    Has.Length.EqualTo(16),
                    "The hide/show controls button is part of the required 16-button HUD contract.");

                Canvas canvas = presenter.HudCanvas;
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
                Assert.That(canvas.worldCamera, Is.SameAs(presenter.WorldCamera));
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That(scaler, Is.Not.Null);
                Assert.That(
                    scaler.uiScaleMode,
                    Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
                Assert.That(
                    scaler.screenMatchMode,
                    Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight));
                Assert.That(scaler.matchWidthOrHeight, Is.InRange(0f, 1f));
                AssertReferenceScalerAtRequiredResolutions(scaler);

                TMP_Text[] labels = presenter.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(labels.Length, Is.GreaterThanOrEqualTo(12));
                for (int index = 0; index < labels.Length; index++)
                {
                    Assert.That(labels[index].font, Is.Not.Null, labels[index].name);
                    AssertAsciiOnly(labels[index].text, labels[index].name);
                }

                InputSystemUIInputModule[] inputModules =
                    FindComponentsAcrossScenes<InputSystemUIInputModule>(
                        bootstrap,
                        polygon);
                EventSystem[] eventSystems =
                    FindComponentsAcrossScenes<EventSystem>(bootstrap, polygon);
                Assert.That(inputModules, Has.Length.EqualTo(1));
                Assert.That(eventSystems, Has.Length.EqualTo(1));
                Assert.That(
                    inputModules[0].GetComponent<EventSystem>(),
                    Is.SameAs(eventSystems[0]));
                Assert.That(inputModules[0].actionsAsset, Is.Not.Null);
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [Test]
        public void HudCallbacksRouteThroughControllersAndHighlightUsesPropertyBlocks()
        {
            string presenterSource = ReadProjectFile(
                "Assets/ImpactLab/Runtime/UI/GameplayHudPresenter.cs");
            string gallerySource = ReadProjectFile(
                "Assets/ImpactLab/Runtime/Targets/Polygon17TargetGalleryController.cs");

            Assert.That(presenterSource, Does.Contain("onClick.AddListener"));
            Assert.That(presenterSource, Does.Contain("onClick.RemoveListener"));
            Assert.That(presenterSource, Does.Contain("inputRouter.TryIssueUiCommand"));
            Assert.That(presenterSource, Does.Not.Contain("targetGallery.TrySelectSlot("));
            Assert.That(presenterSource, Does.Not.Contain("weaponController.TrySelectSlot("));
            Assert.That(presenterSource, Does.Not.Contain("RestoreAllGalleryTargets("));

            Assert.That(gallerySource, Does.Contain("SetPropertyBlock("));
            Assert.That(gallerySource, Does.Not.Contain("sharedMaterial ="));
            Assert.That(gallerySource, Does.Not.Contain(".sharedMaterial.color"));
            Assert.That(gallerySource, Does.Not.Contain("System.Linq"));

            Assert.That((int)PlayerCommandKind.TargetSlot1, Is.EqualTo(14));
            Assert.That((int)PlayerCommandKind.TargetSlot5, Is.EqualTo(18));
            Assert.That(
                typeof(PlayerInputRouter).GetMethod(
                    nameof(PlayerInputRouter.TryIssueUiCommand)),
                Is.Not.Null);
        }

        private static void AssertRequiredButtonsAreAssignedOnce(
            GameplayHudPresenter presenter)
        {
            var buttons = new HashSet<Button>();
            AddUnique(buttons, presenter.PreviousTargetButton, "Previous target");
            AddUnique(buttons, presenter.NextTargetButton, "Next target");
            for (int index = 0; index < presenter.TargetButtons.Length; index++)
            {
                AddUnique(buttons, presenter.TargetButtons[index], "Target " + index);
            }

            AddUnique(buttons, presenter.RestoreCurrentButton, "Restore current");
            AddUnique(buttons, presenter.RestoreAllButton, "Restore all");
            AddUnique(buttons, presenter.ImmediateRestoreModeButton, "Immediate mode");
            AddUnique(buttons, presenter.SmoothRestoreModeButton, "Smooth mode");
            for (int index = 0; index < presenter.WeaponButtons.Length; index++)
            {
                AddUnique(buttons, presenter.WeaponButtons[index], "Weapon " + index);
            }

            Assert.That(buttons.Count, Is.EqualTo(15));
        }

        private static void AddUnique(
            HashSet<Button> buttons,
            Button button,
            string description)
        {
            Assert.That(button, Is.Not.Null, description);
            Assert.That(buttons.Add(button), Is.True, description + " reused another button.");
        }

        private static void AssertReferenceScalerAtRequiredResolutions(
            CanvasScaler scaler)
        {
            var resolutions = new[]
            {
                new Vector2(1920f, 1080f),
                new Vector2(1600f, 900f),
                new Vector2(1280f, 720f)
            };
            var expectedScales = new[] { 1f, 5f / 6f, 2f / 3f };
            for (int index = 0; index < resolutions.Length; index++)
            {
                float widthScale =
                    resolutions[index].x / scaler.referenceResolution.x;
                float heightScale =
                    resolutions[index].y / scaler.referenceResolution.y;
                float logarithmicScale = Mathf.Pow(
                    widthScale,
                    1f - scaler.matchWidthOrHeight) *
                    Mathf.Pow(
                        heightScale,
                        scaler.matchWidthOrHeight);
                Assert.That(
                    logarithmicScale,
                    Is.EqualTo(expectedScales[index]).Within(0.00001f),
                    resolutions[index].ToString());
            }
        }

        private static void AssertAsciiOnly(string value, string labelName)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            for (int index = 0; index < value.Length; index++)
            {
                Assert.That(
                    value[index],
                    Is.LessThanOrEqualTo((char)127),
                    labelName + " contains a non-ASCII authored glyph.");
            }
        }

        private static Scene EnsureSceneLoaded(string path)
        {
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene loaded = SceneManager.GetSceneAt(index);
                if (loaded.path == path && loaded.isLoaded)
                {
                    return loaded;
                }
            }

            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static T FindSingleSceneComponent<T>(Scene scene)
            where T : Component
        {
            T[] components = FindComponentsInScene<T>(scene);
            Assert.That(
                components,
                Has.Length.EqualTo(1),
                "Expected exactly one " + typeof(T).Name + " in " + scene.path + ".");
            return components[0];
        }

        private static T[] FindComponentsAcrossScenes<T>(
            Scene first,
            Scene second)
            where T : Component
        {
            T[] firstComponents = FindComponentsInScene<T>(first);
            T[] secondComponents = FindComponentsInScene<T>(second);
            var combined = new T[firstComponents.Length + secondComponents.Length];
            Array.Copy(firstComponents, combined, firstComponents.Length);
            Array.Copy(
                secondComponents,
                0,
                combined,
                firstComponents.Length,
                secondComponents.Length);
            return combined;
        }

        private static T[] FindComponentsInScene<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            var components = new List<T>();
            for (int index = 0; index < roots.Length; index++)
            {
                components.AddRange(
                    roots[index].GetComponentsInChildren<T>(true));
            }

            return components.ToArray();
        }

        private static string ReadProjectFile(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string absolute = Path.GetFullPath(
                Path.Combine(
                    projectRoot,
                    assetPath.Replace('/', Path.DirectorySeparatorChar)));
            string guardedRoot = Path.GetFullPath(projectRoot)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            Assert.That(
                absolute.StartsWith(
                    guardedRoot,
                    StringComparison.OrdinalIgnoreCase),
                Is.True);
            return File.ReadAllText(absolute);
        }
    }
}
