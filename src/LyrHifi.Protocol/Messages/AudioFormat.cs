using System.Text.Json;
using System.Text.Json.Serialization;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// Format of the audio stream on the wire, fixed for a whole epoch.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "format")]
[JsonDerivedType(typeof(Pcm), "pcm")]
[JsonDerivedType(typeof(Dsd), "dsd")]
public abstract record AudioFormat : IJsonWritable
{
    private AudioFormat()
    {
    }

    /// <summary>Checks rate, channel count and the sample type and bit combination.</summary>
    /// <returns><see langword="null"/> when the format is valid, otherwise <see cref="TypeError.InvalidFormat"/>.</returns>
    public abstract TypeError? Validate();

    /// <summary>
    /// Bytes of audio data that <paramref name="units"/> occupy in this format; DSD units must be a multiple of 8.
    /// </summary>
    /// <param name="units">Units of the format.</param>
    /// <param name="length">The bytes, when the result is <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="null"/>, or <see cref="TypeError.InvalidFormat"/> for an invalid format and
    /// <see cref="TypeError.InvalidAlignment"/> for DSD units that are not a multiple of 8.
    /// </returns>
    public abstract TypeError? DataLengthForUnits(uint units, out long length);

    /// <summary>
    /// PCM; a unit is one frame. Each sample travels in the whole bytes that hold <see cref="ValidBits"/>; the player
    /// widens integer samples into its <see cref="SlotBits"/> itself.
    /// </summary>
    public sealed record Pcm : AudioFormat
    {
        /// <summary>Integer or float samples.</summary>
        public required PcmSampleType SampleType { get; init; }

        /// <summary>
        /// Significant bits. On the wire an integer sample takes the next multiple of 8, with the significant bits at
        /// the top.
        /// </summary>
        public required ushort ValidBits { get; init; }

        /// <summary>Bits each sample occupies on the device.</summary>
        public required ushort SlotBits { get; init; }

        /// <summary>Byte order of the samples on the wire.</summary>
        public required Endianness Endianness { get; init; }

        /// <summary>Frames per second, nonzero.</summary>
        public required uint SampleRateHz { get; init; }

        /// <summary>Channels per frame, at least 1.</summary>
        public required ushort Channels { get; init; }

        /// <summary>Bits of a sample on the wire: <see cref="ValidBits"/> rounded up to whole bytes.</summary>
        /// <returns>The bits.</returns>
        public ushort WireBits() => (ushort)((ValidBits + 7) / 8 * 8);

        /// <inheritdoc />
        public override TypeError? Validate()
        {
            if (SampleRateHz == 0 || Channels == 0)
            {
                return TypeError.InvalidFormat;
            }

            var valid = SampleType switch
            {
                PcmSampleType.SignedInteger => SlotBits is 16 or 24 or 32 && ValidBits >= 16 && ValidBits <= SlotBits,
                PcmSampleType.Float => SlotBits is 32 or 64 && ValidBits == SlotBits,
                _ => false,
            };
            return valid ? null : TypeError.InvalidFormat;
        }

        /// <inheritdoc />
        public override TypeError? DataLengthForUnits(uint units, out long length)
        {
            length = 0;
            if (Validate() is { } error)
            {
                return error;
            }

            length = (long)units * Channels * ((ValidBits + 7) / 8);
            return null;
        }

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("format"u8, "pcm"u8);
            writer.Field("sample_type"u8, SampleType);
            writer.Field("valid_bits"u8, ValidBits);
            writer.Field("slot_bits"u8, SlotBits);
            writer.Field("endianness"u8, Endianness);
            writer.Field("sample_rate_hz"u8, SampleRateHz);
            writer.Field("channels"u8, Channels);
            writer.WriteEndObject();
        }
    }

    /// <summary>DSD; a unit is one bit per channel.</summary>
    public sealed record Dsd : AudioFormat
    {
        /// <summary>How the bits are packed.</summary>
        public required DsdPacking Packing { get; init; }

        /// <summary>How the channels are laid out.</summary>
        public required DsdLayout Layout { get; init; }

        /// <summary>DSD bits per second per channel, nonzero: 2822400 for DSD64.</summary>
        public required uint BitRateHz { get; init; }

        /// <summary>Channels, at least 1.</summary>
        public required ushort Channels { get; init; }

        /// <summary>Order of the bits in each byte.</summary>
        public required DsdBitOrder BitOrder { get; init; }

        /// <inheritdoc />
        public override TypeError? Validate() => BitRateHz > 0 && Channels > 0 ? null : TypeError.InvalidFormat;

        /// <inheritdoc />
        public override TypeError? DataLengthForUnits(uint units, out long length)
        {
            length = 0;
            if (Validate() is { } error)
            {
                return error;
            }

            if (units % 8 != 0)
            {
                return TypeError.InvalidAlignment;
            }

            length = (long)(units / 8) * Channels;
            return null;
        }

        private protected override void WriteJson(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("format"u8, "dsd"u8);
            writer.Field("packing"u8, Packing);
            writer.Field("layout"u8, Layout);
            writer.Field("bit_rate_hz"u8, BitRateHz);
            writer.Field("channels"u8, Channels);
            writer.Field("bit_order"u8, BitOrder);
            writer.WriteEndObject();
        }
    }

    void IJsonWritable.Write(Utf8JsonWriter writer) => WriteJson(writer);

    /// <summary>Writes the object with its tag first.</summary>
    /// <param name="writer">The writer.</param>
    private protected abstract void WriteJson(Utf8JsonWriter writer);
}

/// <summary>PCM sample encoding: two's complement integer or IEEE float.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<PcmSampleType>))]
public enum PcmSampleType
{
    /// <summary>Two's complement integer.</summary>
    SignedInteger,

    /// <summary>IEEE 754 float.</summary>
    Float,
}

/// <summary>Byte order of PCM samples.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<Endianness>))]
public enum Endianness
{
    /// <summary>Least significant byte first.</summary>
    Little,

    /// <summary>Most significant byte first.</summary>
    Big,
}

/// <summary>How DSD bits are packed on the wire; this version knows only raw bytes.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DsdPacking>))]
public enum DsdPacking
{
    /// <summary>Eight DSD bits per byte, with no framing.</summary>
    Raw,
}

/// <summary>Channel layout of DSD data: bytes interleaved per channel.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DsdLayout>))]
public enum DsdLayout
{
    /// <summary>One byte of each channel in turn.</summary>
    Interleaved,
}

/// <summary>Order of the DSD bits inside each byte.</summary>
[JsonConverter(typeof(SnakeCaseEnumConverter<DsdBitOrder>))]
public enum DsdBitOrder
{
    /// <summary>The earliest bit in the most significant bit.</summary>
    MsbFirst,

    /// <summary>The earliest bit in the least significant bit.</summary>
    LsbFirst,
}
