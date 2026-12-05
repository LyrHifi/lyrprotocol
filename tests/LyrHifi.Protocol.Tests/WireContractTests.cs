using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using LyrHifi.Protocol.Flow;
using LyrHifi.Protocol.Framing;
using LyrHifi.Protocol.Identity;
using LyrHifi.Protocol.Json;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Tests;

/// <summary>
/// Contract tests of the wire format: framing, JSON of the control messages, identity and flow.
/// </summary>
public sealed class WireContractTests
{
    private static SessionId Session(byte value) => new(Enumerable.Repeat(value, 16).ToArray());

    private static AudioToken Token(byte value) => new(Enumerable.Repeat(value, 16).ToArray());

    private static AudioFormat Pcm32() => new AudioFormat.Pcm
    {
        SampleType = PcmSampleType.SignedInteger,
        ValidBits = 32,
        SlotBits = 32,
        Endianness = Endianness.Little,
        SampleRateHz = 48_000,
        Channels = 2,
    };

    private static AudioFormat.Pcm Pcm24() => new()
    {
        SampleType = PcmSampleType.SignedInteger,
        ValidBits = 24,
        SlotBits = 24,
        Endianness = Endianness.Big,
        SampleRateHz = 44_100,
        Channels = 2,
    };

    private static AudioFormat.Dsd Dsd() => new()
    {
        Packing = DsdPacking.Raw,
        Layout = DsdLayout.Interleaved,
        BitRateHz = 2_822_400,
        Channels = 2,
        BitOrder = DsdBitOrder.MsbFirst,
    };

    internal static PlayerInfo Info() => new()
    {
        Version = new PlayerVersion { Version = "0.1.0", Commit = "0123abcd", BuildDate = "2026-11-25" },
        Platform = new PlayerPlatform { Os = "linux", OsVersion = "6.12.0", Arch = "x86_64", HostName = "player" },
        Options = new StartOptions
        {
            Dsd = null,
            RatesHz = null,
            PcmSample = null,
            Access = DeviceAccess.Exclusive,
            Volume = VolumeControl.Fixed,
            FollowsLms = true,
            Mixer = null,
            OutputBufferBytes = 3_538_944,
            DeviceBuffer = new BufferRequest(BufferRequestUnit.Milliseconds, 40),
            DevicePeriod = new PeriodRequest(PeriodRequestUnit.Count, 4),
            Io = OutputIo.Auto,
            RealtimePriority = 45,
            RateChangeDelayMs = 0,
            DsdSwitchDelayMs = 0,
        },
        Device = new DeviceInfo
        {
            Backend = OutputBackend.Alsa,
            Id = "hw:AUDIO",
            Name = "SMSL USB AUDIO",
            Capabilities = new DeviceCapabilities
            {
                Pcm =
                [
                    new PcmSupport
                    {
                        Sample = DeviceSample.S32Le,
                        Access = null,
                        RatesHz = [44_100, 48_000],
                        Range = new RateRange { MinHz = 44_100, MaxHz = 768_000 },
                    },
                ],
                NativeDsd = [new NativeDsdSupport { Word = DsdWord.U32Be, Access = null, BitRatesHz = [2_822_400] }],
                Dop = [new DopSupport { Carrier = DeviceSample.S32Le, Access = null, BitRatesHz = [2_822_400] }],
            },
            QueryError = null,
            Applied = new AppliedBuffer
            {
                SampleRateHz = 44_100,
                BufferFrames = 1_764,
                PeriodFrames = 441,
                DelayUs = 40_000,
            },
        },
    };

    internal static ControlMessage.Hello Hello(string playerId) => new()
    {
        PlayerId = playerId,
        Name = "test-player",
        Info = Info(),
        Capabilities = new Capabilities { Formats = [Pcm32()], MaxAudioPayload = 16 * 1024 },
        PlayerJiffies = 100,
    };

    /// <summary>The complete frame of a control message.</summary>
    private static byte[] Encode(ControlMessage message)
    {
        var frame = new ArrayBufferWriter<byte>();
        new FrameWriter().WriteControl(message, frame);
        return frame.WrittenSpan.ToArray();
    }

    /// <summary>The complete frame of an audio block.</summary>
    private static byte[] EncodeAudio(AudioHeader header, byte[] data)
    {
        var frame = new ArrayBufferWriter<byte>();
        FrameWriter.WriteAudio(header, data, frame);
        return frame.WrittenSpan.ToArray();
    }

    private static ControlMessage DecodeControl(ReadOnlySpan<byte> body) =>
        FrameReader.DecodeControl(new ReadOnlySequence<byte>(body.ToArray()));

