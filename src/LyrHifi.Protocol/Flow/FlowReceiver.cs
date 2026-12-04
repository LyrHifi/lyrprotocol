using LyrHifi.Protocol.Framing;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Flow;

/// <summary>
/// Validates the audio of one epoch as a player receives it: byte credit, contiguity of the blocks and the
/// end-of-stream barrier.
/// </summary>
/// <remarks>
/// <see cref="Admit"/> checks each block before it is stored and <see cref="Commit"/> applies it after;
/// <see cref="Consume"/> returns the credit to grant as the output plays; <see cref="End"/> installs the end-of-stream
/// barrier, which may arrive before the last blocks since it travels on the control connection. A rejected block
/// leaves the state unchanged.
/// </remarks>
public sealed class FlowReceiver
{
    private readonly SessionId session;
    private readonly ulong epoch;
    private readonly AudioFormat format;
    private readonly int maxAudioPayload;
    private ulong totalGranted;
    private ulong totalReceived;
    private ulong totalConsumed;
    private ulong nextSequence;
    private ulong nextPosition;
    private (ulong Sequence, ulong Position)? pendingEnd;

    private FlowReceiver(SessionId session, ulong epoch, AudioFormat format, int maxAudioPayload, ulong capacityBytes,
        ulong startPosition)
    {
        this.session = session;
        this.epoch = epoch;
        this.format = format;
        this.maxAudioPayload = maxAudioPayload;
        totalGranted = capacityBytes;
        nextPosition = startPosition;
    }

    /// <summary>Whether every block up to the barrier has arrived.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Credit to grant when the epoch is prepared.</summary>
    public CreditUpdate InitialCredit => new(totalGranted, totalConsumed);

    /// <summary>
    /// Starts an epoch with <paramref name="capacityBytes"/> of initial credit and blocks expected from
    /// <paramref name="startPosition"/>.
    /// </summary>
    /// <param name="session">The session of the blocks.</param>
    /// <param name="epoch">The epoch, nonzero.</param>
    /// <param name="format">The format of the epoch.</param>
    /// <param name="maxAudioPayload">The negotiated limit of audio data per block, 1 byte to 256 KiB.</param>
    /// <param name="capacityBytes">The initial credit, nonzero.</param>
    /// <param name="startPosition">The position of the first block.</param>
    /// <param name="receiver">The receiver, when the result is <see langword="null"/>.</param>
    /// <returns><see langword="null"/>, or why the epoch cannot start.</returns>
    public static FlowError? Create(SessionId session, WireU64 epoch, AudioFormat format, uint maxAudioPayload,
        ulong capacityBytes, WireU64 startPosition, out FlowReceiver? receiver)
    {
        receiver = null;
        if (format.Validate() is not null)
        {
            return FlowError.InvalidFormat;
        }

        if (epoch.Value == 0)
        {
            return FlowError.InvalidEpoch;
        }

        if (capacityBytes == 0 || maxAudioPayload is 0 or > ProtocolLimits.MaxAudioData)
        {
            return FlowError.InvalidCapacity;
        }

        receiver = new FlowReceiver(session, epoch.Value, format, (int)maxAudioPayload, capacityBytes,
            startPosition.Value);
        return null;
    }

    /// <summary>Checks a complete block without changing the state; only <see cref="Commit"/> applies it.</summary>
    /// <param name="header">The metadata of the block.</param>
    /// <param name="dataLength">The bytes of audio data of the block.</param>
    /// <param name="admission">The admission to commit, when the result is <see langword="null"/>.</param>
    /// <returns><see langword="null"/>, or why the block is refused.</returns>
    public FlowError? Admit(in AudioHeader header, int dataLength, out Admission admission)
    {
        admission = default;
        if (IsFinished)
        {
            return FlowError.AlreadyFinished;
        }

        if (header.Session != session)
        {
            return FlowError.WrongSession;
        }

        if (header.Epoch.Value != epoch)
        {
            return FlowError.StaleEpoch;
        }

        if (header.Sequence.Value != nextSequence)
        {
            return FlowError.WrongSequence;
        }

        if (header.Position.Value != nextPosition)
        {
            return FlowError.WrongPosition;
        }

        if (header.Units == 0 || dataLength > maxAudioPayload)
        {
            return FlowError.InvalidPayload;
        }

        switch (format.DataLengthForUnits(header.Units, out var expected))
        {
            case TypeError.InvalidAlignment:
                return FlowError.InvalidPayload;
            case not null:
                return FlowError.InvalidFormat;
        }

        if (expected != dataLength)
        {
            return FlowError.InvalidPayload;
        }

        if (totalReceived > ulong.MaxValue - (ulong)dataLength)
        {
            return FlowError.Overflow;
        }

        if (totalReceived + (ulong)dataLength > totalGranted)
        {
            return FlowError.CreditExceeded;
        }

        if (nextSequence == ulong.MaxValue || nextPosition > ulong.MaxValue - header.Units)
        {
            return FlowError.Overflow;
        }

        if (pendingEnd is { } barrier && !IsWithinEndBarrier(nextSequence + 1, nextPosition + header.Units, barrier))
        {
            return FlowError.BeyondEnd;
        }

        admission = new Admission(session, epoch, totalReceived, nextSequence, nextPosition, (ulong)dataLength,
            header.Units);
        return null;
    }

