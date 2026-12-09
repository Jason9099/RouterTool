using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RouterTool.Models;

/// <summary>
/// 表示 Windows 系统中一条活跃或永久的 IPv4 路由条目。
/// </summary>
public sealed class RouteEntry : INotifyPropertyChanged
{
    private bool _isSelected;
    private string _matchedPresetName = string.Empty;

    public string Destination { get; set; } = string.Empty;
    public string Netmask { get; set; } = string.Empty;
    public string Gateway { get; set; } = string.Empty;
    public int InterfaceIndex { get; set; }
    public string InterfaceName { get; set; } = string.Empty;
    public string InterfaceIp { get; set; } = string.Empty;
    public int Metric { get; set; }
    public bool IsPersistent { get; set; }
    public uint Protocol { get; set; }
    public uint RouteType { get; set; }

    public string PersistenceLabel => IsPersistent ? "永久 (-p)" : "临时";

    public string InterfaceDisplay =>
        string.IsNullOrWhiteSpace(InterfaceName)
            ? $"IF {InterfaceIndex}"
            : $"{InterfaceName} (IF {InterfaceIndex})";

    public bool IsDefaultRoute => Destination == "0.0.0.0" && Netmask == "0.0.0.0";

    /// <summary>
    /// 判断是否为系统自动维护的环回、广播、组播或链路本地路由（用于筛选隐藏杂项）。
    /// </summary>
    public bool IsSystemNoiseRoute =>
        Destination.StartsWith("127.", StringComparison.Ordinal) ||
        Destination.StartsWith("224.", StringComparison.Ordinal) ||
        Destination.StartsWith("255.", StringComparison.Ordinal) ||
        Destination.StartsWith("169.254.", StringComparison.Ordinal) ||
        Netmask == "255.255.255.255" && (Gateway == "0.0.0.0" || Gateway == "127.0.0.1" || Gateway == InterfaceIp);

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public string MatchedPresetName
    {
        get => _matchedPresetName;
        set
        {
            if (_matchedPresetName != value)
            {
                _matchedPresetName = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
