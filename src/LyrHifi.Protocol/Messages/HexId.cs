using System.Text.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// The JSON form of the 16-byte identifiers <see cref="SessionId"/> and <see cref="AudioToken"/>: exactly 32
/// lower-case hexadecimal digits.
/// </summary>
internal static class HexId
{
    /// <summary>Reads 32 lower-case hex digits into a big-endian 128-bit value.</summary>
    /// <param name="reader">A reader on a JSON string.</param>
    /// <returns>The value of the digits.</returns>
    /// <exception cref="JsonException">The token is not a string of exactly 32 lower-case hex digits.</exception>
    public static UInt128 Read(ref Utf8JsonReader reader)
    {
        // 32 digits take at most 192 bytes escaped.
        if (reader.TokenType != JsonTokenType.String
            || (reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length) > 192)
        {
            throw new JsonException("expected exactly 32 lowercase hexadecimal characters");
        }

        Span<byte> text = stackalloc byte[192];
        var length = reader.CopyString(text);
        if (length != 32)
        {
            throw new JsonException("expected exactly 32 lowercase hexadecimal characters");
        }

        UInt128 value = 0;
        foreach (var digit in text[..32])
        {
            var nibble = digit switch
            {
                >= (byte)'0' and <= (byte)'9' => digit - '0',
                >= (byte)'a' and <= (byte)'f' => digit - 'a' + 10,
                _ => throw new JsonException("non-canonical hex"),
            };
            value = (value << 4) | (uint)nibble;
        }

        return value;
    }

    /// <summary>Writes a 128-bit value as 32 lower-case hex digits.</summary>
    /// <param name="writer">The writer of the JSON string.</param>
    /// <param name="value">The value.</param>
    public static void Write(Utf8JsonWriter writer, UInt128 value)
    {
        Span<byte> text = stackalloc byte[32];
        value.TryFormat(text, out _, "x32", provider: null);
        writer.WriteStringValue(text);
    }
}
