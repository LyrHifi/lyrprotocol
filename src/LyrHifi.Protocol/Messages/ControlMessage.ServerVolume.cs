using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>
    /// Bridge to player, after <see cref="SessionReady"/> and whenever it changes: whether the levels the player takes
    /// outside the server go back to the server.
    /// </summary>
    public sealed record ServerVolume : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>
        /// True when the bridge has an active control of the server, which takes the volume of the player: the player
        /// reports its levels with <see cref="DeviceVolumeChanged"/>. False when the player follows the volume of the
        /// server one way and sends no level of its own.
        /// </summary>
        public required bool Returns { get; init; }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "server_volume"u8);
            writer.Field("session"u8, Session);
            writer.Field("returns"u8, Returns);
            writer.WriteEndObject();
        }
    }
}
