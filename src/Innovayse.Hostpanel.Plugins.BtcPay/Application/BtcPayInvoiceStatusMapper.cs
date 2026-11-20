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
    /// The character between the status word and the additional status word in the raw status.
    /// </summary>
    private const char RawStatusSeparator = '/';

    /// <summary>
    /// Maps an invoice. <c>Settled</c> is paid only when the answer is trusted, otherwise it is pending, so a payment
    /// is never credited without an amount. <c>Expired</c> and <c>Invalid</c> are declined; <c>New</c>,
    /// <c>Processing</c> and every status BTCPay adds later are pending.
    /// </summary>
    /// <param name="invoice">The invoice as BTCPay reports it.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <returns>The status for the host, and what the read shows beyond it.</returns>
    /// <exception cref="InvalidOperationException">
    /// The status read from the invoice is not a defined member.
    /// </exception>
    public static BtcPayStatusReading Map(BtcPayInvoice invoice, string requestedId, BtcPayCurrency currency)
    {
        var status = BtcPayStatusWords.ReadInvoiceStatus(invoice.Status);
        var additional = AdditionalStatusOf(invoice);
        var raw = RawStatus(status, additional);
        switch (status)
        {
            case BtcPayInvoiceStatus.Settled:
                return MapSettled(invoice, requestedId, currency, ConcernOfSettled(additional), raw);
            case BtcPayInvoiceStatus.Expired:
            case BtcPayInvoiceStatus.Invalid:
                return new BtcPayStatusReading(
                    WithoutAmount(GatewayPaymentState.Declined, raw), ConcernOfDeclined(additional));
            case BtcPayInvoiceStatus.New:
            case BtcPayInvoiceStatus.Processing:
            case BtcPayInvoiceStatus.Unknown:
                // Not finished, or a status BTCPay added later: the host keeps waiting and credits nothing.
                return new BtcPayStatusReading(WithoutAmount(GatewayPaymentState.Pending, raw));
            default:
                throw new InvalidOperationException($"BTCPay invoice status {status} has no mapping.");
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
    /// size of the payment, with one exception: a settlement that BTCPay itself marks as partial or invalid contradicts
    /// itself and is not trusted. A settlement the merchant marked by hand is paid, and the read says so.
    /// </summary>
    /// <param name="invoice">The invoice BTCPay calls settled.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <param name="concern">What the additional status of the settlement shows.</param>
    /// <param name="raw">The raw status for diagnostics.</param>
    /// <returns>Paid with the invoice price, or pending with the concern that the answer was not trusted.</returns>
    private static BtcPayStatusReading MapSettled(
        BtcPayInvoice invoice, string requestedId, BtcPayCurrency currency, BtcPayStatusConcern concern, string raw)
    {
        if (concern == BtcPayStatusConcern.UnusableSettledAnswer
            || TrustedTotal(invoice, requestedId, currency) is not { } total)
        {
            return new BtcPayStatusReading(
                WithoutAmount(GatewayPaymentState.Pending, raw), BtcPayStatusConcern.UnusableSettledAnswer);
        }

        var paid = new GatewayPaymentStatus(GatewayPaymentState.Paid, invoice.Id, raw, total, currency.Numeric);
        return new BtcPayStatusReading(paid, concern);
    }

    /// <summary>
    /// Decides whether a settled answer can be trusted as a payment: the invoice id equals the requested one, the
    /// invoice is priced in the configured fiat currency and the price is a positive amount that fits the minor unit
    /// exactly. The price is the fiat amount of the invoice, never what was paid in coins. This is the one place that
    /// decides it.
    /// </summary>
    /// <param name="invoice">The invoice BTCPay calls settled.</param>
    /// <param name="requestedId">The invoice id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to price invoices in.</param>
    /// <returns>The price in minor units when the answer is trusted, otherwise <see langword="null"/>.</returns>
    private static long? TrustedTotal(BtcPayInvoice invoice, string requestedId, BtcPayCurrency currency)
    {
        if (!string.Equals(invoice.Id, requestedId, StringComparison.Ordinal)
            || !string.Equals(invoice.Currency, currency.Alpha, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var total = BtcPayAmounts.ToMinor(invoice.Amount, currency.Exponent);
        return total is > 0 ? total : null;
    }

    /// <summary>
    /// Tells what a settlement shows beyond being paid, from its additional status: a settlement on time or late
    /// is plain, one the payer overpaid is reported so the surplus is refunded, one the merchant marked by hand is
    /// reported so the operator knows no coins need have arrived, and one
    /// BTCPay marks as partial or invalid, or words in a way nobody knows, contradicts itself.
    /// </summary>
    /// <param name="additional">The additional status of the settled invoice.</param>
    /// <returns>
    /// <see cref="BtcPayStatusConcern.None"/> for a plain settlement, <see cref="BtcPayStatusConcern.OverpaidSettlement"/>
    /// for an overpaid one, <see cref="BtcPayStatusConcern.SettledByHand"/>
    /// for a marked one and <see cref="BtcPayStatusConcern.UnusableSettledAnswer"/> for a contradicting one.
    /// </returns>
    /// <exception cref="InvalidOperationException">The additional status is not a defined member.</exception>
    private static BtcPayStatusConcern ConcernOfSettled(BtcPayAdditionalStatus additional)
    {
        switch (additional)
        {
            case BtcPayAdditionalStatus.None:
            case BtcPayAdditionalStatus.PaidLate:
                return BtcPayStatusConcern.None;
            case BtcPayAdditionalStatus.PaidOver:
                return BtcPayStatusConcern.OverpaidSettlement;
            case BtcPayAdditionalStatus.Marked:
                return BtcPayStatusConcern.SettledByHand;
            case BtcPayAdditionalStatus.PaidPartial:
            case BtcPayAdditionalStatus.Invalid:
            case BtcPayAdditionalStatus.Unknown:
                return BtcPayStatusConcern.UnusableSettledAnswer;
            default:
                throw new InvalidOperationException($"BTCPay additional status {additional} has no mapping.");
        }
    }

    /// <summary>
    /// Tells whether money arrived for an invoice that is declined. A partial or a late payment on an expired or
    /// invalid invoice is not credited, but the merchant has to resolve it in BTCPay by hand, so the operator is told.
    /// </summary>
    /// <param name="additional">The additional status of the declined invoice.</param>
    /// <returns>The concern to report.</returns>
    /// <exception cref="InvalidOperationException">The additional status is not a defined member.</exception>
    private static BtcPayStatusConcern ConcernOfDeclined(BtcPayAdditionalStatus additional)
    {
        switch (additional)
        {
            case BtcPayAdditionalStatus.PaidPartial:
            case BtcPayAdditionalStatus.PaidLate:
                return BtcPayStatusConcern.FundsOnDeclinedInvoice;
            case BtcPayAdditionalStatus.None:
            case BtcPayAdditionalStatus.Marked:
            case BtcPayAdditionalStatus.Invalid:
            case BtcPayAdditionalStatus.PaidOver:
            case BtcPayAdditionalStatus.Unknown:
                return BtcPayStatusConcern.None;
            default:
                throw new InvalidOperationException($"BTCPay additional status {additional} has no mapping.");
        }
    }

    /// <summary>
    /// Reads the additional status of an invoice; a missing word means nothing special.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The additional status.</returns>
    private static BtcPayAdditionalStatus AdditionalStatusOf(BtcPayInvoice invoice)
    {
        if (string.IsNullOrEmpty(invoice.AdditionalStatus))
        {
            return BtcPayAdditionalStatus.None;
        }

        return BtcPayStatusWords.ReadAdditionalStatus(invoice.AdditionalStatus);
    }

    /// <summary>
    /// Writes the raw status for diagnostics from the names of the members that were read: the status, followed by the
    /// additional status when there is one other than <c>None</c>. A word the server chose freely never gets here; it
    /// shows as <c>Unknown</c>.
    /// </summary>
    /// <param name="status">The status of the invoice.</param>
    /// <param name="additional">The additional status of the invoice.</param>
    /// <returns>The raw status, for example <c>Settled/PaidLate</c>.</returns>
    private static string RawStatus(BtcPayInvoiceStatus status, BtcPayAdditionalStatus additional)
    {
        if (additional == BtcPayAdditionalStatus.None)
        {
            return status.ToString();
        }

        return $"{status}{RawStatusSeparator}{additional}";
    }

    /// <summary>
    /// Builds a status that hands the host no invoice id and no amount.
    /// </summary>
    /// <param name="state">The state for the host.</param>
    /// <param name="raw">The raw status for diagnostics.</param>
    /// <returns>The status.</returns>
    private static GatewayPaymentStatus WithoutAmount(GatewayPaymentState state, string raw)
    {
        return new GatewayPaymentStatus(state, null, raw);
    }
}
