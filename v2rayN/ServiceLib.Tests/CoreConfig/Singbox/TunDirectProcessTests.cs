namespace ServiceLib.Tests.CoreConfig.Singbox;

public class TunDirectProcessTests
{
    [Test]
    public async Task Normalize_ShouldReduceStoreAppPathsToExeName()
    {
        const string meld = @"C:\Program Files\WindowsApps\MeldStudioInc.MeldStudio_0.10.9.6_x64__p4ys3j8y0dd7r\MeldStudio.exe";
        var list = TunDirectProcessUtils.Normalize([
            meld,
            meld.Replace("0.10.9.6", "0.11.0.0"),
            @"D:\WindowsApps\Some.Game_1.2.3.0_x64__abc123\bin\win64\game.exe",
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Tools\WindowsApps\tool.exe",
            @"D:\Games\Foo\",
        ]);

        // Both Meld versions collapse into one entry; ordinary paths and folders stay as they are
        await string.Join("|", list).Should().BeEqualTo(
            @"MeldStudio.exe|game.exe|C:\Program Files\Google\Chrome\Application\chrome.exe|C:\Tools\WindowsApps\tool.exe|D:\Games\Foo\");

        // The rule built from the old path still matches after an update
        var regex = TunDirectProcessUtils.ToSingboxRegex([meld]).Single();
        var updated = meld.Replace("0.10.9.6", "1.0.0.0");
        await System.Text.RegularExpressions.Regex.IsMatch(updated, regex).Should().BeTrue();
    }

    [Test]
    public async Task ToSingboxRegex_ShouldBuildNameFileAndFolderPatterns()
    {
        var folder = Path.Combine(Path.GetTempPath(), "v2rayn-direct-test (x86)");
        Directory.CreateDirectory(folder);
        try
        {
            var regex = TunDirectProcessUtils.ToSingboxRegex([
                "Game.exe",
                "\"C:\\Program Files\\My App\\app.exe\"",
                folder,
                "  ",
                "game.exe",
            ]);

            await regex.Count.Should().BeEqualTo(3);
            await regex[0].Should().BeEqualTo(@"(?i)(^|[\\/])Game(\.exe)?$");
            await regex[1].Should().BeEqualTo(@"(?i)^C:\\Program Files\\My App\\app\.exe$");
            await regex[2].Should().EndWith(@"v2rayn-direct-test \(x86\)\\");
        }
        finally
        {
            Directory.Delete(folder);
        }
    }

    [Test]
    public async Task TunConfig_ShouldRouteDirectProcessesBeforeSniffAndUseDirectDns()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.sing_box);
        config.TunModeItem.EnableTun = true;
        config.TunModeItem.DirectProcesses = ["game.exe", @"C:\Games\Foo\foo.exe", @"C:\Games\Bar\"];
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateSocksNode(ECoreType.sing_box);
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.sing_box);

        var result = new CoreConfigSingboxService(context).GenerateClientConfigContent();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");

        var json = result.Data!.ToString()!;
        var dumpPath = Environment.GetEnvironmentVariable("V2RAYN_DIRECT_TEST_DUMP");
        if (!string.IsNullOrEmpty(dumpPath))
        {
            File.WriteAllText(dumpPath, json);
        }

        var cfg = JsonUtils.Deserialize<SingboxConfig>(json)!;
        var rules = cfg.route.rules;
        var directIdx = rules.FindIndex(r => r.outbound == Global.DirectTag && r.process_path_regex?.Count == 3);
        var sniffIdx = rules.FindIndex(r => r.action == "sniff");
        var hijackIdx = rules.FindIndex(r => r.action == "hijack-dns" && r.process_path_regex?.Count == 3);

        await directIdx.Should().BeGreaterThanOrEqualTo(0);
        await hijackIdx.Should().BeLessThan(directIdx);
        if (sniffIdx >= 0)
        {
            await directIdx.Should().BeLessThan(sniffIdx);
        }
        await cfg.dns!.rules!.Should().Contain(r =>
            r.server == Global.SingboxDirectDNSTag && r.process_path_regex != null && r.process_path_regex.Count == 3);
    }
}
