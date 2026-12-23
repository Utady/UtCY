namespace ServiceLib.Tests.Handler;

public class SubscriptionLinkTests
{
    private const string Link = "https://example.test/sub/abc";
    private const string Server = "trojan://password@server.example.test:443#Server";

    [Test]
    [Arguments(Link)]
    [Arguments("  " + Link + " \r\n")]
    [Arguments(Link + "\n" + Link)]
    public async Task OneLink_ShouldBeFoundOnce(string text)
    {
        var (links, rest) = SubscriptionHandler.SplitLinks(text);
        await links.Should().BeEquivalentTo([Link]);
        await rest.Should().BeEqualTo("");
    }

    [Test]
    public async Task LinksAndServers_ShouldBeSeparated()
    {
        var (links, rest) = SubscriptionHandler.SplitLinks($"{Server}\r\n{Link}\r\n{Link}?b=1");
        await links.Should().BeEquivalentTo([Link, $"{Link}?b=1"]);
        await rest.Should().BeEqualTo(Server);
    }

    [Test]
    public async Task EncodedLink_ShouldBeFound()
    {
        await SubscriptionHandler.SplitLinks(Utils.Base64Encode(Link)).Links.Should().BeEquivalentTo([Link]);
    }

    [Test]
    [Arguments(Server)]
    [Arguments("{\r\n  \"outbounds\": []\r\n}")]
    [Arguments("https://")]
    public async Task TextWithoutLinks_ShouldStayAsItIs(string text)
    {
        var (links, rest) = SubscriptionHandler.SplitLinks(text);
        await links.Should().BeEmpty();
        await rest.Should().BeEqualTo(text);
    }

    [Test]
    [Arguments(Link, null)]
    [Arguments(Link + "?remarks=Work%20VPN", "Work VPN")]
    [Arguments(Link + "#%D8%AE%D8%A7%D9%86%D9%87", "خانه")]
    [Arguments(Link + "?remarks=#", null)]
    public async Task NameOfALink_ShouldBeRead(string url, string? name)
    {
        await SubscriptionHandler.GetLinkName(url).Should().BeEqualTo(name);
    }

    [Test]
    public async Task SavedLink_ShouldSayWhereItIs()
    {
        await new SubLinkItem(Link).IsSaved.Should().BeFalse();

        var item = new SubLinkItem($"{Link}#Name", "DE");
        await item.IsSaved.Should().BeTrue();
        await item.SavedNote.Should().Contain("DE");
        await item.Name.Should().BeEqualTo("Name");
    }
}
