using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The cleaning of the optional payer details: the checkout language and the e-mail address, name, phone number and
/// country.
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

    /// <summary>
    /// A name is trimmed and stripped of control characters; one with nothing left is dropped.
    /// </summary>
    /// <param name="name">The name the host passes.</param>
    /// <param name="expected">What is sent, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("Anna Hakobyan", "Anna Hakobyan")]
    [InlineData("  Anna Hakobyan  ", "Anna Hakobyan")]
    [InlineData("Anna\r\nHakobyan", "AnnaHakobyan")]
    [InlineData("Anna\tHakobyan", "AnnaHakobyan")]
    [InlineData("Example Company LLC", "Example Company LLC")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("\r\n\t", null)]
    [InlineData(null, null)]
    public void Name_Text_IsCleanedOrDropped(string? name, string? expected)
    {
        Assert.Equal(expected, BtcPayPayerDetails.Name(name));
    }

    /// <summary>
    /// A name longer than 100 characters is cut to 100, and a surrogate pair is never split.
    /// </summary>
    [Fact]
    public void Name_TooLong_IsCutWithoutSplittingAPair()
    {
        var plain = new string('a', 150);
        var paired = new string('a', 99) + "😀" + "tail";

        Assert.Equal(new string('a', 100), BtcPayPayerDetails.Name(plain));
        Assert.Equal(new string('a', 99), BtcPayPayerDetails.Name(paired));
    }

    /// <summary>
    /// A plain phone number is trimmed and kept; text that is not a plain number is dropped.
    /// </summary>
    /// <param name="phone">The number the client entered.</param>
    /// <param name="expected">What is sent, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("+374 77 123456", "+374 77 123456")]
    [InlineData("  +1-202-555-0100 ", "+1-202-555-0100")]
    [InlineData("077123456", "077123456")]
    [InlineData("+", null)]
    [InlineData("+ -", null)]
    [InlineData("12+34", null)]
    [InlineData("++374", null)]
    [InlineData("(077) 123456", null)]
    [InlineData("077 123 456 ext 5", null)]
    [InlineData("077\r\n123456", null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Phone_Number_IsTrimmedOrDropped(string? phone, string? expected)
    {
        Assert.Equal(expected, BtcPayPayerDetails.Phone(phone));
    }

    /// <summary>
    /// A number of exactly 32 characters is kept and a longer one is dropped.
    /// </summary>
    [Fact]
    public void Phone_AtAndOverTheLimit_IsKeptThenDropped()
    {
        var atLimit = "+" + new string('1', 31);
        var over = "+" + new string('1', 32);

        Assert.Equal(atLimit, BtcPayPayerDetails.Phone(atLimit));
        Assert.Null(BtcPayPayerDetails.Phone(over));
    }

    /// <summary>
    /// A two letter country code is upper cased; anything else is not sent.
    /// </summary>
    /// <param name="country">The country the host passes.</param>
    /// <param name="expected">What is sent, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("AM", "AM")]
    [InlineData("am", "AM")]
    [InlineData("De", "DE")]
    [InlineData("ARM", null)]
    [InlineData("A", null)]
    [InlineData("A1", null)]
    [InlineData("1A", null)]
    [InlineData("ÄM", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Country_Code_IsUpperCasedOrDropped(string? country, string? expected)
    {
        Assert.Equal(expected, BtcPayPayerDetails.Country(country));
    }
}
