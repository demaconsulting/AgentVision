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

using System.IO.Pipes;
using DemaConsulting.AgentVision.Core.Daemon;

namespace DemaConsulting.AgentVision.Core.Tests.TestSupport;

/// <summary>
///     A running daemon for a test: an in-process <see cref="DaemonServer"/> on a unique endpoint with its own
///     temporary state folder, and a client for it.
/// </summary>
/// <remarks>
///     <para>
///         Every test builds its own daemon with a unique instance name and a temporary state folder, so tests never
///         touch the daemon of a developer, never collide with each other (the test hosts of two target frameworks and
///         both operating systems run in parallel), and never need hardware. The instance name is short to stay far
///         below the length limit of a Unix socket path.
///     </para>
///     <para>
///         Disposing cancels the server, waits for it to stop (which closes its cameras), and removes the state folder.
///         The server is started on the calling thread up to its first wait, so the lock is held and the pipe exists
///         when <see cref="Start"/> returns.
///     </para>
/// </remarks>
internal sealed class TestDaemon : IAsyncDisposable
{
    /// <summary>
    ///     The longest a test waits for the server to stop.
    /// </summary>
    private static readonly TimeSpan StopPatience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Cancels the server.
    /// </summary>
    private readonly CancellationTokenSource _cancel = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="TestDaemon"/> class and starts the server.
    /// </summary>
    /// <param name="source">The fake cameras the daemon serves.</param>
    /// <param name="serverOptions">The server limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="clientOptions">The client limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="endpointFactory">Builds the endpoint from the state folder, or <see langword="null"/> for a unique one.</param>
    private TestDaemon(
        FakeCameraSource source,
        DaemonServerOptions? serverOptions,
        DaemonClientOptions? clientOptions,
        Func<TempDirectory, DaemonEndpoint>? endpointFactory)
    {
        Source = source;
        StateFolder = new TempDirectory();
        Endpoint = endpointFactory?.Invoke(StateFolder) ?? NewEndpoint(StateFolder);
        Client = new DaemonClient(Endpoint, clientOptions);
        Server = new DaemonServer(source, Endpoint, serverOptions);

        // Run on this thread until the server first waits: the lock is held and the pipe exists afterwards
        Completion = Server.RunAsync(_cancel.Token);
    }

    /// <summary>
    ///     Gets the fake cameras the daemon serves.
    /// </summary>
    public FakeCameraSource Source { get; }

    /// <summary>
    ///     Gets the temporary state folder of the endpoint.
    /// </summary>
    public TempDirectory StateFolder { get; }

    /// <summary>
    ///     Gets the unique endpoint of the daemon.
    /// </summary>
    public DaemonEndpoint Endpoint { get; }

    /// <summary>
    ///     Gets a client of the daemon.
    /// </summary>
    public DaemonClient Client { get; }

    /// <summary>
    ///     Gets the server.
    /// </summary>
    public DaemonServer Server { get; }

    /// <summary>
    ///     Gets the task of <see cref="DaemonServer.RunAsync"/>.
    /// </summary>
    public Task<DaemonRunOutcome> Completion { get; }

    /// <summary>
    ///     Creates a unique endpoint in a state folder.
    /// </summary>
    /// <param name="stateFolder">The temporary folder for the lock and log files.</param>
    /// <param name="userName">The user name of the endpoint, or <see langword="null"/> for the current user.</param>
    /// <returns>The endpoint, whose instance name is unique to this call.</returns>
    public static DaemonEndpoint NewEndpoint(TempDirectory stateFolder, string? userName = null) =>
        new("t" + Guid.NewGuid().ToString("N")[..8], stateFolder.Path, userName);

    /// <summary>
    ///     Starts a daemon over a fake source.
    /// </summary>
    /// <param name="source">The fake cameras the daemon serves.</param>
    /// <param name="serverOptions">The server limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="clientOptions">The client limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="endpointFactory">Builds the endpoint from the state folder, or <see langword="null"/> for a unique one.</param>
    /// <returns>The running daemon; the caller disposes it.</returns>
    public static TestDaemon Start(
        FakeCameraSource source,
        DaemonServerOptions? serverOptions = null,
        DaemonClientOptions? clientOptions = null,
        Func<TempDirectory, DaemonEndpoint>? endpointFactory = null) =>
        new(source, serverOptions, clientOptions, endpointFactory);

    /// <summary>
    ///     Waits for the server to stop on its own, for example after a shutdown request.
    /// </summary>
    /// <returns>The outcome of the run.</returns>
    public async Task<DaemonRunOutcome> WaitForStopAsync() => await Completion.WaitAsync(StopPatience, CancellationToken.None);

