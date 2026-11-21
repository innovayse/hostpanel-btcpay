using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;

/// <summary>
/// Reads the invoice a webhook is about. The application layer depends on this port, never on the JSON behind it.
/// </summary>
internal interface IBtcPayWebhookParser
{
    /// <summary>
    /// Reads a webhook body that has already been verified.
    /// </summary>
    /// <param name="body">The body as received.</param>
    /// <returns>
    /// The event, or <see langword="null"/> when the body is not JSON or does not name an invoice and a store as text.
    /// </returns>
    BtcPayWebhookEvent? Parse(ReadOnlySpan<byte> body);
}
