using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Webhooks;

/// <summary>
/// Checks the <c>BTCPay-Sig</c> signature of a webhook: <c>sha256=</c> followed by the hexadecimal HMAC SHA-256 of the
/// raw body, keyed with the webhook secret of the store's webhook. The scheme is the one BTCPay Server's own sender
/// writes (<c>WebhookSender</c> in its source).
/// </summary>
internal sealed class BtcPayWebhookVerifier : IBtcPayWebhookVerifier
{
    /// <summary>
    /// What the signature header starts with before the hexadecimal digest.
    /// </summary>
    private const string Prefix = "sha256=";

    /// <inheritdoc/>
    /// <remarks>
    /// A missing header, one without the <c>sha256=</c> prefix and a mismatch are all <see langword="false"/>. The
    /// digest is compared without regard to the case of the hex, and in the same time whatever the first differing
    /// character is.
    /// </remarks>
    public bool IsAuthentic(string secret, string? signature, ReadOnlySpan<byte> body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        var received = signature?.Trim();
        if (received is null || !received.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        var expected = Encoding.ASCII.GetBytes(Convert.ToHexString(hash).ToLowerInvariant());
        var digest = Encoding.ASCII.GetBytes(received[Prefix.Length..].ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, digest);
    }
}
