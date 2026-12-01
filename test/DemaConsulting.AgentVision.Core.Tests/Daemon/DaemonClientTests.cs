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

using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="DaemonClient"/>: the typed commands against a real in-process daemon, and the
///     timeouts, version check, and remote errors against scripted daemons that answer as no real daemon would.
/// </summary>
public class DaemonClientTests
{
    /// <summary>
    ///     The version that the scripted daemons pretend to speak.
    /// </summary>
    private const int OtherVersion = 1;

    /// <summary>
    ///     Test that the protocol version that the client publishes is the one that its requests carry and that a
    ///     real daemon reports, so a program can compare the two to explain a mismatch.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task DaemonClient_ProtocolVersion_MatchesProtocolAndRunningDaemon()
    {
        // Arrange: a running daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: ask the daemon for its version
        var ping = daemon.Client.Ping();

        // Assert: the constant is the wire version 3 and equals the version of the protocol and the daemon
        Assert.Equal(3, DaemonClient.ProtocolVersion);
        Assert.Equal(DaemonProtocol.ProtocolVersion, DaemonClient.ProtocolVersion);
        Assert.Equal(DaemonClient.ProtocolVersion, ping.ProtocolVersion);
    }

    /// <summary>
    ///     Test that a client reports a missing daemon at once, from the lock file, without trying to connect.
    /// </summary>
    [Fact]
    public void DaemonClient_Ping_NoDaemon_ThrowsNotRunning()
    {
        // Arrange: an endpoint that nobody serves
        using var folder = new TempDirectory();
        var client = new DaemonClient(TestDaemon.NewEndpoint(folder));

        // Act / Assert: the pre-check names the remedy; a connect attempt would have given another exception
        var exception = Assert.Throws<DaemonNotRunningException>(() => client.Ping());
        Assert.Contains("agentvision start", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a lock file and a socket that a crashed daemon left behind do not count as a daemon.
    /// </summary>
    [Fact]
    public void DaemonClient_Ping_StaleLeftovers_ThrowsNotRunning()
    {
        // Arrange: a lock file that nobody holds, and (on Unix) a socket file that nobody serves
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        File.WriteAllText(endpoint.LockFilePath, "stale");
        var socket = endpoint.SocketFilePath;
        if (socket != null)
        {
            File.WriteAllText(socket, "stale");
        }

        try
        {
            // Act / Assert: no daemon, and no waiting for a connection that cannot succeed
            Assert.Throws<DaemonNotRunningException>(() => new DaemonClient(endpoint).Ping());
        }
        finally
        {
            if (socket != null)
            {
                File.Delete(socket);
            }
        }
    }

    /// <summary>
    ///     Test that a daemon that holds the lock but never accepts the connection is reported after the connect
    ///     timeout.
    /// </summary>
    [Fact]
    public void DaemonClient_Ping_LockHeldButNobodyAccepts_ThrowsDaemonExceptionAfterConnectTimeout()
    {
        // Arrange: a lock holder that listens on nothing
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var holder = new ScriptedDaemon(endpoint, _ => null, listen: false);
        var client = new DaemonClient(endpoint, new DaemonClientOptions { ConnectTimeout = TimeSpan.FromMilliseconds(400) });

        // Act / Assert: the base exception, not the not-running one, because a daemon is said to exist
        var exception = Assert.Throws<DaemonException>(() => client.Ping());
        Assert.Contains("did not accept the connection", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a warm-up of less than one millisecond is not silently sent as zero: the protocol carries whole
    ///     milliseconds, rounded up.
    /// </summary>
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.4, 1)]
    [InlineData(1.0, 1)]
    [InlineData(1.2, 2)]
    [InlineData(250.0, 250)]
    public void DaemonClient_Open_WarmUpPrecision_SentAsWholeMillisecondsRoundedUp(double warmUpMilliseconds, int expected)
    {
        // Arrange: a scripted daemon that remembers the request line and answers with a bare success
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var lines = new List<string>();
        using var scripted = new ScriptedDaemon(endpoint, line =>
        {
            lines.Add(line);
            return DaemonProtocol.Serialize(new DaemonResponse { Ok = true });
        });
        var client = new DaemonClient(endpoint);

        // Act: open a camera with the warm-up (the bare answer has no payload, so the call itself fails)
        Record.Exception(() => client.Open("0", new CameraOpenOptions { WarmUp = TimeSpan.FromMilliseconds(warmUpMilliseconds) }));

        // Assert: the request carries whole milliseconds, and a positive warm-up is never zero
        Assert.Equal(expected, Assert.Single(lines.Select(DaemonProtocol.ParseRequest)).WarmUpMilliseconds);
    }

    /// <summary>
    ///     Test that a pipe that refuses this user (the access control of another user's daemon) is reported as a
    ///     daemon exception that explains it, not as a raw access exception.
    /// </summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void DaemonClient_Ping_PipeRefusesThisUser_ThrowsDaemonExceptionWithExplanation()
    {
        // Arrange: Windows only (a pipe access control that denies this user); a lock holder and a pipe that denies access
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The access control of a pipe is checked on Windows.");
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var holder = new ScriptedDaemon(endpoint, _ => null, listen: false);
        using var pipe = CreateDeniedPipe(endpoint.PipeName);
        var client = new DaemonClient(endpoint, new DaemonClientOptions { ConnectTimeout = TimeSpan.FromSeconds(5) });

        // Act / Assert: the refusal is a daemon exception with its cause, and says what to do
        var exception = Assert.Throws<DaemonException>(() => client.Ping());
        Assert.IsType<UnauthorizedAccessException>(exception.InnerException);
        Assert.Contains("another user", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Creates a pipe whose access control denies reading and writing to the current user.
    /// </summary>
    /// <param name="name">The pipe name.</param>
    /// <returns>The server end, which stays valid until it is disposed.</returns>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static System.IO.Pipes.NamedPipeServerStream CreateDeniedPipe(string name)
    {
        var security = new System.IO.Pipes.PipeSecurity();
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        security.AddAccessRule(new System.IO.Pipes.PipeAccessRule(
            user, System.IO.Pipes.PipeAccessRights.ReadWrite, System.Security.AccessControl.AccessControlType.Deny));
        security.AddAccessRule(new System.IO.Pipes.PipeAccessRule(
            user, System.IO.Pipes.PipeAccessRights.CreateNewInstance, System.Security.AccessControl.AccessControlType.Allow));
        return System.IO.Pipes.NamedPipeServerStreamAcl.Create(
            name, System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous, 0, 0, security);
    }

    /// <summary>
    ///     Test that a daemon that accepts but never answers is reported after the response timeout.
    /// </summary>
    [Fact]
    public void DaemonClient_Ping_DaemonNeverAnswers_ThrowsDaemonExceptionAfterResponseTimeout()
    {
        // Arrange: a scripted daemon that reads the request and says nothing
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => null);
        var client = new DaemonClient(endpoint, new DaemonClientOptions { ResponseTimeout = TimeSpan.FromMilliseconds(400) });

        // Act / Assert: the client gives up with a message that says what to do
        var exception = Assert.Throws<DaemonException>(() => client.Ping());
        Assert.Contains("did not answer", exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision stop", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the long commands use the long response timeout and the short ones do not.
    /// </summary>
    [Fact]
    public void DaemonClient_Open_DaemonNeverAnswers_UsesLongResponseTimeout()
    {
        // Arrange: a daemon that never answers, and a client with a short and a long limit
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => null);
        var client = new DaemonClient(
            endpoint,
            new DaemonClientOptions
            {
                ResponseTimeout = TimeSpan.FromMilliseconds(200),
                LongResponseTimeout = TimeSpan.FromMilliseconds(1500)
            });

        // Act: the command that can open a camera waits for the long limit
        var exception = Assert.Throws<DaemonException>(() => client.Open("0"));

        // Assert: the message names the long limit, not the short one (the wait itself is not asserted)
        Assert.Contains("1.5 seconds", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a daemon that speaks another protocol version is reported with both versions and the remedy,
    ///     whether it answers with an error or with a success.
    /// </summary>
    /// <param name="answer">What the scripted daemon answers.</param>
    [Theory]
    [InlineData("{\"v\":1,\"ok\":false,\"error\":{\"kind\":\"protocolVersion\",\"message\":\"no\"}}")]
    [InlineData("{\"v\":1,\"ok\":true,\"status\":{\"cameras\":[]}}")]
    public void DaemonClient_GetStatus_OtherProtocolVersion_ThrowsProtocolExceptionWithRemedy(string answer)
    {
        // Arrange: a daemon that answers as another version would
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => answer);
        var client = new DaemonClient(endpoint);

        // Act: ask for the status
        var exception = Assert.Throws<DaemonProtocolException>(() => client.GetStatus());

        // Assert: the message names both versions and says to stop and start the daemon
        Assert.Contains("version", exception.Message, StringComparison.Ordinal);
        Assert.Contains(DaemonProtocol.ProtocolVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision stop", exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision start", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the version in the message is the version of the daemon: a daemon of protocol version 1, which
    ///     is what a daemon of the previous release speaks, is refused with both versions named.
    /// </summary>
    [Fact]
    public void DaemonClient_GetStatus_DaemonOfVersion1_MessageNamesBothVersionsAndRemedy()
    {
        // Arrange: a daemon of version 1, as an older AgentVision left running
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => "{\"v\":1,\"ok\":true}");

        // Act / Assert: the message names version 1 (the daemon), version 3 (the client), and the remedy
        var exception = Assert.Throws<DaemonProtocolException>(() => new DaemonClient(endpoint).GetStatus());
        Assert.Contains($"version {OtherVersion}", exception.Message, StringComparison.Ordinal);
        Assert.Contains("version 3", exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision stop", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a daemon of another version whose payload cannot be read is still reported as a version mismatch,
    ///     and not as an unreadable payload.
    /// </summary>
    /// <param name="answer">What the scripted daemon answers.</param>
    [Theory]
    [InlineData("{\"v\":1,\"ok\":true,\"status\":\"strange\"}")]
    [InlineData("{\"v\":1,\"ok\":true,\"open\":42}")]
    [InlineData("{\"v\":1,\"ok\":false,\"error\":\"strange\"}")]
    public void DaemonClient_GetStatus_OtherVersionWithUnreadablePayload_ReportsVersionMismatch(string answer)
    {
        // Arrange: a daemon of version 1 whose payload has another shape than this version's
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => answer);

        // Act: ask for the status
        var exception = Assert.Throws<DaemonProtocolException>(() => new DaemonClient(endpoint).GetStatus());

        // Assert: the envelope is checked first, so the message names both versions and the remedy
        Assert.Contains($"version {OtherVersion}", exception.Message, StringComparison.Ordinal);
        Assert.Contains("version 3", exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision stop", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an answer without the response envelope is a protocol failure and not a success.
    /// </summary>
    /// <param name="answer">What the scripted daemon answers.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"ok\":true}")]
    [InlineData("{\"v\":2}")]
    [InlineData("{\"v\":2,\"ok\":false}")]
    public void DaemonClient_Ping_AnswerWithoutEnvelope_ThrowsProtocolException(string answer)
    {
        // Arrange: a daemon that answers with an incomplete envelope
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(endpoint, _ => answer);

        // Act / Assert: the client refuses it
        Assert.Throws<DaemonProtocolException>(() => new DaemonClient(endpoint).Ping());
    }

    /// <summary>
    ///     Test that the constructor rejects time limits that are zero, negative, or infinite, so that a client never
    ///     waits without a bound.
    /// </summary>
    /// <param name="connectMilliseconds">The connect limit.</param>
    /// <param name="responseMilliseconds">The response limit.</param>
    /// <param name="longMilliseconds">The long response limit.</param>
    [Theory]
    [InlineData(-1, 2000, 3000)]
    [InlineData(0, 2000, 3000)]
    [InlineData(1000, -1, 3000)]
    [InlineData(1000, 0, 3000)]
    [InlineData(1000, 2000, -1)]
    [InlineData(1000, 2000, -7)]
    public void DaemonClient_Constructor_UnboundedOrNonPositiveTimeout_ThrowsArgumentOutOfRangeException(
        int connectMilliseconds,
        int responseMilliseconds,
        int longMilliseconds)
    {
        // Arrange: options with one invalid limit; -1 is Timeout.Infinite
        var options = new DaemonClientOptions
        {
            ConnectTimeout = TimeSpan.FromMilliseconds(connectMilliseconds),
            ResponseTimeout = TimeSpan.FromMilliseconds(responseMilliseconds),
            LongResponseTimeout = TimeSpan.FromMilliseconds(longMilliseconds)
        };

        // Act / Assert: the client refuses to be built with them
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaemonClient(options: options));
    }

    /// <summary>
    ///     Test that a time limit beyond what the operating system can wait for is rejected.
    /// </summary>
    [Fact]
    public void DaemonClient_Constructor_HugeTimeout_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: sixty days of milliseconds do not fit the wait of the operating system
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DaemonClient(options: new DaemonClientOptions { ConnectTimeout = TimeSpan.FromDays(60) }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DaemonClient(options: new DaemonClientOptions { ResponseTimeout = Timeout.InfiniteTimeSpan }));
    }

    /// <summary>
    ///     Test that a snap through a client of this version is refused with the remedy by a daemon of protocol
    ///     version 1, which would not understand the renamed capture options.
    /// </summary>
    [Fact]
    public void DaemonClient_Snap_DaemonOfVersion1_ThrowsProtocolExceptionWithRemedy()
    {
        // Arrange: a version 1 daemon that refuses the request as the old handler did
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(
            endpoint,
            _ => "{\"v\":1,\"ok\":false,\"error\":{\"kind\":\"protocolVersion\",\"message\":\"The daemon speaks protocol version 1.\"}}");

        // Act: snap with capture options
        var request = new SnapRequest("0", folder.File("a.png")) { Options = new CameraOpenOptions { Width = 640 } };
        var exception = Assert.Throws<DaemonProtocolException>(() => new DaemonClient(endpoint).Snap(request));

        // Assert: the remedy is to stop and start the daemon
        Assert.Contains("agentvision stop", exception.Message, StringComparison.Ordinal);
        Assert.Contains("agentvision start", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that ping and shutdown work against a daemon of another version, so that it can always be recognized
    ///     and stopped, even when its payload cannot be read.
    /// </summary>
    [Fact]
    public void DaemonClient_PingAndShutdown_DaemonOfOtherVersion_StillWork()
    {
        // Arrange: a daemon of version 1 whose payloads have another shape
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var daemon = new ScriptedDaemon(
            endpoint,
            request => request.Contains("\"ping\"", StringComparison.Ordinal)
                ? "{\"v\":1,\"ok\":true,\"ping\":\"strange\"}"
                : "{\"v\":1,\"ok\":true,\"close\":42}");
        var client = new DaemonClient(endpoint);

        // Act: ping and shut down
        var ping = client.Ping();
        var shutdown = client.Shutdown();

        // Assert: the version is known, and the shutdown counts as done
        Assert.Equal(OtherVersion, ping.ProtocolVersion);
        Assert.Empty(shutdown.Closed);
    }

    /// <summary>
    ///     Test that an answer that is not a protocol message is reported as a protocol failure, and that a closed
    ///     connection without an answer is reported.
    /// </summary>
    [Fact]
    public void DaemonClient_Ping_GarbageOrNoAnswer_ThrowsProtocolOrDaemonException()
    {
        // Arrange: a daemon that answers garbage, and one that hangs up
        using var folder = new TempDirectory();
        var garbageEndpoint = TestDaemon.NewEndpoint(folder);
        using (var garbage = new ScriptedDaemon(garbageEndpoint, _ => "this is not json"))
        {
            // Act / Assert: garbage is a protocol failure
            Assert.Throws<DaemonProtocolException>(() => new DaemonClient(garbageEndpoint).Ping());
        }

        var emptyEndpoint = TestDaemon.NewEndpoint(folder);
        using var empty = new ScriptedDaemon(emptyEndpoint, _ => string.Empty);

        // An empty line is not a response either
        Assert.Throws<DaemonProtocolException>(() => new DaemonClient(emptyEndpoint).Ping());
    }

    /// <summary>
    ///     Test that a failure of the daemon becomes a request exception with its kind, and that the daemon keeps
    ///     answering afterwards.
    /// </summary>
    [Fact]
    public async Task DaemonClient_Snap_UnknownCamera_ThrowsRequestExceptionWithKindAndDaemonSurvives()
    {
        // Arrange: a running daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();

        // Act: snap a camera that does not exist
        var exception = Assert.Throws<DaemonRequestException>(
            () => daemon.Client.Snap(new SnapRequest("99", folder.File("a.png"))));

        // Assert: the kind and the message of the daemon arrive, and the daemon still answers
        Assert.Equal(DaemonErrorKind.CameraNotFound, exception.Kind);
        Assert.Contains("'99'", exception.Message, StringComparison.Ordinal);
        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
    }

    /// <summary>
    ///     Test that every typed command reaches the daemon and returns its typed answer.
    /// </summary>
    [Fact]
    public async Task DaemonClient_Commands_AgainstDaemon_ReturnTypedResults()
    {
        // Arrange: a daemon with two cameras
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        var client = daemon.Client;

        // Act: use every command
        var ping = client.Ping();
        var empty = client.GetStatus();
        var opened = client.Open("Alpha", new CameraOpenOptions { WarmUp = TimeSpan.Zero });
        var openedAgain = client.Open("Fake:a");
        var snap = client.Snap(new SnapRequest("Beta", folder.File("b.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 16, 8)))
        {
            Options = TestCameras.QuickOptions()
        });
        var status = client.GetStatus();
        var closedOne = client.Close("Alpha");
        var closedAll = client.CloseAll();
        var closedNone = client.CloseAll();
        var shutdown = client.Shutdown();

        // Assert: each answer is the typed result of its command
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
        Assert.Empty(empty.Cameras);
        Assert.Equal("Fake:a", opened.Camera.Id);
        Assert.False(opened.AlreadyOpen);
        Assert.True(openedAgain.AlreadyOpen);
        Assert.Equal((16, 8), (snap.Outputs[0].Width, snap.Outputs[0].Height));
        Assert.True(snap.Frames[0].OpenedNow);
        Assert.Equal(new[] { "Fake:a", "Fake:b" }, status.Cameras.Select(camera => camera.Camera.Id));
        Assert.Equal("Fake:a", Assert.Single(closedOne.Closed).Id);
        Assert.Equal("Fake:b", Assert.Single(closedAll.Closed).Id);
        Assert.Empty(closedNone.Closed);
        Assert.Empty(shutdown.Closed);
    }

    /// <summary>
    ///     Test that the options of an open call reach the daemon.
    /// </summary>
    [Fact]
    public async Task DaemonClient_Open_WithSizeOptions_DaemonOpensThatFormat()
    {
        // Arrange: a daemon over a camera with two formats
        var camera = new CameraInfo(
            "Fake:0",
            "Two Formats",
            "Two Formats",
            "Fake",
            [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 30)]);
        var jpeg = SyntheticFrames.SolidJpeg(64, 48, 90);
        var source = new FakeCameraSource([camera])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index), index)
        };
        await using var daemon = TestDaemon.Start(source);

        // Act: open with a small size
        var opened = daemon.Client.Open("0", new CameraOpenOptions { Width = 32, Height = 24, WarmUp = TimeSpan.Zero });

        // Assert: the daemon opened that format
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), opened.Camera.Format);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), source.LastDevice.Format);
    }

    /// <summary>
    ///     Test that every output option of a snap reaches the daemon as the protocol member that belongs to it, and
    ///     that the options that were not given are not sent.
    /// </summary>
    [Fact]
    public void DaemonClient_Snap_OutputOptions_AreSentAsProtocolMembers()
    {
        // Arrange: a scripted daemon that remembers the request lines and answers with a snap result
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var lines = new List<string>();
        var answer = DaemonProtocol.Serialize(new DaemonResponse
        {
            Ok = true,
            Snap = new SnapResult(
                [new SavedImageInfo("x", 10, 8, 0.5, new CropRectangle(1, 2, 10, 8), 64, 48)],
                [new SnapFrame(new SnapCameraInfo(0, "Fake:0", "Fake", "Fake", new CameraFormat(64, 48, "JPEG", 30)), 64, 48, 1, DateTimeOffset.UnixEpoch, false)])
        });
        using var scripted = new ScriptedDaemon(endpoint, line =>
        {
            lines.Add(line);
            return answer;
        });
        var client = new DaemonClient(endpoint);
        ImageOutputOptions[] outputs =
        [
            ImageOutputOptions.None,
            new ImageOutputOptions { Region = ImageRegion.FromPixels(new CropRectangle(1, 2, 3, 4)) },
            new ImageOutputOptions { Region = ImageRegion.FromFractions(0.25, 0.5, 0.5, 0.5), Scale = ImageScale.FromFactor(0.5) },
            new ImageOutputOptions
            {
                Region = ImageRegion.FromCells("D4:C3"),
                Scale = ImageScale.FromMaxSize(800),
                ShowGrid = true,
                Grid = ImageGrid.Parse("4x3")
            },

            // A custom grid that nothing draws or names cells with: the daemon refuses a grid size alone
            new ImageOutputOptions { Grid = ImageGrid.Parse("4x3") }
        ];

        // Act: snap one request that carries all of the outputs, and read the request line back
        var result = client.Snap(new SnapRequest("0", outputs.Select((output, index) => new SnapOutput(folder.File($"a{index}.png"), output)).ToList()));
        var request = Assert.Single(lines.Select(DaemonProtocol.ParseRequest));
        var members = request.Outputs!;

        // Assert: the answer carries the size of the frame and the region, and each output has exactly its members
        Assert.Equal((64, 48), (result.Outputs[0].SourceWidth, result.Outputs[0].SourceHeight));
        Assert.Equal(new CropRectangle(1, 2, 10, 8), result.Outputs[0].Region);
        Assert.Equal(5, members.Count);
        Assert.Null(members[0].Crop);
        Assert.Null(members[0].Region);
        Assert.Null(members[0].Cells);
        Assert.Null(members[0].MaxSize);
        Assert.Null(members[0].Scale);
        Assert.Null(members[0].Grid);
        Assert.Null(members[0].GridSize);
        Assert.Equal(new CropRectangle(1, 2, 3, 4), members[1].Crop);
        Assert.Equal(new DaemonFractionRegion(0.25, 0.5, 0.5, 0.5), members[2].Region);
        Assert.Equal(0.5, members[2].Scale);
        Assert.Null(members[2].Grid);
        Assert.Equal("C3:D4", members[3].Cells);
        Assert.Equal(800, members[3].MaxSize);
        Assert.True(members[3].Grid);
        Assert.Equal("4x3", members[3].GridSize);
        Assert.Null(members[3].Crop);
        Assert.Null(members[3].Region);
        Assert.Null(members[4].Grid);
        Assert.Null(members[4].GridSize);
    }

    /// <summary>
    ///     Test that a relative output path is refused by the client, because the daemon cannot know the directory of
    ///     the caller.
    /// </summary>
    [Fact]
    public void DaemonClient_Snap_RelativeOutputPath_ThrowsArgumentException()
    {
        // Arrange: a client (no daemon is needed: the path is checked first)
        using var folder = new TempDirectory();
        var client = new DaemonClient(TestDaemon.NewEndpoint(folder));

        // Act / Assert: relative and empty paths are refused before anything is sent
        Assert.Throws<ArgumentException>(() => client.Snap(new SnapRequest("0", "relative.png")));
        Assert.Throws<ArgumentException>(() => client.Snap(new SnapRequest("0", " ")));
    }

    /// <summary>
    ///     Test that null arguments are rejected.
    /// </summary>
    [Fact]
    public void DaemonClient_Commands_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a client
        using var folder = new TempDirectory();
        var client = new DaemonClient(TestDaemon.NewEndpoint(folder));

        // Act / Assert: nothing can be sent for null
        Assert.Throws<ArgumentNullException>(() => client.Open(null!));
        Assert.Throws<ArgumentNullException>(() => client.Close(null!));
        Assert.Throws<ArgumentNullException>(() => client.Snap(null!));
    }
}
