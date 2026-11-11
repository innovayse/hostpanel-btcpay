using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The conversion between the host's integer minor units and BTCPay's decimal amount text, exact in both directions:
/// no rounding, no floating point and no overflow. BTCPay writes an amount as decimal text of the invoice currency
/// (<c>"10.50"</c> for 10.50 US dollars, <c>"1500"</c> for 1500 yen). It lives here so no other place formats or parses
/// one.
/// </summary>
internal static class BtcPayAmounts
{
    /// <summary>
    /// The most decimal digits a minor unit may have; no ISO 4217 currency has more than four.
    /// </summary>
    public const int MaxExponent = 4;

    /// <summary>
    /// The character that separates the whole part of an amount from its decimals.
    /// </summary>
    private const char DecimalPoint = '.';

    /// <summary>
    /// The digit that pads and that trailing decimals may be made of without changing the value.
    /// </summary>
    private const char Zero = '0';

    /// <summary>
    /// Writes an amount in minor units as the decimal text BTCPay expects.
    /// </summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <param name="exponent">How many decimal digits the currency's minor unit has.</param>
    /// <returns>The decimal text with exactly <paramref name="exponent"/> decimals, for example <c>10.50</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="amountMinor"/> is zero or negative, or <paramref name="exponent"/> is outside 0 to
    /// <see cref="MaxExponent"/>.
    /// </exception>
    public static string ToText(long amountMinor, int exponent)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "An amount must be positive.");
        }

        CheckExponent(exponent);

        var digits = amountMinor.ToString(CultureInfo.InvariantCulture).PadLeft(exponent + 1, Zero);
        if (exponent == 0)
        {
            return digits;
        }

        var whole = digits[..^exponent];
        var fraction = digits[^exponent..];
        return whole + DecimalPoint + fraction;
    }

    /// <summary>
    /// Reads BTCPay's decimal amount text back into minor units. The text must be plain digits with at most one decimal
    /// point, and its value must fit the currency's minor unit exactly: a value that would need rounding, a sign, an
    /// exponent, a thousands separator, a missing whole part or a number too large for a 64 bit integer is refused.
    /// </summary>
    /// <param name="text">The amount as BTCPay wrote it; may be <see langword="null"/>.</param>
    /// <param name="exponent">How many decimal digits the currency's minor unit has.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when the text is not exactly representable.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="exponent"/> is outside 0 to <see cref="MaxExponent"/>.
    /// </exception>
    public static long? ToMinor(string? text, int exponent)
    {
        CheckExponent(exponent);
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var point = text.IndexOf(DecimalPoint);
        var whole = point < 0 ? text : text[..point];
        var fraction = point < 0 ? string.Empty : text[(point + 1)..];
        var shapeIsValid = whole.Length > 0
            && whole.All(char.IsAsciiDigit)
            && fraction.All(char.IsAsciiDigit)
            && (point < 0 || fraction.Length > 0);
        if (!shapeIsValid)
        {
            return null;
        }

        // Zeros after the last significant decimal carry no value, so 10.500 is the same amount as 10.50.
        fraction = fraction.TrimEnd(Zero);
        if (fraction.Length > exponent)
        {
            return null;
        }

        var digits = whole + fraction.PadRight(exponent, Zero);
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ? minor : null;
    }

    /// <summary>
    /// Refuses an exponent no currency has.
    /// </summary>
    /// <param name="exponent">The number of decimal digits of the minor unit.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="exponent"/> is outside 0 to <see cref="MaxExponent"/>.
    /// </exception>
    private static void CheckExponent(int exponent)
    {
        if (exponent is < 0 or > MaxExponent)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exponent), exponent, "A minor unit has 0 to 4 decimal digits.");
        }
    }
}
