using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AnomalyArena.EditorTools
{
    /// <summary>
    /// Builds the V2 web package that runs on GitHub Pages. Brotli with the decompression fallback: Pages sends no Content-Encoding header, so the loader decompresses in the browser.
    /// Brotli compresses better than Gzip (the four files about a tenth smaller in all, and the data file further below GitHub's 100 MB limit for one file); the cost is a longer decompression in the browser:
    /// opened from a local server on a desktop machine, loading went from about 3.0 s to about 4.5 s; the slower the connection, the more time the smaller download saves.
    /// The menu item "2. Build WebGL" builds the 1.0 prototype Arena.unity; do not use it to publish the current game.
    /// Since 2026-11-10 there is one game in two languages: both menu items build the one ArenaV2 scene, the same package serves the English page and /zh/, and the address picks the language
    /// (ArenaLanguage). The two output folders keep their old names, so the existing build scripts need no change.
    /// </summary>
    public static class WebGLBuild
    {
        public const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        public const string Output = "Builds/WebGL-V2";
        /// <summary>The same scene as Scene since 2026-11-10; kept so callers of the old name still build the one game.</summary>
        public const string SceneChinese = Scene;
        public const string OutputChinese = "Builds/WebGL-CN";
        const string Template = "Assets/WebGLTemplates/WarpArena";
        /// <summary>Caps textures at 1024 for the build only (a temporary override in the local Library; the import settings stay as they are), so the .data file stays under GitHub's 100 MB limit for one file.</summary>
        public const int MaxTextureSize = 1024;

        [MenuItem("Anomaly Arena/Build WebGL (V2)")]
        public static void Build() => BuildScene(Scene, Output);

        /// <summary>The same package into the folder the Chinese page's scripts read.</summary>
        [MenuItem("Anomaly Arena/Build WebGL (V2 Chinese)")]
        public static void BuildChinese() => BuildScene(SceneChinese, OutputChinese);

        static void BuildScene(string scene, string output)
        {
            if (!File.Exists(scene)) throw new FileNotFoundException("Missing scene", scene);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            // The published page uses the project's own template (Assets/WebGLTemplates/WarpArena): the canvas fills the browser window at 16:9.
            if (Directory.Exists(Template)) PlayerSettings.WebGL.template = "PROJECT:WarpArena";
            int previousMaxTextureSize = EditorUserBuildSettings.overrideMaxTextureSize;
            EditorUserBuildSettings.overrideMaxTextureSize = MaxTextureSize;
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = output,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                });
            }
            finally
            {
                EditorUserBuildSettings.overrideMaxTextureSize = previousMaxTextureSize;
            }
            var summary = report.summary;
            Debug.Log($"[WebGLBuild] result={summary.result} bytes={summary.totalSize} errors={summary.totalErrors} warnings={summary.totalWarnings} seconds={summary.totalTime.TotalSeconds:0}");
            if (summary.result != BuildResult.Succeeded) throw new Exception("WebGL build failed: " + summary.result);
        }
    }
}
