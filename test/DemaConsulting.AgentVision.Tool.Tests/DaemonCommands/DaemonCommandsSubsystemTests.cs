using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.DaemonCommands;

/// <summary>
///     Subsystem tests for the DaemonCommands subsystem: the start, host, and control commands working together
///     against a daemon of the library that runs in this process over fake cameras, so no camera hardware and no child
///     process is needed. The start command's real process is replaced by a spawner that starts the daemon in-process.
/// </summary>
[Collection("Sequential")]
public class DaemonCommandsSubsystemTests
{
    /// <summary>
    ///     The camera that the fake source reports.
    /// </summary>
    private static readonly CameraInfo DeskCamera = new(
        "Fake:0",
        "Desk Camera",
        "Desk Camera (Fake)",
        "Fake",
        [new CameraFormat(64, 48, "JPEG", 30)]);

    /// <summary>
    ///     The limits of the readiness wait: short, because the in-process daemon starts at once.
    /// </summary>
    private static readonly StartCommandOptions QuickOptions = new()
    {
        ReadyTimeout = TimeSpan.FromSeconds(5),
        PollInterval = TimeSpan.FromMilliseconds(20)
    };

    /// <summary>
    ///     Test that a daemon can be started, asked about, given a camera, and stopped again with the commands, and that
    ///     starting and stopping are safe to repeat.
    /// </summary>
    [Fact]
    public void DaemonCommands_Lifecycle_StartOpenStatusCloseStop_WorkTogether()
    {
        // Arrange: an endpoint and a spawner that starts the daemon in this process
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var source = new FakeCameraSource([DeskCamera]);
        TestDaemon? daemon = null;
        try
        {
            SpawnedDaemon Spawn(DaemonEndpoint _)
            {
                daemon = TestDaemon.Start(source, folder, endpoint);
                return new SpawnedDaemon(1, () => null);
            }

            // Act: start twice, show the status, open the camera, show the status, close all, stop twice
            var started = CommandCapture.Run(c => StartCommand.Run(c, endpoint, Spawn, QuickOptions), "start");
            var startedAgain = CommandCapture.Run(c => StartCommand.Run(c, endpoint, Spawn, QuickOptions), "start");
            var emptyStatus = CommandCapture.Run(c => DaemonControlCommands.Status(c, endpoint), "status");
            var opened = CommandCapture.Run(
                c => DaemonControlCommands.Open(c, endpoint), "open", "--camera", "0", "--warmup", "0");
            var fullStatus = CommandCapture.Run(c => DaemonControlCommands.Status(c, endpoint), "status");
            var closed = CommandCapture.Run(c => DaemonControlCommands.Close(c, endpoint), "close", "--all");
            var stopped = CommandCapture.Run(c => DaemonControlCommands.Stop(c, endpoint), "stop");
            var stoppedAgain = CommandCapture.Run(c => DaemonControlCommands.Stop(c, endpoint), "stop");

            // Assert: every command succeeded and said what happened, and the camera was opened once and released
            Assert.All(
                new[] { started, startedAgain, emptyStatus, opened, fullStatus, closed, stopped, stoppedAgain },
                result => Assert.Equal(0, result.ExitCode));
            Assert.Contains("started", started.Output);
            Assert.Contains("already running", startedAgain.Output);
            Assert.Contains("Open cameras: none", emptyStatus.Output);
            Assert.Contains("Opened camera 0: Desk Camera", opened.Output);
            Assert.Contains("Open cameras: 1", fullStatus.Output);
            Assert.Contains("Closed 1 camera", closed.Output);
            Assert.Contains("AgentVision daemon stopped.", stopped.Output);
            Assert.Contains("not running", stoppedAgain.Output);
            Assert.Equal(1, source.OpenCount);
            Assert.Equal(1, source.DisposeCount);
            Assert.False(endpoint.IsDaemonLockHeld());
        }
        finally
        {
            daemon?.Dispose();
        }
    }

