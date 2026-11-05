using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WindowsBuildRunner
{
    [MenuItem("Worlzz/📦 Build Windows Standalone (x64)")]
    public static void BuildStandaloneWindows64()
    {
        Debug.Log("[WindowsBuildRunner] Bắt đầu build Game Worlzz cho Windows x64...");

        string[] scenes = new string[]
        {
            "Assets/Scenes/MainMenu_Scene.unity",
            "Assets/Scenes/Track01_CityCircuit.unity",
            "Assets/Scenes/Track02_Industrial.unity",
            "Assets/Scenes/Track03_GrandPrix.unity"
        };

        string buildDir = "Builds/Windows";
        if (!Directory.Exists(buildDir))
        {
            Directory.CreateDirectory(buildDir);
        }

        string exePath = Path.Combine(buildDir, "Worlzz.exe");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[WindowsBuildRunner] ✅ BUILD XUẤT SẮC THÀNH CÔNG! Tổng kích thước: {summary.totalSize / (1024 * 1024)} MB tại: {exePath}");
            Debug.Log($"[WindowsBuildRunner] Thời gian build: {summary.totalTime.TotalSeconds:F1}s | Cảnh báo: {summary.totalWarnings} | Lỗi: {summary.totalErrors}");
        }
        else
        {
            Debug.LogError($"[WindowsBuildRunner] ❌ BUILD THẤT BẠI! Kết quả: {summary.result} | Tổng lỗi: {summary.totalErrors}");
            foreach (var step in report.steps)
            {
                foreach (var msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception)
                    {
                        Debug.LogError($"[BuildError] {msg.content}");
                    }
                }
            }
        }
    }
}
