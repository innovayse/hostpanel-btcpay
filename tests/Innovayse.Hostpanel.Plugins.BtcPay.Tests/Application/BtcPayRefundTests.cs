using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// Refunds: a BTCPay refund is a pull payment the payer claims, so it is made through the SDK's refund state capability.
/// It starts pending with the claim page, is never created twice for one refund id, and completes or fails from the
/// payouts BTCPay reports. The older refund overloads still refuse.
/// </summary>
public sealed class BtcPayRefundTests
{
    /// <summary>The host's refund id used by these tests.</summary>
    private const string RefundId = "0f8e6c1d2b3a4f5e9d8c7b6a5f4e3d2c";

    /// <summary>The pull payment name the plugin writes for <see cref="RefundId"/>.</summary>
    private const string RefundName = "Refund " + RefundId;

    /// <summary>The pull payment id BTCPay answers.</summary>
    private const string PullPaymentId = "PullAbc123";

    /// <summary>The refund path of the canned invoice.</summary>
    private const string RefundPath = "/api/v1/stores/" + BtcPaySamples.StoreId + "/invoices/" + BtcPaySamples.InvoiceId + "/refund";

    /// <summary>The path of the store's pull payments.</summary>
    private const string PullPaymentsPath = "/api/v1/stores/" + BtcPaySamples.StoreId + "/pull-payments";

    /// <summary>The path of the canned pull payment.</summary>
    private const string PullPaymentPath = "/api/v1/pull-payments/" + PullPaymentId;

    /// <summary>The path of the payouts of the canned pull payment.</summary>
    private const string PayoutsPath = PullPaymentPath + "/payouts";

    /// <summary>The claim page of the canned pull payment.</summary>
    private const string ViewLink = BtcPaySamples.ServerUrl + "/pull-payments/" + PullPaymentId;

    /// <summary>A refund of 5.00 USD of the canned invoice.</summary>
    private static readonly RefundInstruction Instruction = new(BtcPaySamples.InvoiceId, 500, RefundId, 0);

    /// <summary>The refund the host calls without the capability is not supported and calls nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByInstruction_IsNotSupportedAndCallsNothing()
    {
        var harness = new GatewayHarness();

        var pending = harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => pending);
        Assert.Contains("pull payment", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The overload without a host refund id is the default of the SDK, which refuses it, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutAHostId_IsNotSupportedAndCallsNothing()
    {
        var harness = new GatewayHarness();
        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(BtcPaySamples.InvoiceId, 500, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The gateway offers the refund state capability, so the host calls it instead of the old overloads.</summary>
    [Fact]
    public void Gateway_IsARefundStatePlugin()
    {
        Assert.IsAssignableFrom<IPaymentRefundStatePlugin>(new GatewayHarness().Gateway);
    }

    /// <summary>
    /// A first refund creates one pull payment of the exact amount, named after the refund id, and answers it pending
    /// with the claim page.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_FirstAttempt_CreatesAPendingPullPayment()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentsPath, HttpStatusCode.OK, "[]");
        harness.Handler.Reply(HttpMethod.Post, RefundPath, HttpStatusCode.OK, PullPayment());

        var result = await harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
        Assert.Equal(PullPaymentId, result.GatewayReference);
        Assert.Equal(new Uri(ViewLink), result.ClaimUrl);
        var post = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(post.Body);
        Assert.Equal(RefundName, body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Custom", body.RootElement.GetProperty("refundVariant").GetString());
        Assert.Equal("5.00", body.RootElement.GetProperty("customAmount").GetString());
        Assert.Equal("USD", body.RootElement.GetProperty("customCurrency").GetString());
        Assert.Contains("includeArchived=true", harness.Handler.Requests[0].Query, StringComparison.Ordinal);
    }

    /// <summary>A retry of the same refund id finds the pull payment the first attempt created and creates nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_Retry_ReusesThePullPaymentAndCreatesNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentsPath, HttpStatusCode.OK, $"[{PullPayment(name: "Refund other")},{PullPayment()}]");
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment());
        harness.Handler.Reply(HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, "[]");

        var result = await harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
        Assert.Equal(PullPaymentId, result.GatewayReference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A refund whose completed payouts cover the amount is completed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_PaidOut_IsCompleted()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment());
        harness.Handler.Reply(
            HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, $"[{Payout("Cancelled", "5.00")},{Payout("Completed", "5.00")}]");

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Completed, result.State);
        Assert.Equal(PullPaymentId, result.GatewayReference);
        Assert.Contains("includeCancelled=true", harness.Handler.Requests[^1].Query, StringComparison.Ordinal);
    }

