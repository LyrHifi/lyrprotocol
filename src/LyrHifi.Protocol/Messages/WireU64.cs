using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// A 64-bit unsigned integer that travels in JSON as a canonical decimal string, so that JavaScript keeps its
/// precision.
/// </summary>
/// <param name="Value">The wrapped value.</param>
[JsonConverter(typeof(Converter))]
public readonly record struct WireU64(ulong Value)
{
    /// <summary>Wraps a value.</summary>
    /// <param name="value">The value to wrap.</param>
    public static implicit operator WireU64(ulong value) => new(value);

    /// <summary>Writes the value as a decimal string.</summary>
    /// <param name="writer">The writer.</param>
    internal void Write(Utf8JsonWriter writer)
    {
        Span<byte> digits = stackalloc byte[20];
        Value.TryFormat(digits, out var length, provider: null);
        writer.WriteStringValue(digits[..length]);
    }

    /// <summary>
    /// The JSON converter of <see cref="WireU64"/>: it writes a decimal string and reads only canonical decimal strings,
    /// digits without a leading zero unless the value is 0.
    /// </summary>
    public sealed class Converter : JsonConverter<WireU64>
    {
        /// <inheritdoc />
        public override WireU64 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException("expected a canonical decimal u64 string");
            }

            // The longest u64 has 20 digits, which take at most 120 bytes escaped.
            if ((reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length) > 120)
            {
                throw new JsonException("decimal u64 out of range");
            }

            Span<byte> digits = stackalloc byte[120];
            var length = reader.CopyString(digits);
            var text = digits[..length];
            if (text.IsEmpty || (text.Length > 1 && text[0] == (byte)'0') || text.ContainsAnyExceptInRange((byte)'0', (byte)'9'))
            {
                throw new JsonException("non-canonical decimal u64");
            }

            return Utf8Parser.TryParse(text, out ulong value, out var consumed) && consumed == text.Length
                ? new WireU64(value)
                : throw new JsonException("decimal u64 out of range");
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, WireU64 value, JsonSerializerOptions options) =>
            value.Write(writer);
    }
}
