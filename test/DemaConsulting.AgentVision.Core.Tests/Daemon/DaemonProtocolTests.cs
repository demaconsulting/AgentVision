// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Globalization;
using System.Text;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="DaemonProtocol"/>: the JSON lines, the version, the envelope, and the framing on a
///     stream. No pipe is involved: the framing runs on memory streams.
/// </summary>
public class DaemonProtocolTests
{
    /// <summary>
    ///     One request for every command, with the options that the command uses. The request type is internal, so the
    ///     theory addresses the requests by their position, <see cref="RequestIndexes"/>.
    /// </summary>
    private static readonly DaemonRequest[] RequestsOfEveryCommand =
    [
        new DaemonRequest { Command = DaemonProtocol.PingCommand },
        new DaemonRequest { Command = DaemonProtocol.StatusCommand },
        new DaemonRequest
        {
            Command = DaemonProtocol.OpenCommand,
            Camera = "Integrated Webcam",
            CaptureWidth = 1280,
            CaptureHeight = 720,
            FramesPerSecond = 29.97,
            WarmUpMilliseconds = 500
        },
        new DaemonRequest { Command = DaemonProtocol.CloseCommand, Camera = "1" },
        new DaemonRequest { Command = DaemonProtocol.CloseCommand, All = true },
        new DaemonRequest
        {
            Command = DaemonProtocol.SnapCommand,
            Camera = "0",
            Outputs = [new DaemonOutputRequest { Path = "C:\\pictures\\a \"quoted\" name.png", Crop = new CropRectangle(10, 20, 30, 40) }]
        },
        new DaemonRequest
        {
            Command = DaemonProtocol.SnapCommand,
            Camera = "0",
            Outputs =
            [
                new DaemonOutputRequest
                {
                    Path = "C:\\pictures\\region.png",
                    Region = new DaemonFractionRegion(0.25, 0.125, 0.5, 0.75),
                    Scale = 0.5,
                    Grid = true,
                    GridSize = "4x3"
                },
                new DaemonOutputRequest { Path = "C:\\pictures\\cells.png", Cells = "C3:D4", MaxSize = 800, Grid = true }
            ]
        },
        new DaemonRequest { Command = DaemonProtocol.SnapCommand, Camera = "all", Outputs = [new DaemonOutputRequest { Path = "C:\\pictures\\room.png", MaxSize = 1280 }] },
        new DaemonRequest { Command = DaemonProtocol.ShutdownCommand }
    ];

    /// <summary>
    ///     Gets the positions of the requests of <see cref="RequestsOfEveryCommand"/>.
    /// </summary>
    public static TheoryData<int> RequestIndexes =>
        new(Enumerable.Range(0, RequestsOfEveryCommand.Length));

    /// <summary>
    ///     Test that every request survives the trip through its JSON line unchanged.
    /// </summary>
    /// <param name="index">The position of the request.</param>
    [Theory]
    [MemberData(nameof(RequestIndexes))]
    public void DaemonProtocol_ParseRequest_SerializedRequest_RoundTrips(int index)
    {
        // Arrange / Act: write and read the request
        var request = RequestsOfEveryCommand[index];
        var line = DaemonProtocol.Serialize(request);
        var parsed = DaemonProtocol.ParseRequest(line);

        // Assert: all members are preserved (the lists compare by their JSON), and the text is one line
        Assert.Equal(line, DaemonProtocol.Serialize(parsed));
        Assert.Equal(request.Command, parsed.Command);
        Assert.Equal(request.Camera, parsed.Camera);
        Assert.Equal(request.Outputs?.Count, parsed.Outputs?.Count);
        Assert.DoesNotContain('\n', line);
    }

