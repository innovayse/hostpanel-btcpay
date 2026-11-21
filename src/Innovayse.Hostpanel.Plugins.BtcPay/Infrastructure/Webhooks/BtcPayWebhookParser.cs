using System.Text.Json;
using Innovayse.Hostpanel.Plugins.BtcPay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Webhooks;

/// <summary>
/// Reads the invoice out of a webhook body that has already been verified.
/// </summary>
internal sealed class BtcPayWebhookParser : IBtcPayWebhookParser
{
    /// <inheritdoc/>
    public BtcPayWebhookEvent? Parse(ReadOnlySpan<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<BtcPayWebhookWire>(body)?.ToDomain();
        }
        catch (JsonException)
        {
            // Not JSON, or a member that should be text is not: nothing the plugin can tie to an invoice.
            return null;
        }
    }
}