    private static ProtocolError DecodeControlError(ReadOnlySpan<byte> body)
    {
        var bytes = body.ToArray();
        return Assert.Throws<ProtocolException>(() => FrameReader.DecodeControl(new ReadOnlySequence<byte>(bytes)))
            .Error;
    }

    private static Pipe NewPipe() => new(new PipeOptions(pauseWriterThreshold: 1 << 20, resumeWriterThreshold: 1 << 19));

    private static async Task<ProtocolError> ReadError(FrameReader reader) =>
        (await Assert.ThrowsAsync<ProtocolException>(async () => await reader.ReadAsync())).Error;

    [Fact]
    public async Task FramingHandlesEverySplitAndCoalescedSuffix()
    {
        var encoded = Encode(Hello("living-room"));
        for (var split = 0; split <= encoded.Length; split++)
        {
            var pipe = NewPipe();
            var reader = new FrameReader(pipe.Reader);
            await pipe.Writer.WriteAsync(encoded.AsMemory(0, split));
            var pending = reader.ReadAsync();
            if (split < encoded.Length)
            {
                Assert.False(pending.IsCompleted, $"split {split} unexpectedly completed");
                await pipe.Writer.WriteAsync(encoded.AsMemory(split));
            }

            await pipe.Writer.CompleteAsync();
            Assert.IsType<ControlMessage.Hello>((await pending)?.Control);
            Assert.Null(await reader.ReadAsync());
            var segmented = new FrameReader(PipeReader.Create(SplitAt(encoded, split)));
            Assert.IsType<ControlMessage.Hello>((await segmented.ReadAsync())?.Control);
        }

        byte[] samples = [1, 2, 3, 4, 5, 6, 7, 8];
        var audio = EncodeAudio(new AudioHeader(Session(8), 3, 0, 0, 1), samples);
        for (var split = 0; split <= audio.Length; split++)
        {
            var pipe = NewPipe();
            var reader = new FrameReader(pipe.Reader);
            await pipe.Writer.WriteAsync(audio.AsMemory(0, split));
            var pending = reader.ReadAsync();
            if (split < audio.Length)
            {
                Assert.False(pending.IsCompleted);
                await pipe.Writer.WriteAsync(audio.AsMemory(split));
            }

            var frame = await pending;
            Assert.Equal(FrameKind.Audio, frame?.Kind);
            Assert.Equal(samples, frame?.AudioData.ToArray());
            frame = await new FrameReader(PipeReader.Create(SplitAt(audio, split))).ReadAsync();
            Assert.Equal(samples, frame?.AudioData.ToArray());
        }

        var second = Encode(new ControlMessage.Heartbeat { Session = Session(1), Nonce = 7 });
        var joined = NewPipe();
        var joinedReader = new FrameReader(joined.Reader);
        await joined.Writer.WriteAsync(encoded.Concat(second).ToArray());
        await joined.Writer.CompleteAsync();
        Assert.IsType<ControlMessage.Hello>((await joinedReader.ReadAsync())?.Control);
        Assert.IsType<ControlMessage.Heartbeat>((await joinedReader.ReadAsync())?.Control);
        Assert.Null(await joinedReader.ReadAsync());
    }

    [Fact]
    public async Task MalformedHeadersStayLatched()
    {
        (byte[] Prefix, ProtocolError Expected, ushort Kind)[] cases =
        [
            ("XXXX"u8.ToArray(), ProtocolError.BadMagic, 0),
            ([.."LYRH"u8, 0, 9], ProtocolError.UnknownKind, 9),
            (Header(FrameKind.Control, ProtocolLimits.MaxControlBody + 1), ProtocolError.FrameTooLarge, 0),
        ];
        foreach (var (prefix, expected, kind) in cases)
        {
            var pipe = NewPipe();
            var reader = new FrameReader(pipe.Reader);
            var input = new byte[ProtocolLimits.HeaderLength];
            prefix.CopyTo(input, 0);
            await pipe.Writer.WriteAsync(input);
            var error = await Assert.ThrowsAsync<ProtocolException>(async () => await reader.ReadAsync());
            Assert.Equal(expected, error.Error);
            Assert.Equal(kind, error.UnknownKind);
            await pipe.Writer.WriteAsync(new byte[] { 0 });
            Assert.Equal(expected, await ReadError(reader));

            var empty = NewPipe();
            var pending = new FrameReader(empty.Reader).ReadAsync();
            Assert.False(pending.IsCompleted);
            await empty.Writer.CompleteAsync();
            Assert.Null(await pending);
        }
    }

