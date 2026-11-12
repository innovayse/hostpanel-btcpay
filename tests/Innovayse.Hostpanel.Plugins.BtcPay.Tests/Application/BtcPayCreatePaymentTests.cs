using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// Starting a payment: the invoice that is created, the link the payer is sent to and what is refused.
/// </summary>
public sealed class BtcPayCreatePaymentTests
{
    /// <summary>
    /// The part of the refusal message that says the checkout link does not open the invoice.
    /// </summary>
    private const string CheckoutLinkRefusal = "the checkout link does not open the invoice";

    /// <summary>
    /// A payment of 10.50 in the harness currency, the one most tests start.
    /// </summary>
    private static readonly PaymentInstruction Instruction =
        new("ORD-1001", 1050, "https://panel.example.com/return", "Hosting, one month", null);

    /// <summary>
    /// Sets up the harness so the server answers the creation of an invoice.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The invoice answer.</param>
    private static void ReplyWithInvoice(GatewayHarness harness, string body)
    {
        harness.Handler.Reply(HttpMethod.Post, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, body);
    }

    /// <summary>
    /// Reads the one request the gateway sent and parses its JSON body.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument SentBody(GatewayHarness harness)
    {
        return JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
    }

    /// <summary>
    /// A created invoice gives the host its id as the gateway order id and its checkout link as the redirect.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_ReturnsInvoiceIdAndCheckoutLink()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(BtcPaySamples.InvoiceId, session.GatewayOrderId);
        Assert.Equal(BtcPaySamples.CheckoutLink, session.RedirectUrl);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// The request goes to the invoices of the configured store on the configured server, authorised with the token
    /// scheme, and carries the fiat price, the currency, the order metadata and the return address.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsTheInvoiceToTheConfiguredStore()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(BtcPaySamples.Host, request.Host);
        Assert.Equal(BtcPaySamples.InvoicesPath, request.Path);
        Assert.Equal("token " + GatewayHarness.ApiKey, request.Headers["Authorization"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.StartsWith("application/json", request.Headers["Content-Type"], StringComparison.Ordinal);
        using var body = SentBody(harness);
        var root = body.RootElement;
        Assert.Equal("10.50", root.GetProperty("amount").GetString());
        Assert.Equal("USD", root.GetProperty("currency").GetString());
        Assert.Equal("ORD-1001", root.GetProperty("metadata").GetProperty("orderId").GetString());
        Assert.Equal("Hosting, one month", root.GetProperty("metadata").GetProperty("itemDesc").GetString());
        Assert.Equal(
            "https://panel.example.com/return", root.GetProperty("checkout").GetProperty("redirectURL").GetString());
    }

    /// <summary>
    /// A currency without decimals is written as a whole number, with no scaling.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ZeroDecimalCurrency_SendsTheWholeAmount()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [BtcPayConfigKeys.Currency] = "JPY" });
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 1500 }, CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal("1500", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("JPY", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>
    /// An amount below one unit keeps its leading zero, so 5 minor units is 0.05 and never .05 or 5.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AmountBelowOneUnit_KeepsTheLeadingZero()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 5 }, CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal("0.05", body.RootElement.GetProperty("amount").GetString());
    }

    /// <summary>
    /// A missing or blank description sends no item description at all.
    /// </summary>
    /// <param name="description">The description; may be <see langword="null"/>.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreatePaymentAsync_BlankDescription_SendsNoItemDescription(string? description)
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        var instruction = Instruction with { Description = description };
        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        using var body = SentBody(harness);
        Assert.False(body.RootElement.GetProperty("metadata").TryGetProperty("itemDesc", out _));
    }

    /// <summary>
    /// A description longer than the limit is cut to it, and a surrogate pair is never split by the cut.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LongDescription_IsCutWithoutSplittingASurrogatePair()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));
        var description = new string('a', BtcPayInvoiceDraftWire.MaxDescriptionLength - 1) + "\uD83D\uDE00" + "tail";

