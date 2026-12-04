using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: refuses the handshake.</summary>
    public sealed record Reject : ControlMessage
    {
        /// <summary>Why the handshake is refused.</summary>
        public required RejectCode Code { get; init; }

        /// <summary>Readable detail, nonempty.</summary>
        public required string Message { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => Message.Length == 0 ? TypeError.EmptyString : null;

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "reject"u8);
            writer.Field("code"u8, Code);
            writer.Field("message"u8, Message);
            writer.WriteEndObject();
        }
    }
}
