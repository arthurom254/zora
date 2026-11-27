using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Slingtone;
using UnityEngine.Rendering;

public static class BuildScript
{
    public static void BuildWindows()
    {
        string customPath = GetArg("-customBuildPath") ?? "build/StandaloneWindows64";
        string buildDir = customPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)? Path.GetDirectoryName(customPath): customPath;
        string outputExe = Path.Combine(buildDir, SanitizeFileName(PlayerSettings.productName) + ".exe");
        string version = GetArg("-appVersion");
        if (!string.IsNullOrEmpty(version))
            PlayerSettings.bundleVersion = version;

        if (GameConfig.DebugMode)
        {
            Debug.LogError("Build failed: Deploying in debug mode");
            EditorApplication.Exit(1);
        }

        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[]
        {
            GraphicsDeviceType.Direct3D11,
            GraphicsDeviceType.Direct3D12,
            GraphicsDeviceType.Vulkan,
        });

        var scenes = Array.ConvertAll(
            Array.FindAll(EditorBuildSettings.scenes, s => s.enabled),
            s => s.path);

        Directory.CreateDirectory(Path.GetDirectoryName(outputExe));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputExe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Build failed: " + report.summary.result);
            EditorApplication.Exit(1);
        }
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }

    static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c.ToString(), "");
        return string.IsNullOrWhiteSpace(name) ? "Game" : name.Trim();
    }
}