using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge, first message on the audio connection.</summary>
    public sealed record AttachAudio : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The token of <see cref="Welcome"/>.</summary>
        public required AudioToken AudioToken { get; init; }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "attach_audio"u8);
            writer.Field("session"u8, Session);
            writer.Field("audio_token"u8, AudioToken);
            writer.WriteEndObject();
        }
    }
}
