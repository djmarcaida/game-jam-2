using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KnownIssues.Integration.EditorTools
{
    /// <summary>Builds the standalone Windows 64-bit release executable into <c>Build/</c>.</summary>
    public static class WindowsBuildTool
    {
        const long GitHubFileLimitBytes = 100L * 1024L * 1024L;
        const string OutputFolderName = "Build";

        [MenuItem("Working as Intended/Build Windows (Win64)")]
        public static void BuildWindows()
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled && File.Exists(scene.path))
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length < 2)
            {
                throw new InvalidOperationException(
                    "Build Settings must include enabled MainMenu and Main scenes before building.");
            }

            string buildDir = Path.GetFullPath(OutputFolderName);
            if (Directory.Exists(buildDir))
            {
                Directory.Delete(buildDir, recursive: true);
            }

            Directory.CreateDirectory(buildDir);

            string exeName = $"{PlayerSettings.productName}.exe";
            string exePath = Path.Combine(buildDir, exeName);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Windows build failed ({report.summary.result}) with {report.summary.totalErrors} error(s).");
            }

            StripNonShippableArtifacts(buildDir);
            VerifyOutputUnderLimit(buildDir, exePath);
        }

        static void StripNonShippableArtifacts(string buildDir)
        {
            foreach (string dir in Directory.GetDirectories(buildDir))
            {
                string name = Path.GetFileName(dir);
                if (name.EndsWith("_BackUpThisFolder_ButDontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("_BurstDebugInformation_DoNotShip", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.Delete(dir, recursive: true);
                }
            }

            foreach (string pdb in Directory.GetFiles(buildDir, "*.pdb", SearchOption.AllDirectories))
            {
                File.Delete(pdb);
            }
        }

        static void VerifyOutputUnderLimit(string buildDir, string exePath)
        {
            if (!File.Exists(exePath))
            {
                throw new InvalidOperationException($"Expected executable missing at {exePath}.");
            }

            string[] files = Directory.GetFiles(buildDir, "*", SearchOption.AllDirectories);
            long totalBytes = 0;
            long largestBytes = 0;
            string largestName = string.Empty;

            foreach (string file in files)
            {
                long size = new FileInfo(file).Length;
                totalBytes += size;
                if (size >= GitHubFileLimitBytes)
                {
                    throw new InvalidOperationException(
                        $"Build artifact '{file}' is {size / (1024f * 1024f):F2} MB, exceeding GitHub's 100 MB limit.");
                }

                if (size > largestBytes)
                {
                    largestBytes = size;
                    largestName = Path.GetRelativePath(buildDir, file);
                }
            }

            Debug.Log(
                $"[WindowsBuildTool] Built {exePath} ({files.Length} files, {totalBytes / (1024f * 1024f):F2} MB total; largest: '{largestName}' at {largestBytes / (1024f * 1024f):F2} MB).");
        }
    }
}
