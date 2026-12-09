using System.IO;
using RouterTool.Models;
using RouterTool.Services;
using Xunit;

namespace RouterTool.Tests;

public class PresetServiceTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsPresetsCorrectly()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"routertool-test-{Guid.NewGuid():N}.json");
        try
        {
            var service = new PresetService(tempFile);
            var presets = new List<RoutePreset>
            {
                new()
                {
                    Name = "A厂区 S7-1500",
                    Group = "A厂区",
                    Destination = "192.168.10.0",
                    Netmask = "255.255.255.0",
                    Gateway = "10.8.0.1",
                    IsPersistent = false,
                    PingTarget = "192.168.10.10"
                }
            };

            service.Save(presets);
            var loaded = service.Load();

            Assert.Single(loaded);
            Assert.Equal("A厂区 S7-1500", loaded[0].Name);
            Assert.Equal("192.168.10.0", loaded[0].Destination);
            Assert.Equal("10.8.0.1", loaded[0].Gateway);
            Assert.False(loaded[0].IsPersistent);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void SyncActiveStates_MatchesPresetsAndAnnotatesRoutes()
    {
        var presets = new List<RoutePreset>
        {
            new()
            {
                Name = "一号线 PLC",
                Destination = "192.168.10.0",
                Netmask = "255.255.255.0",
                Gateway = "10.8.0.1"
            },
            new()
            {
                Name = "二号线 PLC",
                Destination = "192.168.20.0",
                Netmask = "255.255.255.0",
                Gateway = "10.8.0.1"
            }
        };

        var activeRoutes = new List<RouteEntry>
        {
            new()
            {
                Destination = "192.168.10.0",
                Netmask = "255.255.255.0",
                Gateway = "10.8.0.1",
                InterfaceIndex = 5,
                IsPersistent = true
            }
        };

        PresetService.SyncActiveStates(presets, activeRoutes);

        Assert.True(presets[0].IsActive);
        Assert.True(presets[0].IsActivePersistent);
        Assert.False(presets[1].IsActive);
        Assert.Equal("一号线 PLC", activeRoutes[0].MatchedPresetName);
    }
}
