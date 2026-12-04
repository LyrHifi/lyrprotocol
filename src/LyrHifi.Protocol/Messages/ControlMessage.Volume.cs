using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: gain per channel, Q16.16 in <c>0..=65536</c>.</summary>
    public sealed record Volume : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Left gain, Q16.16 in <c>0..=65536</c>.</summary>
        public required int LeftGainQ16_16 { get; init; }

        /// <summary>Right gain, Q16.16 in <c>0..=65536</c>.</summary>
        public required int RightGainQ16_16 { get; init; }

        /// <summary>
        /// LMS holds the output level fixed: the gains are unity, and a player that follows LMS goes back to unity from
        /// any level of its own.
        /// </summary>
        public required bool Fixed { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate()
        {
            if ((RequireEpoch(Epoch) ?? RequireGains(LeftGainQ16_16, RightGainQ16_16)) is { } error)
            {
                return error;
            }

            return Fixed
                   && (LeftGainQ16_16 != ProtocolLimits.UnityGainQ16_16
                       || RightGainQ16_16 != ProtocolLimits.UnityGainQ16_16)
                ? TypeError.InvalidVolume
                : null;
        }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "volume"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("left_gain_q16_16"u8, LeftGainQ16_16);
            writer.Field("right_gain_q16_16"u8, RightGainQ16_16);
            writer.Field("fixed"u8, Fixed);
            writer.WriteEndObject();
        }
    }
}
