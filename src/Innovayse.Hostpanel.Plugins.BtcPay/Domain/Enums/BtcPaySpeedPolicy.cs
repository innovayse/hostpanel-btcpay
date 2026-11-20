namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

/// <summary>
/// How many block confirmations BTCPay waits for before it settles an invoice (<c>checkout.speedPolicy</c>). The member
/// names are the words the Greenfield API writes. Values start at 1.
/// </summary>
internal enum BtcPaySpeedPolicy
{
    /// <summary>
    /// One confirmation.
    /// </summary>
    MediumSpeed = 1,

    /// <summary>
    /// Two confirmations.
    /// </summary>
    LowMediumSpeed = 2,

    /// <summary>
    /// Six confirmations.
    /// </summary>
    LowSpeed = 3,
}
