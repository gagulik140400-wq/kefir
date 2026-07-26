using System;
using System.IO;
using ImpactLab.Editor;
using ImpactLab.Editor.Validation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage22Polygon17ValidatorTests
    {
        private const string ValidatorAssetPath =
            "Assets/ImpactLab/Editor/Validation/Polygon17Validator.cs";

        [OneTimeSetUp]
        public void RestoreOwnedLayoutAfterLegacyAuthoringFixtures()
        {
            ImpactLabStage22PolygonSetup.RunForTests();
        }

        [Test]
        public void ValidatorIsIdempotentAndPreservesSceneBytesAndEditorSetup()
        {
            string scenePath = ResolveAssetPath(
                Polygon17Validator.ScenePath);
            byte[] bytesBefore = File.ReadAllBytes(scenePath);
            DateTime writeTimeBefore = File.GetLastWriteTimeUtc(scenePath);
            SceneSetup[] setupBefore =
                EditorSceneManager.GetSceneManagerSetup();
            string activePathBefore =
                SceneManager.GetActiveScene().path;
            bool[] dirtyBefore = CaptureDirtyStates();

            Polygon17ValidationReport first =
                Polygon17Validator.RunForTests();
            Polygon17ValidationReport second =
                Polygon17Validator.RunForTests();

            Assert.That(
                first.IsValid,
                Is.True,
                string.Join(Environment.NewLine, first.Errors));
            Assert.That(
                second.SemanticSignature,
                Is.EqualTo(first.SemanticSignature));
            CollectionAssert.AreEqual(
                bytesBefore,
                File.ReadAllBytes(scenePath),
                "Read-only validation changed Polygon17 bytes.");
            Assert.That(
                File.GetLastWriteTimeUtc(scenePath),
                Is.EqualTo(writeTimeBefore),
                "Read-only validation changed Polygon17 mtime.");
            AssertSceneSetupEqual(
                setupBefore,
                EditorSceneManager.GetSceneManagerSetup());
            Assert.That(
                SceneManager.GetActiveScene().path,
                Is.EqualTo(activePathBefore));
            CollectionAssert.AreEqual(
                dirtyBefore,
                CaptureDirtyStates(),
                "Read-only validation changed a loaded scene dirty flag.");
        }

        [Test]
        public void ReportCoversTheProductionLayoutContracts()
        {
            Polygon17ValidationReport report =
                Polygon17Validator.RunForTests();
            Assert.That(
                report.IsValid,
                Is.True,
                string.Join(Environment.NewLine, report.Errors));

            Polygon17ValidationMetrics metrics = report.Metrics;
            Assert.That(metrics.ZoneCount, Is.EqualTo(12));
            Assert.That(metrics.LogicalTargetCount, Is.EqualTo(5));
            Assert.That(metrics.ActiveTargetRootCount, Is.EqualTo(5));
            Assert.That(metrics.PrimitiveColliderCount, Is.GreaterThanOrEqualTo(12));
            Assert.That(metrics.BoundaryColliderCount, Is.GreaterThanOrEqualTo(7));
            Assert.That(metrics.CameraCount, Is.EqualTo(2));
            Assert.That(metrics.AudioListenerCount, Is.EqualTo(1));
            Assert.That(metrics.ClearSightlineCount, Is.EqualTo(3));
            Assert.That(metrics.EnvironmentMeshCount, Is.GreaterThan(0));
            Assert.That(metrics.FactoryMeshCount, Is.GreaterThan(0));
            Assert.That(metrics.CityMeshCount, Is.GreaterThan(0));
            Assert.That(metrics.LightCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(metrics.ReflectionProbeCount, Is.InRange(1, 2));
            Assert.That(metrics.LightProbeGroupCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(metrics.LightProbePositionCount, Is.GreaterThanOrEqualTo(12));
            Assert.That(metrics.VolumeCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(metrics.SignCount, Is.GreaterThanOrEqualTo(12));
        }

        [Test]
        public void ValidatorSourceContainsNoAuthoringOrPersistenceSurface()
        {
            string source = File.ReadAllText(
                ResolveAssetPath(ValidatorAssetPath));
            string[] forbidden =
            {
                "SaveScene(",
                "SaveScenes(",
                "MarkSceneDirty(",
                "EditorUtility.SetDirty(",
                "ApplyModifiedProperties(",
                "Undo.",
                "PrefabUtility.Save",
                "File.Write",
                "Directory.CreateDirectory"
            };

            for (int index = 0; index < forbidden.Length; index++)
            {
                StringAssert.DoesNotContain(
                    forbidden[index],
                    source,
                    "Validator must remain read-only.");
            }

            StringAssert.Contains("OpenSceneMode.Additive", source);
            StringAssert.DoesNotContain("OpenSceneMode.Single", source);
            Assert.That(
                typeof(Polygon17Validator).GetMethod(
                    nameof(Polygon17Validator.RunBatch)),
                Is.Not.Null);
        }

        private static bool[] CaptureDirtyStates()
        {
            var states = new bool[SceneManager.sceneCount];
            for (int index = 0; index < states.Length; index++)
            {
                states[index] = SceneManager.GetSceneAt(index).isDirty;
            }
            return states;
        }

        private static void AssertSceneSetupEqual(
            SceneSetup[] expected,
            SceneSetup[] actual)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.That(actual[index].path, Is.EqualTo(expected[index].path));
                Assert.That(
                    actual[index].isLoaded,
                    Is.EqualTo(expected[index].isLoaded));
                Assert.That(
                    actual[index].isActive,
                    Is.EqualTo(expected[index].isActive));
                Assert.That(
                    actual[index].isSubScene,
                    Is.EqualTo(expected[index].isSubScene));
            }
        }

        private static string ResolveAssetPath(string assetPath)
        {
            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;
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
                Is.True,
                "Resolved test path escaped D:\\Кеф.");
            return absolute;
        }
    }
}
