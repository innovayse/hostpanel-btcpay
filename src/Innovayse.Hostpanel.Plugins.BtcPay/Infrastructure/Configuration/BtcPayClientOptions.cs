namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;

/// <summary>
/// The server, the store and the API key a <see cref="BtcPayApiClient"/> calls BTCPay with.
/// </summary>
internal sealed class BtcPayClientOptions
{
    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="serverAddress">The normalized address of the merchant's server, without a trailing slash.</param>
    /// <param name="storeId">The id of the store the invoices belong to.</param>
    /// <param name="apiKey">The API key of the merchant's server.</param>
    /// <exception cref="ArgumentException">A value is empty.</exception>
    public BtcPayClientOptions(string serverAddress, string storeId, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(storeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        ServerAddress = serverAddress;
        StoreId = storeId;
        ApiKey = apiKey;
    }

    /// <summary>
    /// Gets the normalized address of the merchant's server, without a trailing slash.
    /// </summary>
    public string ServerAddress { get; }

    /// <summary>
    /// Gets the id of the store the invoices belong to.
    /// </summary>
    public string StoreId { get; }

    /// <summary>
    /// Gets the API key; never written to a log or an exception message.
    /// </summary>
    public string ApiKey { get; }

    /// <summary>
    /// Describes the options without the key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"BtcPayClientOptions {{ ServerAddress = {ServerAddress}, StoreId = {StoreId}, ApiKey = *** }}";
    }
}
