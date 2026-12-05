using System.Text.Json;
using System.Text.Json.Serialization;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// A message on the control connection, plus <see cref="AttachAudio"/> and <see cref="AudioAttached"/> on the audio
/// connection. It travels as a JSON object whose <c>type</c> names the message in snake_case.
/// </summary>
/// <remarks>
/// <para>
/// The player sends <see cref="Hello"/> with its id, its <see cref="PlayerInfo"/> and the <see cref="Capabilities"/>
/// it accepts; the bridge answers <see cref="Welcome"/> with the <see cref="SessionId"/> and an
/// <see cref="AudioToken"/>, or <see cref="Reject"/>. The player opens the audio connection with
/// <see cref="AttachAudio"/>, and the bridge completes the handshake with <see cref="SessionReady"/> and
/// <see cref="ServerVolume"/>.
/// </para>
/// <para>
/// An epoch is a continuous stretch of audio in one <see cref="AudioFormat"/>. The bridge opens it with
/// <see cref="Prepare"/>; the player opens its output, answers <see cref="Prepared"/> and grants credit with
/// <see cref="Credit"/>. The bridge then sends <see cref="Start"/> and the audio blocks within the credit, and ends the
/// epoch with <see cref="EndOfStream"/>. The player reports its state with <see cref="PlaybackStatus"/>.
/// </para>
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(Welcome), "welcome")]
[JsonDerivedType(typeof(Reject), "reject")]
[JsonDerivedType(typeof(AttachAudio), "attach_audio")]
[JsonDerivedType(typeof(AudioAttached), "audio_attached")]
[JsonDerivedType(typeof(SessionReady), "session_ready")]
[JsonDerivedType(typeof(ServerVolume), "server_volume")]
[JsonDerivedType(typeof(CapabilitiesChanged), "capabilities_changed")]
[JsonDerivedType(typeof(PlayerInfoChanged), "player_info_changed")]
[JsonDerivedType(typeof(Prepare), "prepare")]
[JsonDerivedType(typeof(Prepared), "prepared")]
[JsonDerivedType(typeof(PrepareFailed), "prepare_failed")]
[JsonDerivedType(typeof(Start), "start")]
[JsonDerivedType(typeof(Pause), "pause")]
[JsonDerivedType(typeof(Resume), "resume")]
[JsonDerivedType(typeof(PauseFor), "pause_for")]
[JsonDerivedType(typeof(Skip), "skip")]
[JsonDerivedType(typeof(ResumeAt), "resume_at")]
[JsonDerivedType(typeof(ControlResult), "control_result")]
[JsonDerivedType(typeof(Flush), "flush")]
[JsonDerivedType(typeof(Flushed), "flushed")]
[JsonDerivedType(typeof(Stop), "stop")]
[JsonDerivedType(typeof(Stopped), "stopped")]
[JsonDerivedType(typeof(EndOfStream), "end_of_stream")]
[JsonDerivedType(typeof(Credit), "credit")]
[JsonDerivedType(typeof(PlaybackStatus), "playback_status")]
[JsonDerivedType(typeof(Volume), "volume")]
[JsonDerivedType(typeof(VolumeApplied), "volume_applied")]
[JsonDerivedType(typeof(DeviceVolumeChanged), "device_volume_changed")]
[JsonDerivedType(typeof(Ir), "ir")]
[JsonDerivedType(typeof(Heartbeat), "heartbeat")]
[JsonDerivedType(typeof(ClockStatus), "clock_status")]
[JsonDerivedType(typeof(Error), "error")]
[JsonDerivedType(typeof(LogRequest), "log_request")]
[JsonDerivedType(typeof(LogLines), "log_lines")]
[JsonDerivedType(typeof(SetLogLevel), "set_log_level")]
[JsonDerivedType(typeof(LogLevelApplied), "log_level_applied")]
public abstract partial record ControlMessage : IJsonWritable
{
    private ControlMessage()
    {
    }

    /// <summary>
    /// Checks the field constraints of the message: nonzero ids, valid formats and capabilities, gain range, log
    /// bounds and handshake timing.
    /// </summary>
    /// <returns><see langword="null"/> when the message is valid, otherwise the broken constraint.</returns>
    internal virtual TypeError? Validate() => null;

    /// <summary>Writes the message as a JSON object, with <c>type</c> first and the fields in the order of the wire contract.</summary>
    /// <param name="writer">The writer.</param>
    internal abstract void Write(Utf8JsonWriter writer);

    void IJsonWritable.Write(Utf8JsonWriter writer) => Write(writer);

    private static TypeError? RequireEpoch(WireU64 epoch) => epoch.Value == 0 ? TypeError.InvalidEpoch : null;

    private static TypeError? RequireRequest(WireU64 request) => request.Value == 0 ? TypeError.InvalidLog : null;

    private static TypeError? RequireCommand(WireU64 command) => command.Value == 0 ? TypeError.InvalidCommand : null;

    private static TypeError? RequireGains(int left, int right) =>
        left is >= 0 and <= ProtocolLimits.UnityGainQ16_16 && right is >= 0 and <= ProtocolLimits.UnityGainQ16_16
            ? null
            : TypeError.InvalidVolume;
}
