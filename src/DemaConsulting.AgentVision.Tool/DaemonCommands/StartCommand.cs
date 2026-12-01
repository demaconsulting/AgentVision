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

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.DaemonCommands;

/// <summary>
///     How a new copy of the tool is started so that it becomes the daemon: the program to run and its arguments.
/// </summary>
/// <param name="FileName">The program to run: the tool itself, or <c>dotnet</c> when the tool is a library run by it.</param>
/// <param name="Arguments">The arguments, ending with the hidden <c>--daemon</c> argument.</param>
internal sealed record DaemonLaunch(string FileName, IReadOnlyList<string> Arguments);

/// <summary>
///     A daemon process that was just started, as far as the <c>start</c> command needs to see it.
/// </summary>
/// <remarks>
///     The command only needs to know whether the new process has already ended, so that it stops waiting for a
///     daemon that is not coming. Disposing releases the handle to the process; the process itself keeps running.
/// </remarks>
/// <param name="processId">The id of the new process.</param>
/// <param name="tryGetExitCode">Gives the exit code of the process once it has ended, and <see langword="null"/> while it runs.</param>
/// <param name="release">Releases the handle to the process, or <see langword="null"/> when there is none.</param>
internal sealed class SpawnedDaemon(int processId, Func<int?> tryGetExitCode, IDisposable? release = null) : IDisposable
{
    /// <summary>
    ///     Gets the id of the new process.
    /// </summary>
    public int ProcessId { get; } = processId;

    /// <summary>
    ///     Gets the exit code of the process when it has ended.
    /// </summary>
    /// <returns>The exit code, or <see langword="null"/> while the process runs.</returns>
    public int? TryGetExitCode() => tryGetExitCode();

    /// <summary>
    ///     Releases the handle to the process without stopping it.
    /// </summary>
    public void Dispose() => release?.Dispose();
}

/// <summary>
///     Starts a new daemon process for an endpoint.
/// </summary>
/// <param name="endpoint">The endpoint that the daemon will serve.</param>
/// <returns>The process that was started.</returns>
internal delegate SpawnedDaemon DaemonSpawner(DaemonEndpoint endpoint);

/// <summary>
///     The time limits of the readiness wait of the <c>start</c> command.
/// </summary>
/// <remarks>
///     A record so that tests can use short limits; the defaults suit a real start, where the new process loads the
///     runtime and the camera library before it answers.
/// </remarks>
internal sealed record StartCommandOptions
{
    /// <summary>
    ///     Gets how long to wait for the daemon to answer. The default is 30 seconds.
    /// </summary>
    public TimeSpan ReadyTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Gets the pause between two attempts to reach the daemon. The default is 100 milliseconds.
    /// </summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(100);

    /// <summary>
    ///     Gets how long to keep waiting after the new process has ended, because a second daemon that loses the
    ///     lock to a first one ends normally while the first one answers. The default is 3 seconds.
    /// </summary>
    public TimeSpan ExitGrace { get; init; } = TimeSpan.FromSeconds(3);
}

/// <summary>
///     Implements the <c>start</c> command: starts the background daemon as a detached process and waits until it
///     answers.
/// </summary>
/// <remarks>
///     <para>
///         The command is the process-level glue of the tool and contains no camera logic: it starts a copy of
///         the tool itself with the hidden <c>--daemon</c> argument (see <see cref="DaemonHostCommand"/>), and uses
///         the library's <see cref="DaemonClient"/> to see when the daemon answers. Starting is idempotent: when a
///         daemon already holds the lock of the endpoint the command only waits for it to answer and reports it, so
///         scripts can call <c>start</c> before every use.
///     </para>
///     <para>
///         The new process must not inherit anything of the caller. A caller that reads the output of a command to
///         its end, as an agent harness does, would otherwise wait until the daemon ends. On Windows the process is
///         started through the shell with a hidden window, which hands it no handles of the caller; on Unix its three
///         standard streams are replaced by pipes of its own, and it gets its own session so that closing the
///         terminal of the caller does not end it.
///     </para>
/// </remarks>
internal static class StartCommand
{
    /// <summary>
    ///     The name of the hidden argument that makes the tool run as the daemon.
    /// </summary>
    internal const string DaemonArgument = "--daemon";

    /// <summary>
    ///     The place of the <c>setsid</c> program of util-linux, which starts a program in a session of its own, on Linux.
    /// </summary>
    private const string SessionLeaderPath = "/usr/bin/setsid";

    /// <summary>
    ///     The number of lines of the daemon log that a failure report shows.
    /// </summary>
    private const int LogTailLines = 5;

