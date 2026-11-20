using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// One payment method of a store as the Greenfield API lists it; only the switch is read.
/// </summary>
/// <param name="Enabled">Whether the store accepts payments with this method; a missing member counts as enabled.</param>
internal sealed record BtcPayPaymentMethodWire([property: JsonPropertyName("enabled")] bool? Enabled = null);
