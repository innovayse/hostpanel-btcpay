using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Greenfield invoices API of the merchant's BTCPay Server. It turns every failure into a
/// <see cref="BtcPayApiException"/> and never logs or reports the API key or a response body.
/// </summary>
internal sealed class BtcPayApiClient : IBtcPayApi
{
    /// <summary>
    /// The most bytes of one answer the client reads, 256 KiB. An invoice is a few kilobytes, so a longer answer is not
    /// the one the call promises, for a success and a failure alike. An answer that announces more is refused without a
    /// byte of it being read; one that does not announce its length is dropped as soon as it passes the limit.
    /// </summary>
    public const int MaxResponseBytes = 262_144;

    /// <summary>
    /// The media type of every request body and of the answer this plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The authorization scheme of the API key: <c>Authorization: token &lt;key&gt;</c>.
    /// </summary>
    private const string TokenScheme = "token";

    /// <summary>
    /// The size of one read from the answer stream, in bytes.
    /// </summary>
    private const int ReadChunkBytes = 8_192;

    /// <summary>
    /// The longest one call may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP client used for every call.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The server, the store and the API key.
    /// </summary>
    private readonly BtcPayClientOptions _options;

    /// <summary>
    /// Structured logger; the key and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The clock the request timeout runs on, so a test can drive it.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The server, the store and the API key.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the request timeout runs on.</param>
    public BtcPayApiClient(HttpClient http, BtcPayClientOptions options, ILogger logger, TimeProvider time)
    {
        _http = http;
        _options = options;
        _logger = logger;
        _time = time;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    public async Task<BtcPayInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction, BtcPayCurrency currency, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(BtcPayInvoiceDraftWire.From(instruction, currency));
        var path = BtcPayEndpoints.Invoices(_options.StoreId);
        var text = await SendAsync(HttpMethod.Post, path, BtcPayOperation.CreateInvoice, body, ct);
        return ReadInvoice(text, BtcPayOperation.CreateInvoice);
    }

    /// <inheritdoc/>
    /// <exception cref="BtcPayApiException">
    /// BTCPay refused the call, did not know the invoice or could not be reached.
    /// </exception>
    public async Task<BtcPayInvoice> GetInvoiceAsync(string invoiceId, CancellationToken ct)
    {
        var path = BtcPayEndpoints.Invoice(_options.StoreId, invoiceId);
        var text = await SendAsync(HttpMethod.Get, path, BtcPayOperation.GetInvoice, null, ct);
        return ReadInvoice(text, BtcPayOperation.GetInvoice);
    }

    /// <summary>
    /// Tells whether an answer came from the address the request was sent to. The shared HTTP client follows redirects,
    /// so a public server could send the call on to an address inside the host's own network; the final scheme, host
    /// and port must still be the configured server's.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="address">The address the request was sent to.</param>
    /// <returns><see langword="true"/> when the answer was produced by the same scheme, host and port.</returns>
    private static bool StaysOnServer(HttpResponseMessage response, Uri address)
    {
        return response.RequestMessage?.RequestUri is { IsAbsoluteUri: true } final
            && final.Scheme == address.Scheme
            && string.Equals(final.Host, address.Host, StringComparison.OrdinalIgnoreCase)
            && final.Port == address.Port;
    }

    /// <summary>
    /// Reads the body of an answer as UTF-8 text, but never more than <see cref="MaxResponseBytes"/> bytes. The answer
    /// arrives with its headers read only (see <see cref="SendAsync"/>), so the body is still on the wire when this
    /// starts: a body that announces more than the limit is refused with none of it read.
    /// </summary>
    /// <param name="content">The body of the answer.</param>
    /// <param name="ct">Cancellation token, including the timeout of the call.</param>
    /// <returns>The text, or <see langword="null"/> when the body is longer than the limit.</returns>
    private static async Task<string?> ReadCappedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// Reads the error code of a failure body.
    /// </summary>
    /// <param name="text">The response body text.</param>
    /// <returns>
    /// The code when the body is an object holding one of the right shape, otherwise <see langword="null"/>.
    /// </returns>
    private static string? ReadErrorCode(string text)
    {
        try
        {
            return BtcPayErrorCodes.Normalize(JsonSerializer.Deserialize<BtcPayErrorWire>(text)?.Code);
        }
        catch (JsonException)
        {
            // An HTML page, a validation list or an empty body: the status alone is reported.
            return null;
        }
    }

