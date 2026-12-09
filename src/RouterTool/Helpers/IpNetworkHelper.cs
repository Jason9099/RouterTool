using System.Net;
using System.Net.Sockets;

namespace RouterTool.Helpers;

/// <summary>
/// 提供 IPv4 地址、子网掩码与 CIDR 解析、校验及网络地址归整工具。
/// </summary>
public static class IpNetworkHelper
{
    public static readonly IReadOnlyList<string> CommonMasks =
    [
        "255.255.255.0",
        "255.255.255.255",
        "255.255.0.0",
        "255.0.0.0",
        "255.255.255.128",
        "255.255.255.192",
        "255.255.255.224",
        "255.255.255.240",
        "255.255.255.248",
        "255.255.255.252"
    ];

    /// <summary>
    /// 判断字符串是否为合法 IPv4 地址。
    /// </summary>
    public static bool TryParseIPv4(string? input, out IPAddress address)
    {
        address = IPAddress.None;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        // 拒绝简写形式（如 "192.168.1"），严格要求四段点分十进制
        if (trimmed.Count(c => c == '.') != 3)
        {
            return false;
        }

        if (!IPAddress.TryParse(trimmed, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        address = parsed;
        return true;
    }

    /// <summary>
    /// 校验子网掩码是否为合法的连续高位 1 掩码（如 255.255.255.0）。
    /// </summary>
    public static bool IsValidSubnetMask(string? maskText)
    {
        if (!TryParseIPv4(maskText, out var maskIp))
        {
            return false;
        }

        var value = ToUInt32BigEndian(maskIp);
        if (value == 0)
        {
            return true; // 0.0.0.0 用于默认路由
        }

        var inverted = ~value;
        return (inverted & (inverted + 1)) == 0;
    }

    /// <summary>
    /// 将 CIDR 前缀长度 (0-32) 转换为点分十进制子网掩码。
    /// </summary>
    public static string PrefixLengthToMask(int prefixLength)
    {
        if (prefixLength < 0 || prefixLength > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(prefixLength), "CIDR 前缀长度必须在 0 到 32 之间。");
        }

        uint mask = prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);
        return FromUInt32BigEndian(mask).ToString();
    }

    /// <summary>
    /// 尝试解析 CIDR 输入（如 "192.168.10.0/24" 或 "192.168.10.5/32"）。
    /// 自动归整目标网络地址（network = ip &amp; mask）。
    /// </summary>
    public static bool TryParseCidr(string? input, out string networkAddress, out string subnetMask)
    {
        networkAddress = string.Empty;
        subnetMask = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var parts = input.Trim().Split('/');
        if (parts.Length != 2)
        {
            return false;
        }

        if (!TryParseIPv4(parts[0], out var ip))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var prefix) || prefix < 0 || prefix > 32)
        {
            return false;
        }

        subnetMask = PrefixLengthToMask(prefix);
        networkAddress = GetNetworkAddress(ip.ToString(), subnetMask);
        return true;
    }

    /// <summary>
    /// 计算给定 IP 与子网掩码对应的网络地址（IP &amp; Mask），避免 Windows route add 因主机位非零报错。
    /// </summary>
    public static string GetNetworkAddress(string ipText, string maskText)
    {
        if (!TryParseIPv4(ipText, out var ip) || !TryParseIPv4(maskText, out var mask))
        {
            return ipText;
        }

        var network = ToUInt32BigEndian(ip) & ToUInt32BigEndian(mask);
        return FromUInt32BigEndian(network).ToString();
    }

    /// <summary>
    /// 从原生 Windows API 返回的小端序 uint IPv4 数值转换为点分十进制字符串。
    /// </summary>
    public static string FromNativeUInt32(uint nativeAddress)
    {
        return new IPAddress(nativeAddress).ToString();
    }

    /// <summary>
    /// 解析 Windows 注册表 PersistentRoutes 键名（格式：Destination,Netmask,Gateway,Metric）。
    /// </summary>
    public static bool TryParsePersistentRouteKey(
        string? valueName,
        out string destination,
        out string netmask,
        out string gateway,
        out int metric)
    {
        destination = string.Empty;
        netmask = string.Empty;
        gateway = string.Empty;
        metric = 0;

        if (string.IsNullOrWhiteSpace(valueName))
        {
            return false;
        }

        var parts = valueName.Split(',');
        if (parts.Length < 3)
        {
            return false;
        }

        if (!TryParseIPv4(parts[0], out var destIp) ||
            !TryParseIPv4(parts[1], out var maskIp) ||
            !TryParseIPv4(parts[2], out var gwIp))
        {
            return false;
        }

        destination = destIp.ToString();
        netmask = maskIp.ToString();
        gateway = gwIp.ToString();

        if (parts.Length >= 4 && int.TryParse(parts[3].Trim(), out var parsedMetric))
        {
            metric = parsedMetric;
        }

        return true;
    }

    private static uint ToUInt32BigEndian(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return ((uint)bytes[0] << 24) |
               ((uint)bytes[1] << 16) |
               ((uint)bytes[2] << 8) |
               bytes[3];
    }

    private static IPAddress FromUInt32BigEndian(uint value)
    {
        return new IPAddress(
        [
            (byte)((value >> 24) & 0xFF),
            (byte)((value >> 16) & 0xFF),
            (byte)((value >> 8) & 0xFF),
            (byte)(value & 0xFF)
        ]);
    }
}
