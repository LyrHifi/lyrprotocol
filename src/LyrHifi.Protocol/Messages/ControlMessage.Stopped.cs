using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: answers <see cref="Stop"/> with the position reached.</summary>
    public sealed record Stopped : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Position presented at the DAC when the epoch closed.</summary>
        public required WireU64 Position { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "stopped"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("position"u8, Position);
            writer.WriteEndObject();
        }
    }
}
