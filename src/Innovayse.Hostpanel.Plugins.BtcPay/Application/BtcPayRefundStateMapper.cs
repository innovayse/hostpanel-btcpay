using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application;

/// <summary>
/// Turns a refund's pull payment and its payouts into the SDK refund state. Nothing here trusts BTCPay blindly: an
/// amount that cannot be read exactly, or a currency other than the refund's, never counts as paid.
/// </summary>
/// <remarks>
/// The rules, in order:
/// <list type="bullet">
/// <item>The completed payouts, in the refund's currency, add up to at least the refunded amount: <c>Completed</c>.</item>
/// <item>The pull payment is archived, nothing was paid out and no payout is still open: <c>Failed</c>, the payee can no
/// longer claim it.</item>
/// <item>Anything else is <c>Pending</c>, with the claim page while the pull payment is not archived. A pull payment that
/// was archived after a part was paid stays pending, because the host cannot record part of a refund: the merchant
/// settles it in BTCPay and records it in the panel, and a warning is logged.</item>
/// </list>
/// </remarks>
internal static class BtcPayRefundStateMapper
{
    /// <summary>The outcome of one reading: the SDK answer and whether a partial payout needs an operator.</summary>
    /// <param name="Result">The SDK answer.</param>
    /// <param name="NeedsOperator">Whether an archived pull payment was paid out in part only.</param>
    internal sealed record Reading(PaymentRefundResult Result, bool NeedsOperator);

    /// <summary>Maps a pull payment and its payouts.</summary>
    /// <param name="pullPayment">The pull payment, whose id is the gateway reference.</param>
    /// <param name="payouts">Its payouts, cancelled ones included.</param>
    /// <param name="amountMinor">The refunded amount in minor units of <paramref name="currency"/>.</param>
    /// <param name="currency">The refund currency.</param>
    /// <param name="serverAddress">The configured server address; the claim page must be on it.</param>
    /// <returns>The reading.</returns>
    public static Reading Map(
        BtcPayPullPayment pullPayment,
        IReadOnlyList<BtcPayPayout> payouts,
        long amountMinor,
        BtcPayCurrency currency,
        string serverAddress)
    {
        ArgumentNullException.ThrowIfNull(pullPayment);
        ArgumentNullException.ThrowIfNull(payouts);
        ArgumentNullException.ThrowIfNull(currency);
        var reference = pullPayment.Id
            ?? throw new ArgumentException("The pull payment has no id.", nameof(pullPayment));

        var paidMinor = 0L;
        var open = false;
        foreach (var payout in payouts)
        {
            if (payout.State == BtcPayPayoutStates.Completed)
            {
                paidMinor += PaidMinor(payout, currency);
            }
            else if (payout.State != BtcPayPayoutStates.Cancelled)
            {
                open = true;
            }
        }

        if (paidMinor >= amountMinor)
        {
            return new Reading(PaymentRefundResult.Completed(reference), NeedsOperator: false);
        }

        var archived = pullPayment.Archived == true;
        if (archived && !open && paidMinor == 0)
        {
            return new Reading(PaymentRefundResult.Failed(reference), NeedsOperator: false);
        }

        var claim = archived ? null : ClaimPage(pullPayment.ViewLink, serverAddress);
        return new Reading(PaymentRefundResult.Pending(reference, claim), NeedsOperator: archived && !open);
    }

    /// <summary>Reads what a completed payout paid, in minor units of the refund currency; anything unreadable is zero.</summary>
    /// <param name="payout">The payout.</param>
    /// <param name="currency">The refund currency.</param>
    /// <returns>The amount, or zero.</returns>
    private static long PaidMinor(BtcPayPayout payout, BtcPayCurrency currency)
    {
        if (!string.Equals(payout.OriginalCurrency, currency.Alpha, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(payout.OriginalAmount))
        {
            return 0;
        }

        try
        {
            return Math.Max(0, PluginMoney.ToMinorUnits(payout.OriginalAmount, currency.Alpha));
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The claim page, only when it is an HTTPS page on the configured server's host and port and the SDK accepts it;
    /// otherwise <see langword="null"/>, so a page BTCPay names elsewhere is never shown to the payee.
    /// </summary>
    /// <param name="viewLink">The link BTCPay wrote.</param>
    /// <param name="serverAddress">The configured server address.</param>
    /// <returns>The link, or <see langword="null"/>.</returns>
    internal static Uri? ClaimPage(string? viewLink, string serverAddress)
    {
        if (!Uri.TryCreate(viewLink, UriKind.Absolute, out var link)
            || !Uri.TryCreate(serverAddress, UriKind.Absolute, out var server)
            || !string.Equals(link.Host, server.Host, StringComparison.OrdinalIgnoreCase)
            || link.Port != server.Port
            || !PaymentRefundResult.IsAcceptableClaimUrl(link))
        {
            return null;
        }

        return link;
    }
}
