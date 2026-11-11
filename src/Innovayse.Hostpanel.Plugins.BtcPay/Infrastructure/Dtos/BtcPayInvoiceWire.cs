using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// An invoice as the Greenfield invoices API returns it (create and get).
/// </summary>
/// <param name="Id">The invoice id; the gateway order id of this plugin.</param>
/// <param name="Status">The status word, for example <c>Settled</c>.</param>
/// <param name="AdditionalStatus">The additional status word, for example <c>PaidLate</c>.</param>
/// <param name="Currency">The alphabetic code of the currency the invoice is priced in.</param>
/// <param name="Amount">The invoice price in that currency, as decimal text.</param>
/// <param name="CheckoutLink">The page the payer is sent to.</param>
internal sealed record BtcPayInvoiceWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("additionalStatus")] string? AdditionalStatus = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("amount"), JsonConverter(typeof(BtcPayAmountTextConverter))] string? Amount = null,
    [property: JsonPropertyName("checkoutLink")] string? CheckoutLink = null)
{
    /// <summary>
    /// Converts the wire invoice into the plugin's own invoice.
    /// </summary>
    /// <returns>The invoice.</returns>
    public BtcPayInvoice ToDomain()
    {
        return new BtcPayInvoice(Id, Status, AdditionalStatus, Currency, Amount, CheckoutLink);
    }
}
