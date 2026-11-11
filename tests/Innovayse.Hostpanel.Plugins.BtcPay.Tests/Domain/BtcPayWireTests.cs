using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// Reading BTCPay's status words into enums, where a word nobody knows is never a success.
/// </summary>
public sealed class BtcPayWireTests
{
    /// <summary>
    /// The five invoice statuses BTCPay documents are read in any case.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The name of the expected status member.</param>
    [Theory]
    [InlineData("New", "New")]
    [InlineData("Processing", "Processing")]
    [InlineData("Expired", "Expired")]
    [InlineData("Invalid", "Invalid")]
    [InlineData("Settled", "Settled")]
    [InlineData("settled", "Settled")]
    [InlineData("SETTLED", "Settled")]
    public void Parse_DocumentedStatus_ReadsTheMember(string word, string expected)
    {
        Assert.Equal(Enum.Parse<BtcPayInvoiceStatus>(expected), BtcPayWire.Parse(word, BtcPayInvoiceStatus.Unknown));
    }

    /// <summary>
    /// The additional statuses BTCPay documents are read.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The name of the expected additional status member.</param>
    [Theory]
    [InlineData("None", "None")]
    [InlineData("PaidLate", "PaidLate")]
    [InlineData("PaidPartial", "PaidPartial")]
    [InlineData("Marked", "Marked")]
    [InlineData("Invalid", "Invalid")]
    [InlineData("PaidOver", "PaidOver")]
    public void Parse_DocumentedAdditionalStatus_ReadsTheMember(string word, string expected)
    {
        var member = Enum.Parse<BtcPayAdditionalStatus>(expected);

        Assert.Equal(member, BtcPayWire.Parse(word, BtcPayAdditionalStatus.Unknown));
    }

    /// <summary>
    /// A word that is empty, a number, a list, padded or not a member answers the unknown member, so a status BTCPay
    /// adds later never counts as a success.
    /// </summary>
    /// <param name="word">The word; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Paid")]
    [InlineData("Settled,New")]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData(" Settled")]
    [InlineData("Settled ")]
    [InlineData("Set_tled")]
    [InlineData("something")]
    public void Parse_WordThatIsNotAMember_AnswersUnknown(string? word)
    {
        Assert.Equal(BtcPayInvoiceStatus.Unknown, BtcPayWire.Parse(word, BtcPayInvoiceStatus.Unknown));
    }
}
