using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Application;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// How the gateway is put together: the public constructor the host's activator calls takes its HTTP client from the
/// host's factory, and the clock a gateway is given is the one its calls time out on. The system clock the public
/// constructor uses has no effect a test can see without waiting out the real request timeout, so it is not tested.
/// </summary>
public sealed class BtcPayGatewayConstructionTests
{
    /// <summary>
    /// The name of the HTTP client the host registers for the plugin: the plugin id, which is a contract with the host
    /// and so is written out here instead of being read from the code under test.
    /// </summary>
    private const string HostClientName = "btcpay";

    /// <summary>
    /// Builds a gateway through the public constructor, the way the host's activator does.
    /// </summary>
    /// <param name="factory">The factory the host would hand to the plugin.</param>
    /// <returns>The gateway.</returns>
    private static BtcPayPaymentGateway CreateThroughTheHost(FakeHttpClientFactory factory)
    {
        return new BtcPayPaymentGateway(
            GatewayHarness.BuildConfiguration(), new CapturingLogger<BtcPayPaymentGateway>(), factory);
    }

    /// <summary>
    /// The public constructor asks the host's factory once for the client named after the plugin, and every call the
    /// gateway makes afterwards goes through that client without asking the factory again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Constructor_HostFactory_AsksForTheClientNamedAfterThePluginAndUsesIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, BtcPaySamples.Invoice("New"));
        var factory = new FakeHttpClientFactory(new HttpClient(handler));

        var gateway = CreateThroughTheHost(factory);

        Assert.Equal(HostClientName, Assert.Single(factory.RequestedNames));
        Assert.Empty(handler.Requests);
        var status = await gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal(BtcPaySamples.InvoicePath, Assert.Single(handler.Requests).Path);
        Assert.Single(factory.RequestedNames);
    }

    /// <summary>
    /// A call that gets no answer for thirty seconds on the clock the gateway was given fails as a transport
    /// failure, so the clock of the gateway is the one its calls run on.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoAnswerForThirtySeconds_TimesOutOnTheClockTheGatewayWasGiven()
    {
        var time = new FakeTimeProvider();
        var harness = new GatewayHarness(time: time);
        harness.Handler.Stall(HttpMethod.Get, BtcPaySamples.InvoicePath);
        var pending = harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(30));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(() => pending);
        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
    }
}
