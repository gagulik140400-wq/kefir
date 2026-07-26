using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Preservation-safe Stage 10 binding pass. It may update only DeformableMesh components on
    /// the five production prefabs; generated Mesh/BakeData assets are fingerprinted and must stay
    /// byte-identical. Unlike the Stage 7 builder, this tool never rebuilds geometry or evidence.
    /// </summary>
    public static class ImpactLabStage10DeformationSetup
    {
        private const string GeneratedMeshRoot =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes";
        private const string ReportPath =
            "work/stage10/reports/deformation_binding_audit.json";

        private static readonly string[] Stage7EvidencePaths =
        {
            "work/stage7/reports/mesh_readiness.json",
            "work/stage7/reports/stage7_targets_front.png",
            "work/stage7/reports/stage7_targets_oblique.png",
            "work/stage7/reports/stage7_targets_seam_stress.png"
        };

        private static readonly TargetDefinition[] Targets =
        {
            new TargetDefinition(
                "T01_WoodenGate",
                "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab",
                "Assets/ImpactLab/Data/DeformationProfiles/DP_Wood_Anisotropic.asset",
                1001u,
                1),
            new TargetDefinition(
                "T02_BasaltBoulder",
                "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab",
                "Assets/ImpactLab/Data/DeformationProfiles/DP_Basalt_RigidNoisy.asset",
                2001u,
                1),
            new TargetDefinition(
                "T03_CorrugatedSteelDoor",
                "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab",
                "Assets/ImpactLab/Data/DeformationProfiles/DP_Steel_WidePlastic.asset",
                3001u,
                1),
            new TargetDefinition(
                "T04_ConcreteJerseyBarrier",
                "Assets/ImpactLab/Prefabs/Targets/TGT_ConcreteJerseyBarrier_Candidate.prefab",
                "Assets/ImpactLab/Data/DeformationProfiles/DP_Concrete_Granular.asset",
                4001u,
                1),
            new TargetDefinition(
                "T05_SoftTarget",
                "Assets/ImpactLab/Prefabs/Targets/TGT_SoftTarget_Candidate.prefab",
                "Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset",
                5001u,
                12)
        };

        [MenuItem("Tools/Impact Lab/Stage 10/Bind And Audit Deformable Targets")]
        public static void BindAndAuditFromMenu()
        {
            RunBindingAudit();
        }

        public static void BindAndAuditFromCommandLine()
        {
            try
            {
                RunBindingAudit();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void RunBindingAudit()
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            SourceHashEntry[] hashesBefore = CaptureProtectedSourceHashes();
            Dictionary<Mesh, DeformationMeshBakeData> bakeDataByMesh = BuildBakeDataLookup();

            BindingPass firstPass = RunBindingPass(bakeDataByMesh);
            BindingPass secondPass = RunBindingPass(bakeDataByMesh);

            if (!string.Equals(
                    firstPass.Signature,
                    secondPass.Signature,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Stage 10 target binding is not idempotent: serialized signatures differ between passes.");
            }

            if (secondPass.ModifiedPrefabCount != 0)
            {
                throw new InvalidOperationException(
                    "Stage 10 target binding changed a prefab on its verification pass.");
            }

            SourceHashEntry[] hashesAfter = CaptureProtectedSourceHashes();
            AssertHashesUnchanged(hashesBefore, hashesAfter);
            WriteReport(firstPass, secondPass, hashesBefore);

            Debug.Log(
                "IMPACT LAB Stage 10 bindings verified twice: five prefabs, sixteen tracks, " +
                "protected Mesh/BakeData/profile/meta/evidence bytes unchanged. REPORT=" +
                ImpactLabPathGuard.ResolveProjectRelativePath(ReportPath));
        }

        private static BindingPass RunBindingPass(
            Dictionary<Mesh, DeformationMeshBakeData> bakeDataByMesh)
        {
            var signature = new StringBuilder(4096);
            var targetAudits = new TargetBindingAudit[Targets.Length];
            int modifiedPrefabCount = 0;
            int totalBindings = 0;

            for (int targetIndex = 0; targetIndex < Targets.Length; targetIndex++)
            {
                TargetDefinition definition = Targets[targetIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(definition.PrefabPath);
                if (root == null)
                {
                    throw new InvalidOperationException(
                        "Cannot load production target prefab: " + definition.PrefabPath);
                }

                try
                {
                    DeformationProfile profile = AssetDatabase.LoadAssetAtPath<DeformationProfile>(
                        definition.ProfilePath);
                    if (profile == null)
                    {
                        throw new InvalidOperationException(
                            "Missing deformation profile: " + definition.ProfilePath);
                    }

                    List<MeshFilter> shellFilters = CollectShellFilters(root.transform);
                    if (shellFilters.Count != definition.ExpectedShellCount)
                    {
                        throw new InvalidOperationException(
                            definition.InternalId + " expected " + definition.ExpectedShellCount +
                            " deformable MeshFilters, found " + shellFilters.Count + ".");
                    }

                    bool modified = false;
                    var bindingSignatures = new string[shellFilters.Count];
                    for (int shellIndex = 0; shellIndex < shellFilters.Count; shellIndex++)
                    {
                        MeshFilter filter = shellFilters[shellIndex];
                        Mesh sourceMesh = filter.sharedMesh;
                        if (sourceMesh == null)
                        {
                            throw new InvalidOperationException(
                                "Deformable shell has no source Mesh: " +
                                GetHierarchyPath(root.transform, filter.transform));
                        }

                        string sourcePath = AssetDatabase.GetAssetPath(sourceMesh);
                        if (!sourcePath.StartsWith(
                                GeneratedMeshRoot + "/",
                                StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException(
                                "Production shell is not a first-party generated Mesh: " + sourcePath);
                        }

                        if (!bakeDataByMesh.TryGetValue(sourceMesh, out DeformationMeshBakeData bakeData))
                        {
                            throw new InvalidOperationException(
                                "No unique BakeData references source Mesh: " + sourcePath);
                        }

                        if (filter.GetComponent<MeshRenderer>() == null)
                        {
                            throw new InvalidOperationException(
                                "Deformable MeshFilter has no MeshRenderer: " + sourcePath);
                        }

                        if (!ApproximatelyUnitScale(filter.transform.localScale))
                        {
                            throw new InvalidOperationException(
                                "Deformable shell scale must be baked to (1,1,1): " +
                                GetHierarchyPath(root.transform, filter.transform));
                        }

                        uint stableId = definition.FirstStableId + (uint)shellIndex;
                        DeformableMesh component = filter.GetComponent<DeformableMesh>();
                        if (component == null)
                        {
                            component = filter.gameObject.AddComponent<DeformableMesh>();
                            modified = true;
                        }

                        if (component.DeformationProfile != profile ||
                            component.BakeData != bakeData ||
                            component.StableTargetId != stableId)
                        {
                            var serializedComponent = new SerializedObject(component);
                            serializedComponent.FindProperty("deformationProfile").objectReferenceValue =
                                profile;
                            serializedComponent.FindProperty("bakeData").objectReferenceValue =
                                bakeData;
                            serializedComponent.FindProperty("stableTargetId").longValue = stableId;
                            serializedComponent.ApplyModifiedPropertiesWithoutUndo();
                            modified = true;
                        }

                        if (filter.gameObject.isStatic)
                        {
                            filter.gameObject.isStatic = false;
                            modified = true;
                        }

                        string bindingSignature = BuildBindingSignature(
                            root.transform,
                            component,
                            sourceMesh,
                            bakeData,
                            profile);
                        bindingSignatures[shellIndex] = bindingSignature;
                        signature.Append(definition.InternalId)
                            .Append('|')
                            .Append(bindingSignature)
                            .Append('\n');
                        totalBindings++;
                    }

                    DeformableMesh[] allComponents =
                        root.GetComponentsInChildren<DeformableMesh>(true);
                    if (allComponents.Length != shellFilters.Count)
                    {
                        throw new InvalidOperationException(
                            definition.InternalId +
                            " contains DeformableMesh outside its approved shell set.");
                    }

                    if (modified)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, definition.PrefabPath);
                        modifiedPrefabCount++;
                    }

                    targetAudits[targetIndex] = new TargetBindingAudit
                    {
                        internalId = definition.InternalId,
                        prefabPath = definition.PrefabPath,
                        profilePath = definition.ProfilePath,
                        shellCount = shellFilters.Count,
                        firstStableId = definition.FirstStableId,
                        lastStableId = definition.FirstStableId + (uint)shellFilters.Count - 1u,
                        bindingSignatures = bindingSignatures
                    };
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            if (totalBindings != 16)
            {
                throw new InvalidOperationException(
                    "Stage 10 requires exactly sixteen deformable shell bindings; found " +
                    totalBindings + ".");
            }

            return new BindingPass(
                signature.ToString(),
                modifiedPrefabCount,
                totalBindings,
                targetAudits);
        }

        private static Dictionary<Mesh, DeformationMeshBakeData> BuildBakeDataLookup()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:DeformationMeshBakeData",
                new[] { GeneratedMeshRoot });
            var result = new Dictionary<Mesh, DeformationMeshBakeData>(guids.Length);
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                DeformationMeshBakeData bakeData =
                    AssetDatabase.LoadAssetAtPath<DeformationMeshBakeData>(path);
                if (bakeData == null || bakeData.Mesh == null)
                {
                    continue;
                }

                if (result.ContainsKey(bakeData.Mesh))
                {
                    throw new InvalidOperationException(
                        "Multiple BakeData assets reference Mesh: " +
                        AssetDatabase.GetAssetPath(bakeData.Mesh));
                }

                result.Add(bakeData.Mesh, bakeData);
            }

            return result;
        }

        private static List<MeshFilter> CollectShellFilters(Transform root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            var result = new List<MeshFilter>(filters.Length);
            for (int index = 0; index < filters.Length; index++)
            {
                if (HasNamedAncestor(filters[index].transform, root, "DeformableShell"))
                {
                    result.Add(filters[index]);
                }
            }

            result.Sort((left, right) => string.CompareOrdinal(
                GetHierarchyPath(root, left.transform),
                GetHierarchyPath(root, right.transform)));
            return result;
        }

        private static bool HasNamedAncestor(
            Transform candidate,
            Transform root,
            string requiredName)
        {
            Transform current = candidate;
            while (current != null)
            {
                if (string.Equals(current.name, requiredName, StringComparison.Ordinal))
                {
                    return true;
                }

                if (current == root)
                {
                    break;
                }

                current = current.parent;
            }

            return false;
        }

        private static string BuildBindingSignature(
            Transform root,
            DeformableMesh component,
            Mesh sourceMesh,
            DeformationMeshBakeData bakeData,
            DeformationProfile profile)
        {
            return GetHierarchyPath(root, component.transform) +
                   "|mesh=" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sourceMesh)) +
                   "|bake=" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(bakeData)) +
                   "|profile=" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile)) +
                   "|id=" + component.StableTargetId;
        }

        private static string GetHierarchyPath(Transform root, Transform candidate)
        {
            if (candidate == root)
            {
                return root.name;
            }

            var parts = new List<string>(8);
            Transform current = candidate;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            if (current != root)
            {
                throw new InvalidOperationException("Transform is outside the loaded prefab root.");
            }

            var builder = new StringBuilder(root.name);
            for (int index = parts.Count - 1; index >= 0; index--)
            {
                builder.Append('/').Append(parts[index]);
            }

            return builder.ToString();
        }

        private static bool ApproximatelyUnitScale(Vector3 scale)
        {
            return Mathf.Abs(scale.x - 1f) <= 0.000001f &&
                   Mathf.Abs(scale.y - 1f) <= 0.000001f &&
                   Mathf.Abs(scale.z - 1f) <= 0.000001f;
        }

        private static SourceHashEntry[] CaptureProtectedSourceHashes()
        {
            string absoluteRoot = ImpactLabPathGuard.ResolveProjectRelativePath(GeneratedMeshRoot);
            string[] files = Directory.GetFiles(absoluteRoot, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            var selectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string projectRoot = ImpactLabPathGuard.ProjectRoot + Path.DirectorySeparatorChar;
            for (int index = 0; index < files.Length; index++)
            {
                string extension = Path.GetExtension(files[index]);
                bool include = string.Equals(extension, ".asset", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(extension, ".meta", StringComparison.OrdinalIgnoreCase);
                if (!include)
                {
                    continue;
                }

                selectedPaths.Add(
                    ImpactLabPathGuard.RequireAbsolutePathInsideProject(files[index]));
            }

            for (int index = 0; index < Targets.Length; index++)
            {
                AddRequiredProtectedPath(selectedPaths, Targets[index].ProfilePath);
                AddRequiredProtectedPath(selectedPaths, Targets[index].ProfilePath + ".meta");
                AddRequiredProtectedPath(selectedPaths, Targets[index].PrefabPath + ".meta");
            }

            for (int index = 0; index < Stage7EvidencePaths.Length; index++)
            {
                AddRequiredProtectedPath(selectedPaths, Stage7EvidencePaths[index]);
            }

            string[] sortedPaths = new string[selectedPaths.Count];
            selectedPaths.CopyTo(sortedPaths);
            Array.Sort(sortedPaths, StringComparer.OrdinalIgnoreCase);
            var selected = new SourceHashEntry[sortedPaths.Length];
            for (int index = 0; index < sortedPaths.Length; index++)
            {
                string fullPath = sortedPaths[index];
                var info = new FileInfo(fullPath);
                selected[index] = new SourceHashEntry
                {
                    path = fullPath.Substring(projectRoot.Length).Replace('\\', '/'),
                    lengthBytes = info.Length,
                    sha256 = ComputeSha256(fullPath)
                };
            }

            return selected;
        }

        private static void AddRequiredProtectedPath(
            HashSet<string> selectedPaths,
            string projectRelativePath)
        {
            string fullPath = ImpactLabPathGuard.ResolveProjectRelativePath(projectRelativePath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException(
                    "Required protected Stage 10 input/evidence is missing.",
                    fullPath);
            }

            selectedPaths.Add(fullPath);
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] digest = sha256.ComputeHash(stream);
                var builder = new StringBuilder(digest.Length * 2);
                for (int index = 0; index < digest.Length; index++)
                {
                    builder.Append(digest[index].ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private static void AssertHashesUnchanged(
            SourceHashEntry[] before,
            SourceHashEntry[] after)
        {
            if (before.Length != after.Length)
            {
                throw new InvalidOperationException(
                    "Protected Stage 10 source/evidence file count changed during binding.");
            }

            for (int index = 0; index < before.Length; index++)
            {
                if (!string.Equals(before[index].path, after[index].path, StringComparison.Ordinal) ||
                    before[index].lengthBytes != after[index].lengthBytes ||
                    !string.Equals(before[index].sha256, after[index].sha256, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Protected source/evidence changed during Stage 10 binding: " + before[index].path);
                }
            }
        }

        private static void WriteReport(
            BindingPass firstPass,
            BindingPass secondPass,
            SourceHashEntry[] protectedHashes)
        {
            ImpactLabPathGuard.EnsureParentDirectory(ReportPath);
            var report = new BindingAuditReport
            {
                schema = "ImpactLab.Stage10.DeformationBindingAudit.v1",
                generatedUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                targetPrefabCount = Targets.Length,
                deformableBindingCount = secondPass.TotalBindings,
                firstPassModifiedPrefabCount = firstPass.ModifiedPrefabCount,
                secondPassModifiedPrefabCount = secondPass.ModifiedPrefabCount,
                idempotent = string.Equals(
                    firstPass.Signature,
                    secondPass.Signature,
                    StringComparison.Ordinal),
                protectedSourceAndEvidenceBytesUnchanged = true,
                bindingSignatureSha256 = ComputeTextSha256(secondPass.Signature),
                targets = secondPass.TargetAudits,
                protectedSourceHashes = protectedHashes
            };
            string absolutePath = ImpactLabPathGuard.ResolveProjectRelativePath(ReportPath);
            File.WriteAllText(
                absolutePath,
                JsonUtility.ToJson(report, true) + Environment.NewLine,
                new UTF8Encoding(false));
        }

        private static string ComputeTextSha256(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] digest = sha256.ComputeHash(bytes);
                var builder = new StringBuilder(digest.Length * 2);
                for (int index = 0; index < digest.Length; index++)
                {
                    builder.Append(digest[index].ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private readonly struct TargetDefinition
        {
            internal TargetDefinition(
                string internalId,
                string prefabPath,
                string profilePath,
                uint firstStableId,
                int expectedShellCount)
            {
                InternalId = internalId;
                PrefabPath = prefabPath;
                ProfilePath = profilePath;
                FirstStableId = firstStableId;
                ExpectedShellCount = expectedShellCount;
            }

            internal string InternalId { get; }
            internal string PrefabPath { get; }
            internal string ProfilePath { get; }
            internal uint FirstStableId { get; }
            internal int ExpectedShellCount { get; }
        }

        private readonly struct BindingPass
        {
            internal BindingPass(
                string signature,
                int modifiedPrefabCount,
                int totalBindings,
                TargetBindingAudit[] targetAudits)
            {
                Signature = signature;
                ModifiedPrefabCount = modifiedPrefabCount;
                TotalBindings = totalBindings;
                TargetAudits = targetAudits;
            }

            internal string Signature { get; }
            internal int ModifiedPrefabCount { get; }
            internal int TotalBindings { get; }
            internal TargetBindingAudit[] TargetAudits { get; }
        }

        [Serializable]
        private sealed class BindingAuditReport
        {
            public string schema;
            public string generatedUtc;
            public string unityVersion;
            public int targetPrefabCount;
            public int deformableBindingCount;
            public int firstPassModifiedPrefabCount;
            public int secondPassModifiedPrefabCount;
            public bool idempotent;
            public bool protectedSourceAndEvidenceBytesUnchanged;
            public string bindingSignatureSha256;
            public TargetBindingAudit[] targets;
            public SourceHashEntry[] protectedSourceHashes;
        }

        [Serializable]
        private sealed class TargetBindingAudit
        {
            public string internalId;
            public string prefabPath;
            public string profilePath;
            public int shellCount;
            public uint firstStableId;
            public uint lastStableId;
            public string[] bindingSignatures;
        }

        [Serializable]
        private sealed class SourceHashEntry
        {
            public string path;
            public long lengthBytes;
            public string sha256;
        }
    }
}
