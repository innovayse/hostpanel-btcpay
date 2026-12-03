namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// A pull payment as the plugin understands it, free of any wire format: the form a BTCPay refund takes. The payee
/// claims it in one or more payouts. Every member is exactly what BTCPay wrote, or <see langword="null"/>.
/// </summary>
/// <param name="Id">The pull payment id.</param>
/// <param name="Name">The name it was created with; the plugin writes its refund marker there.</param>
/// <param name="Currency">The alphabetic code of the currency of <paramref name="Amount"/>.</param>
/// <param name="Amount">The amount the payee may claim, as BTCPay's decimal text.</param>
/// <param name="Archived">Whether the merchant archived it, which cancels every payout not yet paid.</param>
/// <param name="ViewLink">The public page the payee opens to claim it.</param>
internal sealed record BtcPayPullPayment(
    string? Id,
    string? Name,
    string? Currency,
    string? Amount,
    bool? Archived,
    string? ViewLink);
