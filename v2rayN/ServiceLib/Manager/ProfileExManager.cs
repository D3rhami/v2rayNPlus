using ServiceLib.Services.Unblock;

namespace ServiceLib.Manager;

public class ProfileExManager
{
    private static readonly Lazy<ProfileExManager> _instance = new(() => new());
    private ConcurrentDictionary<string, ProfileExItem> _dicProfileEx = new();
    private ConcurrentDictionary<string, UnblockItem> _dicUnblock = new();
    private readonly ConcurrentQueue<string> _queIndexIds = new();
    private readonly ConcurrentQueue<string> _queUnblockIds = new();
    private readonly Lock _profileExLock = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private int _maxSort;
    public static ProfileExManager Instance => _instance.Value;
    private static readonly string _tag = "ProfileExHandler";

    public ProfileExManager()
    {
        //Init();
    }

    public async Task Init()
    {
        await InitData();
    }

    public async Task<ICollection<ProfileExItem>> GetProfileExs()
    {
        return await Task.FromResult(_dicProfileEx.Values);
    }

    public List<UnblockItem> GetUnblocks()
    {
        return [.. _dicUnblock.Values];
    }

    private async Task InitData()
    {
        await SQLiteHelper.Instance.ExecuteAsync($"delete from ProfileExItem where indexId not in ( select indexId from ProfileItem )");
        await SQLiteHelper.Instance.ExecuteAsync($"delete from UnblockItem where indexId not in ( select indexId from ProfileItem )");

        var dicProfileEx = new ConcurrentDictionary<string, ProfileExItem>();
        foreach (var item in await SQLiteHelper.Instance.TableAsync<ProfileExItem>().ToListAsync())
        {
            dicProfileEx[item.IndexId] = item;
        }
        var dicUnblock = new ConcurrentDictionary<string, UnblockItem>();
        foreach (var item in await SQLiteHelper.Instance.TableAsync<UnblockItem>().ToListAsync())
        {
            dicUnblock[item.IndexId] = item;
        }
        lock (_profileExLock)
        {
            _dicProfileEx = dicProfileEx;
            _maxSort = dicProfileEx.Values.Select(t => t.Sort).DefaultIfEmpty(0).Max();
            _dicUnblock = dicUnblock;
        }
    }

    private void IndexIdEnqueue(string indexId)
    {
        if (indexId.IsNotEmpty())
        {
            //Speed tests touch this from many threads; the save loop deduplicates IDs.
            _queIndexIds.Enqueue(indexId);
        }
    }

    private void UnblockIdEnqueue(string indexId)
    {
        if (indexId.IsNotEmpty())
        {
            _queUnblockIds.Enqueue(indexId);
        }
    }

    private async Task SaveQueueIndexIds()
    {
        var lstIds = new HashSet<string>();
        while (_queIndexIds.TryDequeue(out var id))
        {
            lstIds.Add(id);
        }

        if (lstIds.Count > 0)
        {
            List<ProfileExItem> lstSaves = [];

            foreach (var id in lstIds)
            {
                if (!_dicProfileEx.TryGetValue(id, out var itemNew))
                {
                    continue;
                }

                lstSaves.Add(itemNew);
            }

            try
            {
                if (lstSaves.Count > 0)
                {
                    //Another save may have inserted these rows since the queue was drained.
                    await SQLiteHelper.Instance.ReplaceAllAsync(lstSaves);
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
            }
        }
    }

    private async Task SaveQueueUnblockIds()
    {
        var lstIds = new HashSet<string>();
        while (_queUnblockIds.TryDequeue(out var id))
        {
            lstIds.Add(id);
        }

        if (lstIds.Count > 0)
        {
            List<UnblockItem> lstSaves = [];

            foreach (var id in lstIds)
            {
                if (!_dicUnblock.TryGetValue(id, out var itemNew))
                {
                    continue;
                }

                lstSaves.Add(itemNew);
            }

            try
            {
                if (lstSaves.Count > 0)
                {
                    await SQLiteHelper.Instance.ReplaceAllAsync(lstSaves);
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
            }
        }
    }

    private ProfileExItem AddProfileEx(string indexId)
    {
        var profileEx = new ProfileExItem()
        {
            IndexId = indexId,
            Delay = 0,
            Speed = 0,
            Sort = 0,
            Message = string.Empty
        };
        _dicProfileEx[indexId] = profileEx;
        IndexIdEnqueue(indexId);
        return profileEx;
    }

    private ProfileExItem GetProfileExItem(string? indexId)
    {
        indexId ??= string.Empty;
        if (_dicProfileEx.TryGetValue(indexId, out var profileEx))
        {
            return profileEx;
        }

        lock (_profileExLock)
        {
            return _dicProfileEx.TryGetValue(indexId, out profileEx) ? profileEx : AddProfileEx(indexId);
        }
    }

    public async Task ClearAll()
    {
        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await SQLiteHelper.Instance.ExecuteAsync($"delete from ProfileExItem ");
        }
        finally
        {
            _saveGate.Release();
        }
        lock (_profileExLock)
        {
            _dicProfileEx = new();
            _maxSort = 0;
        }
    }

    public async Task ClearAllUnblock()
    {
        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await SQLiteHelper.Instance.ExecuteAsync($"delete from UnblockItem ");
        }
        finally
        {
            _saveGate.Release();
        }
        lock (_profileExLock)
        {
            _dicUnblock = new();
        }
    }

