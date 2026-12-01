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
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="DaemonServer"/> over real pipes in one process: the single daemon per endpoint, the
///     stale endpoint, concurrent clients, clients that misbehave, and the stop. Every test has its own endpoint, so
///     the tests never touch a daemon of a real user.
/// </summary>
public class DaemonServerTests
{
    /// <summary>
    ///     The longest a test waits for something that should happen at once.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that a started server answers a client.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_Started_AnswersPing()
    {
        // Arrange: a running daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: ping it
        var ping = daemon.Client.Ping();

        // Assert: it answers with the protocol version and this process
        Assert.Equal(DaemonProtocol.ProtocolVersion, ping.ProtocolVersion);
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
        Assert.True(daemon.Endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that a server built without a camera source serves the cameras of the machine: it answers clients and
    ///     reports no open camera, without touching any device until a camera is asked for.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_NoSourceGiven_ServesDeviceCamerasAndAnswersStatus()
    {
        // Arrange: a server of the constructor that takes no source, on a unique endpoint
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var cancel = new CancellationTokenSource();
        var server = DaemonServer.CreateForDeviceCameras(endpoint);
        var run = server.RunAsync(cancel.Token);

        try
        {
            // Act: ask for the status, which needs no device
            var status = new DaemonClient(endpoint).GetStatus();

            // Assert: the daemon answers as this process and holds no camera
            Assert.Equal(Environment.ProcessId, status.ProcessId);
            Assert.Empty(status.Cameras);
        }
        finally
        {
            await cancel.CancelAsync();
            await run.WaitAsync(Patience, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    ///     Test that a second server on a live endpoint steps aside and the first keeps answering.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_SecondServerOnLiveEndpoint_ReturnsAlreadyRunningAndFirstStillAnswers()
    {
        // Arrange: a running daemon, and a second server for the same endpoint
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        var second = new DaemonServer(
            TestCameras.StreamingSource(),
            daemon.Endpoint,
            new DaemonServerOptions { LockPatience = TimeSpan.FromMilliseconds(50) });

        // Act: run the second server, and ping the first afterwards
        var outcome = await second.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Patience, TestContext.Current.CancellationToken);
        var ping = daemon.Client.Ping();

        // Assert: the second did nothing, and the first was not displaced
        Assert.Equal(DaemonRunOutcome.AlreadyRunning, outcome);
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
        Assert.False(daemon.Completion.IsCompleted);
    }

    /// <summary>
    ///     Test that a server starts over leftovers of a crashed daemon: a lock file that nobody holds and, on Unix, a
    ///     socket file.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_LeftoverLockAndSocketFiles_StartsAndAnswers()
    {
        // Arrange: an endpoint with a stale lock file and a stale socket file
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        await File.WriteAllTextAsync(endpoint.LockFilePath, "stale", TestContext.Current.CancellationToken);
        var socket = endpoint.SocketFilePath;
        if (socket != null)
        {
            await File.WriteAllTextAsync(socket, "stale", TestContext.Current.CancellationToken);
        }

        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint);
        using var cancel = new CancellationTokenSource();
        var run = server.RunAsync(cancel.Token);

        try
        {
            // Act: ask the new daemon
            var ping = new DaemonClient(endpoint).Ping();

            // Assert: it started although the leftovers were there
            Assert.Equal(Environment.ProcessId, ping.ProcessId);
        }
        finally
        {
            await cancel.CancelAsync();
            await run.WaitAsync(Patience, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    ///     Test that many clients at once all get their answers, that the opens of two cameras overlap (so one slow
    ///     request never delays a request for another camera), and that each camera is opened exactly once.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_ManyConcurrentClients_AllSucceedWithOverlappingOpens()
    {
        // Arrange: a daemon with two cameras whose opens each wait for the other camera's open, so that they can only
        // both finish when the server runs them at the same time; and 32 pings and 8 snaps that start together
        var source = TestCameras.TwoCameraStreamingSource();
        var opens = new ConcurrentDictionary<string, int>();
        using var barrier = new Barrier(2);
        var overlaps = new ConcurrentBag<bool>();
        source.OpeningHook = camera =>
        {
            opens.AddOrUpdate(camera.Id, 1, (_, count) => count + 1);
            overlaps.Add(barrier.SignalAndWait(Patience));
        };
        await using var daemon = TestDaemon.Start(source);
        using var folder = new TempDirectory();
        using var start = new ManualResetEventSlim(false);
        var calls = new List<Task<bool>>();
        for (var index = 0; index < 32; index++)
        {
            calls.Add(OnOwnThread(() =>
            {
                start.Wait(Patience);
                return daemon.Client.Ping().ProcessId == Environment.ProcessId;
            }));
        }

        for (var index = 0; index < 8; index++)
        {
            var path = folder.File($"snap{index}.png");
            var camera = index % 2 == 0 ? "Fake:a" : "Fake:b";
            calls.Add(OnOwnThread(() =>
            {
                start.Wait(Patience);
                var result = daemon.Client.Snap(new SnapRequest(camera, path) { Options = TestCameras.QuickOptions() });
                return result.Outputs[0].Width == 64 && File.Exists(path);
            }));
        }

        // Act: release them all
        start.Set();
        var results = await Task.WhenAll(calls).WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: every call succeeded, the two opens were in progress together, and each camera was opened once
        Assert.All(results, result => Assert.True(result));
        Assert.Equal(2, overlaps.Count);
        Assert.All(overlaps, overlapped => Assert.True(overlapped));
        Assert.Equal(2, opens.Count);
        Assert.All(opens.Values, count => Assert.Equal(1, count));
        Assert.Equal(2, daemon.Source.Devices.Count);
    }

    /// <summary>
    ///     Test that a client that connects and sends nothing is dropped after the request timeout, and the server
    ///     goes on.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_SilentClient_DroppedAfterTimeoutAndServerKeepsRunning()
    {
        // Arrange: a daemon with a short request timeout, and a client that connects and says nothing
        await using var daemon = TestDaemon.Start(
            TestCameras.StreamingSource(),
            new DaemonServerOptions { RequestTimeout = TimeSpan.FromMilliseconds(300) });
        await using var silent = await ConnectRawAsync(daemon.Endpoint);

        // Act: wait for the server to drop it (the read ends with the end of the stream)
        using var timeout = new CancellationTokenSource(Patience);
        var line = await DaemonProtocol.ReadLineAsync(silent, timeout.Token);

        // Assert: nothing came back, and the daemon still answers
        Assert.Null(line);
        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
    }

    /// <summary>
    ///     Test that a client that sends garbage gets an invalid-request error and the server goes on.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_GarbageClient_GetsInvalidRequestAndServerKeepsRunning()
    {
        // Arrange: a running daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: send text that is not a request, and a request with no command
        var garbage = await RawPipe.ExchangeAsync(daemon.Endpoint, "this is not json");
        var noCommand = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":3}");

        // Assert: both are answered with an invalid-request error, and the daemon still answers
        Assert.Equal(DaemonErrorKind.InvalidRequest, DaemonProtocol.ParseResponse(garbage!).Error!.ErrorKind);
        Assert.Equal(DaemonErrorKind.InvalidRequest, DaemonProtocol.ParseResponse(noCommand!).Error!.ErrorKind);
        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
    }

    /// <summary>
    ///     Test that a request that is longer than the limit is rejected, and the server goes on.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_OversizeRequest_RejectedAndServerKeepsRunning()
    {
        // Arrange: a running daemon and a connection that sends 100 KiB in one line
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        await using var client = await ConnectRawAsync(daemon.Endpoint);
        using var timeout = new CancellationTokenSource(Patience);
        var payload = new byte[(100 * 1024) + 1];
        Array.Fill(payload, (byte)'a');
        payload[^1] = (byte)'\n';

        // Act: send it and read the answer
        await client.WriteAsync(payload, timeout.Token);
        await client.FlushAsync(timeout.Token);
        var answer = await DaemonProtocol.ReadLineAsync(client, timeout.Token);

        // Assert: an invalid-request error that names the limit, and the daemon still answers
        var response = DaemonProtocol.ParseResponse(answer!);
        Assert.Equal(DaemonErrorKind.InvalidRequest, response.Error!.ErrorKind);
        Assert.Contains("limit", response.Error.Message, StringComparison.Ordinal);
        Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
    }

    /// <summary>
    ///     Test that a client that leaves in the middle of its request does not disturb the server.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_ClientLeavesMidRequest_ServerKeepsRunning()
    {
        // Arrange: a running daemon, and a client that sends half a request and disconnects
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        await using (var leaving = await ConnectRawAsync(daemon.Endpoint))
        {
            await leaving.WriteAsync("{\"v\":3,\"cmd\":\"sn"u8.ToArray(), TestContext.Current.CancellationToken);
            await leaving.FlushAsync(TestContext.Current.CancellationToken);
        }

        // Act: ask the daemon afterwards
        var ping = daemon.Client.Ping();

        // Assert: it still answers
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
    }

    /// <summary>
    ///     Test that a shutdown request is answered, then the server stops, closes its cameras, and frees the endpoint.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_ShutdownRequest_AnswersThenStopsAndFreesEndpoint()
    {
        // Arrange: a daemon with an open camera
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: ask it to shut down, and wait for it to stop
        var closed = daemon.Client.Shutdown();
        var outcome = await daemon.WaitForStopAsync();

        // Assert: the answer arrived, the camera is closed, the lock is free, and nobody answers any more
        Assert.Single(closed.Closed);
        Assert.Equal(DaemonRunOutcome.Stopped, outcome);
        Assert.True(daemon.Source.LastDevice.IsDisposed);
        Assert.False(daemon.Endpoint.IsDaemonLockHeld());
        Assert.Throws<DaemonNotRunningException>(() => daemon.Client.Ping());
    }

    /// <summary>
    ///     Test that the endpoint can be served again after the server stopped.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_AfterShutdown_NewServerCanStartOnSameEndpoint()
    {
        // Arrange: a daemon that was shut down
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        daemon.Client.Shutdown();
        await daemon.WaitForStopAsync();
        var again = new DaemonServer(TestCameras.StreamingSource(), daemon.Endpoint);
        using var cancel = new CancellationTokenSource();

        // Act: start a new server on the same endpoint
        var run = again.RunAsync(cancel.Token);
        var ping = daemon.Client.Ping();
        await cancel.CancelAsync();
        var outcome = await run.WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: it answered and stopped normally
        Assert.Equal(Environment.ProcessId, ping.ProcessId);
        Assert.Equal(DaemonRunOutcome.Stopped, outcome);
    }

    /// <summary>
    ///     Test that canceling the token stops the server gracefully and closes its cameras.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_Canceled_StopsAndClosesCameras()
    {
        // Arrange: a daemon with an open camera
        var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: dispose, which cancels and waits
        var source = daemon.Source;
        var endpoint = daemon.Endpoint;
        var completion = daemon.Completion;
        await daemon.DisposeAsync();

        // Assert: it stopped normally, the camera is closed, and the lock is free
        Assert.Equal(DaemonRunOutcome.Stopped, await completion);
        Assert.True(source.LastDevice.IsDisposed);
        Assert.False(endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that a failure to create the next pipe is logged and retried, and that the server answers afterwards.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_PipeCreationFailsThenRecovers_KeepsServing()
    {
        // Arrange: a pipe factory that fails twice, in the two ways the runtime can fail, and then creates the real pipe
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var calls = 0;
        var log = new ConcurrentQueue<string>();
        var options = new DaemonServerOptions
        {
            AcceptRetryDelay = TimeSpan.FromMilliseconds(1),
            PipeFactory = name => Interlocked.Increment(ref calls) switch
            {
                1 => throw new IOException("no pipe today"),
                2 => throw new UnauthorizedAccessException("pipe denied today"),
                _ => new NamedPipeServerStream(
                    name,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    DaemonServer.ServerPipeOptions)
            }
        };
        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint, options, log.Enqueue);
        using var cancel = new CancellationTokenSource();
        var run = server.RunAsync(cancel.Token);

        try
        {
            // Act: ping the daemon, which only answers once the third creation succeeded
            var ping = new DaemonClient(endpoint).Ping();

            // Assert: it answers, and each failure was logged
            Assert.Equal(Environment.ProcessId, ping.ProcessId);
            Assert.Contains(log, line => line.Contains("no pipe today"));
            Assert.Contains(log, line => line.Contains("pipe denied today"));
        }
        finally
        {
            await cancel.CancelAsync();
            Assert.Equal(DaemonRunOutcome.Stopped, await run.WaitAsync(Patience, CancellationToken.None));
        }
    }

    /// <summary>
    ///     Test that a failure that never goes away is retried a bounded number of times and then ends the run with an
    ///     I/O failure, with the endpoint released.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_PipeCreationAlwaysFails_BacksOffThenEndsWithIOException()
    {
        // Arrange: a pipe factory that always fails, with a pause so short that the test is quick
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var calls = 0;
        var options = new DaemonServerOptions
        {
            AcceptRetryDelay = TimeSpan.FromTicks(10),
            PipeFactory = _ =>
            {
                Interlocked.Increment(ref calls);
                throw new UnauthorizedAccessException("pipe denied always");
            }
        };
        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint, options);

        // Act: run the server until it gives up
        var failure = await Assert.ThrowsAsync<IOException>(() => server.RunAsync(TestContext.Current.CancellationToken));

        // Assert: it tried a bounded number of times, names the reason, and freed the endpoint
        Assert.Equal(DaemonServer.MaxAcceptFailures, calls);
        Assert.Contains("pipe denied always", failure.Message);
        Assert.IsType<UnauthorizedAccessException>(failure.InnerException);
        Assert.False(endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that an access failure while accepting a client is retried like any accept failure, and that the server
    ///     answers afterwards.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_AcceptDeniedThenRecovers_KeepsServing()
    {
        // Arrange: a wait for the client that is denied twice (as the runtime can do) and then waits for real
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var calls = 0;
        using var thirdWait = new ManualResetEventSlim(false);
        var log = new ConcurrentQueue<string>();
        var options = new DaemonServerOptions
        {
            AcceptRetryDelay = TimeSpan.FromMilliseconds(1),
            ConnectionWaiter = (pipe, token) =>
            {
                if (Interlocked.Increment(ref calls) <= 2)
                {
                    throw new UnauthorizedAccessException("accept denied today");
                }

                thirdWait.Set();
                return pipe.WaitForConnectionAsync(token);
            }
        };
        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint, options, log.Enqueue);
        using var cancel = new CancellationTokenSource();
        var run = server.RunAsync(cancel.Token);

        try
        {
            // Act: wait until the third wait is on a live pipe (a client that connected to a pipe that is about to be
            // disposed after a denial would fail for a reason that is not under test), then ping the daemon
            Assert.True(thirdWait.Wait(Patience, TestContext.Current.CancellationToken));
            var ping = new DaemonClient(endpoint).Ping();

            // Assert: it answers, the denial was logged, and the daemon did not end
            Assert.Equal(Environment.ProcessId, ping.ProcessId);
            Assert.Contains(log, line => line.Contains("accept denied today"));
            Assert.False(run.IsCompleted);
        }
        finally
        {
            await cancel.CancelAsync();
            Assert.Equal(DaemonRunOutcome.Stopped, await run.WaitAsync(Patience, CancellationToken.None));
        }
    }

    /// <summary>
    ///     Test that an accept failure that never goes away ends the run with an I/O failure after the bounded number of
    ///     attempts, with the endpoint released.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_AcceptAlwaysDenied_BacksOffThenEndsWithIOException()
    {
        // Arrange: a wait for the client that is always denied, with a pause so short that the test is quick
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var calls = 0;
        var options = new DaemonServerOptions
        {
            AcceptRetryDelay = TimeSpan.FromTicks(10),
            ConnectionWaiter = (_, _) =>
            {
                Interlocked.Increment(ref calls);
                throw new UnauthorizedAccessException("accept denied always");
            }
        };
        var server = new DaemonServer(TestCameras.StreamingSource(), endpoint, options);

        // Act: run the server until it gives up
        var failure = await Assert.ThrowsAsync<IOException>(() => server.RunAsync(TestContext.Current.CancellationToken));

        // Assert: it tried a bounded number of times, names the reason, and freed the endpoint
        Assert.Equal(DaemonServer.MaxAcceptFailures, calls);
        Assert.Contains("accept denied always", failure.Message);
        Assert.IsType<UnauthorizedAccessException>(failure.InnerException);
        Assert.False(endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that the constructor rejects timing limits that are infinite, negative, or (where zero would mean no
    ///     time at all) zero, so that the daemon never waits without a bound.
    /// </summary>
    [Theory]
    [InlineData(-1, 5000, 250)]
    [InlineData(0, 5000, 250)]
    [InlineData(10000, -1, 250)]
    [InlineData(10000, 0, 250)]
    [InlineData(10000, 5000, -1)]
    [InlineData(10000, 5000, -5)]
    public void DaemonServer_Constructor_UnboundedOrNonPositiveTimeout_ThrowsArgumentOutOfRangeException(
        int requestMilliseconds,
        int drainMilliseconds,
        int lockPatienceMilliseconds)
    {
        // Arrange: options with one invalid limit; -1 is Timeout.Infinite
        var options = new DaemonServerOptions
        {
            RequestTimeout = TimeSpan.FromMilliseconds(requestMilliseconds),
            DrainTimeout = TimeSpan.FromMilliseconds(drainMilliseconds),
            LockPatience = TimeSpan.FromMilliseconds(lockPatienceMilliseconds)
        };

        // Act / Assert: the server refuses to be built with them
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DaemonServer(TestCameras.StreamingSource(), options: options));
    }

    /// <summary>
    ///     Test that the infinite timeout and a timeout beyond what the operating system can wait for are rejected.
    /// </summary>
    [Fact]
    public void DaemonServer_Constructor_InfiniteAndHugeTimeouts_ThrowArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: Timeout.InfiniteTimeSpan and a timeout above the largest wait are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaemonServer(
            TestCameras.StreamingSource(), options: new DaemonServerOptions { RequestTimeout = Timeout.InfiniteTimeSpan }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaemonServer(
            TestCameras.StreamingSource(), options: new DaemonServerOptions { DrainTimeout = TimeSpan.FromDays(60) }));
    }

    /// <summary>
    ///     Test that a lock patience of zero (try once, do not wait) is accepted.
    /// </summary>
    [Fact]
    public void DaemonServer_Constructor_ZeroLockPatience_IsAccepted()
    {
        // Arrange / Act: a server that does not wait for a held lock
        var server = new DaemonServer(
            TestCameras.StreamingSource(), options: new DaemonServerOptions { LockPatience = TimeSpan.Zero });

        // Assert: it was built
        Assert.NotNull(server);
    }

    /// <summary>
    ///     Test that a server can be run only once.
    /// </summary>
    [Fact]
    public async Task DaemonServer_RunAsync_CalledTwice_ThrowsInvalidOperationException()
    {
        // Arrange: a server that has run
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act / Assert: the second run is refused
        await Assert.ThrowsAsync<InvalidOperationException>(() => daemon.Server.RunAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Test that the pipe of the server and the pipe of the client are restricted to the current user.
    /// </summary>
    [Fact]
    public void DaemonServer_PipeOptions_ServerAndClient_AreCurrentUserOnly()
    {
        // Arrange / Act / Assert: both ends ask for the restriction, so a pipe of another user is never used
        Assert.True(DaemonServer.ServerPipeOptions.HasFlag(PipeOptions.CurrentUserOnly));
        Assert.True(DaemonClient.ClientPipeOptions.HasFlag(PipeOptions.CurrentUserOnly));
    }

    /// <summary>
    ///     Test that the constructor rejects a null source.
    /// </summary>
    [Fact]
    public void DaemonServer_Constructor_NullSource_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: a daemon needs cameras
        Assert.Throws<ArgumentNullException>(() => new DaemonServer(null!));
    }

    /// <summary>
    ///     Runs a function on a thread of its own, so that many blocking client calls never starve the thread pool
    ///     that the server needs.
    /// </summary>
    /// <param name="work">The function.</param>
    /// <returns>A task with the result of the function.</returns>
    private static Task<bool> OnOwnThread(Func<bool> work) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>
    ///     Connects a raw client to the daemon.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    /// <returns>The connected pipe; the caller disposes it.</returns>
    private static async Task<NamedPipeClientStream> ConnectRawAsync(DaemonEndpoint endpoint)
    {
        var pipe = new NamedPipeClientStream(
            ".",
            endpoint.PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var timeout = new CancellationTokenSource(Patience);
        await pipe.ConnectAsync(timeout.Token);
        return pipe;
    }
}
