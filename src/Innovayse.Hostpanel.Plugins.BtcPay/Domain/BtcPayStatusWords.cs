using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Reads BTCPay's status words into this plugin's enums. The Greenfield API writes each word in exact PascalCase, such
/// as <c>PaidPartial</c>, so a word counts only when it equals a listed one character for character: a different case,
/// a padded word, a number or a list is not a status this plugin knows.
/// </summary>
internal static class BtcPayStatusWords
{
    /// <summary>
    /// Every invoice status word BTCPay documents, compared ordinally.
    /// </summary>
    private static readonly Dictionary<string, BtcPayInvoiceStatus> InvoiceStatuses = new(StringComparer.Ordinal)
    {
        ["New"] = BtcPayInvoiceStatus.New,
        ["Processing"] = BtcPayInvoiceStatus.Processing,
        ["Expired"] = BtcPayInvoiceStatus.Expired,
        ["Invalid"] = BtcPayInvoiceStatus.Invalid,
        ["Settled"] = BtcPayInvoiceStatus.Settled,
    };

    /// <summary>
    /// Every additional status word BTCPay documents, compared ordinally.
    /// </summary>
    private static readonly Dictionary<string, BtcPayAdditionalStatus> AdditionalStatuses = new(StringComparer.Ordinal)
    {
        ["None"] = BtcPayAdditionalStatus.None,
        ["PaidLate"] = BtcPayAdditionalStatus.PaidLate,
        ["PaidPartial"] = BtcPayAdditionalStatus.PaidPartial,
        ["Marked"] = BtcPayAdditionalStatus.Marked,
        ["Invalid"] = BtcPayAdditionalStatus.Invalid,
        ["PaidOver"] = BtcPayAdditionalStatus.PaidOver,
    };

    /// <summary>
    /// Reads the <c>status</c> word of an invoice.
    /// </summary>
    /// <param name="word">The word as BTCPay sent it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The member that names the word, or <see cref="BtcPayInvoiceStatus.Unknown"/> for anything else, so a status
    /// BTCPay adds later never throws and never counts as a success.
    /// </returns>
    public static BtcPayInvoiceStatus ReadInvoiceStatus(string? word)
    {
        if (word is not null && InvoiceStatuses.TryGetValue(word, out var status))
        {
            return status;
        }

        return BtcPayInvoiceStatus.Unknown;
    }

    /// <summary>
    /// Reads the <c>additionalStatus</c> word of an invoice.
    /// </summary>
    /// <param name="word">The word as BTCPay sent it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The member that names the word, or <see cref="BtcPayAdditionalStatus.Unknown"/> for anything else, so a word
    /// BTCPay adds later is never trusted as a payment.
    /// </returns>
    public static BtcPayAdditionalStatus ReadAdditionalStatus(string? word)
    {
        if (word is not null && AdditionalStatuses.TryGetValue(word, out var status))
        {
            return status;
        }

        return BtcPayAdditionalStatus.Unknown;
    }
}
