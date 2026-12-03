namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// One payout of a pull payment, free of any wire format. Every member is exactly what BTCPay wrote, or
/// <see langword="null"/>.
/// </summary>
/// <param name="State">The payout state word, for example <c>Completed</c>; see <see cref="BtcPayPayoutStates"/>.</param>
/// <param name="OriginalCurrency">The alphabetic code of the currency of <paramref name="OriginalAmount"/>.</param>
/// <param name="OriginalAmount">The amount claimed, in the pull payment currency, as BTCPay's decimal text.</param>
internal sealed record BtcPayPayout(string? State, string? OriginalCurrency, string? OriginalAmount);
