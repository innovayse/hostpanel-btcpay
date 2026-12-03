using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>The members of a Greenfield <c>PayoutData</c> answer the plugin reads; every other member is ignored.</summary>
/// <param name="State">The payout state word.</param>
/// <param name="OriginalCurrency">The currency of the claimed amount.</param>
/// <param name="OriginalAmount">The claimed amount as decimal text; a JSON number is read as its text.</param>
internal sealed record BtcPayPayoutWire(
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("originalCurrency")] string? OriginalCurrency = null,
    [property: JsonPropertyName("originalAmount"), JsonConverter(typeof(BtcPayAmountTextConverter))]
    string? OriginalAmount = null)
{
    /// <summary>Maps the wire record to the domain record.</summary>
    /// <returns>The payout.</returns>
    public BtcPayPayout ToDomain()
    {
        return new BtcPayPayout(State, OriginalCurrency, OriginalAmount);
    }
}
