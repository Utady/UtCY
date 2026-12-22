namespace ServiceLib.Services;

public partial class UpdateService(Config config, Func<bool, string, Task> updateFunc)
{
    private readonly Config? _config = config;
    private readonly Func<bool, string, Task>? _updateFunc = updateFunc;
    private static readonly string _tag = "UpdateService";

    /// <summary>
    /// Looks for a newer version, downloads it and checks the file. Nothing is installed here.
    /// </summary>
    public async Task<UpdatePackage?> DownloadUpdate(ECoreType type, bool preRelease, bool blProxy = true, CancellationToken cancellationToken = default)
    {
        var name = GetDisplayName(type);
        await UpdateFunc(false, string.Format(ResUI.MsgStartUpdating, name));

        var downloadHandle = new DownloadService();
        var result = await CheckUpdateAsync(downloadHandle, type, CoreInfoManager.Instance.GetCheckPreRelease(type, preRelease), blProxy, cancellationToken);
        if (!result.Success || result.Version == null || result.Url.IsNullOrEmpty())
        {
            await UpdateFunc(result.IsLatest, result.Msg.IsNullOrEmpty() ? ResUI.MsgNotSupport : result.Msg);
            return null;
        }

        if (type == ECoreType.v2rayN)
        {
            result.Url = await AppUpdateHandler.PickInstaller(result.Url,
                async url => (await downloadHandle.TryGetText(url, blProxy, cancellationToken)).Item1);
        }

        var ext = result.Url.EndsWith(".tar.gz") ? ".tar.gz" : Path.GetExtension(result.Url);
        var fileName = Utils.GetTempPath(Utils.GetGuid() + ext);
        await UpdateFunc(false, $"{ResUI.Downloading} {name} {result.Version}");
        var error = await downloadHandle.TryDownloadFile(new() { FileUrl = result.Url, FilePath = fileName }, blProxy,
            msg => _ = UpdateFunc(false, $"{ResUI.Downloading} {name} {result.Version}  {msg}"), cancellationToken);
        error = error != null
            ? string.Format(ResUI.MsgUpdateDownloadFailed, error)
            : await CheckHash(downloadHandle, type, result, fileName, blProxy, cancellationToken);
        if (error != null)
        {
            FileReplacer.TryDelete(fileName);
            await UpdateFunc(false, error);
            return null;
        }
        return new UpdatePackage(type, result.Version, fileName);
    }

    public async Task<UpdateResult> CheckHasUpdateOnly(ECoreType type, bool preRelease, bool blProxy = true, CancellationToken cancellationToken = default)
    {
        if (!CoreInfoManager.Instance.IsCheckUpdateSupported(type))
        {
            return new UpdateResult(false, ResUI.MsgNotSupport);
        }

        var downloadHandle = new DownloadService();
        var checkPreRelease = CoreInfoManager.Instance.GetCheckPreRelease(type, preRelease);
        return await CheckUpdateAsync(downloadHandle, type, checkPreRelease, blProxy, cancellationToken);
    }

    public async Task<List<string>> CheckHasUpdateOnlyAll(bool blProxy = true, CancellationToken cancellationToken = default)
    {
        var msgs = new List<string>();
        foreach (var type in CoreInfoManager.Instance.GetCheckUpdateCoreTypes())
        {
            if (!(_config.CheckUpdateItem.SelectedCoreTypes?.Contains(type.ToString()) ?? true))
            {
                continue;
            }

            var preRelease = _config.CheckUpdateItem.CheckPreReleaseCoreTypes?.Contains(type.ToString()) ?? false;
            var result = await CheckHasUpdateOnly(type, preRelease, blProxy, cancellationToken);
            if (result.Success && result.Version != null)
            {
                var msg = string.Format(ResUI.MsgCheckUpdateHasNewVersion, GetDisplayName(type), result.Version);
                msgs.Add(msg);
                AppManager.Instance.SetLastCheckUpdateResult(type, msg);
            }
            else
            {
                AppManager.Instance.SetLastCheckUpdateResult(type, result.Msg);
            }
        }
        return msgs;
    }

