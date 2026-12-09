using System.IO;
using System.Text.Json;
using RouterTool.Models;

namespace RouterTool.Services;

/// <summary>
/// 管理常用 PLC 路由预设的本地 JSON 持久化及与活跃路由表的状态匹配。
/// </summary>
public sealed class PresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string FilePath { get; }

    public PresetService(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(AppContext.BaseDirectory, "presets.json");
    }

    public List<RoutePreset> Load()
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<List<RoutePreset>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<RoutePreset> presets)
    {
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(presets.ToList(), JsonOptions);
        File.WriteAllText(FilePath, json);
    }

    /// <summary>
    /// 将预设列表与系统当前路由表进行比对，更新每个预设的 IsActive 状态，
    /// 同时在匹配的路由条目上标注预设名称。
    /// </summary>
    public static void SyncActiveStates(
        IEnumerable<RoutePreset> presets,
        IEnumerable<RouteEntry> activeRoutes)
    {
        var routeList = activeRoutes.ToList();
        foreach (var route in routeList)
        {
            route.MatchedPresetName = string.Empty;
        }

        foreach (var preset in presets)
        {
            var matched = routeList.FirstOrDefault(r =>
                string.Equals(r.Destination, preset.Destination, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.Netmask, preset.Netmask, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.Gateway, preset.Gateway, StringComparison.OrdinalIgnoreCase) &&
                (!preset.InterfaceIndex.HasValue || preset.InterfaceIndex.Value <= 0 || r.InterfaceIndex == preset.InterfaceIndex.Value));

            if (matched is not null)
            {
                preset.IsActive = true;
                preset.IsActivePersistent = matched.IsPersistent;
                matched.MatchedPresetName = string.IsNullOrWhiteSpace(matched.MatchedPresetName)
                    ? preset.Name
                    : $"{matched.MatchedPresetName}, {preset.Name}";
            }
            else
            {
                preset.IsActive = false;
                preset.IsActivePersistent = false;
            }
        }
    }
}
