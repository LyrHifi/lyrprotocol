using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>
    /// Player to bridge: the hardware control took a level set outside the player, by the keys of the DAC or another
    /// mixer, at any time of the session. The gain is the volume the player adopted for it.
    /// </summary>
    public sealed record DeviceVolumeChanged : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>Left gain the player adopted, Q16.16 in <c>0..=65536</c>.</summary>
        public required int LeftGainQ16_16 { get; init; }

        /// <summary>Right gain the player adopted, Q16.16 in <c>0..=65536</c>.</summary>
        public required int RightGainQ16_16 { get; init; }

        /// <summary>What the hardware control holds.</summary>
        public required DeviceVolume Device { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireGains(LeftGainQ16_16, RightGainQ16_16) ?? Device.Validate();

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "device_volume_changed"u8);
            writer.Field("session"u8, Session);
            writer.Field("left_gain_q16_16"u8, LeftGainQ16_16);
            writer.Field("right_gain_q16_16"u8, RightGainQ16_16);
            writer.Field("device"u8, Device);
            writer.WriteEndObject();
        }
    }
}