    /// <summary>
    /// Updates every rule file on its own, so one that fails does not hold back the others.
    /// Returns true when at least one file has changed.
    /// </summary>
    public async Task<bool> UpdateGeoFileAll(bool blProxy = true, CancellationToken cancellationToken = default)
    {
        var requests = new List<FileDownloadRequest>();
        requests.AddRange(GetGeoFilesRequest());
        requests.AddRange(GetOtherFilesRequest());
        requests.AddRange(await GetSrsFileAllRequest());
        // NOTE: srs files are more small, so we reverse the order to ensure a good download experience for the user.
        requests.Reverse();

        FileReplacer.CleanUp(Utils.GetBinPath(""));
        FileReplacer.CleanUp(Utils.GetBinPath("srss"));

        var downloadHandle = new DownloadService();
        var failed = new ConcurrentBag<string>();
        var updated = 0;
        var done = 0;
        await UpdateFunc(false, $"{ResUI.Downloading} 0/{requests.Count}");
        var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(requests, options, async (request, token) =>
        {
            var (changed, error) = await UpdateGeoFile(downloadHandle, request, blProxy, token);
            if (error != null)
            {
                failed.Add($"{request.FileName} ({error})");
            }
            else if (changed)
            {
                Interlocked.Increment(ref updated);
            }
            await UpdateFunc(false, $"{ResUI.Downloading} {Interlocked.Increment(ref done)}/{requests.Count}  {request.FileName}");
        });

        var msg = string.Format(ResUI.MsgGeoUpdated, updated, requests.Count - updated - failed.Count);
        if (!failed.IsEmpty)
        {
            msg += $"{Environment.NewLine}{string.Format(ResUI.MsgGeoFailed, string.Join(", ", failed.Order()))}";
        }
        await UpdateFunc(updated > 0, msg);
        return updated > 0;
    }

    #region CheckUpdate private

    private static string GetDisplayName(ECoreType type)
    {
        return type == ECoreType.v2rayN ? Global.AppName : type.ToString();
    }

    private static UpdateResult CheckFailed(string? reason)
    {
        return new UpdateResult(false, string.Format(ResUI.MsgUpdateCheckFailed, reason));
    }

    private async Task<UpdateResult> CheckUpdateAsync(DownloadService downloadHandle, ECoreType type, bool preRelease, bool blProxy, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await GetRemoteVersion(downloadHandle, type, preRelease, blProxy, cancellationToken);
            if (!result.Success || result.Version is null)
            {
                return result;
            }
            return await ParseDownloadUrl(type, result, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return CheckFailed(ex.Message);
        }
    }

    private static async Task<UpdateResult> GetRemoteVersion(DownloadService downloadHandle, ECoreType type, bool preRelease, bool blProxy, CancellationToken cancellationToken = default)
    {
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(type)!;
        string? tagName;
        if (preRelease || coreInfo.LockedMaxVersion != null)
        {
            var (json, error) = await downloadHandle.TryGetText(coreInfo.ReleaseApiUrl!, blProxy, cancellationToken);
            if (json.IsNullOrEmpty())
            {
                return CheckFailed(error);
            }
            tagName = JsonUtils.Deserialize<List<GitHubRelease>>(json)?
                .Where(r => !r.Draft && (preRelease || !r.Prerelease))
                .Where(r => coreInfo.LockedMaxVersion is null || new SemanticVersion(r.TagName) <= coreInfo.LockedMaxVersion)
                .FirstOrDefault()?.TagName;
        }
        else
        {
            var url = $"{coreInfo.Url}/latest";
            string? error = null;
            // A renamed repository answers with its new address first
            for (var i = 0; i < 3 && !url.Contains("/tag/"); i++)
            {
                (var next, error) = await downloadHandle.TryGetRedirect(url, blProxy, cancellationToken);
                if (next is null)
                {
                    break;
                }
                url = next;
            }
            if (error != null)
            {
                return CheckFailed(error == "HTTP 404" ? ResUI.MsgUpdateNoRelease : error);
            }
            tagName = url.Contains("/tag/") ? Uri.UnescapeDataString(url.Split("/tag/").Last()) : null;
        }

        var version = new SemanticVersion(tagName);
        return version.Equals(new SemanticVersion(0, 0, 0))
            ? CheckFailed(ResUI.MsgUpdateNoRelease)
            : new UpdateResult(true, version);
    }

