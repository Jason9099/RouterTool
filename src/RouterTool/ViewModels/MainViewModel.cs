using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using RouterTool.Helpers;
using RouterTool.Models;
using RouterTool.Services;
using RouterTool.Views;

namespace RouterTool.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const string AllGroupsLabel = "全部分组";

    private readonly IRouteService _routeService;
    private readonly NetworkAdapterService _adapterService;
    private readonly PresetService _presetService;
    private readonly PingService _pingService;

    private string _destinationInput = string.Empty;
    private string _netmaskInput = "255.255.255.0";
    private string _gatewayInput = string.Empty;
    private string _metricInput = string.Empty;
    private bool _isPersistent;
    private NetworkAdapterInfo? _selectedAdapter;

    private string _presetSearchText = string.Empty;
    private string _selectedGroupFilter = AllGroupsLabel;
    private string _routeSearchText = string.Empty;
    private bool _hideSystemNoiseRoutes = true;
    private bool _onlyPersistentRoutes;

    private string _statusMessage = "就绪";
    private bool _isStatusError;
    private bool _isBusy;

    public MainViewModel()
        : this(new WindowsRouteService(), new NetworkAdapterService(), new PresetService(), new PingService())
    {
    }

    public MainViewModel(
        IRouteService routeService,
        NetworkAdapterService adapterService,
        PresetService presetService,
        PingService pingService)
    {
        _routeService = routeService;
        _adapterService = adapterService;
        _presetService = presetService;
        _pingService = pingService;

        IsAdministrator = CheckIsAdministrator();

        Adapters = [];
        DetectedGateways = [];
        Presets = [];
        Routes = [];
        PresetGroups = [AllGroupsLabel];
        Logs = [];

        PresetsView = CollectionViewSource.GetDefaultView(Presets);
        PresetsView.Filter = FilterPreset;

        RoutesView = CollectionViewSource.GetDefaultView(Routes);
        RoutesView.Filter = FilterRoute;

        AddRouteCommand = new AsyncRelayCommand(AddRouteFromFormAsync);
        AddAndSavePresetCommand = new AsyncRelayCommand(AddRouteAndSavePresetAsync);
        PingQuickTargetCommand = new AsyncRelayCommand(PingQuickTargetAsync);
        CopyCommandCommand = new RelayCommand(CopyPreviewCommand);
        RefreshAllCommand = new RelayCommand(RefreshAll);

        NewPresetCommand = new RelayCommand(CreateNewPreset);
        EditPresetCommand = new RelayCommand(p => EditPreset(p as RoutePreset));
        DeletePresetCommand = new RelayCommand(p => DeletePreset(p as RoutePreset));
        TogglePresetCommand = new AsyncRelayCommand(p => TogglePresetAsync(p as RoutePreset));
        PingPresetCommand = new AsyncRelayCommand(p => PingPresetAsync(p as RoutePreset));
        EnableFilteredGroupCommand = new AsyncRelayCommand(() => BatchTogglePresetsAsync(enable: true));
        DisableFilteredGroupCommand = new AsyncRelayCommand(() => BatchTogglePresetsAsync(enable: false));

        DeleteRouteCommand = new AsyncRelayCommand(r => DeleteSingleRouteAsync(r as RouteEntry));
        DeleteSelectedRoutesCommand = new AsyncRelayCommand(DeleteSelectedRoutesAsync);
        SaveRouteAsPresetCommand = new RelayCommand(r => SaveExistingRouteAsPreset(r as RouteEntry));
        ClearLogsCommand = new RelayCommand(() => Logs.Clear());

        LoadInitialData();
    }

    public bool IsAdministrator { get; }
    public string AdminStatusText => IsAdministrator ? "管理员权限" : "非管理员（无法修改路由）";

    public IReadOnlyList<string> CommonMasks => IpNetworkHelper.CommonMasks;
    public ObservableCollection<NetworkAdapterInfo> Adapters { get; }
    public ObservableCollection<string> DetectedGateways { get; }
    public ObservableCollection<RoutePreset> Presets { get; }
    public ObservableCollection<RouteEntry> Routes { get; }
    public ObservableCollection<string> PresetGroups { get; }
    public ObservableCollection<string> Logs { get; }

    public ICollectionView PresetsView { get; }
    public ICollectionView RoutesView { get; }

    public string DestinationInput
    {
        get => _destinationInput;
        set
        {
            if (_destinationInput != value)
            {
                _destinationInput = value;
                if (IpNetworkHelper.TryParseCidr(value, out _, out var cidrMask))
                {
                    _netmaskInput = cidrMask;
                    OnPropertyChanged(nameof(NetmaskInput));
                }
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public string NetmaskInput
    {
        get => _netmaskInput;
        set
        {
            if (_netmaskInput != value)
            {
                _netmaskInput = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public string GatewayInput
    {
        get => _gatewayInput;
        set
        {
            if (_gatewayInput != value)
            {
                _gatewayInput = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public string MetricInput
    {
        get => _metricInput;
        set
        {
            if (_metricInput != value)
            {
                _metricInput = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public bool IsPersistent
    {
        get => _isPersistent;
        set
        {
            if (_isPersistent != value)
            {
                _isPersistent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public NetworkAdapterInfo? SelectedAdapter
    {
        get => _selectedAdapter;
        set
        {
            if (_selectedAdapter != value)
            {
                _selectedAdapter = value;
                if (value is { IsAutoOption: false } && !string.IsNullOrWhiteSpace(value.Gateway))
                {
                    GatewayInput = value.Gateway;
                }
                OnPropertyChanged();
                OnPropertyChanged(nameof(CommandPreview));
            }
        }
    }

    public string CommandPreview
    {
        get
        {
            ResolveFormDestinationAndMask(out var dest, out var mask);
            var gw = string.IsNullOrWhiteSpace(GatewayInput) ? "<网关IP>" : GatewayInput.Trim();
            var d = string.IsNullOrWhiteSpace(dest) ? "<目标网段>" : dest;
            var m = string.IsNullOrWhiteSpace(mask) ? "255.255.255.0" : mask;
            int? metric = int.TryParse(MetricInput.Trim(), out var parsedMetric) && parsedMetric > 0 ? parsedMetric : null;
            int? ifIdx = SelectedAdapter is { IsAutoOption: false, InterfaceIndex: > 0 } ? SelectedAdapter.InterfaceIndex : null;

            return RouteCommandBuilder.BuildFullCommandPreview(
                RouteCommandBuilder.BuildAddArguments(d, m, gw, metric, ifIdx, IsPersistent));
        }
    }

    public string PresetSearchText
    {
        get => _presetSearchText;
        set
        {
            if (_presetSearchText != value)
            {
                _presetSearchText = value;
                OnPropertyChanged();
                PresetsView.Refresh();
            }
        }
    }

    public string SelectedGroupFilter
    {
        get => _selectedGroupFilter;
        set
        {
            if (_selectedGroupFilter != value)
            {
                _selectedGroupFilter = value;
                OnPropertyChanged();
                PresetsView.Refresh();
            }
        }
    }

    public string RouteSearchText
    {
        get => _routeSearchText;
        set
        {
            if (_routeSearchText != value)
            {
                _routeSearchText = value;
                OnPropertyChanged();
                RoutesView.Refresh();
            }
        }
    }

    public bool HideSystemNoiseRoutes
    {
        get => _hideSystemNoiseRoutes;
        set
        {
            if (_hideSystemNoiseRoutes != value)
            {
                _hideSystemNoiseRoutes = value;
                OnPropertyChanged();
                RoutesView.Refresh();
            }
        }
    }

    public bool OnlyPersistentRoutes
    {
        get => _onlyPersistentRoutes;
        set
        {
            if (_onlyPersistentRoutes != value)
            {
                _onlyPersistentRoutes = value;
                OnPropertyChanged();
                RoutesView.Refresh();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        set
        {
            if (_isStatusError != value)
            {
                _isStatusError = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy != value)
            {
                _isBusy = value;
                OnPropertyChanged();
            }
        }
    }

    public int ActivePresetCount => Presets.Count(p => p.IsActive);
    public int TotalRouteCount => Routes.Count;

    public ICommand AddRouteCommand { get; }
    public ICommand AddAndSavePresetCommand { get; }
    public ICommand PingQuickTargetCommand { get; }
    public ICommand CopyCommandCommand { get; }
    public ICommand RefreshAllCommand { get; }

    public ICommand NewPresetCommand { get; }
    public ICommand EditPresetCommand { get; }
    public ICommand DeletePresetCommand { get; }
    public ICommand TogglePresetCommand { get; }
    public ICommand PingPresetCommand { get; }
    public ICommand EnableFilteredGroupCommand { get; }
    public ICommand DisableFilteredGroupCommand { get; }

    public ICommand DeleteRouteCommand { get; }
    public ICommand DeleteSelectedRoutesCommand { get; }
    public ICommand SaveRouteAsPresetCommand { get; }
    public ICommand ClearLogsCommand { get; }

    private void LoadInitialData()
    {
        var loadedPresets = _presetService.Load();
        Presets.Clear();
        foreach (var p in loadedPresets)
        {
            Presets.Add(p);
        }

        RebuildGroupFilterList();
        RefreshAll();
    }

    private IReadOnlyList<NetworkAdapterInfo> _allAdapters = [];

    public void RefreshAll()
    {
        var allAdapters = _adapterService.GetAdapters();
        _allAdapters = allAdapters;
        var usableAdapters = allAdapters.Where(a => a.IsUsableForRouting).ToList();
        var previousIfIndex = SelectedAdapter?.InterfaceIndex;

        Adapters.Clear();
        var autoOption = new NetworkAdapterInfo { IsAutoOption = true, InterfaceIndex = 0 };
        Adapters.Add(autoOption);
        foreach (var adapter in usableAdapters)
        {
            Adapters.Add(adapter);
        }

        DetectedGateways.Clear();
        foreach (var gw in usableAdapters
                     .Where(a => !string.IsNullOrWhiteSpace(a.Gateway))
                     .Select(a => a.Gateway)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            DetectedGateways.Add(gw);
        }

        SelectedAdapter = previousIfIndex is > 0
            ? Adapters.FirstOrDefault(a => a.InterfaceIndex == previousIfIndex) ?? autoOption
            : autoOption;

        if (string.IsNullOrWhiteSpace(GatewayInput) && DetectedGateways.Count > 0)
        {
            GatewayInput = DetectedGateways[0];
        }

        RefreshRoutesOnly(allAdapters);
    }

    private void RefreshRoutesOnly(IReadOnlyList<NetworkAdapterInfo>? cachedAdapters = null)
    {
        var adapterList = cachedAdapters ?? _allAdapters;
        var adapterMap = adapterList
            .GroupBy(a => a.InterfaceIndex)
            .ToDictionary(g => g.Key, g => g.First());

        var liveRoutes = _routeService.GetRoutes(adapterMap);
        Routes.Clear();
        foreach (var r in liveRoutes)
        {
            Routes.Add(r);
        }

        PresetService.SyncActiveStates(Presets, Routes);
        PresetsView.Refresh();
        RoutesView.Refresh();

        OnPropertyChanged(nameof(ActivePresetCount));
        OnPropertyChanged(nameof(TotalRouteCount));
    }

    private void ResolveFormDestinationAndMask(out string destination, out string netmask)
    {
        if (IpNetworkHelper.TryParseCidr(DestinationInput, out var cidrDest, out var cidrMask))
        {
            destination = cidrDest;
            netmask = cidrMask;
            return;
        }

        netmask = NetmaskInput.Trim();
        var rawDest = DestinationInput.Trim();
        if (IpNetworkHelper.TryParseIPv4(rawDest, out _) && IpNetworkHelper.IsValidSubnetMask(netmask))
        {
            destination = IpNetworkHelper.GetNetworkAddress(rawDest, netmask);
        }
        else
        {
            destination = rawDest;
        }
    }

    private bool ValidateForm(out string destination, out string netmask, out string gateway, out int? metric, out int? ifIndex)
    {
        ResolveFormDestinationAndMask(out destination, out netmask);
        gateway = GatewayInput.Trim();
        metric = null;
        ifIndex = SelectedAdapter is { IsAutoOption: false, InterfaceIndex: > 0 } ? SelectedAdapter.InterfaceIndex : null;

        if (!IpNetworkHelper.TryParseIPv4(destination, out _))
        {
            SetStatus("目标网段/IP 格式无效，请输入如 192.168.10.0 或 192.168.10.0/24。", isError: true);
            return false;
        }

        if (!IpNetworkHelper.IsValidSubnetMask(netmask))
        {
            SetStatus("子网掩码格式无效，例如 255.255.255.0 或 255.255.255.255。", isError: true);
            return false;
        }

        if (!IpNetworkHelper.TryParseIPv4(gateway, out _))
        {
            SetStatus("网关 IP 格式无效，请填写或选择有效的 IPv4 网关。", isError: true);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(MetricInput))
        {
            if (!int.TryParse(MetricInput.Trim(), out var parsedMetric) || parsedMetric <= 0)
            {
                SetStatus("跃点数（Metric）必须为正整数，或留空由系统自动决定。", isError: true);
                return false;
            }
            metric = parsedMetric;
        }

        return true;
    }

    private async Task AddRouteFromFormAsync()
    {
        if (!ValidateForm(out var dest, out var mask, out var gw, out var metric, out var ifIdx))
        {
            return;
        }

        await ExecuteWithBusyAsync(async () =>
        {
            var result = await _routeService.AddRouteAsync(dest, mask, gw, metric, ifIdx, IsPersistent);
            RecordResult(result);
            RefreshRoutesOnly();
        });
    }

    private async Task AddRouteAndSavePresetAsync()
    {
        if (!ValidateForm(out var dest, out var mask, out var gw, out var metric, out var ifIdx))
        {
            return;
        }

        var draft = new RoutePreset
        {
            Name = $"PLC {dest}",
            Group = SelectedGroupFilter == AllGroupsLabel ? "默认分组" : SelectedGroupFilter,
            Destination = dest,
            Netmask = mask,
            Gateway = gw,
            InterfaceIndex = ifIdx,
            Metric = metric,
            IsPersistent = IsPersistent,
            PingTarget = IpNetworkHelper.TryParseIPv4(DestinationInput.Split('/')[0], out _)
                ? DestinationInput.Split('/')[0].Trim()
                : dest
        };

        var dialog = new PresetDialog(draft, Adapters, DetectedGateways, GetExistingGroupNames())
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        Presets.Add(dialog.Preset);
        SavePresetsAndRefreshGroups();

        await ExecuteWithBusyAsync(async () =>
        {
            var p = dialog.Preset;
            var result = await _routeService.AddRouteAsync(
                p.Destination, p.Netmask, p.Gateway, p.Metric, p.InterfaceIndex, p.IsPersistent);
            RecordResult(result);
            RefreshRoutesOnly();
        });
    }

    private async Task PingQuickTargetAsync()
    {
        var rawTarget = DestinationInput.Trim();
        if (rawTarget.Contains('/'))
        {
            rawTarget = rawTarget.Split('/')[0];
        }

        if (string.IsNullOrWhiteSpace(rawTarget))
        {
            rawTarget = GatewayInput.Trim();
        }

        await ExecuteWithBusyAsync(async () =>
        {
            SetStatus($"正在 Ping {rawTarget} ...", isError: false);
            var res = await _pingService.PingAsync(rawTarget);
            SetStatus($"Ping {res.Target}: {res.Message}", isError: !res.Success);
            AppendLog($"[Ping] {res.Target} -> {res.Message}");
        });
    }

    private void CopyPreviewCommand()
    {
        try
        {
            Clipboard.SetText(CommandPreview);
            SetStatus($"已复制命令: {CommandPreview}", isError: false);
        }
        catch (Exception ex)
        {
            SetStatus($"复制失败: {ex.Message}", isError: true);
        }
    }

    private void CreateNewPreset()
    {
        ResolveFormDestinationAndMask(out var dest, out var mask);
        var draft = new RoutePreset
        {
            Group = SelectedGroupFilter == AllGroupsLabel ? "默认分组" : SelectedGroupFilter,
            Destination = IpNetworkHelper.TryParseIPv4(dest, out _) ? dest : string.Empty,
            Netmask = IpNetworkHelper.IsValidSubnetMask(mask) ? mask : "255.255.255.0",
            Gateway = GatewayInput.Trim(),
            InterfaceIndex = SelectedAdapter is { IsAutoOption: false, InterfaceIndex: > 0 } ? SelectedAdapter.InterfaceIndex : null,
            IsPersistent = IsPersistent
        };

        var dialog = new PresetDialog(draft, Adapters, DetectedGateways, GetExistingGroupNames())
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true)
        {
            Presets.Add(dialog.Preset);
            SavePresetsAndRefreshGroups();
            RefreshRoutesOnly();
            SetStatus($"已新增常用路由预设「{dialog.Preset.Name}」。", isError: false);
        }
    }

    private void EditPreset(RoutePreset? preset)
    {
        if (preset is null)
        {
            return;
        }

        var dialog = new PresetDialog(preset.Clone(), Adapters, DetectedGateways, GetExistingGroupNames())
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true)
        {
            var idx = Presets.IndexOf(preset);
            if (idx >= 0)
            {
                Presets[idx] = dialog.Preset;
                SavePresetsAndRefreshGroups();
                RefreshRoutesOnly();
                SetStatus($"已更新预设「{dialog.Preset.Name}」。", isError: false);
            }
        }
    }

    private void DeletePreset(RoutePreset? preset)
    {
        if (preset is null)
        {
            return;
        }

        var confirm = MessageBox.Show(
            $"确定要删除预设「{preset.Name}」吗？（不会影响系统当前已添加的路由）",
            "确认删除预设",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm == MessageBoxResult.Yes)
        {
            Presets.Remove(preset);
            SavePresetsAndRefreshGroups();
            RefreshRoutesOnly();
            SetStatus($"已删除预设「{preset.Name}」。", isError: false);
        }
    }

    private async Task TogglePresetAsync(RoutePreset? preset)
    {
        if (preset is null)
        {
            return;
        }

        await ExecuteWithBusyAsync(async () =>
        {
            RouteOperationResult result = preset.IsActive
                ? await _routeService.DeleteRouteAsync(preset.Destination, preset.Netmask, preset.Gateway, preset.InterfaceIndex)
                : await _routeService.AddRouteAsync(preset.Destination, preset.Netmask, preset.Gateway, preset.Metric, preset.InterfaceIndex, preset.IsPersistent);

            RecordResult(result);
            RefreshRoutesOnly();
        });
    }

    private async Task BatchTogglePresetsAsync(bool enable)
    {
        var targets = PresetsView.Cast<RoutePreset>()
            .Where(p => enable ? !p.IsActive : p.IsActive)
            .ToList();

        if (targets.Count == 0)
        {
            SetStatus(enable ? "当前筛选范围内的预设已全部生效。" : "当前筛选范围内没有正在生效的预设。", isError: false);
            return;
        }

        await ExecuteWithBusyAsync(async () =>
        {
            int ok = 0;
            int fail = 0;
            foreach (var p in targets)
            {
                var res = enable
                    ? await _routeService.AddRouteAsync(p.Destination, p.Netmask, p.Gateway, p.Metric, p.InterfaceIndex, p.IsPersistent)
                    : await _routeService.DeleteRouteAsync(p.Destination, p.Netmask, p.Gateway, p.InterfaceIndex);
                AppendLog(res.Summary);
                if (res.Success) ok++; else fail++;
            }

            RefreshRoutesOnly();
            SetStatus(
                $"批量{(enable ? "启用" : "停用")}完成：成功 {ok} 条，失败 {fail} 条。",
                isError: fail > 0);
        });
    }

    private async Task PingPresetAsync(RoutePreset? preset)
    {
        if (preset is null)
        {
            return;
        }

        var target = string.IsNullOrWhiteSpace(preset.PingTarget) ? preset.Destination : preset.PingTarget;
        preset.LastPingResult = "检测中...";

        var res = await _pingService.PingAsync(target);
        preset.LastPingResult = res.Message;
        SetStatus($"Ping {preset.Name} ({res.Target}): {res.Message}", isError: !res.Success);
        AppendLog($"[Ping] {preset.Name} ({res.Target}) -> {res.Message}");
    }

    private async Task DeleteSingleRouteAsync(RouteEntry? route)
    {
        if (route is null)
        {
            return;
        }

        if (route.IsDefaultRoute)
        {
            var warn = MessageBox.Show(
                $"警告：您正在尝试删除默认路由 (0.0.0.0 -> {route.Gateway})，这可能导致本机立即断网！\n确定要继续吗？",
                "高危操作确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (warn != MessageBoxResult.Yes)
            {
                return;
            }
        }

        await ExecuteWithBusyAsync(async () =>
        {
            var res = await _routeService.DeleteRouteAsync(
                route.Destination,
                route.Netmask,
                route.Gateway,
                route.InterfaceIndex > 0 ? route.InterfaceIndex : null);
            RecordResult(res);
            RefreshRoutesOnly();
        });
    }

    private async Task DeleteSelectedRoutesAsync()
    {
        var selected = Routes.Where(r => r.IsSelected).ToList();
        if (selected.Count == 0)
        {
            SetStatus("请先在系统路由表中勾选要删除的路由。", isError: true);
            return;
        }

        var hasDefault = selected.Any(r => r.IsDefaultRoute);
        var message = hasDefault
            ? $"选中的 {selected.Count} 条路由中包含默认路由 (0.0.0.0)，删除后可能导致断网！确定继续吗？"
            : $"确定要删除选中的 {selected.Count} 条静态路由吗？";

        var confirm = MessageBox.Show(
            message,
            "确认批量删除路由",
            MessageBoxButton.YesNo,
            hasDefault ? MessageBoxImage.Warning : MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        await ExecuteWithBusyAsync(async () =>
        {
            int ok = 0;
            int fail = 0;
            foreach (var r in selected)
            {
                var res = await _routeService.DeleteRouteAsync(
                    r.Destination,
                    r.Netmask,
                    r.Gateway,
                    r.InterfaceIndex > 0 ? r.InterfaceIndex : null);
                AppendLog(res.Summary);
                if (res.Success) ok++; else fail++;
            }

            RefreshRoutesOnly();
            SetStatus($"批量删除完成：成功 {ok} 条，失败 {fail} 条。", isError: fail > 0);
        });
    }

    private void SaveExistingRouteAsPreset(RouteEntry? route)
    {
        if (route is null)
        {
            return;
        }

        var draft = new RoutePreset
        {
            Name = $"路由 {route.Destination}",
            Group = SelectedGroupFilter == AllGroupsLabel ? "默认分组" : SelectedGroupFilter,
            Destination = route.Destination,
            Netmask = route.Netmask,
            Gateway = route.Gateway,
            InterfaceIndex = route.InterfaceIndex > 0 ? route.InterfaceIndex : null,
            IsPersistent = route.IsPersistent,
            PingTarget = route.Destination
        };

        var dialog = new PresetDialog(draft, Adapters, DetectedGateways, GetExistingGroupNames())
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true)
        {
            Presets.Add(dialog.Preset);
            SavePresetsAndRefreshGroups();
            RefreshRoutesOnly();
            SetStatus($"已将路由 {route.Destination} 保存为预设「{dialog.Preset.Name}」。", isError: false);
        }
    }

    private void SavePresetsAndRefreshGroups()
    {
        _presetService.Save(Presets);
        RebuildGroupFilterList();
        OnPropertyChanged(nameof(ActivePresetCount));
    }

    private void RebuildGroupFilterList()
    {
        var current = SelectedGroupFilter;
        var groups = GetExistingGroupNames();

        PresetGroups.Clear();
        PresetGroups.Add(AllGroupsLabel);
        foreach (var g in groups)
        {
            PresetGroups.Add(g);
        }

        SelectedGroupFilter = PresetGroups.Contains(current) ? current : AllGroupsLabel;
    }

    private List<string> GetExistingGroupNames()
    {
        return Presets
            .Select(p => string.IsNullOrWhiteSpace(p.Group) ? "默认分组" : p.Group.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private bool FilterPreset(object obj)
    {
        if (obj is not RoutePreset p)
        {
            return false;
        }

        if (SelectedGroupFilter != AllGroupsLabel &&
            !string.Equals(p.Group, SelectedGroupFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(PresetSearchText))
        {
            return true;
        }

        var kw = PresetSearchText.Trim();
        return p.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               p.Group.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               p.Destination.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               p.Gateway.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               p.Notes.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    private bool FilterRoute(object obj)
    {
        if (obj is not RouteEntry r)
        {
            return false;
        }

        if (HideSystemNoiseRoutes && r.IsSystemNoiseRoute)
        {
            return false;
        }

        if (OnlyPersistentRoutes && !r.IsPersistent)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(RouteSearchText))
        {
            return true;
        }

        var kw = RouteSearchText.Trim();
        return r.Destination.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               r.Netmask.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               r.Gateway.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               r.InterfaceName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
               r.MatchedPresetName.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    private async Task ExecuteWithBusyAsync(Func<Task> action)
    {
        try
        {
            IsBusy = true;
            await action();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RecordResult(RouteOperationResult result)
    {
        AppendLog(result.Summary);
        SetStatus(result.Summary, isError: !result.Success);
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }

    private void AppendLog(string message)
    {
        Logs.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
        while (Logs.Count > 100)
        {
            Logs.RemoveAt(Logs.Count - 1);
        }
    }

    private static bool CheckIsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
