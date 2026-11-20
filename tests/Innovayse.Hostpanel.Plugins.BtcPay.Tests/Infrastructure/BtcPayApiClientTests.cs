using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure;

/// <summary>
/// The HTTP client: how a call is authorised, how answers are read, and what a failure reveals.
/// </summary>
public sealed class BtcPayApiClientTests
{
    /// <summary>
    /// The API key every client in these tests uses; tests assert it never leaks.
    /// </summary>
    private const string ApiKey = "client-key-TEST-VALUE-0123456789";

    /// <summary>
    /// The size of an answer body whose content does not matter, in bytes.
    /// </summary>
    private const int SmallBodyBytes = 1_024;

    /// <summary>
    /// The fake server the client talks to.
    /// </summary>
    private readonly FakeHttpMessageHandler _handler = new();

    /// <summary>
    /// The logger the client writes to, which keeps every entry for assertions.
    /// </summary>
    private readonly CapturingLogger<BtcPayApiClient> _logger = new();

    /// <summary>
    /// The clock the request timeout of the client runs on; a test moves it instead of waiting.
    /// </summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// The client under test.
    /// </summary>
    private readonly BtcPayApiClient _client;

    /// <summary>
    /// Builds the client against the fake server; xUnit makes a new instance for every test.
    /// </summary>
    public BtcPayApiClientTests()
    {
        var options = new BtcPayClientOptions(BtcPaySamples.ServerUrl, BtcPaySamples.StoreId, ApiKey);
        _client = new BtcPayApiClient(new HttpClient(_handler), options, _logger, _time);
    }

