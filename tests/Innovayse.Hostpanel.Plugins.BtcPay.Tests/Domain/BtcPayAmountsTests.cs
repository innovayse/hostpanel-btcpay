using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The exact conversion between minor units and BTCPay's decimal text: no rounding and no overflow.
/// </summary>
public sealed class BtcPayAmountsTests
{
    /// <summary>
    /// A positive amount is written with exactly the decimals of the currency, with the leading zero kept.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="exponent">The decimals of the minor unit.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData(1050L, 2, "10.50")]
    [InlineData(5L, 2, "0.05")]
    [InlineData(1L, 2, "0.01")]
    [InlineData(100L, 2, "1.00")]
    [InlineData(1500L, 0, "1500")]
    [InlineData(1L, 0, "1")]
    [InlineData(1L, 3, "0.001")]
    [InlineData(12345L, 4, "1.2345")]
    [InlineData(long.MaxValue, 2, "92233720368547758.07")]
    public void ToText_PositiveMinorUnits_WritesExactDecimalText(long minor, int exponent, string expected)
    {
        Assert.Equal(expected, BtcPayAmounts.ToText(minor, exponent));
    }

    /// <summary>
    /// An amount that is zero or negative is refused, because an invoice for nothing is never created.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    public void ToText_NonPositiveAmount_Throws(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BtcPayAmounts.ToText(minor, 2));
    }

    /// <summary>
    /// An exponent no currency has is refused in both directions.
    /// </summary>
    /// <param name="exponent">The decimals of the minor unit.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void ToTextAndToMinor_ExponentOutOfRange_Throw(int exponent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BtcPayAmounts.ToText(100L, exponent));
        Assert.Throws<ArgumentOutOfRangeException>(() => BtcPayAmounts.ToMinor("1.00", exponent));
    }

    /// <summary>
    /// Text that fits the minor unit exactly is read to the unit, whatever zeros it carries after the last decimal.
    /// </summary>
    /// <param name="text">The text BTCPay wrote.</param>
    /// <param name="exponent">The decimals of the minor unit.</param>
    /// <param name="expected">The expected amount in minor units.</param>
    [Theory]
    [InlineData("10.50", 2, 1050L)]
    [InlineData("10.5", 2, 1050L)]
    [InlineData("10.500", 2, 1050L)]
    [InlineData("10.5000000", 2, 1050L)]
    [InlineData("10", 2, 1000L)]
    [InlineData("0.05", 2, 5L)]
    [InlineData("0010.50", 2, 1050L)]
    [InlineData("1500", 0, 1500L)]
    [InlineData("1500.0", 0, 1500L)]
    [InlineData("1500.000", 0, 1500L)]
    [InlineData("0.001", 3, 1L)]
    [InlineData("0", 2, 0L)]
    [InlineData("92233720368547758.07", 2, long.MaxValue)]
    public void ToMinor_ExactText_ReadsTheMinorUnits(string text, int exponent, long expected)
    {
        Assert.Equal((long?)expected, BtcPayAmounts.ToMinor(text, exponent));
    }

    /// <summary>
    /// Text that would need rounding, is not plain digits or does not fit a 64 bit integer is refused, never guessed.
    /// </summary>
    /// <param name="text">The text BTCPay wrote; may be <see langword="null"/>.</param>
    /// <param name="exponent">The decimals of the minor unit.</param>
    [Theory]
    [InlineData(null, 2)]
    [InlineData("", 2)]
    [InlineData(" ", 2)]
    [InlineData("abc", 2)]
    [InlineData("10.505", 2)]
    [InlineData("10.5", 0)]
    [InlineData("10.", 2)]
    [InlineData(".5", 2)]
    [InlineData("-1", 2)]
    [InlineData("+1", 2)]
    [InlineData("1e3", 2)]
    [InlineData("1E+2", 2)]
    [InlineData("0x10", 2)]
    [InlineData("1,000.00", 2)]
    [InlineData("10,50", 2)]
    [InlineData("1.2.3", 2)]
    [InlineData(" 10.50", 2)]
    [InlineData("10.50 ", 2)]
    [InlineData("\uFF11\uFF10", 2)]
    [InlineData("92233720368547758.08", 2)]
    [InlineData("9223372036854775808", 0)]
    [InlineData("99999999999999999999", 0)]
    public void ToMinor_TextThatIsNotExact_ReturnsNull(string? text, int exponent)
    {
        Assert.Null(BtcPayAmounts.ToMinor(text, exponent));
    }

    /// <summary>
    /// Writing an amount and reading it back gives the same amount for every exponent, up to the largest value.
    /// </summary>
    [Fact]
    public void ToMinor_TextFromToText_RoundTrips()
    {
        long[] amounts = [1L, 5L, 99L, 100L, 1050L, 123456789L, long.MaxValue];
        foreach (var amount in amounts)
        {
            for (var exponent = 0; exponent <= BtcPayAmounts.MaxExponent; exponent++)
            {
                var text = BtcPayAmounts.ToText(amount, exponent);

                Assert.Equal((long?)amount, BtcPayAmounts.ToMinor(text, exponent));
            }
        }
    }
}
