using ServiceLib.Handler.KillSwitch;

namespace ServiceLib.Tests.Handler;

public class KillSwitchTests
{
    private const string Chrome = @"C:\Apps\Chrome\chrome.exe";
    private const string Telegram = @"C:\Apps\Telegram\Telegram.exe";

    [Test]
    public async Task LocalAddresses_ShouldLeaveOutOnlyTheVpn()
    {
        await KillSwitchRules.GetLocalAddresses(["172.18.0.1/30"]).Should().BeEqualTo(
            "0.0.0.0-172.18.0.0,172.18.0.2-255.255.255.255,::-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff");
        await KillSwitchRules.GetLocalAddresses(["172.18.0.1/30", "fdfe:dcba:9876::1/126"]).Should().BeEqualTo(
            "0.0.0.0-172.18.0.0,172.18.0.2-255.255.255.255,::-fdfe:dcba:9876::,fdfe:dcba:9876::2-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff");
    }

    [Test]
    [Arguments("8.8.8.8", true)]
    [Arguments("1.1.1.1", true)]
    [Arguments("223.255.255.255", true)]
    [Arguments("172.32.0.1", true)]
    [Arguments("127.0.0.1", false)]
    [Arguments("10.1.2.3", false)]
    [Arguments("172.18.0.2", false)]
    [Arguments("192.168.1.1", false)]
    [Arguments("169.254.1.1", false)]
    [Arguments("224.0.0.251", false)]
    [Arguments("255.255.255.255", false)]
    public async Task Internet_ShouldNotContainTheLocalNetwork(string address, bool isBlocked)
    {
        var value = ToNumber(address);
        await KillSwitchRules.Internet.Split(',').Where(t => t.Contains('-')).Select(t => t.Split('-'))
            .Any(t => ToNumber(t[0]) <= value && value <= ToNumber(t[1])).Should().BeEqualTo(isBlocked);

        static uint ToNumber(string text) => text.Split('.').Aggregate(0u, (sum, part) => (sum << 8) + uint.Parse(part));
    }

