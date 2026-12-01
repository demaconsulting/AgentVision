using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.DaemonCommands;

/// <summary>
///     Unit tests for the StartCommand class. The process that the command starts is replaced by a spawner that runs
///     an in-process daemon, so the tests need neither a camera nor a child process; the real detached start is
///     covered by the integration tests.
/// </summary>
[Collection("Sequential")]
public class StartCommandTests
{
    /// <summary>
    ///     Limits that make the readiness wait short, so the failure tests finish quickly.
    /// </summary>
    private static readonly StartCommandOptions QuickOptions = new()
    {
        ReadyTimeout = TimeSpan.FromSeconds(1),
        PollInterval = TimeSpan.FromMilliseconds(20),
        ExitGrace = TimeSpan.FromMilliseconds(150)
    };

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
    ///     Runs the start command and captures what it writes.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    /// <param name="spawner">The spawner.</param>
    /// <param name="options">The limits.</param>
    /// <returns>The captured result.</returns>
    private static CommandResult RunStart(DaemonEndpoint endpoint, DaemonSpawner spawner, StartCommandOptions? options = null) =>
        CommandCapture.Run(context => StartCommand.Run(context, endpoint, spawner, options ?? QuickOptions), "start");

    /// <summary>
    ///     Test that <c>start --json</c> reports a daemon that already runs as one JSON object, without starting another.
    /// </summary>
    [Fact]
    public void StartCommand_Run_Json_ReportsTheRunningDaemonAsOneObject()
    {
        // Arrange: a daemon that answers ping with the protocol version of this tool
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var answer = WireJson.Success("ping", new DaemonPingResult(DaemonClient.ProtocolVersion, 77, DateTimeOffset.UtcNow));
        using var scripted = new ScriptedDaemon(endpoint, answer);

        // Act: start with --json and a spawner that must not be called
        var result = CommandCapture.Run(
            context => StartCommand.Run(context, endpoint, _ => throw new InvalidOperationException("The spawner must not be called."), QuickOptions),
            "start",
            "--json");

        // Assert: one object that says the daemon was already running
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        using var document = System.Text.Json.JsonDocument.Parse(result.Output.Trim());
        Assert.False(document.RootElement.GetProperty("started").GetBoolean());
        Assert.Equal(77, document.RootElement.GetProperty("processId").GetInt32());
        Assert.Equal(DaemonClient.ProtocolVersion, document.RootElement.GetProperty("protocol").GetInt32());
    }

    /// <summary>
    ///     Test that the launch of an installed tool is the tool itself with the daemon argument.
    /// </summary>
    [Fact]
    public void StartCommand_ResolveLaunch_InstalledTool_RunsItselfWithDaemonArgument()
    {
        // Arrange: the running program is the apphost of an installed tool
        const string processPath = "/home/user/.dotnet/tools/agentvision";

        // Act: resolve the launch, with an assembly that must not be needed
        var launch = StartCommand.ResolveLaunch(processPath, "/home/user/.dotnet/tools/.store/agentvision.dll");

        // Assert: the copy is the same program, with only the daemon argument
        Assert.Equal(processPath, launch.FileName);
        Assert.Equal(["--daemon"], launch.Arguments);
    }

    /// <summary>
    ///     Test that the launch under the dotnet host names the tool assembly.
    /// </summary>
    /// <param name="fileName">The file name of the dotnet host.</param>
    [Theory]
    [InlineData("dotnet.exe")]
    [InlineData("dotnet")]
    [InlineData("DOTNET.EXE")]
    public void StartCommand_ResolveLaunch_DotnetHost_PassesAssemblyAndDaemonArgument(string fileName)
    {
        // Arrange: the tool runs as a library of the dotnet host, both in folders with a space
        var processPath = Path.Combine(Path.GetTempPath(), "Program Files", "dotnet", fileName);
        var assembly = Path.Combine(Path.GetTempPath(), "tool folder", "DemaConsulting.AgentVision.Tool.dll");
        // Act: resolve the launch
        var launch = StartCommand.ResolveLaunch(processPath, assembly);

        // Assert: the copy runs the same host with the assembly first
        Assert.Equal(processPath, launch.FileName);
        Assert.Equal([assembly, "--daemon"], launch.Arguments);
    }

    /// <summary>
    ///     Test that a launch that cannot be worked out is reported.
    /// </summary>
    /// <param name="processPath">The path of the running program.</param>
    /// <param name="assembly">The path of the tool assembly.</param>
    [Theory]
    [InlineData(null, "tool.dll")]
    [InlineData("", "tool.dll")]
    [InlineData("/usr/bin/dotnet", null)]
    [InlineData("/usr/bin/dotnet", " ")]
    public void StartCommand_ResolveLaunch_UnknownProgramOrAssembly_ThrowsInvalidOperationException(
        string? processPath,
        string? assembly)
    {
        // Act & Assert: a copy cannot be started without knowing what to run
        Assert.Throws<InvalidOperationException>(() => StartCommand.ResolveLaunch(processPath, assembly));
    }

