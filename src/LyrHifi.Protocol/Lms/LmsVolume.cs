namespace LyrHifi.Protocol.Lms;

/// <summary>
/// The volume scale of an LMS player of device id 12 (SqueezePlay), which LyrDSP and LyrPlayer both announce: volumes
/// 0 to 100 and the Q16.16 gain LMS sends for each of them in <c>audg</c>.
/// </summary>
public static class LmsVolume
{
    /// <summary>Range of the scale in dB, from 0 dB at volume 100 down to the level its lower segment reaches at volume 0.</summary>
    private const double TotalVolumeRangeDb = -74.0;

    /// <summary>Volume where the two linear segments of the scale meet.</summary>
    private const double StepPoint = 25.0;

    /// <summary>Share of the range that the volumes up to <see cref="StepPoint"/> cover.</summary>
    private const double StepFraction = 0.5;

    /// <summary>Highest volume of the scale.</summary>
    private const byte MaxVolume = 100;

    /// <summary>
    /// The Q16.16 gain of <c>audg</c> for <paramref name="volume"/>, as <c>Slim::Player::Squeezebox2::volume</c>
    /// computes it: <c>getVolume</c> with the parameters of <c>Slim::Player::SqueezePlay::getVolumeParameters</c>
    /// (a range of -74 dB whose lower 25 steps cover its lower half), then <c>dBToFixed</c>, which keeps 8 bits of
    /// accuracy from -30 dB to 0 dB. Volume 0 is a gain of 0; above 100 the gain is that of 100.
    /// </summary>
    /// <param name="volume">The volume, 0 to 100.</param>
    /// <returns>The gain, 0 to <see cref="ProtocolLimits.UnityGainQ16_16"/>.</returns>
    public static int GainForVolume(byte volume)
    {
        if (volume == 0)
        {
            return 0;
        }

        const double stepDb = TotalVolumeRangeDb * StepFraction;
        const double slopeHigh = -stepDb / (100.0 - StepPoint);
        const double slopeLow = (stepDb - TotalVolumeRangeDb) / StepPoint;
        double x = Math.Min(volume, MaxVolume);
        var db = x > StepPoint ? slopeHigh * (x - 100.0) : slopeLow * x + TotalVolumeRangeDb;
        var multiplier = Math.Pow(10.0, db / 20.0);
        return db is >= -30.0 and <= 0.0
            ? (int)(multiplier * 256.0 + 0.5) * 256
            : (int)(multiplier * ProtocolLimits.UnityGainQ16_16 + 0.5);
    }

    /// <summary>
    /// The volume whose gain is the closest to <paramref name="gainQ16_16"/> without exceeding it, the highest such
    /// volume when several share that gain: writing it never sets a higher level than <paramref name="gainQ16_16"/>.
    /// A gain below that of volume 1 is volume 0.
    /// </summary>
    /// <param name="gainQ16_16">The Q16.16 gain.</param>
    /// <returns>The volume, 0 to 100.</returns>
    public static byte VolumeForGain(int gainQ16_16)
    {
        // Gains grow with the volume except where the precision changes at -30 dB (volume 39 is 2050, volume 40 is
        // 2048): only a gain at least as high as the best so far replaces it, so the last such volume is the closest
        // and the highest of equals.
        byte best = 0;
        var bestGain = 0;
        for (byte volume = 1; volume <= MaxVolume; volume++)
        {
            var gain = GainForVolume(volume);
            if (gain <= gainQ16_16 && gain >= bestGain)
            {
                best = volume;
                bestGain = gain;
            }
        }

        return best;
    }
}
