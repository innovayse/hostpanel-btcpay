namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// The extra word BTCPay adds to an invoice status, <c>additionalStatus</c>. It says how the payment differs from the
/// plain case. Read with <see cref="BtcPayStatusWords.ReadAdditionalStatus"/>. Values start at 1.
/// </summary>
internal enum BtcPayAdditionalStatus
{
    /// <summary>
    /// A word this plugin does not know; never trusted as a payment.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// Nothing special: BTCPay writes <c>None</c>, and this plugin reads a missing word as the same.
    /// </summary>
    None = 2,

    /// <summary>
    /// The payment arrived after the invoice had expired.
    /// </summary>
    PaidLate = 3,

    /// <summary>
    /// Less than the invoice amount was paid.
    /// </summary>
    PaidPartial = 4,

    /// <summary>
    /// The merchant set the status by hand in BTCPay.
    /// </summary>
    Marked = 5,

    /// <summary>
    /// The invoice was rejected.
    /// </summary>
    Invalid = 6,

    /// <summary>
    /// More than the invoice amount was paid.
    /// </summary>
    PaidOver = 7,
}
