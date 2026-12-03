namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// The operations this plugin performs against BTCPay, so a log line, an exception message and a caller agree on them.
/// Values start at 1.
/// </summary>
internal enum BtcPayOperation
{
    /// <summary>
    /// Creating the invoice the payer pays.
    /// </summary>
    CreateInvoice = 1,

    /// <summary>
    /// Reading an invoice.
    /// </summary>
    GetInvoice = 2,

    /// <summary>
    /// Looking for the invoices the server already holds for an order number.
    /// </summary>
    FindInvoices = 3,

    /// <summary>
    /// Checking that the API key is accepted.
    /// </summary>
    CheckApiKey = 4,

    /// <summary>
    /// Listing the payment methods the store has enabled.
    /// </summary>
    GetPaymentMethods = 5,

    /// <summary>
    /// Refunding an invoice, which creates a pull payment the payee claims.
    /// </summary>
    RefundInvoice = 6,

    /// <summary>
    /// Listing the pull payments of the store, to find the one a refund already created.
    /// </summary>
    FindPullPayments = 7,

    /// <summary>
    /// Reading a pull payment.
    /// </summary>
    GetPullPayment = 8,

    /// <summary>
    /// Reading the payouts of a pull payment.
    /// </summary>
    GetPayouts = 9,
}
