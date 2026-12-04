using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>Bridge to player: accepts the handshake and tells where to attach audio.</summary>
    public sealed record Welcome : ControlMessage
    {
        /// <summary>The session; every later message carries it.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The token <see cref="AttachAudio"/> presents.</summary>
        public required AudioToken AudioToken { get; init; }

        /// <summary>Port of the audio connection, on the host of the control connection.</summary>
        public required ushort AudioPort { get; init; }

        /// <summary>Interval of <see cref="Heartbeat"/>, in milliseconds.</summary>
        public required uint HeartbeatIntervalMs { get; init; }

        /// <summary>Silence after which the session closes, in milliseconds, above the interval.</summary>
        public required uint TimeoutMs { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() =>
            AudioPort == 0 || HeartbeatIntervalMs == 0 || TimeoutMs <= HeartbeatIntervalMs ? TypeError.InvalidHandshake : null;

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "welcome"u8);
            writer.Field("session"u8, Session);
            writer.Field("audio_token"u8, AudioToken);
            writer.Field("audio_port"u8, AudioPort);
            writer.Field("heartbeat_interval_ms"u8, HeartbeatIntervalMs);
            writer.Field("timeout_ms"u8, TimeoutMs);
            writer.WriteEndObject();
        }
    }
}
