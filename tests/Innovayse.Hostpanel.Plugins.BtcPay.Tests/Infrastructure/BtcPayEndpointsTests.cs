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
}
