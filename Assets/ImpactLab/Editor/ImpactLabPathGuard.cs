using System;
using System.IO;
using UnityEngine;

namespace ImpactLab.Editor
{
    internal static class ImpactLabPathGuard
    {
        private const string RequiredProjectRoot = @"D:\Кеф";

        public static string ProjectRoot
        {
            get
            {
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string required = Path.GetFullPath(RequiredProjectRoot)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                if (!string.Equals(root, required, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Impact Lab setup must run from '{required}', but Unity opened '{root}'.");
                }

                return root;
            }
        }

        public static string ResolveProjectRelativePath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            {
                throw new ArgumentException("A non-empty project-relative path is required.", nameof(relativePath));
            }

            string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(ProjectRoot, normalized));
            return RequireAbsolutePathInsideProject(fullPath);
        }

        public static string RequireAbsolutePathInsideProject(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A non-empty absolute path is required.", nameof(path));
            }

            string root = ProjectRoot;
            string fullPath = Path.GetFullPath(path);
            bool isRoot = string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase);
            bool isChild = fullPath.StartsWith(
                root + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);

            if (!isRoot && !isChild)
            {
                throw new InvalidOperationException($"Path is outside the required project root: {fullPath}");
            }

            return fullPath;
        }

        public static void EnsureParentDirectory(string projectRelativeFilePath)
        {
            string fullPath = ResolveProjectRelativePath(projectRelativeFilePath);
            string directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException($"File path has no parent directory: {fullPath}");
            }

            RequireAbsolutePathInsideProject(directory);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
