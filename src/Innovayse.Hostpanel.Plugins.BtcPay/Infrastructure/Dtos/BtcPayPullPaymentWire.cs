using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The members of a Greenfield <c>PullPaymentData</c> answer the plugin reads; every other member is ignored.
/// </summary>
/// <param name="Id">The pull payment id.</param>
/// <param name="Name">The name.</param>
/// <param name="Currency">The currency code.</param>
/// <param name="Amount">The amount as decimal text; a JSON number is read as its text.</param>
/// <param name="Archived">Whether it is archived.</param>
/// <param name="ViewLink">The public claim page.</param>
internal sealed record BtcPayPullPaymentWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("amount"), JsonConverter(typeof(BtcPayAmountTextConverter))] string? Amount = null,
    [property: JsonPropertyName("archived")] bool? Archived = null,
    [property: JsonPropertyName("viewLink")] string? ViewLink = null)
{
    /// <summary>Maps the wire record to the domain record.</summary>
    /// <returns>The pull payment.</returns>
    public BtcPayPullPayment ToDomain()
    {
        return new BtcPayPullPayment(Id, Name, Currency, Amount, Archived, ViewLink);
    }
}
