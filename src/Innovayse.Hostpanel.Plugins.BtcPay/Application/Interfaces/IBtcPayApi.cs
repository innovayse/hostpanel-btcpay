using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to BTCPay Server. The application layer depends on this port, never on the HTTP client
/// behind it. A call that fails raises one typed exception that names the operation, the kind of failure (a refusal,
/// a limit, a fault of the server, an unknown invoice, an outage, an unreadable answer or an answer from another
/// address), the HTTP status and BTCPay's error code, and carries no response body, no credential and no inner
/// exception. The type is not named here because this layer never references the layer that raises it.
/// </summary>
internal interface IBtcPayApi
{
    /// <summary>
    /// Creates an invoice for one amount. BTCPay answers with the invoice id and the checkout link.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The fiat currency to price the invoice in.</param>
    /// <param name="options">The merchant's choices about how the invoice is paid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created invoice.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the call or cannot be reached.</remarks>
    Task<BtcPayInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction, BtcPayCurrency currency, BtcPayCheckoutOptions options, CancellationToken ct);

    /// <summary>
    /// Reads an invoice.
    /// </summary>
    /// <param name="invoiceId">The BTCPay invoice id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invoice.</returns>
    /// <remarks>
    /// Fails with the typed exception above when BTCPay refuses the call, does not know the invoice or cannot be
    /// reached; the unknown invoice is the one failure a caller tells apart by its kind.
    /// </remarks>
    Task<BtcPayInvoice> GetInvoiceAsync(string invoiceId, CancellationToken ct);

    /// <summary>
    /// Finds the invoices the store already holds for an order number, at most a handful.
    /// </summary>
    /// <param name="orderId">The order number the invoices were created with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invoices; empty when there are none.</returns>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the call or cannot be reached.</remarks>
    Task<IReadOnlyList<BtcPayInvoice>> FindInvoicesAsync(string orderId, CancellationToken ct);

    /// <summary>
    /// Makes one authenticated call that changes nothing, so a rejected API key shows up as a failure.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when BTCPay accepted the key.</returns>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the key or cannot be reached.</remarks>
    Task CheckApiKeyAsync(CancellationToken ct);

    /// <summary>
    /// Counts the payment methods the store has enabled, which is zero while no wallet is connected.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of enabled payment methods.</returns>
    /// <remarks>
    /// Fails with the typed exception above when BTCPay refuses the call (a key that may not read the store settings
    /// is a refusal with status 403) or cannot be reached.
    /// </remarks>
    Task<int> CountEnabledPaymentMethodsAsync(CancellationToken ct);

    /// <summary>
    /// Refunds an invoice: BTCPay creates a pull payment of a custom amount that the payee claims in their own wallet.
    /// </summary>
    /// <param name="invoiceId">The BTCPay invoice id.</param>
    /// <param name="name">The pull payment name, which carries the host's refund id.</param>
    /// <param name="amountMinor">The amount in minor units of <paramref name="currency"/>; positive.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pull payment.</returns>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the call or cannot be reached.</remarks>
    Task<BtcPayPullPayment> RefundInvoiceAsync(
        string invoiceId, string name, long amountMinor, BtcPayCurrency currency, CancellationToken ct);

    /// <summary>
    /// Lists every pull payment of the store, archived ones included.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pull payments.</returns>
    /// <remarks>
    /// Fails with the typed exception above when BTCPay refuses the call or cannot be reached. The Greenfield list has no
    /// paging or filter and the id of a refund's pull payment is unknown before it is created, so the whole list is the
    /// only way to find an earlier attempt; a list longer than the answer limit fails instead of being cut short, so a
    /// refund is never created twice on a partial view.
    /// </remarks>
    Task<IReadOnlyList<BtcPayPullPayment>> FindPullPaymentsAsync(CancellationToken ct);

    /// <summary>
    /// Reads a pull payment.
    /// </summary>
    /// <param name="pullPaymentId">The pull payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pull payment.</returns>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the call or cannot be reached.</remarks>
    Task<BtcPayPullPayment> GetPullPaymentAsync(string pullPaymentId, CancellationToken ct);

    /// <summary>
    /// Reads every payout of a pull payment, cancelled ones included.
    /// </summary>
    /// <param name="pullPaymentId">The pull payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payouts.</returns>
    /// <remarks>Fails with the typed exception above when BTCPay refuses the call or cannot be reached.</remarks>
    Task<IReadOnlyList<BtcPayPayout>> GetPayoutsAsync(string pullPaymentId, CancellationToken ct);
}
