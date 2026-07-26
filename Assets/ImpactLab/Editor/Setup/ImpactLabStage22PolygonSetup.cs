using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Editor.Validation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Targets;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Preservation-safe Stage 22 authoring pass for the production Polygon17 scene.
    /// Existing player, weapon, target and ballistic fixtures remain connected prefab
    /// instances. Only the owned Stage 22 root and first-party derivative assets are rebuilt.
    /// </summary>
    public static class ImpactLabStage22PolygonSetup
    {
        public const string ProductionRootName = "Stage 22 Polygon17 Production";

        private const string ScenePath = "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string Stage18RootName = "Stage18 Pistol Calibration Range";
        private const string Stage19RootName = "Stage19 Sniper Long Range";
        private const string Stage21RootName = "Stage21 Grenade Blast Zone";
        private const string AssetRoot =
            "Assets/ImpactLab/Art/FirstParty/Environment/Stage22";
        private const string MaterialRoot = AssetRoot + "/Materials";
        private const string PrefabRoot = AssetRoot + "/Prefabs";
        private const string FontAssetPath =
            AssetRoot + "/Fonts/FA_RajdhaniSemiBold_P17.asset";
        private const string VolumeProfilePath =
            AssetRoot + "/Profiles/VP_Polygon17.asset";
        private const string LightingSettingsPath =
            AssetRoot + "/Profiles/LS_Polygon17.lighting";
        private const string ReflectionCubemapPath =
            AssetRoot + "/Reflections/CUBE_Polygon17Quarry.asset";
        private const string SkyMaterialPath =
            MaterialRoot + "/MAT_P17_QuarrySky.mat";
        private const string DefaultVisualOutputFolder = "work/stage22/visual";
        private const string VisualOutputArgument =
            "-impactLabStage22VisualOutput";
        private const string RequiredSignageGlyphs =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789/|()- &.%:_+[]=,!?<>#";

        private const string FactoryModelRoot =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/FactoryKit/Source/Models/";
        private const string FactoryColorMapPath =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/FactoryKit/Source/Textures/colormap.png";
        private const string CityModelRoot =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/CityKitIndustrial/Source/Models/";
        private const string CityColorMapPath =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/CityKitIndustrial/Source/Textures/colormap.png";
        private const string ConcreteDiffusePath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Concrete/Source/Textures/concrete_diff_2k.jpg";
        private const string ConcreteNormalPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Concrete/Source/Textures/concrete_nor_gl_2k.jpg";
        private const string AsphaltDiffusePath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/CleanAsphalt/Source/Textures/clean_asphalt_diff_2k.jpg";
        private const string AsphaltNormalPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/CleanAsphalt/Source/Textures/clean_asphalt_nor_gl_2k.jpg";
        private const string RockDiffusePath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/DarkRock/Source/Textures/dark_rock_diff_2k.jpg";
        private const string RockNormalPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/DarkRock/Source/Textures/dark_rock_nor_gl_2k.jpg";
        private const string MetalDiffusePath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/BoxProfileMetalSheet/Source/Textures/box_profile_metal_sheet_diff_2k.jpg";
        private const string MetalNormalPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/BoxProfileMetalSheet/Source/Textures/box_profile_metal_sheet_nor_gl_2k.jpg";
        private const string WoodDiffusePath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/WoodenPlanks/Source/Textures/wooden_planks_diff_2k.jpg";
        private const string WoodNormalPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/WoodenPlanks/Source/Textures/wooden_planks_nor_gl_2k.jpg";
        private const string QuarryHdriPath =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/Quarry01/Source/HDRI/quarry_01_4k.exr";
        private const string RajdhaniFontPath =
            "Assets/ImpactLab/Art/ThirdParty/IndianTypeFoundry/Rajdhani/Source/Fonts/Rajdhani-SemiBold.ttf";

        private const string WoodTargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab";
        private const string BasaltTargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab";
        private const string SteelTargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";

        private const string ConcreteMaterialPath =
            MaterialRoot + "/MAT_P17_Concrete.mat";
        private const string AsphaltMaterialPath =
            MaterialRoot + "/MAT_P17_Asphalt.mat";
        private const string RockMaterialPath =
            MaterialRoot + "/MAT_P17_DarkRock.mat";
        private const string MetalMaterialPath =
            MaterialRoot + "/MAT_P17_CorrugatedMetal.mat";
        private const string WoodMaterialPath =
            MaterialRoot + "/MAT_P17_Wood.mat";
        private const string FactoryMaterialPath =
            MaterialRoot + "/MAT_P17_FactoryKit.mat";
        private const string CityMaterialPath =
            MaterialRoot + "/MAT_P17_CityKit.mat";
        private const string SafetyYellowMaterialPath =
            MaterialRoot + "/MAT_P17_SafetyYellow.mat";
        private const string IndustrialBlackMaterialPath =
            MaterialRoot + "/MAT_P17_IndustrialBlack.mat";
        private const string NavigationCyanMaterialPath =
            MaterialRoot + "/MAT_P17_NavigationCyan.mat";
        private const string WarningOrangeMaterialPath =
            MaterialRoot + "/MAT_P17_WarningOrange.mat";
        private const string SignPanelMaterialPath =
            MaterialRoot + "/MAT_P17_SignPanel.mat";

        private const uint ServiceTargetId = 22001u;
        private const uint ServiceRamSourceId = 220001u;
        private const uint LongRangeTargetId = 21901u;
        private const float ServiceRamMassKilograms = 80f;
        private const float ServiceRamSpeedMetersPerSecond = 7f;

        private static readonly string[] RequiredZoneNames =
        {
            "Environment",
            "Player Route",
            "Protected Firing Position",
            "Material Test Bay",
            "Target Gallery",
            "Grenade Arc & Blast Cell",
            "Collision Service Bay",
            "Replay Control Console",
            "Quarry Edge & Industrial Backdrop",
            "Closed Boundaries",
            "Lighting & Atmosphere",
            "Signage"
        };

        private static readonly string[] StorageAnchorNames =
        {
            "Storage Anchor T01 Wood",
            "Storage Anchor T02 Basalt",
            "Storage Anchor T03 Corrugated Steel",
            "Storage Anchor T04 Concrete",
            "Storage Anchor T05 Soft Target"
        };

        private static readonly Vector3[] StorageAnchorPositions =
        {
            new Vector3(-9f, 0f, 10f),
            new Vector3(-4f, 0f, 10f),
            new Vector3(12f, 0f, 10f),
            new Vector3(4f, 0f, 10f),
            new Vector3(-3f, 0f, 13f)
        };

        private static readonly uint[] PrimaryTargetIds =
        {
            1001u,
            2001u,
            3001u,
            4001u,
            5001u
        };

        private static readonly string[] WalkthroughNames =
        {
            "Walkthrough 01 Spawn",
            "Walkthrough 02 Shelter",
            "Walkthrough 03 Material Bay",
            "Walkthrough 04 Blast Cell",
            "Walkthrough 05 Collision Service"
        };

        private static readonly Vector3[] WalkthroughPositions =
        {
            new Vector3(0f, 0.05f, -5f),
            new Vector3(-6.5f, 0.05f, -1f),
            new Vector3(-6.5f, 0.05f, 23.5f),
            new Vector3(14f, 0.05f, 19f),
            new Vector3(-14f, 0.05f, 24f)
        };

        private static readonly WrapperSpec[] WrapperSpecs =
        {
            new WrapperSpec("FactoryFloor", FactoryModelRoot + "floor-large.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryTop", FactoryModelRoot + "top-large.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryWall", FactoryModelRoot + "structure-wall.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryDoorway", FactoryModelRoot + "structure-doorway-wide.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryWindow", FactoryModelRoot + "structure-window-wide.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryMachine", FactoryModelRoot + "machine-fortified.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryScreen", FactoryModelRoot + "screen-panel-wide.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryConveyor", FactoryModelRoot + "conveyor-long-stripe-sides.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryCatwalk", FactoryModelRoot + "catwalk-straight.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("FactoryCone", FactoryModelRoot + "cone.fbx", FactoryMaterialPath, Vector3.one),
            new WrapperSpec("CityBuildingE", CityModelRoot + "building-e.fbx", CityMaterialPath, Vector3.one * 10f),
            new WrapperSpec("CityBuildingK", CityModelRoot + "building-k.fbx", CityMaterialPath, Vector3.one * 11f),
            new WrapperSpec("CityBuildingR", CityModelRoot + "building-r.fbx", CityMaterialPath, Vector3.one * 9f),
            new WrapperSpec("CityChimney", CityModelRoot + "chimney-basic.fbx", CityMaterialPath, Vector3.one * 18f),
            new WrapperSpec("CityTank", CityModelRoot + "detail-tank.fbx", CityMaterialPath, Vector3.one * 10f)
        };

        [MenuItem("Tools/Impact Lab/Stage 22/Build Polygon17 Production Layout")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = RunForTests();
            Debug.Log(
                "[ImpactLab] Stage 22 Polygon17 authoring passed two idempotent passes. SIGNATURE=" +
                signature);
        }

        public static void RunBatch()
        {
            try
            {
                string signature = RunForTests();
                Debug.Log(
                    "[ImpactLab] Stage 22 Polygon17 authoring passed two idempotent passes. SIGNATURE=" +
                    signature);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
        }

        [MenuItem("Tools/Impact Lab/Stage 22/Capture Polygon17 Visual Audit")]
        private static void CaptureVisualAuditFromMenu()
        {
            CaptureVisualAudit();
        }

        public static void CaptureVisualAuditBatch()
        {
            try
            {
                CaptureVisualAudit();
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
        }

        /// <summary>
        /// Performs two serialized authoring passes. The second pass proves semantic
        /// idempotence while deliberately allowing Unity to assign new scene file IDs.
        /// </summary>
        public static string RunForTests()
        {
            GuardPaths();
            SceneSetup[] previousSetup =
                EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string firstSignature = BuildValidateAndSavePass();
                string secondSignature = BuildValidateAndSavePass();
                Require(
                    string.Equals(
                        firstSignature,
                        secondSignature,
                        StringComparison.Ordinal),
                    "Stage 22 authoring is not semantically idempotent.");
                return secondSignature;
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        public static string ValidateForTests()
        {
            GuardPaths();
            SceneSetup[] previousSetup =
                EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(
                    ScenePath,
                    OpenSceneMode.Single);
                return ValidateScene(scene);
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        /// <summary>
        /// Gives later scene-authoring stages the same licensed, static TMP asset contract without
        /// duplicating the source-font generation policy or rebuilding the Stage 22 environment.
        /// </summary>
        public static TMP_FontAsset EnsureHudFontAssetForStage23()
        {
            GuardPaths();
            return EnsureFontAsset();
        }

        private static string BuildValidateAndSavePass()
        {
            Stage22Assets assets = EnsureFirstPartyAssets();
            Scene scene = EditorSceneManager.OpenScene(
                ScenePath,
                OpenSceneMode.Single);
            BuildScene(scene, assets);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(
                EditorSceneManager.SaveScene(scene),
                "Polygon17 scene could not be saved.");
            AssetDatabase.SaveAssets();
            return ValidateScene(scene);
        }

        private static void GuardPaths()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            string[] paths =
            {
                ScenePath,
                FontAssetPath,
                VolumeProfilePath,
                LightingSettingsPath,
                ReflectionCubemapPath,
                SkyMaterialPath,
                FactoryColorMapPath,
                CityColorMapPath,
                ConcreteDiffusePath,
                ConcreteNormalPath,
                AsphaltDiffusePath,
                AsphaltNormalPath,
                RockDiffusePath,
                RockNormalPath,
                MetalDiffusePath,
                MetalNormalPath,
                WoodDiffusePath,
                WoodNormalPath,
                QuarryHdriPath,
                RajdhaniFontPath,
                WoodTargetPrefabPath,
                BasaltTargetPrefabPath,
                SteelTargetPrefabPath,
                DefaultVisualOutputFolder
            };
            for (int index = 0; index < paths.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(paths[index]);
            }

            for (int index = 0; index < WrapperSpecs.Length; index++)
            {
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    WrapperSpecs[index].SourcePath);
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    WrapperSpecs[index].PrefabPath);
            }
        }

        private static Stage22Assets EnsureFirstPartyAssets()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Require(lit != null && lit.isSupported, "URP Lit shader is unavailable.");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Require(
                unlit != null && unlit.isSupported,
                "URP Unlit shader is unavailable.");

            Material concrete = EnsureLitMaterial(
                ConcreteMaterialPath,
                lit,
                new Color(0.55f, 0.57f, 0.58f, 1f),
                ConcreteDiffusePath,
                ConcreteNormalPath,
                metallic: 0f,
                smoothness: 0.22f,
                new Vector2(5f, 5f));
            Material asphalt = EnsureLitMaterial(
                AsphaltMaterialPath,
                lit,
                new Color(0.36f, 0.38f, 0.39f, 1f),
                AsphaltDiffusePath,
                AsphaltNormalPath,
                metallic: 0f,
                smoothness: 0.13f,
                new Vector2(4f, 4f));
            Material rock = EnsureLitMaterial(
                RockMaterialPath,
                lit,
                new Color(0.28f, 0.31f, 0.32f, 1f),
                RockDiffusePath,
                RockNormalPath,
                metallic: 0f,
                smoothness: 0.12f,
                new Vector2(3f, 3f));
            Material metal = EnsureLitMaterial(
                MetalMaterialPath,
                lit,
                new Color(0.62f, 0.65f, 0.66f, 1f),
                MetalDiffusePath,
                MetalNormalPath,
                metallic: 0.76f,
                smoothness: 0.58f,
                new Vector2(2f, 2f));
            Material wood = EnsureLitMaterial(
                WoodMaterialPath,
                lit,
                new Color(0.72f, 0.59f, 0.43f, 1f),
                WoodDiffusePath,
                WoodNormalPath,
                metallic: 0f,
                smoothness: 0.2f,
                new Vector2(3f, 3f));
            Material factory = EnsureLitMaterial(
                FactoryMaterialPath,
                lit,
                Color.white,
                FactoryColorMapPath,
                null,
                metallic: 0.1f,
                smoothness: 0.34f,
                Vector2.one);
            Material city = EnsureLitMaterial(
                CityMaterialPath,
                lit,
                new Color(0.72f, 0.76f, 0.77f, 1f),
                CityColorMapPath,
                null,
                metallic: 0.08f,
                smoothness: 0.28f,
                Vector2.one);
            Material yellow = EnsureColorMaterial(
                SafetyYellowMaterialPath,
                unlit,
                HtmlColor("D6A91E"),
                metallic: 0f,
                smoothness: 0.24f,
                emissionScale: 0f);
            Material black = EnsureColorMaterial(
                IndustrialBlackMaterialPath,
                lit,
                HtmlColor("282E33"),
                metallic: 0.24f,
                smoothness: 0.3f,
                emissionScale: 0f);
            Material cyan = EnsureColorMaterial(
                NavigationCyanMaterialPath,
                unlit,
                HtmlColor("2BC5D8"),
                metallic: 0f,
                smoothness: 0.24f,
                emissionScale: 0f);
            Material orange = EnsureColorMaterial(
                WarningOrangeMaterialPath,
                unlit,
                HtmlColor("D85B2B"),
                metallic: 0f,
                smoothness: 0.24f,
                emissionScale: 0f);
            Material signPanel = EnsureColorMaterial(
                SignPanelMaterialPath,
                lit,
                new Color(0.035f, 0.045f, 0.052f, 1f),
                metallic: 0.52f,
                smoothness: 0.46f,
                emissionScale: 0f);

            Material sky = EnsureSkyMaterial();
            TMP_FontAsset font = EnsureFontAsset();
            VolumeProfile profile = EnsureVolumeProfile();
            EnsureLightingSettings();
            Cubemap reflection = EnsureReflectionCubemap();

            for (int index = 0; index < WrapperSpecs.Length; index++)
            {
                EnsureWrapperPrefab(WrapperSpecs[index]);
            }

            AssetDatabase.SaveAssets();
            return new Stage22Assets(
                concrete,
                asphalt,
                rock,
                metal,
                wood,
                factory,
                city,
                yellow,
                black,
                cyan,
                orange,
                signPanel,
                sky,
                font,
                profile,
                reflection);
        }

        private static Material EnsureLitMaterial(
            string path,
            Shader shader,
            Color tint,
            string diffusePath,
            string normalPath,
            float metallic,
            float smoothness,
            Vector2 tiling)
        {
            Material material = LoadOrCreateMaterial(path, shader);
            Texture2D diffuse =
                LoadRequired<Texture2D>(diffusePath);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", diffuse);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (!string.IsNullOrEmpty(normalPath))
            {
                material.SetTexture(
                    "_BumpMap",
                    LoadRequired<Texture2D>(normalPath));
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.SetTexture("_BumpMap", null);
                material.DisableKeyword("_NORMALMAP");
            }

            material.globalIlluminationFlags =
                MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnsureColorMaterial(
            string path,
            Shader shader,
            Color color,
            float metallic,
            float smoothness,
            float emissionScale)
        {
            Material material = LoadOrCreateMaterial(path, shader);
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", null);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }
            if (emissionScale > 0f &&
                material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emissionScale);
                material.globalIlluminationFlags =
                    MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", Color.black);
                }
                material.globalIlluminationFlags =
                    MaterialGlobalIlluminationFlags.None;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreateMaterial(
            string path,
            Shader shader)
        {
            ImpactLabPathGuard.EnsureParentDirectory(path);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader)
                {
                    name = Path.GetFileNameWithoutExtension(path)
                };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }
            return material;
        }

        private static Material EnsureSkyMaterial()
        {
            Shader shader = Shader.Find("Skybox/Panoramic");
            Require(
                shader != null && shader.isSupported,
                "Panoramic skybox shader is unavailable.");
            Material sky = LoadOrCreateMaterial(SkyMaterialPath, shader);
            sky.SetTexture("_MainTex", LoadRequired<Texture>(QuarryHdriPath));
            sky.SetFloat("_Exposure", 0.72f);
            sky.SetFloat("_Rotation", 112f);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        private static TMP_FontAsset EnsureFontAsset()
        {
            TMP_FontAsset existing =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    FontAssetPath);
            if (existing != null &&
                existing.atlasPopulationMode ==
                AtlasPopulationMode.Static &&
                HasAllSignageCharacters(existing))
            {
                return existing;
            }
            if (existing != null)
            {
                Require(
                    AssetDatabase.DeleteAsset(FontAssetPath),
                    "Incomplete Stage 22 TMP font asset could not be replaced.");
            }

            ImpactLabPathGuard.EnsureParentDirectory(FontAssetPath);
            Font source = LoadRequired<Font>(RajdhaniFontPath);
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                source,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                false);
            Require(fontAsset != null, "Rajdhani TMP font asset could not be created.");
            fontAsset.name = "FA_RajdhaniSemiBold_P17";
            SeedAndFreezeFontAsset(fontAsset);
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            Texture2D[] atlasTextures = fontAsset.atlasTextures;
            for (int index = 0;
                 atlasTextures != null && index < atlasTextures.Length;
                 index++)
            {
                Texture2D atlas = atlasTextures[index];
                if (atlas == null ||
                    AssetDatabase.Contains(atlas))
                {
                    continue;
                }
                atlas.name = fontAsset.name + "_Atlas_" + index;
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
            if (fontAsset.material != null &&
                !AssetDatabase.Contains(fontAsset.material))
            {
                fontAsset.material.name = fontAsset.name + "_Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static void SeedAndFreezeFontAsset(
            TMP_FontAsset fontAsset)
        {
            fontAsset.atlasPopulationMode =
                AtlasPopulationMode.Dynamic;
            bool added = fontAsset.TryAddCharacters(
                RequiredSignageGlyphs,
                out string missingCharacters);
            Require(
                added || string.IsNullOrEmpty(missingCharacters),
                "Rajdhani is missing required signage glyphs: " +
                missingCharacters);
            fontAsset.atlasPopulationMode =
                AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fontAsset);
        }

        private static bool HasAllSignageCharacters(
            TMP_FontAsset fontAsset)
        {
            for (int index = 0;
                 index < RequiredSignageGlyphs.Length;
                 index++)
            {
                char character = RequiredSignageGlyphs[index];
                if (!fontAsset.HasCharacter(
                        character,
                        searchFallbacks: false,
                        tryAddCharacter: false))
                {
                    return false;
                }
            }
            return true;
        }

        private static VolumeProfile EnsureVolumeProfile()
        {
            ImpactLabPathGuard.EnsureParentDirectory(VolumeProfilePath);
            VolumeProfile profile =
                AssetDatabase.LoadAssetAtPath<VolumeProfile>(
                    VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "VP_Polygon17";
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            profile.components.RemoveAll(
                component => component == null);

            Tonemapping tonemapping =
                GetOrAddVolumeComponent<Tonemapping>(profile);
            tonemapping.active = true;
            SetParameter(tonemapping.mode, TonemappingMode.Neutral);

            ColorAdjustments color =
                GetOrAddVolumeComponent<ColorAdjustments>(profile);
            color.active = true;
            SetParameter(color.postExposure, -0.08f);
            SetParameter(color.contrast, 7f);
            SetParameter(color.saturation, -4f);
            SetParameter(color.colorFilter, Color.white);

            Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
            bloom.active = true;
            SetParameter(bloom.intensity, 0.08f);
            SetParameter(bloom.threshold, 1.25f);
            SetParameter(bloom.scatter, 0.55f);

            Vignette vignette = GetOrAddVolumeComponent<Vignette>(profile);
            vignette.active = true;
            SetParameter(vignette.intensity, 0.075f);
            SetParameter(vignette.smoothness, 0.28f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                VolumeProfilePath,
                ImportAssetOptions.ForceUpdate);
            return LoadRequired<VolumeProfile>(VolumeProfilePath);
        }

        private static T GetOrAddVolumeComponent<T>(VolumeProfile profile)
            where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
            {
                PersistVolumeComponent(profile, component);
                return component;
            }
            component = profile.Add<T>(true);
            PersistVolumeComponent(profile, component);
            return component;
        }

        private static void PersistVolumeComponent(
            VolumeProfile profile,
            VolumeComponent component)
        {
            Require(
                component != null,
                "Volume component creation returned null.");
            component.hideFlags =
                HideFlags.HideInHierarchy |
                HideFlags.HideInInspector;
            component.name = component.GetType().Name;
            if (!AssetDatabase.Contains(component))
            {
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
        }

        private static void SetParameter<T>(
            VolumeParameter<T> parameter,
            T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }

        private static Cubemap EnsureReflectionCubemap()
        {
            ImpactLabPathGuard.EnsureParentDirectory(
                ReflectionCubemapPath);
            Cubemap cubemap =
                AssetDatabase.LoadAssetAtPath<Cubemap>(
                    ReflectionCubemapPath);
            if (cubemap == null)
            {
                cubemap = new Cubemap(
                    64,
                    TextureFormat.RGBA32,
                    mipChain: true)
                {
                    name = "CUBE_Polygon17Quarry"
                };
                AssetDatabase.CreateAsset(
                    cubemap,
                    ReflectionCubemapPath);
            }

            Color[] pixels = new Color[64 * 64];
            CubemapFace[] faces =
            {
                CubemapFace.PositiveX,
                CubemapFace.NegativeX,
                CubemapFace.PositiveY,
                CubemapFace.NegativeY,
                CubemapFace.PositiveZ,
                CubemapFace.NegativeZ
            };
            for (int faceIndex = 0;
                 faceIndex < faces.Length;
                 faceIndex++)
            {
                Color horizon = faceIndex == 2
                    ? new Color(0.28f, 0.36f, 0.43f, 1f)
                    : faceIndex == 3
                        ? new Color(0.12f, 0.105f, 0.09f, 1f)
                        : new Color(
                            0.2f + faceIndex * 0.012f,
                            0.235f + faceIndex * 0.01f,
                            0.25f + faceIndex * 0.008f,
                            1f);
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f;
                    Color value = Color.Lerp(
                        new Color(0.11f, 0.1f, 0.085f, 1f),
                        horizon,
                        t);
                    for (int x = 0; x < 64; x++)
                    {
                        pixels[y * 64 + x] = value;
                    }
                }
                cubemap.SetPixels(pixels, faces[faceIndex]);
            }
            cubemap.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            EditorUtility.SetDirty(cubemap);
            return cubemap;
        }

        private static LightingSettings EnsureLightingSettings()
        {
            ImpactLabPathGuard.EnsureParentDirectory(
                LightingSettingsPath);
            LightingSettings settings =
                AssetDatabase.LoadAssetAtPath<LightingSettings>(
                    LightingSettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                settings.name = "LS_Polygon17";
                AssetDatabase.CreateAsset(
                    settings,
                    LightingSettingsPath);
            }

            settings.realtimeGI = false;
            settings.bakedGI = true;
            settings.mixedBakeMode = MixedLightingMode.Shadowmask;
            settings.lightmapper =
                LightingSettings.Lightmapper.ProgressiveCPU;
            settings.sampling = LightingSettings.Sampling.Fixed;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 256;
            settings.environmentSampleCount = 128;
            settings.minBounces = 1;
            settings.maxBounces = 2;
            settings.lightmapResolution = 15f;
            settings.lightmapPadding = 2;
            settings.lightmapMaxSize = 1024;
            settings.lightmapCompression =
                LightmapCompression.HighQuality;
            settings.directionalityMode =
                LightmapsMode.CombinedDirectional;
            settings.ao = true;
            settings.aoMaxDistance = 1.2f;
            settings.aoExponentDirect = 0.45f;
            settings.aoExponentIndirect = 0.75f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static void EnsureWrapperPrefab(WrapperSpec spec)
        {
            ImpactLabPathGuard.EnsureParentDirectory(spec.PrefabPath);
            GameObject source = LoadRequired<GameObject>(spec.SourcePath);
            Material material = LoadRequired<Material>(spec.MaterialPath);
            var root = new GameObject("P17_" + spec.Name);
            try
            {
                GameObject visual = UnityEngine.Object.Instantiate(source);
                visual.name = "Approved " + spec.Name + " Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = spec.VisualScale;
                Collider[] colliders =
                    visual.GetComponentsInChildren<Collider>(true);
                for (int index = 0; index < colliders.Length; index++)
                {
                    UnityEngine.Object.DestroyImmediate(colliders[index]);
                }
                AssignMaterialRecursive(visual, material);
                GameObject saved =
                    PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
                Require(
                    saved != null,
                    "Could not save Stage 22 wrapper " + spec.PrefabPath + ".");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssignMaterialRecursive(
            GameObject root,
            Material material)
        {
            Renderer[] renderers =
                root.GetComponentsInChildren<Renderer>(true);
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                int materialCount = Mathf.Max(
                    1,
                    renderer.sharedMaterials != null
                        ? renderer.sharedMaterials.Length
                        : 0);
                var materials = new Material[materialCount];
                for (int materialIndex = 0;
                     materialIndex < materials.Length;
                     materialIndex++)
                {
                    materials[materialIndex] = material;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static void BuildScene(
            Scene scene,
            Stage22Assets assets)
        {
            Require(
                scene.IsValid() && scene.isLoaded,
                "Polygon17 scene is not loaded.");
            DestroyRootIfPresent(scene, ProductionRootName);

            GameObject legacyStage21 =
                FindSceneRoot(scene, Stage21RootName);
            Require(
                legacyStage21 != null,
                "Stage 21 compatibility fixture is missing.");
            legacyStage21.SetActive(false);

            Transform[] galleryTargets = FindGalleryTargets(scene);
            ConfigureLongRangeTarget(scene);

            GameObject production = CreateSceneRoot(
                scene,
                ProductionRootName);
            var zones =
                new Dictionary<string, Transform>(
                    StringComparer.Ordinal);
            for (int index = 0;
                 index < RequiredZoneNames.Length;
                 index++)
            {
                GameObject zone = CreateEmpty(
                    RequiredZoneNames[index],
                    production.transform,
                    Vector3.zero,
                    Quaternion.identity);
                zones.Add(RequiredZoneNames[index], zone.transform);
            }

            BuildEnvironment(zones["Environment"], assets);
            BuildPlayerRoute(zones["Player Route"], assets);
            BuildFiringPosition(
                zones["Protected Firing Position"],
                assets);
            BuildMaterialBay(zones["Material Test Bay"], assets);
            BuildGallery(
                zones["Target Gallery"],
                galleryTargets);
            BuildGrenadeCell(
                scene,
                zones["Grenade Arc & Blast Cell"],
                assets);
            BuildCollisionService(
                scene,
                zones["Collision Service Bay"],
                assets);
            BuildReplayConsole(
                zones["Replay Control Console"],
                assets);
            BuildBackdrop(
                scene,
                zones["Quarry Edge & Industrial Backdrop"],
                assets);
            BuildBoundaries(zones["Closed Boundaries"], assets);
            BuildLighting(
                scene,
                zones["Lighting & Atmosphere"],
                assets);
            BuildSignage(zones["Signage"], assets);

            ConfigureGalleryTargets(
                galleryTargets,
                zones["Target Gallery"]);
            WirePlayer(scene, zones["Target Gallery"]);
            ImpactLabStage23HudSetup.ConfigureLoadedScene(scene);
            ImpactLabStage24FeedbackSetup
                .RebindLoadedPolygonPresenterIfPresent(scene);
            Lightmapping.lightingSettings =
                LoadRequired<LightingSettings>(LightingSettingsPath);
            ConfigureRenderSettings(assets);
            SetStaticRecursive(production, false);
            SetEnvironmentStatic(zones);
            SetDynamicTargetLighting(galleryTargets);
            Physics.SyncTransforms();
        }

        private static void BuildEnvironment(
            Transform parent,
            Stage22Assets assets)
        {
            float[] xCenters = { -19.5f, -6.5f, 6.5f, 19.5f };
            float[] zCenters = { -5.5f, 11.5f, 28.5f, 45.5f };
            for (int z = 0; z < zCenters.Length; z++)
            {
                for (int x = 0; x < xCenters.Length; x++)
                {
                    Material material =
                        ((x + z) & 1) == 0
                            ? assets.Asphalt
                            : assets.Concrete;
                    CreateSolidPrimitive(
                        PrimitiveType.Cube,
                        "Floor Module " + (z * 4 + x + 1)
                            .ToString("00", CultureInfo.InvariantCulture),
                        parent,
                        new Vector3(
                            xCenters[x],
                            -0.1f,
                            zCenters[z]),
                        new Vector3(13f, 0.2f, 17f),
                        material);
                }
            }

            PlaceWrapper(
                parent,
                "FactoryFloor",
                "Approved Factory Floor Accent A",
                new Vector3(-8f, 0.012f, 6f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "FactoryFloor",
                "Approved Factory Floor Accent B",
                new Vector3(8f, 0.012f, 6f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "FactoryDoorway",
                "Approved Intro Doorway",
                new Vector3(0f, 0f, -6f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "FactoryWall",
                "Approved Corridor Wall Detail Left",
                new Vector3(-3.15f, 0f, -9.5f),
                Quaternion.Euler(0f, 90f, 0f));
            PlaceWrapper(
                parent,
                "FactoryWall",
                "Approved Corridor Wall Detail Right",
                new Vector3(3.15f, 0f, -9.5f),
                Quaternion.Euler(0f, 90f, 0f));
        }

        private static void BuildPlayerRoute(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Intro Corridor Left Wall",
                parent,
                new Vector3(-3.2f, 1.45f, -9f),
                new Vector3(0.3f, 2.9f, 10f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Intro Corridor Right Wall",
                parent,
                new Vector3(3.2f, 1.45f, -9f),
                new Vector3(0.3f, 2.9f, 10f),
                assets.Concrete);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Intro Corridor Canopy",
                parent,
                new Vector3(0f, 3.05f, -9f),
                new Vector3(6.7f, 0.18f, 10f),
                assets.Metal);

            for (int index = 0;
                 index < WalkthroughNames.Length;
                 index++)
            {
                CreateEmpty(
                    WalkthroughNames[index],
                    parent,
                    WalkthroughPositions[index],
                    Quaternion.identity);
            }

            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Cyan Route Stripe West",
                parent,
                new Vector3(-6.5f, 0.013f, 11f),
                new Vector3(0.12f, 0.012f, 25f),
                assets.Cyan);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Cyan Route Stripe Blast",
                parent,
                new Vector3(7f, 0.014f, 21.25f),
                new Vector3(27f, 0.012f, 0.11f),
                assets.Cyan);
        }

        private static void BuildFiringPosition(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Shelter Left Ballistic Wall",
                parent,
                new Vector3(-8f, 1.7f, 0f),
                new Vector3(0.45f, 3.4f, 8f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Shelter Right Ballistic Wall",
                parent,
                new Vector3(8f, 1.7f, 0f),
                new Vector3(0.45f, 3.4f, 8f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Shelter Roof",
                parent,
                new Vector3(0f, 3.45f, 0f),
                new Vector3(16.5f, 0.28f, 8f),
                assets.Metal);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Shelter Rear Left",
                parent,
                new Vector3(-5.5f, 1.7f, -4f),
                new Vector3(5f, 3.4f, 0.35f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Shelter Rear Right",
                parent,
                new Vector3(5.5f, 1.7f, -4f),
                new Vector3(5f, 3.4f, 0.35f),
                assets.Concrete);

            CreateFiringMark(
                parent,
                "SHOTGUN // CLOSE (12 m)",
                new Vector3(0f, 0.025f, 16f),
                assets.WarningOrange);
            CreateFiringMark(
                parent,
                "PISTOL // MID (28 m)",
                new Vector3(0f, 0.025f, 0f),
                assets.Cyan);
            CreateFiringMark(
                parent,
                "SNIPER // LONG (120 m)",
                new Vector3(9f, 0.025f, -9f),
                assets.Yellow);

            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Pistol Clear Muzzle Lane",
                parent,
                new Vector3(0f, 0.012f, 14f),
                new Vector3(0.08f, 0.01f, 28f),
                assets.Cyan);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Sniper Clear Muzzle Lane",
                parent,
                new Vector3(9f, 0.011f, 51f),
                new Vector3(0.055f, 0.009f, 120f),
                assets.Yellow);
            PlaceWrapper(
                parent,
                "FactoryTop",
                "Approved Shelter Canopy Detail",
                new Vector3(-4f, 3.6f, 0f),
                Quaternion.identity);
        }

        private static void CreateFiringMark(
            Transform parent,
            string name,
            Vector3 position,
            Material material)
        {
            CreateVisualPrimitive(
                PrimitiveType.Cylinder,
                name,
                parent,
                position,
                new Vector3(1.25f, 0.012f, 1.25f),
                material);
        }

        private static void BuildMaterialBay(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Mechanical Stand Foundation",
                parent,
                new Vector3(0f, -0.09f, 28f),
                new Vector3(8f, 0.18f, 6f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Mechanical Stand Left Guard",
                parent,
                new Vector3(-4.1f, 0.8f, 28f),
                new Vector3(0.22f, 1.6f, 6f),
                assets.Yellow);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Mechanical Stand Right Guard",
                parent,
                new Vector3(4.1f, 0.8f, 28f),
                new Vector3(0.22f, 1.6f, 6f),
                assets.Yellow);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Dent Rake Backdrop",
                parent,
                new Vector3(0f, 1.75f, 31.1f),
                new Vector3(5.8f, 3.5f, 0.12f),
                assets.IndustrialBlack);

            PlaceWrapper(
                parent,
                "FactoryMachine",
                "Approved Mechanical Stand Drive Left",
                new Vector3(-5.1f, 0f, 29.2f),
                Quaternion.Euler(0f, 90f, 0f));
            PlaceWrapper(
                parent,
                "FactoryMachine",
                "Approved Mechanical Stand Drive Right",
                new Vector3(5.1f, 0f, 29.2f),
                Quaternion.Euler(0f, -90f, 0f));
            PlaceWrapper(
                parent,
                "FactoryConveyor",
                "Approved Target Feed Left",
                new Vector3(-5.2f, 0.2f, 26.6f),
                Quaternion.Euler(0f, 90f, 0f));
            PlaceWrapper(
                parent,
                "FactoryConveyor",
                "Approved Target Feed Right",
                new Vector3(5.2f, 0.2f, 26.6f),
                Quaternion.Euler(0f, 90f, 0f));
        }

        private static void BuildGallery(
            Transform parent,
            Transform[] galleryTargets)
        {
            Transform deployed = CreateEmpty(
                "Deployed Target Anchor",
                parent,
                new Vector3(0f, 0f, 28f),
                Quaternion.Euler(0f, 180f, 0f)).transform;
            var storageAnchors = new Transform[5];
            for (int index = 0; index < storageAnchors.Length; index++)
            {
                storageAnchors[index] = CreateEmpty(
                    StorageAnchorNames[index],
                    parent,
                    StorageAnchorPositions[index],
                    Quaternion.Euler(0f, 180f, 0f)).transform;
            }

            Polygon17TargetGalleryController controller =
                parent.gameObject.AddComponent<
                    Polygon17TargetGalleryController>();
            var serialized = new SerializedObject(controller);
            SetObject(serialized, "deployedTargetAnchor", deployed);
            SetObjectArray(
                serialized,
                "storageAnchors",
                storageAnchors);
            SetObjectArray(
                serialized,
                "targetRoots",
                galleryTargets);
            SetUIntArray(
                serialized,
                "primaryTargetIds",
                PrimaryTargetIds);
            SetInteger(serialized, "initialSelectedSlot", 0);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        private static void ConfigureGalleryTargets(
            Transform[] targets,
            Transform gallery)
        {
            Transform deployed =
                gallery.Find("Deployed Target Anchor");
            Require(deployed != null, "Gallery deployed anchor is missing.");
            targets[0].SetPositionAndRotation(
                deployed.position,
                deployed.rotation);
            for (int index = 1; index < targets.Length; index++)
            {
                Transform storage =
                    gallery.Find(StorageAnchorNames[index]);
                Require(
                    storage != null,
                    "Gallery storage anchor is missing.");
                targets[index].SetPositionAndRotation(
                    storage.position,
                    storage.rotation);
            }
        }

        private static void BuildGrenadeCell(
            Scene scene,
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Cell Floor",
                parent,
                new Vector3(18f, -0.08f, 29f),
                new Vector3(10f, 0.16f, 10f),
                assets.Asphalt);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Cell Left Containment",
                parent,
                new Vector3(13.15f, 2.35f, 29f),
                new Vector3(0.5f, 4.7f, 10f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Cell Right Containment",
                parent,
                new Vector3(22.85f, 2.35f, 29f),
                new Vector3(0.5f, 4.7f, 10f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Cell Rear Backstop",
                parent,
                new Vector3(18f, 2.35f, 33.85f),
                new Vector3(10f, 4.7f, 0.5f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Blast Cell Capture Roof",
                parent,
                new Vector3(18f, 4.72f, 29f),
                new Vector3(10f, 0.24f, 10f),
                assets.Metal);

            CreateVisualPrimitive(
                PrimitiveType.Cylinder,
                "Grenade Firing Pad",
                parent,
                new Vector3(18f, 0.02f, 15.5f),
                new Vector3(1.35f, 0.012f, 1.35f),
                assets.WarningOrange);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Grenade Arc Floor Guide",
                parent,
                new Vector3(18f, 0.013f, 22.25f),
                new Vector3(0.08f, 0.01f, 13.5f),
                assets.WarningOrange);
            CreateVisualPrimitive(
                PrimitiveType.Sphere,
                "Blast Detonation Reference",
                parent,
                new Vector3(18f, 1.25f, 29f),
                Vector3.one * 0.23f,
                assets.WarningOrange);
            CreateVisualPrimitive(
                PrimitiveType.Cylinder,
                "Blast Radius 4.25 m",
                parent,
                new Vector3(18f, 0.015f, 29f),
                new Vector3(4.25f, 0.009f, 4.25f),
                assets.WarningOrange);

            CreatePreparedStaticTarget(
                scene,
                parent,
                WoodTargetPrefabPath,
                "Blast Cell Target A - Wood",
                new Vector3(15.8f, 0f, 31f),
                22101u);
            CreatePreparedStaticTarget(
                scene,
                parent,
                SteelTargetPrefabPath,
                "Blast Cell Target B - Corrugated Steel",
                new Vector3(18f, 0f, 32f),
                22102u);
            CreatePreparedStaticTarget(
                scene,
                parent,
                WoodTargetPrefabPath,
                "Blast Cell Target C - Wood",
                new Vector3(20.2f, 0f, 31f),
                22103u);

            PlaceWrapper(
                parent,
                "FactoryCone",
                "Blast Cell Safety Cone Left",
                new Vector3(14.2f, 0f, 23.7f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "FactoryCone",
                "Blast Cell Safety Cone Right",
                new Vector3(21.8f, 0f, 23.7f),
                Quaternion.identity);
        }

        private static void BuildCollisionService(
            Scene scene,
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Service Bay Floor",
                parent,
                new Vector3(-18f, -0.08f, 31f),
                new Vector3(10f, 0.16f, 10f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Service Bay Left Fence",
                parent,
                new Vector3(-23f, 1.3f, 31f),
                new Vector3(0.24f, 2.6f, 10f),
                assets.Metal);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Service Bay Right Fence",
                parent,
                new Vector3(-13f, 1.3f, 31f),
                new Vector3(0.24f, 2.6f, 10f),
                assets.Metal);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Service Bay Rear Stop",
                parent,
                new Vector3(-18f, 1.8f, 35.8f),
                new Vector3(10f, 3.6f, 0.45f),
                assets.Concrete);

            Transform ramStart = CreateEmpty(
                "Ram Start",
                parent,
                new Vector3(-18f, 1.15f, 30.4f),
                Quaternion.identity).transform;
            GameObject ram = CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Heavy Collision Ram",
                parent,
                ramStart.position,
                new Vector3(0.6f, 0.6f, 0.8f),
                assets.Yellow);
            Rigidbody body = ram.AddComponent<Rigidbody>();
            body.mass = ServiceRamMassKilograms;
            body.useGravity = false;
            body.isKinematic = true;
            body.detectCollisions = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode =
                CollisionDetectionMode.ContinuousSpeculative;

            CollisionImpactEmitter emitter =
                ram.AddComponent<CollisionImpactEmitter>();
            var emitterSerialized = new SerializedObject(emitter);
            SetLong(
                emitterSerialized,
                "stableSourceId",
                ServiceRamSourceId);
            SetFloat(
                emitterSerialized,
                "minimumImpulseNewtonSeconds",
                25f);
            SetFloat(
                emitterSerialized,
                "minimumClosingSpeedMetersPerSecond",
                2f);
            SetFloat(
                emitterSerialized,
                "requestedRadiusMeters",
                0.36f);
            SetFloat(
                emitterSerialized,
                "perReceiverCooldownSeconds",
                0.35f);
            SetInteger(
                emitterSerialized,
                "cooldownTargetCapacity",
                8);
            emitterSerialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject shaft = CreateVisualPrimitive(
                PrimitiveType.Cylinder,
                "Ram Shaft",
                ram.transform,
                ram.transform.position,
                new Vector3(0.3f, 0.9f, 0.3f),
                assets.IndustrialBlack);
            shaft.transform.localPosition = new Vector3(0f, 0f, -1.1f);
            shaft.transform.localRotation =
                Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale =
                new Vector3(0.3f, 0.9f, 0.3f);

            GameObject target = CreatePreparedStaticTarget(
                scene,
                parent,
                SteelTargetPrefabPath,
                "Service Collision Target - Corrugated Steel",
                new Vector3(-18f, 0f, 34f),
                ServiceTargetId);
            DeformableMesh deformable =
                target.GetComponentInChildren<DeformableMesh>(true);
            DeformationCollisionReceiver receiver =
                target.GetComponent<DeformationCollisionReceiver>();
            Require(
                deformable != null && receiver != null,
                "Service target preparation failed.");

            CollisionRamDemoController controller =
                parent.gameObject.AddComponent<
                    CollisionRamDemoController>();
            var serialized = new SerializedObject(controller);
            SetObject(serialized, "ramBody", body);
            SetObject(serialized, "impactEmitter", emitter);
            SetObject(serialized, "targetReceiver", receiver);
            SetObject(serialized, "deformableTarget", deformable);
            SetObject(serialized, "ramStart", ramStart);
            SetFloat(
                serialized,
                "ramMassKilograms",
                ServiceRamMassKilograms);
            SetFloat(
                serialized,
                "launchSpeedMetersPerSecond",
                ServiceRamSpeedMetersPerSecond);
            SetBoolean(serialized, "autoLaunch", false);
            SetVector2(
                serialized,
                "screenPosition",
                new Vector2(16f, 260f));
            SetFloat(serialized, "displayWidth", 520f);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PlaceWrapper(
                parent,
                "FactoryMachine",
                "Approved Ram Service Machinery",
                new Vector3(-21.5f, 0f, 28f),
                Quaternion.identity);
        }

        private static GameObject CreatePreparedStaticTarget(
            Scene scene,
            Transform parent,
            string prefabPath,
            string name,
            Vector3 position,
            uint firstStableId)
        {
            GameObject prefab = LoadRequired<GameObject>(prefabPath);
            GameObject instance =
                (GameObject)PrefabUtility.InstantiatePrefab(
                    prefab,
                    scene);
            Require(instance != null, "Target prefab could not be instantiated.");
            instance.name = name;
            instance.transform.SetParent(parent, true);
            instance.transform.SetPositionAndRotation(
                position,
                Quaternion.Euler(0f, 180f, 0f));
            instance.transform.localScale = Vector3.one;
            instance.SetActive(true);
            DeformableMesh[] deformables =
                instance.GetComponentsInChildren<DeformableMesh>(true);
            Require(
                deformables.Length > 0,
                name + " has no DeformableMesh.");
            for (int index = 0; index < deformables.Length; index++)
            {
                var serialized = new SerializedObject(deformables[index]);
                SetLong(
                    serialized,
                    "stableTargetId",
                    firstStableId + (uint)index);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            DeformationCollisionReceiver receiver =
                instance.GetComponent<DeformationCollisionReceiver>();
            if (receiver == null)
            {
                receiver =
                    instance.AddComponent<
                        DeformationCollisionReceiver>();
            }
            var receiverSerialized = new SerializedObject(receiver);
            SetObject(
                receiverSerialized,
                "receiverBehaviour",
                deformables[0]);
            receiverSerialized.ApplyModifiedPropertiesWithoutUndo();
            SetDynamicTargetLighting(new[] { instance.transform });
            return instance;
        }

        private static void BuildReplayConsole(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Replay Console Plinth",
                parent,
                new Vector3(-6.5f, 0.55f, -2.3f),
                new Vector3(2.3f, 1.1f, 0.9f),
                assets.IndustrialBlack);
            PlaceWrapper(
                parent,
                "FactoryScreen",
                "Approved Replay Screen",
                new Vector3(-6.5f, 1.2f, -2.25f),
                Quaternion.Euler(0f, 180f, 0f));
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Replay Console Cyan Status",
                parent,
                new Vector3(-6.5f, 1.35f, -2.74f),
                new Vector3(1.35f, 0.16f, 0.025f),
                assets.Cyan);
        }

        private static void BuildBackdrop(
            Scene scene,
            Transform parent,
            Stage22Assets assets)
        {
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Quarry Terrace Left",
                parent,
                new Vector3(-18f, 3f, 61f),
                new Vector3(17f, 7f, 14f),
                assets.Rock,
                Quaternion.Euler(-8f, 12f, 0f));
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Quarry Terrace Right",
                parent,
                new Vector3(18f, 4f, 63f),
                new Vector3(17f, 9f, 18f),
                assets.Rock,
                Quaternion.Euler(-6f, -10f, 0f));
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Quarry Rim West",
                parent,
                new Vector3(-9.5f, 8f, 79f),
                new Vector3(33f, 16f, 15f),
                assets.Rock);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Quarry Rim East",
                parent,
                new Vector3(18.5f, 8f, 79f),
                new Vector3(15f, 16f, 15f),
                assets.Rock);

            PlaceWrapper(
                parent,
                "CityBuildingE",
                "Approved Industrial Building E",
                new Vector3(-20f, 0f, 72f),
                Quaternion.Euler(0f, 12f, 0f));
            PlaceWrapper(
                parent,
                "CityBuildingK",
                "Approved Industrial Building K",
                new Vector3(20f, 0f, 82f),
                Quaternion.Euler(0f, -16f, 0f));
            PlaceWrapper(
                parent,
                "CityBuildingR",
                "Approved Industrial Building R",
                new Vector3(-2f, 0f, 96f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "CityChimney",
                "Approved Industrial Chimney",
                new Vector3(-14f, 0f, 88f),
                Quaternion.identity);
            PlaceWrapper(
                parent,
                "CityTank",
                "Approved Industrial Tank",
                new Vector3(15f, 0f, 68f),
                Quaternion.identity);
        }

        private static void BuildBoundaries(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "West Closed Boundary",
                parent,
                new Vector3(-25.75f, 1.35f, 20f),
                new Vector3(0.5f, 2.7f, 68f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "East Closed Boundary",
                parent,
                new Vector3(25.75f, 1.35f, 20f),
                new Vector3(0.5f, 2.7f, 68f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "South Boundary Left",
                parent,
                new Vector3(-14f, 1.35f, -13.75f),
                new Vector3(24f, 2.7f, 0.5f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "South Boundary Right",
                parent,
                new Vector3(14f, 1.35f, -13.75f),
                new Vector3(24f, 2.7f, 0.5f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "South Boundary Center",
                parent,
                new Vector3(0f, 1.35f, -13.75f),
                new Vector3(4f, 2.7f, 0.5f),
                assets.Metal);

            // The rear wall is split around x=9 so the physical 120 m sniper
            // projectile can cross the map boundary. The slit remains narrower
            // than the player controller, preserving physical containment.
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Rear Backstop West",
                parent,
                new Vector3(-8.625f, 4f, 52f),
                new Vector3(34.75f, 8f, 0.8f),
                assets.Concrete);
            CreateSolidPrimitive(
                PrimitiveType.Cube,
                "Rear Backstop East",
                parent,
                new Vector3(17.625f, 4f, 52f),
                new Vector3(16.75f, 8f, 0.8f),
                assets.Concrete);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Sniper Aperture Yellow Frame Left",
                parent,
                new Vector3(8.75f, 4f, 51.55f),
                new Vector3(0.14f, 8f, 0.1f),
                assets.Yellow);
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Sniper Aperture Yellow Frame Right",
                parent,
                new Vector3(9.25f, 4f, 51.55f),
                new Vector3(0.14f, 8f, 0.1f),
                assets.Yellow);
        }

        private static void BuildLighting(
            Scene scene,
            Transform parent,
            Stage22Assets assets)
        {
            Light[] sceneLights =
                FindComponentsInScene<Light>(scene);
            for (int index = 0; index < sceneLights.Length; index++)
            {
                Light light = sceneLights[index];
                if (light.transform.IsChildOf(parent))
                {
                    continue;
                }
                if (light.type == LightType.Directional)
                {
                    light.enabled = false;
                }
            }

            GameObject keyObject = CreateEmpty(
                "Polygon17 Warm Mixed Key",
                parent,
                new Vector3(0f, 12f, 8f),
                Quaternion.Euler(34f, -42f, 0f));
            Light key = keyObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.useColorTemperature = true;
            key.colorTemperature = 4500f;
            key.color = new Color(1f, 0.93f, 0.82f, 1f);
            key.intensity = 1.28f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.82f;
            key.lightmapBakeType = LightmapBakeType.Mixed;

            CreateRakeLight(
                parent,
                "Material Bay Rake Left",
                new Vector3(-7f, 5.2f, 21.5f),
                new Vector3(0f, 1.5f, 28f),
                new Color(1f, 0.64f, 0.35f, 1f),
                6f);
            CreateRakeLight(
                parent,
                "Material Bay Fill Right",
                new Vector3(7f, 4.2f, 24f),
                new Vector3(0f, 1.4f, 28f),
                new Color(0.35f, 0.64f, 1f, 1f),
                3.2f);

            GameObject probeGroupObject = CreateEmpty(
                "Polygon17 Light Probe Lattice",
                parent,
                Vector3.zero,
                Quaternion.identity);
            LightProbeGroup probeGroup =
                probeGroupObject.AddComponent<LightProbeGroup>();
            var probePositions = new List<Vector3>(36);
            float[] xs = { -18f, -6f, 6f, 18f };
            float[] zs = { -6f, 10f, 28f, 46f };
            float[] ys = { 0.75f, 2.4f };
            for (int y = 0; y < ys.Length; y++)
            {
                for (int z = 0; z < zs.Length; z++)
                {
                    for (int x = 0; x < xs.Length; x++)
                    {
                        probePositions.Add(
                            new Vector3(xs[x], ys[y], zs[z]));
                    }
                }
            }
            probeGroup.probePositions = probePositions.ToArray();

            CreateReflectionProbe(
                parent,
                "Material Bay Reflection Probe",
                new Vector3(0f, 2.4f, 22f),
                new Vector3(23f, 7f, 38f),
                assets.Reflection);
            CreateReflectionProbe(
                parent,
                "Blast Cell Reflection Probe",
                new Vector3(18f, 2.2f, 29f),
                new Vector3(11f, 6f, 12f),
                assets.Reflection);

            GameObject volumeObject = CreateEmpty(
                "Polygon17 Global Volume",
                parent,
                Vector3.zero,
                Quaternion.identity);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 22f;
            volume.weight = 1f;
            // Creating TMP and wrapper assets may trigger an AssetDatabase refresh,
            // invalidating the pre-refresh managed wrapper. Resolve the serialized
            // asset again at the exact point where the scene reference is written.
            volume.sharedProfile =
                LoadRequired<VolumeProfile>(VolumeProfilePath);
        }

        private static void CreateRakeLight(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 lookAt,
            Color color,
            float intensity)
        {
            GameObject lightObject = CreateEmpty(
                name,
                parent,
                position,
                Quaternion.LookRotation(lookAt - position, Vector3.up));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = 24f;
            light.spotAngle = 54f;
            light.innerSpotAngle = 28f;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Mixed;
        }

        private static void CreateReflectionProbe(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 size,
            Cubemap cubemap)
        {
            GameObject probeObject = CreateEmpty(
                name,
                parent,
                position,
                Quaternion.identity);
            ReflectionProbe probe =
                probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = cubemap;
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.size = size;
            probe.intensity = 0.88f;
            probe.importance = 2;
        }

        private static void BuildSignage(
            Transform parent,
            Stage22Assets assets)
        {
            CreateSign(
                parent,
                "Sign Main Identity",
                "POLYGON 17 // IMPACT LAB",
                new Vector3(0f, 3.8f, -5.8f),
                new Vector2(8.5f, 1.1f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Fire Line",
                "FIRE LINE",
                new Vector3(0f, 2.5f, -3.78f),
                new Vector2(4f, 0.85f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Shotgun",
                "SHOTGUN // CLOSE",
                new Vector3(-2.2f, 0.75f, 16f),
                new Vector2(3.8f, 0.65f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Pistol",
                "PISTOL // MID",
                new Vector3(-2.2f, 0.75f, 0f),
                new Vector2(3.8f, 0.65f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Sniper",
                "SNIPER // LONG",
                new Vector3(11.3f, 0.75f, -9f),
                new Vector2(4f, 0.65f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Blast Cell",
                "BLAST CELL",
                new Vector3(18f, 3.6f, 23.86f),
                new Vector2(4.5f, 0.9f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);
            CreateSign(
                parent,
                "Sign Replay Control",
                "REPLAY CONTROL",
                new Vector3(-6.5f, 2f, -2.78f),
                new Vector2(4.2f, 0.75f),
                Quaternion.Euler(0f, 180f, 0f),
                assets);

            string[] labels =
            {
                "T01 // WOOD",
                "T02 // BASALT",
                "T03 // CORRUGATED STEEL",
                "T04 // CONCRETE",
                "T05 // SOFT TARGET"
            };
            float[] xs = { -8f, -4f, 0f, 4f, 8f };
            for (int index = 0; index < labels.Length; index++)
            {
                CreateSign(
                    parent,
                    "Sign Target " + (index + 1),
                    labels[index],
                    new Vector3(xs[index], 3f, 31.25f),
                    new Vector2(3.7f, 0.72f),
                    Quaternion.Euler(0f, 180f, 0f),
                    assets);
            }
        }

        private static void CreateSign(
            Transform parent,
            string name,
            string textValue,
            Vector3 position,
            Vector2 size,
            Quaternion rotation,
            Stage22Assets assets)
        {
            GameObject root = CreateEmpty(
                name,
                parent,
                position,
                rotation);
            GameObject panel = CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Panel",
                root.transform,
                position,
                new Vector3(size.x, size.y, 0.1f),
                assets.SignPanel);
            panel.transform.localPosition = Vector3.zero;
            panel.transform.localRotation = Quaternion.identity;
            panel.transform.localScale =
                new Vector3(size.x, size.y, 0.1f);

            var textObject = new GameObject("Text");
            textObject.transform.SetParent(root.transform, false);
            textObject.transform.localPosition =
                new Vector3(0f, 0f, 0.061f);
            textObject.transform.localRotation =
                Quaternion.Euler(0f, 180f, 0f);
            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.font = assets.Font;
            text.text = textValue;
            text.enableAutoSizing = true;
            text.fontSizeMin = 18f;
            text.fontSizeMax = 42f;
            text.fontSize = 42f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.93f, 0.96f, 0.97f, 1f);
            text.rectTransform.sizeDelta =
                new Vector2(size.x * 3.6f, size.y * 3.2f);
            text.transform.localScale = Vector3.one * 0.28f;
        }

        private static void ConfigureRenderSettings(
            Stage22Assets assets)
        {
            RenderSettings.skybox = assets.Sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor =
                new Color(0.31f, 0.35f, 0.38f, 1f);
            RenderSettings.fogStartDistance = 58f;
            RenderSettings.fogEndDistance = 138f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor =
                new Color(0.34f, 0.4f, 0.46f, 1f);
            RenderSettings.ambientEquatorColor =
                new Color(0.21f, 0.24f, 0.27f, 1f);
            RenderSettings.ambientGroundColor =
                new Color(0.095f, 0.085f, 0.075f, 1f);
            RenderSettings.ambientIntensity = 0.84f;
        }

        private static void WirePlayer(
            Scene scene,
            Transform gallery)
        {
            FirstPersonPlayerController[] players =
                FindComponentsInScene<FirstPersonPlayerController>(scene);
            Require(
                players.Length == 1,
                "Polygon17 must retain exactly one Stage 15 player.");
            FirstPersonPlayerController player = players[0];
            player.transform.SetPositionAndRotation(
                new Vector3(0f, 0.05f, -5f),
                Quaternion.identity);
            PlayerInputRouter router =
                player.GetComponent<PlayerInputRouter>();
            Polygon17TargetGalleryController controller =
                gallery.GetComponent<
                    Polygon17TargetGalleryController>();
            Require(
                router != null && controller != null,
                "Player router or target gallery controller is missing.");
            var serialized = new SerializedObject(router);
            SetObject(serialized, "targetGallery", controller);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(router);
        }

        private static void ConfigureLongRangeTarget(Scene scene)
        {
            Transform longRange =
                FindUniqueTransform(
                    scene,
                    "Long Range Steel Target");
            Require(
                longRange != null,
                "Stage 19 long-range target is missing.");
            DeformableMesh[] deformables =
                longRange.GetComponentsInChildren<DeformableMesh>(true);
            Require(
                deformables.Length == 1,
                "Long-range target must contain one deformable shell.");
            var serialized = new SerializedObject(deformables[0]);
            SetLong(serialized, "stableTargetId", LongRangeTargetId);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SetDynamicTargetLighting(new[] { longRange });
        }

        private static Transform[] FindGalleryTargets(Scene scene)
        {
            GameObject range = FindSceneRoot(scene, Stage18RootName);
            Require(
                range != null,
                "Stage 18 five-target range is missing.");
            var targets = new List<Transform>(5);
            for (int index = 0;
                 index < range.transform.childCount;
                 index++)
            {
                Transform child = range.transform.GetChild(index);
                if (child.GetComponentsInChildren<DeformableMesh>(true)
                        .Length > 0)
                {
                    targets.Add(child);
                }
            }
            targets.Sort(
                (left, right) => string.CompareOrdinal(
                    left.name,
                    right.name));
            Require(
                targets.Count == 5,
                "Stage 18 must retain exactly five target roots.");
            return targets.ToArray();
        }

        private static void SetDynamicTargetLighting(
            Transform[] targetRoots)
        {
            for (int targetIndex = 0;
                 targetIndex < targetRoots.Length;
                 targetIndex++)
            {
                Transform[] transforms =
                    targetRoots[targetIndex]
                        .GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    transforms[index].gameObject.isStatic = false;
                    GameObjectUtility.SetStaticEditorFlags(
                        transforms[index].gameObject,
                        (StaticEditorFlags)0);
                }

                Renderer[] renderers =
                    targetRoots[targetIndex]
                        .GetComponentsInChildren<Renderer>(true);
                for (int index = 0; index < renderers.Length; index++)
                {
                    renderers[index].lightProbeUsage =
                        LightProbeUsage.BlendProbes;
                    renderers[index].reflectionProbeUsage =
                        ReflectionProbeUsage.BlendProbes;
                }
            }
        }

        private static void SetEnvironmentStatic(
            Dictionary<string, Transform> zones)
        {
            string[] staticZones =
            {
                "Environment",
                "Protected Firing Position",
                "Material Test Bay",
                "Replay Control Console",
                "Quarry Edge & Industrial Backdrop",
                "Closed Boundaries",
                "Signage"
            };
            for (int index = 0; index < staticZones.Length; index++)
            {
                SetStaticRecursive(
                    zones[staticZones[index]].gameObject,
                    true);
            }
        }

        private static void SetStaticRecursive(
            GameObject root,
            bool makeStatic)
        {
            StaticEditorFlags flags = makeStatic
                ? StaticEditorFlags.BatchingStatic |
                  StaticEditorFlags.OccluderStatic |
                  StaticEditorFlags.OccludeeStatic |
                  StaticEditorFlags.ReflectionProbeStatic
                : (StaticEditorFlags)0;
            Transform[] transforms =
                root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                transforms[index].gameObject.isStatic = makeStatic;
                GameObjectUtility.SetStaticEditorFlags(
                    transforms[index].gameObject,
                    flags);
            }
        }

        private static GameObject PlaceWrapper(
            Transform parent,
            string wrapperName,
            string sceneName,
            Vector3 position,
            Quaternion rotation)
        {
            string path =
                PrefabRoot + "/P17_" + wrapperName + ".prefab";
            GameObject prefab = LoadRequired<GameObject>(path);
            GameObject instance =
                (GameObject)PrefabUtility.InstantiatePrefab(
                    prefab,
                    parent.gameObject.scene);
            Require(instance != null, "Wrapper could not be instantiated: " + path);
            instance.name = sceneName;
            instance.transform.SetParent(parent, true);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        private static GameObject CreateSceneRoot(
            Scene scene,
            string name)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(
                Vector3.zero,
                Quaternion.identity);
            root.transform.localScale = Vector3.one;
            return root;
        }

        private static GameObject CreateEmpty(
            string name,
            Transform parent,
            Vector3 worldPosition,
            Quaternion worldRotation)
        {
            var result = new GameObject(name);
            result.transform.SetParent(parent, true);
            result.transform.SetPositionAndRotation(
                worldPosition,
                worldRotation);
            result.transform.localScale = Vector3.one;
            return result;
        }

        private static GameObject CreateSolidPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 worldPosition,
            Vector3 scale,
            Material material,
            Quaternion? worldRotation = null)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, true);
            primitive.transform.SetPositionAndRotation(
                worldPosition,
                worldRotation ?? Quaternion.identity);
            primitive.transform.localScale = scale;
            Renderer renderer = primitive.GetComponent<Renderer>();
            Require(renderer != null, name + " has no Renderer.");
            renderer.sharedMaterial = material;
            return primitive;
        }

        private static GameObject CreateVisualPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 worldPosition,
            Vector3 scale,
            Material material,
            Quaternion? worldRotation = null)
        {
            GameObject primitive = CreateSolidPrimitive(
                type,
                name,
                parent,
                worldPosition,
                scale,
                material,
                worldRotation);
            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
            return primitive;
        }

        private static string ValidateScene(Scene scene)
        {
            GameObject production =
                FindSceneRoot(scene, ProductionRootName);
            Require(
                production != null && production.activeSelf,
                "Stage 22 production root is missing or inactive.");
            Require(
                production.transform.childCount ==
                RequiredZoneNames.Length,
                "Stage 22 production root has unexpected direct children.");

            for (int index = 0;
                 index < RequiredZoneNames.Length;
                 index++)
            {
                Transform zone =
                    production.transform.Find(RequiredZoneNames[index]);
                Require(
                    zone != null && zone.gameObject.activeSelf,
                    "Stage 22 zone is missing: " +
                    RequiredZoneNames[index]);
            }

            Transform gallery =
                production.transform.Find("Target Gallery");
            Polygon17TargetGalleryController controller =
                gallery.GetComponent<
                    Polygon17TargetGalleryController>();
            string galleryError = "controller missing";
            bool galleryValid =
                controller != null &&
                controller.TryValidateConfiguration(
                    out galleryError);
            Require(
                galleryValid,
                "Target gallery configuration failed: " + galleryError);
            PlayerInputRouter[] routers =
                FindComponentsInScene<PlayerInputRouter>(scene);
            Require(
                routers.Length == 1 &&
                routers[0].TargetGallery == controller,
                "PlayerInputRouter is not bound to the Stage 22 gallery.");

            GameObject legacy =
                FindSceneRoot(scene, Stage21RootName);
            Require(
                legacy != null && !legacy.activeSelf,
                "Legacy Stage 21 fixture must remain serialized and inactive.");
            Require(
                production.GetComponentsInChildren<MeshCollider>(true)
                    .Length == 0,
                "Stage 22 production layout may not use MeshCollider.");

            Transform[] walkthrough =
                new Transform[WalkthroughNames.Length];
            Transform route =
                production.transform.Find("Player Route");
            for (int index = 0; index < walkthrough.Length; index++)
            {
                walkthrough[index] =
                    route.Find(WalkthroughNames[index]);
                Require(
                    walkthrough[index] != null &&
                    walkthrough[index].GetComponents<Component>().Length ==
                    1,
                    "Walkthrough anchor contract failed: " +
                    WalkthroughNames[index]);
            }

            Transform service =
                production.transform.Find("Collision Service Bay");
            Require(
                service.GetComponentsInChildren<CollisionImpactEmitter>(
                    true).Length == 1 &&
                service.GetComponentsInChildren<
                    DeformationCollisionReceiver>(true).Length >= 1 &&
                service.GetComponentsInChildren<Rigidbody>(true).Length ==
                1,
                "Collision Service Bay runtime fixture is incomplete.");

            Transform blast =
                production.transform.Find(
                    "Grenade Arc & Blast Cell");
            Require(
                blast.GetComponentsInChildren<
                    DeformationCollisionReceiver>(true).Length >= 1 &&
                blast.GetComponentsInChildren<DeformableMesh>(true)
                    .Length >= 1,
                "Production blast cell has no functional deformable target.");

            ValidateStoredTargetSightlines(controller);
            Polygon17ValidationReport report =
                Polygon17Validator.ValidateLoadedSceneForTests(scene);
            Require(report.IsValid, report.ToString());
            return BuildSemanticSignature(production, report);
        }

        private static void ValidateStoredTargetSightlines(
            Polygon17TargetGalleryController gallery)
        {
            Vector3 destination =
                gallery.DeployedTargetAnchor.position +
                Vector3.up * 1.55f;
            Vector3[] origins =
            {
                new Vector3(0f, 1.575f, 0f),
                new Vector3(0f, 1.575f, 16f)
            };
            string[] labels = { "pistol", "shotgun" };
            for (int originIndex = 0;
                 originIndex < origins.Length;
                 originIndex++)
            {
                Vector3 delta = destination - origins[originIndex];
                float distance = delta.magnitude;
                var ray = new Ray(
                    origins[originIndex],
                    delta / distance);
                for (int slotIndex = 1;
                     slotIndex < gallery.LogicalTargetCount;
                     slotIndex++)
                {
                    Transform stored =
                        gallery.GetTargetRoot(slotIndex);
                    Collider[] colliders =
                        stored.GetComponentsInChildren<Collider>(true);
                    for (int colliderIndex = 0;
                         colliderIndex < colliders.Length;
                         colliderIndex++)
                    {
                        Collider collider = colliders[colliderIndex];
                        if (collider.enabled &&
                            collider.gameObject.activeInHierarchy &&
                            collider.Raycast(
                                ray,
                                out RaycastHit hit,
                                distance - 0.5f))
                        {
                            throw new InvalidOperationException(
                                "Stored gallery target blocks the physical " +
                                labels[originIndex] +
                                " projectile corridor: " +
                                collider.name +
                                " at " +
                                hit.distance.ToString(
                                    "F2",
                                    CultureInfo.InvariantCulture) +
                                " m.");
                        }
                    }
                }
            }
        }

        private static string BuildSemanticSignature(
            GameObject production,
            Polygon17ValidationReport report)
        {
            var builder = new StringBuilder(32768);
            builder.Append(report.SemanticSignature);
            AppendTransformTree(builder, production.transform);
            builder.Append("|ASSETS:");
            string[] paths =
            {
                ConcreteMaterialPath,
                AsphaltMaterialPath,
                RockMaterialPath,
                MetalMaterialPath,
                FactoryMaterialPath,
                CityMaterialPath,
                FontAssetPath,
                VolumeProfilePath,
                LightingSettingsPath,
                ReflectionCubemapPath,
                SkyMaterialPath
            };
            for (int index = 0; index < paths.Length; index++)
            {
                builder.Append(
                    AssetDatabase.AssetPathToGUID(paths[index]))
                    .Append(':');
            }
            return builder.ToString();
        }

        private static void AppendTransformTree(
            StringBuilder builder,
            Transform root)
        {
            builder.Append('|').Append(root.name)
                .Append('@')
                .Append(root.position.x.ToString("R", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(root.position.y.ToString("R", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(root.position.z.ToString("R", CultureInfo.InvariantCulture))
                .Append('/')
                .Append(root.eulerAngles.y.ToString("R", CultureInfo.InvariantCulture))
                .Append('/')
                .Append(root.gameObject.activeSelf ? '1' : '0')
                .Append('/')
                .Append(root.GetComponents<Component>().Length);
            for (int index = 0; index < root.childCount; index++)
            {
                AppendTransformTree(builder, root.GetChild(index));
            }
        }

        private static void CaptureVisualAudit()
        {
            GuardPaths();
            SceneSetup[] previousSetup =
                EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(
                    ScenePath,
                    OpenSceneMode.Single);
                ValidateScene(scene);
                string outputFolder = ResolveVisualOutputFolder();
                var cameraObject =
                    new GameObject("__Stage22 Visual Audit Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                try
                {
                    Camera camera =
                        cameraObject.AddComponent<Camera>();
                    camera.enabled = false;
                    camera.clearFlags = CameraClearFlags.Skybox;
                    camera.fieldOfView = 56f;
                    camera.nearClipPlane = 0.05f;
                    camera.farClipPlane = 220f;
                    camera.allowHDR = true;
                    int playerWeapon =
                        LayerMask.NameToLayer("PlayerWeapon");
                    int replayGhost =
                        LayerMask.NameToLayer("ReplayGhost");
                    camera.cullingMask = ~(
                        (playerWeapon >= 0 ? 1 << playerWeapon : 0) |
                        (replayGhost >= 0 ? 1 << replayGhost : 0));
                    UniversalAdditionalCameraData data =
                        camera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing = true;

                    CaptureView(
                        camera,
                        new Vector3(35f, 27f, -19f),
                        new Vector3(0f, 1.8f, 23f),
                        outputFolder + "/polygon17_overview.png",
                        "Stage22_Overview_RT");
                    CaptureView(
                        camera,
                        new Vector3(0f, 1.7f, -11f),
                        new Vector3(0f, 1.5f, 24f),
                        outputFolder + "/polygon17_fireline.png",
                        "Stage22_Fireline_RT");
                    CaptureView(
                        camera,
                        new Vector3(7f, 3.6f, 20f),
                        new Vector3(0f, 1.35f, 28f),
                        outputFolder + "/polygon17_material_bay.png",
                        "Stage22_MaterialBay_RT");
                    CaptureView(
                        camera,
                        new Vector3(18f, 2.2f, 20f),
                        new Vector3(18f, 1.4f, 31f),
                        outputFolder + "/polygon17_blast_cell.png",
                        "Stage22_BlastCell_RT");
                    CaptureView(
                        camera,
                        new Vector3(-29f, 7f, 20f),
                        new Vector3(-18f, 1.4f, 32f),
                        outputFolder + "/polygon17_collision_service.png",
                        "Stage22_Collision_RT");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                }

                Debug.Log(
                    "[ImpactLab] Stage 22 visual audit rendered to " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(
                        outputFolder));
            }
            finally
            {
                RestoreSceneSetup(previousSetup);
            }
        }

        private static string ResolveVisualOutputFolder()
        {
            string candidate = DefaultVisualOutputFolder;
            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0;
                 index < arguments.Length - 1;
                 index++)
            {
                if (string.Equals(
                        arguments[index],
                        VisualOutputArgument,
                        StringComparison.Ordinal))
                {
                    candidate = arguments[index + 1];
                    break;
                }
            }
            Require(
                !string.IsNullOrWhiteSpace(candidate) &&
                !Path.IsPathRooted(candidate),
                "Stage 22 visual output must be project-relative.");
            string absolute =
                ImpactLabPathGuard.ResolveProjectRelativePath(candidate);
            string requiredRoot =
                ImpactLabPathGuard.ResolveProjectRelativePath(
                    DefaultVisualOutputFolder);
            Require(
                string.Equals(
                    absolute,
                    requiredRoot,
                    StringComparison.OrdinalIgnoreCase) ||
                absolute.StartsWith(
                    requiredRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase),
                "Stage 22 visual output must stay under work/stage22/visual.");
            return candidate.Replace('\\', '/').TrimEnd('/');
        }

        private static void CaptureView(
            Camera camera,
            Vector3 position,
            Vector3 lookAt,
            string outputPath,
            string renderTextureName)
        {
            camera.transform.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(lookAt - position, Vector3.up));
            ImpactLabPathGuard.EnsureParentDirectory(outputPath);
            string absolute =
                ImpactLabPathGuard.ResolveProjectRelativePath(outputPath);
            var renderTexture = new RenderTexture(
                1280,
                720,
                24,
                RenderTextureFormat.ARGB32)
            {
                name = renderTextureName,
                antiAliasing = 1
            };
            var texture = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            try
            {
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(
                    new Rect(0f, 0f, 1280f, 720f),
                    0,
                    0);
                texture.Apply(false, false);
                File.WriteAllBytes(absolute, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                renderTexture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }
        }

        private static T LoadRequired<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset != null, "Required asset is missing: " + path);
            return asset;
        }

        private static GameObject FindSceneRoot(
            Scene scene,
            string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                if (roots[index].name == name)
                {
                    return roots[index];
                }
            }
            return null;
        }

        private static Transform FindUniqueTransform(
            Scene scene,
            string name)
        {
            Transform match = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0;
                 rootIndex < roots.Length;
                 rootIndex++)
            {
                Transform[] transforms =
                    roots[rootIndex]
                        .GetComponentsInChildren<Transform>(true);
                for (int index = 0;
                     index < transforms.Length;
                     index++)
                {
                    if (transforms[index].name != name)
                    {
                        continue;
                    }
                    Require(
                        match == null,
                        "Duplicate scene transform: " + name);
                    match = transforms[index];
                }
            }
            return match;
        }

        private static T[] FindComponentsInScene<T>(Scene scene)
            where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                result.AddRange(
                    roots[index].GetComponentsInChildren<T>(true));
            }
            return result.ToArray();
        }

        private static void DestroyRootIfPresent(
            Scene scene,
            string name)
        {
            GameObject root = FindSceneRoot(scene, name);
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RestoreSceneSetup(
            SceneSetup[] previousSetup)
        {
            if (previousSetup != null && previousSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(
                    previousSetup);
            }
        }

        private static void SetObject(
            SerializedObject serialized,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedProperty property =
                RequireProperty(serialized, propertyName);
            property.objectReferenceValue = value;
        }

        private static void SetObjectArray(
            SerializedObject serialized,
            string propertyName,
            Transform[] values)
        {
            SerializedProperty property =
                RequireProperty(serialized, propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index)
                    .objectReferenceValue = values[index];
            }
        }

        private static void SetUIntArray(
            SerializedObject serialized,
            string propertyName,
            uint[] values)
        {
            SerializedProperty property =
                RequireProperty(serialized, propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).longValue =
                    values[index];
            }
        }

        private static void SetLong(
            SerializedObject serialized,
            string propertyName,
            long value)
        {
            RequireProperty(serialized, propertyName).longValue = value;
        }

        private static void SetInteger(
            SerializedObject serialized,
            string propertyName,
            int value)
        {
            RequireProperty(serialized, propertyName).intValue = value;
        }

        private static void SetFloat(
            SerializedObject serialized,
            string propertyName,
            float value)
        {
            RequireProperty(serialized, propertyName).floatValue = value;
        }

        private static void SetBoolean(
            SerializedObject serialized,
            string propertyName,
            bool value)
        {
            RequireProperty(serialized, propertyName).boolValue = value;
        }

        private static void SetVector2(
            SerializedObject serialized,
            string propertyName,
            Vector2 value)
        {
            RequireProperty(serialized, propertyName).vector2Value =
                value;
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property =
                serialized.FindProperty(propertyName);
            Require(
                property != null,
                serialized.targetObject.GetType().Name +
                " has no serialized property '" + propertyName + "'.");
            return property;
        }

        private static Color HtmlColor(string html)
        {
            Require(
                ColorUtility.TryParseHtmlString("#" + html, out Color color),
                "Invalid Stage 22 HTML color: " + html);
            return color;
        }

        private static void Require(
            bool condition,
            string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private readonly struct WrapperSpec
        {
            internal WrapperSpec(
                string name,
                string sourcePath,
                string materialPath,
                Vector3 visualScale)
            {
                Name = name;
                SourcePath = sourcePath;
                MaterialPath = materialPath;
                VisualScale = visualScale;
                PrefabPath =
                    PrefabRoot + "/P17_" + name + ".prefab";
            }

            internal string Name { get; }
            internal string SourcePath { get; }
            internal string MaterialPath { get; }
            internal Vector3 VisualScale { get; }
            internal string PrefabPath { get; }
        }

        private sealed class Stage22Assets
        {
            internal Stage22Assets(
                Material concrete,
                Material asphalt,
                Material rock,
                Material metal,
                Material wood,
                Material factory,
                Material city,
                Material yellow,
                Material industrialBlack,
                Material cyan,
                Material warningOrange,
                Material signPanel,
                Material sky,
                TMP_FontAsset font,
                VolumeProfile volumeProfile,
                Cubemap reflection)
            {
                Concrete = concrete;
                Asphalt = asphalt;
                Rock = rock;
                Metal = metal;
                Wood = wood;
                Factory = factory;
                City = city;
                Yellow = yellow;
                IndustrialBlack = industrialBlack;
                Cyan = cyan;
                WarningOrange = warningOrange;
                SignPanel = signPanel;
                Sky = sky;
                Font = font;
                VolumeProfile = volumeProfile;
                Reflection = reflection;
            }

            internal Material Concrete { get; }
            internal Material Asphalt { get; }
            internal Material Rock { get; }
            internal Material Metal { get; }
            internal Material Wood { get; }
            internal Material Factory { get; }
            internal Material City { get; }
            internal Material Yellow { get; }
            internal Material IndustrialBlack { get; }
            internal Material Cyan { get; }
            internal Material WarningOrange { get; }
            internal Material SignPanel { get; }
            internal Material Sky { get; }
            internal TMP_FontAsset Font { get; }
            internal VolumeProfile VolumeProfile { get; }
            internal Cubemap Reflection { get; }
        }
    }
}