    /// <summary>
    ///     Starts the daemon of the current user, or confirms that it runs.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    public static void Run(Context context) =>
        Run(context, DaemonEndpoint.Default, SpawnDetached, new StartCommandOptions());

    /// <summary>
    ///     Starts the daemon of an endpoint with the given spawner and limits, or confirms that it runs.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <param name="endpoint">The endpoint of the daemon. Must not be null.</param>
    /// <param name="spawner">Starts the daemon process. Must not be null.</param>
    /// <param name="options">The time limits of the readiness wait. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <remarks>
    ///     <para>
    ///         The overload exists so that tests can start an in-process daemon instead of a process and use short
    ///         limits. A daemon that cannot be started, does not answer in time, ends early, or speaks another
    ///         protocol version is reported as <c>Error: ...</c> with exit code 1.
    ///     </para>
    ///     <para>
    ///         Two <c>start</c> commands that run at the same time are safe: both may start a process, the second
    ///         daemon loses the lock and ends, and both commands report the daemon that answers.
    ///     </para>
    /// </remarks>
    internal static void Run(Context context, DaemonEndpoint endpoint, DaemonSpawner spawner, StartCommandOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(spawner);
        ArgumentNullException.ThrowIfNull(options);

        SpawnedDaemon? child = null;
        try
        {
            // Step 1: only start a process when no daemon holds the lock; a stale pipe or socket does not count
            if (!endpoint.IsDaemonLockHeld())
            {
                child = spawner(endpoint);
            }

            // Step 2: wait until a daemon answers, whether it is the new one or one that was starting already; the
            // wait starts a process itself when the lock proves to have been held only by a passing probe
            var wait = WaitUntilReady(endpoint, ref child, spawner, options);
            if (wait.Ping == null)
            {
                context.ReportError("daemon", wait.Failure ?? "The AgentVision daemon did not answer.");
                return;
            }

            // Step 3: a daemon of another version cannot serve this tool; saying so beats failing later
            var ping = wait.Ping;
            if (ping.ProtocolVersion != DaemonClient.ProtocolVersion)
            {
                context.ReportError(
                    "protocolVersion",
                    $"The running AgentVision daemon (process {ping.ProcessId}) speaks protocol version " +
                    $"{ping.ProtocolVersion}, but this tool speaks version {DaemonClient.ProtocolVersion}. " +
                    $"Run '{HelpCommand.ToolName} stop' and then '{HelpCommand.ToolName} start'.");
                return;
            }

            if (context.Json)
            {
                context.WriteJsonResult(new System.Text.Json.Nodes.JsonObject
                {
                    ["started"] = child != null,
                    ["instance"] = endpoint.Instance ?? "default",
                    ["processId"] = ping.ProcessId,
                    ["protocol"] = ping.ProtocolVersion,
                    ["startedAt"] = ping.StartedAt.ToString("o", System.Globalization.CultureInfo.InvariantCulture)
                });
                return;
            }

            context.WriteLine(
                child != null
                    ? $"AgentVision daemon started (process {ping.ProcessId})."
                    : $"AgentVision daemon is already running (process {ping.ProcessId}).");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            context.ReportError("daemon", $"The AgentVision daemon could not be started: {ex.Message}");
        }
        finally
        {
            child?.Dispose();
        }
    }

    /// <summary>
    ///     Works out how to start a new copy of the tool as the daemon.
    /// </summary>
    /// <param name="processPath">The path of the running program, or <see langword="null"/> when unknown.</param>
    /// <param name="entryAssemblyPath">The path of the tool assembly, or <see langword="null"/> when unknown.</param>
    /// <returns>The program and arguments to run.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the running program is not known, or is <c>dotnet</c> and the tool assembly is not known.
    /// </exception>
    /// <remarks>
    ///     <para>
    ///     The tool runs as an installed tool (its own program, the apphost), as <c>dotnet &lt;dll&gt;</c>, or as
    ///         <c>dotnet run</c>. In the first case the new copy is the same program; in the others the running
    ///         program is <c>dotnet</c> itself, and the copy needs the tool assembly as its first argument. The
    ///         function is pure so that every case can be tested without starting a process.
    ///     </para>
    /// </remarks>
    internal static DaemonLaunch ResolveLaunch(string? processPath, string? entryAssemblyPath)
    {
        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException("The path of the running program is not known, so a copy of it cannot be started.");
        }