    [Fact]
    public async Task MalformedLengthsEofAndInvalidBodiesAreCausal()
    {
        var shortAudio = NewPipe();
        await shortAudio.Writer.WriteAsync(Header(FrameKind.Audio, 43));
        Assert.Equal(ProtocolError.InvalidLength, await ReadError(new FrameReader(shortAudio.Reader)));

        var oversizedAudio = NewPipe();
        await oversizedAudio.Writer.WriteAsync(Header(FrameKind.Audio, ProtocolLimits.MaxAudioBody + 1));
        Assert.Equal(ProtocolError.FrameTooLarge, await ReadError(new FrameReader(oversizedAudio.Reader)));

        var encoded = Encode(Hello("eof"));
        var truncated = NewPipe();
        var truncatedReader = new FrameReader(truncated.Reader);
        await truncated.Writer.WriteAsync(encoded.AsMemory(0, encoded.Length - 1));
        await truncated.Writer.CompleteAsync();
        Assert.Equal(ProtocolError.Truncated, await ReadError(truncatedReader));
        Assert.Equal(ProtocolError.Truncated, await ReadError(truncatedReader));
        Assert.NotNull(FrameReader.Decode(new ReadOnlySequence<byte>(encoded), out _));

        var invalid = NewPipe();
        var invalidReader = new FrameReader(invalid.Reader);
        await invalid.Writer.WriteAsync(Header(FrameKind.Control, 2).Concat("{}"u8.ToArray()).ToArray());
        Assert.Equal(ProtocolError.InvalidControl, await ReadError(invalidReader));
        Assert.Equal(ProtocolError.InvalidControl, await ReadError(invalidReader));
        Assert.NotNull(FrameReader.Decode(new ReadOnlySequence<byte>(encoded), out _));

        var invalidAudio = new ReadOnlySequence<byte>(new byte[ProtocolLimits.AudioMetadataLength]);
        Assert.Equal(ProtocolError.InvalidAudio,
            Assert.Throws<ProtocolException>(() => FrameReader.DecodeAudio(invalidAudio)).Error);
    }

    [Fact]
    public void ScalarJsonIsCanonicalAndHexIsLowercaseExact()
    {
        var message = new ControlMessage.EndOfStream
        {
            Session = Session(0xab),
            Epoch = ulong.MaxValue,
            NextSequence = 0,
            EndPosition = 42,
        };
        var bytes = Encode(message);
        var json = Encoding.UTF8.GetString(bytes.AsSpan(ProtocolLimits.HeaderLength));
        Assert.Contains("\"epoch\":\"18446744073709551615\"", json);
        Assert.Contains("\"next_sequence\":\"0\"", json);
        Assert.Contains("\"end_position\":\"42\"", json);
        Assert.Contains("abababababababababababababababab", json);
        DecodeControl(bytes.AsSpan(ProtocolLimits.HeaderLength));

        var welcome = new ControlMessage.Welcome
        {
            Session = Session(0xab),
            AudioToken = Token(0xcd),
            AudioPort = 8792,
            HeartbeatIntervalMs = 2_000,
            TimeoutMs = 10_000,
        };
        var welcomeJson = Encoding.UTF8.GetString(Encode(welcome).AsSpan(ProtocolLimits.HeaderLength));
        Assert.Contains("\"session\":\"abababababababababababababababab\"", welcomeJson);
        Assert.Contains("\"audio_token\":\"cdcdcdcdcdcdcdcdcdcdcdcdcdcdcdcd\"", welcomeJson);

        Assert.Equal(ProtocolError.InvalidControl, DecodeControlError(Encoding.UTF8.GetBytes(json.Replace("\"42\"", "42"))));
        Assert.Equal(ProtocolError.InvalidControl,
            DecodeControlError(Encoding.UTF8.GetBytes(json.Replace("\"42\"", "\"042\""))));
        Assert.Equal(ProtocolError.InvalidControl,
            DecodeControlError(Encoding.UTF8.GetBytes(json.Replace(
                "abababababababababababababababab", "ABABABABABABABABABABABABABABABAB"))));
    }

