using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Dtos;

/// <summary>
/// Reads an amount as the exact text BTCPay wrote, whether it wrote a JSON string or a JSON number. A number is never
/// turned into a binary floating point value on the way, so the digits arrive as BTCPay wrote them.
/// </summary>
internal sealed class BtcPayAmountTextConverter : JsonConverter<string?>
{
    /// <inheritdoc/>
    /// <exception cref="JsonException">The value is neither a string nor a number.</exception>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => Encoding.UTF8.GetString(reader.ValueSpan),
            _ => throw new JsonException("An amount must be a string or a number."),
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
