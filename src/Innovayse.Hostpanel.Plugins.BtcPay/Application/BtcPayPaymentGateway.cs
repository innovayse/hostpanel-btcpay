using System.Globalization;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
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
/// It implements <see cref="IPluginStatus"/>, so the admin's Test Connection checks the API key and that the store has a
/// payment method enabled. Before it creates an invoice it looks for an open one of the same order number and price, so
/// a retry after a timeout does not leave an orphan.
/// Configured from the admin Integrations page through the <c>integration:btcpay:*</c> settings.
/// </summary>
public sealed class BtcPayPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginStatus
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
    /// What <see cref="CurrencyCode"/> answers while the currency setting names a currency the plugin does not price
    /// invoices in. The property cannot answer nothing, so this is a placeholder only: <see cref="AcceptsCurrency"/>
    /// answers false for every currency in that state, whatever the placeholder is.
    /// </summary>
    private const string NoCurrency = "";

    /// <summary>
    /// The separator of the payment methods in the <c>payment_methods</c> setting.
    /// </summary>
    private const char ListSeparator = ',';

    /// <summary>
    /// The most payment methods the <c>payment_methods</c> setting may list.
    /// </summary>
    private const int MaxPaymentMethods = 20;

    /// <summary>
    /// The highest percentage the <c>payment_tolerance</c> setting may hold.
    /// </summary>
    private const decimal MaxPaymentTolerance = 100m;

    /// <summary>
    /// The highest number of minutes an expiration or monitoring setting may hold, one year.
    /// </summary>
    private const int MaxMinutes = 525_600;

    /// <summary>
    /// The HTTP status BTCPay answers when the API key is valid but lacks the permission for the call.
    /// </summary>
    private const int ForbiddenStatus = 403;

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
    /// <remarks>
    /// Never throws, so the host can list gateways whatever is saved: a currency setting the plugin cannot price
    /// invoices in answers a placeholder, <see cref="AcceptsCurrency"/> refuses every currency, and
    /// <see cref="CreatePaymentAsync"/> refuses the payment with a message that names the setting.
    /// </remarks>
    public string CurrencyCode => ConfiguredCurrency()?.Numeric ?? NoCurrency;

    /// <inheritdoc/>
    /// <remarks>
    /// Only the one currency the setting names is accepted. While the setting names a currency the plugin does not
    /// price invoices in, no currency is accepted, so the host does not offer the gateway for any invoice. Never
    /// throws.
    /// </remarks>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return ConfiguredCurrency() is { } currency && currency.Numeric == currencyNumeric;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or malformed, or the link BTCPay returned for the payer does not open the invoice that was
    /// created on the configured server.
    /// </exception>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    /// <remarks>
    /// An invoice the server already holds for the order number, still open and priced exactly as this payment, is
    /// handed to the payer again instead of creating another one, so a retry after a timeout leaves no orphan invoice.
    /// </remarks>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.OrderNumber);

        var options = ConfiguredOptions();
        var currency = RequireCurrency();
        var checkout = ConfiguredCheckoutOptions();
        var client = CreateClient(options);
        var invoice = await FindReusableInvoiceAsync(client, instruction, currency, ct)
            ?? await client.CreateInvoiceAsync(instruction, currency, checkout, ct);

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

    /// <summary>
    /// Looks for an invoice the server already holds for the order number that is the same payment and still open.
    /// The invoice is matched by the amount, the currency and the status, never trusted by the order number alone.
    /// </summary>
    /// <param name="client">The client to ask the server with.</param>
    /// <param name="instruction">The payment being started.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invoice to reuse, or <see langword="null"/> when a new one has to be created.</returns>
    /// <exception cref="BtcPayApiException">BTCPay refused the call or could not be reached.</exception>
    private static async Task<BtcPayInvoice?> FindReusableInvoiceAsync(
        IBtcPayApi client, PaymentInstruction instruction, BtcPayCurrency currency, CancellationToken ct)
    {
        var invoices = await client.FindInvoicesAsync(instruction.OrderNumber, ct);
        return invoices.FirstOrDefault(
            invoice => BtcPayInvoiceReuse.IsReusable(invoice, instruction.AmountMinor, currency));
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
        var currency = RequireCurrency();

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

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the admin's Test Connection button. It asks the server which API key is calling, so a wrong
    /// key or an unreachable server is not healthy, and then which payment methods the store has enabled, so a store
    /// without a connected wallet shows up here and not when a payer reaches the checkout. A key that may not read the
    /// store settings still works for invoices, so it is degraded, not unavailable. A missing or malformed setting is
    /// unavailable without a call. The detail never carries a key or a server answer.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        IBtcPayApi client;
        try
        {
            client = CreateClient(ConfiguredOptions());
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            await client.CheckApiKeyAsync(ct);
        }
        catch (BtcPayApiException ex) when (ex.Kind == BtcPayFailureKind.Refused)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, "BTCPay Server rejected the API key.");
        }
        catch (BtcPayApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"BTCPay Server could not be asked: {ex.Message}");
        }

        try
        {
            return await client.CountEnabledPaymentMethodsAsync(ct) > 0
                ? new PluginStatusReport(
                    PluginHealth.Healthy,
                    "BTCPay Server accepted the API key and the store has a payment method enabled.")
                : new PluginStatusReport(
                    PluginHealth.Degraded,
                    "The API key works, but the store has no payment method enabled, so no payer can pay. "
                    + "Connect a wallet in BTCPay Server.");
        }
        catch (BtcPayApiException ex) when (ex.HttpStatus == ForbiddenStatus)
        {
            return new PluginStatusReport(
                PluginHealth.Degraded,
                "The API key works, but it may not read the store settings, so the wallet could not be checked.");
        }
        catch (BtcPayApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"BTCPay Server could not be asked: {ex.Message}");
        }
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
            case BtcPayStatusConcern.OverpaidSettlement:
                _logger.LogWarning(
                    "BTCPay invoice {InvoiceId} is settled, but the payer sent more than the price; it is reported "
                    + "paid for the invoice price only, so the surplus has to be refunded in BTCPay", invoiceId);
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
    /// <returns>The alphabetic currency code, as saved or the default.</returns>
    private string ConfiguredCurrencyCode()
    {
        var raw = GetConfig(BtcPayConfigKeys.Currency);
        return string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
    }

    /// <summary>
    /// Finds the currency the <c>currency</c> setting names.
    /// </summary>
    /// <returns>
    /// The currency, or <see langword="null"/> when the setting names one the plugin does not price invoices in.
    /// </returns>
    private BtcPayCurrency? ConfiguredCurrency()
    {
        return BtcPayCurrencies.FromAlpha(ConfiguredCurrencyCode());
    }

    /// <summary>
    /// Reads the <c>currency</c> setting for a call that cannot go on without a currency the plugin prices invoices in.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not price invoices in.
    /// </exception>
    private BtcPayCurrency RequireCurrency()
    {
        return ConfiguredCurrency()
            ?? throw new InvalidOperationException(
                $"BTCPay: '{ConfiguredCurrencyCode()}' is not a currency this plugin prices invoices in.");
    }

    /// <summary>
    /// Reads the optional settings that shape the checkout of every invoice. An empty setting sends nothing, so the
    /// store setting applies; a value that cannot be read is refused before any call.
    /// </summary>
    /// <returns>The checkout options.</returns>
    /// <exception cref="InvalidOperationException">A setting holds a value outside what BTCPay accepts.</exception>
    private BtcPayCheckoutOptions ConfiguredCheckoutOptions()
    {
        var speed = GetConfig(BtcPayConfigKeys.SpeedPolicy)?.Trim();
        BtcPaySpeedPolicy? policy = null;
        if (!string.IsNullOrEmpty(speed))
        {
            policy = BtcPaySpeedPolicies.Read(speed)
                ?? throw new InvalidOperationException(
                    $"BTCPay: the '{BtcPayConfigKeys.SpeedPolicy}' setting must be MediumSpeed, LowMediumSpeed or "
                    + "LowSpeed.");
        }

        var defaultMethod = GetConfig(BtcPayConfigKeys.DefaultPaymentMethod)?.Trim();
        if (string.IsNullOrEmpty(defaultMethod))
        {
            defaultMethod = null;
        }
        else if (!BtcPayCheckoutOptions.IsPaymentMethodId(defaultMethod))
        {
            throw new InvalidOperationException(
                $"BTCPay: the '{BtcPayConfigKeys.DefaultPaymentMethod}' setting must be a payment method id such as "
                + "BTC-CHAIN.");
        }

        return new BtcPayCheckoutOptions(
            ConfiguredNumber(BtcPayConfigKeys.PaymentTolerance, 0m, MaxPaymentTolerance),
            ConfiguredWholeNumber(BtcPayConfigKeys.ExpirationMinutes),
            ConfiguredWholeNumber(BtcPayConfigKeys.MonitoringMinutes),
            policy,
            defaultMethod,
            ConfiguredPaymentMethods());
    }

    /// <summary>
    /// Reads the <c>payment_methods</c> setting, a comma separated list.
    /// </summary>
    /// <returns>The payment method ids; empty when the setting is empty.</returns>
    /// <exception cref="InvalidOperationException">
    /// An entry is not a payment method id, or the list is longer than BTCPay is asked for.
    /// </exception>
    private IReadOnlyList<string> ConfiguredPaymentMethods()
    {
        var raw = GetConfig(BtcPayConfigKeys.PaymentMethods);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var methods = raw.Split(ListSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (methods.Length > MaxPaymentMethods || !methods.All(BtcPayCheckoutOptions.IsPaymentMethodId))
        {
            throw new InvalidOperationException(
                $"BTCPay: the '{BtcPayConfigKeys.PaymentMethods}' setting must list at most {MaxPaymentMethods} "
                + "payment method ids such as BTC-CHAIN, separated by commas.");
        }

        return methods.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Reads an optional number setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="min">The lowest value allowed.</param>
    /// <param name="max">The highest value allowed.</param>
    /// <returns>The number, or <see langword="null"/> when the setting is empty.</returns>
    /// <exception cref="InvalidOperationException">The setting is not a number between the limits.</exception>
    private decimal? ConfiguredNumber(string key, decimal min, decimal max)
    {
        var raw = GetConfig(key)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var parsed = decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value);
        return parsed && value >= min && value <= max
            ? value
            : throw new InvalidOperationException($"BTCPay: the '{key}' setting must be a number from {min} to {max}.");
    }

    /// <summary>
    /// Reads an optional setting that is a whole number of minutes, from 1 to <see cref="MaxMinutes"/>.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The minutes, or <see langword="null"/> when the setting is empty.</returns>
    /// <exception cref="InvalidOperationException">The setting is not a whole number in that range.</exception>
    private int? ConfiguredWholeNumber(string key)
    {
        var value = ConfiguredNumber(key, 1m, MaxMinutes);
        if (value is null)
        {
            return null;
        }

        return value == decimal.Truncate(value.Value)
            ? (int)value.Value
            : throw new InvalidOperationException($"BTCPay: the '{key}' setting must be a whole number of minutes.");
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
