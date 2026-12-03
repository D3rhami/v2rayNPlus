namespace ServiceLib.ViewModels;

public partial class SubSettingViewModel : MyReactiveObject
{
    public Interaction<string, bool> ShowYesNoInteraction { get; } = new();
    public Interaction<string, RxVoid> ShareSubInteraction { get; } = new();

    public BulkObservableCollection<SubItem> SubItems { get; } = [];

    [Reactive]
    public partial SubItem SelectedSource { get; set; }

    public IList<SubItem> SelectedSources { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SubAddCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubDeleteCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubEditCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubShareCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubUpdateAllCmd { get; }
    public bool IsModified { get; set; }

    public SubSettingViewModel()
    {
        _config = AppManager.Instance.Config;

        var canEditRemove = this.WhenAnyValue(
           x => x.SelectedSource,
           selectedSource => selectedSource != null && !selectedSource.Id.IsNullOrEmpty());

        SubAddCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(true);
        });
        SubDeleteCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await DeleteSubAsync();
        }, canEditRemove);
        SubEditCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(false);
        }, canEditRemove);
        SubShareCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ShareSubInteraction.HandleSafe(SelectedSource?.Url);
        }, canEditRemove);
        SubUpdateAllCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateAllSubscriptionsAsync();
        });

        _ = Init();
    }

    private async Task Init()
    {
        SelectedSource = new();

        await RefreshSubItems();
    }

    public async Task RefreshSubItems()
    {
        SubItems.ReplaceRange(await AppManager.Instance.SubItems());
    }

    public async Task UpdateAllSubscriptionsAsync()
    {
        await Task.Run(async () =>
        {
            var handler = new SubscriptionHandler(_config, false, async (success, msg) =>
            {
                NoticeManager.Instance.SendMessageEx(msg);
            });
            await handler.UpdateProcess("");
        });
        await RefreshSubItems();
        IsModified = true;
    }

    public async Task MoveSubToIndexAsync(SubItem sub, int targetIndex)
    {
        var subs = (await AppManager.Instance.SubItems()).OrderBy(t => t.Sort).ToList();
        var from = subs.FindIndex(t => t.Id == sub.Id);
        if (from < 0 || targetIndex < 0 || targetIndex >= subs.Count || from == targetIndex)
        {
            return;
        }
        var moved = subs[from];
        subs.RemoveAt(from);
        subs.Insert(targetIndex, moved);
        for (var i = 0; i < subs.Count; i++)
        {
            var entity = await AppManager.Instance.GetSubItem(subs[i].Id);
            if (entity == null)
            {
                continue;
            }
            var newSort = i + 1;
            if (entity.Sort == newSort)
            {
                continue;
            }
            entity.Sort = newSort;
            await ConfigHandler.AddSubItem(_config, entity);
        }
        await RefreshSubItems();
        IsModified = true;
    }

    public async Task EditSubAsync(bool blNew)
    {
        SubItem item;
        if (blNew)
        {
            item = new();
        }
        else
        {
            item = await AppManager.Instance.GetSubItem(SelectedSource?.Id);
            if (item is null)
            {
                return;
            }
        }
        var subEditViewModel = new SubEditViewModel(item);
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(subEditViewModel) == true)
        {
            await RefreshSubItems();
            IsModified = true;
        }
    }

    public async Task DeleteSubAsync()
    {
        if (await ShowYesNoInteraction.HandleSafe(ResUI.RemoveServer) == false)
        {
            return;
        }

        foreach (var it in SelectedSources ?? [SelectedSource])
        {
            await ConfigHandler.DeleteSubItem(_config, it.Id);
        }
        await RefreshSubItems();
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        IsModified = true;
    }
}
