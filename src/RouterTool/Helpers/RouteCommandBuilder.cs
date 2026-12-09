using System.Text;

namespace RouterTool.Helpers;

/// <summary>
/// 统一构建 Windows route.exe 命令行参数，确保界面预览与实际执行完全一致。
/// </summary>
public static class RouteCommandBuilder
{
    public static string BuildAddArguments(
        string destination,
        string netmask,
        string gateway,
        int? metric = null,
        int? interfaceIndex = null,
        bool persistent = false)
    {
        var sb = new StringBuilder();
        if (persistent)
        {
            sb.Append("-p ");
        }

        sb.Append("add ")
          .Append(destination.Trim())
          .Append(" mask ")
          .Append(netmask.Trim())
          .Append(' ')
          .Append(gateway.Trim());

        if (metric is > 0)
        {
            sb.Append(" metric ").Append(metric.Value);
        }

        if (interfaceIndex is > 0)
        {
            sb.Append(" if ").Append(interfaceIndex.Value);
        }

        return sb.ToString();
    }

    public static string BuildDeleteArguments(
        string destination,
        string? netmask = null,
        string? gateway = null,
        int? interfaceIndex = null)
    {
        var sb = new StringBuilder();
        sb.Append("delete ").Append(destination.Trim());

        if (!string.IsNullOrWhiteSpace(netmask))
        {
            sb.Append(" mask ").Append(netmask.Trim());
        }

        if (!string.IsNullOrWhiteSpace(gateway) && gateway.Trim() != "0.0.0.0")
        {
            sb.Append(' ').Append(gateway.Trim());
        }

        if (interfaceIndex is > 0)
        {
            sb.Append(" if ").Append(interfaceIndex.Value);
        }

        return sb.ToString();
    }

    public static string BuildFullCommandPreview(string arguments)
        => $"route {arguments}";
}
