using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>
    /// Bridge to player: no audio follows past <see cref="NextSequence"/> and <see cref="EndPosition"/>, the exclusive
    /// end.
    /// </summary>
    public sealed record EndOfStream : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Sequence of the block after the last one.</summary>
        public required WireU64 NextSequence { get; init; }

        /// <summary>Position after the last unit.</summary>
        public required WireU64 EndPosition { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "end_of_stream"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("next_sequence"u8, NextSequence);
            writer.Field("end_position"u8, EndPosition);
            writer.WriteEndObject();
        }
    }
}