    /// <summary>
    ///     Test that requests that fail are reported as errors and do not stop the daemon.
    /// </summary>
    [Fact]
    public void DaemonCommands_Errors_FailedRequests_ReportErrorsAndKeepDaemonRunning()
    {
        // Arrange: a running daemon
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]));
        var endpoint = daemon.Endpoint;

        // Act: ask for a camera that does not exist, close one that is not open, then ask for the status
        var open = CommandCapture.Run(c => DaemonControlCommands.Open(c, endpoint), "open", "--camera", "99");
        var close = CommandCapture.Run(c => DaemonControlCommands.Close(c, endpoint), "close", "--camera", "0");
        var status = CommandCapture.Run(c => DaemonControlCommands.Status(c, endpoint), "status");

        // Assert: both failures are errors with exit code 1, and the daemon still answers
        Assert.Equal(1, open.ExitCode);
        Assert.StartsWith("Error: ", open.Error);
        Assert.Equal(1, close.ExitCode);
        Assert.StartsWith("Error: ", close.Error);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("AgentVision daemon is running.", status.Output);
    }

    /// <summary>
    ///     Test that a daemon that cannot be started is reported with an error and exit code 1 through the start command,
    ///     and that no daemon is left behind.
    /// </summary>
    [Fact]
    public void DaemonCommands_Start_NeverReady_ReportsErrorAndExitsOne()
    {
        // Arrange: an endpoint that nobody serves, and a spawner that starts a process that never serves it
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var options = new StartCommandOptions
        {
            ReadyTimeout = TimeSpan.FromMilliseconds(500),
            PollInterval = TimeSpan.FromMilliseconds(20)
        };

        // Act: start, then ask for the status
        var start = CommandCapture.Run(
            c => StartCommand.Run(c, endpoint, _ => new SpawnedDaemon(7, () => null), options), "start");
        var status = CommandCapture.Run(c => DaemonControlCommands.Status(c, endpoint), "status");

        // Assert: the start failed as an error on stderr, and there is still no daemon
        Assert.Equal(1, start.ExitCode);
        Assert.StartsWith("Error: ", start.Error);
        Assert.Contains("did not answer within 0.5 seconds", start.Error);
        Assert.Equal(string.Empty, start.Output);
        Assert.Contains("not running", status.Output);
    }

    /// <summary>
    ///     Test that errors follow the silent and log options: the console stays empty, the log holds the error, and the
    ///     exit code still reports the failure.
    /// </summary>
    [Fact]
    public void DaemonCommands_Errors_SilentWithLog_KeepsConsoleEmptyAndLogsErrorWithExitCodeOne()
    {
        // Arrange: a running daemon and a log file
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]));
        var logFile = daemon.Folder.File("errors.log");

        // Act: ask for a camera that does not exist, silently, with a log
        var open = CommandCapture.Run(
            c => DaemonControlCommands.Open(c, daemon.Endpoint), "--silent", "--log", logFile, "open", "--camera", "99");

        // Assert: nothing on the console, the error in the log, and the exit code 1
        Assert.Equal(1, open.ExitCode);
        Assert.Equal(string.Empty, open.Output);
        Assert.Equal(string.Empty, open.Error);
        Assert.Contains("Error: Camera '99' was not found", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that the commands that need a daemon say so when none runs, and the idempotent ones succeed.
    /// </summary>
    [Fact]
    public void DaemonCommands_NoDaemon_Commands_ReportNotRunningConsistently()
    {
        // Arrange: an endpoint that nobody serves
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();

        // Act: run every control command
        var status = CommandCapture.Run(c => DaemonControlCommands.Status(c, endpoint), "status");
        var stop = CommandCapture.Run(c => DaemonControlCommands.Stop(c, endpoint), "stop");
        var closeAll = CommandCapture.Run(c => DaemonControlCommands.Close(c, endpoint), "close", "--all");
        var open = CommandCapture.Run(c => DaemonControlCommands.Open(c, endpoint), "open", "--camera", "0");
        var closeOne = CommandCapture.Run(c => DaemonControlCommands.Close(c, endpoint), "close", "--camera", "0");

        // Assert: status, stop, and close --all succeed; open and close --camera fail, with the start hint for open
        Assert.Equal(0, status.ExitCode);
        Assert.Equal(0, stop.ExitCode);
        Assert.Equal(0, closeAll.ExitCode);
        Assert.Equal(1, open.ExitCode);
        Assert.Contains("agentvision start", open.Error);
        Assert.Equal(1, closeOne.ExitCode);
    }
}
