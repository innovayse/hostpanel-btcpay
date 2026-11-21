using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The currencies the plugin prices invoices in.
/// </summary>
public sealed class BtcPayCurrenciesTests
{
    /// <summary>
    /// Finds every currency by trying every three letter code, because the list itself is private.
    /// </summary>
    /// <returns>The currencies, in alphabetical order of their codes.</returns>
    private static List<BtcPayCurrency> All()
    {
        var found = new List<BtcPayCurrency>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var currency = BtcPayCurrencies.FromAlpha(new string([first, second, third]));
                    if (currency is not null)
                    {
                        found.Add(currency);
                    }
                }
            }
        }

        return found;
    }

    /// <summary>
    /// A currency is found by its code in any case, with its numeric code and its minor unit.
    /// </summary>
    /// <param name="alpha">The code as typed.</param>
    /// <param name="numeric">The expected numeric code.</param>
    /// <param name="exponent">The expected decimals of the minor unit.</param>
    [Theory]
    [InlineData("USD", "840", 2)]
    [InlineData("usd", "840", 2)]
    [InlineData("EUR", "978", 2)]
    [InlineData("JPY", "392", 0)]
    [InlineData("KRW", "410", 0)]
    public void FromAlpha_KnownCurrency_ReturnsItsCodes(string alpha, string numeric, int exponent)
    {
        var currency = BtcPayCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(numeric, currency.Numeric);
        Assert.Equal(exponent, PluginMoney.GetMinorUnitDigits(currency.Alpha));
    }

    /// <summary>
    /// A code the plugin does not price invoices in, a coin among them, answers nothing.
    /// </summary>
    /// <param name="alpha">The code; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BTC")]
    [InlineData("XYZ")]
    public void FromAlpha_UnknownCurrency_ReturnsNull(string? alpha)
    {
        Assert.Null(BtcPayCurrencies.FromAlpha(alpha));
    }

    /// <summary>
    /// Every currency has a three digit numeric code that no other has, and a minor unit the SDK knows, the same for
    /// both codes.
    /// </summary>
    [Fact]
    public void All_Currencies_HaveDistinctNumericCodesAndKnownMinorUnits()
    {
        var all = All();

        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(c => c.Numeric).Distinct().Count());
        Assert.All(all, c => Assert.Matches("^[0-9]{3}$", c.Numeric));
        Assert.All(all, c => Assert.True(PluginMoney.TryGetMinorUnitDigits(c.Alpha, out _)));
        Assert.All(
            all,
            c => Assert.Equal(PluginMoney.GetMinorUnitDigits(c.Alpha), PluginMoney.GetMinorUnitDigits(c.Numeric)));
    }
}