    /// <summary>
    ///     Test the wire format of a request: the short envelope names and the camel-case option names.
    /// </summary>
    [Fact]
    public void DaemonProtocol_Serialize_Request_UsesDocumentedNames()
    {
        // Arrange: a request that uses every option
        var request = new DaemonRequest
        {
            Command = DaemonProtocol.OpenCommand,
            Camera = "0",
            CaptureWidth = 640,
            CaptureHeight = 480,
            FramesPerSecond = 30,
            WarmUpMilliseconds = 250
        };

        // Act: write it
        var line = DaemonProtocol.Serialize(request);

        // Assert: the names are the ones of the protocol, and null members are left out
        Assert.Contains("\"v\":3", line, StringComparison.Ordinal);
        Assert.Contains("\"cmd\":\"open\"", line, StringComparison.Ordinal);
        Assert.Contains("\"camera\":\"0\"", line, StringComparison.Ordinal);
        Assert.Contains("\"captureWidth\":640", line, StringComparison.Ordinal);
        Assert.Contains("\"captureHeight\":480", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\"width\"", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\"height\"", line, StringComparison.Ordinal);
        Assert.Contains("\"fps\":30", line, StringComparison.Ordinal);
        Assert.Contains("\"warmupMs\":250", line, StringComparison.Ordinal);
        Assert.DoesNotContain("outputs", line, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test the wire format of the outputs of a snap request and its answer: the camel-case names, and
    ///     that members that are not set are left out.
    /// </summary>
    [Fact]
    public void DaemonProtocol_Serialize_SnapOutputMembers_UseDocumentedNames()
    {
        // Arrange: a request with cells, a maximum size, and a grid, and an answer with the source size and region
        var request = new DaemonRequest
        {
            Command = DaemonProtocol.SnapCommand,
            Camera = "0",
            Outputs = [new DaemonOutputRequest { Path = "C:\\a.png", Cells = "C3:D4", MaxSize = 800, Grid = true, GridSize = "4x3" }]
        };
        var response = new DaemonResponse
        {
            Ok = true,
            Snap = new SnapResult(
                [new SavedImageInfo("C:\\a.png", 20, 16, 0.5, new CropRectangle(8, 6, 40, 30), 64, 48)],
                [new SnapFrame(new SnapCameraInfo(0, "Fake:0", "Fake", "Fake", new CameraFormat(64, 48, "JPEG", 30)), 64, 48, 7, DateTimeOffset.UnixEpoch, true)])
        };

        // Act: write both
        var requestLine = DaemonProtocol.Serialize(request);
        var responseLine = DaemonProtocol.Serialize(response);

        // Assert: the names are the ones of the protocol, and the members that are not set are absent
        Assert.Contains("\"outputs\":[{\"path\":\"C:\\\\a.png\"", requestLine, StringComparison.Ordinal);
        Assert.Contains("\"cells\":\"C3:D4\"", requestLine, StringComparison.Ordinal);
        Assert.Contains("\"maxSize\":800", requestLine, StringComparison.Ordinal);
        Assert.Contains("\"grid\":true", requestLine, StringComparison.Ordinal);
        Assert.Contains("\"gridSize\":\"4x3\"", requestLine, StringComparison.Ordinal);
        Assert.DoesNotContain("\"crop\"", requestLine, StringComparison.Ordinal);
        Assert.DoesNotContain("\"region\"", requestLine, StringComparison.Ordinal);
        Assert.DoesNotContain("\"scale\"", requestLine, StringComparison.Ordinal);
        Assert.Contains("\"sourceWidth\":64", responseLine, StringComparison.Ordinal);
        Assert.Contains("\"sourceHeight\":48", responseLine, StringComparison.Ordinal);
        Assert.Contains("\"region\":{\"x\":8,\"y\":6,\"width\":40,\"height\":30}", responseLine, StringComparison.Ordinal);
        Assert.Contains("\"meanBrightness\":0.5", responseLine, StringComparison.Ordinal);
        Assert.Contains("\"sequence\":7", responseLine, StringComparison.Ordinal);
        Assert.Contains("\"openedNow\":true", responseLine, StringComparison.Ordinal);
        Assert.DoesNotContain("requestedFormat", responseLine, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a response with every kind of payload survives the trip through its JSON line.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseResponse_EveryPayload_RoundTrips()
    {
        // Arrange: one response per payload kind
        var format = new CameraFormat(64, 48, "JPEG", 30);
        var summary = new DaemonCameraSummary(1, "Fake:a", "Alpha", "Fake", format);
        var started = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var responses = new[]
        {
            new DaemonResponse { Ok = true, Ping = new DaemonPingResult(1, 42, started) },
            new DaemonResponse
            {
                Ok = true,
                Status = new DaemonStatusResult(
                    1,
                    42,
                    started,
                    [new DaemonCameraStatus(summary, started, 123, 0.25, "streaming")])
            },
            new DaemonResponse { Ok = true, Open = new DaemonOpenResult(summary, true) },
            new DaemonResponse { Ok = true, Close = new DaemonCloseResult([summary]) },
            new DaemonResponse
            {
                Ok = true,
                Snap = new SnapResult(
                    [new SavedImageInfo("C:\\a.png", 20, 16, 0.25, new CropRectangle(0, 0, 64, 48), 64, 48)],
                    [new SnapFrame(new SnapCameraInfo(1, "Fake:a", "Alpha", "Fake", format), 64, 48, 3, started, false)])
            },
            new DaemonResponse
            {
                Ok = true,
                Snap = new SnapResult(
                    [
                        new SavedImageInfo("C:\\a.png", 20, 16, 0.75, new CropRectangle(8, 6, 40, 30), 64, 48),
                        new SavedImageInfo("C:\\room.png", 40, 16, 0.5, null, null, null)
                    ],
                    [new SnapFrame(new SnapCameraInfo(null, "Fake:a", "Alpha", "Fake", format), 64, 48, 4, started, true)],
                    new CameraFormat(32, 24, "YUYV", 15))
            },
            DaemonResponse.Failure(DaemonErrorKind.CameraNotFound, "Camera 'x' was not found.")
        };

        foreach (var response in responses)
        {
            // Act: write and read
            var line = DaemonProtocol.Serialize(response);
            var parsed = DaemonProtocol.ParseResponse(line);

            // Assert: the envelope and the payload that was set are preserved
            Assert.Equal(response.Ok, parsed.Ok);
            Assert.Equal(response.Version, parsed.Version);
            Assert.Equal(response.Error, parsed.Error);
            Assert.Equal(response.Ping, parsed.Ping);
            Assert.Equal(response.Open, parsed.Open);
            Assert.Equal(response.Snap?.Outputs.Count, parsed.Snap?.Outputs.Count);
            Assert.Equal(response.Snap?.RequestedFormat, parsed.Snap?.RequestedFormat);

            // The lists of the status and close payloads are compared member by member, through the complete JSON of
            // the response, so a corrupted camera, state, time, or identity cannot pass
            Assert.Equal(response.Status?.Cameras.Count, parsed.Status?.Cameras.Count);
            Assert.Equal(response.Close?.Closed.Count, parsed.Close?.Closed.Count);
            Assert.Equal(line, DaemonProtocol.Serialize(parsed));
            if (response.Status != null)
            {
                Assert.Equal(response.Status.Cameras, parsed.Status!.Cameras);
                Assert.Equal(response.Status with { Cameras = [] }, parsed.Status with { Cameras = [] });
            }

            if (response.Close != null)
            {
                Assert.Equal(response.Close.Closed, parsed.Close!.Closed);
            }
            Assert.DoesNotContain('\n', line);
        }
    }

    /// <summary>
    ///     Test that every error kind is written as its camel-case name and read back, and that an unknown kind is
    ///     an internal error.
    /// </summary>
    [Fact]
    public void DaemonProtocol_DaemonError_EveryKind_RoundTripsAndUnknownIsInternal()
    {
        // Arrange / Act / Assert: each defined kind maps to text and back
        foreach (var kind in Enum.GetValues<DaemonErrorKind>())
        {
            var error = DaemonError.Create(kind, "message");
            Assert.Equal(char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..], error.Kind);
            Assert.Equal(kind, error.ErrorKind);
        }

        // A kind that a newer daemon invented, and a numeric one, are not trusted
        Assert.Equal(DaemonErrorKind.Internal, new DaemonError("somethingNew", "m").ErrorKind);
        Assert.Equal(DaemonErrorKind.Internal, new DaemonError("99", "m").ErrorKind);

        // The number of a defined kind is not its name either: "0" must not become the first kind
        foreach (var kind in Enum.GetValues<DaemonErrorKind>())
        {
            var number = ((int)kind).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(DaemonErrorKind.Internal, new DaemonError(number, "m").ErrorKind);
        }

        // Names are read without regard to case, but a list of names is not a name
        Assert.Equal(DaemonErrorKind.CameraNotFound, new DaemonError("CameraNotFound".ToUpperInvariant(), "m").ErrorKind);
        Assert.Equal(DaemonErrorKind.Internal, new DaemonError("cameraNotFound,internal", "m").ErrorKind);
        Assert.Equal(DaemonErrorKind.Internal, new DaemonError("", "m").ErrorKind);
    }

    /// <summary>
    ///     Test that a request that is not a well-formed envelope is rejected with a protocol exception.
    /// </summary>
    /// <param name="line">The malformed line.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("this is not json")]
    [InlineData("[1,2]")]
    [InlineData("\"ping\"")]
    [InlineData("{}")]
    [InlineData("{\"v\":3}")]
    [InlineData("{\"cmd\":\"ping\"}")]
    [InlineData("{\"v\":\"one\",\"cmd\":\"ping\"}")]
    [InlineData("{\"v\":3,\"cmd\":5}")]
    [InlineData("{\"v\":3,\"cmd\":\"\"}")]
    [InlineData("{\"v\":3,\"cmd\":\"open\",\"captureWidth\":\"wide\"}")]
    [InlineData("{\"v\":3,\"cmd\":\"snap\",\"outputs\":[{\"crop\":[1,2,3,4]}]}")]
    public void DaemonProtocol_ParseRequest_Malformed_ThrowsProtocolException(string line)
    {
        // Arrange / Act / Assert: empty lines, non-JSON, non-objects, a missing or mistyped envelope, and bad members
        Assert.Throws<DaemonProtocolException>(() => DaemonProtocol.ParseRequest(line));
    }

    /// <summary>
    ///     Test that the envelope is found in any letter case, like the payload members, so that the hand-read envelope
    ///     and the serializer never disagree about a line.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseEnvelope_AnyLetterCase_IsAcceptedLikeThePayload()
    {
        // Arrange / Act: a request, a response, and a bare envelope with upper-case and mixed-case names
        var request = DaemonProtocol.ParseRequest("{\"V\":3,\"CMD\":\"open\",\"Camera\":\"2\"}");
        var response = DaemonProtocol.ParseResponse("{\"V\":3,\"Ok\":true}");
        var read = DaemonProtocol.TryReadEnvelope("{\"V\":2,\"OK\":false}", out var version, out var ok);

        // Assert: all three are read, and the payload member agrees with the envelope
        Assert.Equal((3, "open", "2"), (request.Version, request.Command, request.Camera));
        Assert.Equal((3, true), (response.Version, response.Ok));
        Assert.True(read);
        Assert.Equal((2, false), (version, ok));
    }

    /// <summary>
    ///     Test that members that this version does not know are ignored, so newer clients can add options.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseRequest_UnknownMembers_AreIgnored()
    {
        // Arrange: a request with members of a future version
        const string line = "{\"v\":3,\"cmd\":\"open\",\"camera\":\"2\",\"hdr\":true,\"extra\":{\"a\":[1,2]}}";

        // Act: read it
        var request = DaemonProtocol.ParseRequest(line);

        // Assert: what is known is read, the rest is skipped
        Assert.Equal("open", request.Command);
        Assert.Equal("2", request.Camera);
    }

    /// <summary>
    ///     Test that this library speaks protocol version 3, the version that carries several outputs per snap.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ProtocolVersion_IsThree()
    {
        // Arrange / Act / Assert: the constant, and the version that a new request and response carry
        Assert.Equal(3, DaemonProtocol.ProtocolVersion);
        Assert.Equal(3, new DaemonRequest().Version);
        Assert.Equal(3, new DaemonResponse().Version);
    }

    /// <summary>
    ///     Test that a request of another version is read as its envelope only, because its options may mean something
    ///     else there.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseRequest_OtherVersion_KeepsOnlyEnvelope()
    {
        // Arrange: a version 1 open with the old width member, which version 2 renamed to captureWidth
        const string line = "{\"v\":1,\"cmd\":\"open\",\"camera\":\"0\",\"width\":640,\"height\":480}";

        // Act: read it
        var request = DaemonProtocol.ParseRequest(line);

        // Assert: it is understood well enough to be refused, and nothing else is trusted
        Assert.Equal(1, request.Version);
        Assert.Equal("open", request.Command);
        Assert.Null(request.Camera);
        Assert.Null(request.CaptureWidth);
        Assert.Null(request.CaptureHeight);
    }

    /// <summary>
    ///     Test that ping and shutdown are read in full at any version, so that a daemon of another version can always be
    ///     recognized and stopped.
    /// </summary>
    /// <param name="command">The command that every version accepts.</param>
    [Theory]
    [InlineData("ping")]
    [InlineData("shutdown")]
    public void DaemonProtocol_ParseRequest_ExemptCommandAtOtherVersion_IsParsed(string command)
    {
        // Arrange: the command at version 99, with a member from the future
        var line = $"{{\"v\":99,\"cmd\":\"{command}\",\"future\":1}}";

        // Act: read it
        var request = DaemonProtocol.ParseRequest(line);

        // Assert: the envelope is intact and the command is exempt
        Assert.Equal(99, request.Version);
        Assert.Equal(command, request.Command);
        Assert.True(DaemonProtocol.IsVersionExempt(command));
        Assert.False(DaemonProtocol.IsVersionExempt("snap"));
    }

    /// <summary>
    ///     Test that numbers are written and read with the invariant culture, whatever the culture of the machine.
    /// </summary>
    [Fact]
    public void DaemonProtocol_Serialize_CommaCulture_FramesPerSecondUsesPoint()
    {
        // Arrange: a machine that writes decimals with a comma
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var request = new DaemonRequest { Command = DaemonProtocol.OpenCommand, Camera = "0", FramesPerSecond = 29.97 };

            // Act: write and read
            var line = DaemonProtocol.Serialize(request);
            var parsed = DaemonProtocol.ParseRequest("{\"v\":3,\"cmd\":\"open\",\"camera\":\"0\",\"fps\":29.97}");

            // Assert: the point is on the wire in both directions
            Assert.Contains("\"fps\":29.97", line, StringComparison.Ordinal);
            Assert.Equal(29.97, parsed.FramesPerSecond);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Test that the envelope of a response can be read without reading its payload.
    /// </summary>
    [Fact]
    public void DaemonProtocol_TryReadEnvelope_ValidAndInvalidLines_ReportsVersionAndOk()
    {
        // Arrange / Act: a valid envelope with a payload from the future, and several invalid lines
        var valid = DaemonProtocol.TryReadEnvelope("{\"v\":7,\"ok\":true,\"mystery\":{\"x\":1}}", out var version, out var ok);

        // Assert: version and success are read; invalid lines are refused
        Assert.True(valid);
        Assert.Equal(7, version);
        Assert.True(ok);
        Assert.False(DaemonProtocol.TryReadEnvelope("", out _, out _));
        Assert.False(DaemonProtocol.TryReadEnvelope("nonsense", out _, out _));
        Assert.False(DaemonProtocol.TryReadEnvelope("{\"v\":1}", out _, out _));
        Assert.False(DaemonProtocol.TryReadEnvelope("{\"v\":1,\"ok\":\"yes\"}", out _, out _));
        Assert.False(DaemonProtocol.TryReadEnvelope("{\"v\":\"1\",\"ok\":true}", out _, out _));
        Assert.False(DaemonProtocol.TryReadEnvelope("[]", out _, out _));
    }

    /// <summary>
    ///     Test that a response that lacks a member of the envelope, or has one of the wrong type, is rejected, and that
    ///     a failure must carry its error.
    /// </summary>
    /// <param name="line">The incomplete response line.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"v\":2}")]
    [InlineData("{\"ok\":true}")]
    [InlineData("{\"v\":\"2\",\"ok\":true}")]
    [InlineData("{\"v\":2,\"ok\":\"true\"}")]
    [InlineData("{\"v\":2,\"ok\":1}")]
    [InlineData("{\"v\":2,\"ok\":false}")]
    [InlineData("{\"v\":2,\"ok\":false,\"error\":null}")]
    [InlineData("{\"v\":2,\"ok\":true,\"open\":{\"camera\":{\"id\":\"a\",\"name\":\"n\",\"backend\":\"b\",\"format\":{\"width\":0,\"height\":1,\"pixelFormat\":\"JPEG\",\"framesPerSecond\":30}},\"alreadyOpen\":false}}")]
    [InlineData("[]")]
    [InlineData("null")]
    public void DaemonProtocol_ParseResponse_IncompleteEnvelope_ThrowsProtocolException(string line)
    {
        // Arrange / Act / Assert: none of these is a response
        Assert.Throws<DaemonProtocolException>(() => DaemonProtocol.ParseResponse(line));
    }

    /// <summary>
    ///     Test that the smallest valid responses are accepted: a bare success, and a failure with its error.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseResponse_MinimalEnvelope_IsAccepted()
    {
        // Arrange / Act: a success without payload, and a failure with an error
        var success = DaemonProtocol.ParseResponse("{\"v\":2,\"ok\":true}");
        var failure = DaemonProtocol.ParseResponse("{\"v\":2,\"ok\":false,\"error\":{\"kind\":\"io\",\"message\":\"disk\"}}");

        // Assert: both are read
        Assert.True(success.Ok);
        Assert.False(failure.Ok);
        Assert.Equal(DaemonErrorKind.Io, failure.Error!.ErrorKind);
    }

    /// <summary>
    ///     Test that a response that is empty or not a response is rejected with a protocol exception.
    /// </summary>
    [Fact]
    public void DaemonProtocol_ParseResponse_Malformed_ThrowsProtocolException()
    {
        // Arrange / Act / Assert: an empty line and text that is not JSON
        Assert.Throws<DaemonProtocolException>(() => DaemonProtocol.ParseResponse(""));
        Assert.Throws<DaemonProtocolException>(() => DaemonProtocol.ParseResponse("not json"));
        Assert.Throws<DaemonProtocolException>(() => DaemonProtocol.ParseResponse("{\"v\":1,\"ok\":\"maybe\"}"));
    }

    /// <summary>
    ///     Test that a line is written with a line feed and read back without it.
    /// </summary>
    [Fact]
    public async Task DaemonProtocol_WriteAndReadLine_Text_RoundTripsOnStream()
    {
        // Arrange: a stream, and text with non-ASCII characters
        using var stream = new MemoryStream();
        const string text = "{\"v\":1,\"cmd\":\"ping\",\"note\":\"Caf\u00e9 \u2615\"}";

        // Act: write one line and read it back
        await DaemonProtocol.WriteLineAsync(stream, text, CancellationToken.None);
        var written = stream.ToArray();
        stream.Position = 0;
        var read = await DaemonProtocol.ReadLineAsync(stream, CancellationToken.None);

        // Assert: one line feed ends the line, and the text is the same
        Assert.Equal((byte)'\n', written[^1]);
        Assert.Equal(text, read);
    }

    /// <summary>
    ///     Test that only the first line of a stream is read, that a carriage return is dropped, that an unterminated
    ///     line at the end of the stream is returned, and that an empty stream gives nothing.
    /// </summary>
    [Fact]
    public async Task DaemonProtocol_ReadLine_VariousStreams_ReadsFirstLineOnly()
    {
        // Arrange / Act: four streams
        var twoLines = await ReadFrom("first\nsecond\n");
        var crLf = await ReadFrom("first\r\n");
        var unterminated = await ReadFrom("first");
        var empty = await ReadFrom(string.Empty);

        // Assert: one connection carries one request
        Assert.Equal("first", twoLines);
        Assert.Equal("first", crLf);
        Assert.Equal("first", unterminated);
        Assert.Null(empty);
    }

    /// <summary>
    ///     Test that a line of exactly the limit is read and one byte more is refused.
    /// </summary>
    [Fact]
    public async Task DaemonProtocol_ReadLine_AtAndAboveLimit_AcceptsLimitAndRejectsMore()
    {
        // Arrange: a line of the limit and a line one byte longer, and a long one that spans many chunks
        var atLimit = new string('a', DaemonProtocol.MaxLineBytes) + "\n";
        var aboveLimit = new string('a', DaemonProtocol.MaxLineBytes + 1) + "\n";
        var farAbove = new string('a', DaemonProtocol.MaxLineBytes * 3) + "\nrest";

        // Act: read them
        var accepted = await ReadFrom(atLimit);
        var tooLong = await Assert.ThrowsAsync<DaemonProtocolException>(() => ReadFrom(aboveLimit));
        var muchTooLong = await Assert.ThrowsAsync<DaemonProtocolException>(() => ReadFrom(farAbove));

        // Assert: the limit is inclusive, and the message names it
        Assert.Equal(DaemonProtocol.MaxLineBytes, accepted!.Length);
        Assert.Contains(DaemonProtocol.MaxLineBytes.ToString(CultureInfo.InvariantCulture), tooLong.Message, StringComparison.Ordinal);
        Assert.NotNull(muchTooLong);
    }

    /// <summary>
    ///     Test that a line that is too long, or contains a line feed, cannot be written.
    /// </summary>
    [Fact]
    public async Task DaemonProtocol_WriteLine_TooLongOrWithLineFeed_ThrowsProtocolException()
    {
        // Arrange: a stream that must stay empty
        using var stream = new MemoryStream();

        // Act / Assert: both are refused before any byte is written
        await Assert.ThrowsAsync<DaemonProtocolException>(
            () => DaemonProtocol.WriteLineAsync(stream, new string('a', DaemonProtocol.MaxLineBytes + 1), CancellationToken.None));
        await Assert.ThrowsAsync<DaemonProtocolException>(
            () => DaemonProtocol.WriteLineAsync(stream, "two\nlines", CancellationToken.None));
        Assert.Equal(0, stream.Length);
    }

    /// <summary>
    ///     Test that the serialization methods reject null.
    /// </summary>
    [Fact]
    public void DaemonProtocol_Serialize_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: nothing can be written for null
        Assert.Throws<ArgumentNullException>(() => DaemonProtocol.Serialize((DaemonRequest)null!));
        Assert.Throws<ArgumentNullException>(() => DaemonProtocol.Serialize((DaemonResponse)null!));
        Assert.Throws<ArgumentNullException>(() => DaemonProtocol.ParseRequest(null!));
        Assert.Throws<ArgumentNullException>(() => DaemonProtocol.ParseResponse(null!));
    }

    /// <summary>
    ///     Reads the first line of a text with the protocol's reader.
    /// </summary>
    /// <param name="text">The text of the stream.</param>
    /// <returns>The line, or <see langword="null"/> for an empty stream.</returns>
    private static async Task<string?> ReadFrom(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return await DaemonProtocol.ReadLineAsync(stream, CancellationToken.None);
    }
}
