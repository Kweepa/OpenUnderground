using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the Windows player (x86_64, Mono), from the menu Build > Windows... or in batch,
/// Unity -batchmode -quit -projectPath . -executeMethod WindowsBuild.Build [-buildOutput &lt;folder&gt;].
/// As for the Linux and Mac builds, the menu asks for the folder, remembered (<see cref="BuildOutput"/>; the first
/// default is Builds/Windows/UnityUnderground), and then whether to make UnityUnderground-Windows.zip beside it.
/// </summary>
public static class WindowsBuild
{
    [MenuItem("Build/Windows...")]
    public static void Build()
    {
        string folder = BuildOutput.HasModule(BuildTarget.StandaloneWindows64, "Windows Build Support (Mono)")
            ? BuildOutput.Folder("WindowsBuild.Folder", "Folder of the Windows build",
                Path.Combine("Builds", "Windows", "UnityUnderground"))
            : null;
        bool ok = folder != null && Run(folder);
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }

    private static bool Run(string folder)
    {
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("Windows build: EditorBuildSettings has no enabled scenes.");
            return false;
        }
        Directory.CreateDirectory(folder);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(folder, "UnityUnderground.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Windows build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            return false;
        }
        if (!BuildOutput.WantZip("Windows", folder))
        {
            Debug.Log("Windows build: " + folder);
            return true;
        }
        string zip = Path.Combine(Path.GetDirectoryName(folder), "UnityUnderground-Windows.zip");
        try
        {
            int files = UnixZip.Create(folder, zip);
            Debug.Log("Windows build: " + folder + ", zipped in " + zip + " (" + files + " files)");
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError("Windows build: the zip failed: " + ex.Message);
            return false;
        }
    }
}
