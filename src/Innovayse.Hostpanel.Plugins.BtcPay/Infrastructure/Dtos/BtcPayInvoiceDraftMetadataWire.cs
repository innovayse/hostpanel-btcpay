using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The metadata of an invoice to create: what ties the BTCPay invoice to the host's order.
/// </summary>
/// <param name="OrderId">The host's order number.</param>
/// <param name="ItemDesc">
/// The description of what is bought, already cut to the length limit; <see langword="null"/> writes nothing.
/// </param>
/// <param name="BuyerEmail">
/// The e-mail address of the payer, which BTCPay shows in the invoice details; <see langword="null"/> writes nothing.
/// </param>
internal sealed record BtcPayInvoiceDraftMetadataWire(
    [property: JsonPropertyName("orderId")] string OrderId,
    [property: JsonPropertyName("itemDesc"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ItemDesc,
    [property: JsonPropertyName("buyerEmail"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? BuyerEmail);
