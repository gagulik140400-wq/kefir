using ImpactLab.Deformation;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Editor
{
    [CustomEditor(typeof(DeformableMesh))]
    [CanEditMultipleObjects]
    public sealed class DeformableMeshInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();

            if (targets.Length != 1)
            {
                EditorGUILayout.HelpBox(
                    "Readiness validation and safe fixes are shown for one target at a time.",
                    MessageType.Info);
                return;
            }

            var deformable = (DeformableMesh)target;
            DrawReadiness(deformable);
        }

        private static void DrawReadiness(DeformableMesh deformable)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Impact Lab Readiness", EditorStyles.boldLabel);
            MeshFilter filter = deformable.GetComponent<MeshFilter>();
            MeshCollider meshCollider = deformable.GetComponent<MeshCollider>();
            DeformationProfile profile = deformable.DeformationProfile;

            DrawIssue("Profile", profile != null,
                profile == null ? "Missing deformation profile." : profile.name);
            DrawIssue("Bake data", deformable.BakeData != null,
                deformable.BakeData == null ? "Missing bake data." : deformable.BakeData.name);
            DrawIssue("MeshFilter / mesh", filter != null && filter.sharedMesh != null,
                filter == null || filter.sharedMesh == null ? "Missing MeshFilter or mesh." : filter.sharedMesh.name);
            DrawIssue("Stable target ID", deformable.StableTargetId != 0u,
                deformable.StableTargetId == 0u ? "Missing stable target ID." : deformable.StableTargetId.ToString());

            bool dynamicColliderRequired = profile != null &&
                profile.ColliderPolicy != ColliderUpdatePolicy.StaticProxy;
            DrawIssue(
                "MeshCollider",
                !dynamicColliderRequired || meshCollider != null,
                dynamicColliderRequired && meshCollider == null
                    ? "Missing required dynamic MeshCollider."
                    : dynamicColliderRequired ? "present" : "not required (StaticProxy)");

            if (dynamicColliderRequired && meshCollider == null)
            {
                if (GUILayout.Button("Fix: Add MeshCollider (unambiguous)"))
                {
                    Undo.AddComponent<MeshCollider>(deformable.gameObject);
                }
            }

            EditorGUILayout.Space(3f);
            bool runtimeReady = deformable.IsInitialized && deformable.RuntimeMesh != null &&
                deformable.RuntimeMesh != deformable.SourceMesh;
            DrawIssue(
                "Runtime copy",
                runtimeReady,
                runtimeReady ? "instance-owned mesh is ready" : deformable.InitializationFailure.ToString());
            if (!runtimeReady && !Application.isPlaying &&
                filter != null && filter.sharedMesh != null && profile != null && deformable.BakeData != null)
            {
                if (GUILayout.Button("Initialize Runtime Copy (safe)"))
                {
                    Undo.RegisterCompleteObjectUndo(deformable, "Initialize Impact Lab Runtime Copy");
                    Undo.RegisterCompleteObjectUndo(filter, "Initialize Impact Lab Runtime Copy");
                    if (!deformable.TryInitialize(out DeformableMeshInitializationFailure failure))
                    {
                        Debug.LogError("[ImpactLab] Runtime copy initialization failed: " + failure, deformable);
                    }
                }
            }

            if (filter != null && deformable.IsInitialized &&
                filter.sharedMesh != deformable.RuntimeMesh)
            {
                EditorGUILayout.HelpBox(
                    "Runtime mesh readiness mismatch: MeshFilter is not assigned the instance-owned runtime copy.",
                    MessageType.Warning);
            }

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(deformable.gameObject);
            if (flags != 0)
            {
                EditorGUILayout.HelpBox(
                    "Static flags are set (" + flags + "). Deformable render geometry should not be baked as static.",
                    MessageType.Warning);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select Mesh") && filter != null)
            {
                Selection.activeObject = filter.sharedMesh;
            }

            if (GUILayout.Button("Select Profile") && profile != null)
            {
                Selection.activeObject = profile;
            }

            if (GUILayout.Button("Select Collider") && meshCollider != null)
            {
                Selection.activeObject = meshCollider;
            }

            EditorGUILayout.EndHorizontal();
        }

        private static void DrawIssue(string label, bool valid, string value)
        {
            EditorGUILayout.LabelField(label, value);
            if (!valid)
            {
                EditorGUILayout.HelpBox(label + ": " + value, MessageType.Error);
            }
        }
    }
}