    public async Task SaveTo()
    {
        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await SaveQueueIndexIds();
            await SaveQueueUnblockIds();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            _saveGate.Release();
        }
    }

    public void SetTestDelay(string indexId, int delay, string? reason = null)
    {
        var profileEx = GetProfileExItem(indexId);

        profileEx.Delay = delay;
        profileEx.DelayReason = delay < 0 ? reason : null;
        IndexIdEnqueue(indexId);
    }

    public void SetTestSpeed(string indexId, decimal speed)
    {
        var profileEx = GetProfileExItem(indexId);

        profileEx.Speed = speed;
        IndexIdEnqueue(indexId);
    }

    public void SetTestMessage(string indexId, string message)
    {
        var profileEx = GetProfileExItem(indexId);

        profileEx.Message = message;
        IndexIdEnqueue(indexId);
    }

    public void SetTestIpInfo(string indexId, string ipInfo)
    {
        var profileEx = GetProfileExItem(indexId);

        profileEx.IpInfo = ipInfo;
        IndexIdEnqueue(indexId);
    }

    public void SetTestCountry(string indexId, string country)
    {
        var code = CountryHint.Normalize(country);
        if (code.IsNullOrEmpty())
        {
            return;
        }
        var profileEx = GetProfileExItem(indexId);

        profileEx.Country = code;
        IndexIdEnqueue(indexId);
    }

    public void SetTestUnblock(string indexId, UnblockNodeResult result)
    {
        var unblockItem = new UnblockItem()
        {
            IndexId = indexId,
            ExitIp = result.ExitIp,
            ExitCountry = result.ExitCountry,
            LatencyMedianMs = result.LatencyMedianMs,
            AttemptsOk = result.AttemptsOk,
            AttemptsTotal = result.AttemptsTotal,
            YouTubeStatus = GetServiceStatus(result, "YouTube"),
            NetflixStatus = GetServiceStatus(result, "Netflix"),
            GeminiStatus = GetServiceStatus(result, "Gemini"),
            ChatGptStatus = GetServiceStatus(result, "ChatGPT"),
            EvidenceJson = JsonSerializer.Serialize(result.Services),
            PredictedLockGemini = result.PredictedLockGemini,
            PredictedLockChatGpt = result.PredictedLockChatGpt,
            TestTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };
        _dicUnblock[indexId] = unblockItem;
        UnblockIdEnqueue(indexId);
    }

    public UnblockItem? GetUnblock(string indexId)
    {
        return _dicUnblock.TryGetValue(indexId, out var unblockItem) ? unblockItem : null;
    }

    private static int GetServiceStatus(UnblockNodeResult result, string service)
    {
        var item = result.Services.FirstOrDefault(t => t.Service == service);
        return item == null ? (int)EUnblockStatus.Unknown : (int)item.Status;
    }

    public void SetSort(string indexId, int sort)
    {
        var profileEx = GetProfileExItem(indexId);

        profileEx.Sort = sort;
        IndexIdEnqueue(indexId);
        lock (_profileExLock)
        {
            _maxSort = Math.Max(_maxSort, sort);
        }
    }

    public int GetSort(string indexId)
    {
        return _dicProfileEx.TryGetValue(indexId, out var profileEx) ? profileEx.Sort : 0;
    }

    public int GetMaxSort()
    {
        return _maxSort;
    }
}
