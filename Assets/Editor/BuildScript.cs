using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SlotGame.EditorTools
{
    /// <summary>Builds the shippable players from the command line or the Slot Game menu.</summary>
    public static class BuildScript
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string WebGlOutput = "Build/WebGL";

        [MenuItem("Slot Game/2. Build Windows Player", priority = 20)]
        public static void BuildWindows()
        {
            PlayerSettings.companyName = "Slot Machine Assignment";
            PlayerSettings.productName = "Slot Machine";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            bool ok = Build(BuildTarget.StandaloneWindows64, "Build/Windows/SlotMachine.exe");
            Finish(ok);
        }

        [MenuItem("Slot Game/3. Build WebGL", priority = 21)]
        public static void BuildWebGL()
        {
            // Uncompressed on purpose: Unity's gzip/brotli builds need the web server to
            // set Content-Encoding, which plain static hosts (python -m http.server,
            // GitHub Pages) do not do. An uncompressed build runs anywhere.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.template = "PROJECT:SlotMachine";

            // Off on purpose: with caching on, a browser can pair an older cached .data file
            // with a freshly built .wasm, which breaks assets (the font atlas disappears).
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma;

            // Canvas matches the 4:3 cabinet rather than the 960x600 default.
            PlayerSettings.defaultWebScreenWidth = 1024;
            PlayerSettings.defaultWebScreenHeight = 768;

            bool ok = Build(BuildTarget.WebGL, WebGlOutput);
            if (ok)
            {
                AddCacheBusting(WebGlOutput);
            }

            Finish(ok);
        }

        private static bool Build(BuildTarget target, string outputPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "Build");

            // The cabinet art is 4:3, so both players open at the same canvas size.
            PlayerSettings.defaultScreenWidth = 1024;
            PlayerSettings.defaultScreenHeight = 768;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] {target} build succeeded: {summary.totalSize / (1024 * 1024)} MB in {summary.totalTime.TotalSeconds:F1}s -> {outputPath}");
                return true;
            }

            Debug.LogError($"[BuildScript] {target} build failed: {summary.result} ({summary.totalErrors} errors)");
            return false;
        }

        /// <summary>
        /// Stamps the player files with a build id.
        ///
        /// GitHub Pages (and any static host) caches Build/WebGL.data for minutes, so a fresh
        /// .wasm could be paired with an older .data - which breaks the font atlas and leaves
        /// every label as an empty box. A per-build query string makes each release a new URL.
        /// </summary>
        private static void AddCacheBusting(string outputPath)
        {
            string indexPath = Path.Combine(outputPath, "index.html");
            if (!File.Exists(indexPath))
            {
                Debug.LogWarning($"[BuildScript] No index.html at {indexPath}; skipped cache busting.");
                return;
            }

            string stamp = DateTime.UtcNow.ToString("yyMMddHHmmss");
            string html = File.ReadAllText(indexPath);

            // The template builds URLs as buildUrl + "/WebGL.data", so the file names are
            // patched at the literal rather than at the prefix.
            string patched = Regex.Replace(
                html,
                "(\"/[A-Za-z0-9_.\\-]+\\.(?:data|wasm|framework\\.js|loader\\.js))\"" ,
                "$1?v=" + stamp + "\"");

            File.WriteAllText(indexPath, patched);
            Debug.Log($"[BuildScript] Cache-busting stamp {stamp} written to {indexPath}");
        }

        private static void Finish(bool success)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(success ? 0 : 1);
            }
        }
    }
}
