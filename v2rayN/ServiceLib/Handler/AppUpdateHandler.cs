namespace ServiceLib.Handler;

/// <summary>
/// A release has two installers. The full one brings everything, the small one leaves out .NET and the cores,
/// which are most of the size and stay the same from one version to the next.
/// </summary>
public static class AppUpdateHandler
{
    private const string FullInstaller = "UtCY-Setup-x64.exe";
    private const string SmallInstaller = "UtCY-Update-x64.exe";

    /// <summary>
    /// Written by the full installer, it names the .NET files that came with it
    /// </summary>
    private const string RuntimeIdFile = "runtime.id";

    private static readonly List<ECoreType> _cores = [ECoreType.Xray, ECoreType.sing_box, ECoreType.mihomo];

    /// <summary>
    /// The address of the small installer when everything it leaves out is here, otherwise the one of the full installer.
    /// </summary>
    /// <param name="getText">Reads a small text file of the release, null when there is none</param>
    public static async Task<string> PickInstaller(string fullUrl, Func<string, Task<string?>> getText)
    {
        if (!fullUrl.EndsWith(FullInstaller, StringComparison.Ordinal))
        {
            return fullUrl;
        }
        var runtimeId = ReadRuntimeId();
        if (runtimeId.IsNullOrEmpty() || !HasCores())
        {
            return fullUrl;
        }
        var smallUrl = fullUrl[..^FullInstaller.Length] + SmallInstaller;
        return NeedsRuntime(await getText($"{smallUrl}.sha256"), runtimeId) ? smallUrl : fullUrl;
    }

    /// <summary>
    /// The second line of the hash file tells which .NET files the small installer was built for.
    /// </summary>
    public static bool NeedsRuntime(string? hashFile, string runtimeId)
    {
        return (hashFile ?? "").Split('\n').Any(t => t.Trim() == $"runtime {runtimeId}");
    }

    /// <summary>
    /// Deletes what an update has left behind, such as the installer that was used and files that were still open.
    /// </summary>
    /// <param name="before">Newer files may belong to a download that is running</param>
    public static void CleanUp(DateTime before)
    {
        FileUtils.DeleteLeftovers(Utils.GetTempPath(), before);
        foreach (var core in _cores)
        {
            FileReplacer.CleanUp(Utils.GetBinPath("", core.ToString()));
        }
    }

    private static string? ReadRuntimeId()
    {
        try
        {
            var file = Utils.GetBaseDirectory(RuntimeIdFile);
            return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool HasCores()
    {
        return _cores.All(t => CoreInfoManager.Instance.GetCoreExecFile(CoreInfoManager.Instance.GetCoreInfo(t), out _).IsNotEmpty());
    }
}
