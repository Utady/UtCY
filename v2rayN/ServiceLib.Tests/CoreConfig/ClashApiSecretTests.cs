namespace ServiceLib.Tests.CoreConfig;

/// <summary>
/// Without a password every website in the browser could change the settings of the core
/// </summary>
public class ClashApiSecretTests
{
    [Test]
    public async Task Singbox_ShouldAskForThePassword()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.sing_box);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var context = CoreConfigTestFactory.CreateContext(config, CoreConfigTestFactory.CreateSocksNode(ECoreType.sing_box), ECoreType.sing_box);

        var result = new CoreConfigSingboxService(context).GenerateClientConfigContent();

        var api = JsonUtils.Deserialize<SingboxConfig>(result.Data!.ToString())!.experimental!.clash_api!;
        await api.external_controller.Should().StartWith($"{Global.Loopback}:");
        await api.secret!.Length.Should().BeGreaterThan(32);
        await api.secret.Should().BeEqualTo(AppManager.Instance.ClashApiSecret);
    }

    [Test]
    public async Task Mihomo_ShouldNotUseThePasswordOfTheSubscription()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var folder = Directory.CreateTempSubdirectory("utcy-");
        try
        {
            var source = Path.Combine(folder.FullName, "source.yaml");
            var target = Path.Combine(folder.FullName, "config.yaml");
            await File.WriteAllTextAsync(source, "external-controller: 0.0.0.0:9090\nsecret: known\nproxies: []\nrules:\n- MATCH,DIRECT\n");

            var result = await new CoreConfigClashService(config, false).GenerateClientCustomConfig(new() { Address = source }, target);

            await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
            var content = YamlUtils.FromYaml<Dictionary<string, object>>(await File.ReadAllTextAsync(target))!;
            await content["external-controller"].ToString()!.Should().StartWith($"{Global.Loopback}:");
            await content["secret"].ToString()!.Should().BeEqualTo(AppManager.Instance.ClashApiSecret);
            await content["secret"].ToString()!.Length.Should().BeGreaterThan(32);
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
