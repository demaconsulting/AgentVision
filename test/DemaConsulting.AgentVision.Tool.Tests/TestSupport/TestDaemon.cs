using System.IO.Pipes;
using DemaConsulting.AgentVision.Core.Daemon;

namespace DemaConsulting.AgentVision.Tool.Tests.TestSupport;

/// <summary>
///     A unique temporary folder for a test, removed when the test disposes it.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="TempFolder"/> class and creates the folder.
    /// </summary>
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "agentvision-tool-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>
    ///     Gets the full path of the folder.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Combines the folder with a file name.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path of the file in the folder.</returns>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>
    ///     Creates a unique endpoint whose lock and log files live in this folder.
    /// </summary>
    /// <returns>The endpoint; its instance name is unique to this call and short enough for a socket path.</returns>
    public DaemonEndpoint NewEndpoint() => new("t" + Guid.NewGuid().ToString("N")[..8], Path);

    /// <summary>
    ///     Deletes the folder and everything in it.
    /// </summary>
    public void Dispose() => Directory.Delete(Path, recursive: true);
}

/// <summary>
///     A running daemon for a test: an in-process <see cref="DaemonServer"/> over a fake camera source, on a unique
///     endpoint with its own temporary state folder.
/// </summary>
/// <remarks>
///     <para>
///         Every test builds its own daemon, so tests never touch the daemon of a developer, never collide with each
///         other, and never need hardware. The tool commands under test talk to it through the real client and pipe,
///         exactly as they talk to a daemon in another process.
///     </para>
///     <para>
///         Disposing cancels the server, waits for it to stop (which closes its cameras), and removes the state
///         folder. The server is started on the calling thread up to its first wait, so the lock is held and the pipe
///         exists when <see cref="Start"/> returns.
///     </para>
/// </remarks>
internal sealed class TestDaemon : IDisposable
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
    /// <param name="folder">The temporary folder of the state files, or <see langword="null"/> for a new one.</param>
    /// <param name="endpoint">The endpoint to serve, or <see langword="null"/> for a new unique one in the folder.</param>
    private TestDaemon(FakeCameraSource source, TempFolder? folder, DaemonEndpoint? endpoint)
    {
        Source = source;
        Folder = folder ?? new TempFolder();
        OwnsFolder = folder == null;
        Endpoint = endpoint ?? Folder.NewEndpoint();
        Completion = new DaemonServer(source, Endpoint).RunAsync(_cancel.Token);
    }

    /// <summary>
    ///     Gets the fake cameras the daemon serves.
    /// </summary>
    public FakeCameraSource Source { get; }

    /// <summary>
    ///     Gets the temporary folder of the state files.
    /// </summary>
    public TempFolder Folder { get; }

    /// <summary>
    ///     Gets the unique endpoint of the daemon.
    /// </summary>
    public DaemonEndpoint Endpoint { get; }

    /// <summary>
    ///     Gets a client of the daemon.
    /// </summary>
    public DaemonClient Client => new(Endpoint);

    /// <summary>
    ///     Gets the task of <see cref="DaemonServer.RunAsync"/>.
    /// </summary>
    public Task<DaemonRunOutcome> Completion { get; }

    /// <summary>
    ///     Gets a value that says whether this object created the state folder and so removes it.
    /// </summary>
    private bool OwnsFolder { get; }

    /// <summary>
    ///     Starts a daemon over a fake source.
    /// </summary>
    /// <param name="source">The fake cameras the daemon serves.</param>
    /// <param name="folder">The temporary folder of the state files, or <see langword="null"/> for a new one.</param>
    /// <param name="endpoint">The endpoint to serve, or <see langword="null"/> for a new unique one in the folder.</param>
    /// <returns>The running daemon; the caller disposes it.</returns>
    public static TestDaemon Start(FakeCameraSource source, TempFolder? folder = null, DaemonEndpoint? endpoint = null) =>
        new(source, folder, endpoint);

    /// <summary>
    ///     Waits for the server to stop on its own, for example after a shutdown request.
    /// </summary>
    /// <returns>The outcome of the run.</returns>
    public DaemonRunOutcome WaitForStop() =>
        Completion.WaitAsync(StopPatience, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>
    ///     Stops the server, waits for it, and removes the state folder when this object created it.
    /// </summary>
    public void Dispose()
    {
        _cancel.Cancel();
        try
        {
            Completion.WaitAsync(StopPatience, CancellationToken.None).GetAwaiter().GetResult();
        }
        finally
        {
            _cancel.Dispose();
            if (OwnsFolder)
            {
                Folder.Dispose();
            }
        }
    }
}

/// <summary>
///     A hand-written daemon that answers every request with one fixed line: it holds the lock of an endpoint and
///     listens on its pipe, so that a command can be tested against a daemon that no real one would be, such as one
///     that speaks another protocol version.
/// </summary>
internal sealed class ScriptedDaemon : IDisposable
{
    /// <summary>
    ///     Stops the accept loop.
    /// </summary>
    private readonly CancellationTokenSource _cancel = new();

    /// <summary>
    ///     The open lock file that makes the endpoint look like it has a daemon.
    /// </summary>
    private readonly FileStream _lock;

    /// <summary>
    ///     The accept loop.
    /// </summary>
    private readonly Task _loop;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ScriptedDaemon"/> class and starts listening.
    /// </summary>
    /// <param name="endpoint">The endpoint to hold and listen on.</param>
    /// <param name="answer">The response line to send for every request line.</param>
    /// <param name="received">Receives every request line, so that a test can see what a command sent; may be <see langword="null"/>.</param>
    public ScriptedDaemon(DaemonEndpoint endpoint, string answer, Action<string>? received = null)
    {
        Directory.CreateDirectory(endpoint.StateFolder);
        _lock = new FileStream(endpoint.LockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _loop = Task.Run(() => RunAsync(endpoint, answer, received, _cancel.Token), CancellationToken.None);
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
        _lock.Dispose();
    }

    /// <summary>
    ///     Accepts connections one at a time and answers each request line with the fixed line.
    /// </summary>
    /// <param name="endpoint">The endpoint to listen on.</param>
    /// <param name="answer">The response line.</param>
    /// <param name="received">Receives every request line, or <see langword="null"/>.</param>
    /// <param name="token">Stops the loop.</param>
    /// <returns>A task that completes when the loop ends.</returns>
    private static async Task RunAsync(DaemonEndpoint endpoint, string answer, Action<string>? received, CancellationToken token)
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
                if (line != null)
                {
                    received?.Invoke(line);
                }

                await DaemonProtocol.WriteLineAsync(pipe, answer, token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            {
                // The test ended, or the client left
            }
        }
    }
}
