using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: progress of a duration command.</summary>
    public sealed record ControlResult : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>The id of the command.</summary>
        public required WireU64 CommandId { get; init; }

        /// <summary>How far the command has come.</summary>
        public required ControlPhase Phase { get; init; }

        /// <summary>Position presented at the DAC.</summary>
        public required WireU64 Position { get; init; }

        /// <summary>How the position was obtained.</summary>
        public required PositionQuality PositionQuality { get; init; }

        /// <summary>
        /// Units actually skipped; only with <see cref="ControlPhase.Completed"/> or
        /// <see cref="ControlPhase.Superseded"/>.
        /// </summary>
        public WireU64? AdvancedUnits { get; init; }

        /// <summary>Present exactly when the phase is <see cref="ControlPhase.Rejected"/>.</summary>
        public new ErrorCode? Error { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate()
        {
            if ((RequireEpoch(Epoch) ?? RequireCommand(CommandId)) is { } error)
            {
                return error;
            }

            return (Phase == ControlPhase.Rejected) != Error.HasValue
                   || (Phase is not (ControlPhase.Completed or ControlPhase.Superseded) && AdvancedUnits.HasValue)
                ? TypeError.InvalidCommand
                : null;
        }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "control_result"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("command_id"u8, CommandId);
            writer.Field("phase"u8, Phase);
            writer.Field("position"u8, Position);
            writer.Field("position_quality"u8, PositionQuality);
            writer.Field("advanced_units"u8, AdvancedUnits);
            writer.Field("error"u8, Error);
            writer.WriteEndObject();
        }
    }
}
