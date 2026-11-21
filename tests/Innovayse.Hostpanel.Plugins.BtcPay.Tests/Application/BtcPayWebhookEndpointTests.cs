using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// The store webhook as the host delivers it: a callback call with the raw body and the signature header. A genuine
/// webhook only asks the host to read the invoice, a forged or unsigned one is refused, and nothing is ever settled
/// from the webhook itself.
/// </summary>
public sealed class BtcPayWebhookEndpointTests
{
    /// <summary>
    /// Reads the text of a raw reply.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>
    /// Builds a harness with the webhook turned on.
    /// </summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithSecret()
    {
        return new GatewayHarness(BtcPayWebhookSamples.WithSecret);
    }

    /// <summary>
    /// A genuine webhook is acknowledged with a plain 200, the host is asked to read the invoice once, and the plugin
    /// calls nothing itself.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_GenuineWebhook_AsksTheHostToReadTheInvoiceOnce()
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("ok", TextOf(reply));
        Assert.Equal(BtcPaySamples.InvoiceId, Assert.Single(host.RequestedOrders));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A webhook of a store other than the configured one is acknowledged and not forwarded.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OtherStore_IsAcknowledgedAndNotForwarded()
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body(storeId: "OtherStore99");
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A verified webhook with no invoice id, or an id that is not shaped like one BTCPay writes, is acknowledged and
    /// not forwarded.
    /// </summary>
    /// <param name="invoiceId">The invoice id the body carries.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("../other")]
    [InlineData("has space")]
    public async Task HandleAsync_UnusableInvoiceId_IsAcknowledgedAndNotForwarded(string? invoiceId)
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body(invoiceId);
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A verified body that is not JSON is acknowledged and not forwarded.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_VerifiedBodyThatIsNotJson_IsAcknowledgedAndNotForwarded()
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        const string body = "not json at all";
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A webhook signed with another secret is refused and nothing is forwarded.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ForgedSignature_IsRefused()
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, "another-secret"), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("Invalid signature", TextOf(reply));
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A webhook with no signature header, or a malformed one, is refused and nothing is forwarded.
    /// </summary>
    /// <param name="signature">The header value, or <see langword="null"/> for no header.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-signature")]
    public async Task HandleAsync_MissingOrJunkSignature_IsRefused(string? signature)
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var call = BtcPayWebhookSamples.Call(BtcPayWebhookSamples.Body(), signature, host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// While no webhook secret is saved every webhook is refused, so an install that never set it behaves as before.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSecretSaved_IsRefused()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("Webhook secret is not configured", TextOf(reply));
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A host that cannot be asked to read an order still gets a plain acknowledgement, and the plugin does nothing
    /// else.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentCapability_IsAcknowledged()
    {
        var harness = HarnessWithSecret();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(
            body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), new FakePluginHost());

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A call that is not the declared callback route is a 404 problem, whatever it carries.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OtherRoute_IsNotFound()
    {
        var harness = HarnessWithSecret();
        var host = new RecordingPaymentHost();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(
            body, BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret), host, route: "/other");

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(404, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A call through another area than the callback one is a 404 problem too.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OtherArea_IsNotFound()
    {
        var harness = HarnessWithSecret();
        var body = BtcPayWebhookSamples.Body();
        var call = BtcPayWebhookSamples.Call(
            body,
            BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret),
            new RecordingPaymentHost(),
            area: PluginArea.Admin);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(404, reply.Status);
    }

    /// <summary>
    /// Neither the secret, the signature nor the body reaches a log line, for a refused and for an accepted webhook.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnyOutcome_NeverLogsTheSecretTheSignatureOrTheBody()
    {
        var harness = HarnessWithSecret();
        var body = BtcPayWebhookSamples.Body();
        var signature = BtcPayWebhookSamples.Sign(body, BtcPayWebhookSamples.Secret);

        await harness.Gateway.HandleAsync(
            BtcPayWebhookSamples.Call(body, signature, new FakePluginHost()), CancellationToken.None);
        await harness.Gateway.HandleAsync(
            BtcPayWebhookSamples.Call(body, "sha256=00", new FakePluginHost()), CancellationToken.None);

        Assert.NotEmpty(harness.Logger.Entries);
        Assert.All(
            harness.Logger.Entries,
            entry =>
            {
                Assert.DoesNotContain(BtcPayWebhookSamples.Secret, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(signature, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("delivery-1", entry.Message, StringComparison.Ordinal);
            });
    }
}
