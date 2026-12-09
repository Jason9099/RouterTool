using System.Net.NetworkInformation;
using System.Net.Sockets;
using RouterTool.Models;

namespace RouterTool.Services;

/// <summary>
/// 枚举本机 IPv4 网络适配器、接口索引（IF）与默认网关。
/// </summary>
public sealed class NetworkAdapterService
{
    public IReadOnlyList<NetworkAdapterInfo> GetAdapters()
    {
        var result = new List<NetworkAdapterInfo>();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            if (!nic.Supports(NetworkInterfaceComponent.IPv4))
            {
                continue;
            }

            try
            {
                var ipProps = nic.GetIPProperties();
                var ipv4Props = ipProps.GetIPv4Properties();
                if (ipv4Props is null)
                {
                    continue;
                }

                var ipv4Addr = ipProps.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    ?.Address.ToString() ?? string.Empty;

                var gateway = ipProps.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork &&
                                         g.Address.ToString() != "0.0.0.0")
                    ?.Address.ToString() ?? string.Empty;

                result.Add(new NetworkAdapterInfo
                {
                    InterfaceIndex = ipv4Props.Index,
                    Name = nic.Name,
                    Description = nic.Description,
                    IpAddress = ipv4Addr,
                    Gateway = gateway,
                    IsUp = nic.OperationalStatus == OperationalStatus.Up
                });
            }
            catch
            {
                // 忽略个别虚拟网卡属性不可读的情况
            }
        }

        // 优先展示已连接且有网关/IP 的网卡
        return result
            .OrderByDescending(a => a.IsUp)
            .ThenByDescending(a => !string.IsNullOrWhiteSpace(a.Gateway))
            .ThenByDescending(a => !string.IsNullOrWhiteSpace(a.IpAddress))
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
