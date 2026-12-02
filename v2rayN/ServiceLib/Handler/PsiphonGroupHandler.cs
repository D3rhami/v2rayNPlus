namespace ServiceLib.Handler;

public static class PsiphonGroupHandler
{
    private static readonly SemaphoreSlim SyncGate = new(1, 1);

    public static void SyncInBackground(Config? config)
    {
        if (config == null)
        {
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                await SyncAsync(config);
            }
            catch (Exception ex)
            {
                Logging.SaveLog("PsiphonGroup", ex);
            }
        });
    }

    public static async Task SyncAsync(Config config)
    {
        await SyncGate.WaitAsync();
        var changed = false;
        try
        {
            changed = await EnsureGroupAsync();
            var regions = await new AetherEditorSource(config).PsiphonRegionsAsync();
            var rows = (await AppManager.Instance.ProfileItems(Global.PsiphonSubId) ?? [])
                .Where(t => t.ConfigType == EConfigType.Aether)
                .ToList();
            changed |= await SyncSlotAsync(config, rows.Where(t => RegionOf(t).Length == 0).ToList(), ResUI.SpPsiphonAuto, null);
            foreach (var code in regions)
            {
                changed |= await SyncSlotAsync(config, rows.Where(t => RegionOf(t) == code).ToList(), RegionRemarks(code), code);
            }
            foreach (var row in rows)
            {
                var region = RegionOf(row);
                if (region.Length > 0 && !regions.Contains(region) && row.IndexId != config.IndexId)
                {
                    await ConfigHandler.RemoveServers(config, [row]);
                    changed = true;
                }
            }
        }
        finally
        {
            SyncGate.Release();
        }
        if (changed)
        {
            AppEvents.PsiphonGroupChanged.Publish();
        }
    }

    private static async Task<bool> EnsureGroupAsync()
    {
        var remarks = ResUI.SpPsiphonGroup;
        var sub = await AppManager.Instance.GetSubItem(Global.PsiphonSubId);
        if (sub == null)
        {
            var subs = await AppManager.Instance.SubItems();
            sub = new SubItem
            {
                Id = Global.PsiphonSubId,
                Remarks = remarks,
                Url = string.Empty,
                Enabled = false,
                Sort = (subs?.LastOrDefault()?.Sort ?? 0) + 1,
            };
            await SQLiteHelper.Instance.ReplaceAsync(sub);
            return true;
        }
        if (sub.Remarks == remarks)
        {
            return false;
        }
        sub.Remarks = remarks;
        await SQLiteHelper.Instance.ReplaceAsync(sub);
        return true;
    }

    private static async Task<bool> SyncSlotAsync(Config config, List<ProfileItem> rows, string remarks, string? region)
    {
        if (rows.Count == 0)
        {
            await ConfigHandler.AddServer(config, NewRow(remarks, region));
            return true;
        }
        var changed = false;
        var row = rows[0];
        if (row.Remarks != remarks)
        {
            row.Remarks = remarks;
            await ConfigHandler.AddServerCommon(config, row);
            changed = true;
        }
        foreach (var extra in rows.Skip(1))
        {
            if (extra.IndexId != config.IndexId)
            {
                await ConfigHandler.RemoveServers(config, [extra]);
                changed = true;
            }
        }
        return changed;
    }

    private static ProfileItem NewRow(string remarks, string? region)
    {
        var profile = new ProfileItem
        {
            ConfigType = EConfigType.Aether,
            Subid = Global.PsiphonSubId,
            Remarks = remarks,
        };
        profile.SetProtocolExtra(new ProtocolExtraItem
        {
            AetherPsiphon = AetherPsiphon.Only.Type,
            AetherPsiphonRegion = KotlinText.NullIfBlank(region),
        });
        return profile;
    }

    private static string RegionOf(ProfileItem row)
    {
        return KotlinText.Uppercase(KotlinText.TrimOrNull(row.GetProtocolExtra().AetherPsiphonRegion) ?? string.Empty);
    }

    private static string RegionRemarks(string code)
    {
        return string.Format(ResUI.SpPsiphonRegion, $"{AetherLabels.RegionName(code)} ({code})");
    }
}
