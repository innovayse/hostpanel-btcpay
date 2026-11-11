namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// The names of the operations this plugin performs against BTCPay, written once so a log line, an exception message
/// and a caller agree on them.
/// </summary>
internal static class BtcPayOperations
{
    /// <summary>
    /// Creating the invoice the payer pays.
    /// </summary>
    public const string CreateInvoice = "create invoice";

    /// <summary>
    /// Reading an invoice.
    /// </summary>
    public const string GetInvoice = "get invoice";
}
