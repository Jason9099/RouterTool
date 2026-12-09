using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using RouterTool.Helpers;
using RouterTool.Models;

namespace RouterTool.Services;

/// <summary>
/// Windows 底层路由服务：通过 iphlpapi.dll 读取活跃 IPv4 路由表，
/// 结合注册表识别永久路由，并通过 route.exe 执行增删操作。
/// </summary>
public sealed class WindowsRouteService : IRouteService
{
    private const string PersistentRoutesSubKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\PersistentRoutes";
    private const int ErrorInsufficientBuffer = 122;
    private const uint CpOemCp = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct MibIpForwardRow
    {
        public uint dwForwardDest;
        public uint dwForwardMask;
        public uint dwForwardPolicy;
        public uint dwForwardNextHop;
        public uint dwForwardIfIndex;
        public uint dwForwardType;
        public uint dwForwardProto;
        public uint dwForwardAge;
        public uint dwForwardNextHopAS;
        public uint dwForwardMetric1;
        public uint dwForwardMetric2;
        public uint dwForwardMetric3;
        public uint dwForwardMetric4;
        public uint dwForwardMetric5;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int GetIpForwardTable(IntPtr pIpForwardTable, ref int pdwSize, bool bOrder);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern int MultiByteToWideChar(
        uint codePage,
        uint dwFlags,
        byte[] lpMultiByteStr,
        int cbMultiByte,
        [Out] char[]? lpWideCharStr,
        int cchWideChar);

    public IReadOnlyList<RouteEntry> GetRoutes(IReadOnlyDictionary<int, NetworkAdapterInfo>? adapterMap = null)
    {
        var persistentSet = ReadPersistentRouteKeys();
        var routes = new List<RouteEntry>();

        int size = 0;
        int result = GetIpForwardTable(IntPtr.Zero, ref size, true);
        if (result != ErrorInsufficientBuffer && result != 0)
        {
            return routes;
        }

        if (size <= 0)
        {
            return routes;
        }

        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            result = GetIpForwardTable(buffer, ref size, true);
            if (result != 0)
            {
                return routes;
            }

            int count = Marshal.ReadInt32(buffer);
            int rowSize = Marshal.SizeOf<MibIpForwardRow>();
            IntPtr rowPtr = IntPtr.Add(buffer, sizeof(int));

            for (int i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<MibIpForwardRow>(rowPtr);
                rowPtr = IntPtr.Add(rowPtr, rowSize);

                string dest = IpNetworkHelper.FromNativeUInt32(row.dwForwardDest);
                string mask = IpNetworkHelper.FromNativeUInt32(row.dwForwardMask);
                string gateway = IpNetworkHelper.FromNativeUInt32(row.dwForwardNextHop);
                int ifIndex = unchecked((int)row.dwForwardIfIndex);

                string ifName = string.Empty;
                string ifIp = string.Empty;
                if (adapterMap is not null && adapterMap.TryGetValue(ifIndex, out var adapter))
                {
                    ifName = adapter.Name;
                    ifIp = adapter.IpAddress;
                }

                bool isPersistent = persistentSet.Contains((dest, mask, gateway));

                routes.Add(new RouteEntry
                {
                    Destination = dest,
                    Netmask = mask,
                    Gateway = gateway,
                    InterfaceIndex = ifIndex,
                    InterfaceName = ifName,
                    InterfaceIp = ifIp,
                    Metric = unchecked((int)row.dwForwardMetric1),
                    IsPersistent = isPersistent,
                    Protocol = row.dwForwardProto,
                    RouteType = row.dwForwardType
                });
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return routes;
    }

    public Task<RouteOperationResult> AddRouteAsync(
        string destination,
        string netmask,
        string gateway,
        int? metric = null,
        int? interfaceIndex = null,
        bool persistent = false)
    {
        var args = RouteCommandBuilder.BuildAddArguments(
            destination, netmask, gateway, metric, interfaceIndex, persistent);
        return ExecuteRouteCommandAsync(args);
    }

    public Task<RouteOperationResult> DeleteRouteAsync(
        string destination,
        string? netmask = null,
        string? gateway = null,
        int? interfaceIndex = null)
    {
        var args = RouteCommandBuilder.BuildDeleteArguments(
            destination, netmask, gateway, interfaceIndex);
        return ExecuteRouteCommandAsync(args);
    }

    private static HashSet<(string Dest, string Mask, string Gateway)> ReadPersistentRouteKeys()
    {
        var set = new HashSet<(string, string, string)>();
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PersistentRoutesSubKey, writable: false);
            if (key is null)
            {
                return set;
            }

            foreach (var valueName in key.GetValueNames())
            {
                if (IpNetworkHelper.TryParsePersistentRouteKey(valueName, out var dest, out var mask, out var gw, out _))
                {
                    set.Add((dest, mask, gw));
                }
            }
        }
        catch
        {
            // 忽略注册表读取异常，不影响活跃路由表展示
        }

        return set;
    }

    private static async Task<RouteOperationResult> ExecuteRouteCommandAsync(string arguments)
    {
        string fullCommand = RouteCommandBuilder.BuildFullCommandPreview(arguments);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "route.exe",
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process is null)
            {
                return new RouteOperationResult
                {
                    Success = false,
                    Command = fullCommand,
                    ErrorMessage = "无法启动 route.exe 进程。",
                    ExitCode = -1
                };
            }

            var stdoutTask = ReadStreamBytesAsync(process.StandardOutput.BaseStream);
            var stderrTask = ReadStreamBytesAsync(process.StandardError.BaseStream);

            await process.WaitForExitAsync();
            var stdout = DecodeOemBytes(await stdoutTask).Trim();
            var stderr = DecodeOemBytes(await stderrTask).Trim();

            bool success = process.ExitCode == 0;
            return new RouteOperationResult
            {
                Success = success,
                Command = fullCommand,
                Output = stdout,
                ErrorMessage = success ? string.Empty : (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr),
                ExitCode = process.ExitCode
            };
        }
        catch (Exception ex)
        {
            return new RouteOperationResult
            {
                Success = false,
                Command = fullCommand,
                ErrorMessage = ex.Message,
                ExitCode = -1
            };
        }
    }

    private static async Task<byte[]> ReadStreamBytesAsync(Stream stream)
    {
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return ms.ToArray();
    }

    private static string DecodeOemBytes(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return string.Empty;
        }

        int charCount = MultiByteToWideChar(CpOemCp, 0, bytes, bytes.Length, null, 0);
        if (charCount <= 0)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        var chars = new char[charCount];
        MultiByteToWideChar(CpOemCp, 0, bytes, bytes.Length, chars, charCount);
        return new string(chars);
    }
}
