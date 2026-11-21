using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The shared text cut: to a length, and never through the middle of a surrogate pair.
/// </summary>
public sealed class BtcPayTextTests
{
    /// <summary>
    /// A text within the limit is returned as it is.
    /// </summary>
    [Fact]
    public void Truncate_TextWithinTheLimit_IsUnchanged()
    {
        Assert.Equal("abc", BtcPayText.Truncate("abc", 3));
    }

    /// <summary>
    /// A longer text is cut to the limit.
    /// </summary>
    [Fact]
    public void Truncate_LongerText_IsCutToTheLimit()
    {
        Assert.Equal("ab", BtcPayText.Truncate("abc", 2));
    }

    /// <summary>
    /// A cut that would fall between the two halves of a pair drops the pair whole.
    /// </summary>
    [Fact]
    public void Truncate_CutInsideASurrogatePair_DropsTheWholePair()
    {
        Assert.Equal("a", BtcPayText.Truncate("a\U0001F600b", 2));
    }

    /// <summary>
    /// A cut right after a complete pair keeps it.
    /// </summary>
    [Fact]
    public void Truncate_CutAfterASurrogatePair_KeepsIt()
    {
        Assert.Equal("a\U0001F600", BtcPayText.Truncate("a\U0001F600b", 3));
    }

    /// <summary>
    /// No text is no answer: a null value is refused.
    /// </summary>
    [Fact]
    public void Truncate_NullText_IsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => BtcPayText.Truncate(null!, 3));
    }
}
