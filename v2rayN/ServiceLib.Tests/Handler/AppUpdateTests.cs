namespace ServiceLib.Tests.Handler;

[NotInParallel]
public class AppUpdateTests
{
    private const string Id = "10.0.12-0123456789ab";
    private const string Base = "https://example.test/releases/download/1.0.8/";
    private const string Full = Base + "UtCY-Setup-x64.exe";
    private const string Small = Base + "UtCY-Update-x64.exe";
    private static readonly string _hashFile = $"{new string('a', 64)}  UtCY-Update-x64.exe\r\nruntime {Id}\r\n";

    [Test]
    public async Task SmallInstaller_ShouldBeUsedWhenEverythingElseIsHere()
    {
        using var folder = new InstalledFolder(Id);
        await (await Pick(_hashFile)).Should().BeEqualTo(Small);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("runtime 10.0.13-0123456789ab")]
    [Arguments("runtime 10.0.12-0123456789abc")]
    [Arguments("10.0.12-0123456789ab")]
    public async Task OtherRuntimeOrOldRelease_ShouldUseTheFullInstaller(string? hashFile)
    {
        using var folder = new InstalledFolder(Id);
        await (await Pick(hashFile)).Should().BeEqualTo(Full);
    }

    [Test]
    public async Task MissingCoreOrRuntime_ShouldUseTheFullInstaller()
    {
        using (new InstalledFolder(Id, "sing_box"))
        {
            await (await Pick(_hashFile)).Should().BeEqualTo(Full);
        }
        using (new InstalledFolder(null))
        {
            await (await Pick(_hashFile)).Should().BeEqualTo(Full);
        }
    }

    [Test]
    public async Task OtherFiles_ShouldKeepTheirAddress()
    {
        using var folder = new InstalledFolder(Id);
        const string url = Base + "v2rayN-linux-64.zip";
        await (await AppUpdateHandler.PickInstaller(url, _ => Task.FromResult<string?>(_hashFile))).Should().BeEqualTo(url);
    }

    [Test]
    public async Task Leftovers_ShouldGoAndNewFilesShouldStay()
    {
        var folder = Directory.CreateTempSubdirectory("utcy-left").FullName;
        try
        {
            var start = DateTime.Now.AddMinutes(-5);
            var oldFile = Path.Combine(folder, "UtCY-Setup.exe");
            var oldFolder = Path.Combine(folder, "unpacked");
            var newFile = Path.Combine(folder, "running.download");
            var openFile = Path.Combine(folder, "open.exe");
            Directory.CreateDirectory(oldFolder);
            await File.WriteAllTextAsync(Path.Combine(oldFolder, "a.txt"), "a");
            foreach (var file in new[] { oldFile, newFile, openFile })
            {
                await File.WriteAllTextAsync(file, "x");
            }
            foreach (var file in new[] { oldFile, openFile })
            {
                File.SetCreationTime(file, start.AddHours(-1));
                File.SetLastWriteTime(file, start.AddHours(-1));
            }
            Directory.SetCreationTime(oldFolder, start.AddHours(-1));
            Directory.SetLastWriteTime(oldFolder, start.AddHours(-1));

            using (File.Open(openFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                FileUtils.DeleteLeftovers(folder, start);
            }

            await File.Exists(oldFile).Should().BeFalse();
            await Directory.Exists(oldFolder).Should().BeFalse();
            await File.Exists(newFile).Should().BeTrue();
            if (OperatingSystem.IsWindows())
            {
                await File.Exists(openFile).Should().BeTrue();
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static Task<string> Pick(string? hashFile)
    {
        return AppUpdateHandler.PickInstaller(Full, url => Task.FromResult(url == $"{Small}.sha256" ? hashFile : null));
    }

    /// <summary>
    /// Puts the files of an installation next to the tests and takes them away again.
    /// </summary>
    private sealed class InstalledFolder : IDisposable
    {
        private readonly List<string> _files = [];

        public InstalledFolder(string? runtimeId, string? missingCore = null)
        {
            if (runtimeId != null)
            {
                Add(Utils.GetBaseDirectory("runtime.id"), runtimeId);
            }
            foreach (var core in new[] { ECoreType.Xray, ECoreType.sing_box, ECoreType.mihomo }.Where(t => t.ToString() != missingCore))
            {
                var name = CoreInfoManager.Instance.GetCoreInfo(core)!.CoreExes!.Last();
                Add(Utils.GetBinPath(Utils.GetExeName(name), core.ToString()), "x");
            }
        }

        private void Add(string file, string text)
        {
            if (!File.Exists(file))
            {
                File.WriteAllText(file, text);
                _files.Add(file);
            }
        }

        public void Dispose()
        {
            _files.ForEach(File.Delete);
        }
    }
}
