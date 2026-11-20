using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// What the merchant chose about how an invoice is paid, the optional members of the Greenfield <c>checkout</c> object.
/// A member left <see langword="null"/> (or an empty list) is not sent, so the store setting applies.
/// </summary>
/// <param name="PaymentTolerance">
/// The percentage of the price (0 to 100) that may be missing for the invoice to still count as paid, so a small
/// shortfall caused by network fees does not end as a partial payment.
/// </param>
/// <param name="ExpirationMinutes">The minutes an unpaid invoice stays open.</param>
/// <param name="MonitoringMinutes">The minutes BTCPay keeps watching an expired invoice for a late payment.</param>
/// <param name="SpeedPolicy">The confirmations to wait for before the invoice is settled.</param>
/// <param name="DefaultPaymentMethod">The payment method the checkout page opens with.</param>
/// <param name="PaymentMethods">The payment methods the payer may choose from; empty leaves it to the store.</param>
internal sealed record BtcPayCheckoutOptions(
    decimal? PaymentTolerance,
    int? ExpirationMinutes,
    int? MonitoringMinutes,
    BtcPaySpeedPolicy? SpeedPolicy,
    string? DefaultPaymentMethod,
    IReadOnlyList<string> PaymentMethods)
{
    /// <summary>
    /// The longest payment method id accepted, in characters.
    /// </summary>
    private const int MaxPaymentMethodLength = 64;

    /// <summary>
    /// Tells whether a text has the shape of a BTCPay payment method id, such as <c>BTC</c>, <c>BTC-CHAIN</c> or
    /// <c>BTC-LN</c>: 1 to 64 ASCII letters, digits, hyphens and underscores. The shape only; BTCPay refuses a method
    /// the store has not enabled when the invoice is created.
    /// </summary>
    /// <param name="id">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text can be sent as a payment method id.</returns>
    public static bool IsPaymentMethodId(string? id)
    {
        return id is { Length: > 0 and <= MaxPaymentMethodLength }
            && id.All(c => char.IsAsciiLetterOrDigit(c) || BtcPayCharacters.IsHyphenOrUnderscore(c));
    }
}
