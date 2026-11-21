namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Webhooks;

/// <summary>
/// The request header names of a BTCPay webhook.
/// </summary>
internal static class BtcPayHeaders
{
    /// <summary>
    /// The header that carries the signature of the body: <c>sha256=</c> and the lower case hexadecimal HMAC SHA-256 of
    /// the raw body, keyed with the webhook secret.
    /// </summary>
    public const string Signature = "BTCPay-Sig";
}
