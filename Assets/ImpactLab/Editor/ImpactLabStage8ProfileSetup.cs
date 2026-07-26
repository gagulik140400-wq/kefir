using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Idempotently authors the five Stage 8 surface profiles through Unity serialization.
    /// It does not attach runtime components to targets or implement vertex deformation.
    /// </summary>
    public static class ImpactLabStage8ProfileSetup
    {
        public const string ProfileRoot = "Assets/ImpactLab/Data/DeformationProfiles";
        public const string EffectRoot = "Assets/ImpactLab/Data/ImpactEffects";
        private const string ReportPath = "work/stage8/reports/profile_manifest.json";

        private static readonly ProfileDefinition[] Definitions =
        {
            new ProfileDefinition(
                "DP_Wood_Anisotropic",
                "FXP_Wood",
                801,
                new Color32(230, 159, 0, 255),
                160f,
                0.90f,
                0.20f,
                0.045f,
                DeformationFalloffMode.SmoothStep,
                0.12f,
                0.08f,
                22f,
                Vector3.up,
                0.60f,
                0.75f,
                DeformationRecoveryMode.None,
                0f,
                0f,
                TangentQualityMode.Debounced),
            new ProfileDefinition(
                "DP_Basalt_RigidNoisy",
                "FXP_Basalt",
                802,
                new Color32(123, 97, 168, 255),
                900f,
                0.85f,
                0.18f,
                0.040f,
                DeformationFalloffMode.Sharp,
                0.18f,
                0.28f,
                38f,
                Vector3.right,
                0f,
                0.90f,
                DeformationRecoveryMode.None,
                0f,
                0f,
                TangentQualityMode.FullReference),
            new ProfileDefinition(
                "DP_Steel_WidePlastic",
                "FXP_Steel",
                803,
                new Color32(0, 166, 214, 255),
                420f,
                1.70f,
                0.55f,
                0.120f,
                DeformationFalloffMode.Gaussian,
                0.28f,
                0.03f,
                8f,
                Vector3.up,
                0.10f,
                0.65f,
                DeformationRecoveryMode.PartialLinear,
                0.02f,
                0.12f,
                TangentQualityMode.Debounced),
            new ProfileDefinition(
                "DP_Concrete_Granular",
                "FXP_Concrete",
                804,
                new Color32(217, 194, 122, 255),
                650f,
                1.15f,
                0.38f,
                0.085f,
                DeformationFalloffMode.SmoothStep,
                0.22f,
                0.16f,
                28f,
                Vector3.right,
                0f,
                0.88f,
                DeformationRecoveryMode.None,
                0f,
                0f,
                TangentQualityMode.Debounced),
            new ProfileDefinition(
                "DP_Soft_Sandbag",
                "FXP_Soft_Sandbag",
                805,
                new Color32(204, 121, 167, 255),
                45f,
                1.55f,
                0.82f,
                0.180f,
                DeformationFalloffMode.Gaussian,
                0.05f,
                0.14f,
                14f,
                Vector3.right,
                0.25f,
                0.60f,
                DeformationRecoveryMode.PartialLinear,
                0.012f,
                0.35f,
                TangentQualityMode.Debounced)
        };

        [MenuItem("Tools/Impact Lab/Stage 8/Create or Update Surface Profiles")]
        public static void CreateOrUpdateSurfaceProfilesMenu()
        {
            CreateOrUpdateSurfaceProfilesBatch();
        }

        public static void CreateOrUpdateSurfaceProfilesBatch()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            EnsureAssetFolder(ProfileRoot);
            EnsureAssetFolder(EffectRoot);
            ImpactLabPathGuard.EnsureParentDirectory(ReportPath);

            BuildPass();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string firstSignature = CaptureSignature();

            BuildPass();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string secondSignature = CaptureSignature();

            if (!string.Equals(firstSignature, secondSignature, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Stage 8 profile authoring is not idempotent; GUID or serialized data changed on pass two.");
            }

            ValidateExactAssetSets();
            WriteReport(secondSignature);
            Debug.Log("[ImpactLab][Stage8] PROFILE_SETUP=PASS signature=" + secondSignature);
        }

        private static void BuildPass()
        {
            for (int index = 0; index < Definitions.Length; index++)
            {
                ProfileDefinition definition = Definitions[index];
                MaterialImpactEffectProfile effect = UpsertEffect(definition);
                UpsertProfile(definition, effect);
            }
        }

        private static MaterialImpactEffectProfile UpsertEffect(ProfileDefinition definition)
        {
            string path = EffectRoot + "/" + definition.effectAssetName + ".asset";
            MaterialImpactEffectProfile asset =
                AssetDatabase.LoadAssetAtPath<MaterialImpactEffectProfile>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
                asset.name = definition.effectAssetName;
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.name = definition.effectAssetName;
            // Stage 8 remains authoritative for the stable ID and diagnostic colour only.
            // Later presentation stages own the typed VFX/decal/audio references, so an
            // idempotency pass must preserve them instead of applying ConfigureForEditor's
            // intentionally null defaults.
            asset.ConfigureForEditor(
                definition.effectId,
                definition.debugColor,
                asset.ImpactVfxPrefab,
                asset.DecalMaterial,
                asset.ImpactAudioClip);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static DeformationProfile UpsertProfile(
            ProfileDefinition definition,
            MaterialImpactEffectProfile effect)
        {
            string path = ProfileRoot + "/" + definition.profileAssetName + ".asset";
            DeformationProfile asset = AssetDatabase.LoadAssetAtPath<DeformationProfile>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<DeformationProfile>();
                asset.name = definition.profileAssetName;
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.name = definition.profileAssetName;
            asset.ConfigureForEditor(
                definition.hardnessJoules,
                definition.radiusMultiplier,
                definition.depthMultiplier,
                definition.maximumCumulativeDisplacementMeters,
                definition.falloffMode,
                definition.rimStrength,
                definition.noiseAmplitudeFraction,
                definition.noiseFrequencyCyclesPerMeter,
                definition.anisotropyAxisLocal,
                definition.anisotropyAmount,
                definition.normalDirectionBlend,
                definition.recoveryMode,
                definition.recoverySpeedMetersPerSecond,
                definition.recoveryFraction,
                definition.tangentQualityMode,
                ColliderUpdatePolicy.StaticProxy,
                effect);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void ValidateExactAssetSets()
        {
            string[] profileGuids = AssetDatabase.FindAssets("t:DeformationProfile", new[] { ProfileRoot });
            string[] effectGuids =
                AssetDatabase.FindAssets("t:MaterialImpactEffectProfile", new[] { EffectRoot });
            if (profileGuids.Length != Definitions.Length || effectGuids.Length != Definitions.Length)
            {
                throw new InvalidOperationException(
                    "Stage 8 must contain exactly five DeformationProfile and five effect-profile assets.");
            }

            for (int index = 0; index < Definitions.Length; index++)
            {
                ProfileDefinition definition = Definitions[index];
                string profilePath = ProfileRoot + "/" + definition.profileAssetName + ".asset";
                string effectPath = EffectRoot + "/" + definition.effectAssetName + ".asset";
                DeformationProfile profile = AssetDatabase.LoadAssetAtPath<DeformationProfile>(profilePath);
                MaterialImpactEffectProfile effect =
                    AssetDatabase.LoadAssetAtPath<MaterialImpactEffectProfile>(effectPath);
                if (profile == null || effect == null)
                {
                    throw new InvalidOperationException("Missing Stage 8 profile asset: " + profilePath);
                }

                if (profile.Validate() != DeformationProfileValidationError.None ||
                    effect.Validate() != MaterialImpactEffectValidationError.None ||
                    profile.EffectProfile != effect)
                {
                    throw new InvalidOperationException("Invalid Stage 8 profile asset: " + profilePath);
                }
            }
        }

        private static string CaptureSignature()
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                var builder = new StringBuilder();
                for (int index = 0; index < Definitions.Length; index++)
                {
                    ProfileDefinition definition = Definitions[index];
                    AppendAssetSignature(
                        builder,
                        ProfileRoot + "/" + definition.profileAssetName + ".asset");
                    AppendAssetSignature(
                        builder,
                        EffectRoot + "/" + definition.effectAssetName + ".asset");
                }

                byte[] digest = sha256.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                var hex = new StringBuilder(digest.Length * 2);
                for (int index = 0; index < digest.Length; index++)
                {
                    hex.Append(digest[index].ToString("x2"));
                }

                return hex.ToString();
            }
        }

        private static void AppendAssetSignature(StringBuilder builder, string path)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
            {
                throw new InvalidOperationException("Cannot sign missing asset: " + path);
            }

            builder.Append(path)
                .Append('|')
                .Append(AssetDatabase.AssetPathToGUID(path))
                .Append('|')
                .Append(EditorJsonUtility.ToJson(asset, false))
                .Append('\n');
        }

        private static void WriteReport(string signature)
        {
            var report = new ProfileManifest
            {
                unityVersion = Application.unityVersion,
                profileCount = Definitions.Length,
                effectProfileCount = Definitions.Length,
                signatureSha256 = signature,
                profilePaths = new string[Definitions.Length],
                effectPaths = new string[Definitions.Length]
            };

            for (int index = 0; index < Definitions.Length; index++)
            {
                report.profilePaths[index] =
                    ProfileRoot + "/" + Definitions[index].profileAssetName + ".asset";
                report.effectPaths[index] =
                    EffectRoot + "/" + Definitions[index].effectAssetName + ".asset";
            }

            string absolutePath = ImpactLabPathGuard.ResolveProjectRelativePath(ReportPath);
            File.WriteAllText(
                absolutePath,
                JsonUtility.ToJson(report, true) + Environment.NewLine,
                new UTF8Encoding(false));
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                throw new ArgumentException("Expected an Assets-relative folder.", nameof(assetPath));
            }

            string absolutePath = ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            ImpactLabPathGuard.RequireAbsolutePathInsideProject(absolutePath);
            string[] segments = assetPath.Split('/');
            string current = segments[0];
            for (int index = 1; index < segments.Length; index++)
            {
                string next = current + "/" + segments[index];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[index]);
                }

                current = next;
            }
        }

        [Serializable]
        private sealed class ProfileManifest
        {
            public string unityVersion;
            public int profileCount;
            public int effectProfileCount;
            public string signatureSha256;
            public string[] profilePaths;
            public string[] effectPaths;
        }

        private sealed class ProfileDefinition
        {
            public ProfileDefinition(
                string profileAssetName,
                string effectAssetName,
                int effectId,
                Color debugColor,
                float hardnessJoules,
                float radiusMultiplier,
                float depthMultiplier,
                float maximumCumulativeDisplacementMeters,
                DeformationFalloffMode falloffMode,
                float rimStrength,
                float noiseAmplitudeFraction,
                float noiseFrequencyCyclesPerMeter,
                Vector3 anisotropyAxisLocal,
                float anisotropyAmount,
                float normalDirectionBlend,
                DeformationRecoveryMode recoveryMode,
                float recoverySpeedMetersPerSecond,
                float recoveryFraction,
                TangentQualityMode tangentQualityMode)
            {
                this.profileAssetName = profileAssetName;
                this.effectAssetName = effectAssetName;
                this.effectId = effectId;
                this.debugColor = debugColor;
                this.hardnessJoules = hardnessJoules;
                this.radiusMultiplier = radiusMultiplier;
                this.depthMultiplier = depthMultiplier;
                this.maximumCumulativeDisplacementMeters = maximumCumulativeDisplacementMeters;
                this.falloffMode = falloffMode;
                this.rimStrength = rimStrength;
                this.noiseAmplitudeFraction = noiseAmplitudeFraction;
                this.noiseFrequencyCyclesPerMeter = noiseFrequencyCyclesPerMeter;
                this.anisotropyAxisLocal = anisotropyAxisLocal;
                this.anisotropyAmount = anisotropyAmount;
                this.normalDirectionBlend = normalDirectionBlend;
                this.recoveryMode = recoveryMode;
                this.recoverySpeedMetersPerSecond = recoverySpeedMetersPerSecond;
                this.recoveryFraction = recoveryFraction;
                this.tangentQualityMode = tangentQualityMode;
            }

            public readonly string profileAssetName;
            public readonly string effectAssetName;
            public readonly int effectId;
            public readonly Color debugColor;
            public readonly float hardnessJoules;
            public readonly float radiusMultiplier;
            public readonly float depthMultiplier;
            public readonly float maximumCumulativeDisplacementMeters;
            public readonly DeformationFalloffMode falloffMode;
            public readonly float rimStrength;
            public readonly float noiseAmplitudeFraction;
            public readonly float noiseFrequencyCyclesPerMeter;
            public readonly Vector3 anisotropyAxisLocal;
            public readonly float anisotropyAmount;
            public readonly float normalDirectionBlend;
            public readonly DeformationRecoveryMode recoveryMode;
            public readonly float recoverySpeedMetersPerSecond;
            public readonly float recoveryFraction;
            public readonly TangentQualityMode tangentQualityMode;
        }
    }
}
