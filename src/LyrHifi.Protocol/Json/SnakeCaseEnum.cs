using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LyrHifi.Protocol.Json;

/// <summary>
/// The JSON names of an enum: the snake_case of each member name.
/// </summary>
/// <typeparam name="T">The enum type.</typeparam>
internal static class SnakeCaseEnum<T> where T : struct, Enum
{
    private static readonly T[] Values = Enum.GetValues<T>();
    private static readonly JsonEncodedText[] Names = Array.ConvertAll(Values, value =>
    {
        // An underscore before every upper-case letter but the first, then all lower case.
        var member = value.ToString();
        var name = new StringBuilder(member.Length + 4);
        for (var position = 0; position < member.Length; position++)
        {
            if (position > 0 && char.IsAsciiLetterUpper(member[position]))
            {
                name.Append('_');
            }

            name.Append(char.ToLowerInvariant(member[position]));
        }

        return JsonEncodedText.Encode(name.ToString());
    });

    /// <summary>Reads exactly one of the names: other spellings and numbers fail.</summary>
    /// <param name="reader">A reader on the value.</param>
    /// <returns>The member.</returns>
    /// <exception cref="JsonException">The value is not one of the names.</exception>
    public static T Read(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            for (var index = 0; index < Names.Length; index++)
            {
                if (reader.ValueTextEquals(Names[index].EncodedUtf8Bytes))
                {
                    return Values[index];
                }
            }
        }

        throw new JsonException("unknown " + typeof(T).Name);
    }

    /// <summary>Writes the name of a member as a string value.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The member.</param>
    public static void Write(Utf8JsonWriter writer, T value) =>
        writer.WriteStringValue(Names[Array.IndexOf(Values, value)]);
}

/// <summary>
/// Reads and writes an enum as the snake_case of its member names.
/// </summary>
/// <typeparam name="T">The enum type.</typeparam>
public sealed class SnakeCaseEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    /// <inheritdoc />
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        SnakeCaseEnum<T>.Read(ref reader);

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        SnakeCaseEnum<T>.Write(writer, value);
}
