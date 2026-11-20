using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The body of the create-invoice call: the fiat price as decimal text, the currency, the host's order number and
/// description as metadata, and the checkout settings with the address the payer returns to.
/// </summary>
/// <param name="Amount">The fiat price as BTCPay's decimal text, for example <c>10.50</c>.</param>
/// <param name="Currency">The alphabetic code of the currency the invoice is priced in.</param>
/// <param name="Metadata">The order number and description of the host's payment.</param>
/// <param name="Checkout">Where the payer returns to.</param>
internal sealed record BtcPayInvoiceDraftWire(
    [property: JsonPropertyName("amount")] string Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("metadata")] BtcPayInvoiceDraftMetadataWire Metadata,
    [property: JsonPropertyName("checkout")] BtcPayInvoiceDraftCheckoutWire Checkout)
{
    /// <summary>
    /// The longest item description this plugin sends, in characters; a longer text is cut here instead of being left
    /// to the server to refuse.
    /// </summary>
    public const int MaxDescriptionLength = 255;

    /// <summary>
    /// Builds the body for a payment of the host.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="options">The merchant's choices about how the invoice is paid.</param>
    /// <returns>The body to serialize.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is zero or negative.</exception>
    public static BtcPayInvoiceDraftWire From(
        PaymentInstruction instruction, BtcPayCurrency currency, BtcPayCheckoutOptions options)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? null
            : Truncate(instruction.Description, MaxDescriptionLength);
        return new BtcPayInvoiceDraftWire(
            BtcPayAmounts.ToText(instruction.AmountMinor, currency.Exponent),
            currency.Alpha,
            new BtcPayInvoiceDraftMetadataWire(
                instruction.OrderNumber, description, BtcPayPayerDetails.Email(instruction.PayerEmail)),
            new BtcPayInvoiceDraftCheckoutWire(
                instruction.ReturnUrl,
                BtcPayPayerDetails.Language(instruction.Language),
                options.PaymentTolerance,
                options.ExpirationMinutes,
                options.MonitoringMinutes,
                options.SpeedPolicy?.ToString(),
                options.DefaultPaymentMethod,
                options.PaymentMethods.Count > 0 ? options.PaymentMethods : null));
    }

    /// <summary>
    /// Cuts a text to a length limit without splitting a surrogate pair.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The longest allowed length.</param>
    /// <returns>The text, shortened when needed.</returns>
    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var length = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
        return value[..length];
    }
}