    /// <summary>
    /// Reads a success body into the invoice it carries.
    /// </summary>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The invoice.</returns>
    /// <exception cref="BtcPayApiException">The body is not the JSON the call promises.</exception>
    private static BtcPayInvoice ReadInvoice(string text, BtcPayOperation operation)
    {
        try
        {
            var wire = JsonSerializer.Deserialize<BtcPayInvoiceWire>(text)
                ?? throw new BtcPayApiException(operation, BtcPayFailureKind.UnreadableAnswer);
            return wire.ToDomain();
        }
        catch (JsonException)
        {
            // The fault is dropped, not chained: its text can quote the body.
            throw new BtcPayApiException(operation, BtcPayFailureKind.UnreadableAnswer);
        }
    }

    /// <summary>
    /// Sends an authorised call and returns the body of a success answer.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the server address.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="BtcPayApiException">
    /// BTCPay answered with a failure status, from another address or with too long a body, or could not be reached in
    /// time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, BtcPayOperation operation, string? jsonBody, CancellationToken ct)
    {
        var address = new Uri(_options.ServerAddress + path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(TokenScheme, _options.ApiKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timer = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timer.Token);
        try
        {
            // The headers only: with the default the client reads the whole body into memory before it returns, which
            // would make the limit on the body below no limit at all.
            using var response = await _http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!StaysOnServer(response, address))
            {
                _logger.LogWarning(
                    "BTCPay {Operation} was answered from another address, so the answer was dropped", operation);
                throw new BtcPayApiException(operation, BtcPayFailureKind.Redirected);
            }

            var text = await ReadCappedAsync(response.Content, linked.Token);
            if (text is null)
            {
                _logger.LogWarning(
                    "BTCPay {Operation} answered with more than {MaxBytes} bytes", operation, MaxResponseBytes);
                throw new BtcPayApiException(operation, BtcPayFailureKind.UnreadableAnswer, (int)response.StatusCode);
            }

            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("BTCPay {Operation} timed out", operation);
            throw new BtcPayApiException(operation, BtcPayFailureKind.Transport);
        }
        catch (HttpRequestException ex)
        {
            // Only the type is logged and nothing is chained: the text of the fault can quote the address.
            _logger.LogWarning("BTCPay {Operation} could not reach the server: {Reason}", operation, ex.GetType().Name);
            throw new BtcPayApiException(operation, BtcPayFailureKind.Transport);
        }
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only the error code from the body. Only a read of an invoice
    /// that BTCPay answers with 404 and the invoice-not-found code is an unknown invoice; any other 404, such as an
    /// unknown store, stays a refusal so a wrong setting is never read as a declined payment.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the one safe field and discarded.</param>
    /// <returns>The exception.</returns>
    private BtcPayApiException Failure(BtcPayOperation operation, HttpStatusCode status, string text)
    {
        var code = ReadErrorCode(text);
        _logger.LogWarning("BTCPay {Operation} answered HTTP {Status} {ErrorCode}", operation, (int)status, code);

        var unknownInvoice = status == HttpStatusCode.NotFound
            && operation == BtcPayOperation.GetInvoice
            && code == BtcPayErrorCodes.InvoiceNotFound;
        if (unknownInvoice)
        {
            return new BtcPayApiException(operation, BtcPayFailureKind.InvoiceNotFound, (int)status, code);
        }

        return new BtcPayApiException(operation, KindOf(status), (int)status, code);
    }

    /// <summary>
    /// Sorts a failure status into the kind a caller can act on: a limit and a fault of the server can pass, any other
    /// status is a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <returns>The failure kind.</returns>
    private static BtcPayFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => BtcPayFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => BtcPayFailureKind.ServerError,
            _ => BtcPayFailureKind.Refused,
        };
    }
}
