using System;
using System.Collections.Generic;
using ImpactLab.Deformation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor.Validation
{
    /// <summary>
    /// Read-only cross-scene audit for operational readiness. It complements the detailed
    /// Polygon17 validator; it does not repair or serialize project content.
    /// </summary>
    public static class ImpactLabProjectValidator
    {
        [MenuItem("Impact Lab/Validate Project (Read Only)", priority = 105)]
        public static void ValidateFromMenu()
        {
            ImpactLabProjectValidationReport report = RunForTests();
            if (report.IsValid)
            {
                Debug.Log(report.ToString());
            }
            else
            {
                Debug.LogError(report.ToString());
            }
        }

        public static void RunBatch()
        {
            ImpactLabProjectValidationReport report = RunForTests();
            Debug.Log(report.ToString());
            if (!report.IsValid)
            {
                throw new InvalidOperationException(report.ToString());
            }
        }

        public static ImpactLabProjectValidationReport RunForTests()
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            try
            {
                ImpactLabProjectSetup.ValidateProjectForTests();
            }
            catch (Exception exception)
            {
                errors.Add("Project scaffold: " + exception.Message);
            }

            Polygon17ValidationReport polygon = Polygon17Validator.RunForTests();
            for (int index = 0; index < polygon.Errors.Length; index++)
            {
                errors.Add(polygon.Errors[index]);
            }

            for (int index = 0; index < polygon.Warnings.Length; index++)
            {
                warnings.Add(polygon.Warnings[index]);
            }

            Scene bootstrap = default;
            Scene polygonScene = default;
            try
            {
                bootstrap = EditorSceneManager.OpenScene(
                    ImpactLabProjectPaths.BootstrapScene,
                    OpenSceneMode.Additive);
                polygonScene = EditorSceneManager.OpenScene(
                    ImpactLabProjectPaths.Polygon17Scene,
                    OpenSceneMode.Additive);
                ValidateSceneReferences(polygonScene, errors, warnings);
                ValidateSingletonInfrastructure(bootstrap, polygonScene, errors);
            }
            finally
            {
                if (polygonScene.IsValid() && polygonScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(polygonScene, true);
                }

                if (bootstrap.IsValid() && bootstrap.isLoaded)
                {
                    EditorSceneManager.CloseScene(bootstrap, true);
                }
            }

            return new ImpactLabProjectValidationReport(
                errors.ToArray(), warnings.ToArray());
        }

        private static void ValidateSceneReferences(
            Scene scene,
            List<string> errors,
            List<string> warnings)
        {
            var targetIds = new HashSet<uint>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                Component[] components = roots[rootIndex].GetComponentsInChildren<Component>(true);
                for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
                {
                    if (components[componentIndex] == null)
                    {
                        errors.Add("Missing script on " + roots[rootIndex].name + ".");
                    }
                }

                DeformableMesh[] targets =
                    roots[rootIndex].GetComponentsInChildren<DeformableMesh>(true);
                for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
                {
                    DeformableMesh target = targets[targetIndex];
                    if (target.StableTargetId == 0u || !targetIds.Add(target.StableTargetId))
                    {
                        errors.Add("Invalid or duplicate stable target ID on " + target.name + ".");
                    }

                    MeshFilter filter = target.GetComponent<MeshFilter>();
                    if (target.DeformationProfile == null || target.BakeData == null ||
                        filter == null || filter.sharedMesh == null)
                    {
                        errors.Add("Missing deformation readiness reference on " + target.name + ".");
                    }

                    if (target.DeformationProfile != null &&
                        target.DeformationProfile.ColliderPolicy != ColliderUpdatePolicy.StaticProxy &&
                        target.GetComponent<MeshCollider>() == null)
                    {
                        errors.Add("Missing dynamic MeshCollider on " + target.name + ".");
                    }

                    if (GameObjectUtility.GetStaticEditorFlags(target.gameObject) != 0)
                    {
                        warnings.Add("Static flags on deformable target " + target.name + ".");
                    }
                }
            }
        }

        private static void ValidateSingletonInfrastructure(
            Scene bootstrap,
            Scene polygon,
            List<string> errors)
        {
            int bootstrapCount = CountComponents<ServiceBootstrap>(bootstrap) +
                CountComponents<ServiceBootstrap>(polygon);
            int eventSystemCount = CountComponents<EventSystem>(bootstrap) +
                CountComponents<EventSystem>(polygon);
            int audioListenerCount = CountComponents<AudioListener>(bootstrap) +
                CountComponents<AudioListener>(polygon);
            if (bootstrapCount != 1)
            {
                errors.Add("Expected exactly one ServiceBootstrap, found " + bootstrapCount + ".");
            }

            if (eventSystemCount != 1)
            {
                errors.Add("Expected exactly one EventSystem, found " + eventSystemCount + ".");
            }

            if (audioListenerCount != 1)
            {
                errors.Add("Expected exactly one AudioListener, found " + audioListenerCount + ".");
            }
        }

        private static int CountComponents<T>(Scene scene) where T : Component
        {
            int count = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                count += roots[rootIndex].GetComponentsInChildren<T>(true).Length;
            }

            return count;
        }
    }

    public sealed class ImpactLabProjectValidationReport
    {
        internal ImpactLabProjectValidationReport(string[] errors, string[] warnings)
        {
            Errors = errors ?? Array.Empty<string>();
            Warnings = warnings ?? Array.Empty<string>();
        }

        public string[] Errors { get; }
        public string[] Warnings { get; }
        public bool IsValid => Errors.Length == 0;

        public override string ToString()
        {
            return "[ImpactLab] Project validation " +
                (IsValid ? "PASSED" : "FAILED") +
                " — errors=" + Errors.Length + ", warnings=" + Warnings.Length + ".";
        }
    }
}
