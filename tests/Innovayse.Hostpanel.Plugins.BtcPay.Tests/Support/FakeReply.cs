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
internal sealed record FakeReply(HttpStatusCode Status, string Body, Exception? Throws = null, Uri? From = null);
