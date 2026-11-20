using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The checkout settings of an invoice to create. Every member but the return address is optional and left out of the
/// body when <see langword="null"/>, so the store setting applies.
/// </summary>
/// <param name="RedirectUrl">The address BTCPay brings the payer back to after paying.</param>
/// <param name="DefaultLanguage">The language of the checkout page, an ISO 639-1 code.</param>
/// <param name="PaymentTolerance">The percentage of the price that may be missing for the invoice to count as paid.</param>
/// <param name="ExpirationMinutes">The minutes an unpaid invoice stays open.</param>
/// <param name="MonitoringMinutes">The minutes an expired invoice is watched for a late payment.</param>
/// <param name="SpeedPolicy">The speed policy word, for example <c>LowSpeed</c>.</param>
/// <param name="DefaultPaymentMethod">The payment method the checkout page opens with.</param>
/// <param name="PaymentMethods">The payment methods the payer may choose from.</param>
internal sealed record BtcPayInvoiceDraftCheckoutWire(
    [property: JsonPropertyName("redirectURL")] string RedirectUrl,
    [property: JsonPropertyName("defaultLanguage"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? DefaultLanguage,
    [property: JsonPropertyName("paymentTolerance"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    decimal? PaymentTolerance,
    [property: JsonPropertyName("expirationMinutes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? ExpirationMinutes,
    [property: JsonPropertyName("monitoringMinutes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? MonitoringMinutes,
    [property: JsonPropertyName("speedPolicy"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? SpeedPolicy,
    [property: JsonPropertyName("defaultPaymentMethod"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? DefaultPaymentMethod,
    [property: JsonPropertyName("paymentMethods"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? PaymentMethods);
