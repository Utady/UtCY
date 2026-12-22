using ServiceLib.Tests.CoreConfig.Singbox;

namespace ServiceLib.Tests.CoreConfig;

/// <summary>
/// ByPass: "selected apps skip the VPN" and "only selected apps use the VPN"
/// </summary>
public class AppRuleTests
{
    private const string UserRules = """
        [
          {"Id":"1","OutboundTag":"block","Domain":["domain:ads.example"],"Enabled":true},
          {"Id":"2","OutboundTag":"direct","Process":["own.exe"],"Enabled":true},
          {"Id":"3","OutboundTag":"direct","Domain":["domain:local.example"],"Enabled":true}
        ]
        """;

    private static string Self => Path.GetFileName(Utils.GetExePath());

    private static Config CreateConfig(ECoreType coreType, EAppRuleMode mode, bool tun, params string[] apps)
    {
        var config = CoreConfigTestFactory.CreateConfig(coreType);
        config.TunModeItem.EnableTun = tun;
        config.TunModeItem.AppRuleMode = mode;
        if (mode == EAppRuleMode.OnlySelected)
        {
            config.TunModeItem.ProxyProcesses = [.. apps];
            // The list of the other mode must never have an effect
            config.TunModeItem.DirectProcesses = ["other-mode.exe"];
        }
        else
        {
            config.TunModeItem.DirectProcesses = [.. apps];
            config.TunModeItem.ProxyProcesses = ["other-mode.exe"];
        }
        return config;
    }

    private static async Task<string> Generate(Config config, ECoreType coreType, bool? contextTun = null, string? dump = null)
    {
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var context = CoreConfigTestFactory.CreateContext(config, CoreConfigTestFactory.CreateSocksNode(coreType), coreType);
        context = context with
        {
            IsTunEnabled = contextTun ?? config.TunModeItem.EnableTun,
            RoutingItem = new RoutingItem { Id = "r1", Remarks = "r1", RuleSet = UserRules },
        };
        var result = coreType == ECoreType.sing_box
            ? new CoreConfigSingboxService(context).GenerateClientConfigContent()
            : new CoreConfigV2rayService(context).GenerateClientConfigContent();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        var json = result.Data!.ToString()!;

        var dumpDir = Environment.GetEnvironmentVariable("UTCY_TEST_DUMP");
        if (dump != null && !string.IsNullOrEmpty(dumpDir))
        {
            await File.WriteAllTextAsync(Path.Combine(dumpDir, dump + ".json"), json);
        }
        await json.Contains("other-mode").Should().BeFalse();
        return json;
    }

