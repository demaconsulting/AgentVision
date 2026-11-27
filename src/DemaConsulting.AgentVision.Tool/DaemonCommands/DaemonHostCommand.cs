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

using System.Runtime.InteropServices;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.DaemonCommands;

/// <summary>
///     Implements the hidden <c>--daemon</c> argument: this process becomes the background daemon that keeps cameras
///     open, and runs until it is asked to stop.
/// </summary>
/// <remarks>
///     <para>
///         The unit is process-level glue and contains no camera logic: the daemon itself is the library's
///         <see cref="DaemonServer"/>. The unit gives it the real cameras, connects the stop signals of the
///         operating system to its cancellation, ignores a hangup so that closing the terminal of whoever started
///         it does not end it, and keeps a log file of what went wrong, because no one watches a daemon's console.
///     </para>
///     <para>
///         Nothing is written to the console when all goes well: the daemon has no console of its own that anyone
///         reads, and the <c>start</c> command reports on its behalf.
///     </para>
/// </remarks>
internal static class DaemonHostCommand
{
    /// <summary>
    ///     The size above which the log file is started afresh when the daemon starts, so that a daemon that is
    ///     restarted for years never grows its log without bound: 1 MiB.
    /// </summary>
    private const long MaxLogBytes = 1024 * 1024;

    /// <summary>
    ///     Serializes writes to the log file, because the server logs from several threads.
    /// </summary>
    private static readonly Lock LogLock = new();

    /// <summary>
    ///     Runs this process as the daemon of the current user, with the real cameras, until it is stopped.
    /// </summary>
    /// <param name="context">The context that receives a startup failure as an error. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    /// <remarks>
    ///     The call blocks until the daemon stops: after a <c>shutdown</c> request, or on SIGTERM or SIGINT.
    /// </remarks>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Stop signals end the daemon gracefully, so that its cameras are closed
        using var stop = new CancellationTokenSource();
        using var registrations = new SignalRegistrations(stop);
        var exitCode = Run(DaemonEndpoint.Default, null, stop.Token, out var failure);
        if (exitCode != 0)
        {
            context.WriteError($"Error: {failure}");
        }
    }

    /// <summary>
    ///     Runs the daemon of an endpoint over a source of cameras until the token is canceled or a client asks it to
    ///     stop.
    /// </summary>
    /// <param name="endpoint">The endpoint to serve. Must not be null.</param>
    /// <param name="source">The cameras to serve, or <see langword="null"/> for the cameras of this machine.</param>
    /// <param name="stop">Stops the daemon gracefully when it is canceled.</param>
    /// <param name="failure">Receives the reason when the daemon could not run; otherwise <see langword="null"/>.</param>
    /// <returns>0 after a clean stop, and also when another daemon already runs; 1 when the daemon failed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="endpoint"/> is null.</exception>
    /// <remarks>
    ///     <para>
    ///         The overload exists so that tests can run the host over fake cameras on a unique endpoint without
    ///         starting a process. A second daemon of one endpoint ends quietly with 0, because the first one does
    ///         the work: the <c>start</c> command can safely start two at once.
    ///     </para>
    ///     <para>
    ///         Any failure is written to the log file of the endpoint and returned, and never thrown: the process is
    ///         detached, so an unhandled exception would leave no trace. The generic catch is justified for this
    ///         reason, as the daemon's one job is to keep running and report why it could not.
    ///     </para>
    /// </remarks>
    internal static int Run(DaemonEndpoint endpoint, ICameraSource? source, CancellationToken stop, out string? failure)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        failure = null;

        try
        {
            // Step 1: keep the log small, then note the start so that a reader sees what each run did. A live daemon
            // of the endpoint owns the log, so a second daemon that is about to step aside leaves it alone
            if (!endpoint.IsDaemonLockHeld())
            {
                PrepareLog(endpoint);
            }

            AppendLog(endpoint, "The daemon is starting.");

            // Step 2: serve until stopped; the library does the work and reports what is worth a line
            void Log(string message) => AppendLog(endpoint, message);
            var server = source == null
                ? DaemonServer.CreateForDeviceCameras(endpoint, null, Log)
                : new DaemonServer(source, endpoint, null, Log);
            var outcome = server.RunAsync(stop).GetAwaiter().GetResult();
            if (outcome == DaemonRunOutcome.AlreadyRunning)
            {
                AppendLog(endpoint, "Another daemon already runs for this endpoint, so this one ended.");
            }

            return 0;
        }
        catch (Exception ex)
        {
            failure = $"The AgentVision daemon failed: {ex.Message}";
            AppendLog(endpoint, $"The daemon failed: {ex}");
            return 1;
        }
    }

    /// <summary>
    ///     Starts the log afresh when it has grown large.
    /// </summary>
    /// <param name="endpoint">The endpoint whose log to prepare.</param>
    private static void PrepareLog(DaemonEndpoint endpoint)
    {
        Directory.CreateDirectory(endpoint.StateFolder);
        var log = new FileInfo(endpoint.LogFilePath);
        if (log.Exists && log.Length > MaxLogBytes)
        {
            log.Delete();
        }
    }

    /// <summary>
    ///     Appends one line, with the time, to the log file of the endpoint.
    /// </summary>
    /// <param name="endpoint">The endpoint whose log to write.</param>
    /// <param name="message">The text of the line.</param>
    /// <remarks>
    ///     A log that cannot be written must not stop the daemon, so a failure to write is ignored.
    /// </remarks>
    private static void AppendLog(DaemonEndpoint endpoint, string message)
    {
        try
        {
            lock (LogLock)
            {
                Directory.CreateDirectory(endpoint.StateFolder);
                File.AppendAllText(
                    endpoint.LogFilePath,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The log is a help for the reader; the daemon goes on without it
        }
    }

    /// <summary>
    ///     The registrations of the signals that the daemon handles, released when disposed.
    /// </summary>
    /// <remarks>
    ///     SIGTERM and SIGINT cancel the daemon, so its cameras are closed. A hangup is ignored on Unix, so that
    ///     closing the terminal of whoever started the daemon does not end it. A signal that the platform does not
    ///     support is skipped.
    /// </remarks>
    private sealed class SignalRegistrations : IDisposable
    {
        /// <summary>
        ///     The registrations that were made.
        /// </summary>
        private readonly List<PosixSignalRegistration> _registrations = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="SignalRegistrations"/> class and registers the handlers.
        /// </summary>
        /// <param name="stop">Canceled by SIGTERM and SIGINT.</param>
        public SignalRegistrations(CancellationTokenSource stop)
        {
            foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT })
            {
                Register(signal, context =>
                {
                    // Handle the signal ourselves so the runtime does not end the process before the cameras are closed
                    context.Cancel = true;
                    stop.Cancel();
                });
            }

            if (!OperatingSystem.IsWindows())
            {
                Register(PosixSignal.SIGHUP, context => context.Cancel = true);
            }
        }

        /// <summary>
        ///     Releases the registrations.
        /// </summary>
        public void Dispose()
        {
            foreach (var registration in _registrations)
            {
                registration.Dispose();
            }
        }

        /// <summary>
        ///     Registers a handler, unless the platform does not support the signal.
        /// </summary>
        /// <param name="signal">The signal.</param>
        /// <param name="handler">The handler.</param>
        private void Register(PosixSignal signal, Action<PosixSignalContext> handler)
        {
            try
            {
                _registrations.Add(PosixSignalRegistration.Create(signal, handler));
            }
            catch (PlatformNotSupportedException)
            {
                // The platform does not deliver this signal; the daemon can still be stopped by a request
            }
        }
    }
}