    [Fact]
    public void HelloAndStatusCarryPlayerJiffies()
    {
        var hello = Hello("jiffies");
        var encoded = Encode(hello);
        Assert.Equal(new byte[] { 0, (byte)FrameKind.Control }, encoded[4..6]);
        var bodyLength = (int)BinaryPrimitives.ReadUInt32BigEndian(encoded.AsSpan(6));
        var decoded = DecodeControl(encoded.AsSpan(ProtocolLimits.HeaderLength, bodyLength));
        Assert.Equal(100u, Assert.IsType<ControlMessage.Hello>(decoded).PlayerJiffies);
        Assert.Equal<ControlMessage>(hello, decoded);
        Assert.True(encoded.Length > 12);

        var status = new ControlMessage.PlaybackStatus
        {
            Session = Session(7),
            Epoch = 1,
            State = PlaybackState.Scheduled,
            Position = 3,
            PositionQuality = PositionQuality.Measured,
            BufferedUnits = 4,
            TotalConsumedBytes = 5,
            Underruns = 6,
            PlayerJiffies = 777,
            ObservedJiffies = 770,
        };
        var statusEncoded = Encode(status);
        var statusBodyLength = (int)BinaryPrimitives.ReadUInt32BigEndian(statusEncoded.AsSpan(6));
        Assert.Equal(ProtocolLimits.HeaderLength + statusBodyLength, statusEncoded.Length);
        var decodedStatus = Assert.IsType<ControlMessage.PlaybackStatus>(
            DecodeControl(statusEncoded.AsSpan(ProtocolLimits.HeaderLength, statusBodyLength)));
        Assert.Equal(PlaybackState.Scheduled, decodedStatus.State);
        Assert.Equal(777u, decodedStatus.PlayerJiffies);
        Assert.Equal(770u, decodedStatus.ObservedJiffies);
    }

    [Fact]
    public void PreparedEchoesLatencyAndDeclaresTheOpenedOutput()
    {
        var output = new OutputDevice
        {
            Format = new DeviceFormat.Pcm
            {
                SampleRateHz = 48_000,
                Sample = DeviceSample.S24In32Le,
                DeviceRateHz = 48_000,
            },
            Access = DeviceAccess.Exclusive,
            Volume = VolumeControl.Hardware,
            DelayUs = 12_000,
        };
        var prepared = new ControlMessage.Prepared
        {
            Session = Session(7),
            Epoch = 3,
            Format = Pcm32(),
            LatencyUnits = 4_800,
            Output = output,
        };
        Assert.Equal(prepared, DecodeControl(Encode(prepared).AsSpan(ProtocolLimits.HeaderLength)));
        var dsd = prepared with
        {
            LatencyUnits = 0,
            Output = output with { Format = new DeviceFormat.Dsd { Transport = DsdTransport.Dop, BitRateHz = 0 } },
        };
        Assert.Equal(TypeError.InvalidFormat, dsd.Validate());
    }

    [Fact]
    public void VolumeAppliedCarriesTheDeviceLevel()
    {
        var applied = new ControlMessage.VolumeApplied
        {
            Session = Session(7),
            Epoch = 3,
            LeftGainQ16_16 = 32_768,
            RightGainQ16_16 = 32_768,
            Device = new DeviceVolume.Decibels { LeftCentiDb = -602, RightCentiDb = null, Muted = false },
            PlayerSilence = false,
        };
        var encoded = Encode(applied);
        var body = Encoding.UTF8.GetString(encoded.AsSpan(ProtocolLimits.HeaderLength));
        Assert.Contains(
            "\"device\":{\"unit\":\"decibels\",\"left_centi_db\":-602,\"right_centi_db\":null,\"muted\":false}",
            body);
        Assert.Equal(applied, DecodeControl(encoded.AsSpan(ProtocolLimits.HeaderLength)));

        ControlMessage.VolumeApplied Steps(int left) => new()
        {
            Session = Session(7),
            Epoch = 3,
            LeftGainQ16_16 = 0,
            RightGainQ16_16 = 0,
            Device = new DeviceVolume.Steps { Left = left, Right = 0, Minimum = 0, Maximum = 100, Muted = true },
            PlayerSilence = false,
        };
        Assert.Null(Steps(100).Validate());
        Assert.Equal(TypeError.InvalidVolume, Steps(101).Validate());
    }

    [Fact]
    public void IdentityHasKnownVectorAndExactCharsetLimits()
    {
        Assert.Null(PlayerId.Validate("A0._-z"));
        var mac = new byte[6];
        Assert.Null(PlayerId.DerivePlayerMac("living-room", mac));
        Assert.Equal(new byte[] { 0x6a, 0x7d, 0xf7, 0x8d, 0x44, 0xdf }, mac);
        Assert.Null(PlayerId.Validate(new string('a', 128)));
        Assert.Equal(IdentityError.InvalidLength, PlayerId.Validate(""));
        Assert.Equal(IdentityError.InvalidLength, PlayerId.Validate(new string('a', 129)));
        foreach (var invalid in new[] { "room space", "room/2", "é", "room\n" })
        {
            Assert.Equal(IdentityError.InvalidCharacter, PlayerId.Validate(invalid));
        }

        Assert.Equal(0, mac[0] & 1);
        Assert.Equal(2, mac[0] & 2);
        var other = new byte[6];
        Assert.Null(PlayerId.DerivePlayerMac("Living-room", other));
        Assert.NotEqual(mac, other);
    }

