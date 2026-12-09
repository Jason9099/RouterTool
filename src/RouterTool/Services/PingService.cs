using System.Net.NetworkInformation;
using RouterTool.Models;

namespace RouterTool.Services;

/// <summary>
/// 异步 ICMP Ping 连通性检测服务。
/// </summary>
public sealed class PingService
{
    public async Task<PingCheckResult> PingAsync(string targetHost, int timeoutMs = 1500)
    {
        if (string.IsNullOrWhiteSpace(targetHost))
        {
            return new PingCheckResult
            {
                Success = false,
                Target = string.Empty,
                Message = "请先输入要检测的目标 IP 地址。"
            };
        }

        var host = targetHost.Trim();
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs);
            if (reply.Status == IPStatus.Success)
            {
                return new PingCheckResult
                {
                    Success = true,
                    Target = host,
                    RoundtripMs = reply.RoundtripTime,
                    Message = $"通畅 ({reply.RoundtripTime} ms)"
                };
            }

            return new PingCheckResult
            {
                Success = false,
                Target = host,
                Message = $"不可达 ({reply.Status})"
            };
        }
        catch (Exception ex)
        {
            return new PingCheckResult
            {
                Success = false,
                Target = host,
                Message = $"检测失败: {ex.InnerException?.Message ?? ex.Message}"
            };
        }
    }
}
