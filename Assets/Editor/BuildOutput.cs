using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Where a build from the Build menu goes, and whether it is zipped: the folder is picked in the system's folder panel,
/// which opens on the last one used for that platform (kept in EditorPrefs, so a folder shared with another machine is
/// picked once); then a question asks whether to make the zip to upload. In batch mode, -buildOutput or the default
/// folder, and always the zip.
/// </summary>
internal static class BuildOutput
{
    /// <summary>The folder picked, or null when the panel was cancelled.</summary>
    public static string Folder(string prefKey, string title, string defaultFolder)
    {
        defaultFolder = Path.GetFullPath(defaultFolder);
        if (Application.isBatchMode)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-buildOutput" && !string.IsNullOrEmpty(args[i + 1]))
                {
                    return Path.GetFullPath(args[i + 1]);
                }
            }
            return defaultFolder;
        }
        // the panel opens inside the last folder, or the nearest one that exists, and Select Folder takes it as it is
        string last = EditorPrefs.GetString(prefKey, defaultFolder);
        string start = last;
        while (!string.IsNullOrEmpty(start) && !Directory.Exists(start))
        {
            start = Path.GetDirectoryName(start);
        }
        string picked = EditorUtility.SaveFolderPanel(title, start ?? "", "");
        if (string.IsNullOrEmpty(picked))
        {
            return null;
        }
        EditorPrefs.SetString(prefKey, picked);
        return Path.GetFullPath(picked);
    }

    /// <summary>After a build from the menu, whether to zip it as well; in batch mode, yes.</summary>
    public static bool WantZip(string platform, string folder)
    {
        string why = platform == "Windows" ? "" : " It keeps the executable flag the players need.";
        return Application.isBatchMode || EditorUtility.DisplayDialog(platform + " build",
            "Built in " + folder + ".\n\nMake the zip to upload as well?" + why, "Make the zip", "No");
    }
}
