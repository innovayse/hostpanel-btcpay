using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure;

/// <summary>
/// The options of the client: what they require and that they never print the key.
/// </summary>
public sealed class BtcPayClientOptionsTests
{
    /// <summary>
    /// The key used to prove it is never printed.
    /// </summary>
    private const string ApiKey = "options-key-TEST-VALUE";

    /// <summary>
    /// The description of the options names the server and the store and hides the key.
    /// </summary>
    [Fact]
    public void ToString_Options_HidesTheKey()
    {
        var options = new BtcPayClientOptions("https://pay.example.com", "StoreAbc123", ApiKey);

        var text = options.ToString();

        Assert.DoesNotContain(ApiKey, text, StringComparison.Ordinal);
        Assert.Contains("https://pay.example.com", text, StringComparison.Ordinal);
        Assert.Contains("StoreAbc123", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// An empty server address, store id or key is refused.
    /// </summary>
    /// <param name="serverAddress">The server address.</param>
    /// <param name="storeId">The store id.</param>
    /// <param name="apiKey">The API key.</param>
    [Theory]
    [InlineData("", "StoreAbc123", ApiKey)]
    [InlineData("https://pay.example.com", " ", ApiKey)]
    [InlineData("https://pay.example.com", "StoreAbc123", "")]
    public void Constructor_EmptyValue_Throws(string serverAddress, string storeId, string apiKey)
    {
        Assert.ThrowsAny<ArgumentException>(() => new BtcPayClientOptions(serverAddress, storeId, apiKey));
    }
}
