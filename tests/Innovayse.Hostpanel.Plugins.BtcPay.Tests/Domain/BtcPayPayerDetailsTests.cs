using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The cleaning of the optional payer details: the checkout language and the e-mail address.
/// </summary>
public sealed class BtcPayPayerDetailsTests
{
    /// <summary>
    /// A two letter language code is lower cased; anything else is not sent.
    /// </summary>
    /// <param name="language">The language the host passes.</param>
    /// <param name="expected">What is sent, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("en", "en")]
    [InlineData("RU", "ru")]
    [InlineData("hy", "hy")]
    [InlineData("english", null)]
    [InlineData("e", null)]
    [InlineData("e1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Language_Code_IsLowerCasedOrDropped(string? language, string? expected)
    {
        Assert.Equal(expected, BtcPayPayerDetails.Language(language));
    }

    /// <summary>
    /// A plausible address is trimmed and kept; one that cannot be an address is dropped.
    /// </summary>
    /// <param name="email">The address the host passes.</param>
    /// <param name="expected">What is sent, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("payer@example.com", "payer@example.com")]
    [InlineData("  payer@example.com ", "payer@example.com")]
    [InlineData("a@b", "a@b")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    [InlineData("no-at-sign", null)]
    [InlineData("@example.com", null)]
    [InlineData("payer@", null)]
    [InlineData("a@b@c", null)]
    [InlineData("pa yer@example.com", null)]
    [InlineData("payer@example.com\r\nBcc: x@y", null)]
    public void Email_Address_IsTrimmedOrDropped(string? email, string? expected)
    {
        Assert.Equal(expected, BtcPayPayerDetails.Email(email));
    }

    /// <summary>
    /// An address exactly as long as the limit of 254 characters is kept.
    /// </summary>
    [Fact]
    public void Email_AtTheLimit_IsKept()
    {
        var email = new string('a', 250) + "@b.c";

        Assert.Equal(email, BtcPayPayerDetails.Email(email));
    }

    /// <summary>
    /// An address longer than the limit is dropped.
    /// </summary>
    [Fact]
    public void Email_TooLong_IsDropped()
    {
        var email = new string('a', 251) + "@b.c";

        Assert.Null(BtcPayPayerDetails.Email(email));
    }
}
