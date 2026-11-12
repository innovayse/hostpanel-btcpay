using System.Net;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

/// <summary>
/// One canned answer of the fake BTCPay Server.
/// </summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The body to answer.</param>
/// <param name="Throws">
/// An exception to throw instead of answering, standing for a broken connection or a timeout; <see langword="null"/> to
/// answer.
/// </param>
/// <param name="From">
/// The address the answer finally comes from, as after a redirect; <see langword="null"/> for the address the request
/// was sent to.
/// </param>
/// <param name="Content">
/// A body to answer with instead of one made from <paramref name="Body"/>, such as one that records how much of it was
/// read; <see langword="null"/> to answer with <paramref name="Body"/>.
/// </param>
/// <param name="Interruption">
/// Work to wait for before answering, given the token of the call, such as a wait that only the timeout ends;
/// <see langword="null"/> to answer at once.
/// </param>
internal sealed record FakeReply(
    HttpStatusCode Status,
    string Body,
    Exception? Throws = null,
    Uri? From = null,
    HttpContent? Content = null,
    Func<CancellationToken, Task>? Interruption = null);
