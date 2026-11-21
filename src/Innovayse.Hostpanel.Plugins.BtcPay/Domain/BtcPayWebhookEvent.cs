namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// What a verified BTCPay invoice webhook says: which invoice of which store something happened to. The event type and
/// every other member are left out on purpose, because the plugin never decides a status from a webhook; it only asks
/// the host to read the invoice again.
/// </summary>
/// <param name="InvoiceId">The BTCPay invoice id exactly as the body wrote it; not checked yet.</param>
/// <param name="StoreId">
/// The id of the store the invoice belongs to, exactly as the body wrote it; not checked yet.
/// </param>
internal sealed record BtcPayWebhookEvent(string InvoiceId, string StoreId);
