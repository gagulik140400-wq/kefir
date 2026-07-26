using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Editor
{
    public sealed class DeformationMeshBakerWindow : EditorWindow
    {
        private const string MenuPath = "Tools/Impact Lab/Stage 7/Deformation Mesh Baker";

        [SerializeField]
        private UnityEngine.Object target;

        [SerializeField]
        private float impactRadiusMeters = 0.20f;

        [SerializeField]
        private float positionEpsilonMeters = 0.0001f;

        private readonly List<DeformationMeshAuditResult> results =
            new List<DeformationMeshAuditResult>();

        private Vector2 scrollPosition;
        private string errorMessage = string.Empty;
        private string warningMessage = string.Empty;

        [MenuItem(MenuPath, priority = 700)]
        public static void OpenWindow()
        {
            var window = GetWindow<DeformationMeshBakerWindow>();
            window.titleContent = new GUIContent("Deformation Mesh Baker");
            window.minSize = new Vector2(510f, 560f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Stage 7 Mesh Audit", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Analysis is read-only. Non-readable meshes are inspected through the Editor MeshData API; " +
                "their importer settings and source assets are not changed.",
                MessageType.Info);

            target = EditorGUILayout.ObjectField(
                new GUIContent(
                    "Target",
                    "Mesh, MeshFilter, or GameObject/prefab containing one or more MeshFilter components."),
                target,
                typeof(UnityEngine.Object),
                true);
            impactRadiusMeters = EditorGUILayout.FloatField(
                new GUIContent(
                    "Impact Radius (m)",
                    "Outer geometry falloff radius in meters, not the smaller decal/core radius."),
                impactRadiusMeters);
            positionEpsilonMeters = EditorGUILayout.FloatField(
                new GUIContent(
                    "Coincident Epsilon (m)",
                    "Maximum local/world-space distance used to place render vertices in one displacement group."),
                positionEpsilonMeters);

            string validationMessage = GetInputValidationMessage();
            if (!string.IsNullOrEmpty(validationMessage))
            {
                EditorGUILayout.HelpBox(validationMessage, MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(validationMessage)))
            {
                if (GUILayout.Button("Analyze", GUILayout.Height(28f)))
                {
                    AnalyzeTarget();
                }
            }

            if (!string.IsNullOrEmpty(errorMessage))
            {
                EditorGUILayout.HelpBox(errorMessage, MessageType.Error);
            }

            if (!string.IsNullOrEmpty(warningMessage))
            {
                EditorGUILayout.HelpBox(warningMessage, MessageType.Warning);
            }

            if (results.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            for (int resultIndex = 0; resultIndex < results.Count; resultIndex++)
            {
                DrawResult(results[resultIndex], resultIndex + 1, results.Count);
            }

            EditorGUILayout.EndScrollView();
        }

        private void AnalyzeTarget()
        {
            results.Clear();
            errorMessage = string.Empty;
            warningMessage = string.Empty;

            try
            {
                if (target is Mesh mesh)
                {
                    results.Add(DeformationMeshAnalysis.Analyze(
                        mesh,
                        impactRadiusMeters,
                        positionEpsilonMeters));
                    return;
                }

                if (target is MeshFilter filter)
                {
                    results.Add(DeformationMeshAnalysis.Analyze(
                        filter,
                        impactRadiusMeters,
                        positionEpsilonMeters));
                    return;
                }

                if (target is GameObject gameObject)
                {
                    MeshFilter[] filters = gameObject.GetComponentsInChildren<MeshFilter>(true);
                    for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
                    {
                        if (filters[filterIndex].sharedMesh == null)
                        {
                            continue;
                        }

                        results.Add(DeformationMeshAnalysis.Analyze(
                            filters[filterIndex],
                            impactRadiusMeters,
                            positionEpsilonMeters));
                    }

                    SkinnedMeshRenderer[] skinnedRenderers =
                        gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    if (skinnedRenderers.Length > 0)
                    {
                        warningMessage =
                            "SkinnedMeshRenderer is outside the v1 target scope and was not audited as a deformation target.";
                    }

                    if (results.Count == 0)
                    {
                        throw new InvalidOperationException(
                            "The selected GameObject does not contain a MeshFilter with a Mesh.");
                    }

                    return;
                }

                throw new InvalidOperationException(
                    "Select a Mesh, MeshFilter, or GameObject/prefab containing MeshFilter components.");
            }
            catch (Exception exception)
            {
                results.Clear();
                errorMessage = exception.GetType().Name + ": " + exception.Message;
            }
        }

        private static void DrawResult(
            DeformationMeshAuditResult result,
            int displayIndex,
            int resultCount)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string prefix = resultCount > 1 ? displayIndex + "/" + resultCount + " — " : string.Empty;
                EditorGUILayout.LabelField(prefix + result.MeshName, EditorStyles.boldLabel);

                EditorGUILayout.LabelField("Geometry", EditorStyles.miniBoldLabel);
                DrawValue("Vertices", result.VertexCount.ToString("N0"));
                DrawValue("Triangles", result.TriangleCount.ToString("N0"));
                DrawValue("Submeshes", result.SubMeshCount.ToString("N0"));
                DrawValue("Non-triangle submeshes", result.NonTriangleSubMeshCount.ToString("N0"));
                DrawValue("Bounds center (m)", result.BoundsMeters.center.ToString("F4"));
                DrawValue("Bounds size (m)", result.BoundsMeters.size.ToString("F4"));
                DrawValue("UV0", result.HasUv0 ? "present" : "missing");
                DrawValue("Normals", result.HasNormals ? "present" : "missing");

                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField("Geometric edges and density", EditorStyles.miniBoldLabel);
                DrawValue("Unique geometric edges", result.UniqueGeometricEdgeCount.ToString("N0"));
                DrawValue("Mean edge (m)", FormatMeters(result.MeanEdgeLength));
                DrawValue("Median edge (m)", FormatMeters(result.MedianEdgeLength));
                DrawValue("Maximum edge (m)", FormatMeters(result.MaxEdgeLength));
                DrawValue(
                    "Conservative rings (R / max edge)",
                    result.ConservativeRingEstimate.ToString("F2"));
                DrawValue(
                    "Typical rings (R / median edge)",
                    result.TypicalRingEstimate.ToString("F2"));
                DrawRingAssessment(result);

                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField("Coincident vertices and seams", EditorStyles.miniBoldLabel);
                DrawValue("Displacement groups", result.DisplacementGroups.GroupCount.ToString("N0"));
                DrawValue("Coincident groups", result.CoincidentGroupCount.ToString("N0"));
                DrawValue("Vertices in coincident groups", result.CoincidentVertexCount.ToString("N0"));
                DrawValue("Duplicate render vertices", result.DuplicateVertexCount.ToString("N0"));
                DrawValue("UV seam groups", result.UvSeamGroupCount.ToString("N0"));
                DrawValue("Hard-normal groups", result.HardNormalGroupCount.ToString("N0"));

                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField("Topology diagnostics", EditorStyles.miniBoldLabel);
                DrawValue("Degenerate triangles", result.DegenerateTriangleCount.ToString("N0"));
                DrawValue("Boundary edges", result.BoundaryEdgeCount.ToString("N0"));
                DrawValue("Suspicious non-manifold edges", result.NonManifoldEdgeCount.ToString("N0"));
                DrawValue("Suspicious non-manifold vertices", result.NonManifoldVertexCount.ToString("N0"));

                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField("Object context", EditorStyles.miniBoldLabel);
                DrawValue("Renderer type", result.RendererType);
                DrawValue("Mesh readable", result.IsReadable ? "yes" : "no");
                DrawValue("Static flags", result.IsStatic ? result.StaticFlags.ToString() : "none");
                DrawValue("Local scale", result.LocalScale.ToString("F5"));
                DrawValue("World basis scale", result.WorldScale.ToString("F5"));
                DrawValue("Negative scale", result.HasNegativeScale ? "YES" : "no");
                DrawValue("Non-uniform scale", result.HasNonUniformScale ? "YES" : "no");
                DrawValue("Shear/skew", result.HasShear ? "YES" : "no");

                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField("Relative rebuild cost", EditorStyles.miniBoldLabel);
                DrawValue(
                    "Full normal work",
                    result.NormalWorkUnits.ToString("N0") + " units — " + result.NormalCostBand);
                DrawValue(
                    "Collider cook work",
                    result.ColliderWorkUnits.ToString("N0") + " units — " + result.ColliderCostBand);
                EditorGUILayout.HelpBox(
                    "Work units are topology-relative comparison values, not measured milliseconds. " +
                    "Actual timings must be profiled on the test machine.",
                    MessageType.None);
            }
        }

        private static void DrawRingAssessment(DeformationMeshAuditResult result)
        {
            if (result.TypicalRingEstimate >= 4f && result.TypicalRingEstimate <= 6f)
            {
                EditorGUILayout.HelpBox(
                    "Preferred density band: the typical estimate is within approximately 4–6 rings.",
                    MessageType.Info);
            }
            else if (result.TypicalRingEstimate >= 4f && result.TypicalRingEstimate <= 6.6f)
            {
                EditorGUILayout.HelpBox(
                    "Upper transition band: typical density is close to the approximately 4–6-ring target. " +
                    "Record a target-specific justification before PASS.",
                    MessageType.Warning);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Generic density warning: the typical estimate is outside the 4.0–6.6 authoring band. " +
                    "An anisotropic target needs explicit directional measurements; otherwise retessellate.",
                    MessageType.Warning);
            }

            if (result.ConservativeRingEstimate < 4f)
            {
                EditorGUILayout.HelpBox(
                    "Maximum-edge warning: R/maxEdge is below four. Long diagonals or silhouette transitions " +
                    "must be reviewed explicitly; this value alone is not a target-specific PASS/FAIL.",
                    MessageType.Warning);
            }
        }

        private static void DrawValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, value);
        }

        private static string FormatMeters(float value)
        {
            return value.ToString("F6");
        }

        private string GetInputValidationMessage()
        {
            if (target == null)
            {
                return "Select an audit target.";
            }

            if (!IsFinitePositive(impactRadiusMeters))
            {
                return "Impact Radius must be finite and greater than zero meters.";
            }

            if (!IsFinitePositive(positionEpsilonMeters))
            {
                return "Coincident Epsilon must be finite and greater than zero meters.";
            }

            if (positionEpsilonMeters >= impactRadiusMeters)
            {
                return "Coincident Epsilon must be smaller than the impact radius.";
            }

            if (!(target is Mesh) && !(target is MeshFilter) && !(target is GameObject))
            {
                return "Target must be a Mesh, MeshFilter, or GameObject/prefab.";
            }

            return string.Empty;
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
