using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: asks for log lines after <see cref="AfterSequence"/>.</summary>
    public sealed record LogRequest : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Nonzero id chosen by the bridge; the answer carries it back.</summary>
        public required WireU64 RequestId { get; init; }

        /// <summary>The lines after this sequence are requested.</summary>
        public required WireU64 AfterSequence { get; init; }

        /// <summary>Most lines in the answer, 1 to 32.</summary>
        public required uint MaxLines { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() =>
            RequireRequest(RequestId) ?? (MaxLines is 0 or > ProtocolLimits.MaxLogLines ? TypeError.InvalidLog : null);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "log_request"u8);
            writer.Field("session"u8, Session);
            writer.Field("request_id"u8, RequestId);
            writer.Field("after_sequence"u8, AfterSequence);
            writer.Field("max_lines"u8, MaxLines);
            writer.WriteEndObject();
        }
    }
}
