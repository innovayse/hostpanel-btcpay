using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// The status report behind the admin's Test Connection: the API key is asked about, and then the payment methods of
/// the store, so a store without a connected wallet shows up before a payer reaches the checkout.
/// </summary>
public sealed class BtcPayConnectionStatusTests
{
    /// <summary>
    /// The path of the API key that is making the call.
    /// </summary>
    private const string KeyPath = "/api/v1/api-keys/current";

    /// <summary>
    /// The path of the payment methods of the harness store.
    /// </summary>
    private const string MethodsPath = "/api/v1/stores/" + BtcPaySamples.StoreId + "/payment-methods";

    /// <summary>
    /// An accepted key and a store with a payment method enabled is healthy, and the report carries no key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_KeyAcceptedAndMethodEnabled_IsHealthy()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, KeyPath, HttpStatusCode.OK, "{\"apiKey\":\"x\",\"permissions\":[]}");
        harness.Handler.Reply(HttpMethod.Get, MethodsPath, HttpStatusCode.OK, "[{\"enabled\":true,\"paymentMethodId\":\"BTC-CHAIN\"}]");

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("?onlyEnabled=true", harness.Handler.Requests.Last().Query);
        Assert.Equal("token " + GatewayHarness.ApiKey, harness.Handler.Requests.First().Headers["Authorization"]);
    }

    /// <summary>
    /// A store with no payment method enabled is degraded, because no payer could pay.
    /// </summary>
    /// <param name="body">The list the server answers with.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"enabled\":false}]")]
    public async Task GetStatusAsync_NoEnabledPaymentMethod_IsDegraded(string body)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, KeyPath, HttpStatusCode.OK, "{}");
        harness.Handler.Reply(HttpMethod.Get, MethodsPath, HttpStatusCode.OK, body);

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Contains("payment method", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// A key that works but may not read the store settings is degraded: invoices can still be made.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_KeyThatMayNotReadTheStore_IsDegraded()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, KeyPath, HttpStatusCode.OK, "{}");
        harness.Handler.Reply(HttpMethod.Get, MethodsPath, HttpStatusCode.Forbidden, BtcPaySamples.Error("missing-permission"));

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
    }

    /// <summary>
    /// A key the server rejects is unavailable, and the store is not asked about.
    /// </summary>
    /// <param name="status">The status of the rejection.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetStatusAsync_KeyRejected_IsUnavailableAndAsksNothingElse(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, KeyPath, status, BtcPaySamples.Error("unauthorized", GatewayHarness.ApiKey));

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A server fault while asking about the key, or while asking about the store, is unavailable and the detail
    /// carries no server text.
    /// </summary>
    /// <param name="keyStatus">The status the key call answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.OK)]
    public async Task GetStatusAsync_ServerFault_IsUnavailableWithoutServerText(HttpStatusCode keyStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, KeyPath, keyStatus, "{}");
        harness.Handler.Reply(HttpMethod.Get, MethodsPath, HttpStatusCode.InternalServerError, "secret-server-text");

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("secret-server-text", report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// A missing or malformed setting is unavailable without a call, and the detail names the setting.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_MissingSetting_IsUnavailableWithoutACall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [BtcPayConfigKeys.StoreId] = null });

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(BtcPayConfigKeys.StoreId, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// Asks the gateway for its status report through the contract the host uses.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The report.</returns>
    private static Task<PluginStatusReport> Report(GatewayHarness harness)
    {
        IPluginStatus plugin = harness.Gateway;
        return plugin.GetStatusAsync(CancellationToken.None);
    }
}
