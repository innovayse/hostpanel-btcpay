using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Application;

/// <summary>
/// An invoice read from BTCPay: the status the host gets, and anything the operator should be told about it.
/// </summary>
/// <param name="Status">The status handed to the host.</param>
/// <param name="Concern">
/// What the read shows beyond the status; <see cref="BtcPayStatusConcern.None"/> for nothing.
/// </param>
internal sealed record BtcPayStatusReading(
    GatewayPaymentStatus Status,
    BtcPayStatusConcern Concern = BtcPayStatusConcern.None);
