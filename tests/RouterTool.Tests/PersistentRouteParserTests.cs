using RouterTool.Helpers;
using Xunit;

namespace RouterTool.Tests;

public class PersistentRouteParserTests
{
    [Fact]
    public void TryParsePersistentRouteKey_ParsesStandardRegistryFormat()
    {
        var ok = IpNetworkHelper.TryParsePersistentRouteKey(
            "192.168.10.0,255.255.255.0,10.8.0.1,1",
            out var dest,
            out var mask,
            out var gw,
            out var metric);

        Assert.True(ok);
        Assert.Equal("192.168.10.0", dest);
        Assert.Equal("255.255.255.0", mask);
        Assert.Equal("10.8.0.1", gw);
        Assert.Equal(1, metric);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("192.168.10.0,255.255.255.0")]
    [InlineData("bad.ip,255.255.255.0,10.8.0.1,1")]
    public void TryParsePersistentRouteKey_RejectsMalformedEntries(string valueName)
    {
        var ok = IpNetworkHelper.TryParsePersistentRouteKey(valueName, out _, out _, out _, out _);
        Assert.False(ok);
    }
}
