using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LyrHifi.Protocol.Framing;
using LyrHifi.Protocol.Json;
using LyrHifi.Protocol.Messages;

namespace LyrHifi.Protocol.Tests;

/// <summary>
/// Tests of <see cref="ProtocolJson.TypeInfoResolver"/> combined with a source-generated context of another assembly.
/// </summary>
public sealed class ProtocolJsonTests
{
    [Fact]
    public void ConsumerContextWritesTheWireJsonOfProtocolRecords()
    {
        var hello = WireContractTests.Hello("resolver") with
        {
            Info = WireContractTests.Info() with
            {
                Platform = new PlayerPlatform { Os = "linux", OsVersion = null, Arch = "x86_64", HostName = "Café \"q\" <>&" },
            },
        };
        var frame = new ArrayBufferWriter<byte>();
        new FrameWriter().WriteControl(hello, frame);
        using var wire = JsonDocument.Parse(frame.WrittenMemory[ProtocolLimits.HeaderLength..]);
        var info = wire.RootElement.GetProperty("info").GetRawText();
        var capabilities = wire.RootElement.GetProperty("capabilities").GetRawText();

        var options = new JsonSerializerOptions(ConsumerContext.Default.Options)
        {
            TypeInfoResolver = JsonTypeInfoResolver.Combine(ProtocolJson.TypeInfoResolver, ConsumerContext.Default),
        };
        var view = new PlayerView(hello.Info, hello.Capabilities);
        var json = JsonSerializer.Serialize(view, options);

        Assert.Equal(info, JsonSerializer.Serialize(hello.Info, options));
        Assert.Equal(capabilities, JsonSerializer.Serialize(hello.Capabilities, options));
        Assert.Equal($$"""{"info":{{info}},"capabilities":{{capabilities}}}""", json);
        Assert.Equal(view, JsonSerializer.Deserialize<PlayerView>(json, options));
        Assert.Equal(Encoding.UTF8.GetString(frame.WrittenSpan[ProtocolLimits.HeaderLength..]), JsonSerializer.Serialize<ControlMessage>(hello, options));
    }
}

/// <summary>A record of the consumer that holds protocol records.</summary>
/// <param name="Info">The player.</param>
/// <param name="Capabilities">The formats of the player.</param>
public sealed record PlayerView(PlayerInfo Info, Capabilities Capabilities);

/// <summary>A source-generated context of the consumer, with its own naming and escaping.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PlayerView))]
internal sealed partial class ConsumerContext : JsonSerializerContext;
