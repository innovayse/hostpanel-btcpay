using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

/// <summary>
/// Synthetic BTCPay values and canned answers. Nothing here is a real server, store, invoice or key.
/// </summary>
internal static class BtcPaySamples
{
    /// <summary>
    /// The address of the merchant's server in the harness settings.
    /// </summary>
    public const string ServerUrl = "https://pay.example.com";

    /// <summary>
    /// The host of <see cref="ServerUrl"/>.
    /// </summary>
    public const string Host = "pay.example.com";

    /// <summary>
    /// The store id in the harness settings.
    /// </summary>
    public const string StoreId = "StoreAbc123";

    /// <summary>
    /// The invoice id the canned answers carry.
    /// </summary>
    public const string InvoiceId = "InvoiceAbc123";

    /// <summary>
    /// The checkout link of <see cref="InvoiceId"/> on the harness server.
    /// </summary>
    public const string CheckoutLink = ServerUrl + "/i/" + InvoiceId;

    /// <summary>
    /// The path of the invoices of the harness store.
    /// </summary>
    public const string InvoicesPath = "/api/v1/stores/" + StoreId + "/invoices";

    /// <summary>
    /// The path of the canned invoice.
    /// </summary>
    public const string InvoicePath = InvoicesPath + "/" + InvoiceId;

    /// <summary>
    /// Builds an invoice answer. A <see langword="null"/> argument writes a JSON null for that member.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="additionalStatus">The additional status word.</param>
    /// <param name="amount">The invoice price as decimal text.</param>
    /// <param name="currency">The currency code.</param>
    /// <param name="id">The invoice id.</param>
    /// <param name="checkoutLink">The checkout link.</param>
    /// <returns>The JSON body.</returns>
    public static string Invoice(
        string status = "Settled",
        string? additionalStatus = "None",
        string? amount = "10.50",
        string? currency = "USD",
        string? id = InvoiceId,
        string? checkoutLink = CheckoutLink)
    {
        var body = new JsonObject
        {
            ["id"] = id,
            ["status"] = status,
            ["additionalStatus"] = additionalStatus,
            ["currency"] = currency,
            ["amount"] = amount,
            ["checkoutLink"] = checkoutLink,
        };
        return body.ToJsonString();
    }

    /// <summary>
    /// Builds a failure answer with a code and a message.
    /// </summary>
    /// <param name="code">The error code.</param>
    /// <param name="message">The message.</param>
    /// <returns>The JSON body.</returns>
    public static string Error(string code, string message = "The request failed.")
    {
        var body = new JsonObject { ["code"] = code, ["message"] = message };
        return body.ToJsonString();
    }
}
