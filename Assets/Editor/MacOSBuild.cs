using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Builds a macOS Universal player (Apple silicon arm64 and Intel x86_64) with the Mono backend the project already
/// uses, on Windows too, from the menu Build > macOS Universal... or in batch,
/// Unity -batchmode -quit -projectPath . -executeMethod MacOSBuild.BuildUniversal [-buildOutput &lt;folder or .app&gt;].
/// The menu asks for the folder of UnityUnderground.app, remembered (<see cref="BuildOutput"/>; the first default is
/// Builds/macOS), and then whether to make UnityUnderground-macOS.zip beside the app, to upload: the zip keeps the app's
/// executable flag (<see cref="UnixZip"/>), which a build made on Windows otherwise loses.
/// </summary>
public static class MacOSBuild
{
    [MenuItem("Build/macOS Universal...")]
    public static void BuildUniversal()
    {
        string folder = BuildOutput.HasModule(BuildTarget.StandaloneOSX, "Mac Build Support (Mono)")
            ? BuildOutput.Folder("MacOSBuild.Folder", "Folder of the macOS build", Path.Combine("Builds", "macOS"))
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
            Debug.LogError("macOS build: EditorBuildSettings has no enabled scenes.");
            return false;
        }

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, (int)OSArchitecture.x64ARM64);

        // -buildOutput may name the app itself
        string location = folder.EndsWith(".app", System.StringComparison.OrdinalIgnoreCase)
            ? folder
            : Path.Combine(folder, "UnityUnderground.app");
        Directory.CreateDirectory(Path.GetDirectoryName(location));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = location,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("macOS build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            return false;
        }
        ResignAdHoc(location);
        if (!BuildOutput.WantZip("macOS", location))
        {
            Debug.Log("macOS Universal build: " + location);
            return true;
        }
        string zip = Path.Combine(Path.GetDirectoryName(location), "UnityUnderground-macOS.zip");
        try
        {
            int files = UnixZip.Create(location, zip);
            Debug.Log("macOS Universal build: " + location + ", zipped with its permissions in " + zip + " (" + files + " files)");
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError("macOS build: the zip failed: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// On a Mac, signs the app again, ad hoc, so that Open from Finder's right-click menu gets it past Gatekeeper on
    /// another Mac. Unity's command line may leave a provenance file inside the app, which breaks the bundle's seal, so
    /// it goes first. Built on Windows or Linux, the app is left as Unity made it: it is signed on a Mac with
    /// codesign --force --deep --sign - UnityUnderground.app.
    /// </summary>
    private static void ResignAdHoc(string appPath)
    {
        if (Application.platform != RuntimePlatform.OSXEditor || !Directory.Exists(appPath))
        {
            return;
        }
        string provenance = Path.Combine(appPath, "unity-build.provenance.json");
        if (File.Exists(provenance))
        {
            File.Delete(provenance);
        }
        if (RunTool("/usr/bin/codesign", "--force --deep --sign - \"" + appPath + "\""))
        {
            Debug.Log("macOS build: signed ad hoc " + appPath);
        }
    }

    private static bool RunTool(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using (Process process = Process.Start(psi))
        {
            if (process == null)
            {
                return false;
            }

            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                Debug.LogWarning(fileName + " exited " + process.ExitCode + ": " + errors);
                return false;
            }
            return true;
        }
    }
}
