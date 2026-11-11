using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Checks the ids that are put into a request path, the store id and the invoice id. BTCPay writes both as short
/// alphanumeric text; accepting only that shape keeps a path separator, a dot segment or a query out of a request
/// address.
/// </summary>
internal static class BtcPayIdentifiers
{
    /// <summary>
    /// The longest id accepted, in characters.
    /// </summary>
    public const int MaxLength = 100;

    /// <summary>
    /// The hyphen an id may contain.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// The underscore an id may contain.
    /// </summary>
    private const char Underscore = '_';

    /// <summary>
    /// Tells whether an id is non-empty, not longer than <see cref="MaxLength"/> and made of ASCII letters, digits,
    /// hyphens and underscores only.
    /// </summary>
    /// <param name="id">The store id or invoice id; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the id is safe to put in a request path.</returns>
    public static bool IsWellFormed([NotNullWhen(true)] string? id)
    {
        return !string.IsNullOrEmpty(id)
            && id.Length <= MaxLength
            && id.All(c => char.IsAsciiLetterOrDigit(c) || c is Hyphen or Underscore);
    }
}
