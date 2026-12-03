using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The body of the Greenfield invoice refund call (<c>RefundInvoiceRequest</c>). The plugin always refunds a custom fiat
/// amount, so a partial refund and a full one are the same call and the payee is owed exactly what the host refunds.
/// </summary>
/// <param name="Name">The pull payment name, which carries the refund id.</param>
/// <param name="RefundVariant">Always <see cref="CustomVariant"/>.</param>
/// <param name="CustomAmount">The amount as decimal text.</param>
/// <param name="CustomCurrency">The alphabetic code of the currency of the amount.</param>
internal sealed record BtcPayRefundDraftWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("refundVariant")] string RefundVariant,
    [property: JsonPropertyName("customAmount")] string CustomAmount,
    [property: JsonPropertyName("customCurrency")] string CustomCurrency)
{
    /// <summary>The refund variant that refunds a given amount in a given currency.</summary>
    public const string CustomVariant = "Custom";
}
