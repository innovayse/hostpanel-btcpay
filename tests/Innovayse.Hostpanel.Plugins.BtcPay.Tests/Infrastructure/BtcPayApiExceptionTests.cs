using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure;

/// <summary>
/// The failure of a BTCPay call: what its message says, what it keeps, and that a kind nobody wrote a message for is
/// refused.
/// </summary>
public sealed class BtcPayApiExceptionTests
{
    /// <summary>
    /// One row per failure kind: the operation, the kind, the HTTP status, the error code and the message that must
    /// come out of them.
    /// </summary>
    private static readonly (BtcPayOperation, BtcPayFailureKind, int, string?, string)[] Cases =
    [
        (BtcPayOperation.GetInvoice, BtcPayFailureKind.Transport, 0, null,
            "BTCPay GetInvoice failed: no usable response."),
        (BtcPayOperation.CreateInvoice, BtcPayFailureKind.Refused, 400, "validation-failed",
            "BTCPay CreateInvoice failed: HTTP 400 validation-failed."),
        (BtcPayOperation.GetInvoice, BtcPayFailureKind.InvoiceNotFound, 404, "invoice-not-found",
            "BTCPay GetInvoice failed: HTTP 404 invoice-not-found."),
        (BtcPayOperation.GetInvoice, BtcPayFailureKind.UnreadableAnswer, 200, null,
            "BTCPay GetInvoice failed: unreadable answer."),
        (BtcPayOperation.CreateInvoice, BtcPayFailureKind.Redirected, 0, null,
            "BTCPay CreateInvoice failed: answered from another address."),
        (BtcPayOperation.GetInvoice, BtcPayFailureKind.RateLimited, 429, "too-many-requests",
            "BTCPay GetInvoice failed: rate limited (HTTP 429) too-many-requests."),
        (BtcPayOperation.CreateInvoice, BtcPayFailureKind.ServerError, 503, null,
            "BTCPay CreateInvoice failed: server error (HTTP 503)."),
    ];

    /// <summary>
    /// Every failure kind builds its message from the operation, the reason, the status and the code, and keeps the
    /// kind, the status and the code for the caller.
    /// </summary>
    [Fact]
    public void Constructor_EveryFailureKind_BuildsItsMessageAndKeepsTheParts()
    {
        foreach (var (operation, kind, status, code, message) in Cases)
        {
            var error = new BtcPayApiException(operation, kind, status, code);

            Assert.Equal(message, error.Message);
            Assert.Equal(kind, error.Kind);
            Assert.Equal(status, error.HttpStatus);
            Assert.Equal(code, error.ErrorCode);
        }
    }

    /// <summary>
    /// The failure has no inner exception, and its text is the message alone, so nothing a transport or JSON fault
    /// quoted can reach a log through <see cref="object.ToString"/>.
    /// </summary>
    [Fact]
    public void ToString_Failure_HoldsOnlyTheNameAndTheMessage()
    {
        var error = new BtcPayApiException(BtcPayOperation.GetInvoice, BtcPayFailureKind.Transport);

        Assert.Null(error.InnerException);
        Assert.Equal(
            "Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions.BtcPayApiException: "
            + "BTCPay GetInvoice failed: no usable response.",
            error.ToString());
    }

    /// <summary>
    /// A failure kind that is not a defined member has no message and is refused instead of being worded as something
    /// else.
    /// </summary>
    [Fact]
    public void Constructor_FailureKindThatIsNotDefined_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BtcPayApiException(BtcPayOperation.GetInvoice, (BtcPayFailureKind)99));
    }
}
