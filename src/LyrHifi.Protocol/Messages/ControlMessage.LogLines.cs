using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: answers <see cref="LogRequest"/>.</summary>
    public sealed record LogLines : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Nonzero id chosen by the bridge; the answer carries it back.</summary>
        public required WireU64 RequestId { get; init; }

        /// <summary>Up to 32 lines, with growing sequences.</summary>
        public required ValueList<LogLine> Lines { get; init; }

        /// <summary>Sequence of the latest line of the player.</summary>
        public required WireU64 LatestSequence { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate()
        {
            if (RequireRequest(RequestId) is { } error)
            {
                return error;
            }

            if (Lines.Count > ProtocolLimits.MaxLogLines)
            {
                return TypeError.InvalidLog;
            }

            ulong previous = 0;
            foreach (var line in Lines)
            {
                if (line.Validate() is { } lineError)
                {
                    return lineError;
                }

                if (line.Sequence.Value <= previous || line.Sequence.Value > LatestSequence.Value)
                {
                    return TypeError.InvalidLog;
                }

                previous = line.Sequence.Value;
            }

            return null;
        }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "log_lines"u8);
            writer.Field("session"u8, Session);
            writer.Field("request_id"u8, RequestId);
            writer.Field("lines"u8, Lines);
            writer.Field("latest_sequence"u8, LatestSequence);
            writer.WriteEndObject();
        }
    }
}
