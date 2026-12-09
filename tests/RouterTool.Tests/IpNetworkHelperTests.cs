using RouterTool.Helpers;
using Xunit;

namespace RouterTool.Tests;

public class IpNetworkHelperTests
{
    [Theory]
    [InlineData("192.168.10.0", true)]
    [InlineData("10.0.0.1", true)]
    [InlineData("255.255.255.255", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("192.168.1", false)]
    [InlineData("999.168.1.1", false)]
    [InlineData("", false)]
    [InlineData("abc", false)]
    public void TryParseIPv4_ValidatesStrictFourOctets(string input, bool expected)
    {
        var result = IpNetworkHelper.TryParseIPv4(input, out _);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("255.255.255.0", true)]
    [InlineData("255.255.255.255", true)]
    [InlineData("255.255.0.0", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("255.255.255.128", true)]
    [InlineData("255.0.255.0", false)]
    [InlineData("192.168.1.1", false)]
    public void IsValidSubnetMask_ValidatesContiguousLeadingOnes(string mask, bool expected)
    {
        Assert.Equal(expected, IpNetworkHelper.IsValidSubnetMask(mask));
    }

    [Theory]
    [InlineData("192.168.10.50/24", "192.168.10.0", "255.255.255.0")]
    [InlineData("192.168.10.50/32", "192.168.10.50", "255.255.255.255")]
    [InlineData("10.20.30.40/16", "10.20.0.0", "255.255.0.0")]
    [InlineData("0.0.0.0/0", "0.0.0.0", "0.0.0.0")]
    public void TryParseCidr_ExtractsNormalizedNetworkAndMask(string cidr, string expectedNetwork, string expectedMask)
    {
        var ok = IpNetworkHelper.TryParseCidr(cidr, out var network, out var mask);
        Assert.True(ok);
        Assert.Equal(expectedNetwork, network);
        Assert.Equal(expectedMask, mask);
    }

    [Fact]
    public void GetNetworkAddress_ZeroesHostBits()
    {
        var network = IpNetworkHelper.GetNetworkAddress("192.168.25.137", "255.255.255.0");
        Assert.Equal("192.168.25.0", network);
    }
}
