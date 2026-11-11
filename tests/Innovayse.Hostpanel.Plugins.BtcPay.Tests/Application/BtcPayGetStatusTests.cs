using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// Reading the state of a payment: what counts as paid, declined or still open, and what is never trusted.
/// </summary>
public sealed class BtcPayGetStatusTests
{
    /// <summary>
    /// Sets up the harness so the server answers the read of the canned invoice, then reads it through the gateway.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The invoice answer.</param>
    /// <returns>The status the gateway hands the host.</returns>
    private static async Task<GatewayPaymentStatus> ReadAsync(GatewayHarness harness, string body)
    {
        harness.Handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, body);
        return await harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None);
    }

    /// <summary>
    /// A settled invoice is paid with the invoice id, the fiat price to the minor unit and the numeric currency the
    /// host compares with its invoice, whether it was paid in time, late, over or marked by the merchant.
    /// </summary>
    /// <param name="additional">The additional status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("None")]
    [InlineData("PaidLate")]
    [InlineData("PaidOver")]
    [InlineData("Marked")]
    public async Task GetStatusAsync_SettledInvoice_ReportsPaidWithTheFiatPrice(string additional)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: additional));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(BtcPaySamples.InvoiceId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal(additional == "None" ? "Settled" : "Settled/" + additional, result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A settled invoice with no additional status word at all is paid like one that says None.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SettledInvoiceWithoutAdditionalStatus_ReportsPaid()
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: null));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal("Settled", result.RawStatus);
    }

    /// <summary>
    /// A currency without decimals is reported to the minor unit without any scaling.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SettledZeroDecimalInvoice_ReportsTheAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [BtcPayConfigKeys.Currency] = "JPY" });

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(amount: "1500", currency: "JPY"));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(1500, result.AmountMinor);
        Assert.Equal("392", result.Currency);
    }

    /// <summary>
    /// A price that BTCPay writes as a JSON number instead of a string keeps its digits and is read to the minor unit.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SettledInvoiceWithNumericPrice_ReportsPaid()
    {
        var harness = new GatewayHarness();
        var body = "{\"id\":\"" + BtcPaySamples.InvoiceId + "\",\"status\":\"Settled\",\"additionalStatus\":\"None\","
            + "\"currency\":\"USD\",\"amount\":10.50}";

        var result = await ReadAsync(harness, body);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(1050, result.AmountMinor);
    }

    /// <summary>
    /// An invoice that is open, being confirmed or in a state nobody knows is pending, and an unknown word is never
    /// paid.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("New")]
    [InlineData("Processing")]
    [InlineData("Paid")]
    [InlineData("something_new")]
    [InlineData("")]
    public async Task GetStatusAsync_OpenInvoice_ReportsPending(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A settlement that BTCPay itself marks as partial or invalid, or words in a way nobody knows, is never paid: it
    /// stays pending and a warning is logged.
    /// </summary>
    /// <param name="additional">The additional status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PaidPartial")]
    [InlineData("Invalid")]
    [InlineData("Surprise")]
    public async Task GetStatusAsync_SettledInvoiceWithContradictingStatus_KeepsPendingAndWarns(string additional)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: additional));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(BtcPaySamples.InvoiceId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A settled invoice whose answer is not the one asked for, is in another currency or a coin, or carries no price
    /// that fits the minor unit exactly and above zero is never paid: it stays pending, a warning is logged, and the
    /// warning names the invoice and not the key.
    /// </summary>
    /// <param name="amount">The price in the answer; may be <see langword="null"/>.</param>
    /// <param name="currency">The currency in the answer; may be <see langword="null"/>.</param>
    /// <param name="id">The invoice id in the answer; may be <see langword="null"/>.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("10.50", null, BtcPaySamples.InvoiceId)]
    [InlineData("10.50", "EUR", BtcPaySamples.InvoiceId)]
    [InlineData("10.50", "BTC", BtcPaySamples.InvoiceId)]
    [InlineData("0.00031", "BTC", BtcPaySamples.InvoiceId)]
    [InlineData(null, "USD", BtcPaySamples.InvoiceId)]
    [InlineData("abc", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("10.505", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("1.05E1", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("0", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("0.00", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("-10.50", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("99999999999999999999.00", "USD", BtcPaySamples.InvoiceId)]
    [InlineData("10.50", "USD", null)]
    [InlineData("10.50", "USD", "InvoiceOther")]
    public async Task GetStatusAsync_UnusableSettledAnswer_KeepsPendingAndWarns(
        string? amount,
        string? currency,
        string? id)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(amount: amount, currency: currency, id: id));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(BtcPaySamples.InvoiceId, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An expired or invalid invoice is declined, whether or not the merchant marked it, and nothing is logged.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="additional">The additional status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Expired", "None")]
    [InlineData("Expired", "Marked")]
    [InlineData("Invalid", "None")]
    [InlineData("Invalid", "Marked")]
    public async Task GetStatusAsync_ExpiredOrInvalidInvoice_ReportsDeclined(string status, string additional)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status, additional));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// An expired or invalid invoice that BTCPay saw money arrive for is still declined, and a warning tells the
    /// operator that the merchant has to resolve it in BTCPay.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="additional">The additional status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Expired", "PaidPartial")]
    [InlineData("Expired", "PaidLate")]
    [InlineData("Invalid", "PaidPartial")]
    public async Task GetStatusAsync_DeclinedInvoiceWithMoneyReceived_ReportsDeclinedAndWarns(
        string status,
        string additional)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status, additional));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal(status + "/" + additional, result.RawStatus);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(BtcPaySamples.InvoiceId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An invoice id the store does not know is declined, like a session that never completed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownInvoice_ReportsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            BtcPaySamples.InvoicePath,
            HttpStatusCode.NotFound,
            BtcPaySamples.Error("invoice-not-found"));

        var result = await harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal("invoice-not-found", result.RawStatus);
    }

    /// <summary>
    /// A 404 that is not about the invoice, such as an unknown store, is raised and never read as a declined payment,
    /// so a wrong setting cannot cancel payments.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownStore_RaisesARefusal()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            BtcPaySamples.InvoicePath,
            HttpStatusCode.NotFound,
            BtcPaySamples.Error("store-not-found"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Refused, error.Kind);
        Assert.Equal(404, error.HttpStatus);
    }

    /// <summary>
    /// An outage is raised, so the host asks again instead of reading it as a decline.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ServerError_RaisesARefusal()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            BtcPaySamples.InvoicePath,
            HttpStatusCode.InternalServerError,
            BtcPaySamples.Error("internal-error"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Refused, error.Kind);
        Assert.Equal(500, error.HttpStatus);
    }

    /// <summary>
    /// A broken connection is raised as a transport failure, never read as a decline.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BrokenConnection_RaisesATransportFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(HttpMethod.Get, BtcPaySamples.InvoicePath, new HttpRequestException("connection reset"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Transport, error.Kind);
    }

    /// <summary>
    /// An answer that is not the JSON an invoice read promises is raised, never read as pending or paid.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnreadableAnswer_RaisesAnUnreadableFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, "<html>maintenance</html>");

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.UnreadableAnswer, error.Kind);
        Assert.DoesNotContain("maintenance", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An id that is not an invoice id is refused before any call is made, so it can never change a request path.
    /// </summary>
    /// <param name="gatewayOrderId">The id the host asks about.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("../other")]
    [InlineData("a/b")]
    [InlineData("a?b=c")]
    public async Task GetStatusAsync_IdThatIsNotAnInvoiceId_ThrowsBeforeAnyCall(string gatewayOrderId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.GetStatusAsync(gatewayOrderId, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The read is a GET of the invoice in the configured store with the token scheme and no body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_Read_IsAnAuthorisedGetWithoutBody()
    {
        var harness = new GatewayHarness();

        await ReadAsync(harness, BtcPaySamples.Invoice("New"));

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(BtcPaySamples.Host, request.Host);
        Assert.Equal(BtcPaySamples.InvoicePath, request.Path);
        Assert.Equal("token " + GatewayHarness.ApiKey, request.Headers["Authorization"]);
        Assert.Equal(string.Empty, request.Body);
    }
}
