using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace RouterTool.Models;

/// <summary>
/// 表示用户保存的常用 PLC / 远端设备静态路由预设。
/// </summary>
public sealed class RoutePreset : INotifyPropertyChanged
{
    private bool _isActive;
    private bool _isActivePersistent;
    private string _lastPingResult = string.Empty;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Group { get; set; } = "默认分组";
    public string Destination { get; set; } = string.Empty;
    public string Netmask { get; set; } = "255.255.255.0";
    public string Gateway { get; set; } = string.Empty;
    public int? InterfaceIndex { get; set; }
    public int? Metric { get; set; }
    public bool IsPersistent { get; set; }
    public string PingTarget { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive != value)
            {
                _isActive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(ToggleButtonText));
            }
        }
    }

    [JsonIgnore]
    public bool IsActivePersistent
    {
        get => _isActivePersistent;
        set
        {
            if (_isActivePersistent != value)
            {
                _isActivePersistent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    [JsonIgnore]
    public string LastPingResult
    {
        get => _lastPingResult;
        set
        {
            if (_lastPingResult != value)
            {
                _lastPingResult = value;
                OnPropertyChanged();
            }
        }
    }

    [JsonIgnore]
    public string StatusText => IsActive
        ? (IsActivePersistent ? "已生效 (永久)" : "已生效 (临时)")
        : "未生效";

    [JsonIgnore]
    public string ToggleButtonText => IsActive ? "停用" : "启用";

    [JsonIgnore]
    public string PersistenceModeText => IsPersistent ? "永久 (-p)" : "临时";

    public RoutePreset Clone() => new()
    {
        Id = Id,
        Name = Name,
        Group = Group,
        Destination = Destination,
        Netmask = Netmask,
        Gateway = Gateway,
        InterfaceIndex = InterfaceIndex,
        Metric = Metric,
        IsPersistent = IsPersistent,
        PingTarget = PingTarget,
        Notes = Notes,
        IsActive = IsActive,
        IsActivePersistent = IsActivePersistent,
        LastPingResult = LastPingResult
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