        // The dotnet host runs the tool as a library: the copy needs the assembly, too
        var host = Path.GetFileNameWithoutExtension(processPath);
        if (string.Equals(host, "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(entryAssemblyPath))
            {
                throw new InvalidOperationException("The tool assembly is not known, so a copy of it cannot be started with dotnet.");
            }

            return new DaemonLaunch(processPath, [entryAssemblyPath, DaemonArgument]);
        }

        return new DaemonLaunch(processPath, [DaemonArgument]);
    }

    /// <summary>
    ///     Joins arguments into one command line, quoted as the Windows runtime parses it back.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The command line.</returns>
    /// <remarks>
    ///     The shell start of Windows takes one string and not a list, so the quoting is done here: an argument that
    ///     is empty or has a space, tab, or quote is put in quotes, and the backslashes before a quote are doubled.
    /// </remarks>
    internal static string JoinArguments(IReadOnlyList<string> arguments)
    {
        var line = new StringBuilder();
        foreach (var argument in arguments)
        {
            if (line.Length > 0)
            {
                line.Append(' ');
            }

            AppendQuoted(line, argument);
        }

        return line.ToString();
    }

    /// <summary>
    ///     Starts a new copy of the tool as the daemon, detached from the caller.
    /// </summary>
    /// <param name="endpoint">The endpoint that the daemon will serve; its state folder becomes the working directory.</param>
    /// <returns>The new process.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the program to run is not known or no process was created.</exception>
    /// <exception cref="Win32Exception">Thrown when the operating system cannot start the program.</exception>
    /// <exception cref="IOException">Thrown when the state folder cannot be created.</exception>
    /// <remarks>
    ///     The working directory is the state folder, so the daemon never keeps the directory of the caller in use. The
    ///     environment is inherited, which hands the <c>AGENTVISION_INSTANCE</c> variable to the daemon.
    /// </remarks>
    internal static SpawnedDaemon SpawnDetached(DaemonEndpoint endpoint)
    {
        var launch = ResolveLaunch(Environment.ProcessPath, Assembly.GetEntryAssembly()?.Location);
        Directory.CreateDirectory(endpoint.StateFolder);

        var info = OperatingSystem.IsWindows()
            ? CreateWindowsStartInfo(launch, endpoint)
            : CreateUnixStartInfo(launch, endpoint);

        var process = Process.Start(info) ?? throw new InvalidOperationException("The operating system did not create the daemon process.");
        if (info.RedirectStandardInput)
        {
            // Nothing is ever written to the daemon; closing the pipe lets it see the end of its input
            process.StandardInput.Close();
        }

        return new SpawnedDaemon(process.Id, () => process.HasExited ? process.ExitCode : null, process);
    }

    /// <summary>
    ///     Builds the start information for Windows: through the shell, with a hidden window.
    /// </summary>
    /// <param name="launch">The program and arguments.</param>
    /// <param name="endpoint">The endpoint, for the working directory.</param>
    /// <returns>The start information.</returns>
    /// <remarks>
    ///     Starting with redirected streams leaves the new process holding handles that the caller's own pipes are
    ///     tied to, and a caller that reads its output to the end then waits until the daemon ends. Starting through
    ///     the shell hands it none of them.
    /// </remarks>
    private static ProcessStartInfo CreateWindowsStartInfo(DaemonLaunch launch, DaemonEndpoint endpoint) =>
        new(launch.FileName)
        {
            Arguments = JoinArguments(launch.Arguments),
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = endpoint.StateFolder
        };

    /// <summary>
    ///     Builds the start information for Linux and macOS: own streams, own session where the program for it exists.
    /// </summary>
    /// <param name="launch">The program and arguments.</param>
    /// <param name="endpoint">The endpoint, for the working directory.</param>
    /// <returns>The start information.</returns>
    /// <remarks>
    ///     The runtime replaces the three standard streams of the new process with pipes of its own and closes every
    ///     other handle on start, so nothing of the caller is inherited. The daemon writes nothing to them.
    /// </remarks>
    private static ProcessStartInfo CreateUnixStartInfo(DaemonLaunch launch, DaemonEndpoint endpoint)
    {
        var useSessionLeader = OperatingSystem.IsLinux() && File.Exists(SessionLeaderPath);
        var info = new ProcessStartInfo(useSessionLeader ? SessionLeaderPath : launch.FileName)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = endpoint.StateFolder
        };

        // The session leader program runs the tool in a new session, so a hangup of the caller's terminal, or the end
        // of the caller's process group, does not reach it
        if (useSessionLeader)
        {
            info.ArgumentList.Add(launch.FileName);
        }

