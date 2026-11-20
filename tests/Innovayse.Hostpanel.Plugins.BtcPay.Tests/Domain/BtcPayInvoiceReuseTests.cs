using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The decision whether an invoice the server holds for an order number is the same open payment.
/// </summary>
public sealed class BtcPayInvoiceReuseTests
{
    /// <summary>
    /// The currency of the payment being started.
    /// </summary>
    private static readonly BtcPayCurrency Usd = BtcPayCurrencies.FromAlpha("USD")!;

    /// <summary>
    /// An open invoice with the same price and currency is reusable, with or without an additional status, and the
    /// currency is compared without regard to case.
    /// </summary>
    /// <param name="additional">The additional status of the invoice.</param>
    /// <param name="currency">The currency of the invoice.</param>
    [Theory]
    [InlineData(null, "USD")]
    [InlineData("", "USD")]
    [InlineData("None", "usd")]
    public void IsReusable_OpenInvoiceOfTheSamePrice_IsReusable(string? additional, string currency)
    {
        var invoice = new BtcPayInvoice("Inv1", "New", additional, currency, "10.50", "https://pay.example.com/i/Inv1");

        Assert.True(BtcPayInvoiceReuse.IsReusable(invoice, 1050, Usd));
    }

    /// <summary>
    /// An invoice that is not open, is paid in part, is priced differently, has another currency or an id of another
    /// shape is not reusable.
    /// </summary>
    /// <param name="id">The invoice id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="additional">The additional status word.</param>
    /// <param name="currency">The currency.</param>
    /// <param name="amount">The price text.</param>
    [Theory]
    [InlineData("Inv1", "Expired", "None", "USD", "10.50")]
    [InlineData("Inv1", "Settled", "None", "USD", "10.50")]
    [InlineData("Inv1", "Processing", "None", "USD", "10.50")]
    [InlineData("Inv1", "Invalid", "None", "USD", "10.50")]
    [InlineData("Inv1", "new", "None", "USD", "10.50")]
    [InlineData("Inv1", null, "None", "USD", "10.50")]
    [InlineData("Inv1", "New", "PaidPartial", "USD", "10.50")]
    [InlineData("Inv1", "New", "Whatever", "USD", "10.50")]
    [InlineData("Inv1", "New", "None", "USD", "10.51")]
    [InlineData("Inv1", "New", "None", "USD", "10.500001")]
    [InlineData("Inv1", "New", "None", "USD", null)]
    [InlineData("Inv1", "New", "None", "EUR", "10.50")]
    [InlineData("Inv1", "New", "None", null, "10.50")]
    [InlineData("Inv 1", "New", "None", "USD", "10.50")]
    [InlineData(null, "New", "None", "USD", "10.50")]
    public void IsReusable_AnythingElse_IsNotReusable(
        string? id, string? status, string? additional, string? currency, string? amount)
    {
        var invoice = new BtcPayInvoice(id, status, additional, currency, amount, null);

        Assert.False(BtcPayInvoiceReuse.IsReusable(invoice, 1050, Usd));
    }
}
