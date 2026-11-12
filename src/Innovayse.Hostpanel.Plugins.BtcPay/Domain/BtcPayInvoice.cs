namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// An invoice as the plugin understands it, free of any wire format. Every member is exactly what BTCPay wrote, or
/// <see langword="null"/> when it wrote nothing; nothing here is trusted until the status mapper has checked it.
/// </summary>
/// <param name="Id">The BTCPay invoice id; the gateway order id of this plugin.</param>
/// <param name="Status">The status word exactly as BTCPay wrote it, for example <c>Settled</c>.</param>
/// <param name="AdditionalStatus">
/// The additional status word exactly as BTCPay wrote it, for example <c>PaidLate</c>.
/// </param>
/// <param name="Currency">The alphabetic code of the currency the invoice is priced in.</param>
/// <param name="Amount">The invoice price in that currency, as BTCPay's decimal text, for example <c>10.50</c>.</param>
/// <param name="CheckoutLink">The page the payer is sent to.</param>
internal sealed record BtcPayInvoice(
    string? Id,
    string? Status,
    string? AdditionalStatus,
    string? Currency,
    string? Amount,
    string? CheckoutLink);
