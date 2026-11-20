using Innovayse.Hostpanel.Plugins.BtcPay.Domain;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// The checkout options: the shape of a payment method id and the speed policy words.
/// </summary>
public sealed class BtcPayCheckoutOptionsTests
{
    /// <summary>
    /// The ids BTCPay writes for payment methods are accepted.
    /// </summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("BTC")]
    [InlineData("BTC-CHAIN")]
    [InlineData("BTC-LN")]
    [InlineData("USDT_TRC20")]
    public void IsPaymentMethodId_PaymentMethodId_IsAccepted(string id)
    {
        Assert.True(BtcPayCheckoutOptions.IsPaymentMethodId(id));
    }

    /// <summary>
    /// An empty id, one with a space, a comma or markup, and one that is too long are refused.
    /// </summary>
    /// <param name="id">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BTC CHAIN")]
    [InlineData("BTC,LN")]
    [InlineData("<b>")]
    [InlineData("BTC/LN")]
    public void IsPaymentMethodId_OtherText_IsRefused(string? id)
    {
        Assert.False(BtcPayCheckoutOptions.IsPaymentMethodId(id));
    }

    /// <summary>
    /// An id longer than 64 characters is refused, and one of exactly 64 is accepted.
    /// </summary>
    [Fact]
    public void IsPaymentMethodId_LengthLimit_IsSixtyFour()
    {
        Assert.True(BtcPayCheckoutOptions.IsPaymentMethodId(new string('a', 64)));
        Assert.False(BtcPayCheckoutOptions.IsPaymentMethodId(new string('a', 65)));
    }

    /// <summary>
    /// The three documented speed policy words are read in any case, and nothing else is, a number included.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The name of the policy it reads as, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("MediumSpeed", "MediumSpeed")]
    [InlineData("lowmediumspeed", "LowMediumSpeed")]
    [InlineData("LOWSPEED", "LowSpeed")]
    [InlineData("HighSpeed", null)]
    [InlineData("1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Read_SpeedPolicyWord_IsReadOnlyWhenDocumented(string? word, string? expected)
    {
        Assert.Equal(expected, BtcPaySpeedPolicies.Read(word)?.ToString());
    }
}
