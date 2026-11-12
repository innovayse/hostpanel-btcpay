namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The fiat currencies this plugin prices invoices in. The invoice carries the fiat price; BTCPay turns it into the
/// payer's coin at its own rate, so the plugin only ever deals in the fiat amount.
/// </summary>
internal static class BtcPayCurrencies
{
    /// <summary>
    /// The currencies offered in the <c>currency</c> setting, with the digits of their minor unit from ISO 4217.
    /// </summary>
    private static readonly BtcPayCurrency[] Supported =
    [
        new("AED", "784", 2),
        new("AUD", "036", 2),
        new("BRL", "986", 2),
        new("CAD", "124", 2),
        new("CHF", "756", 2),
        new("CNY", "156", 2),
        new("CZK", "203", 2),
        new("DKK", "208", 2),
        new("EUR", "978", 2),
        new("GBP", "826", 2),
        new("HKD", "344", 2),
        new("ILS", "376", 2),
        new("INR", "356", 2),
        new("JPY", "392", 0),
        new("KRW", "410", 0),
        new("MXN", "484", 2),
        new("NOK", "578", 2),
        new("NZD", "554", 2),
        new("PLN", "985", 2),
        new("SEK", "752", 2),
        new("SGD", "702", 2),
        new("THB", "764", 2),
        new("TRY", "949", 2),
        new("UAH", "980", 2),
        new("USD", "840", 2),
        new("ZAR", "710", 2),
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