    [GeneratedRegex("(?<![0-9a-f])[0-9a-f]{64}(?![0-9a-f])", RegexOptions.IgnoreCase)]
    private static partial Regex Sha256Regex();

    /// <summary>
    /// Compares the file with the SHA-256 that was published with the release. Returns an error when it is wrong.
    /// </summary>
    private static async Task<string?> CheckHash(DownloadService downloadHandle, ECoreType type, UpdateResult release, string fileName, bool blProxy, CancellationToken cancellationToken)
    {
        // The releases of the app and of Xray have the hash in a small file, GitHub itself lists it for all of them
        var expected = type switch
        {
            ECoreType.v2rayN => await FindHash($"{release.Url}.sha256"),
            ECoreType.Xray => await FindHash($"{release.Url}.dgst"),
            _ => null,
        };
        if (expected == null)
        {
            var api = CoreInfoManager.Instance.GetCoreInfo(type)?.ReleaseApiUrl;
            var (json, _) = await downloadHandle.TryGetText($"{api}/tags/{release.Version}", blProxy, cancellationToken);
            var asset = JsonUtils.Deserialize<GitHubRelease>(json)?.Assets?.FirstOrDefault(t => t.Name == Path.GetFileName(release.Url));
            expected = Sha256Regex().Match(asset?.Digest ?? "") is { Success: true } match ? match.Value : null;
        }

        if (expected == null)
        {
            Logging.SaveLog($"No hash found for {release.Url}");
            // An installer is run right away, so it needs the check. A core is tried before it is used.
            return type == ECoreType.v2rayN ? ResUI.MsgUpdateNoHash : null;
        }

        await using var stream = File.OpenRead(fileName);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
        return actual.Equals(expected, StringComparison.OrdinalIgnoreCase)
            ? null
            : string.Format(ResUI.MsgUpdateDownloadFailed, ResUI.MsgUpdateDamaged);

        async Task<string?> FindHash(string url)
        {
            var (text, _) = await downloadHandle.TryGetText(url, blProxy, cancellationToken);
            return Sha256Regex().Match(text ?? "") is { Success: true } match ? match.Value : null;
        }
    }

    private static async Task<SemanticVersion> GetCoreVersion(ECoreType type, CancellationToken cancellationToken = default)
    {
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(type);
        var filePath = CoreInfoManager.Instance.GetCoreExecFile(coreInfo, out _);
        return (filePath.IsNullOrEmpty() ? null : await CoreInstallHandler.GetVersion(filePath, coreInfo!, cancellationToken))
            ?? new SemanticVersion("");
    }

    private async Task<UpdateResult> ParseDownloadUrl(ECoreType type, UpdateResult result, CancellationToken cancellationToken = default)
    {
        try
        {
            var version = result.Version ?? new SemanticVersion(0, 0, 0);
            var coreInfo = CoreInfoManager.Instance.GetCoreInfo(type);
            var coreUrl = await GetUrlFromCore(coreInfo) ?? string.Empty;
            SemanticVersion curVersion;
            string message;
            string? url;
            switch (type)
            {
                case ECoreType.v2fly:
                case ECoreType.Xray:
                case ECoreType.v2fly_v5:
                case ECoreType.mihomo:
                    {
                        curVersion = await GetCoreVersion(type, cancellationToken);
                        message = string.Format(ResUI.IsLatestCore, type, curVersion.ToStandardVersionString("v"));
                        url = string.Format(coreUrl, version);
                        break;
                    }

                case ECoreType.sing_box:
                    {
                        curVersion = await GetCoreVersion(type, cancellationToken);
                        message = string.Format(ResUI.IsLatestCore, type, curVersion.ToStandardVersionString("v"));
                        url = string.Format(coreUrl, version, version.ToString().RemovePrefix("v"));
                        break;
                    }
                case ECoreType.v2rayN:
                    {
                        curVersion = new SemanticVersion(Utils.GetVersionInfo());
                        message = string.Format(ResUI.IsLatestN, Global.AppName, curVersion.ToStandardVersionString("v"));
                        url = string.Format(coreUrl, version);
                        break;
                    }
                default:
                    throw new ArgumentException("Type");
            }

            if (curVersion >= version)
            {
                return new UpdateResult(false, message) { IsLatest = true };
            }

            result.Url = url;
            return result;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return CheckFailed(ex.Message);
        }
    }