    [Test]
    [Arguments(ECoreType.Xray, true)]
    [Arguments(ECoreType.Xray, false)]
    [Arguments(ECoreType.sing_box, true)]
    [Arguments(ECoreType.sing_box, false)]
    public async Task OnlySelected_WithoutApps_ShouldChangeNothing(ECoreType coreType, bool tun)
    {
        var plain = await Generate(CreateConfig(coreType, EAppRuleMode.Bypass, tun), coreType);
        var empty = await Generate(CreateConfig(coreType, EAppRuleMode.OnlySelected, tun, "  "), coreType);
        await WithoutPort(empty).Should().BeEqualTo(WithoutPort(plain));

        // The port of the statistics depends on state that is shared with tests running at the same time
        static string WithoutPort(string json)
        {
            return System.Text.RegularExpressions.Regex.Replace(json, @"127\.0\.0\.1:\d+", "local");
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Singbox_Bypass_ShouldAlsoWorkWithoutTun(bool tun)
    {
        var json = await Generate(CreateConfig(ECoreType.sing_box, EAppRuleMode.Bypass, tun, "Picked.exe"), ECoreType.sing_box, dump: $"sbox-bypass-{tun}");
        var rules = JsonUtils.Deserialize<SingboxConfig>(json)!.route.rules;

        var direct = rules.FindIndex(r => r.process_path_regex?.Count == 1 && r.outbound == Global.DirectTag);
        var block = rules.FindIndex(r => r.domain_suffix?.Contains("ads.example") == true);
        await direct.Should().BeGreaterThanOrEqualTo(0);
        await direct.Should().BeLessThan(block);
        await rules.Any(r => r.process_path_regex != null && r.action == "hijack-dns").Should().BeEqualTo(tun);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Singbox_OnlySelected_ShouldSendTheRestDirect(bool tun)
    {
        var json = await Generate(CreateConfig(ECoreType.sing_box, EAppRuleMode.OnlySelected, tun, "Picked.exe"), ECoreType.sing_box, dump: $"sbox-only-{tun}");
        var cfg = JsonUtils.Deserialize<SingboxConfig>(json)!;
        var rules = cfg.route.rules;

        var logical = rules.Where(r => r.type == "logical" && r.outbound == Global.DirectTag).ToList();
        await logical.Count.Should().BeEqualTo(tun ? 2 : 1);
        foreach (var rule in logical)
        {
            await rule.mode.Should().BeEqualTo("and");
            await rule.rules![1].invert.Should().BeEqualTo(true);
            // The chosen app and this program itself
            await rule.rules[1].process_path_regex!.Count.Should().BeEqualTo(2);
        }
        await logical.Any(r => r.rules![0].inbound?.Contains("tun") == true).Should().BeEqualTo(tun);

        var first = rules.IndexOf(logical[0]);
        await first.Should().BeLessThan(rules.FindIndex(r => r.domain_suffix?.Contains("ads.example") == true));
        if (tun)
        {
            // Name lookups are answered before the apps are told apart
            await rules.FindIndex(r => r.action == "hijack-dns" && r.port?.Contains(53) == true && r.process_path_regex == null)
                .Should().BeLessThan(first);
        }
        await (cfg.dns?.rules?.Any(r => r.process_path_regex != null) == true).Should().BeFalse();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Xray_Bypass_ShouldComeBeforeUserRules(bool tun)
    {
        var json = await Generate(CreateConfig(ECoreType.Xray, EAppRuleMode.Bypass, tun, "Picked.exe", @"C:\Games\Foo\"), ECoreType.Xray, dump: $"xray-bypass-{tun}");
        var rules = JsonUtils.Deserialize<V2rayConfig>(json)!.routing.rules;

        var direct = rules.FindIndex(r => r.process?.Contains("Picked.exe") == true);
        await rules[direct].outboundTag.Should().BeEqualTo(Global.DirectTag);
        await string.Join("|", rules[direct].process!).Should().BeEqualTo("Picked.exe|picked.exe|PICKED.EXE|C:/Games/Foo/");
        await direct.Should().BeLessThan(rules.FindIndex(r => r.domain?.Contains("domain:ads.example") == true));
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, false)]
    [Arguments(false, true)]
    public async Task Xray_OnlySelected_ShouldSendTheRestDirect(bool tun, bool lan)
    {
        var config = CreateConfig(ECoreType.Xray, EAppRuleMode.OnlySelected, tun, "Picked.exe");
        config.Inbound.First().AllowLANConn = lan;
        var json = await Generate(config, ECoreType.Xray, dump: $"xray-only-{tun}-{lan}");
        var rules = JsonUtils.Deserialize<V2rayConfig>(json)!.routing.rules;

        // User rules only count for the selected apps, unless the rule names an app itself
        var block = rules.FindIndex(r => r.domain?.Contains("domain:ads.example") == true);
        await rules[block].process!.Should().Contain("Picked.exe");
        await rules[block].process!.Should().Contain(Self);
        await rules.Single(r => r.process?.Contains("own.exe") == true && r.process.Count == 1).outboundTag.Should().BeEqualTo(Global.DirectTag);

        var proxy = rules.FindIndex(r => r.outboundTag == Global.ProxyTag && r.process?.Contains("Picked.exe") == true);
        var local = rules.FindIndex(r => r.outboundTag == Global.DirectTag && r.source?.Contains("127.0.0.1") == true);
        await block.Should().BeLessThan(proxy);
        await proxy.Should().BeLessThan(local);
        await rules.Exists(r => r.outboundTag == Global.DirectTag && r.process == null && r.network != null && r.inboundTag?.Contains("tun") == true)
            .Should().BeEqualTo(tun);

        // Other devices keep the rules as they were
        var original = rules.FindLastIndex(r => r.domain?.Contains("domain:ads.example") == true && r.process == null);
        await (original > local).Should().BeEqualTo(lan);
    }

    [Test]
    public async Task Xray_ShouldGetTheSpellingOfTheRealFile()
    {
        var folder = Path.Combine(Path.GetTempPath(), "UtCY Spelling Test");
        Directory.CreateDirectory(folder);
        try
        {
            var file = Path.Combine(folder, "MyGame.exe");
            await File.WriteAllTextAsync(file, "x");
            var real = TunDirectProcessUtils.GetDiskSpelling(file).Replace('\\', '/');
            await real.Should().EndWith("/UtCY Spelling Test/MyGame.exe");

            await TunDirectProcessUtils.ToXrayProcess([file.ToLowerInvariant()]).Should().Contain(real);
            await TunDirectProcessUtils.ToXrayProcess([folder.ToUpperInvariant() + @"\"]).Should()
                .Contain(real[..(real.LastIndexOf('/') + 1)]);
            await TunDirectProcessUtils.ToXrayProcess(["telegram.exe"]).Should().Contain("Telegram.exe");

            // This test program is running, so its real name is found from any spelling
            var self = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
            await TunDirectProcessUtils.ToXrayProcess([self.ToUpperInvariant() + ".exe"]).Should().Contain(self + ".exe");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public async Task OnlySelected_BehindTunCore_ShouldTrustTheTunCore()
    {
        // The TUN core has already sent the other apps out directly, what it forwards is meant for the proxy
        var config = CreateConfig(ECoreType.Xray, EAppRuleMode.OnlySelected, true, "Picked.exe");
        var rules = JsonUtils.Deserialize<V2rayConfig>(await Generate(config, ECoreType.Xray, contextTun: false))!.routing.rules;
        var proxy = rules.Single(r => r.outboundTag == Global.ProxyTag && r.process != null);
        await proxy.process!.Should().Contain(Utils.GetExeName("sing-box"));
    }
}
