namespace ServiceLib.Tests.CoreConfig;

/// <summary>
/// ByPass: an app can have a server of its own
/// </summary>
public class AppRouteTests
{
    private const string UserRules = """
        [
          {"Id":"1","OutboundTag":"block","Domain":["domain:ads.example"],"Enabled":true},
          {"Id":"2","OutboundTag":"proxy","Port":"0-65535","Enabled":true}
        ]
        """;

    private static readonly SemaphoreSlim _tables = new(1, 1);

    private static async Task<ProfileItem> AddServer(string name, int port, string subId = "", string network = "raw", EConfigType type = EConfigType.SOCKS)
    {
        await _tables.WaitAsync();
        try
        {
            SQLiteHelper.Instance.CreateTable<ProfileItem>();
            SQLiteHelper.Instance.CreateTable<RoutingItem>();
            SQLiteHelper.Instance.CreateTable<DNSItem>();
            SQLiteHelper.Instance.CreateTable<FullConfigTemplateItem>();
            SQLiteHelper.Instance.CreateTable<SubItem>();
        }
        finally
        {
            _tables.Release();
        }
        var server = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, $"{name}-{Guid.NewGuid():N}", name);
        server.ConfigType = type;
        server.CoreType = null;
        server.Port = port;
        server.Subid = subId;
        server.Network = network;
        server.Username = string.Empty;
        server.Password = type == EConfigType.SOCKS ? string.Empty : Guid.NewGuid().ToString();
        if (type == EConfigType.VLESS)
        {
            server.SetProtocolExtra(server.GetProtocolExtra() with { VlessEncryption = Global.None });
        }
        if (type == EConfigType.TUIC)
        {
            server.Username = Guid.NewGuid().ToString();
            server.StreamSecurity = Global.StreamSecurity;
            server.Sni = "example.com";
        }
        await SQLiteHelper.Instance.ReplaceAsync(server);
        return server;
    }

    private static AppRouteItem Route(string entry, ProfileItem? server, EAppRuleMode mode = EAppRuleMode.Bypass)
    {
        var route = server == null ? new AppRouteItem() : AppRouteHandler.CreateRoute(server);
        route.Entry = entry;
        route.Mode = mode;
        return route;
    }

    private static Config CreateConfig(EAppRuleMode mode, bool tun, List<string> apps, params AppRouteItem[] routes)
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        config.TunModeItem.EnableTun = tun;
        config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedChange;
        config.KcpItem.Mtu = 1350;
        config.KcpItem.Tti = 50;
        config.KcpItem.CwndMultiplier = 1;
        config.KcpItem.MaxSendingWindow = 2097152;
        config.TunModeItem.AppRuleMode = mode;
        config.TunModeItem.DirectProcesses = mode == EAppRuleMode.Bypass ? apps : ["other-mode.exe"];
        config.TunModeItem.ProxyProcesses = mode == EAppRuleMode.OnlySelected ? apps : ["other-mode.exe"];
        config.TunModeItem.AppRoutes = [.. routes];
        return config;
    }

    private static async Task<(V2rayConfig Xray, SingboxConfig? Front, List<string> Warnings)> Generate(Config config, ProfileItem main, string? dump = null)
    {
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var all = await CoreConfigContextBuilder.BuildAll(config, main);
        await all.Success.Should().BeTrue();
        var routing = new RoutingItem { Id = "r1", Remarks = "r1", RuleSet = UserRules };

        var result = new CoreConfigV2rayService(all.MainResult.Context with { RoutingItem = routing }).GenerateClientConfigContent();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        var xray = result.Data!.ToString()!;
        string? front = null;
        if (all.PreSocksResult != null)
        {
            result = new CoreConfigSingboxService(all.PreSocksResult.Context with { RoutingItem = routing }).GenerateClientConfigContent();
            await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
            front = result.Data!.ToString()!;
        }

        var dumpDir = Environment.GetEnvironmentVariable("UTCY_TEST_DUMP");
        if (dump != null && !string.IsNullOrEmpty(dumpDir))
        {
            await File.WriteAllTextAsync(Path.Combine(dumpDir, $"route-xray-{dump}.json"), xray);
            if (front != null)
            {
                await File.WriteAllTextAsync(Path.Combine(dumpDir, $"route-sbox-{dump}.json"), front);
            }
        }
        await (xray + front).Contains("other-mode").Should().BeFalse();
        return (JsonUtils.Deserialize<V2rayConfig>(xray)!, front == null ? null : JsonUtils.Deserialize<SingboxConfig>(front), all.CombinedValidatorResult.Warnings);
    }

    /// <summary>The outbound of the first rule that matches the app for a public address</summary>
    private static string? Outbound(SingboxConfig config, string path)
    {
        return config.route.rules.First(r => r.outbound != null && r.ip_is_private == null
            && r.inbound?.Contains(Global.TunTag) != false
            && r.process_path_regex?.Any(t => System.Text.RegularExpressions.Regex.IsMatch(path, t)) == true).outbound;
    }

    private static string? Outbound(V2rayConfig config, string path)
    {
        path = path.Replace('\\', '/');
        return config.routing.rules.First(r => r.ip == null && r.inboundTag?.Contains("socks") != false && r.process?.Any(t =>
            t.EndsWith('/') ? path.StartsWith(t) : t.Contains('/') ? path == t : path.EndsWith("/" + t)) == true).outboundTag;
    }

    private static string Tag(ProfileItem server)
    {
        return $"{server.IndexId}-{Global.ProxyTag}-{server.Remarks}";
    }

    [Test]
    [Arguments(EAppRuleMode.Bypass, true)]
    [Arguments(EAppRuleMode.Bypass, false)]
    [Arguments(EAppRuleMode.OnlySelected, true)]
    [Arguments(EAppRuleMode.OnlySelected, false)]
    public async Task EachApp_ShouldUseItsOwnServer(EAppRuleMode mode, bool tun)
    {
        // The same name twice, as in many subscriptions
        var main = await AddServer("main", 26800);
        var first = await AddServer("Germany", 26801, "sub-a");
        var second = await AddServer("Germany", 26802, "sub-b");
        List<string> apps = mode == EAppRuleMode.Bypass ? ["game.exe"] : ["curl.exe", "python.exe", "game.exe"];
        var config = CreateConfig(mode, tun, apps, Route("curl.exe", first, mode), Route("python.exe", second, mode));

        var (xray, front, warnings) = await Generate(config, main, $"{mode}-{tun}");
        await warnings.Should().BeEmpty();
        await (front != null).Should().BeEqualTo(tun);

        await Outbound(xray, @"C:\a\curl.exe").Should().BeEqualTo(Tag(first));
        await Outbound(xray, @"C:\a\python.exe").Should().BeEqualTo(Tag(second));
        await xray.outbounds.Any(t => t.tag == Tag(first)).Should().BeTrue();
        await xray.outbounds.Any(t => t.tag == Tag(second)).Should().BeTrue();
        if (front != null)
        {
            await Outbound(front, @"C:\a\curl.exe").Should().BeEqualTo(Tag(first));
            await Outbound(front, @"C:\a\python.exe").Should().BeEqualTo(Tag(second));
            await front.outbounds.Single(t => t.tag == Tag(first)).server_port.Should().BeEqualTo(26801);
            await front.outbounds.Single(t => t.tag == Tag(second)).server_port.Should().BeEqualTo(26802);
            // The router stays reachable
            await front.route.rules.Count(r => r.ip_is_private == true && r.outbound == Global.DirectTag).Should().BeEqualTo(2);
        }
        await xray.routing.rules.Count(r => r.ip?.Contains("192.168.0.0/16") == true && r.outboundTag == Global.DirectTag).Should().BeEqualTo(2);
        if (mode == EAppRuleMode.Bypass)
        {
            await Outbound(xray, @"C:\a\game.exe").Should().BeEqualTo(Global.DirectTag);
        }
    }

    [Test]
    public async Task MoreExactEntry_ShouldWin()
    {
        var main = await AddServer("main", 26800);
        var server = await AddServer("NL", 26801);
        var folder = Directory.CreateTempSubdirectory("utcy-routes").FullName;
        try
        {
            var inner = Directory.CreateDirectory(Path.Combine(folder, "chat")).FullName;

            // A server inside a direct folder, and the main server inside that
            var config = CreateConfig(EAppRuleMode.Bypass, true, [folder + "\\"], Route(inner + "\\", server), Route(inner + @"\update.exe", null));
            var (xray, front, _) = await Generate(config, main);
            foreach (var get in new Func<string, string?>[] { t => Outbound(front!, t), t => Outbound(xray, t) })
            {
                await get(folder + @"\game.exe").Should().BeEqualTo(Global.DirectTag);
                await get(inner + @"\chat.exe").Should().BeEqualTo(Tag(server));
                await get(inner + @"\update.exe").Should().BeEqualTo(Global.ProxyTag);
            }
            // Its own DNS requests do not take the direct way of the outer folder either
            var dns = front!.dns!.rules!.First(r => r.process_path_regex?.Any(t => System.Text.RegularExpressions.Regex.IsMatch(inner + @"\chat.exe", t)) == true);
            await dns.server.Should().BeEqualTo(Global.SingboxRemoteDNSTag);

            // The other way round: direct inside a folder with a server
            config = CreateConfig(EAppRuleMode.Bypass, true, [inner + @"\update.exe"], Route(folder + "\\", server));
            (xray, front, _) = await Generate(config, main);
            await Outbound(front!, inner + @"\update.exe").Should().BeEqualTo(Global.DirectTag);
            await Outbound(xray, inner + @"\update.exe").Should().BeEqualTo(Global.DirectTag);
            await Outbound(front!, inner + @"\chat.exe").Should().BeEqualTo(Tag(server));

            // "Only selected": an app of the main server inside a folder with a server
            config = CreateConfig(EAppRuleMode.OnlySelected, true, [folder + "\\", "chat.exe"], Route(folder + "\\", server, EAppRuleMode.OnlySelected));
            (_, front, _) = await Generate(config, main);
            await Outbound(front!, inner + @"\chat.exe").Should().BeEqualTo(Global.ProxyTag);
            await Outbound(front!, inner + @"\update.exe").Should().BeEqualTo(Tag(server));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task LocalPort_ShouldLeadDirectAppsToTheVpn_AndOthersToTheirServer(bool tun)
    {
        var main = await AddServer("main", 26840);
        var other = await AddServer("other", 26841);
        var config = CreateConfig(EAppRuleMode.Bypass, tun, ["chrome.exe"], Route("curl.exe", other));
        config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;

        var (xray, front, _) = await Generate(config, main, $"port-{tun}");
        await xray.routing.rules.Exists(r => r.process?.Contains("chrome.exe") == true).Should().BeFalse();
        await Outbound(xray, @"C:\a\curl.exe").Should().BeEqualTo(Tag(other));
        if (front != null)
        {
            await Outbound(front, @"C:\a\chrome.exe").Should().BeEqualTo(Global.DirectTag);
            await Outbound(front, @"C:\a\curl.exe").Should().BeEqualTo(Tag(other));
        }
    }

    [Test]
    public async Task MissingServer_ShouldUseTheMainServer_NotDirect()
    {
        var main = await AddServer("main", 26800);
        var gone = await AddServer($"gone-{Guid.NewGuid():N}", 26801);
        await SQLiteHelper.Instance.DeleteAsync(gone);

        var (xray, front, warnings) = await Generate(CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", gone)), main);
        await Outbound(front!, @"C:\a\curl.exe").Should().BeEqualTo(Global.ProxyTag);
        await Outbound(xray, @"C:\a\curl.exe").Should().BeEqualTo(Global.ProxyTag);
        // Said once, although two cores are asked
        await warnings.Count.Should().BeEqualTo(1);
        await warnings[0].Contains(gone.Remarks).Should().BeTrue();
        await warnings[0].Contains("curl.exe").Should().BeTrue();
    }

    [Test]
    public async Task ServerThatOneCoreCannotUse_ShouldBeReachedThroughTheOther()
    {
        var main = await AddServer("main", 26800);
        var xhttp = await AddServer("xhttp", 26801, network: nameof(ETransport.xhttp), type: EConfigType.VLESS);
        var kcp = await AddServer("kcp", 26803, network: nameof(ETransport.kcp), type: EConfigType.VLESS);
        var tuic = await AddServer("tuic", 26802, type: EConfigType.TUIC);

        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", xhttp), Route("game.exe", kcp), Route("python.exe", tuic));
        var (xray, front, warnings) = await Generate(config, main, "relay");
        await warnings.Should().BeEmpty();
        var all = await CoreConfigContextBuilder.BuildAll(config, main);
        await all.Relays.Count.Should().BeEqualTo(2);

        // The core that can use a server connects to it, the other one gets a local port
        await front!.outbounds.Single(t => t.tag == Tag(tuic)).type.Should().BeEqualTo("tuic");
        await xray.outbounds.Single(t => t.tag == Tag(xhttp)).streamSettings!.network.Should().BeEqualTo("xhttp");
        await xray.outbounds.Single(t => t.tag == Tag(kcp)).streamSettings!.network.Should().BeEqualTo("kcp");
        foreach (var (server, exe) in new[] { (xhttp, "curl"), (kcp, "game") })
        {
            await Outbound(front, $@"C:\a\{exe}.exe").Should().BeEqualTo(Tag(server));
            var local = front.outbounds.Single(t => t.tag == Tag(server));
            await local.type.Should().BeEqualTo("socks");
            await local.server.Should().BeEqualTo(Global.Loopback);
        }
        await Outbound(xray, @"C:\a\python.exe").Should().BeEqualTo(Tag(tuic));
        await xray.outbounds.Single(t => t.tag == Tag(tuic)).protocol.Should().BeEqualTo("socks");

        // Both cores stay outside of the TUN, whichever of them is the second one
        var protectedCores = all.PreSocksResult!.Context.ProtectCoreTypeList;
        await (protectedCores.Contains(ECoreType.Xray) && protectedCores.Contains(ECoreType.sing_box)).Should().BeTrue();
    }

    [Test]
    public async Task LocalPorts_ShouldLeadToTheRightServer()
    {
        var main = await AddServer("main", 26800);
        var xhttp = await AddServer("xhttp", 26801, network: nameof(ETransport.xhttp), type: EConfigType.VLESS);
        var kcp = await AddServer("kcp", 26803, network: nameof(ETransport.kcp), type: EConfigType.VLESS);
        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", xhttp), Route("game.exe", kcp), Route("other.exe", xhttp));
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var all = await CoreConfigContextBuilder.BuildAll(config, main);

        var relay = all.Relays.Single();
        await relay.RunCoreType.Should().BeEqualTo(ECoreType.Xray);
        await relay.IsTunEnabled.Should().BeFalse();
        await relay.RelayServers.Count.Should().BeEqualTo(2);
        var result = new CoreConfigV2rayService(relay).GenerateRelayConfig();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        var xray = JsonUtils.Deserialize<V2rayConfig>(result.Data!.ToString())!;
        await xray.inbounds.Count.Should().BeEqualTo(2);
        foreach (var server in new[] { xhttp, kcp })
        {
            var port = all.PreSocksResult!.Context.AllProxiesMap.Values.Single(t => t.IndexId == server.IndexId).Port;
            var inbound = xray.inbounds.Single(t => t.port == port);
            await inbound.listen.Should().BeEqualTo(Global.Loopback);
            await inbound.settings.udp.Should().BeTrue();
            var tag = xray.routing.rules.Single(t => t.inboundTag!.Contains(inbound.tag)).outboundTag;
            await xray.outbounds.Single(t => t.tag == tag).streamSettings!.network.Should().BeEqualTo(server.Network);
        }
    }

    [Test]
    public async Task SingboxMainServer_ShouldAlsoReachXhttp_AndLookItUpOutsideTheTun()
    {
        var main = await AddServer("main", 26800, type: EConfigType.TUIC);
        main.CoreType = ECoreType.sing_box;
        var xhttp = await AddServer("xhttp", 26801, network: nameof(ETransport.xhttp), type: EConfigType.VLESS);
        xhttp.Address = "xhttp.example.com";
        xhttp.SetTransportExtra(xhttp.GetTransportExtra() with { XhttpExtra = """{"downloadSettings":{"address":"down.example.com"}}""" });
        await SQLiteHelper.Instance.ReplaceAsync(xhttp);
        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", xhttp));
        CoreConfigTestFactory.BindAppManagerConfig(config);

        var all = await CoreConfigContextBuilder.BuildAll(config, main);
        await all.PreSocksResult.Should().BeNull();
        await all.CombinedValidatorResult.Warnings.Should().BeEmpty();
        await all.Relays.Single().RunCoreType.Should().BeEqualTo(ECoreType.Xray);
        await all.MainResult.Context.ProtectCoreTypeList.Contains(ECoreType.Xray).Should().BeTrue();
        var result = new CoreConfigSingboxService(all.MainResult.Context with { RoutingItem = new RoutingItem { Id = "r1", Remarks = "r1", RuleSet = UserRules } }).GenerateClientConfigContent();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        var singbox = JsonUtils.Deserialize<SingboxConfig>(result.Data!.ToString())!;
        await Outbound(singbox, @"C:\a\curl.exe").Should().BeEqualTo(Tag(xhttp));
        await singbox.outbounds.Single(t => t.tag == Tag(xhttp)).server_port.Should().BeEqualTo(all.Relays[0].RelayServers.Keys.Single());
        foreach (var domain in new[] { "xhttp.example.com", "down.example.com" })
        {
            await singbox.dns!.rules!.Any(r => r.domain?.Contains(domain) == true && r.server != Global.SingboxRemoteDNSTag).Should().BeTrue();
        }
    }

    [Test]
    public async Task SecondCore_ShouldNotExistWithoutNeed()
    {
        var main = await AddServer("main", 26800);
        var usual = await AddServer("usual", 26801);
        var xhttp = await AddServer("xhttp", 26802, network: nameof(ETransport.xhttp), type: EConfigType.VLESS);

        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", usual));
        CoreConfigTestFactory.BindAppManagerConfig(config);
        await (await CoreConfigContextBuilder.BuildAll(config, main)).Relays.Should().BeEmpty();

        // Without TUN Xray does it alone
        config = CreateConfig(EAppRuleMode.Bypass, false, [], Route("curl.exe", xhttp));
        CoreConfigTestFactory.BindAppManagerConfig(config);
        await (await CoreConfigContextBuilder.BuildAll(config, main)).Relays.Should().BeEmpty();

        // Tests of a server and exported files: nobody would start it
        var singbox = await AddServer("main2", 26803, type: EConfigType.TUIC);
        singbox.CoreType = ECoreType.sing_box;
        var (context, _) = await CoreConfigContextBuilder.Build(config, singbox);
        await context.AllProxiesMap.Values.Any(t => t.IndexId == xhttp.IndexId).Should().BeFalse();
    }

    [Test]
    public async Task Chain_ShouldNotLoseAServer()
    {
        var main = await AddServer("main", 26800);
        var raw = await AddServer("raw", 26801);
        var xhttp = await AddServer("xhttp", 26802, network: nameof(ETransport.xhttp), type: EConfigType.VLESS);
        var chain = await AddServer("chain", 0, type: EConfigType.ProxyChain);
        chain.SetProtocolExtra(chain.GetProtocolExtra() with { ChildItems = Utils.List2String([raw.IndexId, xhttp.IndexId]) });
        await SQLiteHelper.Instance.ReplaceAsync(chain);
        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", chain));
        CoreConfigTestFactory.BindAppManagerConfig(config);

        var all = await CoreConfigContextBuilder.BuildAll(config, main);
        var relay = all.Relays.Single();
        var server = relay.RelayServers.Values.Single();
        await Utils.String2List(server.GetProtocolExtra().ChildItems!)!.Count.Should().BeEqualTo(2);
        var result = new CoreConfigV2rayService(relay).GenerateRelayConfig();
        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        await JsonUtils.Deserialize<V2rayConfig>(result.Data!.ToString())!.outbounds.Count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task MainServer_ShouldNotBeAddedTwice()
    {
        var main = await AddServer("main", 26800);
        var config = CreateConfig(EAppRuleMode.Bypass, true, [], Route("curl.exe", main));
        config.IndexId = main.IndexId;
        var (xray, front, warnings) = await Generate(config, main);
        await Outbound(front!, @"C:\a\curl.exe").Should().BeEqualTo(Global.ProxyTag);
        await Outbound(xray, @"C:\a\curl.exe").Should().BeEqualTo(Global.ProxyTag);
        await warnings.Should().BeEmpty();
    }

    [Test]
    public async Task UpdatedSubscription_ShouldKeepTheServer()
    {
        var name = $"Tokyo-{Guid.NewGuid():N}";
        var before = await AddServer(name, 26801, "sub-a");
        var route = Route("curl.exe", before);

        // The update deletes the servers and adds them again with new ids
        await SQLiteHelper.Instance.DeleteAsync(before);
        var other = await AddServer(name, 26802, "sub-b");
        var after = await AddServer(name, 26801, "sub-a");
        await (await AppRouteHandler.FindServer(route))!.IndexId.Should().BeEqualTo(after.IndexId);

        var item = new TunModeItem { AppRoutes = [route] };
        await AppRouteHandler.ReplaceServers(item, [other], _ => after).Should().BeFalse();
        await AppRouteHandler.ReplaceServers(item, [before], _ => after).Should().BeTrue();
        await route.ServerId.Should().BeEqualTo(after.IndexId);
    }

    [Test]
    public async Task OldSettings_ShouldLoad()
    {
        var item = JsonUtils.Deserialize<TunModeItem>("""{"AppRuleMode":0,"DirectProcesses":["game.exe","C:\\Games\\"]}""")!;
        await (item.AppRoutes == null).Should().BeTrue();
        var steps = AppRouteHandler.GetSteps(item);
        await steps.Count.Should().BeEqualTo(1);
        await (steps[0].Route == null).Should().BeTrue();
        await string.Join("|", steps[0].Entries).Should().BeEqualTo(@"game.exe|C:\Games\");
    }
}
