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
    /// The media type of every request body and of the answer this plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The authorization scheme of the API key: <c>Authorization: token &lt;key&gt;</c>.
    /// </summary>
    private const string TokenScheme = "token";

    /// <summary>
    /// The longest one call may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How the JSON answers of BTCPay are read: property names are given on the wire records.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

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
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The server, the store and the API key.</param>
    /// <param name="logger">Structured logger.</param>
    public BtcPayApiClient(HttpClient http, BtcPayClientOptions options, ILogger logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    public async Task<BtcPayInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction,
        BtcPayCurrency currency,
        CancellationToken ct)
    {
        var body = BtcPayRequests.CreateInvoice(instruction, currency);
        var path = BtcPayEndpoints.Invoices(_options.StoreId);
        var text = await SendAsync(HttpMethod.Post, path, BtcPayOperations.CreateInvoice, body, ct);
        return ReadInvoice(text, BtcPayOperations.CreateInvoice);
    }

    /// <inheritdoc/>
    /// <exception cref="BtcPayApiException">
    /// BTCPay refused the call, did not know the invoice or could not be reached.
    /// </exception>
    public async Task<BtcPayInvoice> GetInvoiceAsync(string invoiceId, CancellationToken ct)
    {
        var path = BtcPayEndpoints.Invoice(_options.StoreId, invoiceId);
        var text = await SendAsync(HttpMethod.Get, path, BtcPayOperations.GetInvoice, null, ct);
        return ReadInvoice(text, BtcPayOperations.GetInvoice);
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
    /// BTCPay answered with a failure status, or could not be reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(_options.ServerAddress + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(TokenScheme, _options.ApiKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("BTCPay {Operation} timed out", operation);
            throw new BtcPayApiException(operation, BtcPayFailureKind.Transport, innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("BTCPay {Operation} could not reach the server: {Reason}", operation, ex.GetType().Name);
            throw new BtcPayApiException(operation, BtcPayFailureKind.Transport, innerException: ex);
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
    private BtcPayApiException Failure(string operation, HttpStatusCode status, string text)
    {
        var code = ReadErrorCode(text);
        _logger.LogWarning("BTCPay {Operation} answered HTTP {Status} {ErrorCode}", operation, (int)status, code);

        var unknownInvoice = status == HttpStatusCode.NotFound
            && operation == BtcPayOperations.GetInvoice
            && code == BtcPayErrorCodes.InvoiceNotFound;
        var kind = unknownInvoice ? BtcPayFailureKind.InvoiceNotFound : BtcPayFailureKind.Refused;
        return new BtcPayApiException(operation, kind, (int)status, code);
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
            return BtcPayErrorCodes.Normalize(JsonSerializer.Deserialize<BtcPayErrorWire>(text, JsonOptions)?.Code);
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
    private static BtcPayInvoice ReadInvoice(string text, string operation)
    {
        try
        {
            var wire = JsonSerializer.Deserialize<BtcPayInvoiceWire>(text, JsonOptions)
                ?? throw new BtcPayApiException(operation, BtcPayFailureKind.UnreadableAnswer);
            return wire.ToDomain();
        }
        catch (JsonException ex)
        {
            throw new BtcPayApiException(operation, BtcPayFailureKind.UnreadableAnswer, innerException: ex);
        }
    }
}
