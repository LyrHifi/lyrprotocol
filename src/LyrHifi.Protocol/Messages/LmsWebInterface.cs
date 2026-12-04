using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LyrHifi.Protocol.Json;

namespace LyrHifi.Protocol.Messages;

/// <summary>
/// The web interface of an LMS, which takes the volumes of the players and serves the metadata of the tracks.
/// </summary>
public sealed record LmsWebInterface : IJsonWritable
{
    /// <summary>
    /// Null when LMS runs on the host of the bridge: the player reaches it at the address it reaches the bridge at.
    /// </summary>
    [JsonConverter(typeof(IpAddressConverter))]
    public IPAddress? Host { get; init; }

    /// <summary>TCP port of the web interface, nonzero.</summary>
    public required ushort Port { get; init; }

    /// <summary>Credentials, when the password protection of LMS is on.</summary>
    public Credentials? Credentials { get; init; }

    /// <summary>
    /// Reads an IPv4 address as four decimal octets without leading zeros and an IPv6 address in the text forms of
    /// RFC 4291, without zone or brackets; writes the canonical text of RFC 5952.
    /// </summary>
    public sealed class IpAddressConverter : JsonConverter<IPAddress>
    {
        /// <inheritdoc />
        public override IPAddress Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.TokenType == JsonTokenType.String
                ? reader.GetString()!
                : throw new JsonException("expected an IP address");
            if (text.Contains(':'))
            {
                return !text.AsSpan().ContainsAny('%', '[') && IPAddress.TryParse(text, out var v6)
                                                            && v6.AddressFamily == AddressFamily.InterNetworkV6
                    ? v6
                    : throw new JsonException("invalid IP address syntax");
            }

            var octets = text.Split('.');
            if (octets.Length != 4)
            {
                throw new JsonException("invalid IP address syntax");
            }

            Span<byte> bytes = stackalloc byte[4];
            for (var index = 0; index < 4; index++)
            {
                var octet = octets[index];
                if (octet.Length is 0 or > 3 || (octet.Length > 1 && octet[0] == '0') || !octet.All(char.IsAsciiDigit)
                    || !byte.TryParse(octet, out bytes[index]))
                {
                    throw new JsonException("invalid IP address syntax");
                }
            }

            return new IPAddress(bytes);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, IPAddress value, JsonSerializerOptions options) =>
            WriteAddress(writer, value);
    }

    void IJsonWritable.Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("host"u8);
        if (Host is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            WriteAddress(writer, Host);
        }

        writer.Field("port"u8, Port);
        writer.Field("credentials"u8, Credentials);
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes an address as Rust displays it: IPv4 as dotted decimal; IPv6 in the canonical text of RFC 5952, lower-case
    /// hex with the longest run of two or more zero groups, the first on a tie, as <c>::</c>, and with dotted decimal
    /// only after <c>::ffff:</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="address">An IPv4 address or an IPv6 address without scope.</param>
    private static void WriteAddress(Utf8JsonWriter writer, IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out var length);
        // The longest text is eight groups of four hex digits and seven colons.
        Span<byte> text = stackalloc byte[39];
        var used = 0;
        if (length == 4 || (bytes[..10].IndexOfAnyExcept((byte)0) < 0 && bytes[10] == 0xff && bytes[11] == 0xff))
        {
            if (length == 16)
            {
                "::ffff:"u8.CopyTo(text);
                used = 7;
            }

            for (var index = length - 4; index < length; index++)
            {
                bytes[index].TryFormat(text[used..], out var digits);
                used += digits;
                if (index < length - 1)
                {
                    text[used++] = (byte)'.';
                }
            }

            writer.WriteStringValue(text[..used]);
            return;
        }

        var runStart = -1;
        var runLength = 0;
        for (var group = 0; group < 8;)
        {
            var end = group;
            while (end < 8 && bytes[end * 2] == 0 && bytes[end * 2 + 1] == 0)
            {
                end++;
            }

            if (end - group > runLength)
            {
                runStart = group;
                runLength = end - group;
            }

            group = end == group ? group + 1 : end;
        }

        if (runLength < 2)
        {
            runStart = -1;
        }

        for (var group = 0; group < 8; group++)
        {
            if (group == runStart)
            {
                text[used++] = (byte)':';
                text[used++] = (byte)':';
                group += runLength - 1;
                continue;
            }

            if (group > 0 && group != runStart + runLength)
            {
                text[used++] = (byte)':';
            }

            ((ushort)(bytes[group * 2] << 8 | bytes[group * 2 + 1])).TryFormat(text[used..], out var digits, "x");
            used += digits;
        }

        writer.WriteStringValue(text[..used]);
    }
}

/// <summary>
/// The user and password of the web interface of LMS, when its password protection is on. The text form of the
/// record shows the user name alone.
/// </summary>
public sealed record Credentials : IJsonWritable
{
    /// <summary>The user name, without <c>:</c>.</summary>
    public required string Username { get; init; }

    /// <summary>The password.</summary>
    public required string Password { get; init; }

    /// <summary>
    /// Whether both are non-empty, at most <see cref="ProtocolLimits.MaxInfoText"/> bytes and without control
    /// characters, and the username holds no <c>:</c>, which HTTP basic authentication puts between the two.
    /// </summary>
    /// <returns>Whether the credentials are within the bounds.</returns>
    internal bool IsValid() =>
        PlayerInfo.IsInfoText(Username) && PlayerInfo.IsInfoText(Password) && !Username.Contains(':');

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(Username).Append(", ..");
        return true;
    }

    void IJsonWritable.Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.Field("username"u8, Username);
        writer.Field("password"u8, Password);
        writer.WriteEndObject();
    }
}
