using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.BtcPay.Application;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

/// <summary>
/// Synthetic BTCPay webhooks: the body, its signature and the call the host hands to the plugin. Nothing here is a real
/// secret, store or invoice.
/// </summary>
internal static class BtcPayWebhookSamples
{
    /// <summary>
    /// The webhook secret the webhook harness is configured with.
    /// </summary>
    public const string Secret = "webhook-secret-TEST-VALUE-0123456789";

    /// <summary>
    /// The settings that turn the webhook on, to pass to the harness as overrides.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> WithSecret =
        new Dictionary<string, string?> { [BtcPayConfigKeys.WebhookSecret] = Secret };

    /// <summary>
    /// Builds a webhook body the way BTCPay writes an invoice event.
    /// </summary>
    /// <param name="invoiceId">The invoice id; a <see langword="null"/> argument writes a JSON null.</param>
    /// <param name="storeId">The store id; a <see langword="null"/> argument writes a JSON null.</param>
    /// <param name="type">The event type.</param>
    /// <returns>The JSON body.</returns>
    public static string Body(
        string? invoiceId = BtcPaySamples.InvoiceId, string? storeId = BtcPaySamples.StoreId,
        string type = "InvoiceSettled")
    {
        var body = new JsonObject
        {
            ["deliveryId"] = "delivery-1",
            ["webhookId"] = "webhook-1",
            ["isRedelivery"] = false,
            ["type"] = type,
            ["timestamp"] = 1_700_000_000,
            ["storeId"] = storeId,
            ["invoiceId"] = invoiceId,
        };
        return body.ToJsonString();
    }

    /// <summary>
    /// Signs a body the way BTCPay does: <c>sha256=</c> and the lower case hex HMAC SHA-256 of the body.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="secret">The webhook secret.</param>
    /// <returns>The header value.</returns>
    public static string Sign(string body, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));
        return "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Builds the call the host forwards for a webhook.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> for no header.</param>
    /// <param name="host">The host facts the call carries.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <param name="area">The area the call is made through.</param>
    /// <returns>The call.</returns>
    public static PluginCall Call(
        string body, string? signature, IPluginHostApi host, string route = BtcPayPaymentGateway.WebhookRoute,
        PluginArea area = PluginArea.Callback)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = ["application/json"],
        };
        if (signature is not null)
        {
            headers["btcpay-sig"] = [signature];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new FakePluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