    [Fact]
    public void CreditFramesWithoutAMessageMatchTheMessageAndAllocateNothing()
    {
        var session = Session(3);
        var expected = Encode(new ControlMessage.Credit { Session = session, Epoch = 7, TotalGrantedBytes = 65536 });
        var writer = new FrameWriter();
        var frame = new ArrayBufferWriter<byte>(256);
        writer.WriteCredit(session, 7, 65536, frame);
        Assert.Equal(expected, frame.WrittenSpan.ToArray());

        frame.ResetWrittenCount();
        var before = GC.GetAllocatedBytesForCurrentThread();
        writer.WriteCredit(session, 7, 131072, frame);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        frame.ResetWrittenCount();
        Assert.Equal(ProtocolError.InvalidMessage,
            Assert.Throws<ProtocolException>(() => writer.WriteCredit(session, 0, 1, frame)).Error);
        Assert.Equal(0, frame.WrittenCount);
    }

    [Fact]
    public void EncodersAreAllOrNothing()
    {
        var control = new ArrayBufferWriter<byte>();
        var oversized = new ControlMessage.Reject
        {
            Code = RejectCode.ProtocolViolation,
            Message = new string('x', ProtocolLimits.MaxControlBody),
        };
        Assert.Equal(ProtocolError.FrameTooLarge,
            Assert.Throws<ProtocolException>(() => new FrameWriter().WriteControl(oversized, control)).Error);
        Assert.Equal(0, control.WrittenCount);

        var audio = new ArrayBufferWriter<byte>();
        var header = new AudioHeader(Session(2), 1, 0, 0, 1);
        Assert.Equal(ProtocolError.FrameTooLarge,
            Assert.Throws<ProtocolException>(() =>
                FrameWriter.WriteAudio(header, new byte[ProtocolLimits.MaxAudioData + 1], audio)).Error);
        Assert.Equal(0, audio.WrittenCount);
    }

    [Fact]
    public void FormatsEnforceIntegerSlotsAndDsdByteAlignment()
    {
        Assert.Null(Pcm24().Validate());
        Assert.Null(Pcm24().DataLengthForUnits(2, out var length));
        Assert.Equal(12, length);
        Assert.Equal(TypeError.InvalidFormat, (Pcm24() with { ValidBits = 25 }).Validate());
        Assert.Null(Dsd().DataLengthForUnits(8, out length));
        Assert.Equal(2, length);
        Assert.Null(Dsd().DataLengthForUnits(16, out length));
        Assert.Equal(4, length);
        Assert.Equal(TypeError.InvalidAlignment, Dsd().DataLengthForUnits(7, out _));
        var monoDsd = Dsd() with { Channels = 1 };
        Assert.Null(monoDsd.Validate());
        Assert.Null(monoDsd.DataLengthForUnits(8, out length));
        Assert.Equal(1, length);
        var multichannel = Pcm24() with { Channels = 6 };
        Assert.Null(multichannel.Validate());
        Assert.Null(multichannel.DataLengthForUnits(2, out length));
        Assert.Equal(36, length);
        Assert.Equal(TypeError.InvalidFormat, (Pcm24() with { Channels = 0 }).Validate());
        Assert.Equal(TypeError.InvalidFormat, (Dsd() with { Channels = 0 }).Validate());
        Assert.Null(Pcm32().DataLengthForUnits(uint.MaxValue, out length));
        Assert.Equal((long)uint.MaxValue * 8, length);

        Assert.Null(FlowReceiver.Create(Session(9), 1, Dsd(), 1024, 4, 0, out var dsdFlow));
        Assert.Equal(FlowError.InvalidPayload, dsdFlow!.Admit(new AudioHeader(Session(9), 1, 0, 0, 7), 2, out _));
        Assert.Null(dsdFlow.Admit(new AudioHeader(Session(9), 1, 0, 0, 8), 2, out _));
    }

