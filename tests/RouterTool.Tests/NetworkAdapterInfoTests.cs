using RouterTool.Models;
using Xunit;

namespace RouterTool.Tests;

public class NetworkAdapterInfoTests
{
    [Theory]
    [InlineData(true, "192.168.0.201", true)]
    [InlineData(true, "10.0.0.2", true)]
    [InlineData(false, "192.168.1.251", false)]
    [InlineData(true, "169.254.28.245", false)]
    [InlineData(false, "169.254.33.120", false)]
    [InlineData(true, "", false)]
    public void IsUsableForRouting_FiltersDisconnectedAndApipaAdapters(bool isUp, string ip, bool expected)
    {
        var adapter = new NetworkAdapterInfo
        {
            InterfaceIndex = 10,
            Name = "TestNIC",
            IsUp = isUp,
            IpAddress = ip
        };

        Assert.Equal(expected, adapter.IsUsableForRouting);
    }

    [Fact]
    public void IsUsableForRouting_AlwaysTrueForAutoOption()
    {
        var auto = new NetworkAdapterInfo { IsAutoOption = true };
        Assert.True(auto.IsUsableForRouting);
    }
}
