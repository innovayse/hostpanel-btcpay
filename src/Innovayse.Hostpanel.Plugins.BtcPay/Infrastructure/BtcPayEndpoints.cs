namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;

/// <summary>
/// The Greenfield API endpoints this plugin calls, below the merchant's own server address.
/// </summary>
internal static class BtcPayEndpoints
{
    /// <summary>
    /// The path prefix of the Greenfield API, version 1.
    /// </summary>
    private const string ApiPrefix = "/api/v1";

    /// <summary>
    /// The path segment of the stores collection.
    /// </summary>
    private const string StoresSegment = "stores";

    /// <summary>
    /// The path segment of the invoices of a store.
    /// </summary>
    private const string InvoicesSegment = "invoices";

    /// <summary>
    /// The path segment of the payment methods of a store.
    /// </summary>
    private const string PaymentMethodsSegment = "payment-methods";

    /// <summary>
    /// The most invoices one lookup by order number asks for; an order number has one invoice, or a few after retries.
    /// </summary>
    private const int MaxInvoicesOfOrder = 10;

    /// <summary>
    /// The path of the API key that is making the call, which any valid key may read.
    /// </summary>
    public const string CurrentApiKey = ApiPrefix + "/api-keys/current";

    /// <summary>
    /// Gets the path of the invoices of a store: create one with a POST.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Invoices(string storeId)
    {
        return $"{ApiPrefix}/{StoresSegment}/{Uri.EscapeDataString(storeId)}/{InvoicesSegment}";
    }

    /// <summary>
    /// Gets the path of one invoice of a store.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <param name="invoiceId">The invoice id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Invoice(string storeId, string invoiceId)
    {
        return $"{Invoices(storeId)}/{Uri.EscapeDataString(invoiceId)}";
    }

    /// <summary>
    /// Gets the path, with its query, that lists the invoices of a store for one order number.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <param name="orderId">The order number; escaped so it can never change the query.</param>
    /// <returns>The path and query.</returns>
    public static string InvoicesOfOrder(string storeId, string orderId)
    {
        return $"{Invoices(storeId)}?orderId={Uri.EscapeDataString(orderId)}&take={MaxInvoicesOfOrder}";
    }

    /// <summary>
    /// Gets the path of the payment methods the store has enabled.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <returns>The path and query.</returns>
    public static string EnabledPaymentMethods(string storeId)
    {
        return $"{ApiPrefix}/{StoresSegment}/{Uri.EscapeDataString(storeId)}/{PaymentMethodsSegment}?onlyEnabled=true";
    }
}
