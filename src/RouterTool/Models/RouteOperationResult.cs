namespace RouterTool.Models;

/// <summary>
/// 表示一次 route 命令执行的结果与日志。
/// </summary>
public sealed class RouteOperationResult
{
    public bool Success { get; init; }
    public string Command { get; init; } = string.Empty;
    public string Output { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public int ExitCode { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.Now;

    public string Summary => Success
        ? $"[成功] {Command}"
        : $"[失败] {Command} -> {(string.IsNullOrWhiteSpace(ErrorMessage) ? Output : ErrorMessage)}";
}

/// <summary>
/// 表示一次 Ping 检测结果。
/// </summary>
public sealed class PingCheckResult
{
    public bool Success { get; init; }
    public string Target { get; init; } = string.Empty;
    public long RoundtripMs { get; init; }
    public string Message { get; init; } = string.Empty;
}