    [Fact]
    public void FlowRejectsWithoutMutationAndReclaimsExactCredit()
    {
        var s = Session(3);
        Assert.Null(FlowReceiver.Create(s, 1, Pcm32(), 1024, 8, 0, out var flow));
        var first = new AudioHeader(s, 1, 0, 0, 1);
        Assert.Equal(FlowError.InvalidPayload, flow!.Admit(first, 4, out _));
        Assert.Equal(FlowError.InvalidPayload, flow.Admit(new AudioHeader(s, 1, 0, 0, 0), 0, out _));
        Assert.Null(flow.Admit(first, 8, out _));
        var wrong = new AudioHeader(s, 1, 1, 1, 1);
        Assert.Equal(FlowError.WrongSequence, flow.Admit(wrong, 8, out _));
        Assert.Null(flow.Admit(first, 8, out var admission));
        Assert.Null(flow.Commit(admission));
        Assert.Equal(FlowError.CreditExceeded, flow.Admit(wrong, 8, out _));
        Assert.Null(flow.Consume(7, out var update));
        Assert.Equal(new CreditUpdate(15, 7), update);
        Assert.Equal(FlowError.ConsumeExceeded, flow.Consume(2, out _));
        Assert.Null(flow.Consume(1, out update));
        Assert.Equal(new CreditUpdate(16, 8), update);
        Assert.Null(flow.Admit(new AudioHeader(s, 1, 1, 1, 1), 8, out admission));
        Assert.Null(flow.Commit(admission));
        Assert.Null(flow.Consume(8, out update));
        Assert.Equal(new CreditUpdate(24, 16), update);
    }

    [Fact]
    public void EosOvertakingAudioIsDeferredAndAdmitCommitIsAtomic()
    {
        var s = Session(4);
        Assert.Null(FlowReceiver.Create(s, 9, Pcm32(), 1024, 16, 100, out var flow));
        Assert.Null(flow!.Admit(new AudioHeader(s, 9, 0, 100, 1), 8, out var admission));
        Assert.Null(flow.End(2, 102));
        Assert.False(flow.IsFinished);
        Assert.Null(flow.Commit(admission));
        Assert.Null(flow.Admit(new AudioHeader(s, 9, 1, 101, 1), 8, out admission));
        Assert.Null(flow.End(2, 102));
        Assert.False(flow.IsFinished);
        Assert.Null(flow.Commit(admission));
        Assert.True(flow.IsFinished);
        Assert.Equal(FlowError.AlreadyFinished, flow.Admit(new AudioHeader(s, 9, 2, 102, 1), 8, out _));

        s = Session(5);
        Assert.Null(FlowReceiver.Create(s, 1, Pcm32(), 1024, 16, 0, out flow));
        Assert.Null(flow!.Admit(new AudioHeader(s, 1, 0, 0, 1), 8, out admission));
        Assert.Null(flow.End(1, 1));
        Assert.False(flow.IsFinished);
        Assert.Null(flow.Commit(admission));
        Assert.True(flow.IsFinished);
    }

    [Fact]
    public void StaleAdmissionCommitIsRejectedWithoutChangingContinuity()
    {
        var s = Session(7);
        Assert.Null(FlowReceiver.Create(s, 1, Pcm32(), 1024, 16, 0, out var flow));
        var first = new AudioHeader(s, 1, 0, 0, 1);
        Assert.Null(flow!.Admit(first, 8, out var firstAdmission));
        Assert.Null(flow.Admit(first, 8, out var duplicateAdmission));
        Assert.Null(flow.Commit(firstAdmission));
        Assert.Equal(FlowError.StaleAdmission, flow.Commit(duplicateAdmission));
        Assert.Null(flow.Admit(new AudioHeader(s, 1, 1, 1, 1), 8, out _));
    }

    [Fact]
    public void FlowRejectsCrossedBarriersStaleEpochAndOverflow()
    {
        var s = Session(6);
        Assert.Null(FlowReceiver.Create(s, 1, Pcm32(), 1024, ulong.MaxValue, ulong.MaxValue - 1, out var flow));
        Assert.Equal(FlowError.ConflictingEnd, flow!.End(1, ulong.MaxValue - 1));
        Assert.Equal(FlowError.StaleEpoch, flow.Admit(new AudioHeader(s, 2, 0, ulong.MaxValue - 1, 1), 8, out _));
        Assert.Null(flow.Admit(new AudioHeader(s, 1, 0, ulong.MaxValue - 1, 1), 8, out _));
        Assert.Equal(FlowError.ConsumeExceeded, flow.Consume(ulong.MaxValue, out _));
        Assert.Null(FlowReceiver.Create(s, 1, Pcm32(), 1024, ulong.MaxValue, ulong.MaxValue, out var positionOverflow));
        Assert.Equal(FlowError.Overflow,
            positionOverflow!.Admit(new AudioHeader(s, 1, 0, ulong.MaxValue, 1), 8, out _));
        Assert.Equal(FlowError.InvalidEpoch, FlowReceiver.Create(s, 0, Pcm32(), 1024, 1, 0, out _));
    }

