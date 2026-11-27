using System.Diagnostics;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.DaemonCommands;

/// <summary>
///     Unit tests for the DaemonHostCommand class. The host runs in this process over a fake camera source on a unique
///     endpoint, so no process is started and no camera is needed.
/// </summary>
[Collection("Sequential")]
public class DaemonHostCommandTests
{
    /// <summary>
    ///     The longest a test waits for the host to start or stop.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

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
    ///     The outcome of a host that runs on its own thread.
    /// </summary>
    /// <param name="ExitCode">The exit code of the host.</param>
    /// <param name="Failure">The failure the host reported, or <see langword="null"/>.</param>
    private sealed record HostOutcome(int ExitCode, string? Failure);

    /// <summary>
    ///     Starts the host on its own thread.
    /// </summary>
    /// <param name="endpoint">The endpoint to serve.</param>
    /// <param name="stop">Stops the host.</param>
    /// <returns>A task that gives the outcome when the host ends.</returns>
    private static Task<HostOutcome> StartHost(DaemonEndpoint endpoint, CancellationToken stop) =>
        Task.Run(
            () =>
            {
                var exitCode = DaemonHostCommand.Run(endpoint, new FakeCameraSource([DeskCamera]), stop, out var failure);
                return new HostOutcome(exitCode, failure);
            },
            CancellationToken.None);

