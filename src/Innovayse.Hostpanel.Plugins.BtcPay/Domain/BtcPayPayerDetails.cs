namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Cleans the optional details of the payer the host passes in before they are sent to the merchant's own server: the
/// language of the checkout page and the payer's e-mail address, name, phone number and country.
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
    /// The number of letters in an ISO 3166-1 alpha-2 country code.
    /// </summary>
    private const int CountryLength = 2;

    /// <summary>
    /// The longest name kept, in characters; a longer one is cut.
    /// </summary>
    private const int MaxNameLength = 100;

    /// <summary>
    /// The longest phone number kept, in characters, as E.164 with the usual separators fits; a longer one is dropped.
    /// </summary>
    private const int MaxPhoneLength = 32;

    /// <summary>
    /// The character a phone number may start with to mark the country code.
    /// </summary>
    private const char PlusSign = '+';

    /// <summary>
    /// The separators a phone number may hold besides its digits.
    /// </summary>
    private const string PhoneSeparators = " -";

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

    /// <summary>
    /// Reads the name of the payer. Control characters are removed, the rest is trimmed and cut to
    /// <see cref="MaxNameLength"/> characters.
    /// </summary>
    /// <param name="name">The name the host passes; may be <see langword="null"/>.</param>
    /// <returns>The cleaned name, or <see langword="null"/> when nothing is left.</returns>
    public static string? Name(string? name)
    {
        if (name is null)
        {
            return null;
        }

        var cleaned = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        return cleaned.Length == 0 ? null : BtcPayText.Truncate(cleaned, MaxNameLength);
    }

    /// <summary>
    /// Reads the phone number of the payer. It is kept only when it is a plain number: an optional leading plus sign,
    /// digits, spaces and hyphens, with at least one digit and no more than <see cref="MaxPhoneLength"/> characters.
    /// </summary>
    /// <param name="phone">The number the client entered; may be <see langword="null"/>.</param>
    /// <returns>The trimmed number, or <see langword="null"/> when there is none or it is not a plain number.</returns>
    public static string? Phone(string? phone)
    {
        var trimmed = phone?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxPhoneLength)
        {
            return null;
        }

        var body = trimmed[0] == PlusSign ? trimmed[1..] : trimmed;
        var plain = body.All(c => char.IsAsciiDigit(c) || PhoneSeparators.Contains(c));
        return plain && body.Any(char.IsAsciiDigit) ? trimmed : null;
    }

    /// <summary>
    /// Reads the country of the payer.
    /// </summary>
    /// <param name="country">
    /// The ISO 3166-1 alpha-2 code the host passes, in any case; may be <see langword="null"/>.
    /// </param>
    /// <returns>The code in upper case, or <see langword="null"/> when it is not two ASCII letters.</returns>
    public static string? Country(string? country)
    {
        return country is { Length: CountryLength } && country.All(char.IsAsciiLetter)
            ? country.ToUpperInvariant()
            : null;
    }
}
