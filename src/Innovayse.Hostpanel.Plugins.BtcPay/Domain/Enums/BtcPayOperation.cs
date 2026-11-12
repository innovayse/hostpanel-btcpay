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
}
