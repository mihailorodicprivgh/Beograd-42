using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Buildovi iz komandne linije:
    /// Unity -batchmode -quit -projectPath ... -executeMethod Beograd42.EditorTools.BuildScript.WebGL / .Windows
    /// </summary>
    public static class BuildScript
    {
        private static string[] Scenes()
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) list.Add(s.path);
            return list.ToArray();
        }

        private static void Run(string dir, BuildTarget target, string exe)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = Path.Combine(dir, exe),
                target = target,
                options = BuildOptions.None,
            });
            Debug.Log("BUILD " + target + ": " + report.summary.result + " " + (report.summary.totalSize / 1048576) + " MB");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void WebGL()
        {
            // gzip + decompression fallback: radi i na itch.io i na obicnom (lokalnom) serveru
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            Run(Path.GetFullPath("Builds/WebGL"), BuildTarget.WebGL, "");
        }

        public static void Windows() =>
            Run(Path.GetFullPath("Builds/Windows"), BuildTarget.StandaloneWindows64, "Beograd42.exe");
    }
}