        var instruction = Instruction with { Description = description };
        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        using var body = SentBody(harness);
        var sent = body.RootElement.GetProperty("metadata").GetProperty("itemDesc").GetString();
        Assert.Equal(new string('a', BtcPayInvoiceDraftWire.MaxDescriptionLength - 1), sent);
    }

    /// <summary>
    /// A server below a path prefix is called below that prefix, and its prefixed checkout link is accepted.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ServerWithPathPrefix_CallsBelowThePrefix()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [BtcPayConfigKeys.ServerUrl] = "https://example.com/btcpay/" });
        harness.Handler.Reply(
            HttpMethod.Post, "/btcpay" + BtcPaySamples.InvoicesPath, HttpStatusCode.OK,
            BtcPaySamples.Invoice("New", checkoutLink: "https://example.com/btcpay/i/" + BtcPaySamples.InvoiceId));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("/btcpay" + BtcPaySamples.InvoicesPath, Assert.Single(harness.Handler.Requests).Path);
        Assert.Equal("https://example.com/btcpay/i/" + BtcPaySamples.InvoiceId, session.RedirectUrl);
    }

    /// <summary>
    /// A checkout link that does not open the new invoice on the configured server is never handed to the payer.
    /// </summary>
    /// <param name="link">The link in the answer; may be <see langword="null"/>.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("/i/InvoiceAbc123")]
    [InlineData("https://evil.example.net/i/InvoiceAbc123")]
    [InlineData("http://pay.example.com/i/InvoiceAbc123")]
    [InlineData("https://user:pw@pay.example.com/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com:8443/i/InvoiceAbc123")]
    [InlineData("https://pay.example.com/i/OtherInvoice")]
    public async Task CreatePaymentAsync_CheckoutLinkThatDoesNotOpenTheInvoice_IsRefused(string? link)
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New", checkoutLink: link));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(CheckoutLinkRefusal, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An invoice id outside the shape BTCPay writes is refused at once, before the payer is sent anywhere, even when
    /// the checkout link names exactly that id on the configured server. The link is shown to pass the link check
    /// first, so only the shape of the id can be the reason.
    /// </summary>
    /// <param name="id">An invoice id with a character outside letters, digits, hyphens and underscores.</param>
    /// <param name="segment">The path segment that names the id in the checkout link.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Invoice Abc", "Invoice%20Abc")]
    [InlineData("Invoice.Abc", "Invoice.Abc")]
    [InlineData("Invoice~Abc", "Invoice~Abc")]
    public async Task CreatePaymentAsync_InvoiceIdOutsideTheIdShape_IsRefusedEvenWhenTheLinkOpensIt(
        string id, string segment)
    {
        var link = BtcPaySamples.ServerUrl + "/i/" + segment;
        Assert.True(BtcPayCheckoutLinks.Opens(link, BtcPaySamples.ServerUrl, id));
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New", id: id, checkoutLink: link));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(CheckoutLinkRefusal, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An amount that is not positive is refused before any call is made.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public async Task CreatePaymentAsync_NonPositiveAmount_ThrowsBeforeAnyCall(long amountMinor)
    {
        var harness = new GatewayHarness();
        var instruction = Instruction with { AmountMinor = amountMinor };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A refusal by the server surfaces as a typed failure that names the status and the code and nothing the server
    /// wrote freely, the key included.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ServerRefuses_ThrowsWithoutTheBodyOrTheKey()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, BtcPaySamples.InvoicesPath, HttpStatusCode.BadRequest,
            BtcPaySamples.Error("validation-failed", "secret-body-text " + GatewayHarness.ApiKey));

        var error = await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(400, error.HttpStatus);
        Assert.Equal("validation-failed", error.ErrorCode);
        Assert.DoesNotContain("secret-body-text", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, error.Message, StringComparison.Ordinal);
        foreach (var entry in harness.Logger.Entries)
        {
            Assert.DoesNotContain("secret-body-text", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(GatewayHarness.ApiKey, entry.Message, StringComparison.Ordinal);
        }
    }
}
