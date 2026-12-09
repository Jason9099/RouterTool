namespace RouterTool.Models;

/// <summary>
/// 表示本机可用的 IPv4 网络适配器信息。
/// </summary>
public sealed class NetworkAdapterInfo
{
    public int InterfaceIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Gateway { get; set; } = string.Empty;
    public bool IsUp { get; set; }
    public bool IsAutoOption { get; set; }

    /// <summary>
    /// 判断是否为 APIPA 自动私有地址（169.254.x.x，常见于未连接或虚拟网卡）。
    /// </summary>
    public bool IsApipaAddress =>
        IpAddress.StartsWith("169.254.", StringComparison.Ordinal);

    /// <summary>
    /// 判断该网卡是否适合在路由出口下拉框中展示（已连接且拥有有效非 APIPA IPv4 地址）。
    /// </summary>
    public bool IsUsableForRouting =>
        IsAutoOption || (IsUp && !string.IsNullOrWhiteSpace(IpAddress) && !IsApipaAddress);

    public string DisplayName
    {
        get
        {
            if (IsAutoOption)
            {
                return "自动选择网卡 (不指定 IF)";
            }

            var ipPart = string.IsNullOrWhiteSpace(IpAddress) ? "无IP" : IpAddress;
            var gwPart = string.IsNullOrWhiteSpace(Gateway) ? "" : $", 网关: {Gateway}";
            return $"{Name} [IF {InterfaceIndex}] ({ipPart}{gwPart})";
        }
    }
}
