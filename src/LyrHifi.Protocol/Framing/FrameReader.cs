using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LyrHifi.Protocol.Json;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Framing;

/// <summary>
/// Reads the frames of one connection from a <see cref="PipeReader"/>.
/// </summary>
/// <remarks>
/// <para>
/// Each <see cref="ReadAsync"/> returns one frame. The audio data of a frame borrows the buffer of the pipe until
/// the next read, which releases it. A decoding error stays latched: every later read throws it again.
/// </para>
/// <para>
/// The reader holds a frame unconsumed until it is complete, so the pipe lets at least
/// <see cref="ProtocolLimits.HeaderLength"/> plus <see cref="ProtocolLimits.MaxAudioBody"/> bytes through before it
/// pauses its writer.
/// </para>
/// </remarks>
/// <param name="reader">The pipe of the connection.</param>
public sealed class FrameReader(PipeReader reader)
{
    private ProtocolException? failure;
    private SequencePosition? frameEnd;

    /// <summary>Reads the next complete frame.</summary>
    /// <param name="cancellationToken">Cancels the wait for data.</param>
    /// <returns>The frame, or <see langword="null"/> when the connection ended between two frames.</returns>
    /// <exception cref="ProtocolException">
    /// The bytes break the framing, or the connection ended within a frame (<see cref="ProtocolError.Truncated"/>).
    /// </exception>
    /// <exception cref="OperationCanceledException">The read was cancelled.</exception>
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    public async ValueTask<DecodedFrame?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (failure is not null)
        {
            throw failure;
        }

        if (frameEnd is { } end)
        {
            reader.AdvanceTo(end);
            frameEnd = null;
        }

        while (true)
        {
            var result = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            var buffer = result.Buffer;
            DecodedFrame? frame;
            try
            {
                frame = Decode(buffer, out end);
            }
            catch (ProtocolException error)
            {
                reader.AdvanceTo(buffer.Start, buffer.End);
                failure = error;
                throw;
            }

            if (frame is not null)
            {
                frameEnd = end;
                return frame;
            }

            reader.AdvanceTo(buffer.Start, buffer.End);
            if (result.IsCanceled)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (result.IsCompleted)
            {
                if (buffer.IsEmpty)
                {
                    return null;
                }

                failure = new ProtocolException(ProtocolError.Truncated);
                throw failure;
            }
        }
    }

    /// <summary>Decodes the frame at the start of <paramref name="buffer"/>, once it is complete.</summary>
    /// <param name="buffer">The bytes received and not yet consumed.</param>
    /// <param name="end">The end of the frame, when one is returned.</param>
    /// <returns>The frame, or <see langword="null"/> while it is incomplete.</returns>
    /// <exception cref="ProtocolException">The header or the body breaks the framing.</exception>
    internal static DecodedFrame? Decode(ReadOnlySequence<byte> buffer, out SequencePosition end)
    {
        end = buffer.Start;
        if (buffer.Length < ProtocolLimits.HeaderLength)
        {
            return null;
        }

        Span<byte> header = stackalloc byte[ProtocolLimits.HeaderLength];
        buffer.Slice(0, ProtocolLimits.HeaderLength).CopyTo(header);
        if (BinaryPrimitives.ReadUInt32BigEndian(header) != ProtocolLimits.Magic)
        {
            throw new ProtocolException(ProtocolError.BadMagic);
        }

        var kind = (FrameKind)BinaryPrimitives.ReadUInt16BigEndian(header[4..]);
        var (minimum, maximum) = kind switch
        {
            FrameKind.Control => (0, ProtocolLimits.MaxControlBody),
            FrameKind.Audio => (ProtocolLimits.AudioMetadataLength, ProtocolLimits.MaxAudioBody),
            _ => throw new ProtocolException(ProtocolError.UnknownKind, unknownKind: (ushort)kind),
        };
        var bodyLength = BinaryPrimitives.ReadUInt32BigEndian(header[6..]);
        if (bodyLength > maximum)
        {
            throw new ProtocolException(ProtocolError.FrameTooLarge);
        }

        if (bodyLength < minimum)
        {
            throw new ProtocolException(ProtocolError.InvalidLength);
        }

        if (buffer.Length < ProtocolLimits.HeaderLength + bodyLength)
        {
            return null;
        }

        var body = buffer.Slice(ProtocolLimits.HeaderLength, bodyLength);
        end = body.End;
        return kind == FrameKind.Control ? new DecodedFrame(DecodeControl(body)) : DecodeAudio(body);
    }

    /// <summary>Parses and validates a control body.</summary>
    /// <param name="body">The JSON of the message.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ProtocolException">
    /// <see cref="ProtocolError.InvalidControl"/> when the body is not canonical JSON of a known message,
    /// <see cref="ProtocolError.InvalidMessage"/> when the message breaks a field constraint.
    /// </exception>
    internal static ControlMessage DecodeControl(ReadOnlySequence<byte> body)
    {
        ControlMessage? message;
        try
        {
            var json = new Utf8JsonReader(body);
            message = JsonSerializer.Deserialize(ref json, ProtocolJsonContext.Default.ControlMessage);
            // Whitespace alone may follow the message.
            json.Read();
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException)
        {
            throw new ProtocolException(ProtocolError.InvalidControl);
        }

        if (message is null)
        {
            throw new ProtocolException(ProtocolError.InvalidControl);
        }

        return message.Validate() is { } invalid
            ? throw new ProtocolException(ProtocolError.InvalidMessage, messageError: invalid)
            : message;
    }

    /// <summary>Splits an audio body into metadata and data.</summary>
    /// <param name="body">At least the 44 bytes of the audio metadata.</param>
    /// <returns>The audio frame.</returns>
    /// <exception cref="ProtocolException"><see cref="ProtocolError.InvalidAudio"/> for a zero epoch or zero units.</exception>
    internal static DecodedFrame DecodeAudio(ReadOnlySequence<byte> body)
    {
        Span<byte> metadata = stackalloc byte[ProtocolLimits.AudioMetadataLength];
        body.Slice(0, ProtocolLimits.AudioMetadataLength).CopyTo(metadata);
        var header = AudioHeader.Read(metadata);
        return header.Epoch.Value == 0 || header.Units == 0
            ? throw new ProtocolException(ProtocolError.InvalidAudio)
            : new DecodedFrame(header, body.Slice(ProtocolLimits.AudioMetadataLength));
    }
}
