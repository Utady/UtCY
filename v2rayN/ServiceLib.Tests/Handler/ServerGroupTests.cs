namespace ServiceLib.Tests.Handler;

public class ServerGroupTests
{
    private static readonly SubItem[] _subs =
    [
        new() { Id = "b", Remarks = "B", Sort = 20 },
        new() { Id = "a", Remarks = "A", Sort = 10 },
        new() { Id = "c", Remarks = "C", Sort = 30 },
    ];

    private static string Show(IEnumerable<string>? order)
    {
        return order == null ? "none" : string.Join(",", order.Select(t => t == ServerGroupHandler.NoSubId ? "-" : t));
    }

    [Test]
    [Arguments(null, "a,b,c,-")]
    [Arguments(5, "-,a,b,c")]
    [Arguments(20, "a,-,b,c")]
    [Arguments(99, "a,b,c,-")]
    public async Task GetOrder_ShouldPlaceNoSub(int? noSubSort, string expected)
    {
        await Show(ServerGroupHandler.GetOrder(_subs, noSubSort)).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments("a", false, "b,a,c,-")]
    [Arguments("c", true, "a,c,b,-")]
    [Arguments("a", true, "none")]
    [Arguments("", false, "none")]
    [Arguments("", true, "a,b,-,c")]
    [Arguments("unknown", true, "none")]
    public async Task Move_ShouldSwapWithTheNeighbour(string id, bool up, string expected)
    {
        var order = ServerGroupHandler.GetOrder(_subs, null);
        await Show(ServerGroupHandler.Move(order, order, id, up)).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments(null, "", "")]
    [Arguments(null, "a", "a")]
    [Arguments("a", "", "")]
    [Arguments("b", "a", "b,a")]
    [Arguments("b,-", "", "b")]
    [Arguments("deleted,b", "-", "b,-")]
    public async Task GetCollapsed_ShouldKeepGroupsThatAreNotListed(string? saved, string collapsed, string expected)
    {
        // B has no server right now, so the list does not show it and the user cannot have opened it
        var listed = new[] { "a", "c", ServerGroupHandler.NoSubId }
            .Select(id => new ServerGroupModel { Id = id, IsExpanded = !collapsed.Split(',').Contains(id.Length == 0 ? "-" : id) });

        await Show(ServerGroupHandler.GetCollapsed(saved?.Split(',').Select(t => t == "-" ? "" : t), listed, _subs)).Should().BeEqualTo(expected);
    }

    [Test]
    public async Task Move_ShouldSkipGroupsWithoutServers()
    {
        var order = ServerGroupHandler.GetOrder(_subs, null);

        // B has no server and is not on the screen, so one click has to bring C in front of A
        await Show(ServerGroupHandler.Move(order, ["a", "c", ""], "c", true)).Should().BeEqualTo("c,a,b,-");
        await Show(ServerGroupHandler.Move(order, ["a", "c", ""], "a", false)).Should().BeEqualTo("b,c,a,-");
    }
}
