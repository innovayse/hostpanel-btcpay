using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to BTCPay Server. The application layer depends on this port, never on the HTTP client
/// behind it.
/// </summary>
internal interface IBtcPayApi
{
    /// <summary>
    /// Creates an invoice for one amount. BTCPay answers with the invoice id and the checkout link.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The fiat currency to price the invoice in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created invoice.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    Task<BtcPayInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction, BtcPayCurrency currency, CancellationToken ct);

    /// <summary>
    /// Reads an invoice.
    /// </summary>
    /// <param name="invoiceId">The BTCPay invoice id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invoice.</returns>
    Task<BtcPayInvoice> GetInvoiceAsync(string invoiceId, CancellationToken ct);
}