    [Test]
    public async Task Programs_ShouldComeFromFilesFoldersAndNewVersions()
    {
        using var root = new TempFolder();
        foreach (var file in new[]
        {
            @"Game\game.exe", @"Game\bin\helper.exe", @"Game\readme.txt",
            @"Chat\app-1.0.9001\chat.exe", @"Chat\app-1.0.9002\chat.exe", @"Chat\old-1.0.1\chat.exe", @"Chat\app-1.0.9003\other.exe",
            @"Store\Name.App_2.1.0.0_x64__pub\app.exe", @"Store\Name.App_2.2.0.0_x64__pub\app.exe", @"Store\Name.Apps_2.2.0.0_x64__pub\app.exe",
        })
        {
            root.Create(file);
        }

        var programs = KillSwitchRules.GetPrograms([
            root.Get(@"Game\"), root.Get(@"Chat\app-1.0.9001\chat.exe"), root.Get(@"Store\Name.App_2.1.0.0_x64__pub\app.exe"),
            root.Get(@"Gone\gone.exe"), root.Get(@"Nothing\")]);

        await programs.Select(t => t[(root.Path.Length + 1)..]).Order(StringComparer.Ordinal).Should().BeEquivalentTo([
            @"Chat\app-1.0.9001\chat.exe", @"Chat\app-1.0.9002\chat.exe", @"Game\bin\helper.exe", @"Game\game.exe", @"Gone\gone.exe",
            @"Store\Name.App_2.1.0.0_x64__pub\app.exe", @"Store\Name.App_2.2.0.0_x64__pub\app.exe"]);
    }

    [Test]
    public async Task WindowsAndUtcy_ShouldNeverBeBlocked()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        await KillSwitchRules.GetPrograms([
            Path.Combine(windows, "System32", "svchost.exe"),
            Utils.GetBaseDirectory("UtCY.exe"),
            Path.Combine(Utils.GetBinPath(""), "xray", "xray.exe"),
            "chrome.exe",
        ]).Should().BeEmpty();
    }

    [Test]
    public async Task AppsThatSkipTheVpn_ShouldBeNoticed()
    {
        var tun = new TunModeItem { DirectProcesses = ["chrome", @"C:\Games\"], ProxyProcesses = [Telegram] };
        await KillSwitchRules.IsDirect(Chrome, tun).Should().BeTrue();
        await KillSwitchRules.IsDirect(@"C:\Games\One\one.exe", tun).Should().BeTrue();
        await KillSwitchRules.IsDirect(Telegram, tun).Should().BeFalse();

        tun.AppRuleMode = EAppRuleMode.OnlySelected;
        await KillSwitchRules.IsDirect(Chrome, tun).Should().BeTrue();
        await KillSwitchRules.IsDirect(Telegram, tun).Should().BeFalse();
    }

    /// <summary>
    /// Only reads and builds a rule in memory, nothing is added to the firewall
    /// </summary>
    [Test]
    public async Task Windows_ShouldAcceptTheRule()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        var firewall = new KillSwitchFirewall();
        firewall.IsOn();
        firewall.GetRules();

        var addresses = KillSwitchRules.GetLocalAddresses(["172.18.0.1/30", "fdfe:dcba:9876::1/126"]);
        var rule = KillSwitchFirewall.CreateRule(Chrome, addresses);
        await ((string)rule.ApplicationName).Should().BeEqualTo(Chrome);
        await ((string)rule.LocalAddresses).Split(',').Length.Should().BeEqualTo(4);
        await ((string)rule.RemoteAddresses).Split(',').Length.Should().BeEqualTo(KillSwitchRules.Internet.Split(',').Length);
        await ((int)rule.Action).Should().BeEqualTo(0);
        await ((int)rule.Direction).Should().BeEqualTo(2);
        await ((string)rule.Description).Should().BeEqualTo(addresses);
    }

    [Test]
    public async Task TurningTunOnAndOff_ShouldAddAndRemoveTheRules()
    {
        var pc = new Computer();

        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Waiting);
        await pc.Firewall.Rules.Should().BeEmpty();

        // The rules are there before the VPN is
        pc.Config.TunModeItem.EnableTun = true;
        await (await pc.Update(true)).Should().BeEqualTo(EKillSwitchState.Blocking);
        await pc.Firewall.Rules.Select(t => t.Program).Should().BeEquivalentTo([Chrome, Telegram]);
        pc.IsVpnUp = true;
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Protecting);

        pc.Config.TunModeItem.EnableTun = false;
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Waiting);
        await pc.Firewall.Rules.Should().BeEmpty();
    }

    [Test]
    public async Task SameSettings_ShouldNotTouchTheRules()
    {
        var pc = new Computer { IsVpnUp = true };
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);
        await pc.Update();
        await pc.Firewall.Changes.Should().BeEqualTo(1);

        // One more app is added next to the others, so nothing is open in between
        pc.Config.KillSwitchItem.Apps.Add(@"C:\Apps\New\new.exe");
        await pc.Update();
        await pc.Firewall.Clears.Should().BeEqualTo(0);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(3);

        pc.Config.KillSwitchItem.Apps.Remove(Chrome);
        await pc.Manager.ApplyAsync(pc.Config);
        await pc.Firewall.Rules.Select(t => t.Program).Should().BeEquivalentTo([Telegram, @"C:\Apps\New\new.exe"]);

        pc.Config.TunModeItem.IPv4Address = "172.19.0.1/30";
        await pc.Update();
        await pc.Firewall.Rules.All(t => t.LocalAddresses.StartsWith("0.0.0.0-172.19.0.0,172.19.0.2-")).Should().BeTrue();
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task AfterACrash_AppsStayBlockedUntilTheUserLetsThemThrough()
    {
        var pc = new Computer();
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);

        // Started again without administrator rights: TUN is off, the rules cannot be removed
        var second = new Computer(pc.Firewall) { IsAdministrator = false };
        await (await second.Update(true)).Should().BeEqualTo(EKillSwitchState.Blocking);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);

