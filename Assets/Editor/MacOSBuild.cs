using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Builds a macOS Universal player (Apple silicon arm64 and Intel x86_64) with the Mono backend
/// the project already uses, and zips it for upload, on Windows too: the zip keeps the app's executable
/// flag (<see cref="UnixZip"/>). From the menu, Build > macOS Universal; in batch,
/// Unity -batchmode -quit -projectPath . -executeMethod MacOSBuild.BuildUniversal [-buildOutput &lt;folder or .app&gt;].
/// The default is Builds/macOS/UnityUnderground.app, and the zip UnityUnderground-macOS.zip beside it.
/// </summary>
public static class MacOSBuild
{
    [MenuItem("Build/macOS Universal")]
    public static void BuildUniversal()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("macOS build: EditorBuildSettings has no enabled scenes.");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
            return;
        }

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, (int)OSArchitecture.x64ARM64);

        string location = Path.GetFullPath(Path.Combine("Builds", "macOS", "UnityUnderground.app"));
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-buildOutput" && !string.IsNullOrEmpty(args[i + 1]))
            {
                location = Path.GetFullPath(args[i + 1]);
                if (!location.EndsWith(".app", System.StringComparison.OrdinalIgnoreCase))
                {
                    location = Path.Combine(location, "UnityUnderground.app");
                }
                break;
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(location));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = location,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        bool ok = report.summary.result == BuildResult.Succeeded;
        if (!ok)
        {
            Debug.LogError("macOS build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
        }
        else
        {
            ResignAdHoc(location);
            string zip = Path.Combine(Path.GetDirectoryName(location), "UnityUnderground-macOS.zip");
            try
            {
                int files = UnixZip.Create(location, zip);
                Debug.Log("macOS Universal build: " + location + ", zipped with its permissions in " + zip + " (" + files + " files)");
            }
            catch (System.Exception ex)
            {
                Debug.LogError("macOS build: the zip failed: " + ex.Message);
                ok = false;
            }
        }

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(ok ? 0 : 1);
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
