using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Reads the speed policy words of the Greenfield API.
/// </summary>
internal static class BtcPaySpeedPolicies
{
    /// <summary>
    /// Every speed policy word BTCPay documents, compared without regard to case.
    /// </summary>
    private static readonly Dictionary<string, BtcPaySpeedPolicy> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(BtcPaySpeedPolicy.MediumSpeed)] = BtcPaySpeedPolicy.MediumSpeed,
        [nameof(BtcPaySpeedPolicy.LowMediumSpeed)] = BtcPaySpeedPolicy.LowMediumSpeed,
        [nameof(BtcPaySpeedPolicy.LowSpeed)] = BtcPaySpeedPolicy.LowSpeed,
    };

    /// <summary>
    /// Reads a speed policy word.
    /// </summary>
    /// <param name="word">The word, in any case; may be <see langword="null"/>.</param>
    /// <returns>The policy, or <see langword="null"/> for any other text, a number included.</returns>
    public static BtcPaySpeedPolicy? Read(string? word)
    {
        return word is not null && Words.TryGetValue(word, out var policy) ? policy : null;
    }
}
