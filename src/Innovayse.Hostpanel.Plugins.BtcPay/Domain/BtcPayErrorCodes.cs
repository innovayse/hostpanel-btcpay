namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The error codes BTCPay's Greenfield API puts in a failure answer, and the check that lets one into a log line or an
/// exception message. BTCPay words a code as lower case text with hyphens, such as <c>invoice-not-found</c>.
/// </summary>
internal static class BtcPayErrorCodes
{
    /// <summary>
    /// The code BTCPay answers with status 404 when it has no such invoice in the store.
    /// </summary>
    public const string InvoiceNotFound = "invoice-not-found";

    /// <summary>
    /// The longest code kept, in characters.
    /// </summary>
    private const int MaxLength = 64;

    /// <summary>
    /// The hyphen a code may contain.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// The underscore a code may contain.
    /// </summary>
    private const char Underscore = '_';

    /// <summary>
    /// Keeps a code only when it has the shape of one, so text a server chose freely never reaches a log line.
    /// </summary>
    /// <param name="code">The code as the answer carried it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The code when it is 1 to 64 lower case ASCII letters, digits, hyphens or underscores, otherwise
    /// <see langword="null"/>.
    /// </returns>
    public static string? Normalize(string? code)
    {
        var shaped = !string.IsNullOrEmpty(code)
            && code.Length <= MaxLength
            && code.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is Hyphen or Underscore);
        return shaped ? code : null;
    }
}
