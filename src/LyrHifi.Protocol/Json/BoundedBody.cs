using System.Buffers;
using LyrHifi.Protocol.Framing;

namespace LyrHifi.Protocol.Json;

/// <summary>
/// The buffer of one control body, allocated once: a write past <see cref="ProtocolLimits.MaxControlBody"/> stops
/// the encoding.
/// </summary>
/// <remarks>
/// The JSON writer asks for room ahead of each token, up to its growth size of 4 KiB; the buffer holds that much
/// beyond the limit so that a body within the limit always gets the room it asks for. The final length is checked
/// against the limit exactly.
/// </remarks>
internal sealed class BoundedBody : IBufferWriter<byte>
{
    private readonly byte[] buffer = new byte[ProtocolLimits.MaxControlBody + 2 * 4096];
    private int written;

    /// <summary>The bytes written.</summary>
    public ReadOnlySpan<byte> WrittenSpan => buffer.AsSpan(0, written);

    /// <summary>Empties the body.</summary>
    public void Clear() => written = 0;

    public void Advance(int count) => written += count;

    public Memory<byte> GetMemory(int sizeHint = 0) => sizeHint > buffer.Length - written
        ? throw new ProtocolException(ProtocolError.FrameTooLarge)
        : buffer.AsMemory(written);

    public Span<byte> GetSpan(int sizeHint = 0) => sizeHint > buffer.Length - written
        ? throw new ProtocolException(ProtocolError.FrameTooLarge)
        : buffer.AsSpan(written);
}
