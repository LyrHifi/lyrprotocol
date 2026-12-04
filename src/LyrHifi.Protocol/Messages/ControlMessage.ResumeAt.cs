using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>
    /// Bridge to player: resumes so that the resume point reaches the DAC at <see cref="DeadlineJiffies"/>.
    /// </summary>
    public sealed record ResumeAt : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>The epoch, nonzero.</summary>
        public required WireU64 Epoch { get; init; }

        /// <summary>Nonzero id, growing within the epoch.</summary>
        public required WireU64 CommandId { get; init; }

        /// <summary>Player clock at which the resume point is presented.</summary>
        public required uint DeadlineJiffies { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate() => RequireEpoch(Epoch) ?? RequireCommand(CommandId);

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "resume_at"u8);
            writer.Field("session"u8, Session);
            writer.Field("epoch"u8, Epoch);
            writer.Field("command_id"u8, CommandId);
            writer.Field("deadline_jiffies"u8, DeadlineJiffies);
            writer.WriteEndObject();
        }
    }
}
