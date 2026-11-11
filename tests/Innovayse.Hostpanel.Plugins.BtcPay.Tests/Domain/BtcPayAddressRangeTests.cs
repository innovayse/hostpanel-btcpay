using System.Net;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// Membership in a block of IP addresses, including a block that ends in the middle of a byte.
/// </summary>
public sealed class BtcPayAddressRangeTests
{
    /// <summary>
    /// An address belongs to the block when its leading bits match, and not otherwise, also at the edges of a block
    /// whose prefix ends inside a byte.
    /// </summary>
    /// <param name="network">The network address of the block.</param>
    /// <param name="prefixBits">The number of shared leading bits.</param>
    /// <param name="address">The address to test.</param>
    /// <param name="expected">Whether the address is expected in the block.</param>
    [Theory]
    [InlineData("10.0.0.0", 8, "10.255.255.255", true)]
    [InlineData("10.0.0.0", 8, "11.0.0.0", false)]
    [InlineData("172.16.0.0", 12, "172.16.0.0", true)]
    [InlineData("172.16.0.0", 12, "172.31.255.255", true)]
    [InlineData("172.16.0.0", 12, "172.15.255.255", false)]
    [InlineData("172.16.0.0", 12, "172.32.0.0", false)]
    [InlineData("224.0.0.0", 3, "224.0.0.0", true)]
    [InlineData("224.0.0.0", 3, "255.255.255.255", true)]
    [InlineData("224.0.0.0", 3, "223.255.255.255", false)]
    [InlineData("::1", 128, "::1", true)]
    [InlineData("::1", 128, "::2", false)]
    [InlineData("fc00::", 7, "fdff::1", true)]
    [InlineData("fc00::", 7, "fe00::1", false)]
    [InlineData("0.0.0.0", 0, "203.0.113.9", true)]
    [InlineData("198.18.0.0", 15, "198.18.0.0", true)]
    [InlineData("198.18.0.0", 15, "198.19.255.255", true)]
    [InlineData("198.18.0.0", 15, "198.17.255.255", false)]
    [InlineData("198.18.0.0", 15, "198.20.0.0", false)]
    [InlineData("192.0.2.0", 24, "192.0.2.255", true)]
    [InlineData("192.0.2.0", 24, "192.0.3.0", false)]
    [InlineData("::", 96, "::2", true)]
    [InlineData("::", 96, "::ffff:ffff", true)]
    [InlineData("::", 96, "::1:0:0", false)]
    [InlineData("::", 96, "::ffff:1.2.3.4", false)]
    [InlineData("64:ff9b::", 96, "64:ff9b::7f00:1", true)]
    [InlineData("64:ff9b::", 96, "64:ff9b:1::1", false)]
    [InlineData("2002::", 16, "2002:ffff::1", true)]
    [InlineData("2002::", 16, "2003::1", false)]
    [InlineData("2001:db8::", 32, "2001:db8:ffff::1", true)]
    [InlineData("2001:db8::", 32, "2001:db9::1", false)]
    public void Contains_Address_FollowsTheLeadingBits(string network, int prefixBits, string address, bool expected)
    {
        var range = new BtcPayAddressRange(IPAddress.Parse(network), prefixBits);

        Assert.Equal(expected, range.Contains(IPAddress.Parse(address)));
    }

    /// <summary>
    /// An IPv4 address is never in an IPv6 block, and the other way round.
    /// </summary>
    [Fact]
    public void Contains_AddressOfTheOtherFamily_IsFalse()
    {
        var v4 = new BtcPayAddressRange(IPAddress.Parse("0.0.0.0"), 0);
        var v6 = new BtcPayAddressRange(IPAddress.Parse("::"), 0);

        Assert.False(v4.Contains(IPAddress.Parse("::1")));
        Assert.False(v6.Contains(IPAddress.Parse("127.0.0.1")));
    }
}
