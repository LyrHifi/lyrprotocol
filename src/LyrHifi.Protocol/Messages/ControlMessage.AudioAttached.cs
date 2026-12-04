using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: the audio connection is bound to the session.</summary>
    public sealed record AudioAttached : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "audio_attached"u8);
            writer.Field("session"u8, Session);
            writer.WriteEndObject();
        }
    }
}
