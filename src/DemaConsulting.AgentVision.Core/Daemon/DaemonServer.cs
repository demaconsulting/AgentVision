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

using System.Collections.Concurrent;
using System.IO.Pipes;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     Why <see cref="DaemonServer.RunAsync"/> returned.
/// </summary>
public enum DaemonRunOutcome
{
    /// <summary>The server ran and then stopped: a <c>shutdown</c> request arrived or the token was canceled.</summary>
    Stopped,

    /// <summary>Another daemon already runs for the endpoint, so this server did nothing.</summary>
    AlreadyRunning
}

/// <summary>
///     The timing limits of a <see cref="DaemonServer"/>.
/// </summary>
public sealed record DaemonServerOptions
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonServerOptions"/> class with the default timing limits.
    /// </summary>
    /// <remarks>
    ///     Set only the limits to change with an object initializer; every limit has a default.
    /// </remarks>
    public DaemonServerOptions()
    {
        // The defaults are set on the properties.
    }

    /// <summary>
    ///     Gets how long a client may take to send its request line after it connected. A client that connects
    ///     and sends nothing is dropped after this time. The default is 10 seconds.
    /// </summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Gets how long the server waits for requests that are still running when it stops, before it closes
    ///     the cameras anyway. The default is 5 seconds.
    /// </summary>
    public TimeSpan DrainTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     Gets how long the server keeps trying to take the lock file while another process holds it, which
    ///     covers a client's liveness probe that holds it for a moment. The default is 250 milliseconds.
    /// </summary>
    public TimeSpan LockPatience { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    ///     Gets the pause after the first failure to create a pipe or to accept a connection; it doubles with every
    ///     further failure in a row, up to a few seconds. Internal so that tests can use a short pause.
    /// </summary>
    internal TimeSpan AcceptRetryDelay { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>
    ///     Gets a replacement for the creation of the pipe instance that waits for the next client, which receives the
    ///     pipe name, or <see langword="null"/> for the real pipe. Internal so that tests can provoke failures.
    /// </summary>
    internal Func<string, NamedPipeServerStream>? PipeFactory { get; init; }

    /// <summary>
    ///     Gets a replacement for the wait of a pipe instance for its client, which receives the pipe and the token, or
    ///     <see langword="null"/> for the real wait. Internal so that tests can provoke accept failures.
    /// </summary>
    internal Func<NamedPipeServerStream, CancellationToken, Task>? ConnectionWaiter { get; init; }

    /// <summary>
    ///     Checks that every timing limit is a finite time that the operating system can wait for.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="RequestTimeout"/> or <see cref="DrainTimeout"/> is zero, negative, infinite, or longer
    ///     than <see cref="int.MaxValue"/> milliseconds, or when <see cref="LockPatience"/> is negative, infinite, or
    ///     longer than that.
    /// </exception>
    internal void Validate()
    {
        RequireBounded(RequestTimeout, nameof(RequestTimeout), allowZero: false);
        RequireBounded(DrainTimeout, nameof(DrainTimeout), allowZero: false);
        RequireBounded(LockPatience, nameof(LockPatience), allowZero: true);
    }

    /// <summary>
    ///     Checks that one limit is bounded.
    /// </summary>
    /// <param name="value">The limit.</param>
    /// <param name="name">The name of the option, for the message.</param>
    /// <param name="allowZero">Whether zero is a valid limit (no waiting at all).</param>
    private static void RequireBounded(TimeSpan value, string name, bool allowZero)
    {
        if (value < TimeSpan.Zero || (value == TimeSpan.Zero && !allowZero) || value.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                name,
                value,
                $"{name} must be a finite time that is {(allowZero ? "not negative" : "greater than zero")} " +
                $"(and at most {int.MaxValue} milliseconds); the daemon must never wait without a bound.");
        }
    }
}

