using RouterTool.Helpers;
using Xunit;

namespace RouterTool.Tests;

public class RouteCommandBuilderTests
{
    [Fact]
    public void BuildAddArguments_TemporaryRouteBasic()
    {
        var args = RouteCommandBuilder.BuildAddArguments("192.168.10.0", "255.255.255.0", "10.8.0.1");
        Assert.Equal("add 192.168.10.0 mask 255.255.255.0 10.8.0.1", args);
    }

    [Fact]
    public void BuildAddArguments_PersistentWithMetricAndInterface()
    {
        var args = RouteCommandBuilder.BuildAddArguments(
            "192.168.20.10",
            "255.255.255.255",
            "172.16.1.1",
            metric: 20,
            interfaceIndex: 12,
            persistent: true);

        Assert.Equal("-p add 192.168.20.10 mask 255.255.255.255 172.16.1.1 metric 20 if 12", args);
    }

    [Fact]
    public void BuildDeleteArguments_WithMaskGatewayAndInterface()
    {
        var args = RouteCommandBuilder.BuildDeleteArguments(
            "192.168.10.0",
            "255.255.255.0",
            "10.8.0.1",
            interfaceIndex: 8);

        Assert.Equal("delete 192.168.10.0 mask 255.255.255.0 10.8.0.1 if 8", args);
    }

    [Fact]
    public void BuildDeleteArguments_OmitsOnLinkZeroGateway()
    {
        var args = RouteCommandBuilder.BuildDeleteArguments("192.168.10.0", "255.255.255.0", "0.0.0.0");
        Assert.Equal("delete 192.168.10.0 mask 255.255.255.0", args);
    }
}
