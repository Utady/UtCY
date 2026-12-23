namespace ServiceLib.Tests.Handler;

public class ColumnFitTests
{
    // Like the list of servers: the ping, the name and the type are always shown
    private static readonly FitColumn[] _columns =
    [
        new("Type", 100, 100, 80, 0),
        new("Name", 110, 300, 220, 0),
        new("Ping", 90, 90, 100, 0),
        new("Speed", 80, 80, 100, 1),
        new("Transport", 80, 80, 100, 2),
        new("Subscription", 90, 90, 100, FitColumn.Spare),
    ];

    private static string Names(Dictionary<string, double> widths) => string.Join(",", widths.Keys.Order());

    [Test]
    [Arguments(200, "Name,Ping,Type")]
    [Arguments(379, "Name,Ping,Type")]
    [Arguments(380, "Name,Ping,Speed,Type")]
    [Arguments(460, "Name,Ping,Speed,Transport,Type")]
    [Arguments(739, "Name,Ping,Speed,Transport,Type")]
    [Arguments(740, "Name,Ping,Speed,Subscription,Transport,Type")]
    public async Task Fit_ShouldDropTheLeastImportantFirst(int available, string expected)
    {
        await Names(ColumnFitHandler.Fit(available, _columns)).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments(380, "Name,Ping,Speed,Type")]
    [Arguments(519, "Name,Ping,Speed,Type")]
    [Arguments(520, "Download,Name,Ping,Speed,Type,Upload")]
    public async Task Fit_ShouldDropColumnsOfOneRankTogether(int available, string expected)
    {
        FitColumn[] columns = [.. _columns[..4], new("Upload", 70, 70, 100, 2), new("Download", 70, 70, 100, 2)];

        await Names(ColumnFitHandler.Fit(available, columns)).Should().BeEqualTo(expected);
    }

    [Test]
    public async Task Fit_ShouldFillTheWindowAndNeverBeWider()
    {
        for (var available = 300; available < 2000; available += 7)
        {
            var widths = ColumnFitHandler.Fit(available, _columns);
            var sum = widths.Values.Sum();

            await (sum <= available && sum > available - widths.Count - 1).Should().BeTrue();
            await widths.All(t => t.Value >= _columns.First(c => c.Name == t.Key).Min).Should().BeTrue();
        }
    }

    [Test]
    public async Task Fit_ShouldGiveSpareRoomToTheColumnThatIsCut()
    {
        // Wanted: 100 + 220 + 100 + 100 + 100
        var widths = ColumnFitHandler.Fit(700, _columns);

        await widths["Name"].Should().BeEqualTo(300);
        await widths["Ping"].Should().BeEqualTo(100);
    }

    [Test]
    [Arguments("Name", 250, 250)]
    [Arguments("Name", 20, 110)]
    [Arguments("Name", 900, 250)]
    [Arguments("Ping", 130, 130)]
    public async Task Resize_ShouldKeepTheWidthAndAllColumns(string name, int width, int expected)
    {
        var shown = ColumnFitHandler.Fit(600, _columns);
        var columns = _columns.Where(t => shown.ContainsKey(t.Name)).Select(t => t with { Wanted = shown[t.Name] });

        var widths = ColumnFitHandler.Resize(600, columns, name, width);

        await widths[name].Should().BeEqualTo(expected);
        await Names(widths).Should().BeEqualTo(Names(shown));
        await (widths.Values.Sum() <= 600).Should().BeTrue();
    }

    [Test]
    public async Task Fit_ShouldNotDriftWhenItsResultIsKept()
    {
        var first = ColumnFitHandler.Resize(700, _columns[..5], "Name", 200);
        var next = ColumnFitHandler.Fit(700, _columns[..5].Select(t => t with { Wanted = first[t.Name] }));

        await first.All(t => Math.Abs(t.Value - next[t.Key]) <= 5).Should().BeTrue();
    }
}
