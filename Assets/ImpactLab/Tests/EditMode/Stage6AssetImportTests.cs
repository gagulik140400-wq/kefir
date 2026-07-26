using System;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage6AssetImportTests
    {
        private const string ThirdPartyRoot = "Assets/ImpactLab/Art/ThirdParty";
        private const string FirstPartyTargetRoot =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes/";

        private static readonly string[] TargetPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_SoftTarget_Candidate.prefab"
        };

        private static readonly string[] WeaponPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Weapons/WPN_Pistol_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_PumpShotgun_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_BoltActionSniper_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Weapons/WPN_GrenadeLauncher_DonorCandidate.prefab"
        };

        private static readonly string[] LicensePaths =
        {
            "Assets/ImpactLab/Docs/Licenses/Common/CC0-1.0.html",
            "Assets/ImpactLab/Docs/Licenses/PolyHaven/PolyHaven_License.html",
            "Assets/ImpactLab/Docs/Licenses/ambientCG/ambientCG_License.html",
            "Assets/ImpactLab/Docs/Licenses/Kenney/Kenney_License.html",
            "Assets/ImpactLab/Docs/Licenses/Kenney/FactoryKit_3.0_License.txt",
            "Assets/ImpactLab/Docs/Licenses/Kenney/CityKitIndustrial_1.0_License.txt",
            "Assets/ImpactLab/Docs/Licenses/Kenney/ImpactSounds_License.txt",
            "Assets/ImpactLab/Docs/Licenses/Kenney/InterfaceSounds_License.txt",
            "Assets/ImpactLab/Docs/Licenses/Quaternius/Quaternius_FAQ_License.html",
            "Assets/ImpactLab/Docs/Licenses/Quaternius/ToonShooterGameKit_Notice.html",
            "Assets/ImpactLab/Docs/Licenses/Quaternius/UltimateGunPack_License.txt",
            "Assets/ImpactLab/Docs/Licenses/IndianTypeFoundry/Rajdhani_OFL-1.1.txt",
            "Assets/ImpactLab/Docs/Licenses/InterProject/Inter_OFL-1.1.txt",
            "Assets/ImpactLab/Docs/Licenses/OpenGameArt/FreeFirearmLibrary_NOTICE.txt",
            "Assets/ImpactLab/Docs/Licenses/OpenGameArt/SpringySpringoReload_NOTICE.txt",
            "Assets/ImpactLab/Docs/Licenses/OpenGameArt/SpringSpringMechanicalExplosion_NOTICE.txt"
        };

        [Test]
        public void SelectivePayloadAndLicensesMatchTheStage5AllowlistShape()
        {
            string root = ProjectAbsolutePath(ThirdPartyRoot);
            string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            var extensionCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int payloadCount = 0;
            for (int i = 0; i < files.Length; i++)
            {
                if (files[i].EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                payloadCount++;
                string extension = Path.GetExtension(files[i]).ToLowerInvariant();
                extensionCounts.TryGetValue(extension, out int count);
                extensionCounts[extension] = count + 1;
                Assert.That(
                    IsForbiddenExtension(extension),
                    Is.False,
                    "Forbidden executable/code payload was imported: " + files[i]);
            }

            Assert.That(payloadCount, Is.EqualTo(96));
            AssertExtensionCount(extensionCounts, ".fbx", 30);
            AssertExtensionCount(extensionCounts, ".jpg", 30);
            AssertExtensionCount(extensionCounts, ".png", 2);
            AssertExtensionCount(extensionCounts, ".exr", 1);
            AssertExtensionCount(extensionCounts, ".ogg", 21);
            AssertExtensionCount(extensionCounts, ".ttf", 3);
            AssertExtensionCount(extensionCounts, ".wav", 8);
            AssertExtensionCount(extensionCounts, ".csv", 1);
            Assert.That(extensionCounts.Count, Is.EqualTo(8));

            for (int i = 0; i < LicensePaths.Length; i++)
            {
                Assert.That(File.Exists(ProjectAbsolutePath(LicensePaths[i])), Is.True, LicensePaths[i]);
            }
        }

        [Test]
        public void ApprovedModelImportersUseSafeFinalSettings()
        {
            string[] modelPaths = FindAssetFiles(".fbx");
            Assert.That(modelPaths.Length, Is.EqualTo(30));
            for (int pathIndex = 0; pathIndex < modelPaths.Length; pathIndex++)
            {
                string path = modelPaths[pathIndex];
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.globalScale, Is.EqualTo(1f).Within(0.0001f), path);
                Assert.That(importer.useFileScale, Is.True, path);
                Assert.That(importer.useFileUnits, Is.True, path);
                Assert.That(importer.bakeAxisConversion, Is.True, path);
                Assert.That(importer.importAnimation, Is.False, path);
                Assert.That(importer.animationType, Is.EqualTo(ModelImporterAnimationType.None), path);
                Assert.That(importer.importBlendShapes, Is.False, path);
                Assert.That(importer.importCameras, Is.False, path);
                Assert.That(importer.importLights, Is.False, path);
                Assert.That(importer.importConstraints, Is.False, path);
                Assert.That(importer.importVisibility, Is.False, path);
                Assert.That(importer.generateSecondaryUV, Is.False, path);
                Assert.That(importer.generateMeshLods, Is.False, path);
                Assert.That(importer.addCollider, Is.False, path);
                Assert.That(importer.isReadable, Is.False, path);
                Assert.That(importer.materialImportMode, Is.EqualTo(ModelImporterMaterialImportMode.None), path);
                Assert.That(importer.importNormals, Is.EqualTo(ModelImporterNormals.Import), path);

                bool tangentFree = path.IndexOf("/UltimateGunPack/", StringComparison.Ordinal) >= 0 ||
                                   path.EndsWith("/SackTrench.fbx", StringComparison.Ordinal);
                Assert.That(
                    importer.importTangents,
                    Is.EqualTo(tangentFree ? ModelImporterTangents.None : ModelImporterTangents.CalculateMikk),
                    path);

                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(model, Is.Not.Null, path);
                Assert.That(model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.Zero, path);
                MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(filters.Length, Is.GreaterThan(0), path);
                for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
                {
                    Mesh mesh = filters[filterIndex].sharedMesh;
                    Assert.That(mesh, Is.Not.Null, path);
                    Assert.That(mesh.isReadable, Is.False, path + " :: " + mesh.name);
                    Assert.That(
                        mesh.HasVertexAttribute(VertexAttribute.Normal),
                        Is.True,
                        path + " :: " + mesh.name);
                    Assert.That(
                        mesh.HasVertexAttribute(VertexAttribute.TexCoord0),
                        Is.EqualTo(!tangentFree),
                        path + " :: " + mesh.name + " UV0 policy");
                    Assert.That(
                        mesh.HasVertexAttribute(VertexAttribute.Tangent),
                        Is.EqualTo(!tangentFree),
                        path + " :: " + mesh.name + " tangent policy");
                    for (int subMeshIndex = 0; subMeshIndex < mesh.subMeshCount; subMeshIndex++)
                    {
                        Assert.That(
                            mesh.GetTopology(subMeshIndex),
                            Is.EqualTo(MeshTopology.Triangles),
                            path + " :: " + mesh.name);
                    }
                }
            }
        }

        [Test]
        public void ApprovedTextureAndAudioImportersUseRoleSpecificSettings()
        {
            string[] texturePaths = FindAssetFiles(".jpg", ".png", ".exr");
            Assert.That(texturePaths.Length, Is.EqualTo(33));
            for (int i = 0; i < texturePaths.Length; i++)
            {
                string path = texturePaths[i];
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null, path);
                bool normal = path.IndexOf("_nor_gl_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              path.IndexOf("NormalGL", StringComparison.OrdinalIgnoreCase) >= 0;
                bool linearData = path.IndexOf("_arm_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  path.IndexOf("Roughness", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  path.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);
                Assert.That(
                    importer.textureType,
                    Is.EqualTo(normal ? TextureImporterType.NormalMap : TextureImporterType.Default),
                    path);
                Assert.That(importer.sRGBTexture, Is.EqualTo(!normal && !linearData), path);
                Assert.That(importer.isReadable, Is.False, path);
                Assert.That(importer.mipmapEnabled, Is.True, path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.CompressedHQ), path);
                Assert.That(importer.crunchedCompression, Is.False, path);
                Assert.That(
                    importer.maxTextureSize,
                    Is.EqualTo(path.EndsWith(".exr", StringComparison.OrdinalIgnoreCase) ? 4096 : 2048),
                    path);
            }

            string[] audioPaths = FindAssetFiles(".ogg");
            Assert.That(audioPaths.Length, Is.EqualTo(21));
            for (int i = 0; i < audioPaths.Length; i++)
            {
                string path = audioPaths[i];
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert.That(importer, Is.Not.Null, path);
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.CompressedInMemory), path);
                Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis), path);
                Assert.That(settings.quality, Is.EqualTo(0.75f).Within(0.001f), path);
                Assert.That(settings.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate), path);
                Assert.That(settings.preloadAudioData, Is.True, path);
            }
        }

        [Test]
        public void ProductionTargetsHaveSeparatedVisualDeformationCollisionAndVfxGroups()
        {
            for (int pathIndex = 0; pathIndex < TargetPrefabPaths.Length; pathIndex++)
            {
                string path = TargetPrefabPaths[pathIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Assert.That(root, Is.Not.Null, path);
                try
                {
                    AssertIdentity(root.transform, path);
                    Assert.That(root.transform.childCount, Is.EqualTo(4), path);
                    Transform rigid = RequireDirectChild(root.transform, "RigidVisual", path);
                    Transform deformable = RequireDirectChild(root.transform, "DeformableShell", path);
                    Transform collision = RequireDirectChild(root.transform, "CollisionProxy", path);
                    Transform vfxAnchors = RequireDirectChild(root.transform, "VFXAnchors", path);
                    AssertIdentity(rigid, path);
                    AssertIdentity(deformable, path);
                    AssertIdentity(collision, path);
                    AssertIdentity(vfxAnchors, path);

                    Assert.That(root.GetComponentsInChildren<Renderer>(true).Length, Is.GreaterThan(0), path);
                    Assert.That(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.Zero, path);
                    Assert.That(root.GetComponentsInChildren<MeshCollider>(true).Length, Is.Zero, path);
                    DeformableMesh[] deformableMeshes =
                        root.GetComponentsInChildren<DeformableMesh>(true);
                    int expectedDeformableCount = pathIndex == 4 ? 12 : 1;
                    Assert.That(deformableMeshes.Length, Is.EqualTo(expectedDeformableCount), path);
                    Assert.That(
                        root.GetComponentsInChildren<MonoBehaviour>(true).Length,
                        Is.EqualTo(expectedDeformableCount),
                        path);
                    for (int componentIndex = 0;
                         componentIndex < deformableMeshes.Length;
                         componentIndex++)
                    {
                        DeformableMesh component = deformableMeshes[componentIndex];
                        Assert.That(component.GetComponent<MeshFilter>(), Is.Not.Null, path);
                        Assert.That(component.DeformationProfile, Is.Not.Null, path);
                        Assert.That(component.BakeData, Is.Not.Null, path);
                        Assert.That(component.StableTargetId, Is.Not.Zero, path);
                    }
                    AssertNoMissingScripts(root, path);
                    Assert.That(collision.GetComponentsInChildren<Collider>(true).Length, Is.GreaterThan(0), path);
                    Assert.That(collision.GetComponentsInChildren<Renderer>(true).Length, Is.Zero, path);

                    Transform[] deformTransforms = deformable.GetComponentsInChildren<Transform>(true);
                    for (int transformIndex = 0; transformIndex < deformTransforms.Length; transformIndex++)
                    {
                        Assert.That(deformTransforms[transformIndex].gameObject.isStatic, Is.False, path);
                    }

                    MeshFilter[] deformMeshes = deformable.GetComponentsInChildren<MeshFilter>(true);
                    for (int meshIndex = 0; meshIndex < deformMeshes.Length; meshIndex++)
                    {
                        Mesh mesh = deformMeshes[meshIndex].sharedMesh;
                        Assert.That(mesh, Is.Not.Null, path);
                        Assert.That(mesh.isReadable, Is.True, path + " :: " + mesh.name);
                        Assert.That(
                            AssetDatabase.GetAssetPath(mesh).StartsWith(FirstPartyTargetRoot, StringComparison.Ordinal),
                            Is.True,
                            path + " :: " + mesh.name);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        [Test]
        public void WeaponCandidatesHaveUniqueForwardVisualsAndEmptyAnchors()
        {
            var signatures = new HashSet<string>(StringComparer.Ordinal);
            for (int pathIndex = 0; pathIndex < WeaponPrefabPaths.Length; pathIndex++)
            {
                string path = WeaponPrefabPaths[pathIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Assert.That(root, Is.Not.Null, path);
                try
                {
                    AssertIdentity(root.transform, path);
                    Assert.That(root.transform.childCount, Is.EqualTo(1), path);
                    Transform view = RequireDirectChild(root.transform, "ViewModelRoot", path);
                    AssertIdentity(view, path);
                    Transform visual = RequireDirectChild(view, "Visual", path);
                    Transform muzzle = RequireDirectChild(view, "Muzzle", path);
                    Transform aim = RequireDirectChild(view, "AimReference", path);
                    Transform shellEject = RequireDirectChild(view, "ShellEject", path);
                    AssertEmptyAnchor(muzzle, path);
                    AssertEmptyAnchor(aim, path);
                    AssertEmptyAnchor(shellEject, path);
                    Assert.That(Vector3.Dot(muzzle.forward, view.forward), Is.GreaterThan(0.999f), path);
                    Assert.That(Vector3.Dot(aim.forward, view.forward), Is.GreaterThan(0.999f), path);

                    Assert.That(root.GetComponentsInChildren<Collider>(true).Length, Is.Zero, path);
                    Assert.That(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.Zero, path);
                    Assert.That(root.GetComponentsInChildren<MonoBehaviour>(true).Length, Is.Zero, path);
                    AssertNoMissingScripts(root, path);

                    Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                    Assert.That(renderers.Length, Is.GreaterThan(0), path);
                    Bounds bounds = renderers[0].bounds;
                    for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                    {
                        if (rendererIndex > 0)
                        {
                            bounds.Encapsulate(renderers[rendererIndex].bounds);
                        }

                        Material[] materials = renderers[rendererIndex].sharedMaterials;
                        Assert.That(materials.Length, Is.GreaterThan(0), path);
                        for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                        {
                            Assert.That(materials[materialIndex], Is.Not.Null, path);
                            Assert.That(materials[materialIndex].shader, Is.Not.Null, path);
                            Assert.That(materials[materialIndex].shader.isSupported, Is.True, path);
                            Assert.That(
                                materials[materialIndex].shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase),
                                Is.LessThan(0),
                                path);
                        }
                    }

                    Assert.That(bounds.size.z, Is.GreaterThan(bounds.size.x), path);
                    Assert.That(bounds.size.z, Is.GreaterThan(bounds.size.y), path);
                    Assert.That(muzzle.position.z, Is.GreaterThan(bounds.center.z), path);

                    MeshFilter[] filters = visual.GetComponentsInChildren<MeshFilter>(true);
                    var paths = new List<string>();
                    for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
                    {
                        Assert.That(filters[filterIndex].sharedMesh, Is.Not.Null, path);
                        Assert.That(filters[filterIndex].sharedMesh.isReadable, Is.False, path);
                        paths.Add(AssetDatabase.GetAssetPath(filters[filterIndex].sharedMesh));
                    }

                    paths.Sort(StringComparer.Ordinal);
                    string signature = string.Join("|", paths.ToArray());
                    Assert.That(signatures.Add(signature), Is.True, "Duplicate weapon visual signature: " + path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static bool IsForbiddenExtension(string extension)
        {
            string[] forbidden =
            {
                ".cs", ".dll", ".asmdef", ".shader", ".compute", ".unitypackage",
                ".exe", ".msi", ".bat", ".cmd", ".ps1", ".so", ".dylib"
            };
            for (int i = 0; i < forbidden.Length; i++)
            {
                if (string.Equals(extension, forbidden[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertExtensionCount(Dictionary<string, int> counts, string extension, int expected)
        {
            counts.TryGetValue(extension, out int actual);
            Assert.That(actual, Is.EqualTo(expected), extension);
        }

        private static string[] FindAssetFiles(params string[] extensions)
        {
            string root = ProjectAbsolutePath(ThirdPartyRoot);
            string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            var paths = new List<string>();
            string projectRoot = ProjectAbsolutePath(string.Empty).TrimEnd(Path.DirectorySeparatorChar);
            for (int fileIndex = 0; fileIndex < files.Length; fileIndex++)
            {
                for (int extensionIndex = 0; extensionIndex < extensions.Length; extensionIndex++)
                {
                    if (!files[fileIndex].EndsWith(extensions[extensionIndex], StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string relative = files[fileIndex]
                        .Substring(projectRoot.Length + 1)
                        .Replace('\\', '/');
                    paths.Add(relative);
                    break;
                }
            }

            paths.Sort(StringComparer.Ordinal);
            return paths.ToArray();
        }

        private static string ProjectAbsolutePath(string projectRelativePath)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fullPath = Path.GetFullPath(Path.Combine(root, projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            bool isRoot = string.Equals(fullPath.TrimEnd(Path.DirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
            bool isChild = fullPath.StartsWith(
                root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
            if (!isRoot && !isChild)
            {
                throw new InvalidOperationException("Test path escaped the project root: " + fullPath);
            }

            return fullPath;
        }

        private static Transform RequireDirectChild(Transform parent, string name, string context)
        {
            Transform child = parent.Find(name);
            Assert.That(child, Is.Not.Null, context + " :: " + name);
            Assert.That(child.parent, Is.SameAs(parent), context + " :: " + name);
            return child;
        }

        private static void AssertIdentity(Transform transform, string context)
        {
            Assert.That(transform.localPosition.sqrMagnitude, Is.LessThan(0.0000001f), context);
            Assert.That(Quaternion.Angle(transform.localRotation, Quaternion.identity), Is.LessThan(0.001f), context);
            Assert.That((transform.localScale - Vector3.one).sqrMagnitude, Is.LessThan(0.0000001f), context);
        }

        private static void AssertEmptyAnchor(Transform anchor, string context)
        {
            Assert.That(anchor.childCount, Is.Zero, context + " :: " + anchor.name);
            Assert.That(anchor.GetComponents<Component>().Length, Is.EqualTo(1), context + " :: " + anchor.name);
            Assert.That((anchor.localScale - Vector3.one).sqrMagnitude, Is.LessThan(0.0000001f), context);
        }

        private static void AssertNoMissingScripts(GameObject root, string context)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                Assert.That(
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transforms[i].gameObject),
                    Is.Zero,
                    context + " :: " + transforms[i].name);
            }
        }
    }
}
