using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The name a refund's pull payment is created with. It carries the host's refund id, so a retry of the same refund
/// finds the pull payment the first attempt created instead of creating a second one: the Greenfield refund call has no
/// idempotency key of its own. The name is shown to the payee, so it holds nothing but the word and the id.
/// </summary>
internal static class BtcPayRefundNames
{
    /// <summary>The text before the refund id.</summary>
    private const string Prefix = "Refund ";

    /// <summary>The longest refund id the SDK allows.</summary>
    private const int MaxRefundIdLength = 64;

    /// <summary>The first printable ASCII character after the space.</summary>
    private const char FirstAllowed = '!';

    /// <summary>The last printable ASCII character.</summary>
    private const char LastAllowed = '~';

    /// <summary>Builds the name of the pull payment of a refund.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentException">The refund id is not opaque ASCII of at most 64 characters.</exception>
    public static string For(string refundId)
    {
        if (!IsRefundId(refundId))
        {
            throw new ArgumentException("The refund id is not opaque ASCII of at most 64 characters.", nameof(refundId));
        }

        return Prefix + refundId;
    }

    /// <summary>Whether a refund id may be written into a name: printable ASCII without spaces, at most 64 characters.</summary>
    /// <param name="refundId">The refund id.</param>
    /// <returns><see langword="true"/> when it may.</returns>
    public static bool IsRefundId([NotNullWhen(true)] string? refundId)
    {
        return !string.IsNullOrEmpty(refundId)
            && refundId.Length <= MaxRefundIdLength
            && refundId.All(c => c is >= FirstAllowed and <= LastAllowed);
    }
}
