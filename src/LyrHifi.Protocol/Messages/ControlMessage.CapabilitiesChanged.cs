using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Player to bridge: replaces the capabilities declared in <see cref="Hello"/>.</summary>
    public sealed record CapabilitiesChanged : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The formats the player accepts now.</summary>
        public required Capabilities Capabilities { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => Capabilities.Validate();

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "capabilities_changed"u8);
            writer.Field("session"u8, Session);
            writer.Field("capabilities"u8, Capabilities);
            writer.WriteEndObject();
        }
    }
}
