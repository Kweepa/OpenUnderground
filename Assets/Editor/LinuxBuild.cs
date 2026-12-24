using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the Linux player (x86_64, Mono), on Windows too, from the menu Build > Linux... or in batch,
/// Unity -batchmode -quit -projectPath . -executeMethod LinuxBuild.Build [-buildOutput &lt;folder&gt;].
/// The menu asks for the folder, remembered (<see cref="BuildOutput"/>; the first default is Builds/Linux/UnityUnderground),
/// and then whether to make UnityUnderground-Linux.zip beside that folder, to upload: the zip keeps the executable flag of
/// UnityUnderground.x86_64 and of its libraries (<see cref="UnixZip"/>), which a build copied from Windows loses. A build
/// left unzipped in a folder shared with a Linux machine needs that flag set there: chmod +x UnityUnderground.x86_64.
/// </summary>
public static class LinuxBuild
{
    [MenuItem("Build/Linux...")]
    public static void Build()
    {
        string folder = BuildOutput.HasModule(BuildTarget.StandaloneLinux64, "Linux Build Support (Mono)")
            ? BuildOutput.Folder("LinuxBuild.Folder", "Folder of the Linux build",
                Path.Combine("Builds", "Linux", "UnityUnderground"))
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
            Debug.LogError("Linux build: EditorBuildSettings has no enabled scenes.");
            return false;
        }

        // Nothing in the folder is deleted first: Unity writes the build over an older one, and a recursive delete
        // through a network share follows the share's links into whatever they point at.
        Directory.CreateDirectory(folder);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(folder, "UnityUnderground.x86_64"),
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Linux build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            return false;
        }
        if (!BuildOutput.WantZip("Linux", folder))
        {
            Debug.Log("Linux build: " + folder);
            return true;
        }
        string zip = Path.Combine(Path.GetDirectoryName(folder), "UnityUnderground-Linux.zip");
        try
        {
            int files = UnixZip.Create(folder, zip);
            Debug.Log("Linux build: " + folder + ", zipped with its permissions in " + zip + " (" + files + " files)");
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError("Linux build: the zip failed: " + ex.Message);
            return false;
        }
    }
}
