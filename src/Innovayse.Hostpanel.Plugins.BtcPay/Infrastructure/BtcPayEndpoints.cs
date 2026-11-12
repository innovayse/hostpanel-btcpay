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
}
