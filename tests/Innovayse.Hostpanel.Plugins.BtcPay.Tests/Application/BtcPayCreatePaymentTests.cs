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
    /// Sets up the harness so the server holds no invoice for the order yet and answers the creation of one.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The invoice answer.</param>
    private static void ReplyWithInvoice(GatewayHarness harness, string body)
    {
        harness.Handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, "[]");
        harness.Handler.Reply(HttpMethod.Post, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, body);
    }

    /// <summary>
    /// Finds the one request that created an invoice, whatever lookups came before it.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The recorded creation request.</returns>
    private static RecordedRequest SentPost(GatewayHarness harness)
    {
        return Assert.Single(harness.Handler.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// Reads the one request the gateway sent and parses its JSON body.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument SentBody(GatewayHarness harness)
    {
        return JsonDocument.Parse(SentPost(harness).Body);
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

        var request = SentPost(harness);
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
        harness.Handler.Reply(HttpMethod.Get, "/btcpay" + BtcPaySamples.InvoicesPath, HttpStatusCode.OK, "[]");
        harness.Handler.Reply(
            HttpMethod.Post, "/btcpay" + BtcPaySamples.InvoicesPath, HttpStatusCode.OK,
            BtcPaySamples.Invoice("New", checkoutLink: "https://example.com/btcpay/i/" + BtcPaySamples.InvoiceId));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("/btcpay" + BtcPaySamples.InvoicesPath, SentPost(harness).Path);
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
        harness.Handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, "[]");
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

    /// <summary>
    /// Before it creates an invoice the gateway asks the store for the invoices of the order number, in the query of
    /// the invoices path.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LooksForTheInvoicesOfTheOrderNumberFirst()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction with { OrderNumber = "ORD 1&2" }, CancellationToken.None);

        var lookup = harness.Handler.Requests.First();
        Assert.Equal(HttpMethod.Get, lookup.Method);
        Assert.Equal(BtcPaySamples.InvoicesPath, lookup.Path);
        Assert.StartsWith("?orderId=ORD%201%262&", lookup.Query, StringComparison.Ordinal);
        Assert.Equal(HttpMethod.Post, harness.Handler.Requests.Last().Method);
    }

    /// <summary>
    /// An open invoice of the same order number, price and currency is handed to the payer again and nothing is
    /// created, so a retry after a timeout leaves no orphan invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OpenInvoiceOfTheSamePayment_IsReusedWithoutCreatingAnother()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, "[" + BtcPaySamples.Invoice("New") + "]");

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(BtcPaySamples.InvoiceId, session.GatewayOrderId);
        Assert.Equal(BtcPaySamples.CheckoutLink, session.RedirectUrl);
        Assert.DoesNotContain(harness.Handler.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// An invoice of the order number that is not the same open payment is never reused: another amount, another
    /// currency, one that is expired, settled or paid in part, or a status nobody knows. A new invoice is created.
    /// </summary>
    /// <param name="status">The status word of the invoice found.</param>
    /// <param name="additionalStatus">The additional status word.</param>
    /// <param name="amount">The price of the invoice found.</param>
    /// <param name="currency">The currency of the invoice found.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Expired", "None", "10.50", "USD")]
    [InlineData("Settled", "None", "10.50", "USD")]
    [InlineData("Processing", "None", "10.50", "USD")]
    [InlineData("Invalid", "None", "10.50", "USD")]
    [InlineData("Brand-new", "None", "10.50", "USD")]
    [InlineData("New", "PaidPartial", "10.50", "USD")]
    [InlineData("New", "None", "10.51", "USD")]
    [InlineData("New", "None", "10.5", "EUR")]
    public async Task CreatePaymentAsync_InvoiceThatIsNotTheSameOpenPayment_IsNotReused(
        string status, string additionalStatus, string amount, string currency)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            BtcPaySamples.InvoicesPath,
            HttpStatusCode.OK,
            "[" + BtcPaySamples.Invoice(status, additionalStatus, amount, currency, id: "OldInvoice") + "]");
        harness.Handler.Reply(
            HttpMethod.Post, BtcPaySamples.InvoicesPath, HttpStatusCode.OK, BtcPaySamples.Invoice("New"));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(BtcPaySamples.InvoiceId, session.GatewayOrderId);
        Assert.Single(harness.Handler.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// A lookup the server refuses or answers with something that is not a list fails the payment with the typed
    /// failure, and creates nothing.
    /// </summary>
    /// <param name="status">The status the server answers.</param>
    /// <param name="body">The body the server answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "{\"code\":\"missing-permission\"}")]
    [InlineData(HttpStatusCode.OK, "{\"not\":\"a list\"}")]
    [InlineData(HttpStatusCode.OK, "<html>not json</html>")]
    public async Task CreatePaymentAsync_LookupThatFails_RaisesAndCreatesNothing(HttpStatusCode status, string body)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, BtcPaySamples.InvoicesPath, status, body);

        await Assert.ThrowsAsync<BtcPayApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// With no checkout setting saved only the return address is sent in the checkout object, and no tolerance,
    /// expiry, speed policy or payment method.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoCheckoutSettings_SendsOnlyTheReturnAddress()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = SentBody(harness);
        var checkout = body.RootElement.GetProperty("checkout");
        Assert.Equal(new[] { "redirectURL" }, checkout.EnumerateObject().Select(property => property.Name).ToArray());
    }

    /// <summary>
    /// The checkout settings are sent in the checkout object as BTCPay writes them: the tolerance and the minutes as
    /// numbers, the speed policy word in its own spelling, and the payment methods as a list without repeats.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_CheckoutSettings_AreSentInTheCheckoutObject()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?>
            {
                [BtcPayConfigKeys.PaymentTolerance] = "0.5",
                [BtcPayConfigKeys.ExpirationMinutes] = " 60 ",
                [BtcPayConfigKeys.MonitoringMinutes] = "1440",
                [BtcPayConfigKeys.SpeedPolicy] = "lowspeed",
                [BtcPayConfigKeys.DefaultPaymentMethod] = "BTC-CHAIN",
                [BtcPayConfigKeys.PaymentMethods] = "BTC-CHAIN, BTC-LN,,BTC-CHAIN",
            });
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = SentBody(harness);
        var checkout = body.RootElement.GetProperty("checkout");
        Assert.Equal(0.5m, checkout.GetProperty("paymentTolerance").GetDecimal());
        Assert.Equal(60, checkout.GetProperty("expirationMinutes").GetInt32());
        Assert.Equal(1440, checkout.GetProperty("monitoringMinutes").GetInt32());
        Assert.Equal("LowSpeed", checkout.GetProperty("speedPolicy").GetString());
        Assert.Equal("BTC-CHAIN", checkout.GetProperty("defaultPaymentMethod").GetString());
        Assert.Equal(
            new[] { "BTC-CHAIN", "BTC-LN" },
            checkout.GetProperty("paymentMethods").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    /// <summary>
    /// A checkout setting that BTCPay would refuse or that cannot be read stops the payment before any call, and the
    /// message names the setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The unusable value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(BtcPayConfigKeys.PaymentTolerance, "-1")]
    [InlineData(BtcPayConfigKeys.PaymentTolerance, "101")]
    [InlineData(BtcPayConfigKeys.PaymentTolerance, "a lot")]
    [InlineData(BtcPayConfigKeys.ExpirationMinutes, "0")]
    [InlineData(BtcPayConfigKeys.ExpirationMinutes, "1.5")]
    [InlineData(BtcPayConfigKeys.ExpirationMinutes, "525601")]
    [InlineData(BtcPayConfigKeys.MonitoringMinutes, "soon")]
    [InlineData(BtcPayConfigKeys.SpeedPolicy, "HighSpeed")]
    [InlineData(BtcPayConfigKeys.SpeedPolicy, "1")]
    [InlineData(BtcPayConfigKeys.DefaultPaymentMethod, "BTC CHAIN")]
    [InlineData(BtcPayConfigKeys.PaymentMethods, "BTC-CHAIN;BTC-LN")]
    [InlineData(BtcPayConfigKeys.PaymentMethods, "a1,b1,c1,d1,e1,f1,g1,h1,i1,j1,k1,l1,m1,n1,o1,p1,q1,r1,s1,t1,u1")]
    public async Task CreatePaymentAsync_UnreadableCheckoutSetting_ThrowsBeforeAnyCall(string key, string value)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = value });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(key, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The language of the payer becomes the default language of the checkout page, and the e-mail address of the
    /// payer goes into the metadata and into no log line.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LanguageAndPayerEmail_AreSentAndNeverLogged()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { Language = "RU", PayerEmail = " payer@example.com " }, CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal("ru", body.RootElement.GetProperty("checkout").GetProperty("defaultLanguage").GetString());
        Assert.Equal(
            "payer@example.com", body.RootElement.GetProperty("metadata").GetProperty("buyerEmail").GetString());
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("payer@example.com", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A language that is not a two letter code and an address that cannot be one are not sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnusableLanguageAndEmail_AreLeftOut()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { Language = "english", PayerEmail = "not an address" }, CancellationToken.None);

        using var body = SentBody(harness);
        Assert.False(body.RootElement.GetProperty("checkout").TryGetProperty("defaultLanguage", out _));
        Assert.False(body.RootElement.GetProperty("metadata").TryGetProperty("buyerEmail", out _));
    }

    /// <summary>
    /// The name, phone number and country of the payer go into the metadata, cleaned, and into no log line.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_PayerNamePhoneAndCountry_AreSentCleanedAndNeverLogged()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerName = "  Anna Hakobyan ", PayerPhone = " +374 77 123456 ", BillingCountry = "am" },
            CancellationToken.None);

        using var body = SentBody(harness);
        var metadata = body.RootElement.GetProperty("metadata");
        Assert.Equal("Anna Hakobyan", metadata.GetProperty("buyerName").GetString());
        Assert.Equal("+374 77 123456", metadata.GetProperty("buyerPhone").GetString());
        Assert.Equal("AM", metadata.GetProperty("buyerCountry").GetString());
        Assert.All(
            harness.Logger.Entries,
            entry =>
            {
                Assert.DoesNotContain("Anna", entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("+374", entry.Message, StringComparison.Ordinal);
            });
    }

    /// <summary>
    /// A payer with no name, phone number or country, or with ones that cannot be used, sends none of the members.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoOrUnusablePayerDetails_AreLeftOut()
    {
        var harness = new GatewayHarness();
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));
        ReplyWithInvoice(harness, BtcPaySamples.Invoice("New"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerName = "  ", PayerPhone = "call me", BillingCountry = "ARM" },
            CancellationToken.None);

        foreach (var post in harness.Handler.Requests.Where(request => request.Method == HttpMethod.Post))
        {
            using var body = JsonDocument.Parse(post.Body);
            var metadata = body.RootElement.GetProperty("metadata");
            Assert.False(metadata.TryGetProperty("buyerName", out _));
            Assert.False(metadata.TryGetProperty("buyerPhone", out _));
            Assert.False(metadata.TryGetProperty("buyerCountry", out _));
        }
    }
}
