namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// The status of a BTCPay invoice as the Greenfield API words it: <c>New</c>, <c>Processing</c>, <c>Expired</c>,
/// <c>Invalid</c> and <c>Settled</c>. Read with <see cref="BtcPayStatusWords.ReadInvoiceStatus"/>. Values start at 1.
/// </summary>
internal enum BtcPayInvoiceStatus
{
    /// <summary>
    /// A status this plugin does not know; treated as not finished.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The invoice is open and waits for the payer to pay.
    /// </summary>
    New = 2,

    /// <summary>
    /// A payment was seen and waits for the confirmations the store requires.
    /// </summary>
    Processing = 3,

    /// <summary>
    /// The invoice ran out of time before it was settled.
    /// </summary>
    Expired = 4,

    /// <summary>
    /// The invoice cannot be paid any more: the store or its merchant rejected it.
    /// </summary>
    Invalid = 5,

    /// <summary>
    /// The payment is confirmed to the store's rules and the invoice is complete.
    /// </summary>
    Settled = 6,
}
