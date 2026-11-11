namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// Why a call to BTCPay failed, so a caller can tell an unknown invoice from a refusal, a limit, a fault of the server,
/// an outage, an unreadable answer and an answer from somewhere else. Values start at 1.
/// </summary>
internal enum BtcPayFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout or a broken connection.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// BTCPay answered with a failure status other than a limit or a fault of the server.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// BTCPay answered that it does not know the invoice, so the call can never succeed as asked.
    /// </summary>
    InvoiceNotFound = 3,

    /// <summary>
    /// The answer is not what the call promises: not the JSON of an invoice, or longer than the plugin reads.
    /// </summary>
    UnreadableAnswer = 4,

    /// <summary>
    /// The answer came from another address than the configured server, because the request was redirected, so it is
    /// not read.
    /// </summary>
    Redirected = 5,

    /// <summary>
    /// BTCPay answered that too many calls were made (HTTP 429), so the same call can succeed later.
    /// </summary>
    RateLimited = 6,

    /// <summary>
    /// BTCPay answered with a fault of its own (HTTP 500 or above), so the same call can succeed later.
    /// </summary>
    ServerError = 7,
}
