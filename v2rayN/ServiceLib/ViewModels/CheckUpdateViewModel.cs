namespace ServiceLib.ViewModels;

public partial class CheckUpdateViewModel : MyReactiveObject
{
    private const string _geo = "GeoFiles";
    private readonly ECoreType _v2rayN = ECoreType.v2rayN;
    private static readonly string _tag = "CheckUpdateViewModel";

    public EventChannel<RxVoid> ReloadRequested { get; } = new();

    public BulkObservableCollection<CheckUpdateModel> CheckUpdateModels { get; } = [];
    public ReactiveCommand<RxVoid, RxVoid> CheckUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> CheckOnlyCmd { get; }

    [Reactive] public partial bool EnableUpdateViaProxy { get; set; }

    public CheckUpdateViewModel()
    {
        _config = AppManager.Instance.Config;

        CheckUpdateCmd = ReactiveCommand.CreateFromTask(CheckUpdate);
        CheckUpdateCmd.ThrownExceptions.Subscribe(ex =>
        {
            Logging.SaveLog(_tag, ex);
            _ = UpdateView(_v2rayN, ex.Message);
        });

        CheckOnlyCmd = ReactiveCommand.CreateFromTask(CheckOnly);
        CheckOnlyCmd.ThrownExceptions.Subscribe(ex =>
        {
            Logging.SaveLog(_tag, ex);
            _ = UpdateView(_v2rayN, ex.Message);
        });

        EnableUpdateViaProxy = _config.CheckUpdateItem.UpdateViaProxy;

        this.WhenAnyValue(x => x.EnableUpdateViaProxy)
            .Subscribe(c => _ = OnUpdateViaProxyChanged());

        AppEvents.HasUpdateNotified
         .AsObservable()
         .ObserveOn(RxSchedulers.MainThreadScheduler)
         .Subscribe(bl => RefreshCheckUpdateItems(bl));

        RefreshCheckUpdateItems(true);
    }

    private void RefreshCheckUpdateItems(bool hasUpdate)
    {
        if (!hasUpdate)
        {
            return;
        }

        var models = CoreInfoManager.Instance.GetCheckUpdateCoreTypes()
                        .Select(t => GetCheckUpdateModel(t))
                        .ToList();

        models.Add(GetGeoFileCheckUpdateModel());

        CheckUpdateModels.ReplaceRange(models);
    }

    private CheckUpdateModel GetCheckUpdateModel(ECoreType coreType)
    {
        if (coreType == _v2rayN && Utils.IsPackagedInstall())
        {
            return new()
            {
                IsSelected = false,
                IsCheckPreRelease = false,
                ShowCheckPreRelease = false,
                CoreType = coreType,
                IsGeoFile = false,
                Remarks = ResUI.menuCheckUpdate + $" ({ResUI.MsgNotSupport})",
            };
        }

        AppManager.Instance.LastCheckUpdateResults.TryGetValue(coreType, out var lastResult);
        return new()
        {
            IsSelected = _config.CheckUpdateItem.SelectedCoreTypes?.Contains(coreType.ToString()) ?? true,
            IsCheckPreRelease = _config.CheckUpdateItem.CheckPreReleaseCoreTypes?.Contains(coreType.ToString()) ?? false,
            ShowCheckPreRelease = CoreInfoManager.Instance.GetCheckPreRelease(coreType, true),
            CoreType = coreType,
            IsGeoFile = false,
            Remarks = lastResult ?? ResUI.menuCheckUpdate,
        };
    }

    private CheckUpdateModel GetGeoFileCheckUpdateModel()
    {
        return new()
        {
            IsSelected = _config.CheckUpdateItem.SelectedCoreTypes?.Contains(_geo) ?? true,
            IsCheckPreRelease = false,
            ShowCheckPreRelease = false,
            CoreType = null,
            IsGeoFile = true,
            Remarks = ResUI.menuCheckUpdate,
        };
    }

    private async Task OnUpdateViaProxyChanged()
    {
        if (_config.CheckUpdateItem.UpdateViaProxy == EnableUpdateViaProxy)
        {
            return;
        }
        _config.CheckUpdateItem.UpdateViaProxy = EnableUpdateViaProxy;
        await SaveSelectedCoreTypes();
    }

    private async Task SaveSelectedCoreTypes()
    {
        _config.CheckUpdateItem.SelectedCoreTypes =
            CheckUpdateModels.Where(t => t.IsSelected == true)
                            .Select(t => t.CoreTypeForStorage)
                            .ToList();

        _config.CheckUpdateItem.CheckPreReleaseCoreTypes =
           CheckUpdateModels.Where(t => t.IsCheckPreRelease == true)
                           .Select(t => t.CoreTypeForStorage)
                           .ToList();

        await ConfigHandler.SaveConfig(_config);
    }

    private async Task CheckOnly()
    {
        await Task.Run(CheckOnlyTask);
    }

    private async Task CheckUpdate()
    {
        await Task.Run(CheckUpdateTask);
    }

