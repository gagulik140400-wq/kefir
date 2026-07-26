using System;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage24ImpactFeedbackTests
    {
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";

        private static readonly string[] EffectPaths =
        {
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Wood.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Basalt.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Steel.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Concrete.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Soft_Sandbag.asset"
        };

        private static readonly int[] ExpectedStableIds =
        {
            801,
            802,
            803,
            804,
            805
        };

        private static readonly ImpactMaterialKind[] ExpectedMaterials =
        {
            ImpactMaterialKind.Wood,
            ImpactMaterialKind.Basalt,
            ImpactMaterialKind.Steel,
            ImpactMaterialKind.Concrete,
            ImpactMaterialKind.SoftTarget
        };

        [Test]
        public void FiveCanonicalProfilesHaveCompleteDistinctPresentationContracts()
        {
            string[] found = AssetDatabase.FindAssets(
                "t:MaterialImpactEffectProfile",
                new[] { "Assets/ImpactLab/Data/ImpactEffects" });
            Assert.That(found, Has.Length.EqualTo(EffectPaths.Length));

            var stableIds = new HashSet<int>();
            var materialKinds = new HashSet<ImpactMaterialKind>();
            var signatures = new HashSet<ImpactEffectPresentationSignature>();
            var vfxPrefabs = new HashSet<GameObject>();
            var audioClips = new HashSet<AudioClip>();
            for (int index = 0; index < EffectPaths.Length; index++)
            {
                MaterialImpactEffectProfile profile =
                    AssetDatabase.LoadAssetAtPath<MaterialImpactEffectProfile>(
                        EffectPaths[index]);
                Assert.That(profile, Is.Not.Null, EffectPaths[index]);
                Assert.That(profile.Validate(),
                    Is.EqualTo(MaterialImpactEffectValidationError.None),
                    EffectPaths[index]);
                Assert.That(profile.ValidatePresentation(),
                    Is.EqualTo(
                        MaterialImpactEffectPresentationValidationError.None),
                    EffectPaths[index]);
                Assert.That(profile.StableEffectId,
                    Is.EqualTo(ExpectedStableIds[index]),
                    EffectPaths[index]);
                Assert.That(profile.MaterialKind,
                    Is.EqualTo(ExpectedMaterials[index]),
                    EffectPaths[index]);
                Assert.That(profile.ImpactVfxPrefab, Is.Not.Null,
                    EffectPaths[index]);
                Assert.That(profile.ImpactAudioClip, Is.Not.Null,
                    EffectPaths[index]);
                Assert.That(profile.PresentationSignature.IsValid, Is.True,
                    EffectPaths[index]);
                Assert.That(stableIds.Add(profile.StableEffectId), Is.True,
                    EffectPaths[index]);
                Assert.That(materialKinds.Add(profile.MaterialKind), Is.True,
                    EffectPaths[index]);
                Assert.That(signatures.Add(profile.PresentationSignature), Is.True,
                    EffectPaths[index]);
                Assert.That(vfxPrefabs.Add(profile.ImpactVfxPrefab), Is.True,
                    "Each material must use an independently authored VFX prefab: " +
                    EffectPaths[index]);
                Assert.That(audioClips.Add(profile.ImpactAudioClip), Is.True,
                    "Each material must use a distinct licensed impact clip: " +
                    EffectPaths[index]);

                ImpactEffectInstance instance =
                    profile.ImpactVfxPrefab.GetComponent<ImpactEffectInstance>();
                Assert.That(instance, Is.Not.Null,
                    "ImpactEffectInstance must be on the prefab root: " +
                    EffectPaths[index]);
                AudioSource[] audioSources =
                    profile.ImpactVfxPrefab.GetComponentsInChildren<AudioSource>(true);
                Assert.That(audioSources, Has.Length.EqualTo(1),
                    EffectPaths[index]);
                Assert.That(audioSources[0].playOnAwake, Is.False,
                    EffectPaths[index]);
                Assert.That(audioSources[0].loop, Is.False,
                    EffectPaths[index]);
                ParticleSystem[] particles =
                    profile.ImpactVfxPrefab.GetComponentsInChildren<ParticleSystem>(true);
                TrailRenderer[] trails =
                    profile.ImpactVfxPrefab.GetComponentsInChildren<TrailRenderer>(true);
                Renderer[] renderers =
                    profile.ImpactVfxPrefab.GetComponentsInChildren<Renderer>(true);
                Assert.That(
                    particles.Length + trails.Length + renderers.Length,
                    Is.GreaterThan(0),
                    EffectPaths[index]);
                for (int particleIndex = 0;
                     particleIndex < particles.Length;
                     particleIndex++)
                {
                    Assert.That(
                        particles[particleIndex].main.stopAction,
                        Is.EqualTo(ParticleSystemStopAction.None),
                        EffectPaths[index]);
                }

                for (int trailIndex = 0;
                     trailIndex < trails.Length;
                     trailIndex++)
                {
                    Assert.That(trails[trailIndex].autodestruct, Is.False,
                        EffectPaths[index]);
                }
            }
        }

        [Test]
        public void Stage8TwoPassAuthoringPreservesStage24PresentationData()
        {
            PresentationSnapshot[] before = CapturePresentationSnapshots();

            ImpactLab.Editor.ImpactLabStage8ProfileSetup
                .CreateOrUpdateSurfaceProfilesBatch();
            ImpactLab.Editor.ImpactLabStage8ProfileSetup
                .CreateOrUpdateSurfaceProfilesBatch();

            PresentationSnapshot[] after = CapturePresentationSnapshots();
            Assert.That(after, Has.Length.EqualTo(before.Length));
            for (int index = 0; index < before.Length; index++)
            {
                Assert.That(after[index], Is.EqualTo(before[index]),
                    EffectPaths[index]);
            }
        }

        [Test]
        public void LegacyStage18AndStage22AuthoringRebindEveryStage24Source()
        {
            SceneSetup[] previousSetup =
                EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ImpactLab.Editor.ImpactLabStage18PistolSetup.RunForTests();
                AssertProductionPresenterSources();

                ImpactLab.Editor.ImpactLabStage22PolygonSetup.RunForTests();
                AssertProductionPresenterSources();
            }
            finally
            {
                if (previousSetup != null && previousSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        [Test]
        public void AcceptedImpactPresentationHotPathsContainNoDynamicLifetimeOrCollections()
        {
            string presenterSource = ReadProjectFile(
                "Assets/ImpactLab/Runtime/Impacts/ImpactEffectPresenter.cs");
            string instanceSource = ReadProjectFile(
                "Assets/ImpactLab/Runtime/Impacts/ImpactEffectInstance.cs");
            Assert.That(presenterSource, Does.Not.Contain("using System.Linq"));
            Assert.That(instanceSource, Does.Not.Contain("using System.Linq"));

            AssertHotMethod(
                ExtractMethodBody(presenterSource,
                    "private ImpactEffectPresentationResult PresentInternal("),
                "ImpactEffectPresenter.PresentInternal");
            AssertHotMethod(
                ExtractMethodBody(presenterSource,
                    "private void HandleAcceptedImpact("),
                "ImpactEffectPresenter.HandleAcceptedImpact");
            AssertHotMethod(
                ExtractMethodBody(presenterSource,
                    "public bool TryEmit("),
                "ImpactEffectPresenter.ProfilePool.TryEmit");
            AssertHotMethod(
                ExtractMethodBody(instanceSource,
                    "internal bool Play("),
                "ImpactEffectInstance.Play");
            AssertHotMethod(
                ExtractMethodBody(instanceSource,
                    "internal void ReturnToPool("),
                "ImpactEffectInstance.ReturnToPool");
        }

        private static PresentationSnapshot[] CapturePresentationSnapshots()
        {
            var snapshots = new PresentationSnapshot[EffectPaths.Length];
            for (int index = 0; index < EffectPaths.Length; index++)
            {
                MaterialImpactEffectProfile profile =
                    AssetDatabase.LoadAssetAtPath<MaterialImpactEffectProfile>(
                        EffectPaths[index]);
                Assert.That(profile, Is.Not.Null, EffectPaths[index]);
                Assert.That(profile.ImpactVfxPrefab, Is.Not.Null,
                    EffectPaths[index]);
                Assert.That(profile.ImpactAudioClip, Is.Not.Null,
                    EffectPaths[index]);
                snapshots[index] = new PresentationSnapshot(profile);
            }

            return snapshots;
        }

        private static void AssertProductionPresenterSources()
        {
            Scene scene = EditorSceneManager.OpenScene(
                PolygonScenePath,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            var presenters = new List<ImpactEffectPresenter>();
            for (int index = 0; index < roots.Length; index++)
            {
                presenters.AddRange(
                    roots[index]
                        .GetComponentsInChildren<ImpactEffectPresenter>(true));
            }

            Assert.That(presenters, Has.Count.EqualTo(1));
            var serialized = new SerializedObject(presenters[0]);
            SerializedProperty sources = serialized.FindProperty("sources");
            SerializedProperty profiles = serialized.FindProperty("profiles");
            Assert.That(sources, Is.Not.Null);
            Assert.That(sources.arraySize, Is.EqualTo(16));
            Assert.That(profiles, Is.Not.Null);
            Assert.That(profiles.arraySize, Is.EqualTo(EffectPaths.Length));

            var stableIds = new HashSet<uint>();
            for (int index = 0; index < sources.arraySize; index++)
            {
                DeformableMesh source =
                    sources.GetArrayElementAtIndex(index).objectReferenceValue
                    as DeformableMesh;
                Assert.That(source, Is.Not.Null, "source index=" + index);
                Assert.That(source.StableTargetId, Is.Not.EqualTo(0u),
                    "source index=" + index);
                Assert.That(stableIds.Add(source.StableTargetId), Is.True,
                    "source index=" + index);
            }

            for (int index = 0; index < profiles.arraySize; index++)
            {
                MaterialImpactEffectProfile profile =
                    profiles.GetArrayElementAtIndex(index).objectReferenceValue
                    as MaterialImpactEffectProfile;
                Assert.That(profile, Is.Not.Null, "profile index=" + index);
                Assert.That(
                    profile.ValidatePresentation(),
                    Is.EqualTo(
                        MaterialImpactEffectPresentationValidationError.None),
                    "profile index=" + index);
            }
        }

        private static void AssertHotMethod(string method, string label)
        {
            string[] forbidden =
            {
                "Instantiate(",
                "Destroy(",
                "DestroyImmediate(",
                "GetComponent",
                "GetComponents",
                "FindObject",
                "FindFirst",
                "FindAny",
                "new List<",
                "new Dictionary<",
                "new HashSet<",
                ".ToList(",
                ".ToArray("
            };
            for (int index = 0; index < forbidden.Length; index++)
            {
                Assert.That(method, Does.Not.Contain(forbidden[index]),
                    label + " contains " + forbidden[index]);
            }
        }

        private static string ExtractMethodBody(
            string source,
            string signature)
        {
            int signatureIndex = source.IndexOf(
                signature,
                StringComparison.Ordinal);
            Assert.That(signatureIndex, Is.GreaterThanOrEqualTo(0), signature);
            int openingBrace = source.IndexOf('{', signatureIndex);
            Assert.That(openingBrace, Is.GreaterThan(signatureIndex), signature);
            int depth = 0;
            for (int index = openingBrace; index < source.Length; index++)
            {
                char value = source[index];
                if (value == '{')
                {
                    depth++;
                }
                else if (value == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(
                            signatureIndex,
                            index - signatureIndex + 1);
                    }
                }
            }

            Assert.Fail("Unclosed method body: " + signature);
            return string.Empty;
        }

        private static string ReadProjectFile(string projectRelativePath)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.GetFullPath(Path.Combine(
                root,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.That(
                path.StartsWith(
                    root + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase),
                Is.True,
                path);
            return File.ReadAllText(path);
        }

        private readonly struct PresentationSnapshot :
            IEquatable<PresentationSnapshot>
        {
            public PresentationSnapshot(MaterialImpactEffectProfile profile)
            {
                Signature = profile.PresentationSignature;
                VfxGuid = AssetDatabase.AssetPathToGUID(
                    AssetDatabase.GetAssetPath(profile.ImpactVfxPrefab));
                AudioGuid = AssetDatabase.AssetPathToGUID(
                    AssetDatabase.GetAssetPath(profile.ImpactAudioClip));
                DecalGuid = profile.DecalMaterial != null
                    ? AssetDatabase.AssetPathToGUID(
                        AssetDatabase.GetAssetPath(profile.DecalMaterial))
                    : string.Empty;
                PoolCapacity = profile.PoolCapacity;
                EffectLifetimeSeconds = profile.EffectLifetimeSeconds;
                EffectScale = profile.EffectScale;
                AudioVolume = profile.AudioVolume;
                AudioPitchJitter = profile.AudioPitchJitter;
            }

            private ImpactEffectPresentationSignature Signature { get; }
            private string VfxGuid { get; }
            private string AudioGuid { get; }
            private string DecalGuid { get; }
            private int PoolCapacity { get; }
            private float EffectLifetimeSeconds { get; }
            private float EffectScale { get; }
            private float AudioVolume { get; }
            private float AudioPitchJitter { get; }

            public bool Equals(PresentationSnapshot other)
            {
                return Signature == other.Signature &&
                       string.Equals(VfxGuid, other.VfxGuid,
                           StringComparison.Ordinal) &&
                       string.Equals(AudioGuid, other.AudioGuid,
                           StringComparison.Ordinal) &&
                       string.Equals(DecalGuid, other.DecalGuid,
                           StringComparison.Ordinal) &&
                       PoolCapacity == other.PoolCapacity &&
                       EffectLifetimeSeconds.Equals(
                           other.EffectLifetimeSeconds) &&
                       EffectScale.Equals(other.EffectScale) &&
                       AudioVolume.Equals(other.AudioVolume) &&
                       AudioPitchJitter.Equals(other.AudioPitchJitter);
            }

            public override bool Equals(object obj)
            {
                return obj is PresentationSnapshot other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Signature.GetHashCode();
                    hash = (hash * 397) ^
                           (VfxGuid != null ? VfxGuid.GetHashCode() : 0);
                    hash = (hash * 397) ^
                           (AudioGuid != null ? AudioGuid.GetHashCode() : 0);
                    hash = (hash * 397) ^
                           (DecalGuid != null ? DecalGuid.GetHashCode() : 0);
                    hash = (hash * 397) ^ PoolCapacity;
                    hash = (hash * 397) ^ EffectLifetimeSeconds.GetHashCode();
                    hash = (hash * 397) ^ EffectScale.GetHashCode();
                    hash = (hash * 397) ^ AudioVolume.GetHashCode();
                    hash = (hash * 397) ^ AudioPitchJitter.GetHashCode();
                    return hash;
                }
            }
        }
    }
}
