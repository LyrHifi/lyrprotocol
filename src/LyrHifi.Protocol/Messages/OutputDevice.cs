using System.Text.Json;
using System.Text.Json.Serialization;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// The output the player opened for an epoch, declared in <see cref="ControlMessage.Prepared"/>.
/// </summary>
public sealed record OutputDevice : IJsonWritable
{
    /// <summary>The format opened on the device.</summary>
    public required DeviceFormat Format { get; init; }

    /// <summary>Shared or exclusive access, on a backend that has both.</summary>
    public DeviceAccess? Access { get; init; }

    /// <summary>Who applies the volume.</summary>
    public required VolumeControl Volume { get; init; }

    /// <summary>Delay between writing a sample and its presentation at the DAC, when the backend declares it.</summary>
    public uint? DelayUs { get; init; }

    /// <summary>Checks that the declared rates are nonzero.</summary>
    /// <returns><see langword="null"/>, or <see cref="TypeError.InvalidFormat"/>.</returns>
    internal TypeError? Validate()
    {
        var valid = Format switch
        {
            DeviceFormat.Pcm pcm => pcm.SampleRateHz > 0 && pcm.DeviceRateHz != 0,
            DeviceFormat.Dsd dsd => dsd.BitRateHz > 0,
            _ => false,
        };
        return valid ? null : TypeError.InvalidFormat;
    }

    void IJsonWritable.Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.Field("format"u8, Format);
        writer.Field("access"u8, Access);
        writer.Field("volume"u8, Volume);
        writer.Field("delay_us"u8, DelayUs);
        writer.WriteEndObject();
    }
}

/// <summary>
/// The format the player actually opened on the device.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "format")]
[JsonDerivedType(typeof(Pcm), "pcm")]
[JsonDerivedType(typeof(Dsd), "dsd")]
public abstract record DeviceFormat : IJsonWritable
{
    private DeviceFormat()
    {
    }

    /// <summary>PCM output.</summary>
    public sealed record Pcm : DeviceFormat
    {
        /// <summary>Rate the player writes, in frames per second.</summary>
        public required uint SampleRateHz { get; init; }

        /// <summary>Sample the player writes.</summary>
        public required DeviceSample Sample { get; init; }

        /// <summary>
        /// Rate the hardware runs at, when the backend knows it: if it differs from <see cref="SampleRateHz"/> the
        /// operating system converts.
        /// </summary>
        public uint? DeviceRateHz { get; init; }

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("format"u8, "pcm"u8);
            writer.Field("sample_rate_hz"u8, SampleRateHz);
            writer.Field("sample"u8, Sample);
            writer.Field("device_rate_hz"u8, DeviceRateHz);
            writer.WriteEndObject();
        }
    }

    /// <summary>DSD output.</summary>
    public sealed record Dsd : DeviceFormat
    {
        /// <summary>How DSD reaches the DAC.</summary>
        public required DsdTransport Transport { get; init; }

        /// <summary>DSD bits per second per channel.</summary>
        public required uint BitRateHz { get; init; }

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("format"u8, "dsd"u8);
            writer.Field("transport"u8, Transport);
            writer.Field("bit_rate_hz"u8, BitRateHz);
            writer.WriteEndObject();
        }
    }

    void IJsonWritable.Write(Utf8JsonWriter writer) => WriteJson(writer);

    /// <summary>Writes the object with its tag first.</summary>
    /// <param name="writer">The writer.</param>
    private protected abstract void WriteJson(Utf8JsonWriter writer);
}

/// <summary>PCM sample on the output device: as the player writes it, or as the device takes it.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DeviceSample>))]
public enum DeviceSample
{
    /// <summary>16-bit integer, little-endian.</summary>
    S16Le,

    /// <summary>16-bit integer, big-endian.</summary>
    S16Be,

    /// <summary>24-bit integer in three bytes, little-endian.</summary>
    S24PackedLe,

    /// <summary>24-bit integer in three bytes, big-endian.</summary>
    S24PackedBe,

    /// <summary>24-bit integer in the low three bytes of four, little-endian.</summary>
    S24In32Le,

    /// <summary>32-bit integer, little-endian.</summary>
    S32Le,

    /// <summary>32-bit integer, big-endian.</summary>
    S32Be,

    /// <summary>32-bit float, little-endian.</summary>
    F32Le,
}

