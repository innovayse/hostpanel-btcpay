namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The punctuation characters that more than one rule of the Domain refers to, written once.
/// </summary>
internal static class BtcPayCharacters
{
    /// <summary>
    /// The character that ends a path segment.
    /// </summary>
    public const char PathSeparator = '/';

    /// <summary>
    /// The hyphen that an id or an error code may contain.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// The underscore that an id or an error code may contain.
    /// </summary>
    private const char Underscore = '_';

    /// <summary>
    /// Tells whether a character is one of the two punctuation marks BTCPay uses inside an id or an error code.
    /// </summary>
    /// <param name="character">The character to test.</param>
    /// <returns><see langword="true"/> for a hyphen or an underscore.</returns>
    public static bool IsHyphenOrUnderscore(char character)
    {
        return character is Hyphen or Underscore;
    }
}
