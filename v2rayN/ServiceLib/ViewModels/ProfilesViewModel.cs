namespace ServiceLib.ViewModels;

public partial class ProfilesViewModel : MyReactiveObject
{
    public Interaction<string, bool> ShowYesNoInteraction { get; } = new();
    public Interaction<ProfileItem, bool> SaveFileDialogInteraction { get; } = new();
    public Interaction<string, RxVoid> SetClipboardDataInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> ProfilesFocusInteraction { get; } = new();
    public Interaction<string, RxVoid> ShareServerInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> DispatcherRefreshServersBizInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> AdjustMainLvColWidthInteraction { get; } = new();

    public EventChannel<RxVoid> ReloadRequested { get; } = new();
    public EventChannel<RxVoid> RefreshServersRequested { get; } = new();

    #region private prop

    private string _serverFilter = string.Empty;
    private readonly Dictionary<string, bool> _dicHeaderSort = new();
    private SpeedtestService? _speedtestService;
    private string? _pendingSelectIndexId;
    private const int HideBatchSize = 10;
    private readonly List<string> _pendingHideIds = new();
    private Dictionary<string, ProfileItemModel>? _profileItemCache;
    private bool _hideUnavailable;
    private bool _suppressAutoSelect;
    private bool _suppressAutoSelectOnce;

    #endregion private prop

    #region ObservableCollection

    public BulkObservableCollection<ProfileItemModel> ProfileItems { get; } = [];

    public BulkObservableCollection<SubItem> SubItems { get; } = [];

    [Reactive]
    public partial ProfileItemModel SelectedProfile { get; set; }

    public IList<ProfileItemModel> SelectedProfiles { get; set; }

    [Reactive]
    public partial SubItem SelectedSub { get; set; }

    [Reactive]
    public partial SubItem SelectedMoveToGroup { get; set; }

    [Reactive]
    public partial string ServerFilter { get; set; }

    [Reactive]
    public partial bool HideUnavailable { get; set; }

    #endregion ObservableCollection

    #region Menu

    //servers delete
    public ReactiveCommand<RxVoid, RxVoid> EditServerCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RemoveServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RemoveDuplicateServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> CopyServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SetDefaultServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ShareServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> GenGroupAllServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> GenGroupRegionServerCmd { get; }

    //servers move
    public ReactiveCommand<RxVoid, RxVoid> MoveTopCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> MoveUpCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveDownCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveBottomCmd { get; }
    public ReactiveCommand<SubItem, RxVoid> MoveToGroupCmd { get; }

    //servers ping
    public ReactiveCommand<RxVoid, RxVoid> MixedTestServerCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> TcpingServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RealPingServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> UdpTestServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SpeedServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> UnblockTestServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SortServerResultCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RemoveInvalidServerResultCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> KeepOnlyOkCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ServerSpeedtestStopCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> FastRealPingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ToggleHideUnavailableCmd { get; }

    //servers export
    public ReactiveCommand<RxVoid, RxVoid> Export2ClientConfigCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> Export2ClientConfigClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> Export2ShareUrlCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> Export2ShareUrlBase64Cmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> Export2InnerUriCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> AddSubCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> EditSubCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> DeleteSubCmd { get; }

    #endregion Menu

    #region Init

