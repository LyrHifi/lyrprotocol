using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Keepalive, sent by both sides at the interval of <see cref="Welcome"/>.</summary>
    public sealed record Heartbeat : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Value the answer repeats.</summary>
        public required WireU64 Nonce { get; init; }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "heartbeat"u8);
            writer.Field("session"u8, Session);
            writer.Field("nonce"u8, Nonce);
            writer.WriteEndObject();
        }
    }
}