/// <summary>
///     The daemon: holds the cameras hot and answers the requests of clients that connect to its per-user pipe.
/// </summary>
/// <remarks>
///     <para>
///         A server is the single daemon of its endpoint. It first takes the exclusive lock file of the endpoint (a
///         second server finds the lock held and reports <see cref="DaemonRunOutcome.AlreadyRunning"/> without
///         touching the live daemon), then removes a socket file that a crashed daemon left behind, and only then
///         listens. The pipe is created with <see cref="PipeOptions.CurrentUserOnly"/>, so other users of the
///         machine cannot connect.
///     </para>
///     <para>
///         Every client connection is served on its own task, so clients are concurrent and a slow or silent client
///         delays nobody. A client that sends garbage, an oversize line, or nothing gets an error or is dropped, and
///         the server goes on. One connection carries one request and one response.
///     </para>
///     <para>
///         The server stops when a <c>shutdown</c> request has been answered or the token passed to
///         <see cref="RunAsync"/> is canceled. It then waits (bounded) for running requests, closes every camera, and
///         releases the lock, so the endpoint is free for the next daemon. A server runs once.
///     </para>
///     <para>
///         The server takes its cameras from an <see cref="ICameraSource"/>: the real capture library in production
///         and a fake in tests. The class is thread-safe, but <see cref="RunAsync"/> may be called only once.
///     </para>
/// </remarks>
public sealed class DaemonServer
{
    /// <summary>
    ///     The pipe options of the server: asynchronous I/O, and only the current user may connect. The client uses
    ///     the same restriction, which is checked on both ends.
    /// </summary>
    internal const PipeOptions ServerPipeOptions = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    /// <summary>
    ///     The number of failures in a row to create a pipe or to accept a client after which the daemon gives up,
    ///     because a failure that repeats this often will not go away and a daemon that cannot accept clients only
    ///     holds the cameras for nobody.
    /// </summary>
    internal const int MaxAcceptFailures = 20;

    /// <summary>
    ///     The longest pause between two attempts after failures of the accept loop.
    /// </summary>
    private static readonly TimeSpan MaxAcceptDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    ///     The source that lists and opens the cameras.
    /// </summary>
    private readonly ICameraSource _source;

    /// <summary>
    ///     The endpoint that names the pipe, the lock, and the log.
    /// </summary>
    private readonly DaemonEndpoint _endpoint;

    /// <summary>
    ///     The timing limits.
    /// </summary>
    private readonly DaemonServerOptions _options;

    /// <summary>
    ///     Receives a line about the life of the server, or <see langword="null"/>.
    /// </summary>
    private readonly Action<string>? _log;

    /// <summary>
    ///     Zero until <see cref="RunAsync"/> was called, one afterwards. Changed only with an interlocked operation.
    /// </summary>
    private int _started;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonServer"/> class.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <param name="endpoint">The endpoint to serve, or <see langword="null"/> for <see cref="DaemonEndpoint.Default"/>.</param>
    /// <param name="options">The timing limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="log">Receives a line for events worth a diagnostic (a bad client, an unexpected failure); may be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the default endpoint is used and the instance environment variable is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a timing limit of <paramref name="options"/> is infinite, negative, or (for the request and drain
    ///     timeouts) zero.
    /// </exception>
    /// <remarks>
    ///     The constructor does nothing but remember its arguments: no lock is taken and no pipe is created before
    ///     <see cref="RunAsync"/>.
    /// </remarks>
    public DaemonServer(
        ICameraSource source,
        DaemonEndpoint? endpoint = null,
        DaemonServerOptions? options = null,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        _endpoint = endpoint ?? DaemonEndpoint.Default;
        _options = options ?? new DaemonServerOptions();
        _options.Validate();
        _log = log;
    }

    /// <summary>
    ///     Creates a server that serves the cameras of this machine.
    /// </summary>
    /// <param name="endpoint">The endpoint to serve, or <see langword="null"/> for <see cref="DaemonEndpoint.Default"/>.</param>
    /// <param name="options">The timing limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="log">Receives a line for events worth a diagnostic; may be <see langword="null"/>.</param>
    /// <returns>The server; nothing runs before <see cref="RunAsync"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the default endpoint is used and the instance environment variable is invalid.</exception>
    /// <remarks>
    ///     This is how a host of the daemon, such as a program that only starts it, gets a server with the real
    ///     cameras: the
    ///     capture library that finds and opens them is an implementation detail of this library, so a host needs no
    ///     knowledge of it, as for <see cref="Capture.CameraSnapper"/>. It is a factory and not a constructor, so that it
    ///     can never be mistaken for the constructor that takes a source. No device is touched before a client asks for a
    ///     camera.
    /// </remarks>
    public static DaemonServer CreateForDeviceCameras(
        DaemonEndpoint? endpoint = null,
        DaemonServerOptions? options = null,
        Action<string>? log = null) =>
        new(new FlashCapCameraSource(), endpoint, options, log);

