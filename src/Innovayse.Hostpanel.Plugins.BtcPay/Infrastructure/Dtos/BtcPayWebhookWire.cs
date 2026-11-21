using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// A BTCPay invoice webhook body, with the two members the plugin reads. Every other member, the event type included,
/// is ignored.
/// </summary>
/// <param name="InvoiceId">The invoice the event is about.</param>
/// <param name="StoreId">The store the invoice belongs to.</param>
internal sealed record BtcPayWebhookWire(
    [property: JsonPropertyName("invoiceId")] string? InvoiceId,
    [property: JsonPropertyName("storeId")] string? StoreId)
{
    /// <summary>
    /// Converts the wire body into the plugin's own event.
    /// </summary>
    /// <returns>The event, or <see langword="null"/> when the body names no invoice or no store.</returns>
    public BtcPayWebhookEvent? ToDomain()
    {
        return string.IsNullOrEmpty(InvoiceId) || string.IsNullOrEmpty(StoreId)
            ? null
            : new BtcPayWebhookEvent(InvoiceId, StoreId);
    }
}