        // Started again as administrator with TUN off: nobody has let the apps through yet
        var third = new Computer(pc.Firewall);
        await (await third.Update(true)).Should().BeEqualTo(EKillSwitchState.Blocking);
        await (await third.Update()).Should().BeEqualTo(EKillSwitchState.Blocking);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);

        third.Config.TunModeItem.EnableTun = true;
        await third.Update(true);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);
        await pc.Firewall.Clears.Should().BeEqualTo(0);

        // Now it is the user who turns TUN off
        third.Config.TunModeItem.EnableTun = false;
        await (await third.Update(true)).Should().BeEqualTo(EKillSwitchState.Waiting);
        await pc.Firewall.Rules.Should().BeEmpty();
    }

    [Test]
    public async Task AfterACrash_TheUserCanLetTheAppsThrough()
    {
        var pc = new Computer();
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);

        var second = new Computer(pc.Firewall);
        await second.Update(true);
        await (await second.Manager.ReleaseAsync(second.Config)).Should().BeTrue();
        await (await second.Update()).Should().BeEqualTo(EKillSwitchState.Waiting);
        await pc.Firewall.Rules.Should().BeEmpty();
    }

    [Test]
    public async Task SavingThePage_ShouldProtectAgainAfterLettingAppsThrough()
    {
        var pc = new Computer { IsVpnUp = true };
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);
        await pc.Manager.ReleaseAsync(pc.Config);

        await pc.Manager.ApplyAsync(pc.Config);
        await pc.Manager.State.Should().BeEqualTo(EKillSwitchState.Protecting);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task ProgramsThatAreGone_ShouldNotOpenAGapWhileTheVpnIsDown()
    {
        var pc = new Computer();
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);

        pc.Config.KillSwitchItem.Apps.Remove(Chrome);
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Blocking);
        await pc.Firewall.Clears.Should().BeEqualTo(0);

        pc.IsVpnUp = true;
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Protecting);
        await pc.Firewall.Rules.Select(t => t.Program).Should().BeEquivalentTo([Telegram]);
    }

    /// <summary>
    /// Another VPN can use the same address, so the state alone does not tell that rules are left
    /// </summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task TurningItOffWithoutAdministratorRights_ShouldRemoveTheRules(bool isVpnUp)
    {
        var pc = new Computer();
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);

        var second = new Computer(pc.Firewall) { IsAdministrator = false, IsVpnUp = isVpnUp };
        await second.Update(true);
        second.Config.KillSwitchItem.Enabled = false;
        await second.Manager.ApplyAsync(second.Config);
        await pc.Firewall.Rules.Should().BeEmpty();
        await second.Manager.State.Should().BeEqualTo(EKillSwitchState.Off);
    }

    [Test]
    public async Task AddressOfTheServer_ShouldBeFree()
    {
        var pc = new Computer { ServerAddresses = ["198.18.0.1/30", "fdfe:dcba:9876::1/126"] };
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);
        await pc.Firewall.Rules[0].LocalAddresses.Should().BeEqualTo("0.0.0.0-172.18.0.0,172.18.0.2-198.18.0.0,198.18.0.2-255.255.255.255,"
            + "::-fdfe:dcba:9876::,fdfe:dcba:9876::2-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff");

        // Another server: the rules follow when it connects
        pc.ServerAddresses = [];
        await pc.Update(true);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);
        await pc.Firewall.Rules.All(t => t.LocalAddresses == KillSwitchRules.GetLocalAddresses(["172.18.0.1/30"])).Should().BeTrue();
    }

    [Test]
    [Arguments("proxies: []\n", "198.18.0.1/30", "fdfe:dcba:9876::1/126")]
    [Arguments("dns:\n  enable: true\n  fake-ip-range: 28.0.0.1/8\n  nameserver:\n  - 8.8.8.8\nproxies: []\n", "28.0.0.1/8", "fdfe:dcba:9876::1/126")]
    [Arguments("port: 1\ndns:\n    # own range\n\n    fake-ip-range: '10.8.7.6/16'\n    fake-ip-range6: \"fdaa::1/64\"\nrules:\n- MATCH,DIRECT\n", "10.8.7.6/16", "fdaa::1/64")]
    [Arguments("dns: {enable: true, fake-ip-range: 198.19.0.0/16}\ntun: {}\n", "198.19.0.0/16", "fdfe:dcba:9876::1/126")]
    [Arguments("dns:\n  # fake-ip-range: 1.2.3.4/16\n  nameserver: *servers\n  fake-ip-range: 100.64.0.1/16 # own\nother:\n  fake-ip-range: 5.6.7.8/16\n", "100.64.0.1/16", "fdfe:dcba:9876::1/126")]
    [Arguments("dns:\n  fake-ip-range: nonsense\n", "198.18.0.1/30", "fdfe:dcba:9876::1/126")]
    public async Task Mihomo_ShouldUseTheRangeOfItsConfig(string yaml, string address, string address6)
    {
        using var root = new TempFolder();
        root.Create("clash.yaml", yaml);
        var config = new Config { ClashUIItem = new() };
        await (await CoreConfigClashService.GetTunAddresses(config, new() { Address = root.Get("clash.yaml") }))
            .Should().BeEquivalentTo([address, address6]);
    }

    [Test]
    public async Task LettingAppsThrough_ShouldLastUntilTheVpnStartsAgain()
    {
        var pc = new Computer();
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);

        await (await pc.Manager.ReleaseAsync(pc.Config)).Should().BeTrue();
        await pc.Update();
        await pc.Firewall.Rules.Should().BeEmpty();

        await pc.Update(true);
        await pc.Firewall.Rules.Count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task Exit_ShouldRemoveTheRules()
    {
        var pc = new Computer { IsVpnUp = true };
        pc.Config.TunModeItem.EnableTun = true;
        await pc.Update(true);
        await pc.Manager.ReleaseOnExitAsync();
        await pc.Update();
        await pc.Firewall.Rules.Should().BeEmpty();
    }

    [Test]
    public async Task NoProtection_ShouldBeReported()
    {
        var pc = new Computer { IsVpnUp = true };
        pc.Config.TunModeItem.EnableTun = true;
        pc.Firewall.IsTurnedOn = false;
        await (await pc.Update(true)).Should().BeEqualTo(EKillSwitchState.Failed);

        pc.Firewall.IsTurnedOn = true;
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Protecting);

        pc.Firewall.IsBroken = true;
        await (await pc.Update()).Should().BeEqualTo(EKillSwitchState.Failed);
    }

    private sealed class Computer
    {
        public Computer(FakeFirewall? firewall = null)
        {
            Firewall = firewall ?? new();
            Manager = new(Firewall, () => IsAdministrator, _ => IsVpnUp, _ => Task.FromResult(ServerAddresses), () =>
            {
                Firewall.Clear();
                return Task.FromResult(true);
            });
        }

        public FakeFirewall Firewall { get; }
        public KillSwitchManager Manager { get; }
        public bool IsAdministrator { get; set; } = true;
        public bool IsVpnUp { get; set; }
        public List<string> ServerAddresses { get; set; } = [];

        public Config Config { get; } = new()
        {
            TunModeItem = new(),
            KillSwitchItem = new() { Enabled = true, Apps = [Chrome, Telegram] },
        };

        public Task<EKillSwitchState> Update(bool isConnecting = false) => Manager.UpdateAsync(Config, isConnecting);
    }

    private sealed class FakeFirewall : IKillSwitchFirewall
    {
        public List<KillSwitchRule> Rules { get; } = [];
        public int Changes { get; private set; }
        public int Clears { get; private set; }
        public bool IsTurnedOn { get; set; } = true;
        public bool IsBroken { get; set; }

        public bool IsOn() => IsTurnedOn;

        public List<KillSwitchRule> GetRules() => IsBroken ? throw new InvalidOperationException() : [.. Rules];

        public void Add(IEnumerable<string> programs, string localAddresses)
        {
            var added = programs.Select(t => new KillSwitchRule(t, localAddresses)).ToList();
            Rules.AddRange(added);
            Changes += added.Count > 0 ? 1 : 0;
        }

        public void Clear()
        {
            Rules.Clear();
            Clears++;
        }
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"utcy-{Guid.NewGuid():N}");

        public string Get(string name) => System.IO.Path.Combine(Path, name);

        public void Create(string name, string text = "")
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Get(name))!);
            File.WriteAllText(Get(name), text);
        }

        public void Dispose() => Directory.Delete(Path, true);
    }
}
