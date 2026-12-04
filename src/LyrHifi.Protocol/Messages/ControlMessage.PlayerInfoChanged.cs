using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: replaces the information declared in <see cref="Hello"/>.</summary>
    public sealed record PlayerInfoChanged : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The information that holds now.</summary>
        public required PlayerInfo Info { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => Info.Validate();

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "player_info_changed"u8);
            writer.Field("session"u8, Session);
            writer.Field("info"u8, Info);
            writer.WriteEndObject();
        }
    }
}
