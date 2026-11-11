namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// One fiat currency an invoice can be priced in.
/// </summary>
/// <param name="Alpha">
/// The alphabetic ISO 4217 code BTCPay uses for the invoice currency, for example <c>USD</c>.
/// </param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
/// <param name="Exponent">How many decimal digits the currency's minor unit has: 2 for cents, 0 for yen.</param>
internal sealed record BtcPayCurrency(string Alpha, string Numeric, int Exponent);