    public ProfilesViewModel()
    {
        _config = AppManager.Instance.Config;

        #region WhenAnyValue && ReactiveCommand

        var canEditRemove = this.WhenAnyValue(
           x => x.SelectedProfile,
           selectedSource => selectedSource != null && !selectedSource.IndexId.IsNullOrEmpty());

        this.WhenAnyValue(x => x.SelectedSub)
            .Where(y => y != null && !y.Remarks.IsNullOrEmpty() && _config.SubIndexId != y.Id)
            .SubscribeAsync(async _ => await SubSelectedChangedAsync());
        this.WhenAnyValue(x => x.SelectedMoveToGroup)
            .Where(y => y != null && !y.Remarks.IsNullOrEmpty())
            .SubscribeAsync(async _ => await MoveToGroup());

        this.WhenAnyValue(x => x.ServerFilter)
            .Where(y => y != null && _serverFilter != y)
            .SubscribeAsync(async _ => await ServerFilterChanged());
        this.WhenAnyValue(x => x.HideUnavailable)
            .Where(y => _hideUnavailable != y)
            .SubscribeAsync(async _ => await ApplyHideUnavailable());

        //servers delete
        EditServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditServerAsync();
        }, canEditRemove);
        RemoveServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RemoveServerAsync();
        }, canEditRemove);
        RemoveDuplicateServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RemoveDuplicateServer();
        });
        CopyServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await CopyServer();
        }, canEditRemove);
        SetDefaultServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SetDefaultServer();
        }, canEditRemove);
        ShareServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ShareServerAsync();
        }, canEditRemove);
        GenGroupAllServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await GenGroupAllServer();
        }, canEditRemove);
        GenGroupRegionServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await GenGroupRegionServer();
        }, canEditRemove);

        //servers move
        MoveTopCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveServer(EMove.Top);
        }, canEditRemove);
        MoveUpCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveServer(EMove.Up);
        }, canEditRemove);
        MoveDownCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveServer(EMove.Down);
        }, canEditRemove);
        MoveBottomCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveServer(EMove.Bottom);
        }, canEditRemove);
        MoveToGroupCmd = ReactiveCommand.CreateFromTask<SubItem>(async sub =>
        {
            SelectedMoveToGroup = sub;
        });

        //servers ping
        FastRealPingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.FastRealping);
        });
        MixedTestServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.Mixedtest);
        });
        TcpingServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.Tcping);
        }, canEditRemove);
        RealPingServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.Realping);
        }, canEditRemove);
        UdpTestServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.UdpTest);
        }, canEditRemove);
        SpeedServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.Speedtest);
        }, canEditRemove);
        UnblockTestServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ServerSpeedtest(ESpeedActionType.UnblockTest);
        });
        SortServerResultCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SortServer(nameof(EServerColName.DelayVal));
        });
        RemoveInvalidServerResultCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RemoveInvalidServerResult();
        });
        ServerSpeedtestStopCmd = ReactiveCommand.Create(() => ServerSpeedtestStop());
        KeepOnlyOkCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var removeIds = ProfileItems
                .Where(t => t.IndexId != Global.NoneNodeId && !(t.YouTubeStatus == 1 || t.NetflixStatus == 1 || t.GeminiStatus == 1 || t.ChatGptStatus == 1))
                .Select(t => t.IndexId)
                .ToList();
            if (removeIds.Count == 0)
            {
                NoticeManager.Instance.SendMessageEx(ResUI.SpNoProfilesWithoutOk);
                return;
            }
            if (await ShowYesNoInteraction.HandleSafe(string.Format(ResUI.SpKeepOkRemoveConfirm, removeIds.Count)) == false)
            {
                return;
            }
            var lstRemove = new List<ProfileItem>();
            foreach (var id in removeIds)
            {
                var item = await AppManager.Instance.GetProfileItem(id);
                if (item != null)
                {
                    lstRemove.Add(item);
                }
            }
            if (lstRemove.Count == 0)
            {
                return;
            }
            var activeRemoved = removeIds.Contains(_config.IndexId);
            await ConfigHandler.RemoveServers(_config, lstRemove);
            await RefreshServers();
            NoticeManager.Instance.SendMessageEx(string.Format(ResUI.SpKeepOkRemovedTip, lstRemove.Count));
            if (activeRemoved)
            {
                Reload();
            }
        });
        ToggleHideUnavailableCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            HideUnavailable = !HideUnavailable;
            await Task.CompletedTask;
        });
        //servers export
        Export2ClientConfigCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await Export2ClientConfigAsync(false);
        }, canEditRemove);
        Export2ClientConfigClipboardCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await Export2ClientConfigAsync(true);
        }, canEditRemove);
        Export2ShareUrlCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await Export2ShareUrlAsync(false);
        }, canEditRemove);
        Export2ShareUrlBase64Cmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await Export2ShareUrlAsync(true);
        }, canEditRemove);
        Export2InnerUriCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await Export2InnerUrlAsync();
        }, canEditRemove);

        //Subscription
        AddSubCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(true);
        });
        EditSubCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(false);
        });
        DeleteSubCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await DeleteSubAsync();
        });

        #endregion WhenAnyValue && ReactiveCommand

        #region AppEvents

        AppEvents.DispatcherStatisticsRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async result => await UpdateStatistics(result));

        AppEvents.UnblockTestCurrentGroupRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => UnblockTestWholeList());

        #endregion AppEvents

        _ = Init();
    }

    private async Task Init()
    {
        SelectedProfile = new();
        SelectedSub = new();
        SelectedMoveToGroup = new();
        _hideUnavailable = _config.UiItem.HideUnavailable;
        HideUnavailable = _hideUnavailable;

        await RefreshSubscriptions();
        //await RefreshServers();
    }

    #endregion Init

    #region Actions

    private void Reload()
    {
        ReloadRequested.Publish();
    }

    public async Task SetSpeedTestResult(SpeedTestResult result)
    {
        if (result.IndexId.IsNullOrEmpty())
        {
            if (result.Delay.StartsWith(ResUI.SpeedtestingCompleted))
            {
                FlushHiddenBatch();
                foreach (var it in ProfileItems)
                {
                    if (it.YouTubeStatus == 5)
                    {
                        it.YouTubeStatus = 0;
                        it.YouTubeText = GetUnblockWord(0);
                    }
                    if (it.NetflixStatus == 5)
                    {
                        it.NetflixStatus = 0;
                        it.NetflixText = GetUnblockWord(0);
                    }
                    if (it.GeminiStatus == 5)
                    {
                        it.GeminiStatus = 0;
                        it.GeminiText = GetUnblockWord(0);
                    }
                    if (it.ChatGptStatus == 5)
                    {
                        it.ChatGptStatus = 0;
                        it.ChatGptText = GetUnblockWord(0);
                    }
                }
            }
            NoticeManager.Instance.SendMessageEx(result.Delay);
            NoticeManager.Instance.Enqueue(result.Delay);
            return;
        }
        var item = FindProfileItemById(result.IndexId);
        if (item == null)
        {
            return;
        }

        if (result.Delay.IsNotEmpty())
        {
            item.Delay = result.Delay.ToInt();
            item.DelayVal = TestFailReason.FormatDelay(item.Delay, result.DelayReason);
            if (HideUnavailable && item.Delay < 0)
            {
                _pendingHideIds.Add(result.IndexId);
                if (_pendingHideIds.Count >= HideBatchSize)
                {
                    FlushHiddenBatch();
                }
            }
        }
        if (result.Speed.IsNotEmpty())
        {
            item.SpeedVal = result.Speed ?? string.Empty;
        }
        if (result.IpInfo.IsNotEmpty())
        {
            item.IpInfo = result.IpInfo ?? string.Empty;
        }
        if (result.Country.IsNotEmpty() || (result.Delay.IsNotEmpty() && result.Delay.ToInt() != 0))
        {
            item.Country = CountryHint.Display(result.Country, result.Delay.IsNotEmpty() ? result.Delay.ToInt() : 0);
        }
        if (result.Unblock != null)
        {
            var unblock = result.Unblock;
            var yt = unblock.Services.FirstOrDefault(t => t.Service == "YouTube");
            var nf = unblock.Services.FirstOrDefault(t => t.Service == "Netflix");
            var gem = unblock.Services.FirstOrDefault(t => t.Service == "Gemini");
            var chat = unblock.Services.FirstOrDefault(t => t.Service == "ChatGPT");
            item.YouTubeStatus = yt == null ? 0 : (int)yt.Status;
            item.NetflixStatus = nf == null ? 0 : (int)nf.Status;
            item.GeminiStatus = gem == null ? 0 : (int)gem.Status;
            item.ChatGptStatus = chat == null ? 0 : (int)chat.Status;
            item.YouTubeText = GetUnblockWord(item.YouTubeStatus);
            item.NetflixText = GetUnblockWord(item.NetflixStatus);
            item.GeminiText = GetUnblockWord(item.GeminiStatus);
            item.ChatGptText = GetUnblockWord(item.ChatGptStatus);
            item.ExitIpU = unblock.ExitIp;
            item.ExitCountryU = unblock.ExitCountry;
        }
        await Task.CompletedTask;
    }

    private void FlushHiddenBatch()
    {
        if (_pendingHideIds.Count == 0)
        {
            return;
        }
        var hideSet = _pendingHideIds.ToHashSet();
        _pendingHideIds.Clear();
        if (!HideUnavailable)
        {
            return;
        }
        var remaining = ProfileItems.Where(t => !hideSet.Contains(t.IndexId)).ToList();
        if (remaining.Count == ProfileItems.Count)
        {
            return;
        }
        ProfileItems.ReplaceRange(remaining);
        InvalidateProfileItemCache();
    }

    private static string GetUnblockWord(int status)
    {
        return status switch
        {
            1 => "OK",
            2 => "LOCK",
            3 => "RISK",
            4 => "FAIL",
            5 => ResUI.SpTestingWord,
            _ => "—"
        };
    }

    private ProfileItemModel? FindProfileItemById(string? indexId)
    {
        if (indexId.IsNullOrEmpty())
        {
            return null;
        }
        var cache = _profileItemCache;
        if (cache == null || cache.Count != ProfileItems.Count)
        {
            cache = new Dictionary<string, ProfileItemModel>(ProfileItems.Count);
            foreach (var it in ProfileItems)
            {
                if (!it.IndexId.IsNullOrEmpty())
                {
                    cache.TryAdd(it.IndexId, it);
                }
            }
            _profileItemCache = cache;
        }
        return cache.TryGetValue(indexId, out var item) ? item : null;
    }

    private void InvalidateProfileItemCache()
    {
        _profileItemCache = null;
    }

    public async Task UpdateStatistics(ServerSpeedItem update)
    {
        if (!_config.GuiItem.EnableStatistics
            || DateTime.Now.Second % 3 != 0)
        {
            return;
        }

        try
        {
            var item = FindProfileItemById(update.IndexId);
            if (item != null)
            {
                var todayDown = $"{Utils.HumanFy(update.ProxyDown)}/s";
                if (item.TodayDown != todayDown)
                {
                    item.TodayDown = todayDown;
                }
                var todayUp = $"{Utils.HumanFy(update.ProxyUp)}/s";
                if (item.TodayUp != todayUp)
                {
                    item.TodayUp = todayUp;
                }
                if ((update.ProxyUp + update.ProxyDown) > 0)
                {
                    var totalDown = Utils.HumanFy(update.TotalDown);
                    if (item.TotalDown != totalDown)
                    {
                        item.TotalDown = totalDown;
                    }
                    var totalUp = Utils.HumanFy(update.TotalUp);
                    if (item.TotalUp != totalUp)
                    {
                        item.TotalUp = totalUp;
                    }
                }
            }
        }
        catch
        {
        }
        await Task.CompletedTask;
    }

    #endregion Actions

    #region Servers && Groups

    private async Task SubSelectedChangedAsync()
    {
        _config.SubIndexId = SelectedSub?.Id;

        await RefreshServers();

        await ProfilesFocusInteraction.HandleSafe(RxVoid.Default);
    }

    private async Task ServerFilterChanged()
    {
        _serverFilter = ServerFilter;
        if (_serverFilter.IsNullOrEmpty())
        {
            await RefreshServers();
        }
    }

    private async Task ApplyHideUnavailable()
    {
        _hideUnavailable = HideUnavailable;
        _config.UiItem.HideUnavailable = HideUnavailable;
        await ConfigHandler.SaveConfig(_config);
        if (HideUnavailable)
        {
            if (ProfileItems.Any(t => t.Delay < 0))
            {
                ProfileItems.ReplaceRange(ProfileItems.Where(t => t.Delay >= 0).ToList());
                InvalidateProfileItemCache();
            }
        }
        else
        {
            await RefreshServers();
        }
    }

    public async Task RefreshServers()
    {
        RefreshServersRequested.Publish();

        // await Task.Delay(200);

        await Task.CompletedTask;
    }

    public async Task RefreshServersBiz()
    {
        var lstModel = await GetProfileItemsEx(_config.SubIndexId, _serverFilter);

        var suppressAutoSelect = _suppressAutoSelect || _suppressAutoSelectOnce;
        _suppressAutoSelectOnce = false;

        ProfileItems.ReplaceRange(lstModel ?? []);
        InvalidateProfileItemCache();
        if (lstModel?.Count > 0)
        {
            ProfileItemModel? selected = null;
            if (!_pendingSelectIndexId.IsNullOrEmpty())
            {
                selected = lstModel.FirstOrDefault(t => t.IndexId == _pendingSelectIndexId);
                _pendingSelectIndexId = null;
            }
            if (selected == null && !suppressAutoSelect)
            {
                selected = lstModel.FirstOrDefault(t => t.IndexId == _config.IndexId);
                SelectedProfile = selected ?? lstModel.First();
            }
            else if (selected != null)
            {
                SelectedProfile = selected;
            }
        }

        await DispatcherRefreshServersBizInteraction.HandleSafe(RxVoid.Default);
    }

    public void ClearSelection()
    {
        _suppressAutoSelect = true;
        SelectedProfiles = [];
        SelectedProfile = null;
    }

    public void ResumeAutoSelect()
    {
        _suppressAutoSelect = false;
    }

    public async Task RefreshSubscriptions()
    {
        var subItems = await AppManager.Instance.SubItems();
        subItems.Insert(0, new SubItem { Remarks = ResUI.AllGroupServers });

        SubItems.ReplaceRange(subItems);

        SelectedSub = (_config.SubIndexId.IsNotEmpty()
                        ? subItems.FirstOrDefault(t => t.Id == _config.SubIndexId)
                        : null) ?? subItems.FirstOrDefault();
    }

    public async Task AdjustMainLvColWidth()
    {
        await AdjustMainLvColWidthInteraction.HandleSafe(RxVoid.Default);
    }

    private async Task<List<ProfileItemModel>?> GetProfileItemsEx(string subid, string filter)
    {
        var lstModel = await AppManager.Instance.ProfileModels(_config.SubIndexId, filter);

        await ConfigHandler.SetDefaultServer(_config, lstModel);

        var lstServerStat = (_config.GuiItem.EnableStatistics ? StatisticsManager.Instance.ServerStat : null) ?? [];
        var lstProfileExs = await ProfileExManager.Instance.GetProfileExs();
        lstModel = (from t in lstModel
                    join t2 in lstServerStat on t.IndexId equals t2.IndexId into t2b
                    from t22 in t2b.DefaultIfEmpty()
                    join t3 in lstProfileExs on t.IndexId equals t3.IndexId into t3b
                    from t33 in t3b.DefaultIfEmpty()
                    select new ProfileItemModel
                    {
                        IndexId = t.IndexId,
                        ConfigType = t.ConfigType,
                        Remarks = t.Remarks,
                        Address = t.Address,
                        Port = t.Port,
                        //Security = t.Security,
                        Network = t.Network,
                        StreamSecurity = t.StreamSecurity,
                        Subid = t.Subid,
                        SubRemarks = t.SubRemarks,
                        IsActive = t.IndexId == _config.IndexId,
                        Sort = t33?.Sort ?? 0,
                        Delay = t33?.Delay ?? 0,
                        Speed = t33?.Speed ?? 0,
                        DelayVal = TestFailReason.FormatDelay(t33?.Delay ?? 0, t33?.DelayReason),
                        SpeedVal = t33?.Speed > 0 ? $"{t33?.Speed}" : t33?.Message ?? string.Empty,
                        IpInfo = t33?.IpInfo ?? string.Empty,
                        Country = CountryHint.Display(t33?.Country, t33?.Delay ?? 0),
                        TodayDown = string.Empty,
                        TodayUp = string.Empty,
                        TotalDown = t22 == null ? "" : Utils.HumanFy(t22.TotalDown),
                        TotalUp = t22 == null ? "" : Utils.HumanFy(t22.TotalUp)
                    }).OrderBy(t => t.Sort).ToList();

        if (HideUnavailable)
        {
            lstModel = lstModel.Where(t => t.Delay >= 0).ToList();
        }

        foreach (var it in lstModel)
        {
            var unblock = ProfileExManager.Instance.GetUnblock(it.IndexId);
            if (unblock == null)
            {
                continue;
            }

            it.YouTubeStatus = unblock.YouTubeStatus;
            it.NetflixStatus = unblock.NetflixStatus;
            it.GeminiStatus = unblock.GeminiStatus;
            it.ChatGptStatus = unblock.ChatGptStatus;
            it.YouTubeText = GetUnblockWord(unblock.YouTubeStatus);
            it.NetflixText = GetUnblockWord(unblock.NetflixStatus);
            it.GeminiText = GetUnblockWord(unblock.GeminiStatus);
            it.ChatGptText = GetUnblockWord(unblock.ChatGptStatus);
            it.ExitIpU = unblock.ExitIp;
            it.ExitCountryU = unblock.ExitCountry;
        }

        // PattN: an Aether row names its tunnel from the outside in, with the WARP protocol as the editor names it, in
        // the Network column (design 3.8, PattNG serverProtocolDescription); its profiles are read in one batch.
        var aetherRows = lstModel.Where(t => t.ConfigType == EConfigType.Aether).ToList();
        if (aetherRows.Count > 0)
        {
            var aetherProfiles = await AppManager.Instance.GetProfileItemsByIndexIdsAsMap(aetherRows.Select(t => t.IndexId));
            foreach (var row in aetherRows)
            {
                if (aetherProfiles.TryGetValue(row.IndexId, out var profile))
                {
                    row.Network = AetherCore.Of(profile, AetherPorts.DefaultListenPort).PathLabel(AetherLabels.ProtocolLabel);
                }
            }
        }

        return lstModel;
    }

    #endregion Servers && Groups

    #region Add Servers

    private async Task<List<ProfileItem>?> GetProfileItems(bool latest)
    {
        var lstSelected = new List<ProfileItem>();
        if (SelectedProfiles == null || SelectedProfiles.Count <= 0)
        {
            return null;
        }

        var orderProfiles = SelectedProfiles?.OrderBy(t => t.Sort).ToList();
        if (latest)
        {
            lstSelected.AddRange(await AppManager.Instance.GetProfileItemsOrderedByIndexIds(orderProfiles.Select(sp => sp?.IndexId)));
        }
        else
        {
            lstSelected = JsonUtils.Deserialize<List<ProfileItem>>(JsonUtils.Serialize(orderProfiles));
        }

        return lstSelected;
    }

    public async Task EditServerAsync()
    {
        if (string.IsNullOrEmpty(SelectedProfile?.IndexId) || SelectedProfile.IndexId == Global.NoneNodeId)
        {
            return;
        }
        var item = await AppManager.Instance.GetProfileItem(SelectedProfile?.IndexId);
        if (item is null)
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }
        var eConfigType = item.ConfigType;

        bool? ret = false;
        if (eConfigType is EConfigType.Custom or EConfigType.Outbound)
        {
            var addServer2ViewModel = new AddServer2ViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServer2ViewModel);
        }
        else if (eConfigType.IsGroupType())
        {
            var addGroupServerViewModel = new AddGroupServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addGroupServerViewModel);
        }
        // PattN: an Aether profile opens its own editor (design 3.1)
        else if (eConfigType == EConfigType.Aether)
        {
            var addServerAetherViewModel = new AddServerAetherViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServerAetherViewModel);
        }
        else
        {
            var addServerViewModel = new AddServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServerViewModel);
        }
        if (ret == true)
        {
            await RefreshServers();
            if (item.IndexId == _config.IndexId)
            {
                Reload();
            }
        }
    }

    public async Task RemoveServerAsync()
    {
        var lstSelected = await GetProfileItems(true);
        if (lstSelected == null)
        {
            return;
        }
        if (await ShowYesNoInteraction.HandleSafe(string.Format(ResUI.SpRemoveSelectedConfirm, lstSelected.Count)) == false)
        {
            return;
        }
        var exists = lstSelected.Exists(t => t.IndexId == _config.IndexId);

        await ConfigHandler.RemoveServers(_config, lstSelected);
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        if (lstSelected.Count == ProfileItems.Count)
        {
            ProfileItems.Clear();
            InvalidateProfileItemCache();
        }
        await RefreshServers();
        if (exists)
        {
            Reload();
        }
    }

    private async Task RemoveDuplicateServer()
    {
        var count = await ConfigHandler.CountDuplicateServers(_config, _config.SubIndexId);
        if (count == 0)
        {
            NoticeManager.Instance.SendMessageEx(ResUI.SpNoDuplicateProfiles);
            return;
        }
        if (await ShowYesNoInteraction.HandleSafe(string.Format(ResUI.SpRemoveDuplicatesConfirm, count)) == false)
        {
            return;
        }

        var tuple = await ConfigHandler.DedupServerList(_config, _config.SubIndexId);
        if (tuple.Item1 > 0 || tuple.Item2 > 0)
        {
            await RefreshServers();
            Reload();
        }
        NoticeManager.Instance.Enqueue(string.Format(ResUI.RemoveDuplicateServerResult, tuple.Item1, tuple.Item2));
    }

    private async Task CopyServer()
    {
        var lstSelected = await GetProfileItems(false);
        if (lstSelected == null)
        {
            return;
        }
        if (await ConfigHandler.CopyServer(_config, lstSelected) == 0)
        {
            await RefreshServers();
            NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        }
    }

    public async Task SetDefaultServer()
    {
        if (SelectedProfile == null || SelectedProfile.IndexId.IsNullOrEmpty())
        {
            return;
        }
        if (SelectedProfile.IndexId == Global.NoneNodeId)
        {
            ClearSelection();
            await ReleaseActiveServer();
            return;
        }
        await SetDefaultServer(SelectedProfile.IndexId);
    }

    public async Task SetDefaultServer(string? indexId)
    {
        if (indexId.IsNullOrEmpty())
        {
            return;
        }
        if (indexId == _config.IndexId)
        {
            return;
        }
        var item = await AppManager.Instance.GetProfileItem(indexId);
        if (item is null)
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }

        if (await ConfigHandler.SetDefaultServerIndex(_config, indexId) == 0)
        {
            await RefreshServers();
            Reload();
        }
    }

    public async Task ReleaseActiveServer()
    {
        _config.IndexId = string.Empty;
        await ConfigHandler.SaveConfig(_config);
        await SysProxyHandler.UpdateSysProxy(_config, true);
        await CoreManager.Instance.CoreStop();
        await RefreshServers();
    }

    public async Task ShareServerAsync()
    {
        var item = await AppManager.Instance.GetProfileItem(SelectedProfile?.IndexId);
        if (item is null)
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }
        var url = FmtHandler.GetShareUri(item);
        if (url.IsNullOrEmpty())
        {
            return;
        }

        await ShareServerInteraction.HandleSafe(url);
    }

    private async Task GenGroupAllServer()
    {
        var ret = await ConfigHandler.AddGroupAllServer(_config, SelectedSub);
        if (ret.Success != true)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            return;
        }
        _pendingSelectIndexId = ret.Data?.ToString();
        await RefreshServers();
    }

    private async Task GenGroupRegionServer()
    {
        var ret = await ConfigHandler.AddGroupRegionServer(_config, SelectedSub);
        if (ret.Success != true)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            return;
        }
        var indexIdList = ret.Data as List<string>;
        _pendingSelectIndexId = indexIdList?.FirstOrDefault();
        await RefreshServers();
    }

    public async Task SortServer(string colName)
    {
        if (colName.IsNullOrEmpty())
        {
            return;
        }

        _dicHeaderSort.TryAdd(colName, true);
        _dicHeaderSort.TryGetValue(colName, out var asc);
        if (await ConfigHandler.SortServers(_config, _config.SubIndexId, colName, asc) != 0)
        {
            return;
        }
        _dicHeaderSort[colName] = !asc;
        _suppressAutoSelectOnce = true;
        await RefreshServers();
    }

    public async Task RemoveInvalidServerResult()
    {
        var lstModel = await AppManager.Instance.ProfileModels(_config.SubIndexId, "");
        lstModel.RemoveAll(t => t.ConfigType.IsComplexType());
        var lstProfileExs = await ProfileExManager.Instance.GetProfileExs();
        var count = (from t in lstModel
                     join t2 in lstProfileExs on t.IndexId equals t2.IndexId
                     where t2.Delay == -1
                     select t).Count();
        if (count == 0)
        {
            NoticeManager.Instance.SendMessageEx(ResUI.SpNoUnavailableProfiles);
            return;
        }
        if (await ShowYesNoInteraction.HandleSafe(string.Format(ResUI.SpRemoveUnavailableConfirm, count)) == false)
        {
            return;
        }
        var removedCount = await ConfigHandler.RemoveInvalidServerResult(_config, _config.SubIndexId);
        await RefreshServers();
        NoticeManager.Instance.SendMessageEx(string.Format(ResUI.RemoveInvalidServerResultTip, removedCount));
    }

    //move server
    private async Task MoveToGroup()
    {
        var lstSelected = await GetProfileItems(true);
        if (lstSelected == null)
        {
            return;
        }

        await ConfigHandler.MoveToGroup(_config, lstSelected, SelectedMoveToGroup.Id);
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);

        await RefreshServers();
        SelectedMoveToGroup = null;
        SelectedMoveToGroup = new();
    }

    public async Task MoveServer(EMove eMove)
    {
        var lstProfile = ProfileItems?.Select(t => t.IndexId).ToList() ?? [];
        var index = lstProfile.IndexOf(SelectedProfile?.IndexId);
        if (index < 0)
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }

        if (await ConfigHandler.MoveServer(_config, lstProfile, index, eMove) == 0)
        {
            await RefreshServers();
        }
    }

    public async Task MoveServerTo(int startIndex, ProfileItemModel targetItem)
    {
        var targetIndex = ProfileItems.IndexOf(targetItem);
        if (startIndex >= 0 && targetIndex >= 0 && startIndex != targetIndex)
        {
            var lstProfile = ProfileItems?.Select(t => t.IndexId).ToList() ?? [];
            if (await ConfigHandler.MoveServer(_config, lstProfile, startIndex, EMove.Position, targetIndex) == 0)
            {
                await RefreshServers();
            }
        }
    }

    public async Task MoveServersTo(
        IReadOnlyList<int> sourceIndices,
        int insertIndex)
    {
        if (sourceIndices.Count == 0 ||
            insertIndex < 0 ||
            insertIndex > ProfileItems.Count)
        {
            return;
        }

        var orderedProfileIds = ProfileItems
            .Select(item => item.IndexId)
            .ToList();

        var result = await ConfigHandler.MoveServersTo(
            _config,
            orderedProfileIds,
            sourceIndices,
            insertIndex);

        if (result == 0)
        {
            await RefreshServers();
        }
    }

    public async Task ServerSpeedtest(ESpeedActionType actionType)
    {
        List<ProfileItem>? lstSelected;
        if (actionType is ESpeedActionType.Mixedtest or ESpeedActionType.FastRealping)
        {
            if (actionType == ESpeedActionType.FastRealping)
            {
                actionType = ESpeedActionType.Realping;
            }

            lstSelected = JsonUtils.Deserialize<List<ProfileItem>>(JsonUtils.Serialize(ProfileItems?.OrderBy(t => t.Sort).ToList()));
        }
        else if (actionType is ESpeedActionType.UnblockTest)
        {
            lstSelected = await GetProfileItems(false);
            if (lstSelected is null || lstSelected.Count <= 0)
            {
                lstSelected = JsonUtils.Deserialize<List<ProfileItem>>(JsonUtils.Serialize(ProfileItems?.OrderBy(t => t.Sort).ToList()));
            }
        }
        else
        {
            lstSelected = await GetProfileItems(false);
        }

        if (lstSelected is null || lstSelected.Count <= 0)
        {
            return;
        }

        _speedtestService ??= new SpeedtestService(_config, async (SpeedTestResult result) =>
        {
            RxSchedulers.MainThreadScheduler.Schedule(() =>
            {
                _ = SetSpeedTestResult(result);
            });
            await Task.CompletedTask;
        });
        _speedtestService?.RunLoop(actionType, lstSelected);
    }

    private void UnblockTestWholeList()
    {
        var lstSelected = JsonUtils.Deserialize<List<ProfileItem>>(JsonUtils.Serialize(ProfileItems?.OrderBy(t => t.Sort).ToList()));
        if (lstSelected is null || lstSelected.Count <= 0)
        {
            return;
        }

        _speedtestService ??= new SpeedtestService(_config, async (SpeedTestResult result) =>
        {
            RxSchedulers.MainThreadScheduler.Schedule(() =>
            {
                _ = SetSpeedTestResult(result);
            });
            await Task.CompletedTask;
        });
        _speedtestService?.RunLoop(ESpeedActionType.UnblockTest, lstSelected);
    }

    public void ServerSpeedtestStop()
    {
        _speedtestService?.ExitLoop();
    }

    private async Task Export2ClientConfigAsync(bool blClipboard)
    {
        var item = await AppManager.Instance.GetProfileItem(SelectedProfile?.IndexId);
        if (item is null)
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }

        var (context, validatorResult) = await CoreConfigContextBuilder.Build(_config, item);
        if (NoticeManager.Instance.NotifyValidatorResult(validatorResult) && !validatorResult.Success)
        {
            return;
        }

        if (blClipboard)
        {
            var result = await CoreConfigHandler.GenerateClientConfig(context, null);
            if (result.Success != true)
            {
                NoticeManager.Instance.Enqueue(result.Msg);
            }
            else
            {
                await SetClipboardDataInteraction.HandleSafe((string)result.Data);
                NoticeManager.Instance.SendMessage(ResUI.OperationSuccess);
            }
        }
        else
        {
            await SaveFileDialogInteraction.HandleSafe(item);
        }
    }

    public async Task Export2ClientConfigResult(string fileName, ProfileItem item)
    {
        if (fileName.IsNullOrEmpty())
        {
            return;
        }
        var (context, validatorResult) = await CoreConfigContextBuilder.Build(_config, item);
        if (NoticeManager.Instance.NotifyValidatorResult(validatorResult) && !validatorResult.Success)
        {
            return;
        }
        var result = await CoreConfigHandler.GenerateClientConfig(context, fileName);
        if (result.Success != true)
        {
            NoticeManager.Instance.Enqueue(result.Msg);
        }
        else
        {
            NoticeManager.Instance.SendMessageAndEnqueue(string.Format(ResUI.SaveClientConfigurationIn, fileName));
        }
    }

    public async Task Export2ShareUrlAsync(bool blEncode)
    {
        var lstSelected = await GetProfileItems(true);
        if (lstSelected == null)
        {
            return;
        }

        StringBuilder sb = new();
        foreach (var it in lstSelected)
        {
            var url = FmtHandler.GetShareUri(it);
            if (url.IsNullOrEmpty())
            {
                continue;
            }
            sb.Append(url);
            sb.AppendLine();
        }
        if (sb.Length > 0)
        {
            if (blEncode)
            {
                await SetClipboardDataInteraction.HandleSafe(Utils.Base64Encode(sb.ToString()));
            }
            else
            {
                await SetClipboardDataInteraction.HandleSafe(sb.ToString());
            }
            NoticeManager.Instance.SendMessage(ResUI.BatchExportURLSuccessfully);
        }
    }

    public async Task Export2InnerUrlAsync()
    {
        var lstSelected = await GetProfileItems(true);
        if (lstSelected == null)
        {
            return;
        }

        var result = string.Empty;

        await Task.Run(() =>
        {
            result = InnerFmt.ToUri(lstSelected);
        });

        if (!result.IsNullOrEmpty())
        {
            await SetClipboardDataInteraction.HandleSafe(result);
            NoticeManager.Instance.SendMessage(ResUI.BatchExportURLSuccessfully);
        }
        else
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
    }

    #endregion Add Servers

    #region Subscription

    private async Task EditSubAsync(bool blNew)
    {
        SubItem item;
        if (blNew)
        {
            item = new();
        }
        else
        {
            item = await AppManager.Instance.GetSubItem(_config.SubIndexId);
            if (item is null)
            {
                return;
            }
        }
        var subEditViewModel = new SubEditViewModel(item);
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(subEditViewModel) == true)
        {
            await RefreshSubscriptions();
            await SubSelectedChangedAsync();
        }
    }

    private async Task DeleteSubAsync()
    {
        var item = await AppManager.Instance.GetSubItem(_config.SubIndexId);
        if (item is null)
        {
            return;
        }

        if (await ShowYesNoInteraction.HandleSafe(ResUI.RemoveServer) == false)
        {
            return;
        }
        await ConfigHandler.DeleteSubItem(_config, item.Id);

        await RefreshSubscriptions();
        await SubSelectedChangedAsync();
    }

    #endregion Subscription
}
