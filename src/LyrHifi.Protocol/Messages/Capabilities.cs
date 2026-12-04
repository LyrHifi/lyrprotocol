using System.Text.Json;
using LyrHifi.Protocol.Json;
namespace LyrHifi.Protocol.Messages;

/// <summary>
/// What a player accepts, declared in <see cref="ControlMessage.Hello"/> and
/// <see cref="ControlMessage.CapabilitiesChanged"/>.
/// </summary>
public sealed record Capabilities : IJsonWritable
{
    /// <summary>Every format tuple the player accepts, without duplicates.</summary>
    public required ValueList<AudioFormat> Formats { get; init; }

    /// <summary>Largest audio data per block the player accepts, at most 256 KiB.</summary>
    public required uint MaxAudioPayload { get; init; }

    /// <summary>Checks the format count, the payload limit and every format.</summary>
    /// <returns><see langword="null"/>, or <see cref="TypeError.InvalidCapabilities"/> for any failure.</returns>
    public TypeError? Validate()
    {
        if (Formats.Count is 0 or > ProtocolLimits.MaxCapabilities
            || MaxAudioPayload is 0 or > ProtocolLimits.MaxAudioData)
        {
            return TypeError.InvalidCapabilities;
        }

        for (var index = 0; index < Formats.Count; index++)
        {
            if (Formats[index].Validate() is not null)
            {
                return TypeError.InvalidCapabilities;
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                if (Formats[earlier] == Formats[index])
                {
                    return TypeError.InvalidCapabilities;
                }
            }
        }

        return null;
    }

    void IJsonWritable.Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.Field("formats"u8, Formats);
        writer.Field("max_audio_payload"u8, MaxAudioPayload);
        writer.WriteEndObject();
    }
}