    /// <summary>
    ///     Waits until a daemon holds the lock of the endpoint and answers.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    private static void WaitUntilAnswering(DaemonEndpoint endpoint)
    {
        var client = new DaemonClient(endpoint, DaemonClientOptions.Probe);
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                client.Ping();
                return;
            }
            catch (DaemonException) when (Stopwatch.GetElapsedTime(started) < Patience)
            {
                Thread.Sleep(20);
            }
        }
    }

    /// <summary>
    ///     Test that the host serves clients until it is canceled, and then ends with exit code 0.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_FakeCameras_ServesUntilCanceled()
    {
        // Arrange: a unique endpoint, and a host that runs on its own thread
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        using var stop = new CancellationTokenSource();
        var host = StartHost(endpoint, stop.Token);

        try
        {
            // Act: wait until the host answers, ask for its status, and cancel it
            WaitUntilAnswering(endpoint);
            var status = new DaemonClient(endpoint).GetStatus();
            await stop.CancelAsync();
            var outcome = await host.WaitAsync(Patience, TestContext.Current.CancellationToken);

            // Assert: it answered as a daemon without cameras, ended cleanly, and released the lock
            Assert.Equal(Environment.ProcessId, status.ProcessId);
            Assert.Empty(status.Cameras);
            Assert.Equal(0, outcome.ExitCode);
            Assert.Null(outcome.Failure);
            Assert.False(endpoint.IsDaemonLockHeld());
        }
        finally
        {
            await stop.CancelAsync();
            await host.WaitAsync(Patience, CancellationToken.None);
        }
    }

    /// <summary>
    ///     Test that a shutdown request ends the host cleanly and that the host writes its life to the log file.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_ShutdownRequest_EndsWithExitCodeZeroAndLogs()
    {
        // Arrange: a running host
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        using var stop = new CancellationTokenSource();
        var host = StartHost(endpoint, stop.Token);

        try
        {
            // Act: shut it down through the client
            WaitUntilAnswering(endpoint);
            new DaemonClient(endpoint).Shutdown();
            var outcome = await host.WaitAsync(Patience, TestContext.Current.CancellationToken);

            // Assert: exit code 0, and the log tells that the daemon started and stopped
            Assert.Equal(0, outcome.ExitCode);
            var log = await File.ReadAllTextAsync(endpoint.LogFilePath, TestContext.Current.CancellationToken);
            Assert.Contains("The daemon is starting.", log);
            Assert.Contains("stopped", log);
        }
        finally
        {
            await stop.CancelAsync();
            await host.WaitAsync(Patience, CancellationToken.None);
        }
    }

    /// <summary>
    ///     Test that a second host of a running endpoint ends quietly with exit code 0 and leaves the first one alone.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_DaemonAlreadyRunning_EndsWithExitCodeZeroAndFirstStillAnswers()
    {
        // Arrange: a running daemon
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]));

        // Act: run a second host on the same endpoint, in this thread
        var exitCode = DaemonHostCommand.Run(
            daemon.Endpoint,
            new FakeCameraSource([DeskCamera]),
            TestContext.Current.CancellationToken,
            out var failure);

        // Assert: it ended without failure, the first daemon still answers, and the log says why the second ended
        Assert.Equal(0, exitCode);
        Assert.Null(failure);
        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
        var log = await File.ReadAllTextAsync(daemon.Endpoint.LogFilePath, TestContext.Current.CancellationToken);
        Assert.Contains("Another daemon already runs", log);
    }

    /// <summary>
    ///     Test that a failure to start is returned with exit code 1 and written to the log file.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_LockFileCannotBeOpened_ReturnsOneAndLogsFailure()
    {
        // Arrange: a folder in which the lock file name is taken by a directory, so the lock cannot be opened
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        Directory.CreateDirectory(endpoint.LockFilePath);

        // Act: run the host
        var exitCode = DaemonHostCommand.Run(endpoint, new FakeCameraSource([DeskCamera]), TestContext.Current.CancellationToken, out var failure);

        // Assert: the failure is returned and also written to the log, where a person looks for it
        Assert.Equal(1, exitCode);
        Assert.NotNull(failure);
        Assert.Contains("failed", failure);
        var log = await File.ReadAllTextAsync(endpoint.LogFilePath, TestContext.Current.CancellationToken);
        Assert.Contains("The daemon failed:", log);
    }

    /// <summary>
    ///     Test that a log file that has grown large is started afresh when the host starts.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_LargeLog_IsStartedAfresh()
    {
        // Arrange: a log file of more than a megabyte, and a unique endpoint
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        await File.WriteAllTextAsync(endpoint.LogFilePath, new string('x', (1024 * 1024) + 10), TestContext.Current.CancellationToken);
        using var stop = new CancellationTokenSource();
        var host = StartHost(endpoint, stop.Token);

        try
        {
            // Act: let the host start and then stop it
            WaitUntilAnswering(endpoint);
            await stop.CancelAsync();
            await host.WaitAsync(Patience, TestContext.Current.CancellationToken);

            // Assert: the old text is gone and the new run is logged
            var log = await File.ReadAllTextAsync(endpoint.LogFilePath, TestContext.Current.CancellationToken);
            Assert.DoesNotContain("xxxxxxxxxx", log);
            Assert.Contains("The daemon is starting.", log);
        }
        finally
        {
            await stop.CancelAsync();
            await host.WaitAsync(Patience, CancellationToken.None);
        }
    }

    /// <summary>
    ///     Test that a second host that steps aside leaves the large log of the live daemon alone.
    /// </summary>
    [Fact]
    public async Task DaemonHostCommand_Run_LargeLogAndDaemonAlreadyRunning_LeavesLogAlone()
    {
        // Arrange: a running daemon, whose log file has grown beyond a megabyte
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]));
        await File.WriteAllTextAsync(
            daemon.Endpoint.LogFilePath,
            new string('x', (1024 * 1024) + 10),
            TestContext.Current.CancellationToken);

        // Act: run a second host on the same endpoint, which ends because the first one holds the lock
        var exitCode = DaemonHostCommand.Run(
            daemon.Endpoint,
            new FakeCameraSource([DeskCamera]),
            TestContext.Current.CancellationToken,
            out var failure);

        // Assert: the second host ended quietly and did not delete the log that the live daemon writes to
        Assert.Equal(0, exitCode);
        Assert.Null(failure);
        var log = await File.ReadAllTextAsync(daemon.Endpoint.LogFilePath, TestContext.Current.CancellationToken);
        Assert.Contains("xxxxxxxxxx", log);
        Assert.Contains("Another daemon already runs", log);
    }

    /// <summary>
    ///     Test that a missing endpoint is rejected.
    /// </summary>
    [Fact]
    public void DaemonHostCommand_Run_NullEndpoint_ThrowsArgumentNullException()
    {
        // Act & Assert: the host needs an endpoint
        Assert.Throws<ArgumentNullException>(() => DaemonHostCommand.Run(null!, null, CancellationToken.None, out _));
    }
}
