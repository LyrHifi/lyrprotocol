using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: opens a new epoch in <see cref="Format"/>.</summary>
    public sealed record Prepare : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Format of the audio of the epoch.</summary>
        public required AudioFormat Format { get; init; }

        /// <summary>Position of the first audio block.</summary>
        public required WireU64 StartPosition { get; init; }

        /// <summary>
        /// Output units that, from <see cref="StartPosition"/>, precede the content the epoch starts from: the common
        /// delay of the DSP chain.
        /// </summary>
        public required WireU64 LatencyUnits { get; init; }

        /// <summary>
        /// Identifies the conversion and the profile the epoch is processed with, and changes whenever either changes:
        /// an output kept open for an epoch of another value reopens.
        /// </summary>
        public required WireU64 Processing { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch) ?? Format.Validate();

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "prepare"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("format"u8, Format);
            writer.Field("start_position"u8, StartPosition);
            writer.Field("latency_units"u8, LatencyUnits);
            writer.Field("processing"u8, Processing);
            writer.WriteEndObject();
        }
    }
}
