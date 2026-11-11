using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to BTCPay.
/// </summary>
internal static class BtcPayRequests
{
    /// <summary>
    /// The longest item description this plugin sends, in characters; a longer text is cut here instead of being left
    /// to the server to refuse.
    /// </summary>
    public const int MaxDescriptionLength = 255;

    /// <summary>
    /// Builds the create-invoice body: the fiat price as decimal text, the currency, the host's order number and
    /// description as metadata, and the address the payer returns to.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateInvoice(PaymentInstruction instruction, BtcPayCurrency currency)
    {
        var metadata = new JsonObject { ["orderId"] = instruction.OrderNumber };
        if (!string.IsNullOrWhiteSpace(instruction.Description))
        {
            metadata["itemDesc"] = Truncate(instruction.Description, MaxDescriptionLength);
        }

        var body = new JsonObject
        {
            ["amount"] = BtcPayAmounts.ToText(instruction.AmountMinor, currency.Exponent),
            ["currency"] = currency.Alpha,
            ["metadata"] = metadata,
            ["checkout"] = new JsonObject { ["redirectURL"] = instruction.ReturnUrl },
        };
        return body.ToJsonString();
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
