using System.Buffers;
using System.Buffers.Binary;
using System.Text.Json;
using LyrHifi.Protocol.Json;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Framing;

/// <summary>
/// Encodes complete frames into an <see cref="IBufferWriter{T}"/>, such as the <c>PipeWriter</c> of a connection.
/// </summary>
/// <remarks>
/// An encoder that fails advances the destination by nothing. Each control message writes its own JSON into a body
/// buffer of <see cref="ProtocolLimits.MaxControlBody"/> that the instance allocates once, so that encoding allocates
/// nothing; one instance serves one writer at a time.
/// </remarks>
public sealed class FrameWriter
{
    private readonly BoundedBody body = new();
    private readonly Utf8JsonWriter json;

    /// <summary>Creates the encoder with its control body buffer.</summary>
    public FrameWriter() => json = new Utf8JsonWriter(body);

    /// <summary>Validates <paramref name="message"/> and writes it as a complete control frame.</summary>
    /// <param name="message">The message.</param>
    /// <param name="destination">The writer that receives the frame.</param>
    /// <exception cref="ProtocolException">
    /// <see cref="ProtocolError.InvalidMessage"/> when the message breaks a field constraint,
    /// <see cref="ProtocolError.FrameTooLarge"/> when its JSON exceeds <see cref="ProtocolLimits.MaxControlBody"/>.
    /// </exception>
    public void WriteControl(ControlMessage message, IBufferWriter<byte> destination)
    {
        if (message.Validate() is { } error)
        {
            throw new ProtocolException(ProtocolError.InvalidMessage, messageError: error);
        }

        body.Clear();
        json.Reset(body);
        message.Write(json);
        json.Flush();
        var written = body.WrittenSpan;
        if (written.Length > ProtocolLimits.MaxControlBody)
        {
            throw new ProtocolException(ProtocolError.FrameTooLarge);
        }

        var frame = destination.GetSpan(ProtocolLimits.HeaderLength + written.Length);
        BinaryPrimitives.WriteUInt32BigEndian(frame, ProtocolLimits.Magic);
        BinaryPrimitives.WriteUInt16BigEndian(frame[4..], (ushort)FrameKind.Control);
        BinaryPrimitives.WriteUInt32BigEndian(frame[6..], (uint)written.Length);
        written.CopyTo(frame[ProtocolLimits.HeaderLength..]);
        destination.Advance(ProtocolLimits.HeaderLength + written.Length);
    }

    /// <summary>Writes a complete audio frame: the header, the audio metadata and <paramref name="data"/>.</summary>
    /// <param name="header">The audio metadata.</param>
    /// <param name="data">The audio data, at most 256 KiB.</param>
    /// <param name="destination">The writer that receives the frame.</param>
    /// <exception cref="ProtocolException">
    /// <see cref="ProtocolError.InvalidAudio"/> for a zero epoch or zero units, <see cref="ProtocolError.FrameTooLarge"/>
    /// for data above 256 KiB.
    /// </exception>
    public static void WriteAudio(in AudioHeader header, ReadOnlySpan<byte> data, IBufferWriter<byte> destination)
    {
        if (header.Epoch.Value == 0 || header.Units == 0)
        {
            throw new ProtocolException(ProtocolError.InvalidAudio);
        }

        if (data.Length > ProtocolLimits.MaxAudioData)
        {
            throw new ProtocolException(ProtocolError.FrameTooLarge);
        }

        var bodyLength = ProtocolLimits.AudioMetadataLength + data.Length;
        var frame = destination.GetSpan(ProtocolLimits.HeaderLength + bodyLength);
        BinaryPrimitives.WriteUInt32BigEndian(frame, ProtocolLimits.Magic);
        BinaryPrimitives.WriteUInt16BigEndian(frame[4..], (ushort)FrameKind.Audio);
        BinaryPrimitives.WriteUInt32BigEndian(frame[6..], (uint)bodyLength);
        header.Write(frame[ProtocolLimits.HeaderLength..]);
        data.CopyTo(frame[(ProtocolLimits.HeaderLength + ProtocolLimits.AudioMetadataLength)..]);
        destination.Advance(ProtocolLimits.HeaderLength + bodyLength);
    }
}
