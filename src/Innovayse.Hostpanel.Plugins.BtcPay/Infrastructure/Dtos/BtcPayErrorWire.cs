using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// The body of a failed call: an object with a <c>code</c>. A validation failure is a list instead, which does not read
/// as this record.
/// </summary>
/// <param name="Code">The error code, for example <c>invoice-not-found</c>.</param>
internal sealed record BtcPayErrorWire([property: JsonPropertyName("code")] string? Code);
