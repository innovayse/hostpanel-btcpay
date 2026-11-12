using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;

/// <summary>
/// A call to BTCPay failed: the server refused it, answered with something unreadable or from another address, did not
/// know the invoice or did not answer. The message names the operation, the kind of failure, the HTTP status and the
/// server's error code, and nothing else: no response body, no credential and no payer data. It keeps no inner
/// exception either, because the text of a transport or JSON fault can quote the address or the body; the kind says
/// what failed.
/// </summary>
internal sealed class BtcPayApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero when there was none.</param>
    /// <param name="errorCode">
    /// BTCPay's error code, or <see langword="null"/> when it gave none or an unusable one.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined member.</exception>
    public BtcPayApiException(
        BtcPayOperation operation, BtcPayFailureKind kind, int httpStatus = 0, string? errorCode = null)
        : base(BuildMessage(operation, kind, httpStatus, errorCode))
    {
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Gets why the call failed.
    /// </summary>
    public BtcPayFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status, or zero when there was none.
    /// </summary>
    public int HttpStatus { get; }

    /// <summary>
    /// Gets BTCPay's error code (for example <c>invoice-not-found</c>), or <see langword="null"/>.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero.</param>
    /// <param name="errorCode">BTCPay's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined member.</exception>
    private static string BuildMessage(
        BtcPayOperation operation, BtcPayFailureKind kind, int httpStatus, string? errorCode)
    {
        var reason = kind switch
        {
            BtcPayFailureKind.Transport => "no usable response",
            BtcPayFailureKind.Refused or BtcPayFailureKind.InvoiceNotFound => $"HTTP {httpStatus}",
            BtcPayFailureKind.UnreadableAnswer => "unreadable answer",
            BtcPayFailureKind.Redirected => "answered from another address",
            BtcPayFailureKind.RateLimited => $"rate limited (HTTP {httpStatus})",
            BtcPayFailureKind.ServerError => $"server error (HTTP {httpStatus})",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The failure kind has no message."),
        };
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        return $"BTCPay {operation} failed: {reason}{code}.";
    }
}
