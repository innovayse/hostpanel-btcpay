using System.Net;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;
using Microsoft.Extensions.Logging;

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
    /// The fake server the client talks to.
    /// </summary>
    private readonly FakeHttpMessageHandler _handler = new();

    /// <summary>
    /// The logger the client writes to, which keeps every entry for assertions.
    /// </summary>
    private readonly CapturingLogger<BtcPayApiClient> _logger = new();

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
        _client = new BtcPayApiClient(new HttpClient(_handler), options, _logger);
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
    /// A broken connection is a transport failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_BrokenConnection_IsATransportFailure()
    {
        _handler.Fail(HttpMethod.Get, BtcPaySamples.InvoicePath, new HttpRequestException("connection reset"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice could not reach the server: HttpRequestException", warning.Message);
    }

    /// <summary>
    /// A timeout the caller did not ask for is a transport failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_TimeoutTheCallerDidNotAskFor_IsATransportFailure()
    {
        _handler.Fail(HttpMethod.Get, BtcPaySamples.InvoicePath, new TaskCanceledException("timed out"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice timed out", warning.Message);
    }

    /// <summary>
    /// An answer that finally comes from another scheme, host or port than the configured server, because the request
    /// was redirected, is refused without being read, and the address it came from is neither reported nor logged.
    /// </summary>
    /// <param name="finalAddress">The address the answer comes from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://internal.example.net/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    [InlineData("https://pay.example.com:8443/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    [InlineData("http://pay.example.com/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123")]
    public async Task GetInvoiceAsync_AnswerFromAnotherAddress_IsRefusedWithoutBeingRead(string finalAddress)
    {
        _handler.ReplyFrom(
            HttpMethod.Get, BtcPaySamples.InvoicePath, new Uri(finalAddress), HttpStatusCode.OK,
            BtcPaySamples.Invoice("Settled"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Redirected, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        Assert.Equal("BTCPay GetInvoice failed: answered from another address.", error.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("BTCPay GetInvoice was answered from another address, so the answer was dropped", warning.Message);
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
    /// A success answer one byte over the size limit is not read to the end: it is unreadable, the status is kept and
    /// the log line says why.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_AnswerOverTheSizeLimit_IsUnreadable()
    {
        var body = BtcPaySamples.Invoice("New").PadRight(BtcPayApiClient.MaxResponseBytes + 1);
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, body);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(200, error.HttpStatus);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            $"BTCPay GetInvoice answered with more than {BtcPayApiClient.MaxResponseBytes} bytes", warning.Message);
    }

    /// <summary>
    /// A failure answer over the size limit is not read either: it is unreadable and carries the failure status, and
    /// the error code in it is never looked at.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetInvoiceAsync_FailureAnswerOverTheSizeLimit_IsUnreadableWithTheStatus()
    {
        var body = BtcPaySamples.Error("invoice-not-found").PadRight(BtcPayApiClient.MaxResponseBytes + 1);
        _handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound, body);

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => _client.GetInvoiceAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(404, error.HttpStatus);
        Assert.Null(error.ErrorCode);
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
}
