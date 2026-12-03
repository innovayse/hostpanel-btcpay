using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure;

/// <summary>
/// The request paths, which escape every id they are given.
/// </summary>
public sealed class BtcPayEndpointsTests
{
    /// <summary>
    /// The invoices path is the Greenfield one for the store.
    /// </summary>
    [Fact]
    public void Invoices_Store_IsTheGreenfieldPath()
    {
        Assert.Equal("/api/v1/stores/StoreAbc123/invoices", BtcPayEndpoints.Invoices("StoreAbc123"));
    }

    /// <summary>
    /// The invoice path extends the invoices path with the invoice id.
    /// </summary>
    [Fact]
    public void Invoice_StoreAndInvoice_IsBelowTheInvoicesPath()
    {
        Assert.Equal(
            "/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123",
            BtcPayEndpoints.Invoice("StoreAbc123", "InvoiceAbc123"));
    }

    /// <summary>
    /// An id with a separator, a space or a dot segment is escaped, so it can never change the path.
    /// </summary>
    [Fact]
    public void Invoice_IdsWithSeparators_AreEscaped()
    {
        Assert.Equal("/api/v1/stores/a%2Fb/invoices/c%20d%3Fe", BtcPayEndpoints.Invoice("a/b", "c d?e"));
    }

    /// <summary>
    /// The lookup by order number is the invoices path with the escaped order number and the size of the page in the
    /// query, so an order number can never add a parameter or change the path.
    /// </summary>
    [Fact]
    public void InvoicesOfOrder_OrderNumber_IsEscapedInTheQuery()
    {
        Assert.Equal(
            "/api/v1/stores/StoreAbc123/invoices?orderId=ORD-1&take=10",
            BtcPayEndpoints.InvoicesOfOrder("StoreAbc123", "ORD-1"));
        Assert.Equal(
            "/api/v1/stores/a%2Fb/invoices?orderId=x%26status%3DNew%23&take=10",
            BtcPayEndpoints.InvoicesOfOrder("a/b", "x&status=New#"));
    }

    /// <summary>
    /// The refund path is the store-scoped Greenfield route, and both ids are escaped so neither can change the path.
    /// </summary>
    [Fact]
    public void InvoiceRefund_StoreAndInvoice_IsTheStoreScopedRouteWithEscapedIds()
    {
        Assert.Equal(
            "/api/v1/stores/StoreAbc123/invoices/InvoiceAbc123/refund",
            BtcPayEndpoints.InvoiceRefund("StoreAbc123", "InvoiceAbc123"));
        Assert.Equal(
            "/api/v1/stores/a%2Fb/invoices/c%20d%3Fe/refund",
            BtcPayEndpoints.InvoiceRefund("a/b", "c d?e"));
    }

    /// <summary>
    /// The payment methods path asks for the enabled ones only, and the key path is the Greenfield one.
    /// </summary>
    [Fact]
    public void EnabledPaymentMethods_Store_AsksForTheEnabledOnes()
    {
        Assert.Equal(
            "/api/v1/stores/StoreAbc123/payment-methods?onlyEnabled=true",
            BtcPayEndpoints.EnabledPaymentMethods("StoreAbc123"));
        Assert.Equal("/api/v1/api-keys/current", BtcPayEndpoints.CurrentApiKey);
    }
}
