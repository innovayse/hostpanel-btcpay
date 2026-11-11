namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// Why a call to BTCPay failed, so a caller can tell an unknown invoice from a refusal, an outage and an unreadable
/// answer. Values start at 1.
/// </summary>
internal enum BtcPayFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout or a broken connection.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// BTCPay answered with a failure status.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// BTCPay answered that it does not know the invoice, so the call can never succeed as asked.
    /// </summary>
    InvoiceNotFound = 3,

    /// <summary>
    /// BTCPay answered with success, but the answer is not the JSON the call promises.
    /// </summary>
    UnreadableAnswer = 4,
}
