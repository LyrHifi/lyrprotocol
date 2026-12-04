using System.Buffers.Binary;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Framing;

/// <summary>
/// Metadata at the start of every audio body: 44 bytes, big-endian.
/// </summary>
/// <remarks>
/// Bytes 0 to 15 hold the session, 16 to 23 the epoch, 24 to 31 the sequence, 32 to 39 the position and 40 to 43 the
/// units.
/// </remarks>
/// <param name="Session">Session of the block.</param>
/// <param name="Epoch">Epoch of the block, nonzero.</param>
/// <param name="Sequence">Block number, from zero in every epoch.</param>
/// <param name="Position">First unit of the block.</param>
/// <param name="Units">Units in the block, nonzero.</param>
public readonly record struct AudioHeader(SessionId Session, WireU64 Epoch, WireU64 Sequence, WireU64 Position, uint Units)
{
    /// <summary>Reads the metadata.</summary>
    /// <param name="source">The first 44 bytes of an audio body.</param>
    /// <returns>The metadata.</returns>
    internal static AudioHeader Read(ReadOnlySpan<byte> source) => new(
        new SessionId(source[..16]),
        BinaryPrimitives.ReadUInt64BigEndian(source[16..]),
        BinaryPrimitives.ReadUInt64BigEndian(source[24..]),
        BinaryPrimitives.ReadUInt64BigEndian(source[32..]),
        BinaryPrimitives.ReadUInt32BigEndian(source[40..]));

    /// <summary>Writes the metadata.</summary>
    /// <param name="destination">At least 44 bytes.</param>
    internal void Write(Span<byte> destination)
    {
        Session.WriteTo(destination);
        BinaryPrimitives.WriteUInt64BigEndian(destination[16..], Epoch.Value);
        BinaryPrimitives.WriteUInt64BigEndian(destination[24..], Sequence.Value);
        BinaryPrimitives.WriteUInt64BigEndian(destination[32..], Position.Value);
        BinaryPrimitives.WriteUInt32BigEndian(destination[40..], Units);
    }
}
