using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Tests.EditMode
{
    public sealed class ProjectScaffoldSmokeTests
    {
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
        public void RuntimeAssemblyLoads()
        {
            Assert.That(typeof(ServiceBootstrap).Assembly.GetName().Name, Is.EqualTo("ImpactLab.Runtime"));
        }

        [Test]
        public void PlayerDependencyGraphExcludesEditorAndTestAssemblies()
        {
            UnityEditor.Compilation.Assembly[] assemblies =
                CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);
            bool runtimeFound = false;
            bool editorFound = false;

            for (int i = 0; i < assemblies.Length; i++)
            {
                UnityEditor.Compilation.Assembly assembly = assemblies[i];
                runtimeFound |= assembly.name == "ImpactLab.Runtime";
                editorFound |= assembly.name == "ImpactLab.Editor";

                if (assembly.name != "ImpactLab.Runtime")
                {
                    continue;
                }

                for (int referenceIndex = 0;
                     referenceIndex < assembly.assemblyReferences.Length;
                     referenceIndex++)
                {
                    string referenceName = assembly.assemblyReferences[referenceIndex].name;
                    Assert.That(referenceName, Is.Not.EqualTo("ImpactLab.Editor"));
                    Assert.That(referenceName, Does.Not.StartWith("ImpactLab.Tests."));
                }
            }

            Assert.That(runtimeFound, Is.True, "ImpactLab.Runtime is missing from player assemblies.");
            Assert.That(editorFound, Is.False, "ImpactLab.Editor leaked into player assemblies.");
        }

        [Test]
        public void ProjectSetupIsIdempotent()
        {
            Assert.DoesNotThrow(ImpactLab.Editor.ImpactLabProjectSetup.EnsureProjectStructureForTests);
            Assert.DoesNotThrow(ImpactLab.Editor.ImpactLabProjectSetup.EnsureProjectStructureForTests);
            Assert.DoesNotThrow(ImpactLab.Editor.ImpactLabProjectSetup.ValidateProjectForTests);
        }

        [Test]
        public void ProjectSetupRejectsAndRepairsDisabledBootstrapContract()
        {
            try
            {
                Scene scene = EditorSceneManager.OpenScene(
                    ImpactLabProjectPaths.BootstrapScene,
                    OpenSceneMode.Single);
                SceneIdentity identity = Object.FindFirstObjectByType<SceneIdentity>(
                    FindObjectsInactive.Include);
                Assert.That(identity, Is.Not.Null);
                ServiceBootstrap bootstrap = identity.GetComponent<ServiceBootstrap>();
                BootstrapSceneLoader loader = identity.GetComponent<BootstrapSceneLoader>();
                BootstrapStatusView statusView = identity.GetComponentInChildren<BootstrapStatusView>(true);
                Assert.That(bootstrap, Is.Not.Null);
                Assert.That(loader, Is.Not.Null);
                Assert.That(statusView, Is.Not.Null);

                SetSerializedBoolean(bootstrap, "persistAcrossScenes", false);
                SetSerializedBoolean(loader, "loadMainSceneOnStart", false);
                bootstrap.enabled = false;
                loader.enabled = false;
                statusView.enabled = false;
                identity.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);

                Assert.Throws<System.InvalidOperationException>(
                    ImpactLab.Editor.ImpactLabProjectSetup.ValidateProjectForTests);
                Assert.DoesNotThrow(
                    ImpactLab.Editor.ImpactLabProjectSetup.EnsureProjectStructureForTests);
                Assert.DoesNotThrow(
                    ImpactLab.Editor.ImpactLabProjectSetup.ValidateProjectForTests);

                scene = EditorSceneManager.OpenScene(
                    ImpactLabProjectPaths.BootstrapScene,
                    OpenSceneMode.Single);
                identity = Object.FindFirstObjectByType<SceneIdentity>(FindObjectsInactive.Include);
                bootstrap = identity.GetComponent<ServiceBootstrap>();
                loader = identity.GetComponent<BootstrapSceneLoader>();
                statusView = identity.GetComponentInChildren<BootstrapStatusView>(true);

                Assert.That(identity.gameObject.activeSelf, Is.True);
                Assert.That(bootstrap.enabled, Is.True);
                Assert.That(loader.enabled, Is.True);
                Assert.That(statusView.isActiveAndEnabled, Is.True);
                Assert.That(ReadSerializedBoolean(bootstrap, "persistAcrossScenes"), Is.True);
                Assert.That(ReadSerializedBoolean(loader, "loadMainSceneOnStart"), Is.True);
            }
            finally
            {
                ImpactLab.Editor.ImpactLabProjectSetup.EnsureProjectStructureForTests();
            }
        }

        [TestCase(ImpactLabProjectPaths.BootstrapScene)]
        [TestCase(ImpactLabProjectPaths.Polygon17Scene)]
        [TestCase(ImpactLabProjectPaths.PerformanceLabScene)]
        public void ManagedSceneCanBeOpenedAndSaved(string scenePath)
        {
            bool saved = ImpactLab.Editor.ImpactLabProjectSetup.OpenAndSaveSceneForTests(scenePath);
            Assert.That(saved, Is.True, $"Scene could not be saved: {scenePath}");
        }

        [Test]
        public void PerformanceLabHasExactlyOneDevelopmentClockStatusOnManagedRoot()
        {
            Scene scene = EditorSceneManager.OpenScene(
                ImpactLabProjectPaths.PerformanceLabScene,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            int viewCount = 0;
            SimulationClockStatusView foundView = null;
            SceneIdentity identity = null;

            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                SimulationClockStatusView[] views = roots[rootIndex]
                    .GetComponentsInChildren<SimulationClockStatusView>(includeInactive: true);
                for (int viewIndex = 0; viewIndex < views.Length; viewIndex++)
                {
                    viewCount++;
                    foundView = views[viewIndex];
                }

                SceneIdentity candidate = roots[rootIndex].GetComponent<SceneIdentity>();
                if (candidate != null)
                {
                    identity = candidate;
                }
            }

            Assert.That(viewCount, Is.EqualTo(1));
            Assert.That(identity, Is.Not.Null);
            Assert.That(foundView, Is.Not.Null);
            Assert.That(foundView.gameObject, Is.SameAs(identity.gameObject));
        }

        private static void SetSerializedBoolean(
            UnityEngine.Object target,
            string propertyName,
            bool value)
        {
            var serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            Assert.That(property, Is.Not.Null);
            property.boolValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool ReadSerializedBoolean(
            UnityEngine.Object target,
            string propertyName)
        {
            var serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            Assert.That(property, Is.Not.Null);
            return property.boolValue;
        }
    }
}
