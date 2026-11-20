using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Application;

/// <summary>
/// The settings the gateway reads: what each one defaults to, what is refused and that a refusal never repeats a value.
/// </summary>
public sealed class BtcPayConfigurationTests
{
    /// <summary>
    /// Builds a harness with one setting replaced.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The new value; <see langword="null"/> removes the setting.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness With(string key, string? value)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [key] = value });
    }

    /// <summary>
    /// Without a currency setting the plugin charges in US dollars.
    /// </summary>
    [Fact]
    public void CurrencyCode_NoSetting_IsUsDollars()
    {
        var harness = With(BtcPayConfigKeys.Currency, null);

        Assert.Equal("840", harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// The configured currency is reported as the numeric code the host compares with its invoice, in any case.
    /// </summary>
    /// <param name="alpha">The currency setting.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("EUR", "978")]
    [InlineData("eur", "978")]
    [InlineData(" JPY ", "392")]
    public void CurrencyCode_ConfiguredCurrency_IsItsNumericCode(string alpha, string numeric)
    {
        var harness = With(BtcPayConfigKeys.Currency, alpha);

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// A currency the plugin does not price invoices in, a coin among them, never throws out of the property the host
    /// reads while listing gateways: it answers no code and accepts no currency.
    /// </summary>
    /// <param name="alpha">The currency setting.</param>
    [Theory]
    [InlineData("BTC")]
    [InlineData("XYZ")]
    public void CurrencyCode_UnknownCurrency_AnswersNothingAndAcceptsNoCurrency(string alpha)
    {
        var harness = With(BtcPayConfigKeys.Currency, alpha);

        Assert.Equal(string.Empty, harness.Gateway.CurrencyCode);
        Assert.False(harness.Gateway.AcceptsCurrency("840"));
        Assert.False(harness.Gateway.AcceptsCurrency(string.Empty));
    }

    /// <summary>
    /// A payment cannot be started while the currency setting names a currency the
    /// plugin does not price invoices in, and the message names the currency.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownCurrency_Throws()
    {
        var harness = With(BtcPayConfigKeys.Currency, "BTC");
        var instruction = new PaymentInstruction("ORD-1", 1050, "https://panel.example.com/return", null, null);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Contains("BTC", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The gateway accepts only invoices in the configured currency, through the default the host's contract gives.
    /// </summary>
    [Fact]
    public void AcceptsCurrency_OtherCurrency_IsFalse()
    {
        IPaymentPlugin plugin = With(BtcPayConfigKeys.Currency, "EUR").Gateway;

        Assert.True(plugin.AcceptsCurrency("978"));
        Assert.False(plugin.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A setting that is missing or blank stops the call before anything is sent, and the message names the key.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value; <see langword="null"/> removes the setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(BtcPayConfigKeys.ServerUrl, null)]
    [InlineData(BtcPayConfigKeys.ServerUrl, "  ")]
    [InlineData(BtcPayConfigKeys.StoreId, null)]
    [InlineData(BtcPayConfigKeys.StoreId, "")]
    [InlineData(BtcPayConfigKeys.ApiKey, null)]
    [InlineData(BtcPayConfigKeys.ApiKey, " ")]
    public async Task GetStatusAsync_MissingSetting_ThrowsNamingTheKey(string key, string? value)
    {
        var harness = With(key, value);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Contains(key, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A server address that is not https, names a private host or carries user info is refused before any call, and
    /// the message never repeats the address, because it may hold a password.
    /// </summary>
    /// <param name="address">The server setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://pay.example.com")]
    [InlineData("pay.example.com")]
    [InlineData("https://user:hunter2@pay.example.com")]
    [InlineData("https://localhost")]
    [InlineData("https://192.168.1.10")]
    [InlineData("https://10.0.0.5:8443")]
    [InlineData("https://pay.example.com/?token=hunter2")]
    public async Task GetStatusAsync_UnsafeServerAddress_ThrowsBeforeAnyCall(string address)
    {
        var harness = With(BtcPayConfigKeys.ServerUrl, address);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Contains(BtcPayConfigKeys.ServerUrl, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(address, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A server address is refused for payments too, not only for status reads.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnsafeServerAddress_ThrowsBeforeAnyCall()
    {
        var harness = With(BtcPayConfigKeys.ServerUrl, "https://127.0.0.1");
        var instruction = new PaymentInstruction("ORD-1", 1050, "https://panel.example.com/return", null, null);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A store id that could change a request path is refused before any call.
    /// </summary>
    /// <param name="storeId">The store setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("a b")]
    public async Task GetStatusAsync_MalformedStoreId_ThrowsBeforeAnyCall(string storeId)
    {
        var harness = With(BtcPayConfigKeys.StoreId, storeId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Contains(BtcPayConfigKeys.StoreId, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An API key with a space or a line break is refused before any call, and the message never repeats the key.
    /// </summary>
    /// <param name="apiKey">The key setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("abc def-secret")]
    [InlineData("abc\ndef-secret")]
    public async Task GetStatusAsync_MalformedApiKey_ThrowsWithoutTheKey(string apiKey)
    {
        var harness = With(BtcPayConfigKeys.ApiKey, apiKey);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None));

        Assert.Contains(BtcPayConfigKeys.ApiKey, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("def-secret", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// White space around the settings is ignored, so a pasted trailing space cannot break a working configuration.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SettingsWithSurroundingSpace_AreTrimmed()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [BtcPayConfigKeys.ServerUrl] = " " + BtcPaySamples.ServerUrl + "/ ",
            [BtcPayConfigKeys.StoreId] = " " + BtcPaySamples.StoreId + " ",
            [BtcPayConfigKeys.ApiKey] = " " + GatewayHarness.ApiKey + " ",
        });
        harness.Handler.Reply(
            HttpMethod.Get, BtcPaySamples.InvoicePath, HttpStatusCode.OK, BtcPaySamples.Invoice("New"));

        await harness.Gateway.GetStatusAsync(BtcPaySamples.InvoiceId, CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("token " + GatewayHarness.ApiKey, request.Headers["Authorization"]);
    }
}
