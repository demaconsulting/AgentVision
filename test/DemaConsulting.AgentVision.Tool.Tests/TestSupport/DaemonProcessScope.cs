using System.Diagnostics;
using System.Text.RegularExpressions;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Utilities;

namespace DemaConsulting.AgentVision.Tool.Tests.TestSupport;

/// <summary>
///     A real daemon process for a test, started and stopped through the built tool, on a unique instance of its own.
/// </summary>
/// <remarks>
///     <para>
///         The tests that run the tool as a child process use this scope so that no test touches the daemon of a
///         developer: every command of the scope gets a unique <c>AGENTVISION_INSTANCE</c>, so it finds only the daemon
///         of the scope. The instance name is short, which keeps the socket path of Linux far below its limit.
///     </para>
///     <para>
///         Disposing always stops the daemon, with the <c>stop</c> command first and by killing the process (by its
///         id) as a last resort, and removes the lock and log files of the instance, so no test leaves a process or a
///         file behind. A daemon that is left running would also lock the DLLs of the build.
///     </para>
/// </remarks>
internal sealed partial class DaemonProcessScope : IDisposable
{
    /// <summary>
    ///     The path of the built tool assembly, which the scope runs through <c>dotnet</c>.
    /// </summary>
    private readonly string _dllPath;

    /// <summary>
    ///     The ids of the daemon processes that the scope saw, which it kills when they outlive the test.
    /// </summary>
    private readonly List<int> _processIds = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonProcessScope"/> class with a new unique instance name.
    /// </summary>
    public DaemonProcessScope()
    {
        var baseDir = AppContext.BaseDirectory;
        _dllPath = PathHelpers.SafePathCombine(baseDir, "DemaConsulting.AgentVision.Tool.dll");
        Assert.True(File.Exists(_dllPath), $"Could not find AgentVision Tool DLL at {_dllPath}");
        Instance = "t" + Guid.NewGuid().ToString("N")[..8];
    }

    /// <summary>
    ///     Gets the unique instance name that all commands of the scope use.
    /// </summary>
    public string Instance { get; }

    /// <summary>
    ///     Gets the endpoint that the daemon of the scope uses, which is also what the commands compute.
    /// </summary>
    public DaemonEndpoint Endpoint => new(Instance);

    /// <summary>
    ///     Runs the tool with the instance of the scope and captures its output.
    /// </summary>
    /// <param name="output">The output of the tool (stdout and stderr combined).</param>
    /// <param name="arguments">The arguments of the tool.</param>
    /// <returns>The exit code of the tool.</returns>
    /// <remarks>
    ///     The process id that a <c>start</c> or <c>status</c> command reports is remembered, so that the scope can
    ///     make sure that the process is gone at the end.
    /// </remarks>
    public int Run(out string output, params string[] arguments)
    {
        var environment = new Dictionary<string, string> { [DaemonEndpoint.InstanceVariableName] = Instance };
        var exitCode = Runner.RunWithEnvironment(out output, null, environment, "dotnet", [_dllPath, .. arguments]);
        var match = ProcessIdPattern().Match(output);
        if (match.Success)
        {
            _processIds.Add(int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
        }

        return exitCode;
    }

    /// <summary>
    ///     Says whether a process with the id still runs.
    /// </summary>
    /// <param name="processId">The process id.</param>
    /// <returns><see langword="true"/> while the process has not ended.</returns>
    public static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            // No process has this id any more
            return false;
        }
    }

    /// <summary>
    ///     Waits until a process has ended.
    /// </summary>
    /// <param name="processId">The process id.</param>
    /// <param name="timeout">The longest time to wait.</param>
    /// <returns><see langword="true"/> when the process has ended; <see langword="false"/> when it still runs.</returns>
    public static bool WaitForExit(int processId, TimeSpan timeout)
    {
        var started = Stopwatch.GetTimestamp();
        while (IsRunning(processId))
        {
            if (Stopwatch.GetElapsedTime(started) >= timeout)
            {
                return false;
            }

            Thread.Sleep(50);
        }

        return true;
    }

    /// <summary>
    ///     Reads the process id that a <c>start</c> or <c>status</c> command printed.
    /// </summary>
    /// <param name="output">The output of the command.</param>
    /// <returns>The process id.</returns>
    public static int ParseProcessId(string output)
    {
        var match = ProcessIdPattern().Match(output);
        Assert.True(match.Success, $"The output does not name a process: {output}");
        return int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Stops the daemon of the scope, kills what is left of it, and removes its files.
    /// </summary>
    public void Dispose()
    {
        // Ask politely first, which also closes the cameras
        try
        {
            Run(out _, "stop");
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            // The kill below is the last resort
        }

        // Make sure that no process of the scope outlives the test; the lock says that the daemon is still ours,
        // which keeps a recycled process id from killing an unrelated process
        foreach (var processId in Endpoint.IsDaemonLockHeld() ? _processIds.Distinct() : [])
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(10_000);
                }
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // The process has ended already
            }
        }

        // Remove the lock and log files that the instance left in the state folder of the user
        var endpoint = Endpoint;
        foreach (var path in new[] { endpoint.LockFilePath, endpoint.LogFilePath })
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A leftover file of a unique instance does no harm
            }
        }
    }

    /// <summary>
    ///     Matches the process id in <c>(process 1234)</c> and in the <c>Process:   1234</c> line of the status.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"(?:process|Process)[:\s]+\(?(\d+)")]
    private static partial Regex ProcessIdPattern();
}
