using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The punctuation characters the Domain rules share.
/// </summary>
public sealed class BtcPayCharactersTests
{
    /// <summary>
    /// Only the hyphen and the underscore count as the punctuation of an id or an error code.
    /// </summary>
    /// <param name="character">The character to test.</param>
    /// <param name="expected">Whether it is expected to count.</param>
    [Theory]
    [InlineData('-', true)]
    [InlineData('_', true)]
    [InlineData('.', false)]
    [InlineData('/', false)]
    [InlineData(' ', false)]
    [InlineData('a', false)]
    [InlineData('7', false)]
    public void IsHyphenOrUnderscore_Character_AcceptsOnlyThoseTwo(char character, bool expected)
    {
        Assert.Equal(expected, BtcPayCharacters.IsHyphenOrUnderscore(character));
    }

    /// <summary>
    /// The path separator is the slash that ends a URL path segment.
    /// </summary>
    [Fact]
    public void PathSeparator_IsTheSlash()
    {
        Assert.Equal('/', BtcPayCharacters.PathSeparator);
    }
}
