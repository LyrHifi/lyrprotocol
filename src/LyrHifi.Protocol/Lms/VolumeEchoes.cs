namespace LyrHifi.Protocol.Lms;

/// <summary>
/// The volumes sent to LMS whose <c>audg</c> has not come back yet, oldest first. Not thread-safe: callers that share
/// an instance serialize the calls.
/// </summary>
/// <remarks>
/// LMS answers a volume it is sent with the <c>audg</c> of that volume, twice when its volume changes, with the
/// balance applied to one channel only: the larger gain of the two channels is that of the volume. The volumes come
/// back in the order they were sent; one sent after a newer one was recorded may never be sent at all, when only the
/// latest of those waiting goes.
/// </remarks>
public sealed class VolumeEchoes
{
    /// <summary>Volumes kept for their echoes; older ones are forgotten.</summary>
    private const int Depth = 64;

    /// <summary>The volumes waiting for their echo, oldest first.</summary>
    private readonly List<byte> sent = new(Depth);

    /// <summary>The gain of the last volume that came back, for its repeat.</summary>
    private int? repeat;

    /// <summary>Records <paramref name="volume"/> as sent to LMS. The same volume sent again right after has the same echo.</summary>
    /// <param name="volume">The volume sent, 0 to 100.</param>
    public void Sent(byte volume)
    {
        if (sent.Count > 0 && sent[^1] == volume)
        {
            return;
        }

        if (sent.Count == Depth)
        {
            sent.RemoveAt(0);
        }

        sent.Add(volume);
    }

    /// <summary>
    /// Tells an <c>audg</c> of gain <c>max(left, right)</c> from a volume LMS sets. The echo of a volume forgets it with
    /// every older one.
    /// </summary>
    /// <param name="gainQ16_16">The larger Q16.16 gain of the two channels of the <c>audg</c>.</param>
    /// <returns>What the <c>audg</c> is.</returns>
    public Audg Received(int gainQ16_16)
    {
        var last = repeat;
        repeat = null;
        if (last == gainQ16_16)
        {
            return Audg.Echo;
        }

        var index = 0;
        while (index < sent.Count && LmsVolume.GainForVolume(sent[index]) != gainQ16_16)
        {
            index++;
        }

        if (index == sent.Count)
        {
            return Audg.Command;
        }

        var latest = index + 1 == sent.Count;
        sent.RemoveRange(0, index + 1);
        repeat = gainQ16_16;
        return latest ? Audg.Confirmation : Audg.Echo;
    }
}
