using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Decides whether an invoice the server already holds for an order number can be handed to the payer again instead of
/// creating another one, so a retry after a timeout leaves no orphan invoice behind.
/// </summary>
internal static class BtcPayInvoiceReuse
{
    /// <summary>
    /// Tells whether an invoice can be reused: it is still open (<c>New</c>, with no additional status), its id has the
    /// shape BTCPay writes, and it is priced exactly as the payment being started, in the same currency and to the
    /// minor unit.
    /// </summary>
    /// <param name="invoice">An invoice the server holds for the order number.</param>
    /// <param name="amountMinor">The amount of the payment being started, in minor units.</param>
    /// <param name="currency">The currency of the payment being started.</param>
    /// <returns><see langword="true"/> when the invoice is the same payment, still open.</returns>
    public static bool IsReusable(BtcPayInvoice invoice, long amountMinor, BtcPayCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(currency);
        var open = BtcPayStatusWords.ReadInvoiceStatus(invoice.Status) == BtcPayInvoiceStatus.New
            && (string.IsNullOrEmpty(invoice.AdditionalStatus)
                || BtcPayStatusWords.ReadAdditionalStatus(invoice.AdditionalStatus) == BtcPayAdditionalStatus.None);
        return open
            && BtcPayIdentifiers.IsWellFormed(invoice.Id)
            && string.Equals(invoice.Currency, currency.Alpha, StringComparison.OrdinalIgnoreCase)
            && BtcPayAmounts.ToMinor(invoice.Amount, currency.Exponent) == amountMinor;
    }
}
