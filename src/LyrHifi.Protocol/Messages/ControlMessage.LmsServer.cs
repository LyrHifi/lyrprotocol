using System.Net.Sockets;
using System.Text.Json;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

public abstract partial record ControlMessage
{
    /// <summary>
    /// Bridge to player, after <see cref="SessionReady"/> and whenever it changes: the LMS the bridge connects the
    /// player to.
    /// </summary>
    public sealed record LmsServer : ControlMessage
    {
        /// <summary>Session of <see cref="Welcome"/>.</summary>
        public required SessionId Session { get; init; }

        /// <summary>
        /// Null when the server has no web interface of LMS: the player follows its volume one way, and nothing goes
        /// back to the server.
        /// </summary>
        public LmsWebInterface? Web { get; init; }

        /// <inheritdoc />
        internal override TypeError? Validate()
        {
            return Web is null
                   || (Web.Port != 0
                       && (Web.Credentials is null || Web.Credentials.IsValid())
                       && (Web.Host is not { AddressFamily: AddressFamily.InterNetworkV6 } host || host.ScopeId == 0))
                ? null
                : TypeError.InvalidLmsServer;
        }

        /// <inheritdoc />
        internal override void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type"u8, "lms_server"u8);
            writer.Field("session"u8, Session);
            writer.Field("web"u8, Web);
            writer.WriteEndObject();
        }
    }
}
