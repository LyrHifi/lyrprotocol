using System.Buffers;
using System.Text;
using System.Text.Json;
using LyrHifi.Protocol.Framing;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Json;

/// <summary>
/// Writes the fields of the control JSON. A null optional field is written as <c>null</c>, as serde does.
/// </summary>
internal static class JsonFields
{
    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, uint value) =>
        writer.WriteNumber(name, value);

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, ushort value) =>
        writer.WriteNumber(name, (uint)value);

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, int value) =>
        writer.WriteNumber(name, value);

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, bool value) =>
        writer.WriteBoolean(name, value);

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, uint? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, WireU64 value)
    {
        writer.WritePropertyName(name);
        value.Write(writer);
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, WireU64? value)
    {
        writer.WritePropertyName(name);
        if (value is { } number)
        {
            number.Write(writer);
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, SessionId value)
    {
        writer.WritePropertyName(name);
        value.Write(writer);
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, AudioToken value)
    {
        writer.WritePropertyName(name);
        value.Write(writer);
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, string? value)
    {
        writer.WritePropertyName(name);
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.SerdeString(value);
        }
    }

    public static void Field<T>(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, T value) where T : struct, Enum
    {
        writer.WritePropertyName(name);
        SnakeCaseEnum<T>.Write(writer, value);
    }

    public static void Field<T>(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, T? value) where T : struct, Enum
    {
        writer.WritePropertyName(name);
        if (value is { } member)
        {
            SnakeCaseEnum<T>.Write(writer, member);
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    public static void Field(this Utf8JsonWriter writer, ReadOnlySpan<byte> name, IJsonWritable? value)
    {
        writer.WritePropertyName(name);
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            value.Write(writer);
        }
    }

    /// <summary>
    /// Writes a string value with the escaping of serde_json, the JSON library of the Rust components: <c>"</c> and
    /// <c>\</c> escaped, control characters below U+0020 as <c>\b</c>, <c>\t</c>, <c>\n</c>, <c>\f</c>, <c>\r</c> or
    /// <c>\u00xx</c> in lower-case hex, every other character as raw UTF-8. The control JSON of both sides is then the
    /// same byte for byte.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The string.</param>
    /// <exception cref="ProtocolException">
    /// <see cref="ProtocolError.FrameTooLarge"/> when the string alone exceeds
    /// <see cref="ProtocolLimits.MaxControlBody"/>.
    /// </exception>
    public static void SerdeString(this Utf8JsonWriter writer, string value)
    {
        var utf8Length = Encoding.UTF8.GetByteCount(value);
        if (utf8Length > ProtocolLimits.MaxControlBody)
        {
            throw new ProtocolException(ProtocolError.FrameTooLarge);
        }

        // The UTF-8 bytes, then the quotes and at most six bytes for every input byte.
        var rented = ArrayPool<byte>.Shared.Rent(2 + utf8Length * 7);
        try
        {
            var utf8 = rented.AsSpan(0, utf8Length);
            Encoding.UTF8.GetBytes(value, utf8);
            var output = rented.AsSpan(utf8Length);
            var used = 0;
            output[used++] = (byte)'"';
            foreach (var current in utf8)
            {
                var escape = current switch
                {
                    (byte)'"' => (byte)'"',
                    (byte)'\\' => (byte)'\\',
                    (byte)'\b' => (byte)'b',
                    (byte)'\t' => (byte)'t',
                    (byte)'\n' => (byte)'n',
                    (byte)'\f' => (byte)'f',
                    (byte)'\r' => (byte)'r',
                    < 0x20 => (byte)'u',
                    _ => (byte)0,
                };
                if (escape == 0)
                {
                    output[used++] = current;
                    continue;
                }

                output[used++] = (byte)'\\';
                output[used++] = escape;
                if (escape == (byte)'u')
                {
                    output[used++] = (byte)'0';
                    output[used++] = (byte)'0';
                    output[used++] = (byte)"0123456789abcdef"[current >> 4];
                    output[used++] = (byte)"0123456789abcdef"[current & 0x0f];
                }
            }

            output[used++] = (byte)'"';
            writer.WriteRawValue(output[..used], skipInputValidation: true);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}
