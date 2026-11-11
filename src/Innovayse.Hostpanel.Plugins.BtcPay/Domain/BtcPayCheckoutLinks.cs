using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Checks the checkout link BTCPay returns for an invoice before the payer is sent to it. The link is the one place the
/// payer is led by data from outside the plugin, so it must lead to the merchant's own server and to the invoice that
/// was just created, and nowhere else.
/// </summary>
internal static class BtcPayCheckoutLinks
{
    /// <summary>
    /// The character that ends a path segment.
    /// </summary>
    private const char PathSeparator = '/';

    /// <summary>
    /// Tells whether a link opens the given invoice on the given server: it is an absolute <c>https</c> address with no
    /// user info, on the same host and port as the server, below the server's own path, and one of its path segments is
    /// the invoice id.
    /// </summary>
    /// <param name="link">The checkout link as BTCPay wrote it; may be <see langword="null"/>.</param>
    /// <param name="serverAddress">
    /// The normalized address of the merchant's server, from <see cref="BtcPayServerUrls"/>.
    /// </param>
    /// <param name="invoiceId">The id of the invoice that was just created.</param>
    /// <returns><see langword="true"/> only when every condition holds.</returns>
    public static bool Opens([NotNullWhen(true)] string? link, string serverAddress, string invoiceId)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var checkout)
            || checkout.Scheme != Uri.UriSchemeHttps
            || checkout.UserInfo.Length > 0)
        {
            return false;
        }

        var server = new Uri(serverAddress);
        var serverPath = server.AbsolutePath.TrimEnd(PathSeparator);
        return string.Equals(checkout.Host, server.Host, StringComparison.OrdinalIgnoreCase)
            && checkout.Port == server.Port
            && checkout.AbsolutePath.StartsWith(serverPath + PathSeparator, StringComparison.Ordinal)
            && checkout.Segments.Any(segment => IsSegmentOf(segment, invoiceId));
    }

    /// <summary>
    /// Tells whether one path segment, as <see cref="Uri.Segments"/> gives it with its trailing slash, is the invoice
    /// id.
    /// </summary>
    /// <param name="segment">The path segment.</param>
    /// <param name="invoiceId">The invoice id.</param>
    /// <returns><see langword="true"/> when the unescaped segment equals the id exactly.</returns>
    private static bool IsSegmentOf(string segment, string invoiceId)
    {
        var unescaped = Uri.UnescapeDataString(segment.TrimEnd(PathSeparator));
        return string.Equals(unescaped, invoiceId, StringComparison.Ordinal);
    }
}
