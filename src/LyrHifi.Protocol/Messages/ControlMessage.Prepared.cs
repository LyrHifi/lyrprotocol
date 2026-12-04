using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: the device opened for the epoch.</summary>
    public sealed record Prepared : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>The format of <see cref="Prepare"/>.</summary>
        public required AudioFormat Format { get; init; }

        /// <summary>The latency of <see cref="Prepare"/>.</summary>
        public required WireU64 LatencyUnits { get; init; }

        /// <summary>The output the player opened.</summary>
        public required OutputDevice Output { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch) ?? Format.Validate() ?? Output.Validate();

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "prepared"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("format"u8, Format);
            writer.Field("latency_units"u8, LatencyUnits);
            writer.Field("output"u8, Output);
            writer.WriteEndObject();
        }
    }
}
