using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: pauses for <see cref="DurationMs"/>.</summary>
    public sealed record PauseFor : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Nonzero id, growing within the epoch.</summary>
        public required WireU64 CommandId { get; init; }

        /// <summary>Length of the pause, in milliseconds.</summary>
        public required uint DurationMs { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch) ?? RequireCommand(CommandId);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "pause_for"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("command_id"u8, CommandId);
            writer.Field("duration_ms"u8, DurationMs);
            writer.WriteEndObject();
        }
    }
}
