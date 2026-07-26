using System;
using ImpactLab.Deformation;
using ImpactLab.Replay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Deliberately small operational view of the scene's existing deformation and replay
    /// diagnostics. It does not own a second data model or mutate source assets.
    /// </summary>
    public sealed class ImpactLabWindow : EditorWindow
    {
        private const string MenuPath = "Impact Lab/Impact Lab Window";

        [SerializeField]
        private float testRadiusMeters = 0.18f;

        [SerializeField]
        private float testDepthMeters = 0.025f;

        private Vector2 scrollPosition;

        [MenuItem(MenuPath, priority = 110)]
        public static void OpenWindow()
        {
            var window = GetWindow<ImpactLabWindow>();
            window.titleContent = new GUIContent("Impact Lab");
            window.minSize = new Vector2(620f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.hierarchyChanged += Repaint;
            EditorApplication.update += Repaint;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Repaint;
            EditorApplication.update -= Repaint;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Impact Lab", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Test Dent uses the existing runtime mesh clone only. It never writes an FBX, " +
                "Mesh asset, or shared material. Undo restores editor-time preview operations.",
                MessageType.Info);

            testRadiusMeters = EditorGUILayout.Slider(
                new GUIContent("Test radius (m)"), testRadiusMeters, 0.01f, 0.5f);
            testDepthMeters = EditorGUILayout.Slider(
                new GUIContent("Test depth (m)"), testDepthMeters, 0.001f, 0.15f);

            DeformableMesh[] targets = FindSceneTargets();
            DrawReplayMemory();
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(
                "Open scene targets: " + targets.Length,
                EditorStyles.miniBoldLabel);

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            for (int index = 0; index < targets.Length; index++)
            {
                DrawTarget(targets[index]);
            }

            EditorGUILayout.EndScrollView();
            using (new EditorGUI.DisabledScope(targets.Length == 0 || Application.isPlaying))
            {
                if (GUILayout.Button("Restore All", GUILayout.Height(24f)))
                {
                    RestoreAll(targets);
                }
            }
        }

        private void DrawTarget(DeformableMesh target)
        {
            if (target == null)
            {
                return;
            }

            MeshFilter filter = target.GetComponent<MeshFilter>();
            Mesh mesh = target.IsInitialized ? target.RuntimeMesh :
                filter != null ? filter.sharedMesh : null;
            int vertices = mesh != null ? mesh.vertexCount : 0;
            int triangles = mesh != null ? mesh.triangles.Length / 3 : 0;
            int changedVertices = CountChangedVertices(target);
            IRuntimeMeshDataView data = target.RuntimeData;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(target.name, EditorStyles.boldLabel);
                if (GUILayout.Button("Select", GUILayout.Width(64f)))
                {
                    Selection.activeObject = target.gameObject;
                    EditorGUIUtility.PingObject(target.gameObject);
                }

                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField(
                    "Target ID", target.StableTargetId.ToString());
                EditorGUILayout.LabelField(
                    "Material profile",
                    target.DeformationProfile != null
                        ? target.DeformationProfile.name
                        : "MISSING");
                EditorGUILayout.LabelField(
                    "Vertices / triangles",
                    vertices + " / " + triangles);
                EditorGUILayout.LabelField(
                    "Changed vertices (current)", changedVertices.ToString());
                EditorGUILayout.LabelField(
                    "Runtime copy",
                    target.IsInitialized && target.RuntimeMesh != null &&
                    target.RuntimeMesh != target.SourceMesh
                        ? "ready (instance-owned)"
                        : "not ready: " + target.InitializationFailure);

                if (data != null)
                {
                    EditorGUILayout.LabelField(
                        "Last normal / mesh / collider",
                        FormatTicks(data.LastNormalSolveStopwatchTicks) + " / " +
                        FormatTicks(data.LastMeshUploadStopwatchTicks) + " / " +
                        FormatTicks(target.LastColliderSyncStopwatchTicks));
                    EditorGUILayout.LabelField(
                        "Dirty vertices / triangles / collider",
                        data.LastDirtyVertexCount + " / " +
                        data.LastDirtyTriangleCount + " / " + target.IsColliderDirty);
                }
                else
                {
                    EditorGUILayout.LabelField("Diagnostics", "runtime copy not initialized");
                }

                EditorGUILayout.BeginHorizontal();
                using (new EditorGUI.DisabledScope(Application.isPlaying || mesh == null))
                {
                    if (GUILayout.Button("Test Dent"))
                    {
                        ApplyTestDent(target, mesh);
                    }

                    if (GUILayout.Button("Restore Selected"))
                    {
                        RestoreTarget(target);
                    }
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        private static void DrawReplayMemory()
        {
            TimelineRecorder recorder = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.TimelineRecorder
                : null;
            if (recorder == null)
            {
                EditorGUILayout.LabelField("Replay memory", "available in Play Mode");
                return;
            }

            EditorGUILayout.LabelField(
                "Replay memory",
                FormatBytes(recorder.EstimatedReplayBytes) + " / " +
                FormatBytes(recorder.TotalMemoryBudgetBytes) +
                (recorder.IsWithinMemoryBudget ? " (within budget)" : " (OVER BUDGET)"));
        }

        private void ApplyTestDent(DeformableMesh target, Mesh mesh)
        {
            if (!target.IsInitialized && !target.TryInitialize(out _))
            {
                Debug.LogError("[ImpactLab] Test Dent could not initialize " + target.name + ".", target);
                return;
            }

            MeshFilter filter = target.GetComponent<MeshFilter>();
            Undo.RegisterCompleteObjectUndo(target, "Impact Lab Test Dent");
            if (filter != null)
            {
                Undo.RegisterCompleteObjectUndo(filter, "Impact Lab Test Dent");
            }

            if (target.RuntimeMesh != null)
            {
                Undo.RegisterCompleteObjectUndo(target.RuntimeMesh, "Impact Lab Test Dent");
            }

            Bounds bounds = mesh.bounds;
            Vector3 localPoint = bounds.center + Vector3.up * bounds.extents.y;
            Vector3 worldPoint = target.transform.TransformPoint(localPoint);
            Vector3 normal = target.transform.up;
            if (!target.TryApplyEditorTestDent(
                    worldPoint,
                    normal,
                    -normal,
                    testRadiusMeters,
                    testDepthMeters,
                    out DeformationResult result))
            {
                Debug.LogError(
                    "[ImpactLab] Test Dent rejected: " + result.Status + ".",
                    target);
                return;
            }

            ImpactLabEditorPreview.Set(target, worldPoint, normal, -normal, testRadiusMeters);
            EditorUtility.SetDirty(target);
            if (filter != null)
            {
                EditorUtility.SetDirty(filter);
            }

            SceneView.RepaintAll();
        }

        private static void RestoreTarget(DeformableMesh target)
        {
            if (target == null)
            {
                return;
            }

            MeshFilter filter = target.GetComponent<MeshFilter>();
            Undo.RegisterCompleteObjectUndo(target, "Impact Lab Restore Selected");
            if (filter != null)
            {
                Undo.RegisterCompleteObjectUndo(filter, "Impact Lab Restore Selected");
            }

            if (target.RuntimeMesh != null)
            {
                Undo.RegisterCompleteObjectUndo(target.RuntimeMesh, "Impact Lab Restore Selected");
            }

            if (!target.RestoreEditorPreview())
            {
                Debug.LogWarning("[ImpactLab] Restore Selected did not run for " + target.name + ".", target);
                return;
            }

            EditorUtility.SetDirty(target);
            if (filter != null)
            {
                EditorUtility.SetDirty(filter);
            }

            SceneView.RepaintAll();
        }

        private static void RestoreAll(DeformableMesh[] targets)
        {
            Undo.SetCurrentGroupName("Impact Lab Restore All");
            int group = Undo.GetCurrentGroup();
            for (int index = 0; index < targets.Length; index++)
            {
                RestoreTarget(targets[index]);
            }

            Undo.CollapseUndoOperations(group);
        }

        public static DeformableMesh[] FindSceneTargets()
        {
            DeformableMesh[] found = Object.FindObjectsByType<DeformableMesh>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            int validCount = 0;
            for (int index = 0; index < found.Length; index++)
            {
                if (found[index] != null && found[index].gameObject.scene.isLoaded)
                {
                    found[validCount++] = found[index];
                }
            }

            if (validCount == found.Length)
            {
                return found;
            }

            var compact = new DeformableMesh[validCount];
            Array.Copy(found, compact, validCount);
            return compact;
        }

        private static int CountChangedVertices(DeformableMesh target)
        {
            IRuntimeMeshDataView data = target.RuntimeData;
            if (data == null)
            {
                return 0;
            }

            int changed = 0;
            for (int index = 0; index < data.VertexCount; index++)
            {
                if ((data.GetCurrentVertex(index) - data.GetOriginalVertex(index)).sqrMagnitude >
                    0.000000000001f)
                {
                    changed++;
                }
            }

            return changed;
        }

        private static string FormatTicks(long ticks)
        {
            double milliseconds = ticks * 1000d / Stopwatch.Frequency;
            return milliseconds.ToString("F3") + " ms";
        }

        private static string FormatBytes(long bytes)
        {
            return (bytes / (1024d * 1024d)).ToString("F2") + " MiB";
        }
    }

    [InitializeOnLoad]
    internal static class ImpactLabEditorPreview
    {
        private static DeformableMesh target;
        private static Vector3 point;
        private static Vector3 normal;
        private static Vector3 direction;
        private static float radius;

        static ImpactLabEditorPreview()
        {
            SceneView.duringSceneGui += DrawSceneGui;
        }

        internal static void Set(
            DeformableMesh previewTarget,
            Vector3 worldPoint,
            Vector3 surfaceNormal,
            Vector3 incomingDirection,
            float previewRadius)
        {
            target = previewTarget;
            point = worldPoint;
            normal = surfaceNormal.normalized;
            direction = incomingDirection.normalized;
            radius = previewRadius;
        }

        private static void DrawSceneGui(SceneView sceneView)
        {
            if (target == null || !target.gameObject.scene.isLoaded || radius <= 0f)
            {
                return;
            }

            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            Handles.color = new Color(1f, 0.58f, 0.08f, 0.95f);
            Handles.DrawWireDisc(point, normal, radius);
            Handles.DrawLine(point, point + normal * radius * 0.8f);
            Handles.color = new Color(0.2f, 0.75f, 1f, 0.95f);
            Handles.DrawLine(point, point + direction * radius * 0.8f);
            Handles.ConeHandleCap(
                0,
                point + direction * radius * 0.8f,
                Quaternion.LookRotation(direction),
                HandleUtility.GetHandleSize(point) * 0.08f,
                EventType.Repaint);
            Handles.Label(point, "Impact Lab preview");
        }
    }
}