    /// <summary>A payout still on its way keeps the refund pending with its claim page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_PayoutInProgress_IsPending()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment());
        harness.Handler.Reply(HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, $"[{Payout("InProgress", "5.00")}]");

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
        Assert.Equal(new Uri(ViewLink), result.ClaimUrl);
    }

    /// <summary>A payout in another currency, or an amount that cannot be read exactly, never counts as paid.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_PayoutInAnotherCurrency_DoesNotCount()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment());
        harness.Handler.Reply(
            HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, $"[{Payout("Completed", "5.00", "EUR")},{Payout("Completed", "1.005")}]");

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
    }

    /// <summary>An archived pull payment with nothing paid and no payout open has failed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_ArchivedUnpaid_IsFailed()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment(archived: true));
        harness.Handler.Reply(HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, $"[{Payout("Cancelled", "5.00")}]");

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Failed, result.State);
    }

    /// <summary>An archived pull payment paid in part stays pending without a link and warns the merchant.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_ArchivedPartlyPaid_StaysPendingAndWarns()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment(archived: true));
        harness.Handler.Reply(HttpMethod.Get, PayoutsPath, HttpStatusCode.OK, $"[{Payout("Completed", "2.00")}]");

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
        Assert.Null(result.ClaimUrl);
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(PullPaymentId, StringComparison.Ordinal));
    }

    /// <summary>A pull payment that does not carry this refund's name is never read as this refund.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_PullPaymentOfAnotherRefund_Throws()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentPath, HttpStatusCode.OK, PullPayment(name: "Refund other"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetRefundStateAsync(Instruction, PullPaymentId, CancellationToken.None));
    }

    /// <summary>A claim page BTCPay names on another server is not passed on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_ClaimPageElsewhere_IsDropped()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentsPath, HttpStatusCode.OK, "[]");
        harness.Handler.Reply(
            HttpMethod.Post, RefundPath, HttpStatusCode.OK, PullPayment(viewLink: "https://evil.example.net/claim"));

        var result = await harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, result.State);
        Assert.Null(result.ClaimUrl);
    }

    /// <summary>An order id that is not a BTCPay invoice id, or a refund id that cannot be named, is refused before any call.</summary>
    /// <param name="orderId">The gateway order id.</param>
    /// <param name="refundId">The refund id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("../stores", RefundId)]
    [InlineData(BtcPaySamples.InvoiceId, "has space")]
    public async Task StartRefundAsync_BadInstruction_CallsNothing(string orderId, string refundId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => harness.Gateway.StartRefundAsync(new RefundInstruction(orderId, 500, refundId, 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A refusal by BTCPay is raised, so the host keeps the refund for a retry.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_Refused_Throws()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PullPaymentsPath, HttpStatusCode.OK, "[]");
        harness.Handler.Reply(HttpMethod.Post, RefundPath, HttpStatusCode.Forbidden, BtcPaySamples.Error("missing-permission"));

        await Assert.ThrowsAnyAsync<Exception>(
            () => harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None));
    }

    /// <summary>Builds a pull payment answer.</summary>
    /// <param name="name">The name.</param>
    /// <param name="archived">Whether it is archived.</param>
    /// <param name="viewLink">The claim page.</param>
    /// <returns>The JSON body.</returns>
    private static string PullPayment(string name = RefundName, bool archived = false, string viewLink = ViewLink)
    {
        return new JsonObject
        {
            ["id"] = PullPaymentId,
            ["name"] = name,
            ["currency"] = "USD",
            ["amount"] = "5.00",
            ["archived"] = archived,
            ["viewLink"] = viewLink,
        }.ToJsonString();
    }

    /// <summary>Builds a payout answer.</summary>
    /// <param name="state">The payout state.</param>
    /// <param name="amount">The claimed amount.</param>
    /// <param name="currency">The currency of the claimed amount.</param>
    /// <returns>The JSON body.</returns>
    private static string Payout(string state, string amount, string currency = "USD")
    {
        return new JsonObject
        {
            ["id"] = "Payout" + state,
            ["pullPaymentId"] = PullPaymentId,
            ["state"] = state,
            ["originalCurrency"] = currency,
            ["originalAmount"] = amount,
        }.ToJsonString();
    }
}
