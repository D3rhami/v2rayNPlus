using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;
using ServiceLib.Helper;
using v2rayN.Base;
using Point = System.Windows.Point;

namespace v2rayN.Views;

public partial class ProfilesView
{
    private static Config _config;
    private static readonly string _tag = "ProfilesView";
    private DateTime _lastClearSelectionAt = DateTime.MinValue;
    private Point _chipDragStartPoint;
    private double _chipDragStartOffset;
    private bool _chipDragActive;
    private bool _chipDragButtonPressed;
    private string _countryFilter = string.Empty;
    private Dictionary<string, string> _countryNameMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _typeFilterChecked = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressCountryFilterSelection;
    private static readonly Brush CountryFunnelIdleBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
    private static readonly Brush CountryFunnelActiveBrush = new SolidColorBrush(Color.FromRgb(0x30, 0x8C, 0xC6));

    public ProfilesView()
    {
        InitializeComponent();

        _config = AppManager.Instance.Config;
        CountryFunnelIdleBrush.Freeze();
        CountryFunnelActiveBrush.Freeze();

        grpChipsHost.PreviewMouseWheel += GrpScroller_PreviewMouseWheel;
        grpScroller.PreviewMouseWheel += GrpScroller_PreviewMouseWheel;
        lstGroup.PreviewMouseWheel += GrpScroller_PreviewMouseWheel;
        PreviewMouseWheel += ProfilesView_PreviewMouseWheel;
        grpScroller.PreviewMouseLeftButtonDown += GrpScroller_PreviewMouseLeftButtonDown;
        grpScroller.PreviewMouseMove += GrpScroller_PreviewMouseMove;
        grpScroller.PreviewMouseLeftButtonUp += GrpScroller_PreviewMouseLeftButtonUp;
        grpScroller.LostMouseCapture += GrpScroller_CaptureReset;
        btnAutofitColumnWidth.Click += BtnAutofitColumnWidth_Click;
        lstProfiles.PreviewKeyDown += LstProfiles_PreviewKeyDown;
        lstProfiles.SelectionChanged += LstProfiles_SelectionChanged;
        lstProfiles.LoadingRow += LstProfiles_LoadingRow;
        menuSelectAll.Click += menuSelectAll_Click;
        menuClearSelection.Click += menuClearSelection_Click;
        btnCountryFilter.Click += BtnCountryFilter_Click;
        lstCountryFilter.SelectionChanged += LstCountryFilter_SelectionChanged;
        lstCountryFilter.PreviewKeyDown += LstCountryFilter_PreviewKeyDown;
        btnTypeFilter.Click += BtnTypeFilter_Click;
        btnTypeTrash.Click += BtnTypeTrash_Click;

        if (_config.UiItem.EnableDragDropSort)
        {
            lstProfiles.AllowDrop = true;
            lstProfiles.PreviewMouseLeftButtonDown += LstProfiles_PreviewMouseLeftButtonDown;
            lstProfiles.MouseMove += LstProfiles_MouseMove;
            lstProfiles.DragEnter += LstProfiles_DragEnter;
            lstProfiles.Drop += LstProfiles_Drop;
        }

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.ProfileItems, v => v.lstProfiles.ItemsSource).DisposeWith(disposables);
            ApplyCountryFilter();
            var hostWindow = Window.GetWindow(this);
            if (hostWindow != null)
            {
                hostWindow.PreviewMouseDown += HostWindow_PreviewMouseDown;
                this.Unloaded += (_, _) => hostWindow.PreviewMouseDown -= HostWindow_PreviewMouseDown;
            }
            this.Bind(ViewModel, vm => vm.SelectedProfile, v => v.lstProfiles.SelectedItem).DisposeWith(disposables);
            ViewModel!.RefreshServersRequested.AsObservable().Subscribe((RxVoid _) =>
            {
                Application.Current?.Dispatcher.InvokeAsync(RefreshRowHeaders, System.Windows.Threading.DispatcherPriority.Background);
            }).DisposeWith(disposables);

