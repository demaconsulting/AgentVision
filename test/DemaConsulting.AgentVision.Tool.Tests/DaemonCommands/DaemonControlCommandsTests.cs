using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.DaemonCommands;

/// <summary>
///     Unit tests for the DaemonControlCommands class. The commands talk through the real client and pipe to a daemon
///     that runs in this process over fake cameras, so no camera and no child process is needed.
/// </summary>
[Collection("Sequential")]
public class DaemonControlCommandsTests
{
    /// <summary>
    ///     The first camera of the fake source, with a large and a small format.
    /// </summary>
    private static readonly CameraInfo DeskCamera = new(
        "Fake:0",
        "Desk Camera",
        "Desk Camera (Fake)",
        "Fake",
        [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 15)]);

    /// <summary>
    ///     The second camera of the fake source.
    /// </summary>
    private static readonly CameraInfo SideCamera = new(
        "Fake:1",
        "Side Camera",
        "Side Camera (Fake)",
        "Fake",
        [new CameraFormat(48, 36, "YUYV", 25)]);

    /// <summary>
    ///     Starts a daemon over the two fake cameras.
    /// </summary>
    /// <returns>The daemon.</returns>
    private static TestDaemon StartDaemon() => TestDaemon.Start(new FakeCameraSource([DeskCamera, SideCamera]));

    /// <summary>
    ///     Creates an endpoint in a new folder, which no daemon serves.
    /// </summary>
    /// <param name="folder">The folder of the endpoint's state files.</param>
    /// <returns>The endpoint.</returns>
    private static DaemonEndpoint IdleEndpoint(out TempFolder folder)
    {
        folder = new TempFolder();
        return folder.NewEndpoint();
    }

    /// <summary>
    ///     Test that stop without a daemon says so and succeeds.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Stop_NoDaemon_SaysNotRunningAndExitsZero()
    {
        // Arrange: an endpoint that nobody serves
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;

        // Act: stop
        var result = CommandCapture.Run(context => DaemonControlCommands.Stop(context, endpoint), "stop");

        // Assert: the wanted state is reached, so it is no error
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("The AgentVision daemon is not running.", result.Output.TrimEnd());
        Assert.Equal(string.Empty, result.Error);
    }

    /// <summary>
    ///     Test that stop closes the cameras, ends the daemon, and returns only when the daemon is gone.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Stop_RunningDaemon_ClosesCamerasAndWaitsUntilGone()
    {
        // Arrange: a daemon with one camera open
        using var daemon = StartDaemon();
        daemon.Client.Open("0", new CameraOpenOptions { WarmUp = TimeSpan.Zero });

        // Act: stop
        var result = CommandCapture.Run(context => DaemonControlCommands.Stop(context, daemon.Endpoint), "stop");

        // Assert: it reported the stop, the lock is already free, the server ended, and the camera was released
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("AgentVision daemon stopped.", result.Output.TrimEnd());
        Assert.False(daemon.Endpoint.IsDaemonLockHeld());
        Assert.Equal(DaemonRunOutcome.Stopped, daemon.WaitForStop());
        Assert.Equal(1, daemon.Source.DisposeCount);
    }

    /// <summary>
    ///     Test that status without a daemon says so and succeeds.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_NoDaemon_SaysNotRunningAndExitsZero()
    {
        // Arrange: an endpoint that nobody serves
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, endpoint), "status");

        // Assert: the answer is the plain fact, with exit code 0, followed by the instance that was asked
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            ["The AgentVision daemon is not running.", $"  Instance:  {endpoint.Instance}"],
            result.Output.TrimEnd().Split('\n').Select(line => line.TrimEnd('\r')).ToArray());
    }

    /// <summary>
    ///     Test that status without a daemon names the instance <c>default</c> when no instance is selected.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_NoDaemonNoInstance_ShowsDefaultInstance()
    {
        // Arrange: the default instance, with a state folder that no daemon uses
        using var folder = new TempFolder();
        var endpoint = new DaemonEndpoint(stateFolder: folder.Path);

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, endpoint), "status");

        // Assert: the not-running answer names the instance as default
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("The AgentVision daemon is not running.", result.Output);
        Assert.Contains("  Instance:  default", result.Output);
    }

    /// <summary>
    ///     Test that status of a running daemon names the instance it talks to.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_Running_ShowsInstanceName()
    {
        // Arrange: a daemon of a named instance
        using var daemon = StartDaemon();

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, daemon.Endpoint), "status");

        // Assert: the instance follows the first line
        Assert.Equal(0, result.ExitCode);
        var lines = result.Output.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        Assert.Equal("AgentVision daemon is running.", lines[0]);
        Assert.Equal($"  Instance:  {daemon.Endpoint.Instance}", lines[1]);
    }

    /// <summary>
    ///     Test that status of a daemon without cameras says so.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_NoCamerasOpen_ShowsDaemonAndNoCameras()
    {
        // Arrange: a daemon that holds no camera
        using var daemon = StartDaemon();

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, daemon.Endpoint), "status");

        // Assert: the daemon's process, protocol, and start are shown, and there are no cameras
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("AgentVision daemon is running.", result.Output);
        Assert.Contains($"Process:   {Environment.ProcessId}", result.Output);
        Assert.Contains($"Protocol:  {DaemonClient.ProtocolVersion}", result.Output);
        Assert.Contains("Started:   ", result.Output);
        Assert.Contains("Open cameras: none", result.Output);
    }

    /// <summary>
    ///     Test that status describes every open camera.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_TwoCamerasOpen_ShowsEachCamera()
    {
        // Arrange: a daemon with both cameras open
        using var daemon = StartDaemon();
        var noWarmUp = new CameraOpenOptions { WarmUp = TimeSpan.Zero };
        daemon.Client.Open("0", noWarmUp);
        daemon.Client.Open("1", noWarmUp);

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, daemon.Endpoint), "status");

        // Assert: both cameras are listed with their formats and statistics
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Open cameras: 2", result.Output);
        Assert.Contains("Camera 0: Desk Camera", result.Output);
        Assert.Contains("Camera 1: Side Camera", result.Output);
        Assert.Contains("Id:          Fake:0", result.Output);
        Assert.Contains("Backend:     Fake", result.Output);
        Assert.Contains("Format:      64x48 JPEG 30 fps", result.Output);
        Assert.Contains("Format:      48x36 YUYV 25 fps", result.Output);
        Assert.Contains("Open for:    ", result.Output);
        Assert.Contains("Frames:      ", result.Output);
        Assert.Contains("Last frame:  ", result.Output);
        Assert.Contains("State:       ", result.Output);
    }

    /// <summary>
    ///     Test that status follows the silent and log options.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_SilentWithLog_WritesNothingToConsoleAndLogsOutput()
    {
        // Arrange: a running daemon and a log file
        using var daemon = StartDaemon();
        var logFile = daemon.Folder.File("status.log");

        // Act: ask for the status, silently, with a log
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Status(context, daemon.Endpoint), "--silent", "--log", logFile, "status");

        // Assert: the console is empty and the log has the status
        Assert.Equal(string.Empty, result.Output);
        Assert.Contains("AgentVision daemon is running.", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that open opens the camera in the daemon and reports its format.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_Camera_OpensItInDaemonAndReportsFormat()
    {
        // Arrange: a running daemon
        using var daemon = StartDaemon();

        // Act: open camera 0
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint), "open", "--camera", "0", "--warmup", "0");

        // Assert: the camera was opened once, in its best format, and the report says so
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Opened camera 0: Desk Camera (64x48 JPEG 30 fps)", result.Output.TrimEnd());
        Assert.Equal(1, daemon.Source.OpenCount);
    }

    /// <summary>
    ///     Test that the format options reach the daemon when it opens the camera.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_WithFormatOptions_DaemonOpensThatFormat()
    {
        // Arrange: a running daemon
        using var daemon = StartDaemon();

        // Act: open camera 0 with the small format
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint),
            "open", "--camera", "Desk Camera", "--capture-width", "32", "--capture-height", "24", "--fps", "15", "--warmup", "0");

        // Assert: the small format was opened and reported
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 15), daemon.Source.LastFormat);
        Assert.Contains("(32x24 JPEG 15 fps)", result.Output);
    }

    /// <summary>
    ///     Test that opening a camera twice reports that it was open and does not open it again.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_TwiceWithOtherFormat_ReportsAlreadyOpenAndKeepsFormat()
    {
        // Arrange: a daemon with camera 0 open in its best format
        using var daemon = StartDaemon();
        CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint), "open", "--camera", "0", "--warmup", "0");

        // Act: open it again and ask for the small format
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint),
            "open", "--camera", "0", "--capture-width", "32", "--capture-height", "24");

        // Assert: no error, no second device, the old format, and a hint on how to change it
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Already open: camera 0: Desk Camera (64x48 JPEG 30 fps)", result.Output);
        Assert.Contains("--capture-width", result.Output);
        Assert.Contains("agentvision close --camera 0", result.Output);
        Assert.Equal(1, daemon.Source.OpenCount);
    }

    /// <summary>
    ///     Test that a camera that cannot be opened gets the hint about the capture format when no capture option was
    ///     given, and no hint when one was.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_OpenFailure_HintNamesCaptureOptionsOnlyWithoutThem()
    {
        // Arrange: a daemon whose cameras cannot be opened (the bandwidth of the USB hub is used up)
        using var daemon = TestDaemon.Start(
            new FakeCameraSource([DeskCamera, SideCamera]) { OpenFailure = new IOException("Not enough USB bandwidth.") });

        // Act: open without and with a capture option
        var plain = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint), "open", "--camera", "0");
        var chosen = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint),
            "open", "--camera", "0", "--capture-width", "32");

        // Assert: both fail; only the first names the remedy
        Assert.Equal(1, plain.ExitCode);
        Assert.Contains("--capture-width 1280 --capture-height 720", plain.Error);
        Assert.Contains("USB hub", plain.Error);
        Assert.Equal(1, chosen.ExitCode);
        Assert.DoesNotContain("USB hub", chosen.Error);
    }

    /// <summary>
    ///     Test that the requested warm-up is sent to the daemon with the open request, and that the default of the
    ///     library is sent when none is given.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_WarmupOption_IsForwardedInTheOpenRequest()
    {
        // Arrange: a scripted daemon that refuses every request and records what it received
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;
        var requests = new List<string>();
        using var scripted = new ScriptedDaemon(
            endpoint,
            WireJson.Failure(DaemonErrorKind.CameraNotFound, "no such camera"),
            line => { lock (requests) { requests.Add(line); } });

        // Act: open with a warm-up, and without one
        CommandCapture.Run(
            context => DaemonControlCommands.Open(context, endpoint), "open", "--camera", "0", "--warmup", "250");
        CommandCapture.Run(
            context => DaemonControlCommands.Open(context, endpoint), "open", "--camera", "0");

        // Assert: the first request carries the warm-up in milliseconds, the second the default of the library
        string[] sent;
        lock (requests)
        {
            sent = [.. requests];
        }

        Assert.Equal(2, sent.Length);
        Assert.Contains("\"warmupMs\":250", sent[0]);
        Assert.Contains($"\"warmupMs\":{(int)new CameraOpenOptions().WarmUp.TotalMilliseconds}", sent[1]);
    }

    /// <summary>
    ///     Test that the command that the already-open note suggests can be copied and run when the camera name has a
    ///     space.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_TwiceByNameWithSpace_SuggestsQuotedCloseCommand()
    {
        // Arrange: a daemon with the desk camera open, which is named "Desk Camera"
        using var daemon = StartDaemon();
        CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint),
            "open", "--camera", "Desk Camera", "--warmup", "0");

        // Act: open it again by its name and give a capture option, which the daemon ignores
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint),
            "open", "--camera", "Desk Camera", "--capture-width", "32");

        // Assert: the name is quoted, so the suggested command reads back as one argument
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("run 'agentvision close --camera \"Desk Camera\"' and open it again", result.Output);
    }

    /// <summary>
    ///     Test that open without a daemon fails with the way to start one.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_NoDaemon_ReportsErrorWithStartHintAndExitsOne()
    {
        // Arrange: an endpoint that nobody serves
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;

        // Act: open a camera
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, endpoint), "open", "--camera", "0");

        // Assert: the error tells to start the daemon, and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: The AgentVision daemon is not running. Start it with 'agentvision start'.", result.Error);
        Assert.Equal(string.Empty, result.Output);
    }

    /// <summary>
    ///     Test that a failed request is an error of the command and leaves the daemon running.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_UnknownCamera_ReportsErrorAndDaemonSurvives()
    {
        // Arrange: a running daemon
        using var daemon = StartDaemon();

        // Act: open a camera that does not exist, then ask for the status
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint), "open", "--camera", "99");
        var status = CommandCapture.Run(context => DaemonControlCommands.Status(context, daemon.Endpoint), "status");

        // Assert: the error names the camera, nothing was opened, and the daemon still answers
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: Camera '99' was not found", result.Error);
        Assert.Equal(0, daemon.Source.OpenCount);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("AgentVision daemon is running.", status.Output);
    }

    /// <summary>
    ///     Test that a context without the camera is rejected by open.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Open_ContextWithoutCamera_ThrowsInvalidOperationException()
    {
        // Arrange: a context that asked for help has no camera
        using var folder = new TempFolder();
        using var context = Context.Create(["open", "--help"]);

        // Act & Assert: the command refuses to run
        Assert.Throws<InvalidOperationException>(() => DaemonControlCommands.Open(context, folder.NewEndpoint()));
    }

    /// <summary>
    ///     Test that close of one camera closes only that camera.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_OneCamera_ClosesOnlyThatCamera()
    {
        // Arrange: a daemon with both cameras open
        using var daemon = StartDaemon();
        var noWarmUp = new CameraOpenOptions { WarmUp = TimeSpan.Zero };
        daemon.Client.Open("0", noWarmUp);
        daemon.Client.Open("1", noWarmUp);

        // Act: close camera 1 by its name
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, daemon.Endpoint), "close", "--camera", "Side Camera");

        // Assert: the report names the camera, one device was released, and the other camera stays open
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Closed camera 1: Side Camera", result.Output.TrimEnd());
        Assert.Equal(1, daemon.Source.DisposeCount);
        Assert.Single(daemon.Client.GetStatus().Cameras);
    }

    /// <summary>
    ///     Test that closing a camera that is not open is an error.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_CameraNotOpen_ReportsErrorAndExitsOne()
    {
        // Arrange: a daemon with no camera open
        using var daemon = StartDaemon();

        // Act: close camera 1
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, daemon.Endpoint), "close", "--camera", "1");

        // Assert: the error says that the camera is not open
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: Camera '1' is not open.", result.Error);
    }

    /// <summary>
    ///     Test that closing one camera without a daemon is an error.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_CameraNoDaemon_ReportsErrorAndExitsOne()
    {
        // Arrange: an endpoint that nobody serves
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;

        // Act: close camera 0
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, endpoint), "close", "--camera", "0");

        // Assert: the error says that the daemon is not running
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("not running", result.Error);
    }

    /// <summary>
    ///     Test that close all closes every camera and is safe to repeat.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_All_ClosesEveryCameraAndRepeatSucceeds()
    {
        // Arrange: a daemon with both cameras open
        using var daemon = StartDaemon();
        var noWarmUp = new CameraOpenOptions { WarmUp = TimeSpan.Zero };
        daemon.Client.Open("0", noWarmUp);
        daemon.Client.Open("1", noWarmUp);

        // Act: close all twice
        var first = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, daemon.Endpoint), "close", "--all");
        var second = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, daemon.Endpoint), "close", "--all");

        // Assert: the first closed both, the second found nothing open, and both succeeded
        Assert.Equal(0, first.ExitCode);
        Assert.Contains("Closed 2 cameras (0: Desk Camera, 1: Side Camera).", first.Output);
        Assert.Equal(2, daemon.Source.DisposeCount);
        Assert.Equal(0, second.ExitCode);
        Assert.Equal("No camera was open.", second.Output.TrimEnd());
    }

    /// <summary>
    ///     Test that close all without a daemon succeeds, because no camera is open.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_AllNoDaemon_SaysSoAndExitsZero()
    {
        // Arrange: an endpoint that nobody serves
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;

        // Act: close all
        var result = CommandCapture.Run(
            context => DaemonControlCommands.Close(context, endpoint), "close", "--all");

        // Assert: nothing is open, which is the wanted state
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("not running, so no camera is open", result.Output);
    }

    /// <summary>
    ///     Test that a context with neither the camera nor all is rejected by close.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Close_ContextWithoutCameraOrAll_ThrowsInvalidOperationException()
    {
        // Arrange: a context that asked for help has neither
        using var folder = new TempFolder();
        using var context = Context.Create(["close", "--help"]);

        // Act & Assert: the command refuses to run
        Assert.Throws<InvalidOperationException>(() => DaemonControlCommands.Close(context, folder.NewEndpoint()));
    }

    /// <summary>
    ///     Test that a daemon of another protocol version can still be stopped, and that other commands name the remedy.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Status_DaemonOfOtherVersion_ReportsErrorWithRemedy()
    {
        // Arrange: a daemon that answers every request as version 1, the protocol of the previous release
        var endpoint = IdleEndpoint(out var folder);
        using var _ = folder;
        var answer = WireJson.Failure(DaemonErrorKind.ProtocolVersion, "other version", version: 1);
        using var scripted = new ScriptedDaemon(endpoint, answer);

        // Act: ask for the status
        var result = CommandCapture.Run(context => DaemonControlCommands.Status(context, endpoint), "status");

        // Assert: the error names the commands that replace the daemon, the exit code is 1, and the daemon is untouched
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("agentvision stop", result.Error);
        Assert.True(endpoint.IsDaemonLockHeld(), "The command must leave the daemon running.");
    }

    /// <summary>
    ///     Test that missing arguments are rejected.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Commands_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a valid context and endpoint
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        using var context = Context.Create(["status"]);

        // Act & Assert: each command refuses a missing context or endpoint
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Stop(null!, endpoint));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Stop(context, null!));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Status(null!, endpoint));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Status(context, null!));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Open(null!, endpoint));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Open(context, null!));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Close(null!, endpoint));
        Assert.Throws<ArgumentNullException>(() => DaemonControlCommands.Close(context, null!));
    }
}
