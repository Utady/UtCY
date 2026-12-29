namespace ServiceLib.Tests.CoreConfig.Singbox;

/// <summary>
/// ByPass: the apps that connect directly still find names while the VPN server is down
/// </summary>
public class DirectDnsFallbackTests
{
    [Test]
    [Arguments(false, EAppRuleMode.Bypass, "game.exe", false)]
    [Arguments(true, EAppRuleMode.Bypass, "", false)]
    [Arguments(true, EAppRuleMode.Bypass, "game.exe", true)]
    [Arguments(true, EAppRuleMode.OnlySelected, "", false)]
    [Arguments(true, EAppRuleMode.OnlySelected, "game.exe", true)]
    public async Task Fallback_ShouldOnlyBeThereForDirectApps(bool isTun, EAppRuleMode mode, string app, bool expected)
    {
        var rules = Generate(isTun, mode, app);

        await rules.Exists(t => t.timeout != null || t.action == "evaluate" || t.rewrite_ttl != null).Should().BeEqualTo(expected);
        if (!expected)
        {
            await rules[^1].server.Should().BeEqualTo(Global.SingboxRemoteDNSTag);
        }
    }

    [Test]
    [Arguments("1.1.1.1", false, "4s")]
    [Arguments("1.1.1.1", true, "4s")]
    [Arguments("1.1.1.1,8.8.8.8", false, "3s")]
    [Arguments("1.1.1.1,8.8.8.8", true, "4s")]
    [Arguments("1.1.1.1,8.8.8.8,9.9.9.9,4.4.4.4,3.3.3.3", false, "3s")]
    public async Task EveryQuestionToTheServer_ShouldHaveADirectOneAfterIt(string remoteDns, bool isParallel, string timeout)
    {
        var rules = Generate(true, EAppRuleMode.Bypass, "game.exe", remoteDns, isParallel);
        var isRemote = (Rule4Sbox t) => t.server?.StartsWith(Global.SingboxRemoteDNSTagPrefix) == true;

        // The name of a rule of the user, the mode "Global", and all others
        await rules.Count(t => t.server == Global.SingboxDirectDNSTag && t.rewrite_ttl == 30 && t.disable_cache == true).Should().BeEqualTo(3);
        await rules.Exists(t => isRemote(t) && t.action != "evaluate").Should().BeFalse();
        await rules.Where(t => isRemote(t) && t.clash_mode == null).Select(t => t.timeout).Distinct().Single().Should().BeEqualTo(timeout);
        // More of them would take longer than Windows waits
        var lastRemote = rules.Where(t => isRemote(t) && t is { clash_mode: null, domain_suffix: null }).ToList();
        await lastRemote.Count.Should().BeEqualTo(isParallel ? remoteDns.Split(',').Length : Math.Min(remoteDns.Split(',').Length, 3));

        for (var i = 0; i < rules.Count; i++)
        {
            if (rules[i].rewrite_ttl == null)
            {
                continue;
            }
            // The answer of the server is used before anything is asked directly, and never at the same time
            var fallback = rules[i];
            var last = rules.FindLastIndex(i - 1, t => isRemote(t));
            await rules[i - 1].action.Should().BeEqualTo("respond");
            await rules.Skip(last).Take(i - last).Any(t => t.match_response == rules[last].tag).Should().BeTrue();
            await (fallback.speculative ?? fallback.race ?? false).Should().BeFalse();
            await rules[last].clash_mode.Should().BeEqualTo(fallback.clash_mode);
            await string.Join(",", rules[last].domain_suffix ?? []).Should().BeEqualTo(string.Join(",", fallback.domain_suffix ?? []));
        }

        var tags = rules.Where(t => t.action == "evaluate").Select(t => t.tag).ToList();
        await tags.Distinct().Count().Should().BeEqualTo(tags.Count);
        // Nothing is left for the name server that is asked without a rule
        await rules[^1].rewrite_ttl.Should().BeEqualTo(30);
        await (rules[^1].domain_suffix == null && rules[^1].clash_mode == null).Should().BeTrue();
    }

    private static List<Rule4Sbox> Generate(bool isTun, EAppRuleMode mode, string app, string? remoteDns = null, bool isParallel = false)
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.sing_box);
        config.TunModeItem.EnableTun = isTun;
        config.TunModeItem.AppRuleMode = mode;
        List<string> apps = app.Length > 0 ? [app] : [];
        config.TunModeItem.DirectProcesses = mode == EAppRuleMode.Bypass ? apps : [];
        config.TunModeItem.ProxyProcesses = mode == EAppRuleMode.OnlySelected ? apps : [];
        config.SimpleDNSItem.RemoteDNS = remoteDns;
        config.SimpleDNSItem.ParallelQuery = isParallel;
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateSocksNode(ECoreType.sing_box);
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.sing_box) with
        {
            RoutingItem = new RoutingItem
            {
                RuleSet = JsonUtils.Serialize(new List<RulesItem>
                {
                    new() { Id = "1", Enabled = true, OutboundTag = Global.DirectTag, Domain = ["domain:direct.example"] },
                    new() { Id = "2", Enabled = true, OutboundTag = Global.ProxyTag, Domain = ["domain:proxy.example"] },
                }),
            },
        };

        var result = new CoreConfigSingboxService(context).GenerateClientConfigContent();

        var json = result.Data!.ToString()!;
        if (Environment.GetEnvironmentVariable("UTCY_DNS_DUMP") is { Length: > 0 } folder)
        {
            File.WriteAllText(Path.Combine(folder, $"{isTun}-{mode}-{app}-{remoteDns?.Split(',').Length}-{isParallel}.json"), json);
        }
        return JsonUtils.Deserialize<SingboxConfig>(json)!.dns!.rules!;
    }
}
