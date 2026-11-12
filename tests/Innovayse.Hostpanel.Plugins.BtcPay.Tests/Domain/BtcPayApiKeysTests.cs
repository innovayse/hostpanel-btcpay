using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The shape check of an API key before it goes into a header.
/// </summary>
public sealed class BtcPayApiKeysTests
{
    /// <summary>
    /// A key of visible ASCII characters is accepted.
    /// </summary>
    /// <param name="apiKey">The key.</param>
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef01234567")]
    [InlineData("abc-DEF_xyz~!")]
    public void IsWellFormed_VisibleAscii_IsTrue(string apiKey)
    {
        Assert.True(BtcPayApiKeys.IsWellFormed(apiKey));
    }

    /// <summary>
    /// A key that is empty or holds a space, a control character or a character outside ASCII is refused.
    /// </summary>
    /// <param name="apiKey">The key; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("ab cd")]
    [InlineData("ab\ncd")]
    [InlineData("ab\tcd")]
    [InlineData("ab\u007Fcd")]
    [InlineData("\u043A\u043B\u044E\u0447")]
    public void IsWellFormed_EmptyOrUnsafeCharacters_IsFalse(string? apiKey)
    {
        Assert.False(BtcPayApiKeys.IsWellFormed(apiKey));
    }
}
