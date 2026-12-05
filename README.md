# LyrProtocol

`LyrHifi.Protocol` is the .NET library of the LyrHifi protocol, the wire contract between
[LyrDSP](https://github.com/LyrHifi/lyrdsp) and its players. Bridge and players use the same
implementation.

- **Framing** (`Framing/`): frames with a 10-byte header (`LYRH`, frame type, body length,
  big-endian). `FrameWriter` encodes control and audio frames into an `IBufferWriter<byte>`;
  `FrameReader` reads them from a `PipeReader`, with the audio data borrowed from the pipe.
- **Messages** (`Messages/`): the control messages as records, JSON with the `type` tag, 64-bit
  counters as decimal strings, field validation with the limits of `ProtocolLimits`; the 44-byte
  audio metadata.
- **Flow** (`Flow/`): the credit and the end-of-stream barrier of an epoch on the player.
- **Identity** (`Identity/`): player ids and the MAC-style identity derived from them.

The bytes on the wire, JSON included, are those of the Rust crate `lyrhifi-protocol` in LyrDSP, except
`server_volume`, which takes the place of its `lms_server`. `docs/PROTOCOL.md` of LyrDSP describes the
protocol.

## Build

```sh
dotnet build
dotnet test
```

.NET 10 SDK. Consumers reference `src/LyrHifi.Protocol/LyrHifi.Protocol.csproj`.

## License

GPL-3.0-or-later.
