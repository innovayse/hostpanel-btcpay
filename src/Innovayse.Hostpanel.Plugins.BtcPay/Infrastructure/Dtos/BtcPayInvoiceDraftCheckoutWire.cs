using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The checkout settings of an invoice to create.
/// </summary>
/// <param name="RedirectUrl">The address BTCPay brings the payer back to after paying.</param>
internal sealed record BtcPayInvoiceDraftCheckoutWire([property: JsonPropertyName("redirectURL")] string RedirectUrl);
