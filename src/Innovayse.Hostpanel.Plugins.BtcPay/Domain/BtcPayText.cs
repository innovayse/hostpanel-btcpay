namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Text rules that more than one part of the Domain and the wire shapes use, written once.
/// </summary>
internal static class BtcPayText
{
    /// <summary>
    /// Cuts a text to a length limit without splitting a surrogate pair.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The longest allowed length, in characters; at least 1.</param>
    /// <returns>The text, shortened when needed.</returns>
    public static string Truncate(string value, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length <= maxLength)
        {
            return value;
        }

        var length = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
        return value[..length];
    }
}
