namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>The payout state words of the Greenfield API that the refund reading acts on.</summary>
internal static class BtcPayPayoutStates
{
    /// <summary>The payout was paid: the money left the store.</summary>
    public const string Completed = "Completed";

    /// <summary>The payout was cancelled and pays nothing.</summary>
    public const string Cancelled = "Cancelled";
}
