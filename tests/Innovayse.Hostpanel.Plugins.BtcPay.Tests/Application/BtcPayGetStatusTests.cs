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
    /// A part of the warning for a settled answer that is not trusted, and of no other warning.
    /// </summary>
    private const string UnusableAnswerText = "does not match the request";

    /// <summary>
    /// A part of the warning for money that arrived for a declined invoice, and of no other warning.
    /// </summary>
    private const string FundsOnDeclinedText = "money arrived for it";

    /// <summary>
    /// A part of the warning for a settlement the merchant marked by hand, and of no other warning.
    /// </summary>
    private const string SettledByHandText = "marked it so";

    /// <summary>
    /// A part of the warning for a settlement the payer overpaid, and of no other warning.
    /// </summary>
    private const string OverpaidText = "sent more than the price";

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
    /// Asserts that exactly one warning was written, that it names the invoice and not the key, and that it is the
    /// warning for the expected concern: its distinguishing text is in it and the text of the others is not.
    /// </summary>
    /// <param name="harness">The harness whose logger is read.</param>
    /// <param name="expectedText">The distinguishing text of the expected warning.</param>
    private static void AssertOneWarning(GatewayHarness harness, string expectedText)
    {
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(BtcPaySamples.InvoiceId, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, warning.Message, StringComparison.Ordinal);
        Assert.Contains(expectedText, warning.Message, StringComparison.Ordinal);
        foreach (var other in new[] { UnusableAnswerText, FundsOnDeclinedText, SettledByHandText, OverpaidText })
        {
            if (other != expectedText)
            {
                Assert.DoesNotContain(other, warning.Message, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A settled invoice is paid with the invoice id, the fiat price to the minor unit and the numeric currency the
    /// host compares with its invoice, whether it was paid in time or late, and nothing is logged.
    /// </summary>
    /// <param name="additional">The additional status word.</param>
    /// <param name="expectedRaw">The raw status the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("None", "Settled")]
    [InlineData("PaidLate", "Settled/PaidLate")]
    public async Task GetStatusAsync_SettledInvoice_ReportsPaidWithTheFiatPrice(string additional, string expectedRaw)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: additional));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(BtcPaySamples.InvoiceId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal(expectedRaw, result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A settled invoice the payer overpaid is paid for the invoice price only, and the warning says that the surplus
    /// has to be refunded in BTCPay, so the merchant is told.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OverpaidSettledInvoice_ReportsPaidForThePriceAndWarns()
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: "PaidOver"));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("Settled/PaidOver", result.RawStatus);
        AssertOneWarning(harness, OverpaidText);
    }

    /// <summary>
    /// A settlement the merchant marked by hand is deliberately accepted as paid for the full invoice price, and a
    /// warning says so, because no coins need have arrived.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SettledInvoiceMarkedByTheMerchant_ReportsPaidAndWarns()
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: "Marked"));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(BtcPaySamples.InvoiceId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal("Settled/Marked", result.RawStatus);
        AssertOneWarning(harness, SettledByHandText);
    }

    /// <summary>
    /// A status word in another case, or padded, is not a status BTCPay writes: even a complete, matching answer with
    /// it stays pending, nothing is credited and nothing is logged.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("settled")]
    [InlineData("SETTLED")]
    [InlineData("Settled ")]
    public async Task GetStatusAsync_StatusWordInAnotherCase_IsNotSettled(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        Assert.Equal("Unknown", result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// Free text in a status word never reaches the host: the raw status is built from the names of the members that
    /// were read, so unknown words show as <c>Unknown</c>.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_HostileStatusText_NeverReachesTheHost()
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice("<script>alert(1)</script>", "<b>x</b>"));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal("Unknown/Unknown", result.RawStatus);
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
    /// paid and shows as <c>Unknown</c> in the raw status.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="expectedRaw">The raw status the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("New", "New")]
    [InlineData("Processing", "Processing")]
    [InlineData("Paid", "Unknown")]
    [InlineData("something_new", "Unknown")]
    [InlineData("", "Unknown")]
    public async Task GetStatusAsync_OpenInvoice_ReportsPending(string status, string expectedRaw)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal(expectedRaw, result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A settlement that BTCPay itself marks as partial or invalid, or words in a way nobody knows or in another case,
    /// is never paid: it stays pending, the raw status shows an unknown word as <c>Unknown</c>, and a warning says the
    /// answer is not trusted.
    /// </summary>
    /// <param name="additional">The additional status word.</param>
    /// <param name="expectedRaw">The raw status the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PaidPartial", "Settled/PaidPartial")]
    [InlineData("Invalid", "Settled/Invalid")]
    [InlineData("Surprise", "Settled/Unknown")]
    [InlineData("paidlate", "Settled/Unknown")]
    [InlineData("<script>alert(1)</script>", "Settled/Unknown")]
    public async Task GetStatusAsync_SettledInvoiceWithContradictingStatus_KeepsPendingAndWarns(
        string additional, string expectedRaw)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(additionalStatus: additional));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        Assert.Equal(expectedRaw, result.RawStatus);
        AssertOneWarning(harness, UnusableAnswerText);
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
        string? amount, string? currency, string? id)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(amount: amount, currency: currency, id: id));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        Assert.Equal("Settled", result.RawStatus);
        AssertOneWarning(harness, UnusableAnswerText);
    }

    /// <summary>
    /// An expired or invalid invoice is declined, whether or not the merchant marked it, and nothing is logged.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="additional">The additional status word.</param>
    /// <param name="expectedRaw">The raw status the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Expired", "None", "Expired")]
    [InlineData("Expired", "Marked", "Expired/Marked")]
    [InlineData("Invalid", "None", "Invalid")]
    [InlineData("Invalid", "Marked", "Invalid/Marked")]
    public async Task GetStatusAsync_ExpiredOrInvalidInvoice_ReportsDeclined(
        string status, string additional, string expectedRaw)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status, additional));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal(expectedRaw, result.RawStatus);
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
    /// <param name="expectedRaw">The raw status the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Expired", "PaidPartial", "Expired/PaidPartial")]
    [InlineData("Expired", "PaidLate", "Expired/PaidLate")]
    [InlineData("Invalid", "PaidPartial", "Invalid/PaidPartial")]
    public async Task GetStatusAsync_DeclinedInvoiceWithMoneyReceived_ReportsDeclinedAndWarns(
        string status, string additional, string expectedRaw)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, BtcPaySamples.Invoice(status, additional));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal(expectedRaw, result.RawStatus);
        AssertOneWarning(harness, FundsOnDeclinedText);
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
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound,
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
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.NotFound, BtcPaySamples.Error("store-not-found"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.Refused, error.Kind);
        Assert.Equal(404, error.HttpStatus);
    }

    /// <summary>
    /// A fault of the server is raised as one, so the host asks again instead of reading it as a decline.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ServerError_RaisesAServerError()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.InternalServerError,
            BtcPaySamples.Error("internal-error"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.ServerError, error.Kind);
        Assert.Equal(500, error.HttpStatus);
    }

    /// <summary>
    /// A limit on the calls is raised as one, so the host asks again later instead of reading it as a decline.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_TooManyRequests_RaisesARateLimit()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.TooManyRequests,
            BtcPaySamples.Error("too-many-requests"));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Equal(BtcPayFailureKind.RateLimited, error.Kind);
        Assert.Equal(429, error.HttpStatus);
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
