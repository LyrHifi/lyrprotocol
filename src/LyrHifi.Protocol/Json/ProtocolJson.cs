using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Json;

/// <summary>
/// The JSON of the protocol types for the serializer options and source-generated contexts of other assemblies.
/// </summary>
public static class ProtocolJson
{
    /// <summary>
    /// Resolves <see cref="ControlMessage"/>, its messages and the records and lists they hold to the JSON of the wire,
    /// byte for byte, whatever the naming, escaping and null handling of the options. Combine it ahead of the context of
    /// the consumer with <see cref="JsonTypeInfoResolver.Combine(IJsonTypeInfoResolver[])"/>: it serves the protocol
    /// records and lists, and the context serves the rest, including the protocol enums and value types, which carry
    /// their own converters.
    /// </summary>
    /// <remarks>
    /// Reading follows the contract of the decoder: unknown and duplicate fields are refused, absent or null optional
    /// fields read as null and required fields must be present and non-null.
    /// </remarks>
    public static IJsonTypeInfoResolver TypeInfoResolver { get; } = new WireResolver();

    private sealed class WireResolver : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
        {
            if (!typeof(IJsonWritable).IsAssignableFrom(type))
            {
                return null;
            }

            var info = (JsonTypeInfo)typeof(JsonMetadataServices)
                .GetMethod(nameof(JsonMetadataServices.CreateValueInfo))!
                .MakeGenericMethod(type)
                .Invoke(null, [options, Activator.CreateInstance(typeof(WireConverter<>).MakeGenericType(type))])!;
            // The converter writes and reads the message tag itself.
            info.PolymorphismOptions = null;
            return info;
        }
    }

    /// <summary>
    /// Writes a value with its own writer and reads it with the decoding contract of
    /// <see cref="ProtocolJsonContext"/>; a single message reads as a <see cref="ControlMessage"/> of its type.
    /// </summary>
    /// <typeparam name="T">The protocol type.</typeparam>
    private sealed class WireConverter<T> : JsonConverter<T>
    {
        private readonly JsonTypeInfo decoding = ProtocolJsonContext.Default.GetTypeInfo(
            typeof(ControlMessage).IsAssignableFrom(typeof(T)) ? typeof(ControlMessage) : typeof(T))!;

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize(ref reader, decoding) is T value
                ? value
                : throw new JsonException($"expected {typeof(T).Name}");

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            ((IJsonWritable)value!).Write(writer);
    }
}
