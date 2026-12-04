using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: state and presented position of the epoch.</summary>
    public sealed record PlaybackStatus : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>State of the epoch.</summary>
        public required PlaybackState State { get; init; }

        /// <summary>Position presented at the DAC at <see cref="ObservedJiffies"/>.</summary>
        public required WireU64 Position { get; init; }

        /// <summary>How the position was obtained.</summary>
        public required PositionQuality PositionQuality { get; init; }

        /// <summary>Units accepted and not yet passed to the output.</summary>
        public required WireU64 BufferedUnits { get; init; }

        /// <summary>Audio data bytes consumed in the epoch so far.</summary>
        public required WireU64 TotalConsumedBytes { get; init; }

        /// <summary>Times the output ran out of audio while playing this epoch and the audio then resumed.</summary>
        public required WireU64 Underruns { get; init; }

        /// <summary>Player clock when the message is sent.</summary>
        public required uint PlayerJiffies { get; init; }

        /// <summary>Player clock at the instant <see cref="Position"/> was observed.</summary>
        public required uint ObservedJiffies { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "playback_status"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("state"u8, State);
            writer.Field("position"u8, Position);
            writer.Field("position_quality"u8, PositionQuality);
            writer.Field("buffered_units"u8, BufferedUnits);
            writer.Field("total_consumed_bytes"u8, TotalConsumedBytes);
            writer.Field("underruns"u8, Underruns);
            writer.Field("player_jiffies"u8, PlayerJiffies);
            writer.Field("observed_jiffies"u8, ObservedJiffies);
            writer.WriteEndObject();
        }
    }
}
