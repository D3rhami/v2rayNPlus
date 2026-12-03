using System.Windows.Controls;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace v2rayN.Views;

public partial class SubSettingWindow
{
    private static readonly SolidColorBrush UpdateOnBrush = new(Color.FromRgb(0xC8, 0xCD, 0xD6));
    private static readonly SolidColorBrush DedupOnBrush = new(Color.FromRgb(0x34, 0xD3, 0x99));
    private static readonly SolidColorBrush StateOffBrush = new(Color.FromRgb(0x8B, 0x93, 0xA1));

    public SubSettingWindow()
    {
        InitializeComponent();

        Closing += SubSettingWindow_Closing;
        lstSubscription.SelectionChanged += LstSubscription_SelectionChanged;
        menuSubUpdateAll.Click += MenuSubUpdateAll_Click;

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.SubItems, v => v.lstSubscription.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedSource, v => v.lstSubscription.SelectedItem).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.SubAddCmd, v => v.menuSubAdd).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.SubAddCmd, v => v.menuSubAdd2).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubDeleteCmd, v => v.menuSubDelete2).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubEditCmd, v => v.menuSubEdit2).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubShareCmd, v => v.menuSubShare2).DisposeWith(disposables);

            ViewModel.ShowYesNoInteraction.RegisterHandler(interaction =>
            {
                var message = interaction.Input;
                var result = UI.ShowYesNo(message) != MessageBoxResult.No;
                interaction.SetOutput(result);
            }).DisposeWith(disposables);

            ViewModel.ShareSubInteraction.RegisterHandler(async interaction =>
            {
                var url = interaction.Input;
                if (url.IsNullOrEmpty())
                {
                    interaction.SetOutput(RxVoid.Default);
                    return;
                }
                await ShareSub(url);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);
        });
        WindowsUtils.SetDarkBorder(this, AppManager.Instance.Config.UiItem.CurrentTheme);
    }

    private async Task ShareSub(string url)
    {
        if (url.IsNullOrEmpty())
        {
            return;
        }
        var img = QRCodeWindowsUtils.GetQRCode(url);
        var dialog = new QrcodeView()
        {
            imgQrcode = { Source = img },
            txtContent = { Text = url },
        };

        await DialogHost.Show(dialog, "SubDialog");
    }

    private void SubSettingWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (ViewModel?.IsModified == true)
        {
            DialogResult = true;
        }
    }

    private void LstSubscription_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.SelectedSources = lstSubscription.SelectedItems.Cast<SubItem>().ToList();
        }
    }

    private async void MenuSubUpdateAll_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }
        await ViewModel.UpdateAllSubscriptionsAsync();
    }

    private static SubItem? RowSub(object sender)
    {
        return (sender as FrameworkElement)?.DataContext as SubItem;
    }

    private async Task SaveRowSub(SubItem sub)
    {
        await ConfigHandler.AddSubItem(AppManager.Instance.Config, sub);
        if (ViewModel != null)
        {
            ViewModel.IsModified = true;
        }
        await ViewModel?.RefreshSubItems();
    }

    private void SubRow_Loaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not FrameworkElement row || row.DataContext is not SubItem sub)
        {
            return;
        }
        var update = row.FindName("txtUpdateState") as System.Windows.Controls.TextBlock;
        if (update != null)
        {
            update.Text = sub.Enabled
                ? sub.AutoUpdateInterval > 0
                    ? string.Format(ResUI.SpSubUpdateEvery, sub.AutoUpdateInterval)
                    : ResUI.SpSubUpdateDefault
                : ResUI.SpSubUpdateOff;
            update.Foreground = sub.Enabled ? UpdateOnBrush : StateOffBrush;
        }
        var dedup = row.FindName("txtDedupState") as System.Windows.Controls.TextBlock;
        if (dedup != null)
        {
            dedup.Text = sub.DeduplicateAfterUpdate ? ResUI.SpSubDedupOn : ResUI.SpSubDedupOff;
            dedup.Foreground = sub.DeduplicateAfterUpdate ? DedupOnBrush : StateOffBrush;
            dedup.FontWeight = sub.DeduplicateAfterUpdate ? FontWeights.Medium : FontWeights.Normal;
        }
    }

    private async void SubEnabled_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub)
        {
            return;
        }
        await SaveRowSub(sub);
    }

    private async void SubDedup_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub)
        {
            return;
        }
        await SaveRowSub(sub);
    }

    private SubItem? _dragSub;
    private bool _dragCaptured;

    private int? HitRowIndex(Point posInList)
    {
        for (var i = 0; i < lstSubscription.Items.Count; i++)
        {
            if (lstSubscription.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container)
            {
                continue;
            }
            var topLeft = container.TransformToAncestor(lstSubscription).Transform(new Point(0, 0));
            if (posInList.Y >= topLeft.Y && posInList.Y < topLeft.Y + container.ActualHeight)
            {
                return i;
            }
        }
        return null;
    }

    private void SubGrip_Down(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement grip || RowSub(grip) is not { } sub || ViewModel is null)
        {
            return;
        }
        _dragSub = sub;
        _dragCaptured = true;
        grip.CaptureMouse();
        e.Handled = true;
    }

    private void SubGrip_Move(object sender, MouseEventArgs e)
    {
        if (!_dragCaptured)
        {
            return;
        }
        e.Handled = true;
    }

    private async void SubGrip_Up(object sender, MouseButtonEventArgs e)
    {
        if (!_dragCaptured || _dragSub is null || sender is not FrameworkElement grip)
        {
            return;
        }
        grip.ReleaseMouseCapture();
        _dragCaptured = false;
        var pos = e.GetPosition(lstSubscription);
        var hit = HitRowIndex(pos);
        var oldIndex = lstSubscription.Items.IndexOf(_dragSub);
        var target = hit ?? lstSubscription.Items.Count - 1;
        if (oldIndex != target && oldIndex >= 0)
        {
            await ViewModel?.MoveSubToIndexAsync(_dragSub, target);
        }
        _dragSub = null;
        e.Handled = true;
    }

    private void SubCopyUrl_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub || sub.Url.IsNullOrEmpty())
        {
            return;
        }
        try
        {
            Clipboard.SetText(sub.Url);
            NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SubSettingWindow.CopyUrl", ex);
        }
    }

    private async void SubEditOne_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub || ViewModel is null)
        {
            return;
        }
        ViewModel.SelectedSource = sub;
        await ViewModel.EditSubAsync(false);
    }

    private async void SubDeleteOne_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub || ViewModel is null)
        {
            return;
        }
        ViewModel.SelectedSource = sub;
        ViewModel.SelectedSources = [sub];
        await ViewModel.DeleteSubAsync();
    }

    private async void SubShareOne_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RowSub(sender) is not { } sub)
        {
            return;
        }
        await ShareSub(sub.Url);
    }
}
