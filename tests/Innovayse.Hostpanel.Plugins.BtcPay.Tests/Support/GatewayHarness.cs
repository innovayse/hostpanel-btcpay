using Innovayse.Hostpanel.Plugins.BtcPay.Application;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

/// <summary>
/// A gateway wired to the fake BTCPay Server with working settings, ready for one test.
/// </summary>
internal sealed class GatewayHarness
{
    /// <summary>
    /// The API key every harness is configured with; tests assert it never leaks.
    /// </summary>
    public const string ApiKey = "btcpay-key-TEST-VALUE-0123456789";

    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="time">The clock the request timeouts run on; the system clock when omitted.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null, TimeProvider? time = null)
    {
        var configuration = BuildConfiguration(overrides);
        Gateway = new BtcPayPaymentGateway(configuration, Logger, new HttpClient(Handler), time ?? TimeProvider.System);
    }

    /// <summary>
    /// Gets the fake BTCPay Server the gateway talks to.
    /// </summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>
    /// Gets the logger the gateway writes to, which keeps every entry for assertions.
    /// </summary>
    public CapturingLogger<BtcPayPaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the gateway under test.
    /// </summary>
    public BtcPayPaymentGateway Gateway { get; }

    /// <summary>
    /// Builds the working settings of a gateway, for a test that constructs the gateway itself.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <returns>The configuration the SDK base class reads the settings from.</returns>
    public static IConfiguration BuildConfiguration(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(BtcPayConfigKeys.ServerUrl)] = BtcPaySamples.ServerUrl,
            [Key(BtcPayConfigKeys.StoreId)] = BtcPaySamples.StoreId,
            [Key(BtcPayConfigKeys.ApiKey)] = ApiKey,
            [Key(BtcPayConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    /// <summary>
    /// Builds the full configuration key of a setting, the way the SDK base class reads it.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{BtcPayPaymentGateway.PluginId}:{name}";
    }
}