    /// <summary>Applies an admitted block. An admission that no longer matches the state is refused and changes nothing.</summary>
    /// <param name="admission">The admission of <see cref="Admit"/>.</param>
    /// <returns><see langword="null"/>, or why the block is refused.</returns>
    public FlowError? Commit(in Admission admission)
    {
        if (IsFinished)
        {
            return FlowError.AlreadyFinished;
        }

        if (admission.Session != session
            || admission.Epoch != epoch
            || admission.PriorReceived != totalReceived
            || admission.Sequence != nextSequence
            || admission.Position != nextPosition)
        {
            return FlowError.StaleAdmission;
        }

        if (totalReceived > ulong.MaxValue - admission.DataLength
            || nextSequence == ulong.MaxValue
            || nextPosition > ulong.MaxValue - admission.Units)
        {
            return FlowError.Overflow;
        }

        var received = totalReceived + admission.DataLength;
        var sequence = nextSequence + 1;
        var position = nextPosition + admission.Units;
        if (received > totalGranted)
        {
            return FlowError.CreditExceeded;
        }

        // The end of stream travels on control and can arrive between admit and commit: check the barrier again
        // before changing anything.
        if (pendingEnd is { } barrier && !IsWithinEndBarrier(sequence, position, barrier))
        {
            return FlowError.BeyondEnd;
        }

        totalReceived = received;
        nextSequence = sequence;
        nextPosition = position;
        if (pendingEnd == (sequence, position))
        {
            IsFinished = true;
        }

        return null;
    }

    /// <summary>Replenishes the cumulative credit by exactly the number of consumed data bytes.</summary>
    /// <param name="payloadBytes">The audio data bytes the output consumed.</param>
    /// <param name="update">The counters to send in <see cref="ControlMessage.Credit"/>, when the result is <see langword="null"/>.</param>
    /// <returns><see langword="null"/>, or why the consumption is refused.</returns>
    public FlowError? Consume(ulong payloadBytes, out CreditUpdate update)
    {
        update = default;
        if (totalConsumed > ulong.MaxValue - payloadBytes)
        {
            return FlowError.Overflow;
        }

        var consumed = totalConsumed + payloadBytes;
        if (consumed > totalReceived)
        {
            return FlowError.ConsumeExceeded;
        }

        if (totalGranted > ulong.MaxValue - payloadBytes)
        {
            return FlowError.Overflow;
        }

        totalConsumed = consumed;
        totalGranted += payloadBytes;
        update = new CreditUpdate(totalGranted, totalConsumed);
        return null;
    }

    /// <summary>
    /// Installs the end-of-stream barrier. While earlier audio is still in flight, blocks are admitted only up to the
    /// announced sequence and position.
    /// </summary>
    /// <param name="sequence">The sequence of the block after the last one.</param>
    /// <param name="endPosition">The position after the last unit.</param>
    /// <returns><see langword="null"/>, or why the end of stream is refused.</returns>
    public FlowError? End(WireU64 sequence, WireU64 endPosition)
    {
        if (IsFinished)
        {
            return FlowError.AlreadyFinished;
        }

        var barrier = (sequence.Value, endPosition.Value);
        if (pendingEnd is { } existing && existing != barrier)
        {
            return FlowError.ConflictingEnd;
        }

        if (barrier.Item1 < nextSequence)
        {
            return FlowError.WrongSequence;
        }

        if (barrier.Item2 < nextPosition)
        {
            return FlowError.WrongPosition;
        }

        if ((barrier.Item1 == nextSequence) != (barrier.Item2 == nextPosition))
        {
            return FlowError.ConflictingEnd;
        }

        pendingEnd = barrier;
        if (barrier == (nextSequence, nextPosition))
        {
            IsFinished = true;
        }

        return null;
    }

    /// <summary>Whether a block that ends at <paramref name="sequence"/> and <paramref name="position"/> stays within the barrier.</summary>
    /// <param name="sequence">The sequence after the block.</param>
    /// <param name="position">The position after the block.</param>
    /// <param name="barrier">The end of stream.</param>
    /// <returns>Whether the block is admissible.</returns>
    private static bool IsWithinEndBarrier(ulong sequence, ulong position, (ulong Sequence, ulong Position) barrier) =>
        sequence <= barrier.Sequence
        && position <= barrier.Position
        // Every block advances both sequence and position, so reaching only one of them can never be repaired by a
        // later block.
        && (sequence == barrier.Sequence) == (position == barrier.Position);
}

/// <summary>
/// A block that <see cref="FlowReceiver.Admit"/> accepted, to pass to <see cref="FlowReceiver.Commit"/>.
/// </summary>
public readonly record struct Admission
{
    internal Admission(SessionId session, ulong epoch, ulong priorReceived, ulong sequence, ulong position,
        ulong dataLength, ulong units)
    {
        Session = session;
        Epoch = epoch;
        PriorReceived = priorReceived;
        Sequence = sequence;
        Position = position;
        DataLength = dataLength;
        Units = units;
    }

    internal SessionId Session { get; }

    internal ulong Epoch { get; }

    internal ulong PriorReceived { get; }

    internal ulong Sequence { get; }

    internal ulong Position { get; }

    internal ulong DataLength { get; }

    internal ulong Units { get; }
}

/// <summary>
/// Cumulative counters to send in a <see cref="ControlMessage.Credit"/> message.
/// </summary>
/// <param name="TotalGrantedBytes">Audio data bytes the sender may have sent in the epoch so far.</param>
/// <param name="TotalConsumedBytes">Audio data bytes the player has consumed in the epoch so far.</param>
public readonly record struct CreditUpdate(WireU64 TotalGrantedBytes, WireU64 TotalConsumedBytes);
