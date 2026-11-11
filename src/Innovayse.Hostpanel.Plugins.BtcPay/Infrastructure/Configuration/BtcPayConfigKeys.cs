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
}
