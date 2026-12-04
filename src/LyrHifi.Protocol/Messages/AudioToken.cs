using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// Token that binds the audio connection to its control session. It travels in JSON as 32 lower-case hex digits.
/// </summary>
[JsonConverter(typeof(Converter))]
public readonly record struct AudioToken
{
    private readonly UInt128 value;

    private AudioToken(UInt128 value) => this.value = value;

    /// <summary>Wraps the raw bytes.</summary>
    /// <param name="bytes">Exactly 16 bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="bytes"/> does not hold exactly 16 bytes.</exception>
    public AudioToken(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 16)
        {
            throw new ArgumentException("an audio token has 16 bytes", nameof(bytes));
        }

        value = BinaryPrimitives.ReadUInt128BigEndian(bytes);
    }

    /// <summary>Writes the value as 32 lower-case hex digits.</summary>
    /// <param name="writer">The writer.</param>
    internal void Write(Utf8JsonWriter writer) => HexId.Write(writer, value);

    /// <summary>The token as 32 lower-case hex digits.</summary>
    /// <returns>The hex digits.</returns>
    public override string ToString() => value.ToString("x32", null);

    /// <summary>
    /// The JSON converter of <see cref="AudioToken"/>: it writes and reads exactly 32 lower-case hex digits.
    /// </summary>
    public sealed class Converter : JsonConverter<AudioToken>
    {
        /// <inheritdoc />
        public override AudioToken Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(HexId.Read(ref reader));

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, AudioToken value, JsonSerializerOptions options) =>
            value.Write(writer);
    }
}
