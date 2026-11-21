namespace Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;

/// <summary>
/// Checks that a webhook really comes from the merchant's BTCPay Server. The application layer depends on this port,
/// never on the cryptography behind it.
/// </summary>
internal interface IBtcPayWebhookVerifier
{
    /// <summary>
    /// Tells whether a webhook is genuine.
    /// </summary>
    /// <param name="secret">The webhook secret saved in the plugin settings.</param>
    /// <param name="signature">
    /// The value of the signature header; may be <see langword="null"/> when the header was missing.
    /// </param>
    /// <param name="body">
    /// The webhook body exactly as received, byte for byte; it is untrusted, whatever it holds.
    /// </param>
    /// <returns>
    /// <see langword="true"/> only when the signature matches; a missing or malformed signature is
    /// <see langword="false"/>, never an exception.
    /// </returns>
    bool IsAuthentic(string secret, string? signature, ReadOnlySpan<byte> body);
}
