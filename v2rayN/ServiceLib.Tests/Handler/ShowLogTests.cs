namespace ServiceLib.Tests.Handler;

public class ShowLogTests
{
    [Test]
    public async Task Log_ShouldBeShownWithTheSettingsOfAnOlderVersion()
    {
        await JsonUtils.Deserialize<UIItem>("""{"MainGirdHeight1":300}""")!.ShowLog.Should().BeTrue();
    }

    [Test]
    public async Task HiddenLog_ShouldStayHiddenAfterSavingAndReading()
    {
        var saved = JsonUtils.Serialize(new UIItem { ShowLog = false });

        await JsonUtils.Deserialize<UIItem>(saved)!.ShowLog.Should().BeFalse();
    }
}
