namespace ServiceLib.Tests.CoreConfig.V2ray;

/// <summary>
/// Xray 26.12.22 refuses <c>vnext</c> and <c>servers</c>, and ignores <c>mux</c>
/// </summary>
public class XrayOutboundFormatTests
{
    [Test]
    [Arguments("""{"protocol":"vless","settings":{"vnext":[{"address":"a","port":443,"users":[{"id":"1","encryption":"none","flow":"f","level":8}]}]}}""",
        """{"address":"a","port":443,"id":"1","encryption":"none","flow":"f","level":8}""")]
    [Arguments("""{"protocol":"VMess","settings":{"vnext":[{"address":"a","port":443,"users":[{"id":"1","alterId":0,"security":"auto"}]}]}}""",
        """{"address":"a","port":443,"id":"1","alterId":0,"security":"auto"}""")]
    [Arguments("""{"protocol":"trojan","settings":{"servers":[{"address":"a","port":443,"password":"p"}]}}""",
        """{"address":"a","port":443,"password":"p"}""")]
    [Arguments("""{"protocol":"shadowsocks","settings":{"servers":[{"address":"a","port":1,"method":"m","password":"p"}]}}""",
        """{"address":"a","port":1,"method":"m","password":"p"}""")]
    [Arguments("""{"protocol":"http","settings":{"headers":{"h":"1"},"servers":[{"address":"a","port":1,"users":[{"user":"u","pass":"p"}]}]}}""",
        """{"headers":{"h":"1"},"address":"a","port":1,"user":"u","pass":"p"}""")]
    [Arguments("""{"protocol":"socks","settings":{"servers":[{"address":"a","port":1,"users":[]}]}}""",
        """{"address":"a","port":1}""")]
    [Arguments("""{"protocol":"vless","settings":{"address":"a","port":1,"id":"1","vnext":null}}""",
        """{"address":"a","port":1,"id":"1"}""")]
    public async Task Nested_ShouldBecomeFlat(string outbound, string settings)
    {
        var node = (JsonObject)JsonNode.Parse(outbound)!;
        await XrayOutboundFormat.Update(node).Should().BeTrue();
        await node["settings"]!.ToJsonString().Should().BeEqualTo(settings);
        await XrayOutboundFormat.Update(node).Should().BeFalse();
    }

    [Test]
    [Arguments("""{"protocol":"vless","settings":{"address":"a","port":443,"id":"1"},"mux":{"enabled":false}}""")]
    [Arguments("""{"protocol":"vless","settings":{"vnext":[{"address":"a","users":[{"id":"1"}]},{"address":"b","users":[{"id":"1"}]}]}}""")]
    [Arguments("""{"protocol":"vless","settings":{"vnext":[{"address":"a","users":[{"id":"1"},{"id":"2"}]}]}}""")]
    [Arguments("""{"protocol":"trojan","settings":{"servers":"x"}}""")]
    [Arguments("""{"protocol":"trojan","settings":{"address":"a"},"mux":{"enabled":true,"concurrency":8}}""")]
    [Arguments("""{"protocol":"freedom","settings":{"servers":[{"address":"a"}]}}""")]
    [Arguments("""{"protocol":"freedom"}""")]
    [Arguments("""{"tag":"proxy"}""")]
    public async Task Others_ShouldStayAsTheyAre(string outbound)
    {
        var node = (JsonObject)JsonNode.Parse(outbound)!;
        await XrayOutboundFormat.Update(node).Should().BeFalse();
        await node.ToJsonString().Should().BeEqualTo(JsonNode.Parse(outbound)!.ToJsonString());
    }

