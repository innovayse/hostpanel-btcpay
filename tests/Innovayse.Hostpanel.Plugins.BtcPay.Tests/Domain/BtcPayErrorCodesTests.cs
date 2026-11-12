using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// Which error codes are let into a log line or an exception message.
/// </summary>
public sealed class BtcPayErrorCodesTests
{
    /// <summary>
    /// The code of an unknown invoice is the one BTCPay's Greenfield API documents.
    /// </summary>
    [Fact]
    public void InvoiceNotFound_Constant_IsTheGreenfieldCode()
    {
        Assert.Equal("invoice-not-found", BtcPayErrorCodes.InvoiceNotFound);
    }

    /// <summary>
    /// A code of lower case letters, digits, hyphens and underscores is kept as it is.
    /// </summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("invoice-not-found")]
    [InlineData("store-not-found")]
    [InlineData("code_1")]
    public void Normalize_WellShapedCode_IsKept(string code)
    {
        Assert.Equal(code, BtcPayErrorCodes.Normalize(code));
    }

    /// <summary>
    /// A code that is empty, too long or made of anything else is dropped, so free text from a server never reaches a
    /// log.
    /// </summary>
    /// <param name="code">The code; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Invoice-Not-Found")]
    [InlineData("has space")]
    [InlineData("<script>")]
    [InlineData("secret=abc")]
    public void Normalize_BadlyShapedCode_IsDropped(string? code)
    {
        Assert.Null(BtcPayErrorCodes.Normalize(code));
    }

    /// <summary>
    /// A code of 64 characters is kept and one of 65 is dropped.
    /// </summary>
    [Fact]
    public void Normalize_LengthLimit_IsInclusive()
    {
        Assert.NotNull(BtcPayErrorCodes.Normalize(new string('a', 64)));
        Assert.Null(BtcPayErrorCodes.Normalize(new string('a', 65)));
    }
}
