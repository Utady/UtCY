using System.Runtime.InteropServices.ComTypes;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace v2rayN.Common;

/// <summary>
/// Lists apps and games for the ByPass picker.
/// Installed: Start menu shortcuts (all users + current user), Steam libraries, Epic Games manifests.
/// Running: programs of the current session outside the Windows folder.
/// </summary>
internal static class InstalledAppsScanner
{
    public sealed record InstalledApp(string Name, string Path, string Source, bool IsFolder);

    public static List<InstalledApp> Scan()
    {
        // One entry per exe/folder; when several shortcuts point to the same exe keep the shortest name
        var byPath = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);

        void Add(InstalledApp app)
        {
            if (!byPath.TryGetValue(app.Path, out var existing)
                || (existing.Source == app.Source && app.Name.Length < existing.Name.Length))
            {
                byPath[app.Path] = app;
            }
        }

        foreach (var app in SafeScan(ScanSteam))
        {
            Add(app);
        }
        foreach (var app in SafeScan(ScanEpic))
        {
            Add(app);
        }
        foreach (var app in SafeScan(ScanStartMenu))
        {
            Add(app);
        }

        return byPath.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static List<InstalledApp> ScanRunning()
    {
        var self = Environment.ProcessId;
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var byPath = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    if (proc.Id == self || proc.SessionId == 0)
                    {
                        continue;
                    }
                    var path = proc.MainModule?.FileName;
                    if (string.IsNullOrEmpty(path)
                        || path.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase)
                        || byPath.ContainsKey(path))
                    {
                        continue;
                    }
                    var name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
                    byPath[path] = new(string.IsNullOrEmpty(name) ? Path.GetFileName(path) : name, path, string.Empty, false);
                }
                catch
                {
                    // Access denied (elevated or protected process), or it has just exited
                }
            }
        }
        return byPath.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static IEnumerable<InstalledApp> SafeScan(Func<IEnumerable<InstalledApp>> scan)
    {
        try
        {
            return scan().ToList();
        }
        catch
        {
            return [];
        }
    }

    #region Start menu

    private static IEnumerable<InstalledApp> ScanStartMenu()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        };
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var selfPath = Environment.ProcessPath ?? string.Empty;

        foreach (var root in roots.Where(Directory.Exists))
        {
            IEnumerable<string> links;
            try
            {
                links = Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                });
            }
            catch
            {
                continue;
            }

            foreach (var link in links)
            {
                var target = ResolveShortcut(link);
                if (string.IsNullOrEmpty(target)
                    || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    || target.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase)
                    || target.Equals(selfPath, StringComparison.OrdinalIgnoreCase)
                    || IsUninstaller(link, target)
                    || !File.Exists(target))
                {
                    continue;
                }
                yield return new InstalledApp(Path.GetFileNameWithoutExtension(link), target, "App", false);
            }
        }
    }

    private static bool IsUninstaller(string link, string target)
    {
        var linkName = Path.GetFileNameWithoutExtension(link);
        var exeName = Path.GetFileNameWithoutExtension(target);
        return linkName.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
               || exeName.StartsWith("unins", StringComparison.OrdinalIgnoreCase)
               || exeName.StartsWith("uninst", StringComparison.OrdinalIgnoreCase)
               || exeName.Equals("Uninstall", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ResolveShortcut(string lnkPath)
    {
        object? obj = null;
        try
        {
            obj = new ShellLink();
            ((IPersistFile)obj).Load(lnkPath, 0);
            var sb = new StringBuilder(1024);
            ((IShellLinkW)obj).GetPath(sb, sb.Capacity, IntPtr.Zero, 0x4 /* SLGP_RAWPATH */);
            var path = Environment.ExpandEnvironmentVariables(sb.ToString());
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (obj != null)
            {
                Marshal.FinalReleaseComObject(obj);
            }
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
    }

    #endregion Start menu

    #region Game launchers

    private static IEnumerable<InstalledApp> ScanSteam()
    {
        var steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(steamPath))
        {
            yield break;
        }
        steamPath = steamPath.Replace('/', '\\');

        var libraries = new List<string> { steamPath };
        var vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
            {
                libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
        }

        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var common = Path.Combine(lib, "steamapps", "common");
            if (!Directory.Exists(common))
            {
                continue;
            }
            foreach (var dir in Directory.EnumerateDirectories(common))
            {
                var name = Path.GetFileName(dir);
                if (name.StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase) || !ContainsExe(dir))
                {
                    continue;
                }
                yield return new InstalledApp(name, dir.TrimEnd('\\') + "\\", "Steam game", true);
            }
        }
    }

    private static IEnumerable<InstalledApp> ScanEpic()
    {
        var manifests = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(manifests))
        {
            yield break;
        }
        foreach (var file in Directory.EnumerateFiles(manifests, "*.item"))
        {
            string? name = null, location = null;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                if (root.TryGetProperty("DisplayName", out var n))
                {
                    name = n.GetString();
                }
                if (root.TryGetProperty("InstallLocation", out var l))
                {
                    location = l.GetString();
                }
            }
            catch
            {
                continue;
            }
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(location) || !Directory.Exists(location))
            {
                continue;
            }
            yield return new InstalledApp(name, location.Replace('/', '\\').TrimEnd('\\') + "\\", "Epic game", true);
        }
    }

    private static bool ContainsExe(string dir)
    {
        try
        {
            return Directory.EnumerateFiles(dir, "*.exe", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
            }).Any();
        }
        catch
        {
            return false;
        }
    }

    #endregion Game launchers
}