    private static LogLine Line(ulong sequence, string message) => new()
    {
        Sequence = sequence,
        PlayerJiffies = 7,
        Level = LogLevel.Info,
        Component = "middleware",
        Message = message,
    };

    [Fact]
    public void LogMessagesRoundTripWithCanonicalJson()
    {
        var request = new ControlMessage.LogRequest
        {
            Session = Session(4),
            RequestId = 9,
            AfterSequence = 0,
            MaxLines = 32,
        };
        var encoded = Encode(request);
        var json = Encoding.UTF8.GetString(encoded.AsSpan(ProtocolLimits.HeaderLength));
        Assert.Contains("\"type\":\"log_request\"", json);
        Assert.Contains("\"request_id\":\"9\"", json);
        Assert.Equal(request, DecodeControl(encoded.AsSpan(ProtocolLimits.HeaderLength)));

        var lines = new ControlMessage.LogLines
        {
            Session = Session(4),
            RequestId = 9,
            Lines = [Line(3, "connected"), Line(5, "prepared epoch 1")],
            LatestSequence = 6,
        };
        encoded = Encode(lines);
        json = Encoding.UTF8.GetString(encoded.AsSpan(ProtocolLimits.HeaderLength));
        Assert.Contains("\"level\":\"info\"", json);
        Assert.Contains("\"sequence\":\"3\"", json);
        Assert.Equal<ControlMessage>(lines, DecodeControl(encoded.AsSpan(ProtocolLimits.HeaderLength)));

        foreach (var level in new[] { LogLevel.Warn, LogLevel.Info, LogLevel.Debug, LogLevel.Trace })
        {
            foreach (var message in new ControlMessage[]
                     {
                         new ControlMessage.SetLogLevel { Session = Session(4), RequestId = 2, Level = level },
                         new ControlMessage.LogLevelApplied { Session = Session(4), RequestId = 2, Level = level },
                     })
            {
                Assert.Equal(message, DecodeControl(Encode(message).AsSpan(ProtocolLimits.HeaderLength)));
            }
        }

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("\"verbose\"", ProtocolJsonContext.Default.LogLevel));
    }

    [Fact]
    public void LogMessagesEnforceBounds()
    {
        ControlMessage.LogRequest Request(ulong requestId, uint maxLines) => new()
        {
            Session = Session(4),
            RequestId = requestId,
            AfterSequence = 0,
            MaxLines = maxLines,
        };
        Assert.Equal(TypeError.InvalidLog, Request(0, 8).Validate());
        Assert.Equal(TypeError.InvalidLog, Request(1, 0).Validate());
        Assert.Null(Request(1, ProtocolLimits.MaxLogLines).Validate());
        Assert.Equal(TypeError.InvalidLog, Request(1, ProtocolLimits.MaxLogLines + 1).Validate());
        Assert.Equal(TypeError.InvalidLog,
            new ControlMessage.SetLogLevel { Session = Session(4), RequestId = 0, Level = LogLevel.Debug }.Validate());

        ControlMessage.LogLines Batch(ValueList<LogLine> batchLines, ulong latest) => new()
        {
            Session = Session(4),
            RequestId = 1,
            Lines = batchLines,
            LatestSequence = latest,
        };
        Assert.Null(Batch([], 0).Validate());
        Assert.Null(Batch([Line(1, new string('x', ProtocolLimits.MaxLogMessage))], 1).Validate());
        Assert.Equal(TypeError.InvalidLog, Batch([Line(1, new string('x', ProtocolLimits.MaxLogMessage + 1))], 1).Validate());
        Assert.Equal(TypeError.InvalidLog, Batch([Line(1, "two\nlines")], 1).Validate());
        Assert.Equal(TypeError.EmptyString, Batch([Line(1, "")], 1).Validate());
        Assert.Equal(TypeError.InvalidLog, Batch([Line(0, "zero")], 1).Validate());
        Assert.Equal(TypeError.InvalidLog, Batch([Line(2, "a"), Line(2, "b")], 2).Validate());
        Assert.Equal(TypeError.InvalidLog, Batch([Line(3, "ahead")], 2).Validate());
        var longComponent = Line(1, "a") with { Component = new string('c', ProtocolLimits.MaxLogComponent + 1) };
        Assert.Equal(TypeError.InvalidLog, Batch([longComponent], 1).Validate());
        var full = ValueList.Create<LogLine>(Enumerable.Range(1, ProtocolLimits.MaxLogLines + 1)
            .Select(sequence => Line((ulong)sequence, "line")).ToArray());
        Assert.Equal(TypeError.InvalidLog, Batch(full, ProtocolLimits.MaxLogLines + 1).Validate());

        var widest = Line(1, "") with
        {
            Component = new string('c', ProtocolLimits.MaxLogComponent),
            Message = new string('"', ProtocolLimits.MaxLogMessage),
        };
        var widestBatch = Batch(
            ValueList.Create<LogLine>(Enumerable.Range(1, ProtocolLimits.MaxLogLines)
                .Select(sequence => widest with { Sequence = (ulong)sequence }).ToArray()),
            ulong.MaxValue);
        Encode(widestBatch);
    }

    [Fact]
    public void DeviceVolumeChangedCarriesTheLevelWithoutAnEpoch()
    {
        var changed = new ControlMessage.DeviceVolumeChanged
        {
            Session = Session(7),
            LeftGainQ16_16 = 20_642,
            RightGainQ16_16 = 20_642,
            Device = new DeviceVolume.Decibels { LeftCentiDb = -1004, RightCentiDb = -1004, Muted = false },
        };
        Assert.Equal(changed, DecodeControl(Encode(changed).AsSpan(ProtocolLimits.HeaderLength)));
        ControlMessage.DeviceVolumeChanged Gain(int left) => new()
        {
            Session = Session(7),
            LeftGainQ16_16 = left,
            RightGainQ16_16 = 0,
            Device = new DeviceVolume.Steps { Left = 0, Right = 0, Minimum = 0, Maximum = 100, Muted = true },
        };
        Assert.Null(Gain(65_536).Validate());
        Assert.Equal(TypeError.InvalidVolume, Gain(65_537).Validate());
    }

    [Fact]
    public void IrCarriesTheCodeAndThePlayerClockWithoutAnEpoch()
    {
        var ir = new ControlMessage.Ir { Session = Session(7), PlayerJiffies = 0x0102_0304, Code = 0x7689_20df };
        Assert.Equal(ir, DecodeControl(Encode(ir).AsSpan(ProtocolLimits.HeaderLength)));
    }

    [Fact]
    public void ServerVolumeCarriesWhetherTheVolumeReturns()
    {
        const string session = "\"session\":\"07070707070707070707070707070707\"";
        foreach (var returns in new[] { true, false })
        {
            var message = new ControlMessage.ServerVolume { Session = Session(7), Returns = returns };
            var encoded = Encode(message);
            var expected = $$"""{"type":"server_volume",{{session}},"returns":{{(returns ? "true" : "false")}}}""";
            Assert.Equal(Header(FrameKind.Control, expected.Length), encoded.AsSpan(0, ProtocolLimits.HeaderLength).ToArray());
            Assert.Equal(expected, Encoding.UTF8.GetString(encoded.AsSpan(ProtocolLimits.HeaderLength)));
            Assert.Equal(message, DecodeControl(encoded.AsSpan(ProtocolLimits.HeaderLength)));
        }

        Assert.Equal(new ControlMessage.ServerVolume { Session = Session(7), Returns = true },
            DecodeControl(Encoding.UTF8.GetBytes($$"""{"returns":true,{{session}},"type":"server_volume"}""")));
        string[] invalid =
        [
            $$"""{"type":"server_volume",{{session}}}""",
            $$"""{"type":"server_volume",{{session}},"returns":null}""",
            $$"""{"type":"server_volume",{{session}},"returns":1}""",
            $$"""{"type":"server_volume",{{session}},"returns":true,"web":null}""",
            $$"""{"type":"lms_server",{{session}},"web":null}""",
        ];
        foreach (var json in invalid)
        {
            Assert.Equal(ProtocolError.InvalidControl, DecodeControlError(Encoding.UTF8.GetBytes(json)));
        }
    }

    /// <summary>The bytes as a sequence of two segments that meet at <paramref name="split"/>.</summary>
    private static ReadOnlySequence<byte> SplitAt(byte[] bytes, int split)
    {
        var first = new Segment(bytes.AsMemory(0, split), null);
        var second = new Segment(bytes.AsMemory(split), first);
        return new ReadOnlySequence<byte>(first, 0, second, second.Memory.Length);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory, Segment? previous)
        {
            Memory = memory;
            if (previous is not null)
            {
                RunningIndex = previous.Memory.Length;
                previous.Next = this;
            }
        }
    }

    /// <summary>A frame header with the magic, <paramref name="kind"/> and <paramref name="bodyLength"/>.</summary>
    private static byte[] Header(FrameKind kind, int bodyLength)
    {
        var header = new byte[ProtocolLimits.HeaderLength];
        "LYRH"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), (ushort)kind);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(6), (uint)bodyLength);
        return header;
    }
}