            this.OneWayBind(ViewModel, vm => vm.SubItems, v => v.lstGroup.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedSub, v => v.lstGroup.SelectedItem).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.HideUnavailable, v => v.togHideUnavailable.IsChecked).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddSubCmd, v => v.btnAddSub).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.EditSubCmd, v => v.btnEditSub).DisposeWith(disposables);

            //servers delete
            this.BindCommand(ViewModel, vm => vm.EditServerCmd, v => v.menuEditServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveServerCmd, v => v.menuRemoveServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveDuplicateServerCmd, v => v.menuRemoveDuplicateServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveDuplicateServerCmd, v => v.btnRemoveDuplicates).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveInvalidServerResultCmd, v => v.btnRemoveUnavailable).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.KeepOnlyOkCmd, v => v.btnKeepOk).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.ServerSpeedtestStopCmd, v => v.btnSpeedtestStop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.ServerSpeedtestStopCmd, v => v.menuSpeedtestStop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.CopyServerCmd, v => v.menuCopyServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SetDefaultServerCmd, v => v.menuSetDefaultServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.ShareServerCmd, v => v.menuShareServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.GenGroupAllServerCmd, v => v.menuGenGroupAllServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.GenGroupRegionServerCmd, v => v.menuGenGroupRegionServer).DisposeWith(disposables);

            //servers move
            this.OneWayBind(ViewModel, vm => vm.SubItems, v => v.cmbMoveToGroup.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedMoveToGroup, v => v.cmbMoveToGroup.SelectedItem).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.MoveTopCmd, v => v.menuMoveTop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveUpCmd, v => v.menuMoveUp).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveDownCmd, v => v.menuMoveDown).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveBottomCmd, v => v.menuMoveBottom).DisposeWith(disposables);

            //servers ping
            this.BindCommand(ViewModel, vm => vm.MixedTestServerCmd, v => v.menuMixedTestServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.UnblockTestServerCmd, v => v.btnUnblockTest).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.TcpingServerCmd, v => v.menuTcpingServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RealPingServerCmd, v => v.menuRealPingServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.UdpTestServerCmd, v => v.menuUdpTestServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SpeedServerCmd, v => v.menuSpeedServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.UnblockTestServerCmd, v => v.menuUnblockTestServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SortServerResultCmd, v => v.menuSortServerResult).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoveInvalidServerResultCmd, v => v.menuRemoveInvalidServerResult).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.FastRealPingCmd, v => v.btnFastRealPing).DisposeWith(disposables);

            //servers export
            this.BindCommand(ViewModel, vm => vm.Export2ClientConfigCmd, v => v.menuExport2ClientConfig).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ClientConfigClipboardCmd, v => v.menuExport2ClientConfigClipboard).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ShareUrlCmd, v => v.menuExport2ShareUrl).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2ShareUrlBase64Cmd, v => v.menuExport2ShareUrlBase64).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.Export2InnerUriCmd, v => v.menuExport2InnerUri).DisposeWith(disposables);

            ViewModel.ShowYesNoInteraction.RegisterHandler(interaction =>
            {
                var message = interaction.Input;
                var dialog = new ChoiceDialog(
                    ResUI.SpRemoveConfirmation,
                    message,
                    new List<string> { ResUI.SpYesRemove, ResUI.TbCancel },
                    1)
                {
                    Owner = Window.GetWindow(this),
                };
                var confirmed = dialog.ShowDialog() == true && dialog.Choice == 0;
                interaction.SetOutput(confirmed);
            }).DisposeWith(disposables);

            ViewModel.SaveFileDialogInteraction.RegisterHandler(async interaction =>
            {
                var viewModel = ViewModel;
                if (viewModel is null)
                {
                    interaction.SetOutput(false);
                    return;
                }
                var profileItem = interaction.Input;
                if (UI.SaveFileDialog(out var fileName, "Config|*.json") != true)
                {
                    interaction.SetOutput(false);
                    return;
                }
                await viewModel.Export2ClientConfigResult(fileName, profileItem);
                interaction.SetOutput(true);
            }).DisposeWith(disposables);

            ViewModel.SetClipboardDataInteraction.RegisterHandler(interaction =>
            {
                var strData = interaction.Input;
                WindowsUtils.SetClipboardData(strData);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.ProfilesFocusInteraction.RegisterHandler(interaction =>
            {
                lstProfiles.Focus();
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.ShareServerInteraction.RegisterHandler(async interaction =>
            {
                var url = interaction.Input;
                if (url.IsNullOrEmpty())
                {
                    interaction.SetOutput(RxVoid.Default);
                    return;
                }
                await ShareServer(url);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.DispatcherRefreshServersBizInteraction.RegisterHandler(interaction =>
            {
                Application.Current?.Dispatcher.Invoke(RefreshServersBiz, DispatcherPriority.Normal);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.AdjustMainLvColWidthInteraction.RegisterHandler(interaction =>
            {
                AutofitColumnWidth();
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            });

            AppEvents.AppExitRequested
              .AsObservable()
              .ObserveOn(RxSchedulers.MainThreadScheduler)
              .Subscribe(_ => StorageUI());

            RestoreUI();
    }

    #region Event

    public async Task ShareServer(string url)
    {
        var img = QRCodeWindowsUtils.GetQRCode(url);
        var dialog = new QrcodeView()
        {
            imgQrcode = { Source = img },
            txtContent = { Text = url },
        };

        await DialogHost.Show(dialog, "RootDialog");
    }

    public void RefreshServersBiz()
    {
        AutofitColumnWidth();
        if (lstProfiles.SelectedIndex >= 0)
        {
            lstProfiles.ScrollIntoView(lstProfiles.SelectedItem, null);
        }
    }

    private void HostWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject d && !lstProfiles.IsAncestorOf(d))
        {
            lstProfiles.UnselectAll();
        }
    }

    private void LstProfiles_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.SelectedProfiles = lstProfiles.SelectedItems.Cast<ProfileItemModel>().ToList();
            if (lstProfiles.SelectedItems.Count > 0)
            {
                ViewModel.ResumeAutoSelect();
            }
        }
        foreach (var item in e.RemovedItems)
        {
            if (lstProfiles.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row)
            {
                row.Header = GetRowHeader(row);
            }
        }
        foreach (var item in e.AddedItems)
        {
            if (lstProfiles.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row)
            {
                row.Header = GetRowHeader(row);
            }
        }
    }

    private void LstProfiles_LoadingRow(object? sender, DataGridRowEventArgs e)
    {
        e.Row.Header = GetRowHeader(e.Row);
    }

    private object GetRowHeader(DataGridRow row)
    {
        if (row.Item is ProfileItemModel { IsActive: true })
        {
            return new TextBlock
            {
                Text = "✔",
                FontWeight = FontWeights.ExtraBold,
                FontSize = 15,
                Foreground = new SolidColorBrush(Colors.White),
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        return new TextBlock
        {
            Text = $"{row.GetIndex() + 1}",
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private void RefreshRowHeaders()
    {
        for (var i = 0; i < lstProfiles.Items.Count; i++)
        {
            if (lstProfiles.ItemContainerGenerator.ContainerFromIndex(i) is DataGridRow row)
            {
                row.Header = GetRowHeader(row);
            }
        }
    }

    private void LstProfiles_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_config.UiItem.DoubleClick2Activate)
        {
            ViewModel?.SetDefaultServer();
        }
        else
        {
            ViewModel?.EditServerAsync();
        }
    }

    private void LstProfiles_ColumnHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not DataGridColumnHeader colHeader || colHeader.TabIndex < 0 || colHeader.Column == null)
        {
            return;
        }

        var colName = ((MyDGTextColumn)colHeader.Column).ExName;
        ViewModel?.SortServer(colName);
    }

    private void menuSelectAll_Click(object sender, RoutedEventArgs e)
    {
        lstProfiles.SelectAll();
    }

    private async void menuClearSelection_Click(object sender, RoutedEventArgs e)
    {
        await ClearProfileSelection();
    }

    public async Task ClearProfileSelection()
    {
        if ((DateTime.UtcNow - _lastClearSelectionAt).TotalMilliseconds < 250)
        {
            return;
        }
        _lastClearSelectionAt = DateTime.UtcNow;
        lstProfiles.SelectedItems.Clear();
        ViewModel?.ClearSelection();
        await ViewModel?.ReleaseActiveServer();
    }

    private async void LstProfiles_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrlDown = Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl);
        var altDown = Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt);

        if (ctrlDown && altDown)
        {
            switch (e.Key)
            {
                case Key.T:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Tcping);
                    break;

                case Key.U:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Realping);
                    break;

                case Key.F:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Speedtest);
                    break;

                case Key.B:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.UnblockTest);
                    break;

                case Key.E:
                    ViewModel?.EditServerAsync();
                    break;

                case Key.S:
                    ViewModel?.ServerSpeedtestStop();
                    break;

                case Key.D:
                    ((ICommand)ViewModel?.RemoveDuplicateServerCmd)?.Execute(null);
                    break;

                case Key.R:
                    ((ICommand)ViewModel?.RemoveInvalidServerResultCmd)?.Execute(null);
                    break;
            }
        }
        else if (ctrlDown)
        {
            switch (e.Key)
            {
                case Key.A:
                    menuSelectAll_Click(null, null);
                    break;

                case Key.S:
                    e.Handled = true;
                    await ClearProfileSelection();
                    break;

                case Key.C:
                    ViewModel?.Export2ShareUrlAsync(false);
                    break;

                case Key.D:
                    ((ICommand)ViewModel?.CopyServerCmd)?.Execute(null);
                    break;

                case Key.E:
                    ViewModel?.ServerSpeedtest(ESpeedActionType.Mixedtest);
                    break;

                case Key.M:
                    MoveSelectedToGroup();
                    break;

                case Key.Q:
                    ViewModel?.ShareServerAsync();
                    break;
            }
        }
        else
        {
            switch (e.Key)
            {
                case Key.Enter:
                    //case Key.Return:
                    ViewModel?.SetDefaultServer();
                    break;

                case Key.Delete:
                case Key.Back:
                    ViewModel?.RemoveServerAsync();
                    break;

                case Key.T:
                    ViewModel?.MoveServer(EMove.Top);
                    break;

                case Key.U:
                    ViewModel?.MoveServer(EMove.Up);
                    break;

                case Key.D:
                    ViewModel?.MoveServer(EMove.Down);
                    break;

                case Key.B:
                    ViewModel?.MoveServer(EMove.Bottom);
                    break;

                case Key.Escape:
                    ViewModel?.ServerSpeedtestStop();
                    break;
            }
        }
    }

    private void MoveSelectedToGroup()
    {
        var groups = ViewModel?.SubItems?.ToList();
        if (groups is not { Count: > 0 })
        {
            return;
        }

        var dialog = new ChoiceDialog(
            ResUI.menuMoveToGroup,
            ResUI.menuMoveToGroup,
            groups.Select(g => g.Remarks).ToList(),
            groups.Count - 1)
        {
            Owner = Window.GetWindow(this),
        };
        var vm = ViewModel;
        if (vm != null && dialog.ShowDialog() == true && dialog.Choice >= 0 && dialog.Choice < groups.Count)
        {
            vm.SelectedMoveToGroup = groups[dialog.Choice];
        }
    }

    private void BtnAutofitColumnWidth_Click(object sender, RoutedEventArgs e)
    {
        AutofitColumnWidth();
    }

    private void AutofitColumnWidth()
    {
        try
        {
            foreach (var it in lstProfiles.Columns)
            {
                it.Width = new DataGridLength(1, DataGridLengthUnitType.Auto);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private void GrpScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }
        if (grpScroller.ScrollableHeight <= 0)
        {
            return;
        }
        grpScroller.ScrollToVerticalOffset(grpScroller.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private void ProfilesView_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }
        if (TrySlideChipsOnWheel(e))
        {
            e.Handled = true;
        }
    }

    public bool TrySlideChipsOnWheel(MouseWheelEventArgs e)
    {
        if (grpScroller.ScrollableHeight <= 0)
        {
            return false;
        }
        var pos = Mouse.GetPosition(grpChipsHost);
        if (pos.X < 0 || pos.Y < 0 || pos.X > grpChipsHost.ActualWidth || pos.Y > grpChipsHost.ActualHeight)
        {
            return false;
        }
        grpScroller.ScrollToVerticalOffset(grpScroller.VerticalOffset - e.Delta);
        return true;
    }

    private void GrpScroller_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is ScrollBar)
        {
            return;
        }
        _chipDragStartPoint = e.GetPosition(grpScroller);
        _chipDragStartOffset = grpScroller.VerticalOffset;
        _chipDragButtonPressed = true;
    }

    private void GrpScroller_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_chipDragButtonPressed || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }
        var dy = e.GetPosition(grpScroller).Y - _chipDragStartPoint.Y;
        if (!_chipDragActive && Math.Abs(dy) > 4)
        {
            _chipDragActive = true;
            grpScroller.CaptureMouse();
        }
        if (_chipDragActive)
        {
            grpScroller.ScrollToVerticalOffset(_chipDragStartOffset - dy);
            e.Handled = true;
        }
    }

    private void GrpScroller_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_chipDragActive)
        {
            grpScroller.ReleaseMouseCapture();
            e.Handled = true;
        }
        _chipDragButtonPressed = false;
        _chipDragActive = false;
    }

    private void GrpScroller_CaptureReset(object? sender, EventArgs e)
    {
        if (grpScroller.IsMouseCaptured)
        {
            return;
        }
        _chipDragButtonPressed = false;
        _chipDragActive = false;
    }

    #endregion Event

    #region CountryFilter

    private void BtnCountryFilter_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        RebuildCountryFilterItems();
        popupCountryFilter.IsOpen = true;
    }

    private void RebuildCountryFilterItems()
    {
        var source = ViewModel?.ProfileItems;
        var codes = source != null ? CountryHint.DistinctCountries(source) : [];
        _countryNameMap = codes
            .Select(c => (Code: c, Name: CountryHint.DisplayName(c)))
            .Where(t => t.Name.IsNotEmpty())
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Code, StringComparer.OrdinalIgnoreCase);
        var items = new List<string> { ResUI.SpCountryFilterAll };
        items.AddRange(_countryNameMap.Keys.OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
        _suppressCountryFilterSelection = true;
        try
        {
            lstCountryFilter.ItemsSource = items;
            lstCountryFilter.SelectedItem = _countryFilter.IsNullOrEmpty()
                ? ResUI.SpCountryFilterAll
                : _countryNameMap.FirstOrDefault(t => t.Value.Equals(_countryFilter, StringComparison.OrdinalIgnoreCase)).Key ?? ResUI.SpCountryFilterAll;
        }
        finally
        {
            _suppressCountryFilterSelection = false;
        }
    }

    private void LstCountryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressCountryFilterSelection)
        {
            return;
        }
        var selected = lstCountryFilter.SelectedItem as string;
        _countryFilter = selected.IsNullOrEmpty() || selected == ResUI.SpCountryFilterAll
            ? string.Empty
            : _countryNameMap.TryGetValue(selected, out var code) ? code : selected;
        ApplyCountryFilter();
        _suppressCountryFilterSelection = true;
        try
        {
            lstCountryFilter.SelectedItem = null;
        }
        finally
        {
            _suppressCountryFilterSelection = false;
        }
        popupCountryFilter.IsOpen = false;
    }

    private void LstCountryFilter_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }
        e.Handled = true;
        _countryFilter = string.Empty;
        ApplyCountryFilter();
        popupCountryFilter.IsOpen = false;
    }

    private void ApplyCountryFilter()
    {
        try
        {
            var items = lstProfiles.ItemsSource;
            if (items == null)
            {
                return;
            }
            var view = CollectionViewSource.GetDefaultView(items);
            if (view == null)
            {
                return;
            }
            view.Filter = o => o is ProfileItemModel profile
                && CountryHint.Matches(profile.Country, _countryFilter)
                && (_typeFilterChecked.Count == 0 || _typeFilterChecked.Contains(profile.ConfigType.ToString()));
            view.Refresh();
            btnCountryFilter.Foreground = _countryFilter.IsNullOrEmpty() ? CountryFunnelIdleBrush : CountryFunnelActiveBrush;
            btnTypeFilter.Foreground = _typeFilterChecked.Count == 0 ? CountryFunnelIdleBrush : CountryFunnelActiveBrush;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    #endregion CountryFilter

    #region TypeFilter

    private void BtnTypeFilter_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        RebuildTypeFilterItems();
        popupTypeFilter.IsOpen = true;
    }

    private void RebuildTypeFilterItems()
    {
        var source = ViewModel?.ProfileItems;
        var types = TypeFilterHelper.DistinctTypes(source ?? []);
        lstTypeFilter.Items.Clear();
        foreach (var type in types)
        {
            var check = new CheckBox
            {
                Content = type,
                IsChecked = _typeFilterChecked.Contains(type),
                Margin = new Thickness(0, 2, 0, 2)
            };
            check.Checked += (_, _) => { _typeFilterChecked.Add(type); ApplyCountryFilter(); };
            check.Unchecked += (_, _) => { _typeFilterChecked.Remove(type); ApplyCountryFilter(); };
            lstTypeFilter.Items.Add(check);
        }
    }

    private async void BtnTypeTrash_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var checkedTypes = _typeFilterChecked.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (checkedTypes.Count == 0 || ViewModel is null)
        {
            return;
        }
        var targets = ViewModel.ProfileItems
            .Where(t => checkedTypes.Contains(t.ConfigType.ToString()) && t.IndexId != _config.IndexId)
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }
        var confirm = string.Format(ResUI.SpTypeFilterTrashConfirm, targets.Count, string.Join(", ", checkedTypes));
        if (MessageBox.Show(confirm, Global.AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }
        var profiles = new List<ProfileItem>();
        foreach (var target in targets)
        {
            var entity = await AppManager.Instance.GetProfileItem(target.IndexId);
            if (entity != null)
            {
                profiles.Add(entity);
            }
        }
        await ConfigHandler.RemoveServers(_config, profiles);
        _typeFilterChecked.Clear();
        RebuildTypeFilterItems();
        await ViewModel?.RefreshServers();
        ApplyCountryFilter();
    }

    #endregion TypeFilter

    #region UI

    private void RestoreUI()
    {
        try
        {
            string[] canonicalOrder =
            [
                "ConfigType", "Remarks", "Port", "Country", "SubRemarks", "DelayVal",
                "TodayUp", "TodayDown",
                "YouTubeStatus", "NetflixStatus", "GeminiStatus", "ChatGptStatus",
                "Address", "Network", "StreamSecurity", "IpInfo",
                "SpeedVal", "TotalUp", "TotalDown"
            ];
            var widthByName = _config.UiItem.MainColumnItem.ToDictionary(t => t.Name, t => t.Width);
            var displayIndex = 0;
            foreach (var name in canonicalOrder)
            {
                foreach (var item2 in lstProfiles.Columns.Cast<MyDGTextColumn>())
                {
                    if (item2.ExName != name)
                    {
                        continue;
                    }

                    switch (name)
                    {
                        case "SubRemarks":
                            item2.Visibility = !_config.UiItem.HideColumnSubGroup ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "IpInfo":
                            item2.Visibility = _config.SpeedTestItem.IPAPIUrl.IsNotEmpty() && !_config.UiItem.HideColumnIpInfo ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "YouTubeStatus":
                            item2.Visibility = !_config.UiItem.HideColumnYouTube ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "NetflixStatus":
                            item2.Visibility = !_config.UiItem.HideColumnNetflix ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "GeminiStatus":
                            item2.Visibility = !_config.UiItem.HideColumnGemini ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "ChatGptStatus":
                            item2.Visibility = !_config.UiItem.HideColumnChatGpt ? Visibility.Visible : Visibility.Hidden;
                            break;
                        case "TodayUp":
                        case "TodayDown":
                        case "TotalUp":
                        case "TotalDown":
                            item2.Visibility = _config.GuiItem.EnableStatistics ? Visibility.Visible : Visibility.Hidden;
                            break;
                        default:
                            item2.Visibility = Visibility.Visible;
                            break;
                    }

                    if (item2.Visibility != Visibility.Visible)
                    {
                        continue;
                    }

                    item2.DisplayIndex = displayIndex++;
                    if (widthByName.TryGetValue(name, out var width) && width > 0)
                    {
                        item2.Width = width;
                    }
                    else if (name is "TodayUp" or "TodayDown" or "TotalUp" or "TotalDown")
                    {
                        item2.Width = 110;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private void StorageUI()
    {
        try
        {
            List<ColumnItem> lvColumnItem = [];
            var visibleIndex = 0;
            foreach (var item2 in lstProfiles.Columns.Cast<MyDGTextColumn>())
            {
                var visible = item2.Visibility == Visibility.Visible;
                lvColumnItem.Add(new()
                {
                    Name = item2.ExName,
                    Width = (int)(visible ? item2.ActualWidth : -1),
                    Index = visible ? visibleIndex++ : -1
                });
            }
            _config.UiItem.MainColumnItem = lvColumnItem;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    #endregion UI

    #region Drag and Drop

    private Point startPoint = new();
    private int startIndex = -1;
    private readonly string formatData = "ProfileItemModel";

    /// <summary>
    /// Helper to search up the VisualTree
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="current"></param>
    /// <returns></returns>
    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        do
        {
            if (current is T)
            {
                return (T)current;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        while (current != null);
        return null;
    }

    private void LstProfiles_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Get current mouse position
        startPoint = e.GetPosition(null);
    }

    private void LstProfiles_MouseMove(object sender, MouseEventArgs e)
    {
        // Get the current mouse position
        var mousePos = e.GetPosition(null);
        var diff = startPoint - mousePos;

        if (e.LeftButton == MouseButtonState.Pressed &&
            (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                   Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance))
        {
            // Get the dragged Item
            if (sender is not DataGrid listView)
            {
                return;
            }

            var listViewItem = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
            if (listViewItem == null)
            {
                return;           // Abort
            }
            // Find the data behind the ListViewItem
            if (listView.ItemContainerGenerator.ItemFromContainer(listViewItem) is not ProfileItemModel item)
            {
                return;                   // Abort
            }
            // Initialize the drag & drop operation
            startIndex = lstProfiles.SelectedIndex;
            DataObject dragData = new(formatData, item);
            DragDrop.DoDragDrop(listViewItem, dragData, DragDropEffects.Copy | DragDropEffects.Move);
        }
    }

    private void LstProfiles_DragEnter(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(formatData) || sender != e.Source)
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void LstProfiles_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(formatData) && sender == e.Source)
        {
            // Get the drop Item destination
            if (sender is not DataGrid listView)
            {
                return;
            }

            var listViewItem = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
            if (listViewItem == null)
            {
                // Abort
                e.Effects = DragDropEffects.None;
                return;
            }
            // Find the data behind the Item
            if (listView.ItemContainerGenerator.ItemFromContainer(listViewItem) is not ProfileItemModel item)
            {
                return;
            }
            // Move item into observable collection
            // (this will be automatically reflected to lstView.ItemsSource)
            e.Effects = DragDropEffects.Move;

            ViewModel?.MoveServerTo(startIndex, item);

            startIndex = -1;
        }
    }

    #endregion Drag and Drop
}
