using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The shape check of the ids that go into a request path.
/// </summary>
public sealed class BtcPayIdentifiersTests
{
    /// <summary>
    /// Letters, digits, hyphens and underscores up to the length limit are accepted.
    /// </summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("StoreAbc123")]
    [InlineData("a-b_c")]
    [InlineData("X")]
    public void IsWellFormed_AlphanumericId_IsTrue(string id)
    {
        Assert.True(BtcPayIdentifiers.IsWellFormed(id));
    }

    /// <summary>
    /// The longest id is accepted, and one character more is refused.
    /// </summary>
    [Fact]
    public void IsWellFormed_LengthLimit_IsInclusive()
    {
        Assert.True(BtcPayIdentifiers.IsWellFormed(new string('a', BtcPayIdentifiers.MaxLength)));
        Assert.False(BtcPayIdentifiers.IsWellFormed(new string('a', BtcPayIdentifiers.MaxLength + 1)));
    }

    /// <summary>
    /// An id that is empty or could change a request path or query is refused.
    /// </summary>
    /// <param name="id">The id; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("a.b")]
    [InlineData("a b")]
    [InlineData("a?b")]
    [InlineData("a%2Fb")]
    [InlineData("caf\u00E9")]
    public void IsWellFormed_EmptyOrPathCharacters_IsFalse(string? id)
    {
        Assert.False(BtcPayIdentifiers.IsWellFormed(id));
    }
}
