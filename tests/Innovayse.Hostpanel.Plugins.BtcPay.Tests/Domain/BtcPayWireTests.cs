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
    /// <param name="expected">The expected status.</param>
    [Theory]
    [InlineData("New", BtcPayInvoiceStatus.New)]
    [InlineData("Processing", BtcPayInvoiceStatus.Processing)]
    [InlineData("Expired", BtcPayInvoiceStatus.Expired)]
    [InlineData("Invalid", BtcPayInvoiceStatus.Invalid)]
    [InlineData("Settled", BtcPayInvoiceStatus.Settled)]
    [InlineData("settled", BtcPayInvoiceStatus.Settled)]
    [InlineData("SETTLED", BtcPayInvoiceStatus.Settled)]
    public void Parse_DocumentedStatus_ReadsTheMember(string word, BtcPayInvoiceStatus expected)
    {
        Assert.Equal(expected, BtcPayWire.Parse(word, BtcPayInvoiceStatus.Unknown));
    }

    /// <summary>
    /// The additional statuses BTCPay documents are read.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The expected additional status.</param>
    [Theory]
    [InlineData("None", BtcPayAdditionalStatus.None)]
    [InlineData("PaidLate", BtcPayAdditionalStatus.PaidLate)]
    [InlineData("PaidPartial", BtcPayAdditionalStatus.PaidPartial)]
    [InlineData("Marked", BtcPayAdditionalStatus.Marked)]
    [InlineData("Invalid", BtcPayAdditionalStatus.Invalid)]
    [InlineData("PaidOver", BtcPayAdditionalStatus.PaidOver)]
    public void Parse_DocumentedAdditionalStatus_ReadsTheMember(string word, BtcPayAdditionalStatus expected)
    {
        Assert.Equal(expected, BtcPayWire.Parse(word, BtcPayAdditionalStatus.Unknown));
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