    /// <summary>
    ///     Test that arguments are quoted so that the Windows runtime reads them back unchanged.
    /// </summary>
    /// <param name="first">The first argument.</param>
    /// <param name="second">The second argument.</param>
    /// <param name="expected">The expected command line.</param>
    [Theory]
    [InlineData("plain", "--daemon", "plain --daemon")]
    [InlineData("C:\\a b\\Tool.dll", "--daemon", "\"C:\\a b\\Tool.dll\" --daemon")]
    [InlineData("C:\\a b\\", "--daemon", "\"C:\\a b\\\\\" --daemon")]
    [InlineData("say \"hi\"", "x", "\"say \\\"hi\\\"\" x")]
    [InlineData("", "x", "\"\" x")]
    public void StartCommand_JoinArguments_SpecialCharacters_QuotesAsTheRuntimeParses(
        string first,
        string second,
        string expected)
    {
        // Act: join the arguments
        var line = StartCommand.JoinArguments([first, second]);

        // Assert: spaces, quotes, empty values, and trailing backslashes are quoted
        Assert.Equal(expected, line);
    }

    /// <summary>
    ///     Test that a missing daemon is started and reported with its process id.
    /// </summary>
    [Fact]
    public void StartCommand_Run_NoDaemon_SpawnsAndReportsStarted()
    {
        // Arrange: a spawner that runs the daemon in this process, and a unique endpoint
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        TestDaemon? daemon = null;
        try
        {
            var spawned = 0;

            // Act: run the command
            var result = RunStart(endpoint, _ =>
            {
                spawned++;
                daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]), folder, endpoint);
                return new SpawnedDaemon(4242, () => null);
            });

            // Assert: one process was started, and the report names the process that answers
            Assert.Equal(1, spawned);
            Assert.Equal(0, result.ExitCode);
            Assert.Equal($"AgentVision daemon started (process {Environment.ProcessId}).", result.Output.TrimEnd());
            Assert.Equal(string.Empty, result.Error);
        }
        finally
        {
            daemon?.Dispose();
        }
    }

    /// <summary>
    ///     Test that a daemon that runs already is reported without starting another process.
    /// </summary>
    [Fact]
    public void StartCommand_Run_DaemonRunning_DoesNotSpawnAndReportsAlreadyRunning()
    {
        // Arrange: a running daemon and a spawner that must not be called
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]));

        // Act: run the command
        var result = RunStart(daemon.Endpoint, _ => throw new InvalidOperationException("The spawner must not be called."));

        // Assert: the daemon is reported as running, with exit code 0
        Assert.Equal(0, result.ExitCode);
        Assert.Equal($"AgentVision daemon is already running (process {Environment.ProcessId}).", result.Output.TrimEnd());
    }

    /// <summary>
    ///     Test that a lock file that nobody holds, which a crashed daemon leaves, does not stop a new daemon.
    /// </summary>
    [Fact]
    public void StartCommand_Run_StaleLockFile_StartsDaemon()
    {
        // Arrange: a lock file that no process holds
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        File.WriteAllText(endpoint.LockFilePath, string.Empty);
        TestDaemon? daemon = null;
        try
        {
            // Act: run the command with a spawner that starts the daemon
            var result = RunStart(endpoint, _ =>
            {
                daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]), folder, endpoint);
                return new SpawnedDaemon(1, () => null);
            });

            // Assert: the stale file did not count as a daemon
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("started", result.Output);
        }
        finally
        {
            daemon?.Dispose();
        }
    }

    /// <summary>
    ///     Test that a lock that only a passing liveness probe held, and not a daemon, does not make the command wait
    ///     for a daemon that never comes.
    /// </summary>
    [Fact]
    public async Task StartCommand_Run_LockHeldOnlyByPassingProbe_StartsDaemonWhenLockIsFree()
    {
        // Arrange: a lock that something other than a daemon holds for a moment, as a probe of another client does
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var probe = new FileStream(endpoint.LockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var release = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250));
            await probe.DisposeAsync();
        }, TestContext.Current.CancellationToken);
        TestDaemon? daemon = null;
        try
        {
            var spawned = 0;

            // Act: run the command; its first probe sees the lock held, and the holder lets go while it waits. A
            // failed attempt to reach a pipe that does not exist takes up to a second, so the limit is generous
            var result = RunStart(
                endpoint,
                _ =>
                {
                    spawned++;
                    daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]), folder, endpoint);
                    return new SpawnedDaemon(1, () => null);
                },
                QuickOptions with { ReadyTimeout = TimeSpan.FromSeconds(20) });

            // Assert: the process was started once the lock was free, and the daemon is reported as started
            Assert.Equal(1, spawned);
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("started", result.Output);
        }
        finally
        {
            await release;
            daemon?.Dispose();
        }
    }

    /// <summary>
    ///     Test that a process that ends before the daemon answers is reported with the end of the log.
    /// </summary>
    [Fact]
    public void StartCommand_Run_ProcessEndsEarly_ReportsExitCodeAndLog()
    {
        // Arrange: a log that explains the failure, and a process that ends with exit code 3
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        File.WriteAllText(endpoint.LogFilePath, "first line\nThe daemon failed: no pipe today\n");

        // Act: run the command
        var result = RunStart(endpoint, _ => new SpawnedDaemon(7, () => 3));

        // Assert: the error names the exit code and shows the log, and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error:", result.Error);
        Assert.Contains("exit code 3", result.Error);
        Assert.Contains("no pipe today", result.Error);
        Assert.Contains(endpoint.LogFilePath, result.Error);
    }

    /// <summary>
    ///     Test that a daemon that never answers is reported after the time limit.
    /// </summary>
    [Fact]
    public void StartCommand_Run_NeverReady_ReportsTimeout()
    {
        // Arrange: a process that runs but never serves the endpoint
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();

        // Act: run the command with a one second limit
        var result = RunStart(endpoint, _ => new SpawnedDaemon(7, () => null));

        // Assert: the error says that no answer came, and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("did not answer within 1 seconds", result.Error);
        Assert.Equal(string.Empty, result.Output);
    }

    /// <summary>
    ///     Test that only the last five lines of the daemon log that are not blank are shown when no daemon answers.
    /// </summary>
    [Fact]
    public void StartCommand_Run_NeverReady_ShowsOnlyLastFiveNonBlankLogLines()
    {
        // Arrange: a log of eight lines with blank lines between them, and a process that never serves the endpoint
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        File.WriteAllText(
            endpoint.LogFilePath,
            "log-1\nlog-2\n\nlog-3\nlog-4\n  \nlog-5\nlog-6\nlog-7\nlog-8\n");

        // Act: run the command
        var result = RunStart(endpoint, _ => new SpawnedDaemon(7, () => null));

        // Assert: the five last lines that are not blank are shown, in order, and no earlier one
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("log-4 | log-5 | log-6 | log-7 | log-8", result.Error);
        Assert.DoesNotContain("log-3", result.Error);
        Assert.Contains(endpoint.LogFilePath, result.Error);
    }

    /// <summary>
    ///     Test that a process that cannot be created is reported as an error of the command.
    /// </summary>
    [Fact]
    public void StartCommand_Run_SpawnerFails_ReportsErrorAndExitCodeOne()
    {
        // Arrange: a spawner that fails as the operating system would
        using var folder = new TempFolder();

        // Act: run the command
        var result = RunStart(
            folder.NewEndpoint(),
            _ => throw new InvalidOperationException("no process today"));

        // Assert: the message is shown and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("could not be started: no process today", result.Error);
    }

    /// <summary>
    ///     Test that a daemon of another protocol version is reported with the way to replace it.
    /// </summary>
    [Fact]
    public void StartCommand_Run_DaemonOfOtherVersion_ReportsErrorWithRemedy()
    {
        // Arrange: a daemon that answers every request as version 1, the protocol of the previous release
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var answer = WireJson.Success("ping", new DaemonPingResult(1, 77, DateTimeOffset.UtcNow), version: 1);
        using var scripted = new ScriptedDaemon(endpoint, answer);

        // Act: run the command with a spawner that must not be called
        var result = RunStart(endpoint, _ => throw new InvalidOperationException("The spawner must not be called."));

        // Assert: the error names both versions and the commands that replace the daemon
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("protocol version 1", result.Error);
        Assert.Contains("version 3", result.Error);
        Assert.Contains("agentvision stop", result.Error);
        Assert.Contains("agentvision start", result.Error);
    }

    /// <summary>
    ///     Test that missing arguments are rejected.
    /// </summary>
    [Fact]
    public void StartCommand_Run_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: valid collaborators
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        using var context = Context.Create(["start"]);
        static SpawnedDaemon Spawner(DaemonEndpoint _) => new(1, () => null);

        // Act & Assert: each missing argument is refused
        Assert.Throws<ArgumentNullException>(() => StartCommand.Run(null!, endpoint, Spawner, QuickOptions));
        Assert.Throws<ArgumentNullException>(() => StartCommand.Run(context, null!, Spawner, QuickOptions));
        Assert.Throws<ArgumentNullException>(() => StartCommand.Run(context, endpoint, null!, QuickOptions));
        Assert.Throws<ArgumentNullException>(() => StartCommand.Run(context, endpoint, Spawner, null!));
    }
}
