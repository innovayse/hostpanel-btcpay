using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// Refunds are not made by this plugin: a BTCPay refund is a pull payment the payer claims, so no call reports one
/// done. The refusal comes back as a faulted task, not as a throw before the task exists.
/// </summary>
public sealed class BtcPayRefundTests
{
    /// <summary>
    /// The refund by amount alone is not supported and calls nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByAmount_IsNotSupportedAndCallsNothing()
    {
        var harness = new GatewayHarness();

        var pending = harness.Gateway.RefundAsync(BtcPaySamples.InvoiceId, 500, CancellationToken.None);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => pending);
        Assert.Contains("pull payment", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The refund the host calls, with its stable refund id, is not supported either and calls nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByInstruction_IsNotSupportedAndCallsNothing()
    {
        var harness = new GatewayHarness();
        var instruction = new RefundInstruction(BtcPaySamples.InvoiceId, 500, "refund-1", 0);

        var pending = harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => pending);
        Assert.Contains("pull payment", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
