using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpactLab.Editor
{
    public static class ImpactLabStage6AssetSetup
    {
        private const string MenuRoot = "Tools/Impact Lab/Stage 6/";
        private const string ModelInventoryReportPath = "work/stage6/reports/model_import_inventory.json";
        private const string WritableLocationsReportPath = "work/stage6/reports/unity_writable_locations.json";

        private static readonly string[] TargetModelPaths =
        {
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/LargeCastleDoor/Source/Models/large_castle_door_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Boulder01/Source/Models/boulder_01_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/RollerShutterDoor/Source/Models/rollershutter_door_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/ConcreteRoadBarrier/Source/Models/concrete_road_barrier_2k.fbx",
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/ToonShooterGameKit/Source/Models/SackTrench.fbx"
        };

        private static readonly string[] WeaponModelPaths =
        {
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Pistol_1.fbx",
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Shotgun_1.fbx",
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/SniperRifle_1.fbx",
            "Assets/ImpactLab/Art/ThirdParty/Quaternius/UltimateGunPack/Source/Models/Shotgun_ShortStock.fbx"
        };

        private static readonly string[] FactoryModelPaths = BuildModelPaths(
            "Assets/ImpactLab/Art/ThirdParty/Kenney/FactoryKit/Source/Models/",
            new[]
            {
                "floor-large.fbx",
                "top-large.fbx",
                "structure-wall.fbx",
                "structure-corner-inner.fbx",
                "structure-corner-outer.fbx",
                "structure-doorway-wide.fbx",
                "structure-window-wide.fbx",
                "structure-yellow-medium.fbx",
                "catwalk-straight.fbx",
                "catwalk-corner.fbx",
                "catwalk-stairs.fbx",
                "conveyor-long-stripe-sides.fbx",
                "machine-fortified.fbx",
                "screen-panel-wide.fbx",
                "lever-single.fbx",
                "cone.fbx"
            });

        private static readonly string[] CityModelPaths = BuildModelPaths(
            "Assets/ImpactLab/Art/ThirdParty/Kenney/CityKitIndustrial/Source/Models/",
            new[]
            {
                "building-e.fbx",
                "building-k.fbx",
                "building-r.fbx",
                "chimney-basic.fbx",
                "detail-tank.fbx"
            });

        private static readonly string[] NormalTexturePaths = FindApprovedTexturePaths("_nor_gl_", "NormalGL");
        private static readonly string[] LinearTexturePaths = FindApprovedTexturePaths("_arm_", "Roughness");
        private static readonly string[] ColorTexturePaths = FindApprovedColorTexturePaths();
        private static readonly string[] AudioPaths = FindApprovedPathsWithExtension(".ogg");

        [MenuItem(MenuRoot + "Configure Selective Importers")]
        public static void ConfigureSelectiveImportersMenu()
        {
            ConfigureSelectiveImporters();
            WriteModelInventory();
            Debug.Log("[ImpactLab][Stage6] Selective importers configured and model inventory written.");
        }

        public static void RunImportBaseline()
        {
            ValidateWritableLocationsAndWriteReport();
            ConfigureSelectiveImporters();
            WriteModelInventory();
            Debug.Log("[ImpactLab][Stage6] IMPORT_BASELINE=PASS");
        }

        public static void ProbeWritableLocationsBatch()
        {
            ValidateWritableLocationsAndWriteReport();
            Debug.Log("[ImpactLab][Stage6] WRITABLE_LOCATIONS=PASS");
        }

        private static void ConfigureSelectiveImporters()
        {
            string root = ImpactLabPathGuard.ProjectRoot;
            if (!Directory.Exists(Path.Combine(root, "Assets", "ImpactLab", "Art", "ThirdParty")))
            {
                throw new InvalidOperationException("Selective third-party import root is missing.");
            }

            ConfigureModelImporters(TargetModelPaths, calculateTangents: true);
            ConfigureModelImporters(WeaponModelPaths, calculateTangents: false);
            ConfigureModelImporters(FactoryModelPaths, calculateTangents: true);
            ConfigureModelImporters(CityModelPaths, calculateTangents: true);

            ConfigureTextureImporters(ColorTexturePaths, TextureRole.Color);
            ConfigureTextureImporters(NormalTexturePaths, TextureRole.Normal);
            ConfigureTextureImporters(LinearTexturePaths, TextureRole.LinearData);
            ConfigureHdriImporter(
                "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Quarry01/Source/HDRI/quarry_01_4k.exr");
            ConfigureAudioImporters(AudioPaths);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureModelImporters(string[] assetPaths, bool calculateTangents)
        {
            for (int i = 0; i < assetPaths.Length; i++)
            {
                string assetPath = assetPaths[i];
                RequireAssetPath(assetPath);
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null)
                {
                    throw new InvalidOperationException($"ModelImporter is missing for '{assetPath}'.");
                }

                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.useFileUnits = true;
                importer.bakeAxisConversion = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importBlendShapes = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importConstraints = false;
                importer.importVisibility = false;
                importer.generateSecondaryUV = false;
                importer.generateMeshLods = false;
                importer.addCollider = false;
                importer.preserveHierarchy = true;
                importer.sortHierarchyByName = true;
                importer.keepQuads = false;
                importer.weldVertices = true;
                importer.optimizeMeshPolygons = false;
                importer.optimizeMeshVertices = false;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.isReadable = false;
                importer.importNormals = ModelImporterNormals.Import;
                bool hasApprovedTangentSource = calculateTangents &&
                    !assetPath.EndsWith("SackTrench.fbx", StringComparison.OrdinalIgnoreCase);
                importer.importTangents = hasApprovedTangentSource
                    ? ModelImporterTangents.CalculateMikk
                    : ModelImporterTangents.None;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureTextureImporters(string[] assetPaths, TextureRole role)
        {
            for (int i = 0; i < assetPaths.Length; i++)
            {
                string assetPath = assetPaths[i];
                RequireAssetPath(assetPath);
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    throw new InvalidOperationException($"TextureImporter is missing for '{assetPath}'.");
                }

                importer.textureType = role == TextureRole.Normal
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                importer.convertToNormalmap = false;
                importer.sRGBTexture = role == TextureRole.Color;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.isReadable = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureHdriImporter(string assetPath)
        {
            RequireAssetPath(assetPath);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"TextureImporter is missing for '{assetPath}'.");
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.isReadable = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 1;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.crunchedCompression = false;
            importer.SaveAndReimport();
        }

        private static void ConfigureAudioImporters(string[] assetPaths)
        {
            for (int i = 0; i < assetPaths.Length; i++)
            {
                string assetPath = assetPaths[i];
                RequireAssetPath(assetPath);
                var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                if (importer == null)
                {
                    throw new InvalidOperationException($"AudioImporter is missing for '{assetPath}'.");
                }

                importer.forceToMono = false;
                importer.loadInBackground = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.75f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        private static void WriteModelInventory()
        {
            var report = new ModelInventoryReport
            {
                unityVersion = Application.unityVersion,
                generatedUtc = DateTime.UtcNow.ToString("o"),
                models = new List<ModelInventoryEntry>()
            };

            AddModelInventory(report.models, TargetModelPaths, "Target");
            AddModelInventory(report.models, WeaponModelPaths, "Weapon");
            AddModelInventory(report.models, FactoryModelPaths, "EnvironmentFactory");
            AddModelInventory(report.models, CityModelPaths, "EnvironmentCity");

            WriteProjectJson(ModelInventoryReportPath, JsonUtility.ToJson(report, true));
        }

        private static void AddModelInventory(
            List<ModelInventoryEntry> output,
            string[] assetPaths,
            string category)
        {
            for (int pathIndex = 0; pathIndex < assetPaths.Length; pathIndex++)
            {
                string assetPath = assetPaths[pathIndex];
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                var entry = new ModelInventoryEntry
                {
                    assetPath = assetPath,
                    category = category,
                    meshes = new List<MeshInventoryEntry>()
                };

                for (int assetIndex = 0; assetIndex < assets.Length; assetIndex++)
                {
                    if (!(assets[assetIndex] is Mesh mesh))
                    {
                        continue;
                    }

                    long indexCount = 0;
                    bool allSubMeshesUseTriangles = true;
                    for (int subMeshIndex = 0; subMeshIndex < mesh.subMeshCount; subMeshIndex++)
                    {
                        indexCount += (long) mesh.GetIndexCount(subMeshIndex);
                        if (mesh.GetTopology(subMeshIndex) != MeshTopology.Triangles)
                        {
                            allSubMeshesUseTriangles = false;
                        }
                    }

                    entry.meshes.Add(new MeshInventoryEntry
                    {
                        name = mesh.name,
                        vertexCount = mesh.vertexCount,
                        triangleCount = indexCount / 3,
                        subMeshCount = mesh.subMeshCount,
                        isReadable = mesh.isReadable,
                        hasNormals = mesh.HasVertexAttribute(VertexAttribute.Normal),
                        hasTangents = mesh.HasVertexAttribute(VertexAttribute.Tangent),
                        hasUv0 = mesh.HasVertexAttribute(VertexAttribute.TexCoord0),
                        allSubMeshesUseTriangles = allSubMeshesUseTriangles,
                        boundsCenter = mesh.bounds.center,
                        boundsSize = mesh.bounds.size
                    });
                }

                output.Add(entry);
            }
        }

        private static void ValidateWritableLocationsAndWriteReport()
        {
            string root = ImpactLabPathGuard.ProjectRoot;
            string[] commandLineArguments = Environment.GetCommandLineArgs();
            string giCustomCacheLocation = FindCommandLineValue(
                commandLineArguments,
                "-giCustomCacheLocation");
            string performanceTestResultsLocation = FindCommandLineValue(
                commandLineArguments,
                "-perfTestResults");
            var report = new WritableLocationsReport
            {
                unityVersion = Application.unityVersion,
                generatedUtc = DateTime.UtcNow.ToString("o"),
                projectRoot = root,
                applicationDataPath = Application.dataPath,
                persistentDataPath = Application.persistentDataPath,
                roamingApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                temporaryPath = Path.GetTempPath(),
                giCustomCacheLocation = giCustomCacheLocation,
                performanceTestResultsLocation = performanceTestResultsLocation,
                commandLineArguments = commandLineArguments,
                persistentDataPathIsOutsideRequiredRoot = !IsInsideRequiredRoot(Application.persistentDataPath),
                allActualStage6WritesContained = true
            };

            // Unity derives persistentDataPath from the Windows account and does not honor a
            // child-process USERPROFILE override. Stage 6 never writes there: GI and performance
            // test outputs are explicitly redirected by command-line options and verified below.
            string[] actualWritableLocations =
            {
                report.roamingApplicationData,
                report.localApplicationData,
                report.temporaryPath,
                report.giCustomCacheLocation,
                report.performanceTestResultsLocation
            };

            for (int i = 0; i < actualWritableLocations.Length; i++)
            {
                if (!IsInsideRequiredRoot(actualWritableLocations[i]))
                {
                    report.allActualStage6WritesContained = false;
                }
            }

            WriteProjectJson(WritableLocationsReportPath, JsonUtility.ToJson(report, true));
            if (!report.allActualStage6WritesContained)
            {
                throw new InvalidOperationException(
                    "A Stage 6 writable output is outside the required project root. See the report.");
            }
        }

        private static string FindCommandLineValue(string[] arguments, string option)
        {
            for (int i = 0; i < arguments.Length - 1; i++)
            {
                if (string.Equals(arguments[i], option, StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFullPath(arguments[i + 1]);
                }
            }

            return string.Empty;
        }

        private static bool IsInsideRequiredRoot(string path)
        {
            try
            {
                ImpactLabPathGuard.RequireAbsolutePathInsideProject(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void WriteProjectJson(string projectRelativePath, string json)
        {
            string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(projectRelativePath);
            ImpactLabPathGuard.EnsureParentDirectory(projectRelativePath);
            File.WriteAllText(fullPath, json + Environment.NewLine, new System.Text.UTF8Encoding(false));
        }

        private static void RequireAssetPath(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Expected an Assets-relative path, found '{assetPath}'.");
            }

            string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Approved imported file is missing.", fullPath);
            }
        }

        private static string[] BuildModelPaths(string prefix, string[] fileNames)
        {
            var paths = new string[fileNames.Length];
            for (int i = 0; i < fileNames.Length; i++)
            {
                paths[i] = prefix + fileNames[i];
            }

            return paths;
        }

        private static string[] FindApprovedTexturePaths(string firstToken, string secondToken)
        {
            return FindApprovedPaths(
                ".jpg",
                path => path.IndexOf(firstToken, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf(secondToken, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string[] FindApprovedColorTexturePaths()
        {
            return FindApprovedPaths(
                null,
                path => path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith("colormap.png", StringComparison.OrdinalIgnoreCase),
                path => path.IndexOf("_diff_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("_Color.", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.EndsWith("colormap.png", StringComparison.OrdinalIgnoreCase));
        }

        private static string[] FindApprovedPathsWithExtension(string extension)
        {
            return FindApprovedPaths(extension, path => true);
        }

        private static string[] FindApprovedPaths(
            string extension,
            Predicate<string> predicate,
            Predicate<string> secondaryPredicate = null)
        {
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[]
            {
                "Assets/ImpactLab/Art/ThirdParty"
            });
            var paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(extension) &&
                    !path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!predicate(path) || (secondaryPredicate != null && !secondaryPredicate(path)))
                {
                    continue;
                }

                paths.Add(path);
            }

            paths.Sort(StringComparer.Ordinal);
            return paths.ToArray();
        }

        private enum TextureRole
        {
            Color,
            Normal,
            LinearData
        }

        [Serializable]
        private sealed class WritableLocationsReport
        {
            public string unityVersion;
            public string generatedUtc;
            public string projectRoot;
            public string applicationDataPath;
            public string persistentDataPath;
            public string roamingApplicationData;
            public string localApplicationData;
            public string temporaryPath;
            public string giCustomCacheLocation;
            public string performanceTestResultsLocation;
            public string[] commandLineArguments;
            public bool persistentDataPathIsOutsideRequiredRoot;
            public bool allActualStage6WritesContained;
        }

        [Serializable]
        private sealed class ModelInventoryReport
        {
            public string unityVersion;
            public string generatedUtc;
            public List<ModelInventoryEntry> models;
        }

        [Serializable]
        private sealed class ModelInventoryEntry
        {
            public string assetPath;
            public string category;
            public List<MeshInventoryEntry> meshes;
        }

        [Serializable]
        private sealed class MeshInventoryEntry
        {
            public string name;
            public int vertexCount;
            public long triangleCount;
            public int subMeshCount;
            public bool isReadable;
            public bool hasNormals;
            public bool hasTangents;
            public bool hasUv0;
            public bool allSubMeshesUseTriangles;
            public Vector3 boundsCenter;
            public Vector3 boundsSize;
        }
    }
}
