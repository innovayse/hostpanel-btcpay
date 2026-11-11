using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application;

/// <summary>
/// Turns what BTCPay says about an invoice into the status the host understands. Every status handed to the host is
/// built here.
/// </summary>
internal static class BtcPayInvoiceStatusMapper
{
    /// <summary>
    /// The longest raw status kept for diagnostics, in characters.
    /// </summary>
    private const int MaxRawStatusLength = 64;

    /// <summary>
    /// The character between the status word and the additional status word in the raw status.
    /// </summary>
    private const char RawStatusSeparator = '/';

    /// <summary>
    /// Maps an invoice. <c>Settled</c> is paid only when <see cref="TrustedTotal"/> accepts the answer, otherwise it is
    /// pending, so a payment is never credited without an amount. <c>Expired</c> and <c>Invalid</c> are declined;
    /// <c>New</c>, <c>Processing</c> and every status BTCPay adds later are pending.
    /// </summary>
    /// <param name="invoice">The invoice as BTCPay reports it.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <returns>The status for the host, and what the read shows beyond it.</returns>
    public static BtcPayStatusReading Map(BtcPayInvoice invoice, string requestedId, BtcPayCurrency currency)
    {
        var additional = AdditionalStatusOf(invoice);
        switch (BtcPayWire.Parse(invoice.Status, BtcPayInvoiceStatus.Unknown))
        {
            case BtcPayInvoiceStatus.Settled:
                return MapSettled(invoice, requestedId, currency, additional);
            case BtcPayInvoiceStatus.Expired:
            case BtcPayInvoiceStatus.Invalid:
                return new BtcPayStatusReading(
                    Status(GatewayPaymentState.Declined, invoice),
                    ConcernOfDeclined(additional));
            default:
                // New, processing and every status BTCPay adds later: not finished, so the host keeps waiting and
                // credits nothing.
                return new BtcPayStatusReading(Status(GatewayPaymentState.Pending, invoice));
        }
    }

    /// <summary>
    /// Maps an invoice id BTCPay does not know: the session is treated as declined, like one that never completed.
    /// </summary>
    /// <param name="errorCode">
    /// BTCPay's error code for the unknown id, kept as the raw status, or <see langword="null"/>.
    /// </param>
    /// <returns>The declined status.</returns>
    public static GatewayPaymentStatus NotFound(string? errorCode)
    {
        return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, errorCode);
    }

    /// <summary>
    /// Maps a settled invoice. A settlement is paid in full whatever its additional status says about the timing or the
    /// size of the payment, with one exception: a settlement that BTCPay itself marks as partial or invalid
    /// contradicts itself and is not trusted.
    /// </summary>
    /// <param name="invoice">The invoice BTCPay calls settled.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <param name="additional">The additional status of the invoice.</param>
    /// <returns>Paid with the invoice price, or pending with the concern that the answer was not trusted.</returns>
    private static BtcPayStatusReading MapSettled(
        BtcPayInvoice invoice,
        string requestedId,
        BtcPayCurrency currency,
        BtcPayAdditionalStatus additional)
    {
        if (TrustedTotal(invoice, requestedId, currency, additional) is not { } total)
        {
            return new BtcPayStatusReading(
                Status(GatewayPaymentState.Pending, invoice),
                BtcPayStatusConcern.UnusableSettledAnswer);
        }

        return new BtcPayStatusReading(new GatewayPaymentStatus(
            GatewayPaymentState.Paid, invoice.Id, RawStatus(invoice), total, currency.Numeric));
    }

    /// <summary>
    /// Decides whether a settled answer can be trusted as a payment: the additional status is one a settlement can
    /// carry, the invoice id equals the requested one, the invoice is priced in the configured fiat currency and the
    /// price is a positive amount that fits the minor unit exactly. The price is the fiat amount of the invoice, never
    /// what was paid in coins. This is the one place that decides it.
    /// </summary>
    /// <param name="invoice">The invoice BTCPay calls settled.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <param name="additional">The additional status of the invoice.</param>
    /// <returns>The price in minor units when the answer is trusted, otherwise <see langword="null"/>.</returns>
    private static long? TrustedTotal(
        BtcPayInvoice invoice,
        string requestedId,
        BtcPayCurrency currency,
        BtcPayAdditionalStatus additional)
    {
        var total = BtcPayAmounts.ToMinor(invoice.Amount, currency.Exponent);
        var trusted = additional is BtcPayAdditionalStatus.None
                or BtcPayAdditionalStatus.PaidLate
                or BtcPayAdditionalStatus.PaidOver
                or BtcPayAdditionalStatus.Marked
            && string.Equals(invoice.Id, requestedId, StringComparison.Ordinal)
            && string.Equals(invoice.Currency, currency.Alpha, StringComparison.OrdinalIgnoreCase)
            && total is > 0;
        return trusted ? total : null;
    }

    /// <summary>
    /// Tells whether money arrived for an invoice that is declined. A partial or a late payment on an expired or
    /// invalid invoice is not credited, but the merchant has to resolve it in BTCPay by hand, so the operator is told.
    /// </summary>
    /// <param name="additional">The additional status of the declined invoice.</param>
    /// <returns>The concern to report.</returns>
    private static BtcPayStatusConcern ConcernOfDeclined(BtcPayAdditionalStatus additional)
    {
        if (additional == BtcPayAdditionalStatus.PaidPartial || additional == BtcPayAdditionalStatus.PaidLate)
        {
            return BtcPayStatusConcern.FundsOnDeclinedInvoice;
        }

        return BtcPayStatusConcern.None;
    }

    /// <summary>
    /// Reads the additional status of an invoice; a missing word means nothing special.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The additional status.</returns>
    private static BtcPayAdditionalStatus AdditionalStatusOf(BtcPayInvoice invoice)
    {
        return string.IsNullOrEmpty(invoice.AdditionalStatus)
            ? BtcPayAdditionalStatus.None
            : BtcPayWire.Parse(invoice.AdditionalStatus, BtcPayAdditionalStatus.Unknown);
    }

    /// <summary>
    /// Writes the raw status for diagnostics: the status word, followed by the additional status word when there is
    /// one other than <c>None</c>, cut to a fixed length because the server chooses the text.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The raw status, or <see langword="null"/> when BTCPay named no status.</returns>
    private static string? RawStatus(BtcPayInvoice invoice)
    {
        if (invoice.Status is null)
        {
            return null;
        }

        var raw = AdditionalStatusOf(invoice) == BtcPayAdditionalStatus.None
            ? invoice.Status
            : invoice.Status + RawStatusSeparator + invoice.AdditionalStatus;
        return raw.Length <= MaxRawStatusLength ? raw : raw[..MaxRawStatusLength];
    }

    /// <summary>
    /// Builds a status that hands the host no invoice id and no amount.
    /// </summary>
    /// <param name="state">The state for the host.</param>
    /// <param name="invoice">The invoice the state was read from.</param>
    /// <returns>The status.</returns>
    private static GatewayPaymentStatus Status(GatewayPaymentState state, BtcPayInvoice invoice)
    {
        return new GatewayPaymentStatus(state, null, RawStatus(invoice));
    }
}
