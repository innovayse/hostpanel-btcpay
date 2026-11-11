using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Domain;

/// <summary>
/// Reading BTCPay's status words into enums: exact words only, and a word nobody knows is never a success.
/// </summary>
public sealed class BtcPayStatusWordsTests
{
    /// <summary>
    /// The five invoice statuses BTCPay documents and the member each one is read as.
    /// </summary>
    private static readonly (string Word, BtcPayInvoiceStatus Member)[] InvoiceStatuses =
    [
        ("New", BtcPayInvoiceStatus.New),
        ("Processing", BtcPayInvoiceStatus.Processing),
        ("Expired", BtcPayInvoiceStatus.Expired),
        ("Invalid", BtcPayInvoiceStatus.Invalid),
        ("Settled", BtcPayInvoiceStatus.Settled),
    ];

    /// <summary>
    /// The six additional statuses BTCPay documents and the member each one is read as.
    /// </summary>
    private static readonly (string Word, BtcPayAdditionalStatus Member)[] AdditionalStatuses =
    [
        ("None", BtcPayAdditionalStatus.None),
        ("PaidLate", BtcPayAdditionalStatus.PaidLate),
        ("PaidPartial", BtcPayAdditionalStatus.PaidPartial),
        ("Marked", BtcPayAdditionalStatus.Marked),
        ("Invalid", BtcPayAdditionalStatus.Invalid),
        ("PaidOver", BtcPayAdditionalStatus.PaidOver),
    ];

    /// <summary>
    /// Every documented invoice status word is read as its member.
    /// </summary>
    [Fact]
    public void ReadInvoiceStatus_DocumentedWord_ReadsTheMember()
    {
        foreach (var (word, member) in InvoiceStatuses)
        {
            Assert.Equal(member, BtcPayStatusWords.ReadInvoiceStatus(word));
        }
    }

    /// <summary>
    /// Every documented additional status word is read as its member.
    /// </summary>
    [Fact]
    public void ReadAdditionalStatus_DocumentedWord_ReadsTheMember()
    {
        foreach (var (word, member) in AdditionalStatuses)
        {
            Assert.Equal(member, BtcPayStatusWords.ReadAdditionalStatus(word));
        }
    }

    /// <summary>
    /// A word that is empty, in another case, a number, a list, padded or not a member answers the unknown member, so a
    /// status BTCPay adds later, or writes in a way it never does, never counts as a success.
    /// </summary>
    /// <param name="word">The word; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("settled")]
    [InlineData("SETTLED")]
    [InlineData("sETTLED")]
    [InlineData("new")]
    [InlineData("Paid")]
    [InlineData("Settled,New")]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData(" Settled")]
    [InlineData("Settled ")]
    [InlineData("Set_tled")]
    [InlineData("something")]
    public void ReadInvoiceStatus_WordThatIsNotExactlyAMember_AnswersUnknown(string? word)
    {
        Assert.Equal(BtcPayInvoiceStatus.Unknown, BtcPayStatusWords.ReadInvoiceStatus(word));
    }

    /// <summary>
    /// An additional status word that is empty, in another case, a number, a list, padded or not a member answers the
    /// unknown member.
    /// </summary>
    /// <param name="word">The word; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("none")]
    [InlineData("paidlate")]
    [InlineData("PAIDOVER")]
    [InlineData("Marked,PaidLate")]
    [InlineData("4")]
    [InlineData(" None")]
    [InlineData("Surprise")]
    public void ReadAdditionalStatus_WordThatIsNotExactlyAMember_AnswersUnknown(string? word)
    {
        Assert.Equal(BtcPayAdditionalStatus.Unknown, BtcPayStatusWords.ReadAdditionalStatus(word));
    }

    /// <summary>
    /// A word of the other enum is not read: <c>PaidLate</c> is no invoice status and <c>Settled</c> is no additional
    /// status.
    /// </summary>
    [Fact]
    public void Read_WordOfTheOtherEnum_AnswersUnknown()
    {
        Assert.Equal(BtcPayInvoiceStatus.Unknown, BtcPayStatusWords.ReadInvoiceStatus("PaidLate"));
        Assert.Equal(BtcPayAdditionalStatus.Unknown, BtcPayStatusWords.ReadAdditionalStatus("Settled"));
    }
}
