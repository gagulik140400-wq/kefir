using ImpactLab.Deformation;
using ImpactLab.Editor;
using ImpactLab.Editor.Validation;
using ImpactLab.Impacts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage29EditorToolsTests
    {
        [Test]
        public void EditorPreviewDentUsesRuntimeCopyPreservesSourceAndUndoRestoresPreview()
        {
            using (var fixture = EditorPreviewFixture.Create())
            {
                Assert.That(fixture.Target.TryInitialize(out DeformableMeshInitializationFailure failure),
                    Is.True, failure.ToString());
                Assert.That(fixture.Target.RuntimeMesh, Is.Not.SameAs(fixture.Source));
                Vector3[] sourceBefore = fixture.Source.vertices;
                Vector3[] runtimeBefore = fixture.Target.RuntimeMesh.vertices;

                Undo.ClearAll();
                Undo.SetCurrentGroupName("Stage29 Editor Preview");
                Undo.RegisterCompleteObjectUndo(
                    fixture.Target.RuntimeMesh,
                    "Stage29 Editor Preview");
                Assert.That(
                    fixture.Target.TryApplyEditorTestDent(
                        new Vector3(-0.5f, 0f, -0.5f),
                        Vector3.up,
                        Vector3.down,
                        0.45f,
                        0.04f,
                        out DeformationResult result),
                    Is.True,
                    result.Status.ToString());
                Assert.That(fixture.Source.vertices, Is.EqualTo(sourceBefore));
                Assert.That(fixture.Target.RuntimeMesh.vertices, Is.Not.EqualTo(runtimeBefore));

                Undo.PerformUndo();
                Assert.That(fixture.Target.RuntimeMesh.vertices, Is.EqualTo(runtimeBefore));
                Assert.That(fixture.Source.vertices, Is.EqualTo(sourceBefore));

                Assert.That(fixture.Target.RestoreEditorPreview(), Is.True);
                Assert.That(fixture.Target.RuntimeData.IsExactOriginalState, Is.True);
                Undo.ClearAll();
            }
        }

        [Test]
        public void ReadOnlyProjectValidatorPassesAndEditorWindowFindsOnlyLoadedSceneTargets()
        {
            ImpactLabProjectValidationReport report = ImpactLabProjectValidator.RunForTests();
            Assert.That(report.IsValid, Is.True, string.Join("\n", report.Errors));

            using (var fixture = EditorPreviewFixture.Create())
            {
                DeformableMesh[] targets = ImpactLabWindow.FindSceneTargets();
                Assert.That(targets, Does.Contain(fixture.Target));
            }
        }

        private sealed class EditorPreviewFixture : System.IDisposable
        {
            private EditorPreviewFixture(
                GameObject root,
                Mesh source,
                DeformationMeshBakeData bake,
                DeformationProfile profile,
                MaterialImpactEffectProfile effect,
                DeformableMesh target)
            {
                Root = root;
                Source = source;
                Bake = bake;
                Profile = profile;
                Effect = effect;
                Target = target;
            }

            internal GameObject Root { get; }
            internal Mesh Source { get; }
            private DeformationMeshBakeData Bake { get; }
            private DeformationProfile Profile { get; }
            private MaterialImpactEffectProfile Effect { get; }
            internal DeformableMesh Target { get; }

            internal static EditorPreviewFixture Create()
            {
                var source = new Mesh { name = "Stage29 Preview Source" };
                source.vertices = new[]
                {
                    new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                    new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f)
                };
                source.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                source.tangents = new[]
                {
                    new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f),
                    new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f)
                };
                source.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                source.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                source.RecalculateBounds();

                var bake = ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                bake.SetBakedData(
                    source,
                    "Stage29:preview",
                    0.0001f,
                    DeformationMeshAnalysis.ComputeGeometryFingerprint(source),
                    new[] { 0, 1, 2, 3 },
                    new[] { 0, 1, 2, 3, 4 },
                    new[] { 0, 1, 2, 3 });
                var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                effect.ConfigureForEditor(2929, Color.cyan);
                var profile = ScriptableObject.CreateInstance<DeformationProfile>();
                profile.ConfigureForEditor(
                    1f, 1f, 1f, 0.2f, DeformationFalloffMode.SmoothStep,
                    0f, 0f, 0f, Vector3.right, 0f, 1f,
                    DeformationRecoveryMode.None, 0f, 0f, TangentQualityMode.Off,
                    ColliderUpdatePolicy.StaticProxy, effect);
                var root = new GameObject("Stage29 Editor Preview Fixture");
                root.AddComponent<MeshFilter>().sharedMesh = source;
                root.AddComponent<MeshRenderer>();
                DeformableMesh target = root.AddComponent<DeformableMesh>();
                target.ConfigureForEditor(profile, bake, 292901u);
                return new EditorPreviewFixture(root, source, bake, profile, effect, target);
            }

            public void Dispose()
            {
                Target?.DisposeRuntimeMesh();
                if (Root != null) Object.DestroyImmediate(Root);
                if (Bake != null) Object.DestroyImmediate(Bake);
                if (Profile != null) Object.DestroyImmediate(Profile);
                if (Effect != null) Object.DestroyImmediate(Effect);
                if (Source != null) Object.DestroyImmediate(Source);
            }
        }
    }
}
