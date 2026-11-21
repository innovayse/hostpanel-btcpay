using System.Text;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Webhooks;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure.Webhooks;

/// <summary>
/// The signature check of a webhook: <c>sha256=</c> and the hex HMAC SHA-256 of the raw body.
/// </summary>
public sealed class BtcPayWebhookVerifierTests
{
    /// <summary>
    /// The secret the sample signatures are made with.
    /// </summary>
    private const string Secret = "verifier-secret-TEST-VALUE";

    /// <summary>
    /// A body the tests sign.
    /// </summary>
    private const string Body = "{\"type\":\"InvoiceSettled\",\"invoiceId\":\"InvoiceAbc123\"}";

    /// <summary>
    /// The verifier under test.
    /// </summary>
    private readonly BtcPayWebhookVerifier _verifier = new();

    /// <summary>
    /// Checks a body against a signature with the sample secret.
    /// </summary>
    /// <param name="signature">The header value, or <see langword="null"/>.</param>
    /// <param name="body">The body as received.</param>
    /// <returns>The verdict of the verifier.</returns>
    private bool Check(string? signature, string body = Body)
    {
        return _verifier.IsAuthentic(Secret, signature, Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// A signature made with the secret over the exact body is genuine.
    /// </summary>
    [Fact]
    public void IsAuthentic_ValidSignature_IsTrue()
    {
        Assert.True(Check(BtcPayWebhookSamples.Sign(Body, Secret)));
    }

    /// <summary>
    /// The hex and the prefix are compared without regard to case, and white space around the header is ignored.
    /// </summary>
    [Fact]
    public void IsAuthentic_UpperCaseHexAndPaddedHeader_IsTrue()
    {
        var signature = BtcPayWebhookSamples.Sign(Body, Secret);
        var shouted = "SHA256=" + signature["sha256=".Length..].ToUpperInvariant();

        Assert.True(Check(shouted));
        Assert.True(Check("  " + signature + " "));
    }

    /// <summary>
    /// A signature made with another secret is not genuine.
    /// </summary>
    [Fact]
    public void IsAuthentic_WrongSecret_IsFalse()
    {
        Assert.False(Check(BtcPayWebhookSamples.Sign(Body, "another-secret")));
    }

    /// <summary>
    /// A body changed after signing is not genuine.
    /// </summary>
    [Fact]
    public void IsAuthentic_TamperedBody_IsFalse()
    {
        var signature = BtcPayWebhookSamples.Sign(Body, Secret);

        Assert.False(Check(signature, Body.Replace("Settled", "Expired", StringComparison.Ordinal)));
    }

    /// <summary>
    /// A missing header, an empty one, one without the prefix and one with a digest of the wrong length are not
    /// genuine, and none of them throws.
    /// </summary>
    /// <param name="signature">The header value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sha256=")]
    [InlineData("sha256=abc")]
    [InlineData("sha1=0123456789abcdef")]
    [InlineData("not a signature")]
    public void IsAuthentic_MissingOrMalformedHeader_IsFalse(string? signature)
    {
        Assert.False(Check(signature));
    }

    /// <summary>
    /// The digest alone, without the prefix, is not accepted.
    /// </summary>
    [Fact]
    public void IsAuthentic_DigestWithoutThePrefix_IsFalse()
    {
        var digest = BtcPayWebhookSamples.Sign(Body, Secret)["sha256=".Length..];

        Assert.False(Check(digest));
    }

    /// <summary>
    /// An empty or blank secret is a programming error, not a verdict.
    /// </summary>
    /// <param name="secret">The secret.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void IsAuthentic_BlankSecret_Throws(string secret)
    {
        Assert.Throws<ArgumentException>(
            () => _verifier.IsAuthentic(secret, BtcPayWebhookSamples.Sign(Body, Secret), Encoding.UTF8.GetBytes(Body)));
    }
}
