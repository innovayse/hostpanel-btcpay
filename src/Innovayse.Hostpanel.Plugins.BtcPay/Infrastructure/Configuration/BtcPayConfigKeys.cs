namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;

/// <summary>
/// The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class BtcPayConfigKeys
{
    /// <summary>
    /// The address of the merchant's BTCPay Server.
    /// </summary>
    public const string ServerUrl = "server_url";

    /// <summary>
    /// The id of the BTCPay store the invoices are created in.
    /// </summary>
    public const string StoreId = "store_id";

    /// <summary>
    /// The BTCPay API key; stored encrypted by the host.
    /// </summary>
    public const string ApiKey = "api_key";

    /// <summary>
    /// The alphabetic ISO 4217 currency the plugin prices invoices in.
    /// </summary>
    public const string Currency = "currency";

    /// <summary>
    /// The percentage of the price that may be missing for an invoice to still count as paid; empty sends nothing.
    /// </summary>
    public const string PaymentTolerance = "payment_tolerance";

    /// <summary>
    /// The minutes an unpaid invoice stays open; empty sends nothing.
    /// </summary>
    public const string ExpirationMinutes = "expiration_minutes";

    /// <summary>
    /// The minutes BTCPay keeps watching an expired invoice for a late payment; empty sends nothing.
    /// </summary>
    public const string MonitoringMinutes = "monitoring_minutes";

    /// <summary>
    /// The confirmations to wait for before an invoice is settled (<c>MediumSpeed</c>, <c>LowMediumSpeed</c> or
    /// <c>LowSpeed</c>); empty sends nothing.
    /// </summary>
    public const string SpeedPolicy = "speed_policy";

    /// <summary>
    /// The payment method the checkout page opens with; empty sends nothing.
    /// </summary>
    public const string DefaultPaymentMethod = "default_payment_method";

    /// <summary>
    /// The payment methods the payer may choose from, separated by commas; empty sends nothing.
    /// </summary>
    public const string PaymentMethods = "payment_methods";

    /// <summary>
    /// The secret of the store webhook that BTCPay signs its notifications with; stored encrypted by the host. Empty
    /// means the webhook route refuses every call and invoices settle by polling only.
    /// </summary>
    public const string WebhookSecret = "webhook_secret";
}
