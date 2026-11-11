using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The checkout link is trusted only when it opens the new invoice on the merchant's own server.
/// </summary>
public sealed class BtcPayCheckoutLinksTests
{
    /// <summary>
    /// The server the links are checked against.
    /// </summary>
    private const string Server = "https://pay.example.com";

    /// <summary>
    /// The invoice the links are checked against.
    /// </summary>
    private const string InvoiceId = "InvoiceAbc123";

    /// <summary>
    /// A link on the same host, port and scheme whose path holds the invoice id is accepted.
    /// </summary>
    /// <param name="link">The link.</param>
    [Theory]
    [InlineData("https://pay.example.com/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com/i/InvoiceAbc123/")]
    [InlineData("https://pay.example.com/i/InvoiceAbc123?lang=en")]
    [InlineData("https://PAY.example.com/i/InvoiceAbc123")]
    public void Opens_LinkOnTheServerNamingTheInvoice_IsTrue(string link)
    {
        Assert.True(BtcPayCheckoutLinks.Opens(link, Server, InvoiceId));
    }

    /// <summary>
    /// A link that is missing, relative, not https, carries user info, leads to another host or port, or does not name
    /// the invoice as a whole path segment is refused.
    /// </summary>
    /// <param name="link">The link; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/i/InvoiceAbc123")]
    [InlineData("http://pay.example.com/i/InvoiceAbc123")]
    [InlineData("https://user@pay.example.com/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com:8443/i/InvoiceAbc123")]
    [InlineData("https://other.example.com/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com.evil.net/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com/i/InvoiceAbc1234")]
    [InlineData("https://pay.example.com/i/Invoice")]
    [InlineData("https://pay.example.com/?id=InvoiceAbc123")]
    public void Opens_LinkThatIsNotTheInvoiceOnTheServer_IsFalse(string? link)
    {
        Assert.False(BtcPayCheckoutLinks.Opens(link, Server, InvoiceId));
    }

    /// <summary>
    /// A server below a path prefix puts its links below that prefix, and a link outside it is refused.
    /// </summary>
    [Fact]
    public void Opens_ServerWithPathPrefix_RequiresThePrefix()
    {
        const string prefixed = "https://example.com/btcpay";

        Assert.True(BtcPayCheckoutLinks.Opens("https://example.com/btcpay/i/InvoiceAbc123", prefixed, InvoiceId));
        Assert.False(BtcPayCheckoutLinks.Opens("https://example.com/i/InvoiceAbc123", prefixed, InvoiceId));
        Assert.False(BtcPayCheckoutLinks.Opens("https://example.com/btcpayx/i/InvoiceAbc123", prefixed, InvoiceId));
    }
}
