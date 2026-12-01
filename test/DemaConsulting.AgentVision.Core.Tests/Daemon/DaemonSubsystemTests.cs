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
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Subsystem tests for the Daemon subsystem: a real in-process server and client over real pipes, with two fake
///     cameras and the real Imaging subsystem, exercising the endpoint, the protocol, the registry, the handler, the
///     server, and the client together.
/// </summary>
public class DaemonSubsystemTests
{
    /// <summary>
    ///     The longest a test waits for something that should happen at once.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that a camera is opened once and then serves every snap from memory.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_HostHotCameras_OpenOnceSnapMany_CameraOpenedOnce()
    {
        // Arrange: a daemon with two cameras, and a folder
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();

        // Act: open a camera, snap it five times, and snap the other camera cold
        var opened = daemon.Client.Open("Alpha", new CameraOpenOptions { WarmUp = TimeSpan.Zero });
        var snaps = Enumerable.Range(0, 5)
            .Select(index => daemon.Client.Snap(new SnapRequest("Alpha", folder.File($"a{index}.png"))))
            .ToList();
        var cold = daemon.Client.Snap(new SnapRequest("Beta", folder.File("b.png")) { Options = TestCameras.QuickOptions() });
        var status = daemon.Client.GetStatus();

        // Assert: the camera was opened by the open only, the cold snap opened the other, and both are hot
        Assert.False(opened.AlreadyOpen);
        Assert.All(snaps, snap => Assert.False(snap.Frames[0].OpenedNow));
        Assert.All(snaps, snap => Assert.Equal((64, 48), (snap.Outputs[0].Width, snap.Outputs[0].Height)));
        Assert.True(cold.Frames[0].OpenedNow);
        Assert.Equal(2, daemon.Source.Devices.Count);
        Assert.Equal(2, status.Cameras.Count);
        Assert.Equal(6, Directory.GetFiles(folder.Path).Length);
    }

