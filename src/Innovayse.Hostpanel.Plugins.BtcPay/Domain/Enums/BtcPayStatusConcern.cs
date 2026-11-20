namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// Something an invoice read shows that the operator should hear about, beyond the status handed to the host. Values
/// start at 1.
/// </summary>
internal enum BtcPayStatusConcern
{
    /// <summary>
    /// Nothing to report.
    /// </summary>
    None = 1,

    /// <summary>
    /// BTCPay calls the invoice settled, but the answer is not the one asked for, is in another currency, carries no
    /// usable amount or has an additional status that contradicts a settlement, so it was kept pending.
    /// </summary>
    UnusableSettledAnswer = 2,

    /// <summary>
    /// The invoice is expired or invalid, and BTCPay still saw money arrive for it, so the merchant has to resolve it
    /// in BTCPay by hand.
    /// </summary>
    FundsOnDeclinedInvoice = 3,

    /// <summary>
    /// The invoice is settled because the merchant marked it so in BTCPay, not because coins arrived, and it was
    /// reported paid for the full invoice price.
    /// </summary>
    SettledByHand = 4,

    /// <summary>
    /// The invoice is settled and the payer sent more than the price. It is reported paid for the invoice price only, so
    /// the surplus has to be refunded by hand in BTCPay.
    /// </summary>
    OverpaidSettlement = 5,
}
