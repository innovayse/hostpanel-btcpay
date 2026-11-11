namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Reads BTCPay's status words, written in PascalCase such as <c>PaidPartial</c>, into this plugin's enums.
/// </summary>
internal static class BtcPayWire
{
    /// <summary>
    /// Reads a word into the enum member of the same name, ignoring case. A word that is empty, holds anything but
    /// letters (a number, a comma separated list, a sign) or is not a member answers <paramref name="unknown"/>, so a
    /// status BTCPay adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The word as BTCPay sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrEmpty(raw) || !raw.All(char.IsAsciiLetter))
        {
            return unknown;
        }

        return Enum.TryParse(raw, true, out TEnum value) && Enum.IsDefined(value) ? value : unknown;
    }
}