    /// <summary>
    ///     Test that a picture that is taken through the daemon (every output option mapped to the protocol and back)
    ///     has the very bytes and the very result of the picture that the one-shot snapshot takes of the same frame,
    ///     for every way to name the region, to scale, and to draw the grid.
    /// </summary>
    /// <param name="scenario">The output scenario of <see cref="TestOutputs"/>.</param>
    /// <param name="extension">The extension of the file, which chooses the format.</param>
    [Theory]
    [InlineData("none", ".png")]
    [InlineData("crop", ".png")]
    [InlineData("region", ".png")]
    [InlineData("cell", ".png")]
    [InlineData("cell-range", ".png")]
    [InlineData("max-size", ".png")]
    [InlineData("scale", ".png")]
    [InlineData("grid", ".png")]
    [InlineData("grid-size", ".png")]
    [InlineData("cell-grid-max-size", ".png")]
    [InlineData("cell-grid-max-size", ".jpg")]
    [InlineData("cell-grid-max-size", ".bmp")]
    public async Task DaemonSubsystem_Snap_OutputOptions_IdenticalToOneShotSnapshot(string scenario, string extension)
    {
        // Arrange: a daemon and a one-shot snapper over the same synthetic picture, and a folder
        await using var daemon = TestDaemon.Start(TestCameras.GradientStreamingSource());
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        using var folder = new TempDirectory();
        var output = TestOutputs.Create(scenario);
        var coldPath = folder.File("cold" + extension);
        var hotPath = folder.File("hot" + extension);

        // Act: take the picture both ways
        var cold = snapper.Snap(new SnapRequest("0", coldPath, output) { Options = TestCameras.QuickOptions() }).Outputs[0];
        var hot = daemon.Client.Snap(new SnapRequest("0", hotPath, output) { Options = TestCameras.QuickOptions() }).Outputs[0];

        // Assert: same picture size, same frame size, same region, and the same bytes
        Assert.Equal((cold.Width, cold.Height), (hot.Width, hot.Height));
        Assert.Equal((cold.SourceWidth, cold.SourceHeight), (hot.SourceWidth, hot.SourceHeight));
        Assert.Equal(cold.Region, hot.Region);
        Assert.Equal(
            await File.ReadAllBytesAsync(coldPath, TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(hotPath, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Test that the pictures are cropped and saved in the format of the extension, and that the files are the size
    ///     of the crop.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_HostHotCameras_SnapCropPngAndJpeg_FilesHaveCropSize()
    {
        // Arrange: a daemon and a folder
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        var crop = new CropRectangle(8, 4, 20, 16);

        // Act: snap the same crop as PNG and JPEG
        var png = daemon.Client.Snap(new SnapRequest("0", folder.File("c.png"), TestCameras.CropOutput(crop)) { Options = TestCameras.QuickOptions() });
        var jpeg = daemon.Client.Snap(new SnapRequest("0", folder.File("c.jpg"), TestCameras.CropOutput(crop)));

        // Assert: both files have the size of the crop
        using var savedPng = PngCodec.Load(png.Outputs[0].Path);
        using var savedJpeg = JpegCodec.Load(jpeg.Outputs[0].Path);
        Assert.Equal((20, 16), (savedPng.Width, savedPng.Height));
        Assert.Equal((20, 16), (savedJpeg.Width, savedJpeg.Height));
    }

    /// <summary>
    ///     Test that closing one camera leaves the other hot, and that a camera that was closed is opened again by the
    ///     next snap.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_HostHotCameras_CloseOne_OtherStaysHotAndClosedOneReopensOnSnap()
    {
        // Arrange: two open cameras
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        daemon.Client.Open("Alpha", TestCameras.QuickOptions());
        daemon.Client.Open("Beta", TestCameras.QuickOptions());

        // Act: close Alpha, snap Beta, and snap Alpha again
        daemon.Client.Close("Alpha");
        var statusAfterClose = daemon.Client.GetStatus();
        var beta = daemon.Client.Snap(new SnapRequest("Beta", folder.File("b.png")));
        var alpha = daemon.Client.Snap(new SnapRequest("Alpha", folder.File("a.png")) { Options = TestCameras.QuickOptions() });

        // Assert: only Beta was hot, Beta did not reopen, Alpha did, and three devices were opened in all
        Assert.Equal("Fake:b", Assert.Single(statusAfterClose.Cameras).Camera.Id);
        Assert.False(beta.Frames[0].OpenedNow);
        Assert.True(alpha.Frames[0].OpenedNow);
        Assert.Equal(3, daemon.Source.Devices.Count);
    }

    /// <summary>
    ///     Test that a camera that two backends report is one hot camera: the index and the name reach it, and a request
    ///     for the other backend entry is refused without a second open.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_PhysicalCamera_BackendEntriesOfOneCamera_ShareOneHotCamera()
    {
        // Arrange: a daemon over one camera that Media Foundation and DirectShow both report
        var jpeg = SyntheticFrames.SolidJpeg(TestCameras.FrameWidth, TestCameras.FrameHeight, 200);
        CameraFormat[] formats = [new(TestCameras.FrameWidth, TestCameras.FrameHeight, "JPEG", 30)];
        var source = new FakeCameraSource(
        [
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
        await using var daemon = TestDaemon.Start(source);

        // Act: open the camera by index, ask for it by name, and ask for the other backend entry
        var byIndex = daemon.Client.Open("0", TestCameras.QuickOptions());
        var byName = daemon.Client.Open("desk webcam", TestCameras.QuickOptions());
        var refused = Assert.Throws<DaemonRequestException>(
            () => daemon.Client.Open("DirectShow:desk", TestCameras.QuickOptions()));
        var status = daemon.Client.GetStatus();

        // Assert: one device runs through the preferred backend, the name reached it, and the other entry was refused
        Assert.False(byIndex.AlreadyOpen);
        Assert.True(byName.AlreadyOpen);
        Assert.Single(source.Devices);
        Assert.Equal("MediaFoundation:desk", Assert.Single(status.Cameras).Camera.Id);
        Assert.Contains("MediaFoundation", refused.Message);
        Assert.Contains("index or name", refused.Message);
    }

    /// <summary>
    ///     Test that a daemon keeps the other backend of a camera hot when the preferred backend does not open, and that
    ///     the status shows the backend that runs.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_BackendFallback_FakeSourceFailingFirstBackend_KeepsTheAlternativeHot()
    {
        // Arrange: a daemon over one camera that two backends report, where Media Foundation fails to open
        var source = TestCameras.TwoBackendStreamingSource();
        source.OpeningHook = camera =>
        {
            if (camera.Backend == "MediaFoundation")
            {
                throw new CameraOpenException("Media Foundation says no.");
            }
        };
        await using var daemon = TestDaemon.Start(source);

        // Act: open the camera by index, ask for it by name, and read the status
        var byIndex = daemon.Client.Open("0", TestCameras.QuickOptions());
        var byName = daemon.Client.Open("desk webcam", TestCameras.QuickOptions());
        var status = daemon.Client.GetStatus();

        // Assert: one DirectShow device is hot, the name reached it, and the status names the backend that runs
        Assert.False(byIndex.AlreadyOpen);
        Assert.True(byName.AlreadyOpen);
        Assert.Single(source.Devices);
        Assert.Equal("DirectShow:desk", Assert.Single(status.Cameras).Camera.Id);
    }

    /// <summary>
    ///     Test that a request is one JSON line and the answer is one JSON line with the version, the success flag, and
    ///     the payload.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_Protocol_RawJsonLine_ReturnsJsonLine()
    {
        // Arrange: a daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: send a hand-written status request
        var answer = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":3,\"cmd\":\"status\"}");

        // Assert: one line of JSON, with the envelope and a status payload
        Assert.NotNull(answer);
        Assert.DoesNotContain('\n', answer);
        Assert.StartsWith("{\"v\":3,\"ok\":true,", answer, StringComparison.Ordinal);
        Assert.Contains("\"status\":{", answer, StringComparison.Ordinal);
        Assert.Contains("\"cameras\":[]", answer, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a line that cannot be understood, and a line that is longer than the limit, are answered with an
    ///     error line, for every command of the daemon the answer carries the envelope, and the daemon goes on.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_Protocol_MalformedAndOversizeLines_AnsweredWithErrorLines()
    {
        // Arrange: a daemon, and a line that is one byte over the limit
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        var oversize = System.Text.Encoding.ASCII.GetBytes(new string('x', DaemonProtocol.MaxLineBytes + 1) + "\n");

        // Act: send text that is not JSON, JSON that is not a request, an object without a command, and the long line
        var notJson = await RawPipe.ExchangeAsync(daemon.Endpoint, "this is not json");
        var notRequest = await RawPipe.ExchangeAsync(daemon.Endpoint, "[1,2,3]");
        var noCommand = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":3}");
        var tooLong = await RawPipe.ExchangeBytesAsync(daemon.Endpoint, oversize);

        // Assert: each answer is one line with the envelope and an invalid-request error, and the daemon still answers
        foreach (var answer in new[] { notJson, notRequest, noCommand, tooLong })
        {
            Assert.NotNull(answer);
            Assert.DoesNotContain('\n', answer);
            Assert.StartsWith("{\"v\":3,\"ok\":false,\"error\":{\"kind\":\"invalidRequest\"", answer, StringComparison.Ordinal);
        }

        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
    }

    /// <summary>
    ///     Test that a second server of the same endpoint steps aside, and that the first daemon keeps its cameras.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_SingleInstance_SecondServer_StepsAside()
    {
        // Arrange: a daemon with an open camera, and a second server of the same endpoint
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());
        var intruder = new DaemonServer(
            TestCameras.StreamingSource(),
            daemon.Endpoint,
            new DaemonServerOptions { LockPatience = TimeSpan.FromMilliseconds(50) });

        // Act: run the second server
        var outcome = await intruder.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Patience, TestContext.Current.CancellationToken);
        var status = daemon.Client.GetStatus();

        // Assert: it stepped aside, and the first daemon still holds its camera
        Assert.Equal(DaemonRunOutcome.AlreadyRunning, outcome);
        Assert.Single(status.Cameras);
        Assert.True(daemon.Endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that two users, and two instances of one user, run separate daemons side by side.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_UserIsolation_DifferentUsersAndInstances_RunSeparateDaemons()
    {
        // Arrange: daemons for two users with the same instance name, and one more instance of the first user (the
        // names are unique to this run, because the test hosts of the other frameworks run at the same time)
        var shared = "s" + Guid.NewGuid().ToString("N")[..8];
        var another = "a" + Guid.NewGuid().ToString("N")[..8];
        await using var alice = TestDaemon.Start(
            TestCameras.StreamingSource(),
            endpointFactory: folder => new DaemonEndpoint(shared, folder.Path, "alice"));
        await using var bob = TestDaemon.Start(
            TestCameras.StreamingSource(),
            endpointFactory: folder => new DaemonEndpoint(shared, folder.Path, "bob"));
        await using var other = TestDaemon.Start(
            TestCameras.StreamingSource(),
            endpointFactory: folder => new DaemonEndpoint(another, folder.Path, "alice"));

        // Act: open a camera in the first daemon only
        alice.Client.Open("0", TestCameras.QuickOptions());

        // Assert: the pipes differ, and the cameras of one daemon are not visible in the others
        Assert.Equal(3, new[] { alice.Endpoint.PipeName, bob.Endpoint.PipeName, other.Endpoint.PipeName }.Distinct().Count());
        Assert.Single(alice.Client.GetStatus().Cameras);
        Assert.Empty(bob.Client.GetStatus().Cameras);
        Assert.Empty(other.Client.GetStatus().Cameras);
    }

    /// <summary>
    ///     Test that many clients snapping two cameras at the same time all get their pictures, and that the opens of the
    ///     two cameras run at the same time, so that a slow camera does not hold up the other.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_ConcurrentClients_ManySnapsAcrossCameras_AllSucceed()
    {
        // Arrange: a daemon with two cameras whose opens each wait for the other's open (so that both can only finish
        // when the daemon runs them at the same time), and 24 snaps that start together
        var source = TestCameras.TwoCameraStreamingSource();
        using var barrier = new Barrier(2);
        var overlaps = new System.Collections.Concurrent.ConcurrentBag<bool>();
        source.OpeningHook = _ => overlaps.Add(barrier.SignalAndWait(Patience));
        await using var daemon = TestDaemon.Start(source);
        using var folder = new TempDirectory();
        using var start = new ManualResetEventSlim(false);
        var snaps = Enumerable.Range(0, 24)
            .Select(index => Task.Factory.StartNew(
                () =>
                {
                    start.Wait(Patience);
                    return daemon.Client.Snap(new SnapRequest(index % 2 == 0 ? "Alpha" : "Beta", folder.File($"s{index}.jpg"), TestCameras.CropOutput(new CropRectangle(0, 0, 32, 24)))
                    {
                        Options = TestCameras.QuickOptions()
                    });
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default))
            .ToList();

        // Act: release them all
        start.Set();
        var results = await Task.WhenAll(snaps).WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: every snap produced a 32x24 picture, each camera was opened once, and the two opens overlapped
        Assert.All(results, result => Assert.Equal((32, 24), (result.Outputs[0].Width, result.Outputs[0].Height)));
        Assert.Equal(24, Directory.GetFiles(folder.Path).Length);
        Assert.Equal(2, daemon.Source.Devices.Count);
        Assert.Equal(2, overlaps.Count);
        Assert.All(overlaps, overlapped => Assert.True(overlapped));
    }

    /// <summary>
    ///     Test that every kind of bad request is answered with an error, and the daemon keeps running and keeps its
    ///     cameras.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_ErrorsKeepDaemonAlive_BadRequests_DaemonKeepsRunning()
    {
        // Arrange: a daemon with one open camera
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: an unknown camera, a missing folder, an unsupported extension, a crop outside the picture, a camera
        // that is not open, and an unknown command
        var failures = new List<DaemonRequestException>
        {
            Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(new SnapRequest("7", folder.File("a.png")))),
            Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(new SnapRequest("0", Path.Combine(folder.Path, "no", "a.png")))),
            Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(new SnapRequest("0", folder.File("a.gif")))),
            Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(new SnapRequest("0", folder.File("a.png"), TestCameras.CropOutput(new CropRectangle(50, 40, 30, 30))))),
            Assert.Throws<DaemonRequestException>(() => daemon.Client.Close("Fake Camera 2"))
        };
        var unknown = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":3,\"cmd\":\"dance\"}");
        var statusAfter = daemon.Client.GetStatus();

        // Assert: each failure has its kind, the daemon answers, and the camera is still hot
        Assert.Equal(
            new[] { DaemonErrorKind.CameraNotFound, DaemonErrorKind.Io, DaemonErrorKind.InvalidRequest, DaemonErrorKind.InvalidRequest, DaemonErrorKind.CameraNotFound },
            failures.Select(failure => failure.Kind));
        Assert.Equal(DaemonErrorKind.InvalidRequest, DaemonProtocol.ParseResponse(unknown!).Error!.ErrorKind);
        Assert.Single(statusAfter.Cameras);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that a shutdown request closes the cameras, answers, and stops the server, freeing the endpoint.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_Shutdown_ClosesCamerasAndStops()
    {
        // Arrange: a daemon with two open cameras
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        daemon.Client.Open("Alpha", TestCameras.QuickOptions());
        daemon.Client.Open("Beta", TestCameras.QuickOptions());

        // Act: shut down and wait for the server to stop
        var closed = daemon.Client.Shutdown();
        var outcome = await daemon.WaitForStopAsync();

        // Assert: both cameras were closed and stopped, the server stopped, and the endpoint is free
        Assert.Equal(2, closed.Closed.Count);
        Assert.All(daemon.Source.Devices, device => Assert.True(device.IsDisposed));
        Assert.Equal(DaemonRunOutcome.Stopped, outcome);
        Assert.False(daemon.Endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that the leftovers of a crashed daemon do not look like a daemon to the client, and do not stop a new
    ///     daemon from starting.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_StaleEndpoint_LeftoverFiles_ServerStartsAndClientDetects()
    {
        // Arrange: an endpoint with a stale lock file and (on Unix) a stale socket file
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        await File.WriteAllTextAsync(endpoint.LockFilePath, string.Empty, TestContext.Current.CancellationToken);
        var socket = endpoint.SocketFilePath;
        if (socket != null)
        {
            await File.WriteAllTextAsync(socket, "stale", TestContext.Current.CancellationToken);
        }

        var client = new DaemonClient(endpoint);

        // Act: ask before and after a daemon starts on the endpoint
        var before = Assert.Throws<DaemonNotRunningException>(() => client.Ping());
        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint);
        using var cancel = new CancellationTokenSource();
        var run = server.RunAsync(cancel.Token);
        DaemonPingResult ping;
        try
        {
            ping = client.Ping();
        }
        finally
        {
            await cancel.CancelAsync();
            await run.WaitAsync(Patience, TestContext.Current.CancellationToken);
        }

        // Assert: the client saw no daemon before, and the new daemon answered
        Assert.NotNull(before);
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
    }

    /// <summary>
    ///     Test that a client gives up on a daemon that does not answer, and on a lock holder that does not listen.
    /// </summary>
    [Fact]
    public void DaemonSubsystem_ClientTimeouts_UnresponsiveDaemon_ClientGivesUp()
    {
        // Arrange: one daemon that listens but never answers, and one that holds the lock without listening
        using var folder = new TempDirectory();
        var silentEndpoint = TestDaemon.NewEndpoint(folder);
        var deafEndpoint = TestDaemon.NewEndpoint(folder);
        using var silent = new ScriptedDaemon(silentEndpoint, _ => null);
        using var deaf = new ScriptedDaemon(deafEndpoint, _ => null, listen: false);
        var options = new DaemonClientOptions
        {
            ConnectTimeout = TimeSpan.FromMilliseconds(300),
            ResponseTimeout = TimeSpan.FromMilliseconds(300)
        };

        // Act / Assert: each client gives up with its own message
        var noAnswer = Assert.Throws<DaemonException>(() => new DaemonClient(silentEndpoint, options).GetStatus());
        var noConnection = Assert.Throws<DaemonException>(() => new DaemonClient(deafEndpoint, options).GetStatus());
        Assert.Contains("did not answer", noAnswer.Message, StringComparison.Ordinal);
        Assert.Contains("did not accept", noConnection.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a daemon refuses the commands of another protocol version, but answers ping and shutdown, so that
    ///     it can always be stopped.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_VersionMismatch_OtherVersion_RefusedExceptPingAndShutdown()
    {
        // Arrange: a daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: status, ping, and shutdown from a client of version 9
        var status = DaemonProtocol.ParseResponse((await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":9,\"cmd\":\"status\"}"))!);
        var ping = DaemonProtocol.ParseResponse((await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":9,\"cmd\":\"ping\"}"))!);
        var shutdown = DaemonProtocol.ParseResponse((await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":9,\"cmd\":\"shutdown\"}"))!);
        var outcome = await daemon.WaitForStopAsync();

        // Assert: status is refused with the versions, ping and shutdown work, and the daemon stopped
        Assert.Equal(DaemonErrorKind.ProtocolVersion, status.Error!.ErrorKind);
        Assert.Equal(DaemonProtocol.ProtocolVersion, status.Version);
        Assert.True(ping.Ok);
        Assert.True(shutdown.Ok);
        Assert.Equal(DaemonRunOutcome.Stopped, outcome);
    }

    /// <summary>
    ///     Test, over the real pipe and with hand-written lines, that the renamed capture members reach the daemon and that
    ///     a conflicting snap reports the requested format while the request of the old member names is refused.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_CaptureFormatConflict_SnapWithOtherFormat_ReportsRequestedFormatOverThePipe()
    {
        // Arrange: a daemon over a camera with a large and a small format, and the large one open
        await using var daemon = TestDaemon.Start(TestCameras.TwoFormatStreamingSource());
        using var folder = new TempDirectory();
        daemon.Client.Open("0", TestCameras.QuickOptions());
        var output = folder.File("a.png").Replace("\\", "\\\\", StringComparison.Ordinal);

        // Act: snap with the captureWidth and captureHeight members of protocol version 3, and with the width and
        // height members of version 1 (which the daemon refuses as another version)
        var conflict = DaemonProtocol.ParseResponse((await RawPipe.ExchangeAsync(
            daemon.Endpoint,
            $"{{\"v\":3,\"cmd\":\"snap\",\"camera\":\"0\",\"outputs\":[{{\"path\":\"{output}\"}}],\"captureWidth\":32,\"captureHeight\":24}}"))!);
        var old = DaemonProtocol.ParseResponse((await RawPipe.ExchangeAsync(
            daemon.Endpoint,
            $"{{\"v\":1,\"cmd\":\"snap\",\"camera\":\"0\",\"output\":\"{output}\",\"width\":32,\"height\":24}}"))!);

        // Assert: the version 3 snap succeeds with both formats named; the version 1 snap is refused
        Assert.True(conflict.Ok);
        Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), conflict.Snap!.Frames[0].Camera.Format);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), conflict.Snap.RequestedFormat);
        Assert.Equal(DaemonErrorKind.ProtocolVersion, old.Error!.ErrorKind);
        Assert.Single(daemon.Source.Devices);
    }

    /// <summary>
    ///     Test, over the real pipe, that the answer to a snap carries the mean brightness as the member
    ///     <c>meanBrightness</c>, so that a client can tell a dark picture from a lit one.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task DaemonSubsystem_Snap_DarkCamera_ReportsMeanBrightnessOverThePipe()
    {
        // Arrange: a daemon over a camera that sees almost nothing
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource(5));
        using var folder = new TempDirectory();
        var output = folder.File("dark.png").Replace("\\", "\\\\", StringComparison.Ordinal);

        // Act: snap with a hand-written line
        var line = (await RawPipe.ExchangeAsync(
            daemon.Endpoint,
            $"{{\"v\":3,\"cmd\":\"snap\",\"camera\":\"0\",\"outputs\":[{{\"path\":\"{output}\"}}]}}"))!;
        var answer = DaemonProtocol.ParseResponse(line);

        // Assert: the member is on the wire, and the picture is very dark
        Assert.Contains("\"meanBrightness\":", line, StringComparison.Ordinal);
        Assert.True(answer.Ok);
        Assert.True(CameraImage.IsDark(answer.Snap!.Outputs[0].MeanBrightness));
        Assert.True(File.Exists(folder.File("dark.png")));
    }
}
