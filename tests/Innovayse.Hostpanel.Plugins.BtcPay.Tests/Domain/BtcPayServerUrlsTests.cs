using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The address of the merchant's server: https only, a public host only, and one normalized form.
/// </summary>
public sealed class BtcPayServerUrlsTests
{
    /// <summary>
    /// A public https address is accepted and written without a trailing slash, with the scheme and host in lower case.
    /// </summary>
    /// <param name="text">The address as typed.</param>
    /// <param name="expected">The normalized address.</param>
    [Theory]
    [InlineData("https://pay.example.com", "https://pay.example.com")]
    [InlineData("https://pay.example.com/", "https://pay.example.com")]
    [InlineData("  https://pay.example.com/btcpay/  ", "https://pay.example.com/btcpay")]
    [InlineData("https://pay.example.com:8443", "https://pay.example.com:8443")]
    [InlineData("https://pay.example.com:443", "https://pay.example.com")]
    [InlineData("HTTPS://PAY.EXAMPLE.COM", "https://pay.example.com")]
    [InlineData("https://93.184.216.34", "https://93.184.216.34")]
    [InlineData("https://172.15.255.255", "https://172.15.255.255")]
    [InlineData("https://172.32.0.1", "https://172.32.0.1")]
    [InlineData("https://100.63.255.255", "https://100.63.255.255")]
    [InlineData("https://100.128.0.1", "https://100.128.0.1")]
    [InlineData("https://192.0.1.1", "https://192.0.1.1")]
    [InlineData("https://192.0.3.1", "https://192.0.3.1")]
    [InlineData("https://192.88.98.255", "https://192.88.98.255")]
    [InlineData("https://192.88.100.1", "https://192.88.100.1")]
    [InlineData("https://198.17.255.255", "https://198.17.255.255")]
    [InlineData("https://198.20.0.1", "https://198.20.0.1")]
    [InlineData("https://198.51.99.1", "https://198.51.99.1")]
    [InlineData("https://198.51.101.1", "https://198.51.101.1")]
    [InlineData("https://203.0.112.1", "https://203.0.112.1")]
    [InlineData("https://203.0.114.1", "https://203.0.114.1")]
    [InlineData("https://pay.examples.com", "https://pay.examples.com")]
    [InlineData("https://pay.test.com", "https://pay.test.com")]
    [InlineData("https://[2001:db9::1]", "https://[2001:db9::1]")]
    [InlineData("https://[2003::1]", "https://[2003::1]")]
    [InlineData("https://[64:ff9a::1]", "https://[64:ff9a::1]")]
    [InlineData("https://[64:ff9b:2::1]", "https://[64:ff9b:2::1]")]
    [InlineData("https://[2001:1::1]", "https://[2001:1::1]")]
    [InlineData("https://[2606:2800:220:1:248:1893:25c8:1946]", "https://[2606:2800:220:1:248:1893:25c8:1946]")]
    public void TryNormalize_PublicHttpsAddress_ReturnsTheNormalizedAddress(string text, string expected)
    {
        var accepted = BtcPayServerUrls.TryNormalize(text, out var address);

        Assert.True(accepted);
        Assert.Equal(expected, address);
    }

    /// <summary>
    /// An address that is missing, relative, not https, carries user info, a query or a fragment, or names a loopback,
    /// private, link-local or reserved host is refused, and no address is handed out.
    /// </summary>
    /// <param name="text">The address as typed; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("pay.example.com")]
    [InlineData("/btcpay")]
    [InlineData("http://pay.example.com")]
    [InlineData("ftp://pay.example.com")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://user:hunter2@pay.example.com")]
    [InlineData("https://user@pay.example.com")]
    [InlineData("https://pay.example.com/?a=1")]
    [InlineData("https://pay.example.com/#section")]
    [InlineData("https://localhost")]
    [InlineData("https://localhost:8443")]
    [InlineData("https://localhost./")]
    [InlineData("https://shop.localhost")]
    [InlineData("https://btcpay.local")]
    [InlineData("https://btcpay.internal")]
    [InlineData("https://btcpay.lan")]
    [InlineData("https://btcpay.home.arpa")]
    [InlineData("https://printer.home")]
    [InlineData("https://btcpay.localdomain")]
    [InlineData("https://btcpay.test")]
    [InlineData("https://btcpay.example")]
    [InlineData("https://btcpay.invalid")]
    [InlineData("https://btcpay")]
    [InlineData("https://127.0.0.1")]
    [InlineData("https://127.255.255.254")]
    [InlineData("https://0.0.0.0")]
    [InlineData("https://10.0.0.5")]
    [InlineData("https://172.16.0.1")]
    [InlineData("https://172.31.255.255")]
    [InlineData("https://192.0.0.1")]
    [InlineData("https://192.0.0.255")]
    [InlineData("https://192.0.2.10")]
    [InlineData("https://192.88.99.1")]
    [InlineData("https://192.88.99.255")]
    [InlineData("https://192.168.1.10")]
    [InlineData("https://198.18.0.1")]
    [InlineData("https://198.19.255.255")]
    [InlineData("https://198.51.100.7")]
    [InlineData("https://203.0.113.9")]
    [InlineData("https://169.254.169.254")]
    [InlineData("https://100.64.0.1")]
    [InlineData("https://100.127.255.255")]
    [InlineData("https://224.0.0.1")]
    [InlineData("https://255.255.255.255")]
    [InlineData("https://2130706433")]
    [InlineData("https://[::1]")]
    [InlineData("https://[::]")]
    [InlineData("https://[::2]")]
    [InlineData("https://[::7f00:1]")]
    [InlineData("https://[64:ff9b::7f00:1]")]
    [InlineData("https://[64:ff9b::a00:5]")]
    [InlineData("https://[64:ff9b:1::1]")]
    [InlineData("https://[64:ff9b:1:ffff::1]")]
    [InlineData("https://[2001::1]")]
    [InlineData("https://[2001:0:4136:e378:8000:63bf:3fff:fdd2]")]
    [InlineData("https://[2001:db8::1]")]
    [InlineData("https://[2001:db8:ffff::1]")]
    [InlineData("https://[2002:c000:204::1]")]
    [InlineData("https://[2002:7f00:1::1]")]
    [InlineData("https://[fe80::1]")]
    [InlineData("https://[fc00::1]")]
    [InlineData("https://[fd12:3456::1]")]
    [InlineData("https://[fec0::1]")]
    [InlineData("https://[ff02::1]")]
    [InlineData("https://[::ffff:10.0.0.1]")]
    [InlineData("https://[::ffff:127.0.0.1]")]
    public void TryNormalize_UnsafeAddress_IsRefused(string? text)
    {
        var accepted = BtcPayServerUrls.TryNormalize(text, out var address);

        Assert.False(accepted);
        Assert.Null(address);
    }
}
