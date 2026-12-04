using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: answers <see cref="SetLogLevel"/>.</summary>
    public sealed record LogLevelApplied : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Nonzero id chosen by the bridge; the answer carries it back.</summary>
        public required WireU64 RequestId { get; init; }

        /// <summary>The level set.</summary>
        public required LogLevel Level { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireRequest(RequestId);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "log_level_applied"u8);
            writer.Field("session"u8, Session);
            writer.Field("request_id"u8, RequestId);
            writer.Field("level"u8, Level);
            writer.WriteEndObject();
        }
    }
}