    /// <summary>
    /// A read is authorised with the token scheme, asks for JSON and sends no body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_Call_SendsTheTokenHeaderAndNoBody()
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, BtcPaySamples.Invoice("New"));

        var invoice = await _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        var request = Assert.Single(_handler.Requests);
        Assert.Equal("token " + ApiKey, request.Headers["Authorization"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.Equal(string.Empty, request.Body);
        Assert.Equal(BtcPaySamples.InvoiceId, invoice.Id);
        Assert.Equal("New", invoice.Status);
        Assert.Equal("10.50", invoice.Amount);
        Assert.Equal("USD", invoice.Currency);
        Assert.Equal(BtcPaySamples.CheckoutLink, invoice.CheckoutLink);
    }

    /// <summary>
    /// A price written as a JSON number keeps its digits exactly as written, trailing zero included.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_PriceAsJsonNumber_KeepsTheWrittenDigits()
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK,
            "{\"id\":\"InvoiceAbc123\",\"status\":\"Settled\",\"amount\":10.50}");

        var invoice = await _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        Assert.Equal("10.50", invoice.Amount);
    }

    /// <summary>
    /// A 404 with the invoice-not-found code is an unknown invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_NotFoundWithInvoiceCode_IsInvoiceNotFound()
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound,
            BtcPaySamples.Error("invoice-not-found"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.InvoiceNotFound, error.Kind);
        Assert.Equal("invoice-not-found", error.ErrorCode);
    }

    /// <summary>
    /// A 404 with any other code, or with no readable code, is a refusal and never an unknown invoice.
    /// </summary>
    /// <param name="body">The 404 body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"code\":\"store-not-found\",\"message\":\"x\"}")]
    [InlineData("<html>not found</html>")]
    [InlineData("")]
    [InlineData("[{\"path\":\"id\",\"message\":\"x\"}]")]
    public async Task GetInvoiceAsync_NotFoundWithAnotherCode_IsRefused(string body)
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound, body);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Refused, error.Kind);
        Assert.Equal(404, error.HttpStatus);
    }

    /// <summary>
    /// A failure status is sorted into its kind: 429 is a limit, 500 and above are a fault of the server, and any other
    /// status is a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <param name="kind">The name of the failure kind the status must give.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(400, "Refused")]
    [InlineData(401, "Refused")]
    [InlineData(403, "Refused")]
    [InlineData(408, "Refused")]
    [InlineData(429, "RateLimited")]
    [InlineData(500, "ServerError")]
    [InlineData(502, "ServerError")]
    [InlineData(503, "ServerError")]
    [InlineData(504, "ServerError")]
    public async Task GetInvoiceAsync_FailureStatus_IsSortedIntoItsKind(int status, string kind)
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, (HttpStatusCode)status, BtcPaySamples.Error("some-error"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(Enum.Parse<BtcPayFailureKind>(kind), error.Kind);
        Assert.Equal(status, error.HttpStatus);
        Assert.Equal("some-error", error.ErrorCode);
    }

    /// <summary>
    /// An error code that does not have the shape of one is dropped, so free text from the server reaches neither the
    /// message nor the log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_ErrorCodeOfUnusualShape_IsDropped()
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.BadRequest,
            BtcPaySamples.Error("<script>alert(1)</script>"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Null(error.ErrorCode);
        Assert.DoesNotContain("script", error.Message, StringComparison.Ordinal);
        Assert.All(_logger.Entries, e => Assert.DoesNotContain("script", e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A failure never puts the key or the body into the message or the log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_Failure_RevealsNeitherTheKeyNorTheBody()
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.Forbidden,
            BtcPaySamples.Error("missing-permission", "echo " + ApiKey + " body-marker"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(403, error.HttpStatus);
        Assert.Equal("missing-permission", error.ErrorCode);
        Assert.DoesNotContain(ApiKey, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("body-marker", error.Message, StringComparison.Ordinal);
        var failure = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, failure.Level);
        Assert.Equal("BTCPay GetInvoice answered HTTP 403 missing-permission", failure.Message);
        Assert.DoesNotContain(ApiKey, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("body-marker", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer that is not a JSON invoice, is JSON null or has a price of another JSON type is unreadable.
    /// </summary>
    /// <param name="body">The success body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("<html>maintenance</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"id\":\"InvoiceAbc123\",\"amount\":true}")]
    public async Task GetInvoiceAsync_AnswerThatIsNotAnInvoice_IsUnreadable(string body)
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, body);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
    }

    /// <summary>
    /// A body that is not valid JSON is unreadable, and the parse fault is neither kept as an inner exception nor
    /// quoted by the text of the failure, because it can repeat the body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_BodyThatIsNotJson_KeepsNoParseFaultOrBodyText()
    {
        _handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, "{\"id\":\"body-secret\",\"amount\":");

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("body-secret", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A broken connection is a transport failure, and the fault of the connection is neither kept as an inner
    /// exception nor quoted by the text of the failure, because it can repeat the address or a credential.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_BrokenConnection_IsATransportFailureWithoutTheFaultDetail()
    {
        _handler.Fail(HttpMethod.Get, BtcPaySamples.InvoicePath, new HttpRequestException("secret-detail " + ApiKey));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("secret-detail", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice failed: Transport", warning.Message);
    }

    /// <summary>
    /// A call that gets no answer for thirty seconds on the client's clock is a transport failure, and the cancellation
    /// that ended it is not kept as an inner exception.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_NoAnswerForThirtySeconds_IsATransportFailure()
    {
        _handler.Stall(HttpMethod.Get, BtcPaySamples.InvoicePath);
        var pending = _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(30));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(() => pending);
        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice failed: TimedOut", warning.Message);
    }

    /// <summary>
    /// A call that has waited twenty-nine seconds on the client's clock is still running, and one more second ends it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_NoAnswerYetBeforeThirtySeconds_KeepsWaiting()
    {
        _handler.Stall(HttpMethod.Get, BtcPaySamples.InvoicePath);
        var pending = _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(29));

        Assert.False(pending.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));
        var error = await Assert.ThrowsAsync<BtcPayApiException>(() => pending);
        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
    }

    /// <summary>
    /// An answer that finally comes from another scheme, host or port than the configured server, because the request
    /// was redirected, is refused with none of its body read, and the address it came from is neither reported nor
    /// logged.
    /// </summary>
    /// <param name="finalAddress">The address the answer comes from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://internal.example.net/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    [InlineData("https://pay.example.com:8443/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    [InlineData("http://pay.example.com/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    public async Task GetInvoiceAsync_AnswerFromAnotherAddress_IsRefusedWithoutBeingRead(string finalAddress)
    {
        var content = new TrackedContent(SmallBodyBytes, announcesLength: true);
        _handler.ReplyWithContent(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, content, new Uri(finalAddress));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Redirected, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        Assert.Equal("BTCPay GetInvoice failed: answered from another address.", error.Message);
        Assert.Equal(0, content.BytesRead);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice failed: UnexpectedHost", warning.Message);
    }

    /// <summary>
    /// The client the host gives the plugin does not follow a redirect, so a 3xx answer reaches the plugin as it is and
    /// the API key is never sent on to the address it names. The shared contract check proves it for a client built the
    /// way the host builds one.
    /// </summary>
    /// <returns>A task that completes when the check has passed.</returns>
    [Fact]
    public async Task Client_TheHostsHttpClient_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }),
            CancellationToken.None);
    }

    /// <summary>
    /// A redirect inside the configured server, to another path of the same scheme, host and port, is followed and the
    /// answer is read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_AnswerFromAnotherPathOfTheSameServer_IsRead()
    {
        _handler.ReplyFrom(
            HttpMethod.Get, BtcPaySamples.InvoicePath, new Uri(BtcPaySamples.ServerUrl + "/moved/invoice"),
            HttpStatusCode.OK, BtcPaySamples.Invoice("New"));

        var invoice = await _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        Assert.Equal("New", invoice.Status);
        Assert.Empty(_logger.Entries);
    }

    /// <summary>
    /// An answer of exactly the size limit is read in full.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_AnswerAtTheSizeLimit_IsRead()
    {
        var body = BtcPaySamples.Invoice("New").PadRight(BtcPayApiClient.MaxResponseBytes);
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, body);

        var invoice = await _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        Assert.Equal("New", invoice.Status);
    }

    /// <summary>
    /// A success answer that announces one byte over the size limit is refused with none of its body read: it is
    /// unreadable, the status is kept and the log line says why.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_AnnouncedAnswerOverTheSizeLimit_IsUnreadableWithoutBeingRead()
    {
        var content = new TrackedContent(BtcPayApiClient.MaxResponseBytes + 1, announcesLength: true);
        _handler.ReplyWithContent(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, content);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(200, error.HttpStatus);
        Assert.Equal(0, content.BytesRead);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            $"BTCPay GetInvoice answered with more than {BtcPayApiClient.MaxResponseBytes} bytes", warning.Message);
    }

    /// <summary>
    /// A success answer that does not announce its length and runs past the size limit is not read to the end: the
    /// read stops soon after the limit, and the answer is unreadable with the same log line.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_UnannouncedAnswerOverTheSizeLimit_IsUnreadableAndNotReadToTheEnd()
    {
        var content = new TrackedContent(BtcPayApiClient.MaxResponseBytes * 4, announcesLength: false);
        _handler.ReplyWithContent(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, content);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(200, error.HttpStatus);
        Assert.InRange<long>(content.BytesRead, BtcPayApiClient.MaxResponseBytes, content.Length / 2);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            $"BTCPay GetInvoice answered with more than {BtcPayApiClient.MaxResponseBytes} bytes", warning.Message);
    }

    /// <summary>
    /// A failure answer that announces more than the size limit is refused with none of its body read: it is unreadable
    /// and carries the failure status, and no error code is taken from it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_AnnouncedFailureAnswerOverTheSizeLimit_IsUnreadableWithTheStatus()
    {
        var content = new TrackedContent(BtcPayApiClient.MaxResponseBytes + 1, announcesLength: true);
        _handler.ReplyWithContent(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound, content);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(404, error.HttpStatus);
        Assert.Null(error.ErrorCode);
        Assert.Equal(0, content.BytesRead);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation and is not turned into a failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_CallerCancels_StaysACancellation()
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, BtcPaySamples.Invoice("New"));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, cancellation.Token));
    }

    /// <summary>
    /// The invoices of an order number are read from the invoices path with the order number in the query, and every
    /// invoice of the list is mapped.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindInvoicesAsync_Call_ReadsTheListFromTheQueryOfTheInvoicesPath()
    {
        _handler.Reply(
            HttpMethod.Get,
            BtcPaySamples.InvoicesPath,
            HttpStatusCode.OK,
            "[" + BtcPaySamples.Invoice("New") + "," + BtcPaySamples.Invoice("Expired", id: "Other") + "]");

        var invoices = await _client.FindInvoicesAsync("ORD-1", CancellationToken.None);

        var request = Assert.Single(_handler.Requests);
        Assert.Equal(BtcPaySamples.InvoicesPath, request.Path);
        Assert.Equal("?orderId=ORD-1&take=10", request.Query);
        Assert.Equal("token " + ApiKey, request.Headers["Authorization"]);
        Assert.Equal(new[] { BtcPaySamples.InvoiceId, "Other" }, invoices.Select(invoice => invoice.Id).ToArray());
    }

    /// <summary>
    /// An empty list is no invoice, and a JSON null inside the list is dropped.
    /// </summary>
    /// <param name="body">The list.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("[]")]
    [InlineData("[null]")]
    public async Task FindInvoicesAsync_EmptyList_IsNoInvoice(string body)
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, body);

        var invoices = await _client.FindInvoicesAsync("ORD-1", CancellationToken.None);

        Assert.Empty(invoices);
    }

    /// <summary>
    /// An answer that is not a list is unreadable and keeps no body text.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"not\":\"a list\"}")]
    [InlineData("<html>secret-body-text</html>")]
    [InlineData("null")]
    public async Task FindInvoicesAsync_AnswerThatIsNotAList_IsUnreadable(string body)
    {
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, body);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.FindInvoicesAsync("ORD-1", CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.DoesNotContain("secret-body-text", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The key is checked with a read of the key that makes the call, and a rejection is a typed refusal.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKeyAsync_RejectedKey_RaisesARefusal()
    {
        _handler.Reply(
            HttpMethod.Get,
            "/api/v1/api-keys/current",
            HttpStatusCode.Unauthorized,
            BtcPaySamples.Error("unauthorized"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(() => _client.CheckApiKeyAsync(CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Refused, error.Kind);
        Assert.Equal(401, error.HttpStatus);
        Assert.Equal("token " + ApiKey, Assert.Single(_handler.Requests).Headers["Authorization"]);
    }

    /// <summary>
    /// A key that is accepted passes the check without a result.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKeyAsync_AcceptedKey_Completes()
    {
        _handler.Reply(HttpMethod.Get, "/api/v1/api-keys/current", HttpStatusCode.OK, "{}");

        await _client.CheckApiKeyAsync(CancellationToken.None);

        Assert.Single(_handler.Requests);
    }

    /// <summary>
    /// Only the payment methods that are not switched off are counted, and a method with no switch counts as enabled.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CountEnabledPaymentMethodsAsync_List_CountsTheEnabledOnes()
    {
        var path = "/api/v1/stores/" + BtcPaySamples.StoreId + "/payment-methods";
        _handler.Reply(
            HttpMethod.Get, path, HttpStatusCode.OK, "[{\"enabled\":true},{\"enabled\":false},{},{\"enabled\":true}]");

        var count = await _client.CountEnabledPaymentMethodsAsync(CancellationToken.None);

        Assert.Equal(3, count);
        Assert.Equal("?onlyEnabled=true", Assert.Single(_handler.Requests).Query);
    }
}
