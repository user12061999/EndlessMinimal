using System;
using System.IO;
using BerserkIdle.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CombatBuildValidation
{
    public static void Run()
    {
        try
        {
            string directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ValidationBuild");
            Directory.CreateDirectory(directory);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { CombatDemoSetup.ScenePath },
                locationPathName = Path.Combine(directory, "BerserkIdle.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Windows build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
            Debug.Log($"BUILD VALIDATION PASSED: Windows x64; {report.summary.totalSize / (1024 * 1024)} MB; {report.summary.totalErrors} build errors.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }
}
