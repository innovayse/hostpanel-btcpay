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
    /// The path segment of the refund of an invoice.
    /// </summary>
    private const string RefundSegment = "refund";

    /// <summary>
    /// The path segment of the pull payments collection.
    /// </summary>
    private const string PullPaymentsSegment = "pull-payments";

    /// <summary>
    /// The path segment of the payouts of a pull payment.
    /// </summary>
    private const string PayoutsSegment = "payouts";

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
    /// Gets the path that refunds an invoice of a store: a POST creates the pull payment of the refund. This is the
    /// store-scoped route of the Greenfield API (<c>POST /api/v1/stores/{storeId}/invoices/{invoiceId}/refund</c>), so
    /// BTCPay refuses an invoice that is not the configured store's.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <param name="invoiceId">The invoice id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string InvoiceRefund(string storeId, string invoiceId)
    {
        return $"{Invoice(storeId, invoiceId)}/{RefundSegment}";
    }

    /// <summary>
    /// Gets the path, with its query, that lists every pull payment of a store, archived ones included. The Greenfield
    /// list has no <c>skip</c>, <c>take</c> or name filter (only <c>includeArchived</c>), so it cannot be paged or
    /// narrowed; the plugin's answer-size limit bounds it.
    /// </summary>
    /// <param name="storeId">The store id; escaped so it can never change the path.</param>
    /// <returns>The path and query.</returns>
    public static string PullPaymentsOfStore(string storeId)
    {
        return $"{ApiPrefix}/{StoresSegment}/{Uri.EscapeDataString(storeId)}/{PullPaymentsSegment}?includeArchived=true";
    }

    /// <summary>
    /// Gets the path of one pull payment.
    /// </summary>
    /// <param name="pullPaymentId">The pull payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string PullPayment(string pullPaymentId)
    {
        return $"{ApiPrefix}/{PullPaymentsSegment}/{Uri.EscapeDataString(pullPaymentId)}";
    }

    /// <summary>
    /// Gets the path, with its query, of every payout of a pull payment, cancelled ones included.
    /// </summary>
    /// <param name="pullPaymentId">The pull payment id; escaped so it can never change the path.</param>
    /// <returns>The path and query.</returns>
    public static string PayoutsOfPullPayment(string pullPaymentId)
    {
        return $"{PullPayment(pullPaymentId)}/{PayoutsSegment}?includeCancelled=true";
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