    /// <summary>
    ///     Runs the daemon until it is asked to stop.
    /// </summary>
    /// <param name="cancellationToken">Stops the daemon gracefully when it is canceled.</param>
    /// <returns>
    ///     <see cref="DaemonRunOutcome.Stopped"/> after a shutdown request or a cancellation, or
    ///     <see cref="DaemonRunOutcome.AlreadyRunning"/> when another daemon holds the endpoint.
    /// </returns>
    /// <exception cref="InvalidOperationException">Thrown when the server has already been run.</exception>
    /// <exception cref="IOException">
    ///     Thrown when the state folder or the lock file cannot be used, or when creating a pipe or accepting a client
    ///     keeps failing (<see cref="MaxAcceptFailures"/> times in a row, with a growing pause), after the cameras were closed.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the state folder or the lock file may not be accessed.</exception>
    /// <remarks>
    ///     The stop is graceful: the accept loop ends, running requests get <see cref="DaemonServerOptions.DrainTimeout"/>
    ///     to finish, every camera is closed (the devices have stopped when the task completes), and the lock is
    ///     released. Failures of single requests and connections never end the run, and a failure to accept a client
    ///     is retried after a pause that doubles up to two seconds.
    /// </remarks>
    public async Task<DaemonRunOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("A daemon server runs only once; create a new server to run again.");
        }

        // Step 1: become the one daemon of the endpoint, or step aside without disturbing the live one
        using var daemonLock = _endpoint.TryAcquireLock(_options.LockPatience);
        if (daemonLock == null)
        {
            _log?.Invoke($"Another daemon already runs for '{_endpoint.PipeName}'.");
            return DaemonRunOutcome.AlreadyRunning;
        }

        // Step 2: owning the lock proves that a leftover socket file is stale, so it may go
        _endpoint.RemoveStaleSocket(daemonLock);

        // Step 3: serve until shutdown or cancellation, then stop everything in order
        using var registry = new CameraRegistry(_source);
        var handler = new DaemonRequestHandler(registry, _log);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var connections = new ConcurrentDictionary<Task, byte>();
        _log?.Invoke($"The daemon listens on '{_endpoint.PipeName}'.");

        try
        {
            await AcceptLoopAsync(handler, connections, stop).ConfigureAwait(false);
        }
        finally
        {
            // Give running requests a bounded time, then close the cameras whatever happened
            await DrainAsync(connections).ConfigureAwait(false);
            registry.Shutdown();
        }

        _log?.Invoke("The daemon stopped.");
        return DaemonRunOutcome.Stopped;
    }

    /// <summary>
    ///     Accepts connections until the stop token is canceled and serves each one on its own task.
    /// </summary>
    /// <param name="handler">The handler of the requests.</param>
    /// <param name="connections">The running connection tasks, so that the stop can wait for them.</param>
    /// <param name="stop">The source that stops the loop; canceled by the connection that handles a shutdown request.</param>
    /// <returns>A task that completes when the loop has ended.</returns>
    private async Task AcceptLoopAsync(
        DaemonRequestHandler handler,
        ConcurrentDictionary<Task, byte> connections,
        CancellationTokenSource stop)
    {
        // Failures in a row, so that a persistent one backs off and finally ends the daemon, and a single one is shrugged off
        var failures = 0;
        while (!stop.IsCancellationRequested)
        {
            // A fresh pipe instance for every client, so that clients never queue behind one another
            NamedPipeServerStream pipe;
            try
            {
                pipe = CreatePipe();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                failures++;
                if (!await BackOffAsync(failures, "create a pipe for the next client", exception, stop.Token).ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            try
            {
                await (_options.ConnectionWaiter?.Invoke(pipe, stop.Token) ?? pipe.WaitForConnectionAsync(stop.Token))
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A client that vanished while connecting is not a reason to stop, but a failure that repeats is
                await pipe.DisposeAsync().ConfigureAwait(false);
                failures++;
                if (!await BackOffAsync(failures, "accept a client", exception, stop.Token).ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            failures = 0;

            // Serve the client on its own task; the task removes itself from the set when it ends
            var connection = Task.Run(() => ServeAsync(pipe, handler, stop), CancellationToken.None);
            connections[connection] = 0;
            _ = connection.ContinueWith(
                finished => connections.TryRemove(finished, out _),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    /// <summary>
    ///     Creates the pipe instance that waits for the next client.
    /// </summary>
    /// <returns>The pipe, which the caller disposes.</returns>
    /// <exception cref="IOException">Thrown when the pipe cannot be created.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the pipe may not be created.</exception>
    private NamedPipeServerStream CreatePipe() =>
        _options.PipeFactory?.Invoke(_endpoint.PipeName)
        ?? new NamedPipeServerStream(
            _endpoint.PipeName,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            ServerPipeOptions);

    /// <summary>
    ///     Logs a failure of the accept loop and pauses before the next attempt, so that a failure that repeats neither
    ///     spins nor floods the log.
    /// </summary>
    /// <param name="failures">The number of failures in a row, including this one.</param>
    /// <param name="what">What was being done, for the log line.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="token">Ends the pause early when the server is stopped.</param>
    /// <returns><see langword="true"/> to try again; <see langword="false"/> when the server was stopped during the pause.</returns>
    /// <exception cref="IOException">Thrown when the failure has repeated too often to be transient.</exception>
    private async Task<bool> BackOffAsync(int failures, string what, Exception exception, CancellationToken token)
    {
        _log?.Invoke($"The daemon failed to {what}: {exception.Message}");
        if (failures >= MaxAcceptFailures)
        {
            throw new IOException($"The daemon can no longer accept clients: {exception.Message}", exception);
        }

        // The pause doubles with every failure in a row, up to the ceiling
        var ticks = Math.Min(_options.AcceptRetryDelay.Ticks << Math.Min(failures - 1, 10), MaxAcceptDelay.Ticks);
        try
        {
            await Task.Delay(TimeSpan.FromTicks(ticks), token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Serves one client: reads its request, handles it, writes the response, and closes the connection.
    /// </summary>
    /// <param name="pipe">The connected pipe. The method disposes it.</param>
    /// <param name="handler">The handler of the requests.</param>
    /// <param name="stop">The source that stops the server; canceled after a shutdown request was answered.</param>
    /// <returns>A task that completes when the client has been served or dropped. It never faults.</returns>
    /// <remarks>
    ///     Anything that goes wrong with one client ends that connection only. A client that sends garbage or too
    ///     much gets an <see cref="DaemonErrorKind.InvalidRequest"/> response when it can still be reached, and a client
    ///     that is silent is dropped after the request timeout.
    /// </remarks>
    private async Task ServeAsync(NamedPipeServerStream pipe, DaemonRequestHandler handler, CancellationTokenSource stop)
    {
        await using (pipe.ConfigureAwait(false))
        {
            try
            {
                var response = await ReadAndHandleAsync(pipe, handler).ConfigureAwait(false);
                if (response == null)
                {
                    return;
                }

                // The response is delivered before the server stops, so the client that asked for the shutdown hears it
                using var writeTimeout = new CancellationTokenSource(_options.RequestTimeout);
                await DaemonProtocol.WriteLineAsync(pipe, DaemonProtocol.Serialize(response), writeTimeout.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
            {
                // The client went away, or did not read the answer in time: nothing more to do for it
                _log?.Invoke($"A client connection ended early: {exception.Message}");
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // The daemon survives anything a connection does
                _log?.Invoke($"A client connection failed unexpectedly: {exception}");
            }
            finally
            {
                // A shutdown request has been answered (or its client is gone): stop accepting, whatever happened to
                // the connection, because the cameras are already closed
                if (handler.ShutdownRequested)
                {
                    try
                    {
                        await stop.CancelAsync().ConfigureAwait(false);
                    }
                    catch (ObjectDisposedException)
                    {
                        // The server finished stopping while this slow connection was still running
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Reads the request of a client and produces the response.
    /// </summary>
    /// <param name="pipe">The connected pipe.</param>
    /// <param name="handler">The handler of the requests.</param>
    /// <returns>The response, or <see langword="null"/> when the client sent nothing and was dropped.</returns>
    private async Task<DaemonResponse?> ReadAndHandleAsync(NamedPipeServerStream pipe, DaemonRequestHandler handler)
    {
        // Step 1: read the line within the request timeout; a client that sends nothing is dropped
        string? line;
        using (var timeout = new CancellationTokenSource(_options.RequestTimeout))
        {
            try
            {
                line = await DaemonProtocol.ReadLineAsync(pipe, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                _log?.Invoke("A client sent no complete request in time and was dropped.");
                return null;
            }
            catch (DaemonProtocolException exception)
            {
                // Too long a line: the client is still connected, so tell it why
                return DaemonResponse.Failure(DaemonErrorKind.InvalidRequest, exception.Message);
            }
        }

        if (line == null)
        {
            // The client connected and left without a word
            return null;
        }

        // Step 2: parse the request; a malformed one is the client's mistake, not the daemon's
        DaemonRequest request;
        try
        {
            request = DaemonProtocol.ParseRequest(line);
        }
        catch (DaemonProtocolException exception)
        {
            return DaemonResponse.Failure(DaemonErrorKind.InvalidRequest, exception.Message);
        }

        // Step 3: handle it on a thread of its own, because a snap can wait for a camera to open. A dedicated thread
        // and not a pool thread: waiting requests must never take the pool threads that the accept loop and the
        // other connections need, or a few concurrent snaps would stall every client on a machine with few cores.
        return await Task.Factory.StartNew(
                () => handler.Handle(request),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)
            .ConfigureAwait(false);
    }

    /// <summary>
    ///     Waits, within the drain timeout, for the running connections to finish.
    /// </summary>
    /// <param name="connections">The running connection tasks.</param>
    /// <returns>A task that completes when the connections ended or the timeout passed.</returns>
    private async Task DrainAsync(ConcurrentDictionary<Task, byte> connections)
    {
        var running = connections.Keys.ToArray();
        if (running.Length == 0)
        {
            return;
        }

        await Task.WhenAny(Task.WhenAll(running), Task.Delay(_options.DrainTimeout)).ConfigureAwait(false);
    }
}
