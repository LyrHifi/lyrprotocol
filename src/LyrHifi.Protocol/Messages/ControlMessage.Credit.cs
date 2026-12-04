using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: cumulative permission to send audio data bytes.</summary>
    public sealed record Credit : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Audio data bytes the bridge may have sent in the epoch so far.</summary>
        public required WireU64 TotalGrantedBytes { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "credit"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("total_granted_bytes"u8, TotalGrantedBytes);
            writer.WriteEndObject();
        }
    }
}
