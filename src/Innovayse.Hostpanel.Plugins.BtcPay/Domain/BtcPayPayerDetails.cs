namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Cleans the optional details of the payer the host passes in before they are sent to the merchant's own server: the
/// language of the checkout page and the payer's e-mail address.
/// </summary>
internal static class BtcPayPayerDetails
{
    /// <summary>
    /// The number of letters in an ISO 639-1 language code.
    /// </summary>
    private const int LanguageLength = 2;

    /// <summary>
    /// The longest e-mail address, in characters, as RFC 5321 allows.
    /// </summary>
    private const int MaxEmailLength = 254;

    /// <summary>
    /// The character that separates the two halves of an e-mail address.
    /// </summary>
    private const char AtSign = '@';

    /// <summary>
    /// Reads the language of the checkout page.
    /// </summary>
    /// <param name="language">The ISO 639-1 code the host passes, in any case; may be <see langword="null"/>.</param>
    /// <returns>The code in lower case, or <see langword="null"/> when it is not two ASCII letters.</returns>
    public static string? Language(string? language)
    {
        return language is { Length: LanguageLength } && language.All(char.IsAsciiLetter)
            ? language.ToLowerInvariant()
            : null;
    }

    /// <summary>
    /// Reads the e-mail address of the payer. It is only checked for a plausible shape (one at sign with text on both
    /// sides, no white space or control character and not too long), because the server validates nothing more.
    /// </summary>
    /// <param name="email">The address the host passes; may be <see langword="null"/>.</param>
    /// <returns>The trimmed address, or <see langword="null"/> when there is none or it cannot be one.</returns>
    public static string? Email(string? email)
    {
        var trimmed = email?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > MaxEmailLength
            || trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return null;
        }

        var at = trimmed.IndexOf(AtSign);
        return at > 0 && at == trimmed.LastIndexOf(AtSign) && at < trimmed.Length - 1 ? trimmed : null;
    }
}
