using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// The system's Open dialog, for picking files from anywhere on disk (the Setup screen's music, the game's folder by one
/// of its files): Windows and Wine under Proton, macOS, and Linux through zenity or kdialog. Elsewhere it is not available.
/// </summary>
/// <remarks>
/// Unity has no file dialog of its own in a built game. This one blocks the game until it closes,
/// which is what a modal dialog is for; music keeps playing, since it runs on the audio thread.
/// Tried with mod 900's probe on the Windows player, fullscreen and windowed, and under Proton.
/// </remarks>
public static class NativeFileDialog
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public static bool IsAvailable => true;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string lpstrFilter;
        public IntPtr lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public IntPtr lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir;
        public string lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", CharSet = CharSet.Unicode)]
    private static extern bool GetOpenFileName(ref OpenFileName ofn);

    [DllImport("comdlg32.dll")]
    private static extern int CommDlgExtendedError();

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

    private const int SW_RESTORE = 9;
    private const int OFN_NOCHANGEDIR = 0x8;
    private const int OFN_ALLOWMULTISELECT = 0x200;
    private const int OFN_PATHMUSTEXIST = 0x800;
    private const int OFN_FILEMUSTEXIST = 0x1000;
    private const int OFN_EXPLORER = 0x80000;
    private const int bufferChars = 65536;

    /// <summary>
    /// Opens the dialog and returns the files picked, none if it was cancelled.
    /// </summary>
    /// <param name="title">The dialog's title bar.</param>
    /// <param name="filterName">What the filter is called in the dialog, e.g. "Music".</param>
    /// <param name="extensions">The extensions the filter shows, with their dots.</param>
    /// <param name="initialFolder">Where the dialog opens, or null for where it opened last.</param>
    /// <param name="error">Why nothing came back, when it was not a cancel.</param>
    public static string[] OpenFiles(string title, string filterName, string[] extensions, string initialFolder, out string error)
    {
        return Open(title, filterName, Array.ConvertAll(extensions, e => "*" + e), initialFolder, true, out error);
    }

    /// <summary>
    /// Opens the dialog for one file and returns it, null if it was cancelled.
    /// </summary>
    /// <param name="patterns">What the filter shows: whole names such as "game.gog", or "*.ext".</param>
    public static string OpenFile(string title, string filterName, string[] patterns, string initialFolder, out string error)
    {
        string[] files = Open(title, filterName, patterns, initialFolder, false, out error);
        return files.Length > 0 ? files[0] : null;
    }

    private static string[] Open(string title, string filterName, string[] patternList, string initialFolder, bool multiple,
        out string error)
    {
        error = null;

        // The owner is the game's window, which is the foreground one when the player asks for the
        // dialog. GetActiveWindow() alone may be null, since it only sees the calling thread's
        // windows, and an ownerless dialog leaves the game behind when it closes.
        IntPtr owner = GetForegroundWindow();
        if (owner == IntPtr.Zero)
        {
            owner = GetActiveWindow();
        }

        string patterns = string.Join(";", patternList);
        IntPtr buffer = Marshal.AllocHGlobal(bufferChars * 2);
        try
        {
            Marshal.Copy(new byte[bufferChars * 2], 0, buffer, bufferChars * 2);
            var ofn = new OpenFileName
            {
                lStructSize = Marshal.SizeOf<OpenFileName>(),
                hwndOwner = owner,
                lpstrFilter = $"{filterName} ({patterns})\0{patterns}\0All files\0*.*\0\0",
                nFilterIndex = 1,
                lpstrFile = buffer,
                nMaxFile = bufferChars,
                lpstrInitialDir = initialFolder,
                lpstrTitle = title,
                Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | (multiple ? OFN_ALLOWMULTISELECT : 0)
            };

            if (!GetOpenFileName(ref ofn))
            {
                int code = CommDlgExtendedError();
                error = code == 0 ? null : $"the file dialog failed (0x{code:X})";
                return Array.Empty<string>();
            }

            // With several files the buffer holds the folder, then each name, each ended by a NUL,
            // and a second NUL at the end; with one file it holds the full path alone.
            string raw = Marshal.PtrToStringUni(buffer, bufferChars);
            List<string> parts = new();
            foreach (string part in raw.Split('\0'))
            {
                if (part.Length == 0)
                {
                    break;
                }
                parts.Add(part);
            }

            if (parts.Count <= 1)
            {
                return parts.ToArray();
            }

            string[] files = new string[parts.Count - 1];
            for (int i = 1; i < parts.Count; ++i)
            {
                files[i - 1] = Path.Combine(parts[0], parts[i]);
            }
            return files;
        }
        catch (Exception e)
        {
            error = e.Message;
            return Array.Empty<string>();
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            BringBack(owner);
        }
    }

    /// <summary>
    /// Puts the game back in front once the dialog has closed.
    /// </summary>
    /// <remarks>
    /// With Visible In Background off in the player settings, a fullscreen game minimizes as soon as
    /// it loses the focus, so the dialog leaves it minimized, and SetForegroundWindow() does not
    /// restore a minimized window: it has to be restored first. Seen and cured with mod 900's probe.
    /// </remarks>
    private static void BringBack(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return;
        }
        if (IsIconic(window))
        {
            ShowWindow(window, SW_RESTORE);
        }
        SetForegroundWindow(window);
    }
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
    public static bool IsAvailable => true;

    public static string[] OpenFiles(string title, string filterName, string[] extensions, string initialFolder, out string error)
    {
        return ChooseFiles(title, initialFolder, true, out error);
    }

    public static string OpenFile(string title, string filterName, string[] patterns, string initialFolder, out string error)
    {
        string[] files = ChooseFiles(title, initialFolder, false, out error);
        return files.Length > 0 ? files[0] : null;
    }

    /// <summary>
    /// AppleScript's choose file, run by osascript: the system's Open panel, with no native plugin to build or ship.
    /// Every file is shown, since the panel takes no list of extensions; the caller checks what was picked. The script
    /// goes to osascript on its standard input, so no quoting of arguments is needed.
    /// </summary>
    private static string[] ChooseFiles(string title, string initialFolder, bool multiple, out string error)
    {
        error = null;
        try
        {
            string prompt = AppleScriptString(string.IsNullOrEmpty(title) ? "Choose a file" : title);
            string location = "";
            if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder))
            {
                location = " default location (POSIX file \"" + AppleScriptString(initialFolder) + "\")";
            }

            string script = multiple
                ? "try\nset theFiles to choose file with prompt \"" + prompt + "\"" + location + " with multiple selections allowed\nset output to \"\"\nrepeat with f in theFiles\nset output to output & (POSIX path of f) & linefeed\nend repeat\nreturn output\non error number -128\nreturn \"\"\nend try"
                : "try\nreturn POSIX path of (choose file with prompt \"" + prompt + "\"" + location + ")\non error number -128\nreturn \"\"\nend try";

            var psi = new ProcessStartInfo
            {
                FileName = "/usr/bin/osascript",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using Process proc = Process.Start(psi);
            proc.StandardInput.Write(script);
            proc.StandardInput.Close();
            string output = proc.StandardOutput.ReadToEnd();
            string errText = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0)
            {
                if (!string.IsNullOrWhiteSpace(errText)
                    && errText.IndexOf("User canceled", StringComparison.OrdinalIgnoreCase) < 0
                    && errText.IndexOf("-128", StringComparison.Ordinal) < 0)
                {
                    error = errText.Trim();
                }
                return Array.Empty<string>();
            }

            if (string.IsNullOrWhiteSpace(output))
            {
                return Array.Empty<string>();
            }

            return output.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return Array.Empty<string>();
        }
    }

    private static string AppleScriptString(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
#elif UNITY_EDITOR_LINUX || (UNITY_STANDALONE_LINUX && !UNITY_EDITOR)
    /// <summary>
    /// zenity, GNOME's dialogs, which SteamOS has too, or kdialog, KDE's: whichever is installed. Neither is part of
    /// every Linux system, so the dialog may be missing, and the caller then asks for the path to be typed.
    /// </summary>
    public static bool IsAvailable => linuxDialog ?? (linuxDialog = OnPath("zenity") || OnPath("kdialog")).Value;

    private static bool? linuxDialog;

    public static string[] OpenFiles(string title, string filterName, string[] extensions, string initialFolder, out string error)
    {
        return ChooseFiles(title, filterName, Array.ConvertAll(extensions, e => "*" + e), initialFolder, true, out error);
    }

    public static string OpenFile(string title, string filterName, string[] patterns, string initialFolder, out string error)
    {
        string[] files = ChooseFiles(title, filterName, patterns, initialFolder, false, out error);
        return files.Length > 0 ? files[0] : null;
    }

    /// <summary>
    /// The shell runs zenity, or kdialog when zenity is missing. Everything that varies - title, folder, filters - goes
    /// in environment variables, so the one argument is this fixed line and nothing the player named needs quoting.
    /// </summary>
    private const string DialogScript =
        "if command -v zenity >/dev/null 2>&1; then "
        + "if [ -n \"$UU_MULTI\" ]; then exec zenity --file-selection --title=\"$UU_TITLE\" --filename=\"$UU_START/\" "
        + "--file-filter=\"$UU_FILTER\" --file-filter=\"$UU_ALL\" --multiple --separator=\"$UU_SEPARATOR\"; "
        + "else exec zenity --file-selection --title=\"$UU_TITLE\" --filename=\"$UU_START/\" "
        + "--file-filter=\"$UU_FILTER\" --file-filter=\"$UU_ALL\"; fi; "
        + "elif command -v kdialog >/dev/null 2>&1; then "
        + "if [ -n \"$UU_MULTI\" ]; then exec kdialog --title \"$UU_TITLE\" --getopenfilename \"$UU_START\" \"$UU_KFILTER\" --multiple --separate-output; "
        + "else exec kdialog --title \"$UU_TITLE\" --getopenfilename \"$UU_START\" \"$UU_KFILTER\"; fi; "
        + "else exit 127; fi";

    private static string[] ChooseFiles(string title, string filterName, string[] patterns, string initialFolder, bool multiple,
        out string error)
    {
        error = null;
        try
        {
            string start = !string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder)
                ? initialFolder.TrimEnd('/')
                : Environment.GetEnvironmentVariable("HOME") ?? "";
            // A filter's pattern is case sensitive here: game.gog and GAME.GOG are both offered.
            var globs = new List<string>();
            foreach (string pattern in patterns ?? Array.Empty<string>())
            {
                foreach (string form in new[] { pattern, pattern.ToLowerInvariant(), pattern.ToUpperInvariant() })
                {
                    if (!globs.Contains(form))
                    {
                        globs.Add(form);
                    }
                }
            }
            string list = globs.Count > 0 ? string.Join(" ", globs) : "*";
            string name = string.IsNullOrEmpty(filterName) ? "Files" : filterName;

            var psi = new ProcessStartInfo
            {
                FileName = "/bin/sh",
                Arguments = "-c \"" + DialogScript.Replace("\"", "\\\"") + "\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.EnvironmentVariables["UU_TITLE"] = string.IsNullOrEmpty(title) ? "Open" : title;
            psi.EnvironmentVariables["UU_START"] = start;
            psi.EnvironmentVariables["UU_FILTER"] = name + " | " + list;
            psi.EnvironmentVariables["UU_ALL"] = "All files | *";
            psi.EnvironmentVariables["UU_KFILTER"] = list + "|" + name + "\n*|All files";
            psi.EnvironmentVariables["UU_MULTI"] = multiple ? "1" : "";
            psi.EnvironmentVariables["UU_SEPARATOR"] = "\n";

            using (Process proc = Process.Start(psi))
            {
                var errors = proc.StandardError.ReadToEndAsync();
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                switch (proc.ExitCode)
                {
                    case 0:
                        return output.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    case 1: // cancelled, or the window closed
                        return Array.Empty<string>();
                    case 127:
                        error = "neither zenity nor kdialog is installed";
                        return Array.Empty<string>();
                    default:
                        string text = errors.Result.Trim();
                        error = text.Length > 0 ? text : "the file dialog ended with code " + proc.ExitCode;
                        return Array.Empty<string>();
                }
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return Array.Empty<string>();
        }
    }

    /// <summary>True when a program of this name is in one of the folders of PATH.</summary>
    private static bool OnPath(string program)
    {
        string path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }
        foreach (string folder in path.Split(':'))
        {
            if (folder.Length > 0 && File.Exists(Path.Combine(folder, program)))
            {
                return true;
            }
        }
        return false;
    }
#else
    public static bool IsAvailable => false;

    public static string[] OpenFiles(string title, string filterName, string[] extensions, string initialFolder, out string error)
    {
        error = "no file dialog on this platform";
        return Array.Empty<string>();
    }

    public static string OpenFile(string title, string filterName, string[] patterns, string initialFolder, out string error)
    {
        error = "no file dialog on this platform";
        return null;
    }
#endif
}