    private async Task<string?> GetUrlFromCore(CoreInfo? coreInfo)
    {
        if (Utils.IsWindows())
        {
            var url = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => coreInfo?.DownloadUrlWinArm64,
                Architecture.X64 => coreInfo?.DownloadUrlWin64,
                _ => null,
            };

            if (coreInfo?.CoreType != ECoreType.v2rayN)
            {
                return url;
            }

            //Check for avalonia desktop windows version
            if (File.Exists(Path.Combine(Utils.GetBaseDirectory(), "libHarfBuzzSharp.dll")))
            {
                return url?.Replace(".zip", "-desktop.zip");
            }

            return url;
        }
        else if (Utils.IsLinux())
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => coreInfo?.DownloadUrlLinuxArm64,
                Architecture.RiscV64 => coreInfo?.DownloadUrlLinuxRiscV64,
                Architecture.LoongArch64 => coreInfo?.DownloadUrlLinuxLoong64,
                Architecture.X64 => coreInfo?.DownloadUrlLinux64,
                _ => null,
            };
        }
        else if (Utils.IsMacOS())
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => coreInfo?.DownloadUrlOSXArm64,
                Architecture.X64 => coreInfo?.DownloadUrlOSX64,
                _ => null,
            };
        }
        return await Task.FromResult("");
    }

    #endregion CheckUpdate private

    #region Geo private

    private List<FileDownloadRequest> GetGeoFilesRequest()
    {
        var geoUrl = string.IsNullOrEmpty(_config?.ConstItem.GeoSourceUrl)
            ? Global.GeoUrl
            : _config.ConstItem.GeoSourceUrl;

        List<string> files = ["geosite", "geoip"];
        return
        [
            .. from geoName in files
            let fileName = $"{geoName}.dat"
            let targetPath = Utils.GetBinPath($"{fileName}")
            let url = string.Format(geoUrl, geoName)
            select new FileDownloadRequest()
            {
                FileUrl = url,
                FilePath = targetPath,
                DisplayFileName = fileName,
            },
        ];
    }

    private List<FileDownloadRequest> GetOtherFilesRequest()
    {
        //If it is not in China area, no update is required
        if (_config.ConstItem.GeoSourceUrl.IsNotEmpty())
        {
            return [];
        }

        return
        [
            .. Global.OtherGeoUrls.Select(url =>
            {
                var fileName = Path.GetFileName(url);
                var targetPath = Utils.GetBinPath($"{fileName}");
                return new FileDownloadRequest()
                {
                    FileUrl = url,
                    FilePath = targetPath,
                    DisplayFileName = fileName,
                };
            }),
        ];
    }

    private async Task<List<FileDownloadRequest>> GetSrsFileAllRequest()
    {
        var geoipFiles = new List<string>();
        var geoSiteFiles = new List<string>();

        // Collect from routing rules
        var routingItems = await AppManager.Instance.RoutingItems();
        foreach (var routing in routingItems)
        {
            var rules = JsonUtils.Deserialize<List<RulesItem>>(routing.RuleSet);
            foreach (var item in rules ?? [])
            {
                AddPrefixedItems(item.Ip, Global.GeoIPPrefix, geoipFiles);
                AddPrefixedItems(item.Domain, Global.GeoSitePrefix, geoSiteFiles);
            }
        }

        // Collect from DNS configuration
        var dnsItem = await AppManager.Instance.GetDNSItem(ECoreType.sing_box);
        if (dnsItem != null)
        {
            ExtractDnsRuleSets(dnsItem.NormalDNS, geoipFiles, geoSiteFiles);
            ExtractDnsRuleSets(dnsItem.TunDNS, geoipFiles, geoSiteFiles);
        }

        // Append default items
        geoSiteFiles.AddRange(["google", "cn", "geolocation-cn", "category-ads-all"]);

        // Download files
        var path = Utils.GetBinPath("srss");
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }

        return
        [
            .. geoipFiles.Distinct().Select(f => (type: "geoip", file: f))
                .Concat(geoSiteFiles.Distinct().Select(f => (type: "geosite", file: f)))
                .Select(item => GetSrsFileRequest(item.type, item.file)),
        ];
    }

    private void AddPrefixedItems(List<string>? items, string prefix, List<string> output)
    {
        if (items == null)
        {
            return;
        }

        foreach (var item in items)
        {
            if (item.StartsWith(prefix))
            {
                output.Add(item.Substring(prefix.Length));
            }
        }
    }

    private void ExtractDnsRuleSets(string? dnsJson, List<string> geoipFiles, List<string> geoSiteFiles)
    {
        if (string.IsNullOrEmpty(dnsJson))
        {
            return;
        }

        try
        {
            var dns = JsonUtils.Deserialize<Dns4Sbox>(dnsJson);
            if (dns?.rules != null)
            {
                foreach (var rule in dns.rules)
                {
                    ExtractSrsRuleSets(rule, geoipFiles, geoSiteFiles);
                }
            }
        }
        catch { }
    }

    private void ExtractSrsRuleSets(Rule4Sbox? rule, List<string> geoipFiles, List<string> geoSiteFiles)
    {
        if (rule == null)
        {
            return;
        }

        AddPrefixedItems(rule.rule_set, "geosite-", geoSiteFiles);
        AddPrefixedItems(rule.rule_set, "geoip-", geoipFiles);

        // Handle nested rules recursively
        if (rule.rules != null)
        {
            foreach (var nestedRule in rule.rules)
            {
                ExtractSrsRuleSets(nestedRule, geoipFiles, geoSiteFiles);
            }
        }
    }

    private FileDownloadRequest GetSrsFileRequest(string type, string srsName)
    {
        var srsUrl = string.IsNullOrEmpty(_config.ConstItem.SrsSourceUrl)
                        ? Global.SingboxRulesetUrl
                        : _config.ConstItem.SrsSourceUrl;

        var fileName = $"{type}-{srsName}.srs";
        var targetPath = Path.Combine(Utils.GetBinPath("srss"), fileName);
        var url = string.Format(srsUrl, type, $"{type}-{srsName}", srsName);

        return new FileDownloadRequest()
        {
            FileUrl = url,
            FilePath = targetPath,
            DisplayFileName = fileName,
        };
    }

    /// <summary>
    /// Downloads one rule file and replaces the installed one when the new one is complete and different.
    /// </summary>
    private static async Task<(bool Changed, string? Error)> UpdateGeoFile(DownloadService downloadHandle, FileDownloadRequest request, bool blProxy, CancellationToken cancellationToken)
    {
        var tempFile = Utils.GetTempPath(Utils.GetGuid());
        try
        {
            var error = await downloadHandle.TryDownloadFile(request with { FilePath = tempFile }, blProxy, null, cancellationToken);
            if (error != null)
            {
                return (false, error);
            }
            if (!RuleFileUtils.IsValid(tempFile, request.FileName))
            {
                return (false, ResUI.MsgUpdateDamaged);
            }
            if (await IsSameFile(tempFile, request.FilePath, cancellationToken))
            {
                return (false, null);
            }

            var replacer = new FileReplacer();
            try
            {
                await replacer.Replace(tempFile, request.FilePath);
                replacer.Finish();
                return (true, null);
            }
            catch
            {
                replacer.Rollback();
                throw;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logging.SaveLog(_tag, ex);
            return (false, FileReplacer.GetReason(ex));
        }
        finally
        {
            FileReplacer.TryDelete(tempFile);
        }
    }

    private static async Task<bool> IsSameFile(string file1, string file2, CancellationToken cancellationToken)
    {
        if (!File.Exists(file2) || new FileInfo(file1).Length != new FileInfo(file2).Length)
        {
            return false;
        }
        await using var stream1 = File.OpenRead(file1);
        await using var stream2 = File.OpenRead(file2);
        var hash1 = await SHA256.HashDataAsync(stream1, cancellationToken);
        var hash2 = await SHA256.HashDataAsync(stream2, cancellationToken);
        return hash1.AsSpan().SequenceEqual(hash2);
    }

    #endregion Geo private

    private async Task UpdateFunc(bool notify, string msg)
    {
        await _updateFunc?.Invoke(notify, msg);
    }
}