    private async Task CheckOnlyTask()
    {
        await SaveSelectedCoreTypes();

        for (var k = CheckUpdateModels.Count - 1; k >= 0; k--)
        {
            var item = CheckUpdateModels[k];
            if (item.IsSelected != true)
            {
                continue;
            }

            await UpdateView(item.CoreType, "...");

            if (item.CoreType == null)
            {
                await UpdateView(item.CoreType, ResUI.menuCheckOnly + $" ({ResUI.MsgNotSupport})");
                continue;
            }

            var updateService = new UpdateService(_config, async (success, msg) => await Task.CompletedTask);
            var result = await updateService.CheckHasUpdateOnly(item.CoreType.Value, item.IsCheckPreRelease, EnableUpdateViaProxy);
            if (result.Success && result.Version != null)
            {
                await UpdateView(item.CoreType, string.Format(ResUI.MsgCheckUpdateHasNewVersion, item.DisplayName, result.Version));
            }
            else
            {
                await UpdateView(item.CoreType, result.Msg);
            }
        }
    }

    /// <summary>
    /// Everything is downloaded and tried first, while the connection keeps working. The core is stopped only
    /// when there is something to install, and it is started again whatever happens.
    /// </summary>
    private async Task CheckUpdateTask()
    {
        await SaveSelectedCoreTypes();

        var cores = new List<PreparedCore>();
        UpdatePackage? app = null;
        var geoUpdated = false;
        var allDone = true;
        foreach (var item in CheckUpdateModels.Where(t => t.IsSelected == true).Reverse().ToList())
        {
            await UpdateView(item.CoreType, "...");

            if (item.IsGeoFile || item.CoreType is not { } coreType)
            {
                geoUpdated = await new UpdateService(_config, (_, msg) => UpdateView(null, msg)).UpdateGeoFileAll(EnableUpdateViaProxy);
                continue;
            }
            if (coreType == _v2rayN && Utils.IsPackagedInstall())
            {
                await UpdateView(coreType, ResUI.MsgNotSupport);
                continue;
            }

            var isLatest = false;
            var package = await new UpdateService(_config, (success, msg) =>
            {
                isLatest |= success;
                return UpdateView(coreType, msg);
            }).DownloadUpdate(coreType, item.IsCheckPreRelease, EnableUpdateViaProxy);
            allDone &= isLatest || package != null;
            if (package == null)
            {
                continue;
            }
            if (coreType == _v2rayN)
            {
                app = package;
                continue;
            }

            await UpdateView(coreType, ResUI.MsgUpdateTesting);
            var (core, error) = await CoreInstallHandler.Prepare(package, CoreManager.Instance.GetConfigInUse(coreType));
            if (core == null)
            {
                allDone = false;
                await UpdateView(coreType, string.Format(ResUI.MsgUpdateKeptOld, error));
                continue;
            }
            cores.Add(core);
            await UpdateView(coreType, ResUI.MsgUpdateReady);
        }

        var isExiting = false;
        try
        {
            if (cores.Count > 0)
            {
                await CoreManager.Instance.CoreStop();
                foreach (var core in cores)
                {
                    var error = await CoreInstallHandler.Install(core);
                    allDone &= error == null;
                    await UpdateView(core.CoreType, error == null
                        ? string.Format(ResUI.MsgUpdateDone, core.Version.ToStandardVersionString("v"))
                        : string.Format(ResUI.MsgUpdateKeptOld, error));
                }
            }
            if (app != null)
            {
                isExiting = await RunInstaller(app.FileName);
            }
        }
        finally
        {
            if (!isExiting && (cores.Count > 0 || geoUpdated))
            {
                ReloadRequested.Publish();
            }
        }
        if (allDone)
        {
            AppEvents.HasUpdateNotified.Publish(false);
        }
    }

    /// <summary>
    /// UtCY ships as an installer. It upgrades the existing folder in place, keeps the
    /// configuration, and starts the app again.
    /// </summary>
    private async Task<bool> RunInstaller(string downloadedFile)
    {
        try
        {
            await UpdateView(_v2rayN, ResUI.MsgUpdateInstalling);
            var installer = Utils.GetTempPath($"{Global.AppName}-Setup.exe");
            File.Move(downloadedFile, installer, true);

            var target = Utils.GetBaseDirectory().TrimEnd('\\', '/');
            // ProcUtils.ProcessStart quotes the whole argument string, which the installer cannot parse
            using var process = Process.Start(new ProcessStartInfo(installer, $"/SILENT /NORESTART /RELAUNCH=1 /DIR=\"{target}\"")
            {
                UseShellExecute = true,
            });
            if (process == null)
            {
                await UpdateView(_v2rayN, ResUI.OperationFailed);
                return false;
            }
            await AppManager.Instance.AppExitAsync(true);
            return true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            await UpdateView(_v2rayN, ex.Message);
            return false;
        }
    }

    private async Task UpdateView(ECoreType? coreType, string msg)
    {
        var item = new CheckUpdateModel()
        {
            CoreType = coreType,
            IsGeoFile = coreType == null,
            Remarks = msg,
        };

        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            _ = UpdateViewResult(item);
        });
        await Task.CompletedTask;
    }

    public async Task UpdateViewResult(CheckUpdateModel model)
    {
        var found = CheckUpdateModels.FirstOrDefault(t => t.CoreType == model.CoreType && t.IsGeoFile == model.IsGeoFile);
        if (found == null)
        {
            return;
        }
        found.Remarks = model.Remarks;
        if (model.CoreType is { } coreType)
        {
            AppManager.Instance.SetLastCheckUpdateResult(coreType, model.Remarks ?? "");
        }
        await Task.CompletedTask;
    }
}
