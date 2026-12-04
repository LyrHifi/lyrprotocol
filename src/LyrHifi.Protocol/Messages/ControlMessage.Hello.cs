using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: opens the handshake.</summary>
    public sealed record Hello : ControlMessage
    {
        /// <summary>Stable id of the player: 1 to 128 ASCII letters, digits, <c>.</c>, <c>_</c> or <c>-</c>.</summary>
        public required string PlayerId { get; init; }

        /// <summary>Name of the player, 1 to 256 bytes without control characters.</summary>
        public required string Name { get; init; }

        /// <summary>What the player is and how its output is set up.</summary>
        public required PlayerInfo Info { get; init; }

        /// <summary>The formats the player accepts.</summary>
        public required Capabilities Capabilities { get; init; }

        /// <summary>Player clock when the message is sent.</summary>
        public required uint PlayerJiffies { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate()
        {
            if (Identity.PlayerId.Validate(PlayerId) is not null)
            {
                return TypeError.InvalidPlayerId;
            }

            return PlayerInfo.IsInfoText(Name) ? Info.Validate() ?? Capabilities.Validate() : TypeError.InvalidPlayerInfo;
        }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "hello"u8);
            writer.Field("player_id"u8, PlayerId);
            writer.Field("name"u8, Name);
            writer.Field("info"u8, Info);
            writer.Field("capabilities"u8, Capabilities);
            writer.Field("player_jiffies"u8, PlayerJiffies);
            writer.WriteEndObject();
        }
    }
}
