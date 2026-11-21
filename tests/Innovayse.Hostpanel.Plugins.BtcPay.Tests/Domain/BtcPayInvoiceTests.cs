using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The exact reading of an invoice price into minor units: no rounding and no overflow.
/// </summary>
public sealed class BtcPayInvoiceTests
{
    /// <summary>
    /// Builds an invoice that carries only a price.
    /// </summary>
    /// <param name="amount">The price text BTCPay wrote; may be <see langword="null"/>.</param>
    /// <returns>The invoice.</returns>
    private static BtcPayInvoice Priced(string? amount)
    {
        return new BtcPayInvoice("Inv1", "Settled", null, "USD", amount, null);
    }

    /// <summary>
    /// Text that fits the minor unit exactly is read to the unit, whatever zeros it carries after the last decimal.
    /// </summary>
    /// <param name="alpha">The currency code.</param>
    /// <param name="text">The text BTCPay wrote.</param>
    /// <param name="expected">The expected amount in minor units.</param>
    [Theory]
    [InlineData("USD", "10.50", 1050L)]
    [InlineData("USD", "10.5", 1050L)]
    [InlineData("USD", "10.500", 1050L)]
    [InlineData("USD", "10", 1000L)]
    [InlineData("USD", "0.05", 5L)]
    [InlineData("USD", "0010.50", 1050L)]
    [InlineData("JPY", "1500", 1500L)]
    [InlineData("JPY", "1500.000", 1500L)]
    [InlineData("USD", "92233720368547758.07", long.MaxValue)]
    public void AmountMinor_ExactText_ReadsTheMinorUnits(string alpha, string text, long expected)
    {
        var currency = BtcPayCurrencies.FromAlpha(alpha)!;

        Assert.Equal((long?)expected, Priced(text).AmountMinor(currency));
    }

    /// <summary>
    /// Text that would need rounding, is not plain digits or does not fit a 64 bit integer is refused, never guessed.
    /// </summary>
    /// <param name="alpha">The currency code.</param>
    /// <param name="text">The text BTCPay wrote; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData("USD", null)]
    [InlineData("USD", "")]
    [InlineData("USD", " ")]
    [InlineData("USD", "abc")]
    [InlineData("USD", "10.505")]
    [InlineData("JPY", "10.5")]
    [InlineData("USD", "10.")]
    [InlineData("USD", ".5")]
    [InlineData("USD", "+1")]
    [InlineData("USD", "1e3")]
    [InlineData("USD", "0x10")]
    [InlineData("USD", "1,000.00")]
    [InlineData("USD", "1.2.3")]
    [InlineData("USD", " 10.50")]
    [InlineData("USD", "10.50 ")]
    [InlineData("USD", "１０")]
    [InlineData("USD", "92233720368547758.08")]
    [InlineData("JPY", "99999999999999999999")]
    public void AmountMinor_TextThatIsNotExact_ReturnsNull(string alpha, string? text)
    {
        var currency = BtcPayCurrencies.FromAlpha(alpha)!;

        Assert.Null(Priced(text).AmountMinor(currency));
    }
}
