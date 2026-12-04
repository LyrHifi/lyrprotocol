using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: the epoch could not be prepared and is closed.</summary>
    public sealed record PrepareFailed : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Why the epoch could not be prepared.</summary>
        public required ErrorCode Code { get; init; }

        /// <summary>Readable detail, nonempty.</summary>
        public required string Message { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => Message.Length == 0 ? TypeError.EmptyString : RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "prepare_failed"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("code"u8, Code);
            writer.Field("message"u8, Message);
            writer.WriteEndObject();
        }
    }
}
