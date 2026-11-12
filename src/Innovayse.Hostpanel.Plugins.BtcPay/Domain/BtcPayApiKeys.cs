using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Checks that an API key can be sent in an HTTP header. BTCPay has no key prefix that tells one environment from
/// another, so the only check is the shape: visible ASCII only, which keeps a pasted space, a line break or a control
/// character out of a header.
/// </summary>
internal static class BtcPayApiKeys
{
    /// <summary>
    /// The first visible ASCII character, the exclamation mark.
    /// </summary>
    private const char FirstVisible = '!';

    /// <summary>
    /// The last visible ASCII character, the tilde.
    /// </summary>
    private const char LastVisible = '~';

    /// <summary>
    /// Tells whether a key is non-empty and made of visible ASCII characters only.
    /// </summary>
    /// <param name="apiKey">The API key; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the key can be used as the value of the authorization header.</returns>
    public static bool IsWellFormed([NotNullWhen(true)] string? apiKey)
    {
        return !string.IsNullOrEmpty(apiKey) && apiKey.All(c => c is >= FirstVisible and <= LastVisible);
    }
}
