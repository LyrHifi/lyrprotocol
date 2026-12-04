using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// Session the bridge assigns in <see cref="ControlMessage.Welcome"/>; every later message carries it. It travels in
/// JSON as 32 lower-case hex digits and in audio metadata as 16 raw bytes.
/// </summary>
[JsonConverter(typeof(Converter))]
public readonly record struct SessionId
{
    private readonly UInt128 value;

    private SessionId(UInt128 value) => this.value = value;

    /// <summary>Wraps the raw bytes.</summary>
    /// <param name="bytes">Exactly 16 bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="bytes"/> does not hold exactly 16 bytes.</exception>
    public SessionId(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 16)
        {
            throw new ArgumentException("a session id has 16 bytes", nameof(bytes));
        }

        value = BinaryPrimitives.ReadUInt128BigEndian(bytes);
    }

    /// <summary>Writes the raw bytes, as they travel in audio metadata.</summary>
    /// <param name="destination">At least 16 bytes.</param>
    internal void WriteTo(Span<byte> destination) => BinaryPrimitives.WriteUInt128BigEndian(destination, value);

    /// <summary>Writes the value as 32 lower-case hex digits.</summary>
    /// <param name="writer">The writer.</param>
    internal void Write(Utf8JsonWriter writer) => HexId.Write(writer, value);

    /// <summary>The id as 32 lower-case hex digits.</summary>
    /// <returns>The hex digits.</returns>
    public override string ToString() => value.ToString("x32", null);

    /// <summary>
    /// The JSON converter of <see cref="SessionId"/>: it writes and reads exactly 32 lower-case hex digits.
    /// </summary>
    public sealed class Converter : JsonConverter<SessionId>
    {
        /// <inheritdoc />
        public override SessionId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(HexId.Read(ref reader));

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, SessionId value, JsonSerializerOptions options) =>
            value.Write(writer);
    }
}
