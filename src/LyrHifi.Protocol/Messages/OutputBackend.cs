using System.Text.Json;
using System.Text.Json.Serialization;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// Output backend of the player. It travels in JSON as the name of the backend, such as <c>"alsa"</c>, and an
/// output of the application the player runs in as <c>{"external":{"provider":"…"}}</c>.
/// </summary>
[JsonConverter(typeof(Converter))]
public sealed record OutputBackend : IJsonWritable
{
    /// <summary>The JSON names of the backends, in the order of <see cref="OutputBackendKind"/>.</summary>
    private static readonly JsonEncodedText[] Names =
    [
        JsonEncodedText.Encode("alsa"),
        JsonEncodedText.Encode("oss"),
        JsonEncodedText.Encode("coreaudio"),
        JsonEncodedText.Encode("wasapi"),
        JsonEncodedText.Encode("asio"),
        JsonEncodedText.Encode("stdout"),
        JsonEncodedText.Encode("external"),
    ];

    private OutputBackend(OutputBackendKind kind, string? provider)
    {
        Kind = kind;
        Provider = provider;
    }

    /// <summary>ALSA, on Linux.</summary>
    public static OutputBackend Alsa { get; } = new(OutputBackendKind.Alsa, null);

    /// <summary>OSS, on FreeBSD.</summary>
    public static OutputBackend Oss { get; } = new(OutputBackendKind.Oss, null);

    /// <summary>Core Audio, on macOS.</summary>
    public static OutputBackend CoreAudio { get; } = new(OutputBackendKind.CoreAudio, null);

    /// <summary>WASAPI, on Windows.</summary>
    public static OutputBackend Wasapi { get; } = new(OutputBackendKind.Wasapi, null);

    /// <summary>ASIO, on Windows.</summary>
    public static OutputBackend Asio { get; } = new(OutputBackendKind.Asio, null);

    /// <summary>Raw samples on standard output.</summary>
    public static OutputBackend Stdout { get; } = new(OutputBackendKind.Stdout, null);

    /// <summary>The backend.</summary>
    public OutputBackendKind Kind { get; }

    /// <summary>Name of the output given by the application, for <see cref="OutputBackendKind.External"/>.</summary>
    public string? Provider { get; }

    /// <summary>An output supplied by the application the player runs in, under the name it gives.</summary>
    /// <param name="provider">Name of the output, given by the application.</param>
    /// <returns>The backend.</returns>
    public static OutputBackend External(string provider) => new(OutputBackendKind.External, provider);

    void IJsonWritable.Write(Utf8JsonWriter writer)
    {
        if (Kind != OutputBackendKind.External)
        {
            writer.WriteStringValue(Names[(int)Kind]);
            return;
        }

        writer.WriteStartObject();
        writer.WritePropertyName(Names[(int)OutputBackendKind.External]);
        writer.WriteStartObject();
        writer.Field("provider"u8, Provider);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    /// <summary>
    /// The JSON converter of <see cref="OutputBackend"/>: a backend without fields travels as its name, the external
    /// output as a map from <c>external</c> to its fields.
    /// </summary>
    public sealed class Converter : JsonConverter<OutputBackend>
    {
        /// <inheritdoc />
        public override OutputBackend Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            // A unit variant travels as its name, or as a map from its name to null; the external output as a map
            // from "external" to its fields.
            var isMap = reader.TokenType == JsonTokenType.StartObject;
            if (isMap && (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName))
            {
                throw new JsonException("expected an output backend");
            }

            if (reader.TokenType is not (JsonTokenType.String or JsonTokenType.PropertyName))
            {
                throw new JsonException("expected an output backend");
            }

            var kind = OutputBackendKind.Alsa;
            while (!reader.ValueTextEquals(Names[(int)kind].EncodedUtf8Bytes))
            {
                kind = kind < OutputBackendKind.External ? kind + 1 : throw new JsonException("unknown output backend");
            }

            if (!isMap)
            {
                return kind != OutputBackendKind.External
                    ? new OutputBackend(kind, null)
                    : throw new JsonException("the external output has fields");
            }

            OutputBackend backend;
            reader.Read();
            if (kind != OutputBackendKind.External)
            {
                backend = reader.TokenType == JsonTokenType.Null
                    ? new OutputBackend(kind, null)
                    : throw new JsonException("a unit output backend maps to null");
            }
            else
            {
                if (reader.TokenType != JsonTokenType.StartObject)
                {
                    throw new JsonException("expected the fields of an external output");
                }

                string? provider = null;
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    if (!reader.ValueTextEquals("provider"u8) || provider is not null)
                    {
                        throw new JsonException("unknown or duplicate field of an external output");
                    }

                    reader.Read();
                    provider = reader.TokenType == JsonTokenType.String
                        ? reader.GetString()!
                        : throw new JsonException("expected the provider name");
                }

                backend = External(provider ?? throw new JsonException("missing field provider"));
            }

            if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
            {
                throw new JsonException("an output backend has exactly one key");
            }

            return backend;
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, OutputBackend value, JsonSerializerOptions options) =>
            ((IJsonWritable)value).Write(writer);
    }
}

/// <summary>The output backends a player can run.</summary>
public enum OutputBackendKind
{
    /// <summary>ALSA, on Linux.</summary>
    Alsa,

    /// <summary>OSS, on FreeBSD.</summary>
    Oss,

    /// <summary>Core Audio, on macOS.</summary>
    CoreAudio,

    /// <summary>WASAPI, on Windows.</summary>
    Wasapi,

    /// <summary>ASIO, on Windows.</summary>
    Asio,

    /// <summary>Raw samples on standard output.</summary>
    Stdout,

    /// <summary>An output supplied by the application the player runs in.</summary>
    External,
}
