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
