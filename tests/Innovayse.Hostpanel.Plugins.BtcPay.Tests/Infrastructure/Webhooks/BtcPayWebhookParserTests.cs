using System.Text;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Webhooks;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests.Infrastructure.Webhooks;

/// <summary>
/// Reading the invoice and the store out of a verified webhook body.
/// </summary>
public sealed class BtcPayWebhookParserTests
{
    /// <summary>
    /// The parser under test.
    /// </summary>
    private readonly BtcPayWebhookParser _parser = new();

    /// <summary>
    /// Parses a body given as text.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>What the parser read, or <see langword="null"/>.</returns>
    private BtcPayWebhookEvent? Parse(string body)
    {
        return _parser.Parse(Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// A body as BTCPay writes it gives the invoice id and the store id, whatever the event type and the other members.
    /// </summary>
    /// <param name="type">The event type.</param>
    [Theory]
    [InlineData("InvoiceSettled")]
    [InlineData("InvoiceExpired")]
    [InlineData("InvoiceReceivedPayment")]
    [InlineData("SomethingThePluginDoesNotKnow")]
    public void Parse_WellFormedBody_GivesTheInvoiceAndTheStore(string type)
    {
        var parsed = Parse(BtcPayWebhookSamples.Body(type: type));

        Assert.Equal(new BtcPayWebhookEvent(BtcPaySamples.InvoiceId, BtcPaySamples.StoreId), parsed);
    }

    /// <summary>
    /// A body that names no invoice or no store, or names an empty one, reads as nothing.
    /// </summary>
    /// <param name="invoiceId">The invoice id; <see langword="null"/> writes a JSON null.</param>
    /// <param name="storeId">The store id; <see langword="null"/> writes a JSON null.</param>
    [Theory]
    [InlineData(null, "StoreAbc123")]
    [InlineData("", "StoreAbc123")]
    [InlineData("InvoiceAbc123", null)]
    [InlineData("InvoiceAbc123", "")]
    public void Parse_MissingInvoiceOrStore_IsNull(string? invoiceId, string? storeId)
    {
        Assert.Null(Parse(BtcPayWebhookSamples.Body(invoiceId, storeId)));
    }

    /// <summary>
    /// A body without the members, or with members that are not text, reads as nothing.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"invoiceId\":5,\"storeId\":\"StoreAbc123\"}")]
    [InlineData("{\"invoiceId\":\"InvoiceAbc123\",\"storeId\":{\"id\":1}}")]
    [InlineData("{\"invoiceId\":[\"InvoiceAbc123\"],\"storeId\":\"StoreAbc123\"}")]
    public void Parse_MembersMissingOrNotText_IsNull(string body)
    {
        Assert.Null(Parse(body));
    }

    /// <summary>
    /// A body that is not JSON, is empty, or is JSON of another shape reads as nothing and never throws.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"invoiceId\":")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"text\"")]
    public void Parse_BodyThatIsNotAnObject_IsNull(string body)
    {
        Assert.Null(Parse(body));
    }
}