    /// <summary>
    ///     Stops the server, waits for it, and removes the state folder.
    /// </summary>
    /// <returns>A task that completes when everything is cleaned up.</returns>
    public async ValueTask DisposeAsync()
    {
        await _cancel.CancelAsync();
        try
        {
            await Completion.WaitAsync(StopPatience, CancellationToken.None);
        }
        finally
        {
            _cancel.Dispose();
            StateFolder.Dispose();
        }
    }
}

/// <summary>
///     A hand-written daemon that speaks the protocol by script: it holds the lock of an endpoint, listens on its pipe,
///     and answers each request line with whatever a function returns, so that the client can be tested against
///     answers a real daemon would never give (another protocol version, silence).
/// </summary>
/// <remarks>
///     It serves one connection at a time. A function that returns <see langword="null"/> makes the server read the
///     request and then hold the connection open without answering, until the server is disposed.
/// </remarks>
internal sealed class ScriptedDaemon : IDisposable
{
    /// <summary>
    ///     Stops the accept loop.
    /// </summary>
    private readonly CancellationTokenSource _cancel = new();

    /// <summary>
    ///     The lock that makes the endpoint look like it has a daemon.
    /// </summary>
    private readonly IDisposable? _lock;

    /// <summary>
    ///     The accept loop.
    /// </summary>
    private readonly Task _loop;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ScriptedDaemon"/> class and starts listening.
    /// </summary>
    /// <param name="endpoint">The endpoint to hold and listen on.</param>
    /// <param name="respond">Gives the response line for a request line, or <see langword="null"/> for no answer.</param>
    /// <param name="listen">Whether to listen on the pipe; <see langword="false"/> only holds the lock.</param>
    public ScriptedDaemon(DaemonEndpoint endpoint, Func<string, string?> respond, bool listen = true)
    {
        _lock = endpoint.TryAcquireLock(TimeSpan.Zero);
        Assert.NotNull(_lock);
        _loop = listen ? Task.Run(() => RunAsync(endpoint, respond, _cancel.Token), CancellationToken.None) : Task.CompletedTask;
    }

    /// <summary>
    ///     Stops listening and releases the lock.
    /// </summary>
    public void Dispose()
    {
        _cancel.Cancel();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(10), CancellationToken.None);
        }
        catch (AggregateException)
        {
            // The loop ends by cancellation
        }

        _cancel.Dispose();
        _lock?.Dispose();
    }

    /// <summary>
    ///     Accepts connections one at a time and answers them by script.
    /// </summary>
    /// <param name="endpoint">The endpoint to listen on.</param>
    /// <param name="respond">The script.</param>
    /// <param name="token">Stops the loop.</param>
    /// <returns>A task that completes when the loop ends.</returns>
    private static async Task RunAsync(DaemonEndpoint endpoint, Func<string, string?> respond, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                endpoint.PipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(token);
                var line = await DaemonProtocol.ReadLineAsync(pipe, token);
                var answer = line == null ? null : respond(line);
                if (answer == null)
                {
                    // Hold the connection without answering until the test ends
                    await Task.Delay(Timeout.Infinite, token);
                }
                else
                {
                    await DaemonProtocol.WriteLineAsync(pipe, answer, token);
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            {
                // The test ended, or the client left
            }
        }
    }
}

/// <summary>
///     Sends one raw line to a daemon and reads the raw answer, bypassing the client, so that tests can send what a
///     client never would.
/// </summary>
internal static class RawPipe
{
    /// <summary>
    ///     Sends a line and reads one line back.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    /// <param name="line">The text to send, without a line feed.</param>
    /// <returns>The answer line, or <see langword="null"/> when the daemon closed the connection without one.</returns>
    public static async Task<string?> ExchangeAsync(DaemonEndpoint endpoint, string line)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var pipe = new NamedPipeClientStream(
            ".",
            endpoint.PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(timeout.Token);
        await DaemonProtocol.WriteLineAsync(pipe, line, timeout.Token);
        return await DaemonProtocol.ReadLineAsync(pipe, timeout.Token);
    }

    /// <summary>
    ///     Sends bytes exactly as given, with no limit on the length that the protocol writer would enforce, and reads
    ///     one line back.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    /// <param name="payload">The bytes to send, including the line feed.</param>
    /// <returns>The answer line, or <see langword="null"/> when the daemon closed the connection without one.</returns>
    public static async Task<string?> ExchangeBytesAsync(DaemonEndpoint endpoint, byte[] payload)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var pipe = new NamedPipeClientStream(
            ".",
            endpoint.PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(timeout.Token);
        await pipe.WriteAsync(payload, timeout.Token);
        await pipe.FlushAsync(timeout.Token);
        return await DaemonProtocol.ReadLineAsync(pipe, timeout.Token);
    }
}