        foreach (var argument in launch.Arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return info;
    }

    /// <summary>
    ///     Appends one argument to a command line, quoted when it needs it.
    /// </summary>
    /// <param name="line">The command line so far.</param>
    /// <param name="argument">The argument.</param>
    private static void AppendQuoted(StringBuilder line, string argument)
    {
        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"']) < 0)
        {
            line.Append(argument);
            return;
        }

        line.Append('"');
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                // Backslashes in front of a quote are doubled, and the quote itself is escaped
                line.Append('\\', (backslashes * 2) + 1);
            }
            else
            {
                line.Append('\\', backslashes);
            }

            backslashes = 0;
            line.Append(character);
        }

        // Backslashes in front of the closing quote are doubled so that they do not escape it
        line.Append('\\', backslashes * 2);
        line.Append('"');
    }

    /// <summary>
    ///     The result of waiting for the daemon: its answer, or why there is none.
    /// </summary>
    /// <param name="Ping">The answer of the daemon, or <see langword="null"/> when it did not come.</param>
    /// <param name="Failure">The reason, when there is no answer.</param>
    private sealed record ReadyResult(DaemonPingResult? Ping, string? Failure);

    /// <summary>
    ///     Waits until a daemon of the endpoint answers, the new process has ended for good, or the time is up.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    /// <param name="child">
    ///     The process that was started, or <see langword="null"/> when none was; set when the wait has to start one.
    /// </param>
    /// <param name="spawner">Starts the daemon process.</param>
    /// <param name="options">The time limits.</param>
    /// <returns>The answer, or the reason there is none.</returns>
    /// <remarks>
    ///     The lock that made the command skip the start can have been held by a liveness probe of another client for
    ///     a moment, and not by a daemon. When no daemon answers and the lock is free after all, the wait starts the
    ///     process itself instead of waiting for a daemon that is not coming. A daemon that is still starting holds
    ///     the lock, and a second process that is started in the gap loses the lock and ends, as the command allows.
    /// </remarks>
    private static ReadyResult WaitUntilReady(
        DaemonEndpoint endpoint,
        ref SpawnedDaemon? child,
        DaemonSpawner spawner,
        StartCommandOptions options)
    {
        // The probe limits keep one attempt short: a stale endpoint must not be waited for
        var client = new DaemonClient(endpoint, DaemonClientOptions.Probe);
        var started = Stopwatch.GetTimestamp();
        long? exitedAt = null;
        int? exitCode = null;

        while (true)
        {
            try
            {
                return new ReadyResult(client.Ping(), null);
            }
            catch (DaemonException)
            {
                // Not there yet: the process is still loading, or the lock is held by a daemon that is starting
            }

            // No process was started and nobody holds the lock: the first probe saw a passing holder, so start now
            if (child == null && !endpoint.IsDaemonLockHeld())
            {
                child = spawner(endpoint);
            }

            // A new process that has ended will not answer, unless another daemon that won the lock does
            if (child != null && exitedAt == null && child.TryGetExitCode() is { } code)
            {
                exitedAt = Stopwatch.GetTimestamp();
                exitCode = code;
            }

            if (exitedAt != null && Stopwatch.GetElapsedTime(exitedAt.Value) >= options.ExitGrace)
            {
                return new ReadyResult(
                    null,
                    $"The AgentVision daemon process ended with exit code {exitCode} before it was ready.{DescribeLog(endpoint)}");
            }

            if (Stopwatch.GetElapsedTime(started) >= options.ReadyTimeout)
            {
                return new ReadyResult(
                    null,
                    $"The AgentVision daemon did not answer within {options.ReadyTimeout.TotalSeconds:0.#} seconds.{DescribeLog(endpoint)}");
            }

            Thread.Sleep(options.PollInterval);
        }
    }

    /// <summary>
    ///     Describes where to read more about a failed start: the log file and its last lines.
    /// </summary>
    /// <param name="endpoint">The endpoint whose log to describe.</param>
    /// <returns>A text that starts with a space, or an empty text when the log does not exist.</returns>
    private static string DescribeLog(DaemonEndpoint endpoint)
    {
        try
        {
            if (!File.Exists(endpoint.LogFilePath))
            {
                return string.Empty;
            }

            var lines = File.ReadAllLines(endpoint.LogFilePath)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .TakeLast(LogTailLines);
            return $" See the log file {endpoint.LogFilePath}: {string.Join(" | ", lines)}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The log is a help for the reader; failing to read it must not hide the real problem
            return $" See the log file {endpoint.LogFilePath}.";
        }
    }
}
