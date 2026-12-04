using System.Buffers;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Framing;

/// <summary>
/// A complete decoded frame: a validated control message, or an audio block.
/// </summary>
public readonly struct DecodedFrame
{
    internal DecodedFrame(ControlMessage control)
    {
        Kind = FrameKind.Control;
        Control = control;
    }

    internal DecodedFrame(AudioHeader header, ReadOnlySequence<byte> data)
    {
        Kind = FrameKind.Audio;
        AudioHeader = header;
        AudioData = data;
    }

    /// <summary>Control or audio.</summary>
    public FrameKind Kind { get; }

    /// <summary>The control message, for a control frame.</summary>
    public ControlMessage? Control { get; }

    /// <summary>The metadata of the audio block, for an audio frame.</summary>
    public AudioHeader AudioHeader { get; }

    /// <summary>
    /// The audio data, exactly <see cref="AudioHeader.Units"/> in the epoch format, for an audio frame. It borrows the
    /// receive buffer and stays valid until the next read of the <see cref="FrameReader"/>.
    /// </summary>
    public ReadOnlySequence<byte> AudioData { get; }
}
