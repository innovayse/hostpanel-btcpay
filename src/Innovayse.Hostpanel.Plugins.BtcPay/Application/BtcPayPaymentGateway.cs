using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application;

/// <summary>
/// BTCPay Server payment gateway plugin. BTCPay Server is self-hosted, so the plugin talks to the merchant's own server
/// through its Greenfield API. A payment is an invoice for one fiat amount; the payer is sent to the checkout link the
/// server returns and pays there in the coin of their choice. The plugin reads the invoice when the host asks for the
/// status. It reports a payment as paid only for a settled invoice, with the fiat price of the invoice as the amount.
/// Payments settle only through that status call, which the host polls and which always reads the server's own state;
/// the plugin takes no webhook. It does not implement <see cref="IPaymentCancelPlugin"/>: an unpaid invoice needs no
/// call and expires on the server. It does not refund: see <see cref="RefundAsync(string, long, CancellationToken)"/>.
/// Configured from the admin Integrations page through the <c>integration:btcpay:*</c> settings.
/// </summary>
public sealed class BtcPayPaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "btcpay";

    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing unexpected.
    /// </summary>
    private const string DefaultCurrency = "USD";

    /// <summary>
    /// The message of the refusal to refund.
    /// </summary>
    private const string RefundNotSupported =
        "BTCPay Server payments are not refunded by this plugin: a refund there is a pull payment that the payer "
        + "claims in their own wallet, so it is not a refund that is done when the call returns. Create the refund "
        + "in BTCPay Server, then record it in the panel.";

    /// <summary>
    /// Structured logger, also passed through to the API client.
    /// </summary>
    private readonly ILogger<BtcPayPaymentGateway> _logger;

    /// <summary>
    /// HTTP client used for every call to the merchant's BTCPay Server.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The clock the request timeout of every call runs on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public BtcPayPaymentGateway(
        IConfiguration configuration, ILogger<BtcPayPaymentGateway> logger, IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and the clock its request timeouts run on.
    /// Internal on purpose, so the activator only ever sees the factory constructor (a bare <see cref="HttpClient"/> is
    /// not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for BTCPay calls.</param>
    /// <param name="time">The clock the request timeout of every call runs on; tests drive it.</param>
    internal BtcPayPaymentGateway(
        IConfiguration configuration, ILogger<BtcPayPaymentGateway> logger, HttpClient httpClient, TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    /// The <c>currency</c> setting names a currency this plugin does not price invoices in.
    /// </exception>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or malformed, or the link BTCPay returned for the payer does not open the invoice that was
    /// created on the configured server.
    /// </exception>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var options = ConfiguredOptions();
        var invoice = await CreateClient(options).CreateInvoiceAsync(instruction, ConfiguredCurrency(), ct);

        // The payer is sent to the link the server names, so the link must lead to the configured server and open the
        // invoice that was just created, or the payment is refused.
        if (!BtcPayIdentifiers.IsWellFormed(invoice.Id)
            || !BtcPayCheckoutLinks.Opens(invoice.CheckoutLink, options.ServerAddress, invoice.Id))
        {
            throw new InvalidOperationException(
                "BTCPay: the checkout link does not open the invoice that was created on the configured server.");
        }

        return new PaymentSession(invoice.Id, invoice.CheckoutLink);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    /// <paramref name="gatewayOrderId"/> is not an invoice id BTCPay writes.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        if (!BtcPayIdentifiers.IsWellFormed(gatewayOrderId))
        {
            throw new ArgumentException("The gateway order id is not a BTCPay invoice id.", nameof(gatewayOrderId));
        }

        var options = ConfiguredOptions();
        var currency = ConfiguredCurrency();

        BtcPayInvoice invoice;
        try
        {
            invoice = await CreateClient(options).GetInvoiceAsync(gatewayOrderId, ct);
        }
        catch (BtcPayApiException ex) when (ex.Kind == BtcPayFailureKind.InvoiceNotFound)
        {
            return BtcPayInvoiceStatusMapper.NotFound(ex.ErrorCode);
        }

        var reading = BtcPayInvoiceStatusMapper.Map(invoice, gatewayOrderId, currency);
        LogConcern(reading.Concern, gatewayOrderId);
        return reading.Status;
    }

    /// <inheritdoc/>
    /// <returns>
    /// Always a faulted task holding a <see cref="NotSupportedException"/>: a BTCPay refund is a pull payment the payer
    /// claims, never a refund that is done when the call returns.
    /// </returns>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return Task.FromException<string>(new NotSupportedException(RefundNotSupported));
    }

    /// <inheritdoc/>
    /// <returns>
    /// Always a faulted task holding a <see cref="NotSupportedException"/>: a BTCPay refund is a pull payment the payer
    /// claims, never a refund that is done when the call returns.
    /// </returns>
    public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        return Task.FromException<string>(new NotSupportedException(RefundNotSupported));
    }

    /// <summary>
    /// Writes the warning an invoice read calls for, if any. The host polls the status, so the warning is written on
    /// every read of an affected invoice and stays visible for as long as the situation stands; the plugin keeps no
    /// state between calls to write it once. The text names the invoice and never a credential.
    /// </summary>
    /// <param name="concern">What the read showed beyond the status.</param>
    /// <param name="invoiceId">The invoice id the host asked about.</param>
    /// <exception cref="InvalidOperationException">The concern is not a defined member.</exception>
    private void LogConcern(BtcPayStatusConcern concern, string invoiceId)
    {
        switch (concern)
        {
            case BtcPayStatusConcern.None:
                break;
            case BtcPayStatusConcern.UnusableSettledAnswer:
                _logger.LogWarning(
                    "BTCPay reports invoice {InvoiceId} as settled, but the answer does not match the request, is not "
                    + "in the configured currency, has no usable amount or contradicts itself, so it is kept pending",
                    invoiceId);
                break;
            case BtcPayStatusConcern.FundsOnDeclinedInvoice:
                _logger.LogWarning(
                    "BTCPay invoice {InvoiceId} is expired or invalid, but money arrived for it; resolve it in BTCPay",
                    invoiceId);
                break;
            case BtcPayStatusConcern.SettledByHand:
                _logger.LogWarning(
                    "BTCPay invoice {InvoiceId} is settled because the merchant marked it so, not because a payment "
                    + "was seen; it is reported paid for the full invoice price", invoiceId);
                break;
            default:
                throw new InvalidOperationException($"BTCPay status concern {concern} has no log message.");
        }
    }

    /// <summary>
    /// Gets the low-level client for a set of options.
    /// </summary>
    /// <param name="options">The server, store and API key to call with.</param>
    /// <returns>A configured <see cref="IBtcPayApi"/>.</returns>
    private IBtcPayApi CreateClient(BtcPayClientOptions options)
    {
        return new BtcPayApiClient(_http, options, _logger, _time);
    }

    /// <summary>
    /// Reads and checks the server address, the store id and the API key. Nothing is called with a setting that fails
    /// here, and no message repeats a setting's value.
    /// </summary>
    /// <returns>The options for the API client.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    private BtcPayClientOptions ConfiguredOptions()
    {
        if (!BtcPayServerUrls.TryNormalize(Require(BtcPayConfigKeys.ServerUrl), out var serverAddress))
        {
            throw new InvalidOperationException(
                $"BTCPay: the '{BtcPayConfigKeys.ServerUrl}' setting must be an absolute https address of a public "
                + "host, without user info, query or fragment.");
        }

        var storeId = Require(BtcPayConfigKeys.StoreId);
        if (!BtcPayIdentifiers.IsWellFormed(storeId))
        {
            throw new InvalidOperationException(
                $"BTCPay: the '{BtcPayConfigKeys.StoreId}' setting must be a store id: letters, digits, hyphens and "
                + "underscores only.");
        }

        var apiKey = Require(BtcPayConfigKeys.ApiKey);
        if (!BtcPayApiKeys.IsWellFormed(apiKey))
        {
            throw new InvalidOperationException(
                $"BTCPay: the '{BtcPayConfigKeys.ApiKey}' setting must be visible ASCII characters only, with no "
                + "space.");
        }

        return new BtcPayClientOptions(serverAddress, storeId, apiKey);
    }

    /// <summary>
    /// Reads the <c>currency</c> setting, defaulting to US dollars.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not price invoices in.
    /// </exception>
    private BtcPayCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(BtcPayConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return BtcPayCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException(
                $"BTCPay: '{alpha}' is not a currency this plugin prices invoices in.");
    }

    /// <summary>
    /// Reads a required setting, throwing when it is not configured.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value without surrounding white space.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"BTCPay: '{key}' setting is required.")
            : value.Trim();
    }
}
