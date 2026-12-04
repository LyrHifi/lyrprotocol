using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: a player error; <see cref="Fatal"/> closes the session.</summary>
    public sealed record Error : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>What failed.</summary>
        public required ErrorCode Code { get; init; }

        /// <summary>Readable detail, nonempty.</summary>
        public required string Message { get; init; }

        /// <summary>Whether the session closes.</summary>
        public required bool Fatal { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => Message.Length == 0 ? TypeError.EmptyString : RequireEpoch(Epoch);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "error"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("code"u8, Code);
            writer.Field("message"u8, Message);
            writer.Field("fatal"u8, Fatal);
            writer.WriteEndObject();
        }
    }
}
