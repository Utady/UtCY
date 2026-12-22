using System.IO.Compression;

namespace ServiceLib.Tests.Handler;

[NotInParallel]
public class CoreInstallTests
{
    private static string Folder => Utils.GetBinPath("", nameof(ECoreType.juicity));
    private static string Installed => Path.Combine(Folder, Utils.GetExeName("juicity-client"));

    [Before(Test)]
    public void WriteInstalledCore()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Installed, "old");
    }

    [After(Test)]
    public void DeleteInstalledCore()
    {
        Directory.Delete(Folder, true);
    }

    [Test]
    public async Task DamagedOrWrongArchive_ShouldChangeNothing()
    {
        var damaged = Utils.GetTempPath("damaged.zip");
        await File.WriteAllTextAsync(damaged, "<html>blocked</html>");
        var wrong = CreateZip("wrong.zip", "readme.txt");
        var notAProgram = CreateZip("text.zip", Utils.GetExeName("juicity-client"));

        foreach (var file in new[] { damaged, wrong, notAProgram })
        {
            var (core, error) = await CoreInstallHandler.Prepare(new UpdatePackage(ECoreType.juicity, new SemanticVersion("1.0.0"), file), null);
            await (core == null).Should().BeTrue();
            await error.IsNullOrEmpty().Should().BeFalse();
            await File.Exists(file).Should().BeFalse();
        }
        await AssertOldCoreOnly();
    }

    [Test]
    public async Task CoreThatDoesNotStart_ShouldBringTheOldOneBack()
    {
        var folder = Utils.GetTempPath("new core");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, Path.GetFileName(Installed)), "new");
        await File.WriteAllTextAsync(Path.Combine(folder, "extra.dll"), "new");

        var error = await CoreInstallHandler.Install(new PreparedCore(ECoreType.juicity, new SemanticVersion("2.0.0"), folder, Path.GetFileName(Installed)));

        await error.IsNullOrEmpty().Should().BeFalse();
        await Directory.Exists(folder).Should().BeFalse();
        await AssertOldCoreOnly();
    }

    [Test]
    public async Task Replacer_ShouldUndoEveryStep()
    {
        var source = Path.Combine(Folder, "source");
        var target = Path.Combine(Folder, "target");
        var added = Path.Combine(Folder, "added");
        await File.WriteAllTextAsync(source, "1");
        await File.WriteAllTextAsync(target, "0");
        var replacer = new FileReplacer();
        await replacer.Replace(source, target);
        await File.WriteAllTextAsync(source, "2");
        await replacer.Replace(source, added);
        await File.ReadAllText(target).Should().BeEqualTo("1");

        replacer.Rollback();
        await File.ReadAllText(target).Should().BeEqualTo("0");
        await File.Exists(added).Should().BeFalse();
        await Directory.GetFiles(Folder, "*.old").Length.Should().BeEqualTo(0);
    }

    [Test]
    public async Task RuleFiles_ShouldBeRecognised()
    {
        var file = Path.Combine(Folder, "rules");
        await Check("geoip.dat", [0x0A, 3, 1, 2, 3, 0x0A, 1, 9], true);
        await Check("geoip.dat", [0x0A, 3, 1, 2, 3, 0x0A, 5, 9], false);
        await Check("geosite.dat", [.. "<!DOCTYPE html>"u8], false);
        await Check("geosite.dat", [], false);
        await Check("geosite-cn.srs", [.. "SRS"u8, 1, 2], true);
        await Check("geosite-cn.srs", [.. "404: Not Found"u8], false);
        await Check("Country.mmdb", [1, 2, 3, 0xAB, 0xCD, 0xEF, .. "MaxMind.com"u8, 4], true);
        await Check("geoip.metadb", [1, 2, 3, 4], false);

        async Task Check(string name, byte[] content, bool expected)
        {
            await File.WriteAllBytesAsync(file, content);
            await RuleFileUtils.IsValid(file, name).Should().BeEqualTo(expected);
        }
    }

    private static string CreateZip(string name, string entry)
    {
        var file = Utils.GetTempPath(name);
        File.Delete(file);
        using var archive = ZipFile.Open(file, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry(entry).Open());
        writer.Write("not a program");
        return file;
    }

    private static async Task AssertOldCoreOnly()
    {
        await string.Join(",", Directory.GetFiles(Folder).Select(Path.GetFileName)).Should().BeEqualTo(Path.GetFileName(Installed)!);
        await File.ReadAllText(Installed).Should().BeEqualTo("old");
    }
}
