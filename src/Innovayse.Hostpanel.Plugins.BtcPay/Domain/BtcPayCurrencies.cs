using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The fiat currencies this plugin prices invoices in. The invoice carries the fiat price; BTCPay turns it into the
/// payer's coin at its own rate, so the plugin only ever deals in the fiat amount.
/// </summary>
internal static class BtcPayCurrencies
{
    /// <summary>
    /// The currencies offered in the <c>currency</c> setting, with their ISO 4217 numeric code. The digits of the minor
    /// unit come from <see cref="PluginMoney"/>.
    /// </summary>
    private static readonly BtcPayCurrency[] Supported =
    [
        new("AED", "784"),
        new("AUD", "036"),
        new("BRL", "986"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("CNY", "156"),
        new("CZK", "203"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("ILS", "376"),
        new("INR", "356"),
        new("JPY", "392"),
        new("KRW", "410"),
        new("MXN", "484"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PLN", "985"),
        new("SEK", "752"),
        new("SGD", "702"),
        new("THB", "764"),
        new("TRY", "949"),
        new("UAH", "980"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>
    /// Finds a currency by its alphabetic code.
    /// </summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not price invoices in it.</returns>
    public static BtcPayCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