/// <summary>Word of native DSD on the device: 8, 16 or 32 DSD bits per channel and the byte order of the wider words.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DsdWord>))]
public enum DsdWord
{
    /// <summary>8 DSD bits per channel.</summary>
    U8,

    /// <summary>16 DSD bits per channel, little-endian.</summary>
    U16Le,

    /// <summary>16 DSD bits per channel, big-endian.</summary>
    U16Be,

    /// <summary>32 DSD bits per channel, little-endian.</summary>
    U32Le,

    /// <summary>32 DSD bits per channel, big-endian.</summary>
    U32Be,
}

/// <summary>How the player carries DSD to the DAC: native with 8, 16 or 32-bit words, or DoP.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DsdTransport>))]
public enum DsdTransport
{
    /// <summary>Native DSD in 8-bit words.</summary>
    Native8,

    /// <summary>Native DSD in 16-bit words.</summary>
    Native16,

    /// <summary>Native DSD in 32-bit words.</summary>
    Native32,

    /// <summary>DSD over PCM.</summary>
    Dop,
}

/// <summary>Whether the player shares the output device or holds it exclusively.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DeviceAccess>))]
public enum DeviceAccess
{
    /// <summary>Through the mixer of the system, with other applications.</summary>
    Shared,

    /// <summary>Held by the player alone.</summary>
    Exclusive,
}

/// <summary>Who applies the volume: the player on the samples, the DAC, or nobody.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<VolumeControl>))]
public enum VolumeControl
{
    /// <summary>The player scales the samples.</summary>
    Software,

    /// <summary>The player writes the volume control of the device.</summary>
    Hardware,

    /// <summary>Nobody: the level stays at unity.</summary>
    Fixed,
}

/// <summary>
/// The level a hardware volume control holds after a write, in the unit the control exposes, read back from the
/// device where the driver allows it.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "unit")]
[JsonDerivedType(typeof(Decibels), "decibels")]
[JsonDerivedType(typeof(Steps), "steps")]
public abstract record DeviceVolume : IJsonWritable
{
    private DeviceVolume()
    {
    }

    /// <summary>Checks that the steps lie within their range.</summary>
    /// <returns><see langword="null"/>, or <see cref="TypeError.InvalidVolume"/>.</returns>
    internal abstract TypeError? Validate();

    /// <summary>A control with a decibel scale, per channel in hundredths of a dB; null is a level of minus infinity.</summary>
    public sealed record Decibels : DeviceVolume
    {
        /// <summary>Left channel, in hundredths of a dB.</summary>
        public int? LeftCentiDb { get; init; }

        /// <summary>Right channel, in hundredths of a dB.</summary>
        public int? RightCentiDb { get; init; }

        /// <summary>Whether the mute of the control is on.</summary>
        public required bool Muted { get; init; }

        internal override TypeError? Validate() => null;

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("unit"u8, "decibels"u8);
            writer.Field("left_centi_db"u8, LeftCentiDb);
            writer.Field("right_centi_db"u8, RightCentiDb);
            writer.Field("muted"u8, Muted);
            writer.WriteEndObject();
        }
    }

    /// <summary>A control without a decibel scale: its raw steps within its range.</summary>
    public sealed record Steps : DeviceVolume
    {
        /// <summary>Left channel step.</summary>
        public required int Left { get; init; }

        /// <summary>Right channel step.</summary>
        public required int Right { get; init; }

        /// <summary>Lowest step of the control.</summary>
        public required int Minimum { get; init; }

        /// <summary>Highest step of the control.</summary>
        public required int Maximum { get; init; }

        /// <summary>Whether the mute of the control is on.</summary>
        public required bool Muted { get; init; }

        internal override TypeError? Validate() =>
            Minimum <= Maximum && Left >= Minimum && Left <= Maximum && Right >= Minimum && Right <= Maximum
                ? null
                : TypeError.InvalidVolume;

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("unit"u8, "steps"u8);
            writer.Field("left"u8, Left);
            writer.Field("right"u8, Right);
            writer.Field("minimum"u8, Minimum);
            writer.Field("maximum"u8, Maximum);
            writer.Field("muted"u8, Muted);
            writer.WriteEndObject();
        }
    }

    void IJsonWritable.Write(Utf8JsonWriter writer) => WriteJson(writer);

    /// <summary>Writes the object with its tag first.</summary>
    /// <param name="writer">The writer.</param>
    private protected abstract void WriteJson(Utf8JsonWriter writer);
}
