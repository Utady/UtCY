using System.Globalization;

namespace ServiceLib.Tests.Handler;

public class DefaultLanguageTests
{
    [Test]
    [Arguments("fa-IR", "fa")]
    [Arguments("en-US", "en")]
    [Arguments("ru-RU", "ru")]
    [Arguments("zh-CN", "zh-Hans")]
    [Arguments("de-DE", "en")]
    public async Task FirstStart_FollowsTheRegionalFormat(string culture, string expected)
    {
        await ConfigHandler.GetDefaultLanguage(CultureInfo.GetCultureInfo(culture)).Should().BeEqualTo(expected);
    }
}
