using System.Formats.Tar;
using System.IO.Compression;

namespace ServiceLib.Handler;

/// <summary>
/// Installs a downloaded core. The new files are unpacked into a temporary folder and tried there while the
/// old core keeps running. Only then the files are swapped, and the old ones come back if anything fails.
/// </summary>
public static partial class CoreInstallHandler
{
    private static readonly string _tag = nameof(CoreInstallHandler);
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

    [GeneratedRegex(@"v?(?<version>\d+\.\d+\.\d+(?:-[0-9a-zA-Z.-]+)?(?:\+[0-9a-zA-Z.-]+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex SemVerRegex();

    /// <summary>
    /// Unpacks the core and tries it. Nothing that is installed changes.
    /// </summary>
    /// <param name="package">The downloaded archive, deleted afterwards</param>
    /// <param name="configInUse">The configuration the core runs with now, if it is running</param>
    public static async Task<(PreparedCore? Core, string Error)> Prepare(UpdatePackage package, string? configInUse)
    {
        var folder = Utils.GetTempPath(Utils.GetGuid());
        try
        {
            Directory.CreateDirectory(folder);
            await Task.Run(() => Unpack(package, folder));

            var coreInfo = CoreInfoManager.Instance.GetCoreInfo(package.CoreType)!;
            var exeName = coreInfo.CoreExes?.Select(Utils.GetExeName).FirstOrDefault(t => File.Exists(Path.Combine(folder, t)))
                ?? throw new FileNotFoundException(ResUI.MsgUpdateDamaged);
            var exe = Path.Combine(folder, exeName);
            if (Utils.IsNonWindows())
            {
                await Utils.SetLinuxChmod(exe);
            }

            var version = await GetVersion(exe, coreInfo) ?? throw new InvalidOperationException(ResUI.MsgUpdateCoreNoStart);
            if (configInUse != null && File.Exists(configInUse)
                && await GetConfigError(exe, coreInfo, configInUse) is { } error)
            {
                // Not a reason to refuse when the installed core cannot read this configuration either
                var installed = CoreInfoManager.Instance.GetCoreExecFile(coreInfo, out _);
                if (installed.IsNotEmpty() && await GetConfigError(installed, coreInfo, configInUse) == null)
                {
                    throw new InvalidOperationException(string.Format(ResUI.MsgUpdateCoreConfig, error));
                }
            }
            return (new PreparedCore(package.CoreType, version, folder, exeName), string.Empty);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            DeleteFolder(folder);
            return (null, FileReplacer.GetReason(ex));
        }
        finally
        {
            FileReplacer.TryDelete(package.FileName);
        }
    }

    /// <summary>
    /// Swaps the files. Returns an error when the previous version was put back.
    /// </summary>
    public static async Task<string?> Install(PreparedCore core)
    {
        var replacer = new FileReplacer();
        try
        {
            var coreInfo = CoreInfoManager.Instance.GetCoreInfo(core.CoreType)!;
            var target = Utils.GetBinPath("", core.CoreType.ToString());
            FileReplacer.CleanUp(target);

            foreach (var file in Directory.GetFiles(core.Folder))
            {
                await replacer.Replace(file, Path.Combine(target, Path.GetFileName(file)));
            }

            // The app starts the first name of the list it finds, so an old exe with another name must not stay before the new one
            var names = coreInfo.CoreExes!.Select(Utils.GetExeName).ToList();
            foreach (var other in names.TakeWhile(t => t != core.ExeName).Select(t => Path.Combine(target, t)).Where(File.Exists))
            {
                await replacer.Remove(other);
            }

            var installed = CoreInfoManager.Instance.GetCoreExecFile(coreInfo, out _);
            var version = await GetVersion(installed, coreInfo);
            if (version is null || !version.Equals(core.Version))
            {
                throw new InvalidOperationException(ResUI.MsgUpdateCoreNoStart);
            }
            replacer.Finish();

            // An old exe after the new one in the list is only a waste of space
            foreach (var other in names.SkipWhile(t => t != core.ExeName).Skip(1)
                .Where(t => t.StartsWith(core.CoreType.ToString(), StringComparison.OrdinalIgnoreCase)))
            {
                FileReplacer.TryDelete(Path.Combine(target, other));
            }
            return null;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            replacer.Rollback();
            return FileReplacer.GetReason(ex);
        }
        finally
        {
            DeleteFolder(core.Folder);
        }
    }

    /// <summary>
    /// The version a core reports, or null when it does not start.
    /// </summary>
    public static async Task<SemanticVersion?> GetVersion(string exe, CoreInfo coreInfo, CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_runTimeout);
        var output = await Utils.GetCliWrapOutput(exe, coreInfo.VersionArg, cts.Token);
        var match = SemVerRegex().Match(output ?? "");
        return match.Success ? new SemanticVersion(match.Groups["version"].Value) : null;
    }

    /// <summary>
    /// Lets a core check a configuration without running it. Returns the reason when it refuses.
    /// </summary>
    private static async Task<string?> GetConfigError(string exe, CoreInfo coreInfo, string configPath)
    {
        string[]? args = coreInfo.CoreType switch
        {
            ECoreType.Xray => ["run", "-test", "-c", configPath],
            ECoreType.sing_box => ["check", "-c", configPath, "--disable-color"],
            ECoreType.mihomo => ["-t", "-f", configPath, "-d", Utils.GetBinPath("")],
            _ => null,
        };
        if (args == null)
        {
            return null;
        }

        var startInfo = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = Utils.GetBinConfigPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var (key, value) in coreInfo.Environment)
        {
            startInfo.Environment[key] = value;
        }

        using var process = Process.Start(startInfo);
        if (process == null)
        {
            return ResUI.MsgUpdateCoreNoStart;
        }
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(_runTimeout);
        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Too slow to tell, the version check has passed
            process.Kill(true);
            return null;
        }
        if (process.ExitCode == 0)
        {
            return null;
        }
        var text = $"{await output}\n{await errors}";
        return text.Split('\n').Select(t => t.Trim()).LastOrDefault(t => t.Length > 0) ?? $"exit code {process.ExitCode}";
    }

    private static void Unpack(UpdatePackage package, string folder)
    {
        var fileName = package.FileName;
        if (fileName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
        {
            using var file = File.OpenRead(fileName);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            TarFile.ExtractToDirectory(gzip, folder, true);
            foreach (var subFolder in new DirectoryInfo(folder).GetDirectories())
            {
                foreach (var entry in subFolder.GetFiles("*", SearchOption.AllDirectories))
                {
                    entry.MoveTo(Path.Combine(folder, entry.Name), true);
                }
                subFolder.Delete(true);
            }
        }
        else if (fileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            using var file = File.OpenRead(fileName);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var target = File.Create(Path.Combine(folder, package.CoreType.ToString().ToLowerInvariant()));
            gzip.CopyTo(target);
        }
        else
        {
            using var archive = ZipFile.OpenRead(fileName);
            foreach (var entry in archive.Entries)
            {
                // The rule files have their own update
                if (entry.Length > 0 && !entry.Name.Contains("geo"))
                {
                    entry.ExtractToFile(Path.Combine(folder, entry.Name), true);
                }
            }
        }
    }

    private static void DeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }
}
