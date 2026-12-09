using RouterTool.Models;

namespace RouterTool.Services;

public interface IRouteService
{
    IReadOnlyList<RouteEntry> GetRoutes(IReadOnlyDictionary<int, NetworkAdapterInfo>? adapterMap = null);
    Task<RouteOperationResult> AddRouteAsync(
        string destination,
        string netmask,
        string gateway,
        int? metric = null,
        int? interfaceIndex = null,
        bool persistent = false);
    Task<RouteOperationResult> DeleteRouteAsync(
        string destination,
        string? netmask = null,
        string? gateway = null,
        int? interfaceIndex = null);
}
