using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: current player clock, for clock offset estimation.</summary>
    public sealed record ClockStatus : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Player clock when the message is sent.</summary>
        public required uint PlayerJiffies { get; init; }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "clock_status"u8);
            writer.Field("session"u8, Session);
            writer.Field("player_jiffies"u8, PlayerJiffies);
            writer.WriteEndObject();
        }
    }
}