    [Test]
    [Arguments("""{"enabled":true,"concurrency":8}""", """{"maxInnerConns":8}""")]
    [Arguments("""{"enabled":true}""", """{"maxInnerConns":128}""")]
    [Arguments("""{"enabled":true,"concurrency":-1,"xudpConcurrency":16,"xudpProxyUDP443":"allow"}""", """{"xudpMaxInnerConns":16,"xudpProxyUDP443":"allow"}""")]
    [Arguments("""{"enabled":true,"concurrency":-1}""", null)]
    public async Task Mux_ShouldBecomeMultiplex(string mux, string? multiplex)
    {
        var node = (JsonObject)JsonNode.Parse("""{"protocol":"vless","settings":{"address":"a","port":1,"id":"1"}}""")!;
        node["mux"] = JsonNode.Parse(mux);
        await XrayOutboundFormat.Update(node).Should().BeEqualTo(multiplex != null);
        var result = node["settings"]!["multiplex"];
        await (result == null ? null : JsonUtils.Serialize(result, false)).Should().BeEqualTo(multiplex);
        // For the versions before
        await node["mux"]!["enabled"]!.GetValue<bool>().Should().BeTrue();
    }

    [Test]
    [Arguments("not json")]
    [Arguments("[]")]
    [Arguments("""{"dns":{"servers":[{"address":"a"}]},"outbounds":[{"protocol":"freedom"}]}""")]
    [Arguments("""{"outbounds":[{"protocol":"vless","protocol":"vless","settings":{}}]}""")]
    public async Task Update_ShouldLeaveOtherFilesAlone(string content)
    {
        await XrayOutboundFormat.Update(content).Should().BeNull();
    }

    [Test]
    [Arguments(true, "", 8, "8 - -")]
    [Arguments(true, "", null, "128 - -")]
    [Arguments(true, "xtls-rprx-vision", 8, "- 16 reject")]
    [Arguments(false, "", 8, "")]
    public async Task OwnServers_ShouldHaveBothForms(bool isMux, string flow, int? concurrency, string expected)
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.Mux4RayItem.Concurrency = concurrency;
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray);
        node.ConfigType = EConfigType.VLESS;
        node.MuxEnabled = isMux;
        node.SetProtocolExtra(node.GetProtocolExtra() with { Flow = flow, VlessEncryption = Global.None });

        var result = new CoreConfigV2rayService(CoreConfigTestFactory.CreateContext(config, node, ECoreType.Xray)).GenerateClientConfigContent();

        var outbound = JsonUtils.Deserialize<V2rayConfig>(result.Data!.ToString())!.outbounds.First(t => t.tag == Global.ProxyTag);
        await (outbound.mux?.enabled == true).Should().BeEqualTo(isMux);
        // A version that only knows the new form warns of the old one, also when it is off
        await (outbound.mux == null).Should().BeEqualTo(!isMux);
        var multiplex = outbound.settings.multiplex;
        await (multiplex == null ? "" : $"{Text(multiplex.maxInnerConns)} {Text(multiplex.xudpMaxInnerConns)} {multiplex.xudpProxyUDP443 ?? "-"}").Should().BeEqualTo(expected);

        static string Text(int? value) => value?.ToString() ?? "-";
    }

    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.v2fly)]
    public async Task CustomServer_ShouldGetACopyThatItsCoreCanRead(ECoreType coreType)
    {
        CoreConfigTestFactory.BindAppManagerConfig(CoreConfigTestFactory.CreateConfig());
        const string content = """{"outbounds":[{"protocol":"trojan","settings":{"servers":[{"address":"a","port":443,"password":"p"}]}}]}""";
        var original = Utils.GetTempPath($"{Utils.GetGuid()}.json");
        var target = Utils.GetTempPath($"{Utils.GetGuid()}.json");
        await File.WriteAllTextAsync(original, content);
        var node = new ProfileItem { IndexId = Utils.GetGuid(), ConfigType = EConfigType.Custom, CoreType = coreType, Address = original };

        var result = await CoreConfigHandler.GenerateClientConfig(new CoreConfigContext { Node = node, RunCoreType = coreType }, target);

        await result.Success.Should().BeTrue();
        await (await File.ReadAllTextAsync(original)).Should().BeEqualTo(content);
        await (await File.ReadAllTextAsync(target)).Contains("\"servers\"").Should().BeEqualTo(coreType != ECoreType.Xray);
    }
}
