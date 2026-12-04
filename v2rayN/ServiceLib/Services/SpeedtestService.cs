using ServiceLib.UdpTest;

namespace ServiceLib.Services;

public class SpeedtestService(Config config, Func<SpeedTestResult, Task> updateFunc)
{
    private static readonly string _tag = "SpeedtestService";
    private readonly Config? _config = config;
    private readonly Func<SpeedTestResult, Task>? _updateFunc = updateFunc;
    private readonly Lock _runLock = new();
    private readonly List<CancellationTokenSource> _runCtsList = [];
    private readonly int _speedTestPageSize = config.SpeedTestItem.SpeedTestPageSize ?? Global.SpeedTestPageSize;
    private readonly TimeSpan _delayInterval = TimeSpan.FromSeconds(config.SpeedTestItem.SpeedTestDelayInterval ?? 1);

    public Task RunLoop(ESpeedActionType actionType, List<ProfileItem> selecteds, CancellationToken ct = default)
    {
        CancellationTokenSource runCts;

        lock (_runLock)
        {
            runCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            _runCtsList.Add(runCts);
        }

        return RunLoopAsync(actionType, selecteds, runCts);
    }

    public void ExitLoop()
    {
        var counter = 0;
        List<CancellationTokenSource> listToCancel;

        lock (_runLock)
        {
            listToCancel = _runCtsList.ToList();
            counter = listToCancel.Count;
        }

        foreach (var cts in listToCancel)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Ignored
            }
        }

        if (counter > 0)
        {
            _ = UpdateFunc("", ResUI.SpeedtestingStop);
        }
    }

    private async Task RunLoopAsync(ESpeedActionType actionType, List<ProfileItem> selecteds, CancellationTokenSource runCts)
    {
        try
        {
            await RunAsync(actionType, selecteds, runCts.Token);
        }
        catch (OperationCanceledException) when (runCts.IsCancellationRequested)
        {
            // Ignored
        }
        finally
        {
            try
            {
                await ProfileExManager.Instance.SaveTo();
            }
            finally
            {
                await UpdateFunc("", $"{ResUI.SpeedtestingCompleted} - {GetActionDisplayName(actionType)}");
            }

            lock (_runLock)
            {
                _runCtsList.Remove(runCts);
            }

            runCts.Dispose();
        }
    }

    private static string GetActionDisplayName(ESpeedActionType actionType)
    {
        return actionType switch
        {
            ESpeedActionType.Tcping => "TCPing",
            ESpeedActionType.Realping => "Real ping",
            ESpeedActionType.Speedtest => "Speed test",
            ESpeedActionType.Mixedtest => "Mixed test",
            ESpeedActionType.UnblockTest => "Bunny Test",
            _ => actionType.ToString(),
        };
    }

    private async Task WaitDnsAutoSelectAsync()
    {
        if (DnsProbeService.IsReady)
        {
            return;
        }
        var waitTask = DnsProbeService.WaitReadyAsync();
        var completed = await Task.WhenAny(waitTask, Task.Delay(200)).ConfigureAwait(false);
        if (completed != waitTask)
        {
            _ = UpdateFunc("", ResUI.SpDnsAutoSelecting);
            await waitTask.ConfigureAwait(false);
        }
    }

    private async Task RunAsync(ESpeedActionType actionType, List<ProfileItem> selecteds, CancellationToken ct = default)
    {
        try
        {
            await WaitDnsAutoSelectAsync().ConfigureAwait(false);
        }
        catch
        {
        }
        var lstSelected = await GetClearItem(actionType, selecteds);
        var completedIds = new ConcurrentDictionary<string, byte>();
        // PattN: what needs an Aether core leaves the batch, and is tested one at a time after the rest (design 2.12.1)
        List<ServerTestItem> lstAether = [];

        try
        {
            // PattN: inside the try, so that a failed lookup of the stored profiles is logged and shown as the run's failure
            lstAether = await AetherCandidates().TakeAsync(actionType, lstSelected);
            switch (actionType)
            {
                case ESpeedActionType.Tcping:
                    await RunTcpingAsync(lstSelected, completedIds, ct);
                    break;

                case ESpeedActionType.Realping:
                    await RunRealPingBatchAsync(lstSelected, completedIds, 0, ct);
                    break;

                case ESpeedActionType.UdpTest:
                    await RunUdpTestBatchAsync(lstSelected, completedIds, 0, ct);
                    break;

                case ESpeedActionType.Speedtest:
                    await RunMixedTestAsync(lstSelected, completedIds, 1, true, ct);
                    break;

                case ESpeedActionType.Mixedtest:
                    await RunMixedTestAsync(lstSelected, completedIds, _config.SpeedTestItem.MixedConcurrencyCount, true,
                        ct);
                    break;

                case ESpeedActionType.UnblockTest:
                    await RunUnblockTestAsync(lstSelected, ct);
                    break;
            }
            // PattN
            await RunAetherTestsAsync(actionType, lstAether, completedIds, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _ = UpdateFunc("", ResUI.SpeedtestingStop);
            await SetTestResultAsync(lstSelected.Where(it => !completedIds.ContainsKey(it.IndexId)).ToList(),
                actionType, ResUI.SpeedtestingSkip).ConfigureAwait(false);
            // PattN: and those that need an Aether core
            await SetTestResultAsync(lstAether.Where(it => !completedIds.ContainsKey(it.IndexId)).ToList(),
                actionType, ResUI.SpeedtestingSkip).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            _ = UpdateFunc("", ex.Message);
        }
    }

    private async Task<List<ServerTestItem>> GetClearItem(ESpeedActionType actionType, List<ProfileItem> selecteds)
    {
        var lstSelected = new List<ServerTestItem>(selecteds.Count);
        var ids = selecteds.Where(it => !it.IndexId.IsNullOrEmpty()
            && it.ConfigType != EConfigType.Custom
            // PattN: an Aether profile left to the scanner has no port and is tested all the same (critique 21)
            && (it.ConfigType.IsComplexType() || it.Port > 0 || it.ConfigType == EConfigType.Aether))
            .Select(it => it.IndexId)
            .ToList();
        var profileMap = await AppManager.Instance.GetProfileItemsByIndexIdsAsMap(ids);
        for (var i = 0; i < selecteds.Count; i++)
        {
            var it = selecteds[i];
            if (it.ConfigType == EConfigType.Custom)
            {
                continue;
            }

            // PattN: but an Aether profile left to the scanner (critique 21)
            if (!it.ConfigType.IsComplexType() && it.Port <= 0 && it.ConfigType != EConfigType.Aether)
            {
                continue;
            }

            var profile = profileMap.GetValueOrDefault(it.IndexId, it);
            lstSelected.Add(new ServerTestItem()
            {
                IndexId = it.IndexId,
                Address = it.Address,
                Port = it.Port,
                ConfigType = it.ConfigType,
                QueueNum = i,
                Profile = profile,
                CoreType = AppManager.Instance.GetCoreType(profile, it.ConfigType),
            });
        }

        //clear test result
        await SetTestResultAsync(lstSelected, actionType, ResUI.Speedtesting).ConfigureAwait(false);

        if (lstSelected.Count > 1 && (actionType == ESpeedActionType.Speedtest || actionType == ESpeedActionType.Mixedtest))
        {
            NoticeManager.Instance.Enqueue(ResUI.SpeedtestingPressEscToExit);
        }

        return lstSelected;
    }

    private async Task SetTestResultAsync(List<ServerTestItem> lstSelected, ESpeedActionType actionType, string message)
    {
        foreach (var it in lstSelected)
        {
            switch (actionType)
            {
                case ESpeedActionType.Tcping:
                case ESpeedActionType.Realping:
                case ESpeedActionType.UdpTest:
                    await UpdateFunc(it.IndexId, message, "");
                    break;

                case ESpeedActionType.Speedtest:
                    // A skipped or failed test must not leave the last speed behind for sorting.
                    ProfileExManager.Instance.SetTestSpeed(it.IndexId, 0);
                    await UpdateFunc(it.IndexId, "", message);
                    break;

                case ESpeedActionType.Mixedtest:
                    ProfileExManager.Instance.SetTestSpeed(it.IndexId, 0);
                    await UpdateFunc(it.IndexId, message, message);
                    break;

                case ESpeedActionType.UnblockTest:
                    break;
            }
        }
    }

    private async Task RunTcpingAsync(List<ServerTestItem> selecteds,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        var pageSize = Math.Min(selecteds.Count, _speedTestPageSize);
        var lstBatch = GetTestBatchItem(selecteds, pageSize);

        foreach (var lst in lstBatch)
        {
            ct.ThrowIfCancellationRequested();

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = lst.Count,
                CancellationToken = ct,
            };

            await Parallel.ForEachAsync(lst, parallelOptions, async (item, innerCt) =>
            {
                try
                {
                    var tcp = await GetTcpingTime(item.Address, item.Port, innerCt);
                    var responseTime = tcp.Time;

                    ProfileExManager.Instance.SetTestDelay(item.IndexId, responseTime, tcp.Reason);
                    await UpdateFunc(item.IndexId, responseTime.ToString(), delayReason: tcp.Reason);
                    completedIds.TryAdd(item.IndexId, 0);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logging.SaveLog(_tag, ex);
                }
            });

            await Task.Delay(_delayInterval, ct);
        }
    }

    private async Task RunRealPingBatchAsync(List<ServerTestItem> lstSelected,
        ConcurrentDictionary<string, byte> completedIds, int pageSize = 0, CancellationToken ct = default)
    {
        if (pageSize <= 0)
        {
            pageSize = Math.Min(lstSelected.Count, _speedTestPageSize);
        }
        var lstTest = GetTestBatchItem(lstSelected, pageSize);

        List<ServerTestItem> lstFailed = [];
        foreach (var lst in lstTest)
        {
            var ret = await RunRealPingAsync(lst, completedIds, ct);
            if (ret == false)
            {
                lstFailed.AddRange(lst);
            }
            await Task.Delay(_delayInterval, ct);
        }

        //Retest the failed part
        var pageSizeNext = pageSize / 2;
        if (lstFailed.Count > 0 && pageSizeNext > 0)
        {
            ct.ThrowIfCancellationRequested();

            await UpdateFunc("", string.Format(ResUI.SpeedtestingTestFailedPart, lstFailed.Count));

            if (pageSizeNext > _config.SpeedTestItem.MixedConcurrencyCount)
            {
                await RunRealPingBatchAsync(lstFailed, completedIds, pageSizeNext, ct);
            }
            else
            {
                await RunMixedTestAsync(lstSelected, completedIds, _config.SpeedTestItem.MixedConcurrencyCount, false, ct);
            }
        }
    }

    private async Task<bool> RunRealPingAsync(List<ServerTestItem> selecteds,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        ProcessService processService = null;
        try
        {
            processService = await CoreManager.Instance.LoadCoreConfigSpeedtest(selecteds);
            if (processService is null)
            {
                return false;
            }
            await Task.Delay(1000, ct);

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = selecteds.Count,
                CancellationToken = ct,
            };

            await Parallel.ForEachAsync(selecteds, parallelOptions, async (it, innerCt) =>
            {
                if (!it.AllowTest)
                {
                    await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                    completedIds.TryAdd(it.IndexId, 0);
                    return;
                }

                try
                {
                    await DoRealPing(it, completedIds, innerCt);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logging.SaveLog(_tag, ex);
                }
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            if (processService != null)
            {
                await processService?.StopAsync();
            }
        }
        return true;
    }

    private enum NodeOutcome
    {
        Skipped,
        Dead,
        Ok,
    }

    private async Task RunUnblockTestAsync(List<ServerTestItem> lstSelected, CancellationToken ct, int pageSize = 0)
    {
        var enabledServices = _config.SpeedTestItem.UnblockServices ?? Global.UnblockDefaultServices;
        foreach (var it in lstSelected)
        {
            await _updateFunc?.Invoke(new SpeedTestResult
            {
                IndexId = it.IndexId,
                Unblock = new Unblock.UnblockNodeResult
                {
                    Services = (from serviceCheckItem in Unblock.UnblockCheckRegistry.DefaultChecks
                                where enabledServices.Contains(serviceCheckItem.Service)
                                select new Unblock.UnblockServiceResult { Service = serviceCheckItem.Service, Status = Unblock.EUnblockStatus.Testing }).ToList(),
                    LatencyMedianMs = -1,
                    AttemptsOk = 0,
                    AttemptsTotal = 3
                }
            });
        }

        if (pageSize <= 0)
        {
            pageSize = _config.SpeedTestItem.UnblockPageSize ?? Global.UnblockTestPageSize;
        }
        var lstTest = GetTestBatchItem(lstSelected, pageSize);

        List<ServerTestItem> lstFailed = [];
        var totalPages = lstTest.Count;
        for (var pageNo = 1; pageNo <= totalPages; pageNo++)
        {
            ct.ThrowIfCancellationRequested();

            await UpdateFunc("", string.Format(ResUI.SpBunnyTestingPage, pageNo, totalPages, lstSelected.Count));

            var lst = lstTest[pageNo - 1];
            var pageResults = new ConcurrentDictionary<string, NodeOutcome>();
            var pageTimer = Stopwatch.StartNew();
            var ret = await RunUnblockPageAsync(lst, ct, pageResults);
            pageTimer.Stop();
            if (ret == false)
            {
                lstFailed.AddRange(lst);
            }
            var pageOk = 0;
            var pageDead = 0;
            foreach (var it in lst)
            {
                switch (pageResults.GetValueOrDefault(it.IndexId))
                {
                    case NodeOutcome.Dead:
                        pageDead++;
                        break;

                    case NodeOutcome.Ok:
                        pageOk++;
                        break;
                }
            }
            if (pageOk + pageDead > 0)
            {
                await UpdateFunc("", $"Bunny page {pageNo}/{totalPages} — {pageOk} ok, {pageDead} dead");
            }
            if (pageNo < totalPages && pageTimer.Elapsed < _delayInterval)
            {
                await Task.Delay(_delayInterval - pageTimer.Elapsed, ct);
            }
        }

        var pageSizeNext = pageSize / 2;
        if (lstFailed.Count > 0 && pageSizeNext > 0)
        {
            ct.ThrowIfCancellationRequested();

            await UpdateFunc("", string.Format(ResUI.SpeedtestingTestFailedPart, lstFailed.Count));

            await RunUnblockTestAsync(lstFailed, ct, pageSizeNext);
        }
    }

    private async Task<bool> RunUnblockPageAsync(List<ServerTestItem> selecteds, CancellationToken ct,
        ConcurrentDictionary<string, NodeOutcome> pageResults)
    {
        ProcessService processService = null;
        using var pageCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            processService = await CoreManager.Instance.LoadCoreConfigSpeedtest(selecteds);
            if (processService is null)
            {
                return false;
            }

            _ = WatchCoreExitAsync(processService, pageCts);
            await Task.Delay(1000, pageCts.Token);

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = selecteds.Count,
                CancellationToken = pageCts.Token,
            };

            await Parallel.ForEachAsync(selecteds, parallelOptions, async (it, innerCt) =>
            {
                if (!it.AllowTest)
                {
                    pageResults[it.IndexId] = NodeOutcome.Skipped;
                    await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                    return;
                }

                try
                {
                    await DoUnblockCheckAsync(it, innerCt, pageResults);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logging.SaveLog(_tag, ex);
                }
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (processService != null && processService.HasExited)
        {
            await MarkUntestedNodesFailedAsync(selecteds, pageResults);
            return false;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            try
            {
                pageCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            if (processService != null)
            {
                await processService?.StopAsync();
            }
        }
        return true;
    }

    private static async Task WatchCoreExitAsync(ProcessService processService, CancellationTokenSource pageCts)
    {
        try
        {
            while (true)
            {
                if (processService.HasExited)
                {
                    pageCts.Cancel();
                    return;
                }
                await Task.Delay(250, pageCts.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private async Task MarkUntestedNodesFailedAsync(List<ServerTestItem> selecteds,
        ConcurrentDictionary<string, NodeOutcome> pageResults)
    {
        var enabled = _config.SpeedTestItem.UnblockServices ?? Global.UnblockDefaultServices;
        foreach (var it in selecteds)
        {
            if (pageResults.ContainsKey(it.IndexId))
            {
                continue;
            }
            var nodeResult = new Unblock.UnblockNodeResult
            {
                LatencyMedianMs = -1,
                AttemptsOk = 0,
                AttemptsTotal = 3,
            };
            foreach (var service in enabled)
            {
                nodeResult.Services.Add(new Unblock.UnblockServiceResult
                {
                    Service = service,
                    Status = Unblock.EUnblockStatus.Fail,
                    Evidence = new Unblock.UnblockCheckEvidence { Reason = "skipped: test core stopped" },
                });
            }
            ProfileExManager.Instance.SetTestUnblock(it.IndexId, nodeResult);
            await _updateFunc?.Invoke(new SpeedTestResult { IndexId = it.IndexId, Delay = "-1", DelayReason = TestFailReason.CoreStopped, Unblock = nodeResult });
        }
    }

    private async Task DoUnblockCheckAsync(ServerTestItem it, CancellationToken ct,
        ConcurrentDictionary<string, NodeOutcome> pageResults)
    {
        try
        {
            using var handler = HttpClientHelper.CreateProxySocketsHttpHandler(it.Port, new());
            handler.ConnectTimeout = Global.LocalFetch;
            using var client = new HttpClient(handler, false);

            using var traceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            traceCts.CancelAfter(TimeSpan.FromSeconds(5));
            var traceTask = Task.Run(async () =>
            {
                string? ip = null;
                string? country = null;
                try
                {
                    var trace = await client.GetStringAsync("http://www.cloudflare.com/cdn-cgi/trace", traceCts.Token);
                    foreach (var line in trace.Split('\n'))
                    {
                        if (line.StartsWith("ip=", StringComparison.Ordinal))
                        {
                            ip = line[3..].Trim();
                        }
                        else if (line.StartsWith("loc=", StringComparison.Ordinal))
                        {
                            country = line[4..].Trim().ToUpperInvariant();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logging.SaveLog(_tag, ex);
                }
                return (ip, country);
            }, ct);

            var attempts = new List<int>();
            var failStreak = 0;
            var alive = false;
            var failReason = string.Empty;
            for (var i = 0; i < 3; i++)
            {
                using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                if (!alive)
                {
                    attemptCts.CancelAfter(TimeSpan.FromSeconds(3));
                }
                int time;
                try
                {
                    var attempt = await ConnectionHandler.GetRealPingTimeWithReason(client, attemptCts.Token);
                    time = attempt.Time;
                    if (time < 0 && attempt.Reason.IsNotEmpty())
                    {
                        failReason = attempt.Reason;
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    time = -1;
                    failReason = TestFailReason.Timeout;
                }
                if (time > 0)
                {
                    attempts.Add(time);
                    failStreak = 0;
                    alive = true;
                }
                else
                {
                    failStreak++;
                    if (traceTask.IsCompleted && traceTask.Result.ip == null)
                    {
                        break;
                    }
                    if (failStreak >= 2)
                    {
                        break;
                    }
                }
            }
            attempts.Sort();
            var latencyMedian = attempts.Count == 0
                ? -1
                : attempts.Count % 2 == 1
                    ? attempts[attempts.Count / 2]
                    : (attempts[attempts.Count / 2 - 1] + attempts[attempts.Count / 2]) / 2;
            var delayReason = latencyMedian < 0 ? (failReason.IsNotEmpty() ? failReason : TestFailReason.ServerDead) : string.Empty;

            var (exitIp, exitCountry) = await traceTask;
            var traceOk = exitIp != null;

            var enabled = _config.SpeedTestItem.UnblockServices ?? Global.UnblockDefaultServices;
            Unblock.UnblockNodeResult nodeResult;

            if (latencyMedian < 0 && !traceOk)
            {
                pageResults[it.IndexId] = NodeOutcome.Dead;
                nodeResult = new Unblock.UnblockNodeResult
                {
                    LatencyMedianMs = -1,
                    AttemptsOk = 0,
                    AttemptsTotal = 3,
                };
                foreach (var service in enabled)
                {
                    nodeResult.Services.Add(new Unblock.UnblockServiceResult
                    {
                        Service = service,
                        Status = Unblock.EUnblockStatus.Fail,
                        Evidence = new Unblock.UnblockCheckEvidence { Reason = "skipped: node failed the ping check" },
                    });
                }
            }
            else
            {
                pageResults[it.IndexId] = NodeOutcome.Ok;
                nodeResult = await Unblock.UnblockChecker.CheckServicesAsync(client, enabled, ct);
            }

            nodeResult.ExitIp = exitIp;
            nodeResult.ExitCountry = exitCountry;
            nodeResult.LatencyMedianMs = latencyMedian;
            nodeResult.AttemptsOk = attempts.Count;
            nodeResult.AttemptsTotal = 3;
            nodeResult.PredictedLockGemini = Unblock.CountryLockLists.IsGeminiLocked(exitCountry);
            nodeResult.PredictedLockChatGpt = Unblock.CountryLockLists.IsChatGptLocked(exitCountry);

            ProfileExManager.Instance.SetTestDelay(it.IndexId, latencyMedian, delayReason);
            ProfileExManager.Instance.SetTestUnblock(it.IndexId, nodeResult);
            var country = string.Empty;
            if (ExitCountryProbe.IsWithinGate(latencyMedian))
            {
                country = await ExitCountryProbe.ResolveWithBudgetAsync(client, ct);
                if (country.IsNotEmpty())
                {
                    ProfileExManager.Instance.SetTestCountry(it.IndexId, country);
                }
            }
            await _updateFunc?.Invoke(new SpeedTestResult { IndexId = it.IndexId, Delay = latencyMedian.ToString(), Unblock = nodeResult, Country = country, DelayReason = delayReason });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private async Task RunUdpTestBatchAsync(List<ServerTestItem> lstSelected,
        ConcurrentDictionary<string, byte> completedIds, int pageSize = 0, CancellationToken ct = default)
    {
        if (pageSize <= 0)
        {
            pageSize = Math.Min(lstSelected.Count, _speedTestPageSize);
        }
        var lstTest = GetTestBatchItem(lstSelected, pageSize);

        List<ServerTestItem> lstFailed = [];
        foreach (var lst in lstTest)
        {
            var ret = await RunUdpTestAsync(lst, completedIds, ct);
            if (ret == false)
            {
                lstFailed.AddRange(lst);
            }
            await Task.Delay(_delayInterval, ct);
        }

        //Retest the failed part
        if (lstFailed.Count > 0)
        {
            ct.ThrowIfCancellationRequested();

            await UpdateFunc("", string.Format(ResUI.SpeedtestingTestFailedPart, lstFailed.Count));

            await RunUdpTestAsync(lstFailed, completedIds, ct);
        }
    }

    private async Task<bool> RunUdpTestAsync(List<ServerTestItem> selecteds,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        ProcessService processService = null;
        try
        {
            processService = await CoreManager.Instance.LoadCoreConfigSpeedtest(selecteds);
            if (processService is null)
            {
                return false;
            }
            await Task.Delay(1000, ct);

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = selecteds.Count,
                CancellationToken = ct,
            };

            await Parallel.ForEachAsync(selecteds, parallelOptions, async (it, innerCt) =>
            {
                if (!it.AllowTest)
                {
                    await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                    completedIds.TryAdd(it.IndexId, 0);
                    return;
                }

                try
                {
                    await DoUdpTest(it, completedIds, innerCt);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logging.SaveLog(_tag, ex);
                }
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            if (processService != null)
            {
                await processService?.StopAsync();
            }
        }
        return true;
    }

    private async Task RunMixedTestAsync(List<ServerTestItem> selecteds,
        ConcurrentDictionary<string, byte> completedIds, int concurrencyCount, bool blSpeedTest,
        CancellationToken ct = default)
    {
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = concurrencyCount,
            CancellationToken = ct,
        };

        await Parallel.ForEachAsync(selecteds, parallelOptions, async (it, innerCt) =>
        {
            innerCt.ThrowIfCancellationRequested();

            ProcessService processService = null;
            try
            {
                processService = await CoreManager.Instance.LoadCoreConfigSpeedtest(it);
                if (processService is null)
                {
                    await UpdateFunc(it.IndexId, "", ResUI.FailedToRunCore);
                    return;
                }

                await Task.Delay(1000, innerCt);

                var delay = await DoRealPing(it, completedIds, innerCt);
                if (blSpeedTest)
                {
                    if (delay > 0)
                    {
                        await DoSpeedTest(it, completedIds, innerCt);
                    }
                    else
                    {
                        await UpdateFunc(it.IndexId, "", ResUI.SpeedtestingSkip);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
            }
            finally
            {
                if (processService != null)
                {
                    await processService.StopAsync();
                }
            }
        });
    }

    private async Task<int> DoRealPing(ServerTestItem it,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        var responseTime = -1;
        var pingReason = string.Empty;
        try
        {
            using var handler = HttpClientHelper.CreateProxySocketsHttpHandler(it.Port, new());
            handler.ConnectTimeout = Global.LocalFetch;
            using var client = new HttpClient(handler, false);
            var pingAttempt = await ConnectionHandler.GetRealPingTimeWithReason(client, ct);
            responseTime = pingAttempt.Time;
            pingReason = pingAttempt.Reason;

            ProfileExManager.Instance.SetTestDelay(it.IndexId, responseTime, pingReason);
            await UpdateFunc(it.IndexId, responseTime.ToString(), delayReason: pingReason);

            if (ExitCountryProbe.IsWithinGate(responseTime))
            {
                var country = await ExitCountryProbe.ResolveWithBudgetAsync(client, ct);
                if (country.IsNotEmpty())
                {
                    ProfileExManager.Instance.SetTestCountry(it.IndexId, country);
                    await UpdateCountryFunc(it.IndexId, country);
                }
            }

            if (!_config.UiItem.HideColumnIpInfo && responseTime > 0)
            {
                using var downloadHandle = new DownloadService
                {
                    Handler = handler,
                    DisposeHandler = false,
                };
                var ipInfo = await ConnectionHandler.GetIPInfo(downloadHandle, ct);
                var ipStr = ipInfo?.ToString() ?? Global.None;
                ProfileExManager.Instance.SetTestIpInfo(it.IndexId, ipStr);
                await UpdateIpInfoFunc(it.IndexId, ipStr);
            }
            else
            {
                await UpdateIpInfoFunc(it.IndexId, ResUI.SpeedtestingSkip);
            }

            completedIds.TryAdd(it.IndexId, 0);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Ignore
        }
        return responseTime;
    }

    private async Task DoSpeedTest(ServerTestItem it,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        await UpdateFunc(it.IndexId, "", ResUI.Speedtesting);

        var handler = HttpClientHelper.CreateProxySocketsHttpHandler(it.Port, new());
        var url = _config.SpeedTestItem.SpeedTestUrl;
        var timeout = _config.SpeedTestItem.SpeedTestTimeout;
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        var linkedCt = linkedCts.Token;
        using var downloadHandle = new DownloadService
        {
            Handler = handler,
            DisposeHandler = true,
        };
        await downloadHandle.DownloadDataAsync(url, async (success, msg) =>
        {
            decimal.TryParse(msg, out var dec);
            if (dec > 0)
            {
                ProfileExManager.Instance.SetTestSpeed(it.IndexId, dec);
            }
            await UpdateFunc(it.IndexId, "", msg);
        }, linkedCt);
        completedIds.TryAdd(it.IndexId, 0);
    }

    private async Task<int> DoUdpTest(ServerTestItem it,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        var responseTime = -1;
        try
        {
            var udpService = UdpTestService.CreateFromTarget(_config?.SpeedTestItem.UdpTestTarget, out var udpTestUrl);
            responseTime = (int)(await udpService.SendUdpRequestAsync(udpTestUrl, it.Port, ct)).TotalMilliseconds;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Ignore
        }

        ProfileExManager.Instance.SetTestDelay(it.IndexId, responseTime);
        await UpdateFunc(it.IndexId, responseTime.ToString());
        completedIds.TryAdd(it.IndexId, 0);
        return responseTime;
    }

    private async Task<(int Time, string Reason)> GetTcpingTime(string? url, int port, CancellationToken ct = default)
    {
        if (url.IsNullOrEmpty() || port <= 0)
        {
            return (-1, TestFailReason.TcpDead);
        }

        if (!IPAddress.TryParse(url, out var ipAddress))
        {
            try
            {
                var ipHostInfo = await Dns.GetHostEntryAsync(url, ct);
                ipAddress = ipHostInfo.AddressList.First();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (-1, TestFailReason.FromException(ex));
            }
        }

        IPEndPoint endPoint = new(ipAddress, port);
        using Socket clientSocket = new(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

        var timer = Stopwatch.StartNew();
        try
        {
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            await clientSocket.ConnectAsync(endPoint, linkedCts.Token).ConfigureAwait(false);
            return ((int)timer.ElapsedMilliseconds, string.Empty);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (-1, TestFailReason.FromException(ex));
        }
        finally
        {
            timer.Stop();
        }
    }

    private List<List<ServerTestItem>> GetTestBatchItem(List<ServerTestItem> lstSelected, int pageSize)
    {
        List<List<ServerTestItem>> lstTest = [];
        if (lstSelected.Count == 0)
        {
            return lstTest;
        }

        pageSize = Math.Max(pageSize, 1);
        var lst1 = lstSelected.Where(t => t.CoreType == ECoreType.Xray).ToList();
        var lst2 = lstSelected.Where(t => t.CoreType == ECoreType.sing_box).ToList();

        for (var num = 0; num < (int)Math.Ceiling(lst1.Count * 1.0 / pageSize); num++)
        {
            lstTest.Add(lst1.Skip(num * pageSize).Take(pageSize).ToList());
        }
        for (var num = 0; num < (int)Math.Ceiling(lst2.Count * 1.0 / pageSize); num++)
        {
            lstTest.Add(lst2.Skip(num * pageSize).Take(pageSize).ToList());
        }

        return lstTest;
    }

    private async Task UpdateFunc(string indexId, string delay, string speed = "", string? delayReason = null)
    {
        await _updateFunc?.Invoke(new() { IndexId = indexId, Delay = delay, Speed = speed, DelayReason = delayReason });
        if (indexId.IsNotEmpty() && speed.IsNotEmpty())
        {
            ProfileExManager.Instance.SetTestMessage(indexId, speed);
        }
    }

    private async Task UpdateIpInfoFunc(string indexId, string ip)
    {
        await _updateFunc?.Invoke(new() { IndexId = indexId, IpInfo = ip });
    }

    private async Task UpdateCountryFunc(string indexId, string country)
    {
        await _updateFunc?.Invoke(new() { IndexId = indexId, Country = country });
    }

    #region PattN: Aether

    private readonly AetherDelayTester? _aetherTester;

    /// <summary>PattN: what tests the profiles that need an Aether core; PattN's own unless a test gives one on fakes.</summary>
    public AetherDelayTester AetherTester
    {
        get => _aetherTester ?? AetherDelayTester.Default;
        init => _aetherTester = value;
    }

    /// <summary>PattN: which profiles of a run need an Aether core; told from PattN's own database unless a test gives fakes.</summary>
    public Func<AetherTestCandidates> AetherCandidates { get; init; } = AetherTestCandidates.FromDatabase;

    /// <summary>
    /// PattN (design 2.12.1): the tests of <paramref name="items" />, which need an Aether core, one at a time: every
    /// core listens on the one Aether listen port, so a batch, one Xray for many profiles, cannot give each its own core
    /// (<see cref="AetherDelayTester" />). A TCP ping probes the edge of an Aether profile instead; no UDP test is made.
    /// </summary>
    private async Task RunAetherTestsAsync(ESpeedActionType actionType, List<ServerTestItem> items,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        if (items.Count == 0)
        {
            return;
        }
        try
        {
            await WaitDnsAutoSelectAsync().ConfigureAwait(false);
        }
        catch
        {
        }
        foreach (var it in items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                switch (actionType)
                {
                    case ESpeedActionType.Tcping:
                        await DoAetherReachability(it, completedIds, ct);
                        break;

                    case ESpeedActionType.Realping:
                        await DoAetherTest(it, false, completedIds, ct);
                        break;

                    case ESpeedActionType.Speedtest:
                    case ESpeedActionType.Mixedtest:
                        await DoAetherTest(it, true, completedIds, ct);
                        break;

                    case ESpeedActionType.UnblockTest:
                        await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                        completedIds.TryAdd(it.IndexId, 0);
                        break;

                    default:
                        await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                        completedIds.TryAdd(it.IndexId, 0);
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
                // Not left showing that it is being tested.
                await UpdateFunc(it.IndexId, ResUI.SpeedtestingSkip);
                completedIds.TryAdd(it.IndexId, 0);
            }
        }
    }

    /// <summary>
    /// PattN: the latency test of <paramref name="it" /> through the tunnel it needs, and, with
    /// <paramref name="withSpeedTest" />, its download speed through the same tunnel before it is torn down. Whatever ends
    /// the test, its row shows what came of it: the delay it measured, or else what the tester gave, an untested row with
    /// its reason (critique 24); and a speed test that did not finish, because a session start ended the test, is skipped.
    /// </summary>
    private async Task DoAetherTest(ServerTestItem it, bool withSpeedTest,
        ConcurrentDictionary<string, byte> completedIds, CancellationToken ct = default)
    {
        var delayShown = false;
        var speedDone = false;
        var result = await AetherTester.MeasureAsync(it.Profile, async (port, left, token) =>
        {
            var webProxy = new WebProxy($"socks5://{Global.Loopback}:{port}");
            var delay = await ConnectionHandler.GetRealPingTime(webProxy, _config.SpeedTestItem.SpeedPingTestUrl, left(), token);
            await ShowAetherDelay(it, new AetherTestResult(delay));
            delayShown = true;
            try
            {
                await ShowAetherIpInfo(it, delay, webProxy, token);
                if (ExitCountryProbe.IsWithinGate(delay))
                {
                    using var exitHandler = HttpClientHelper.CreateProxySocketsHttpHandler(webProxy, new());
                    using var exitClient = new HttpClient(exitHandler, false);
                    var country = await ExitCountryProbe.ResolveWithBudgetAsync(exitClient, token);
                    if (country.IsNotEmpty())
                    {
                        ProfileExManager.Instance.SetTestCountry(it.IndexId, country);
                        await UpdateCountryFunc(it.IndexId, country);
                    }
                }
                if (withSpeedTest)
                {
                    if (delay > 0)
                    {
                        it.Port = port;
                        await DoSpeedTest(it, completedIds, token);
                    }
                    else
                    {
                        await UpdateFunc(it.IndexId, "", ResUI.SpeedtestingSkip);
                    }
                    speedDone = true;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // As RunMixedTestAsync: the speed test's own timeout, or an IP lookup that failed, keeps the delay shown.
                Logging.SaveLog(_tag, ex);
                speedDone = true;
            }
            return delay;
        }, ct);
        if (!delayShown)
        {
            await ShowAetherDelay(it, result);
            await ShowAetherIpInfo(it, result.Delay, null, ct);
        }
        if (withSpeedTest && !speedDone)
        {
            await UpdateFunc(it.IndexId, "", ResUI.SpeedtestingSkip);
        }
        completedIds.TryAdd(it.IndexId, 0);
    }

    /// <summary>PattN: the TCP ping of an Aether profile: a connection to its edge, which a profile left to the scanner has not.</summary>
    private async Task DoAetherReachability(ServerTestItem it, ConcurrentDictionary<string, byte> completedIds,
        CancellationToken ct = default)
    {
        var delay = await AetherDelayTester.ReachabilityAsync(it.Profile, ct);
        await ShowAetherDelay(it, delay == AetherDelayTester.Untested
            ? AetherTestResult.Untested(ResUI.SpeedtestingSkip)
            : new AetherTestResult(delay));
        completedIds.TryAdd(it.IndexId, 0);
    }

    /// <summary>
    /// PattN: stores and shows what an Aether test gave. An untested row shows why, never "0" (critique 24); 0 is stored,
    /// which the list shows as nothing once it reads the results again.
    /// </summary>
    private async Task ShowAetherDelay(ServerTestItem it, AetherTestResult result)
    {
        ProfileExManager.Instance.SetTestDelay(it.IndexId, result.Delay);
        await UpdateFunc(it.IndexId, result.IsUntested ? result.Reason ?? ResUI.SpeedtestingSkip : result.Delay.ToString());
    }

    /// <summary>PattN: the IP information of a profile that answered, through the tunnel it was measured through, as <see cref="DoRealPing" /> gets it.</summary>
    private async Task ShowAetherIpInfo(ServerTestItem it, int delay, IWebProxy? webProxy, CancellationToken ct = default)
    {
        if (webProxy != null && !_config.UiItem.HideColumnIpInfo && delay > 0)
        {
            using var downloadHandle = new DownloadService
            {
                Handler = HttpClientHelper.CreateProxySocketsHttpHandler(webProxy, new()),
                DisposeHandler = true,
            };
            var ipInfo = await ConnectionHandler.GetIPInfo(downloadHandle, ct);
            var ipStr = ipInfo?.ToString() ?? Global.None;
            ProfileExManager.Instance.SetTestIpInfo(it.IndexId, ipStr);
            await UpdateIpInfoFunc(it.IndexId, ipStr);
        }
        else
        {
            await UpdateIpInfoFunc(it.IndexId, ResUI.SpeedtestingSkip);
        }
    }

    #endregion PattN: Aether
}
