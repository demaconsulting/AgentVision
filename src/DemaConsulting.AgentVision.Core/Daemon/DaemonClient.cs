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

using System.Globalization;
using System.IO.Pipes;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     The time limits of a <see cref="DaemonClient"/>.
/// </summary>
/// <remarks>
///     The limits exist so that a client never hangs: a daemon that does not accept or does not answer is reported
///     after a bounded time. The long response limit covers the commands that can open a camera, which takes
///     several seconds.
/// </remarks>
public sealed record DaemonClientOptions
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonClientOptions"/> class with the default time limits.
    /// </summary>
    /// <remarks>
    ///     Set only the limits to change with an object initializer; every limit has a default.
    /// </remarks>
    public DaemonClientOptions()
    {
        // The defaults are set on the properties.
    }

    /// <summary>
    ///     Gets how long to wait for the daemon to accept the connection. The default is 5 seconds.
    /// </summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     Gets how long to wait for the answer to <c>ping</c> and <c>status</c>. The default is 10 seconds.
    /// </summary>
    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Gets how long to wait for the answer to the commands that can open or close cameras (<c>open</c>,
    ///     <c>close</c>, <c>snap</c>, and <c>shutdown</c>). The default is 120 seconds, because opening a camera
    ///     takes several seconds and can take much longer when the device is slow.
    /// </summary>
    public TimeSpan LongResponseTimeout { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>
    ///     Gets limits for asking whether a daemon answers: a short connect and a short answer, because a
    ///     stale pipe or socket makes a connect wait for the whole connect timeout.
    /// </summary>
    public static DaemonClientOptions Probe { get; } = new()
    {
        ConnectTimeout = TimeSpan.FromSeconds(1),
        ResponseTimeout = TimeSpan.FromSeconds(2)
    };

    /// <summary>
    ///     Checks that every limit is a finite, positive time that the operating system can wait for.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a limit is zero, negative, infinite, or longer than <see cref="int.MaxValue"/> milliseconds.
    /// </exception>
    internal void Validate()
    {
        RequireBounded(ConnectTimeout, nameof(ConnectTimeout));
        RequireBounded(ResponseTimeout, nameof(ResponseTimeout));
        RequireBounded(LongResponseTimeout, nameof(LongResponseTimeout));
    }

    /// <summary>
    ///     Checks that one limit is bounded.
    /// </summary>
    /// <param name="value">The limit.</param>
    /// <param name="name">The name of the option, for the message.</param>
    private static void RequireBounded(TimeSpan value, string name)
    {
        if (value <= TimeSpan.Zero || value.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                name,
                value,
                $"{name} must be a finite time greater than zero (and at most {int.MaxValue} milliseconds); a client must never wait without a bound.");
        }
    }
}

/// <summary>
///     Talks to the daemon: connects to its per-user pipe, sends one request, and returns the typed answer.
/// </summary>
/// <remarks>
///     <para>
///         The client turns the protocol into method calls so that every consumer, such as a program or an agent
///         host,
///         gets the same behavior: a connection that is attempted only when the lock file shows a daemon (so a
///         missing daemon is reported at once and a stale pipe is never waited for), bounded waits for the
///         connection and the answer, a check of the protocol version, and failures reported as documented
///         exceptions that carry a message for a person.
///     </para>
///     <para>
///         Every call opens its own connection, so one client can be used from any number of threads at once. The
///         calls block the calling thread until the daemon answers or a limit passes; they use no synchronization
///         context.
///     </para>
/// </remarks>
public sealed class DaemonClient
{
    /// <summary>
    ///     The version of the daemon protocol that this client speaks.
    /// </summary>
    /// <remarks>
    ///     A client and a daemon of different versions refuse each other, except for <see cref="Ping"/> and
    ///     <see cref="Shutdown"/>, which work across versions. Compare this value with
    ///     <see cref="DaemonPingResult.ProtocolVersion"/> to explain a mismatch to a person: the daemon of the other
    ///     version has to be stopped and started again.
    /// </remarks>
    public const int ProtocolVersion = DaemonProtocol.ProtocolVersion;

    /// <summary>
    ///     The pipe options of the client: asynchronous I/O, and only a server of the current user is accepted. The
    ///     server uses the same restriction, which is checked on both ends.
    /// </summary>
    internal const PipeOptions ClientPipeOptions = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    /// <summary>
    ///     The endpoint of the daemon.
    /// </summary>
    private readonly DaemonEndpoint _endpoint;

    /// <summary>
    ///     The time limits.
    /// </summary>
    private readonly DaemonClientOptions _options;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonClient"/> class.
    /// </summary>
    /// <param name="endpoint">The endpoint of the daemon, or <see langword="null"/> for <see cref="DaemonEndpoint.Default"/>.</param>
    /// <param name="options">The time limits, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentException">Thrown when the default endpoint is used and the instance environment variable is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a limit of <paramref name="options"/> is zero, negative, infinite, or longer than
    ///     <see cref="int.MaxValue"/> milliseconds.
    /// </exception>
    /// <remarks>
    ///     The constructor does not connect; the first call does.
    /// </remarks>
    public DaemonClient(DaemonEndpoint? endpoint = null, DaemonClientOptions? options = null)
    {
        _endpoint = endpoint ?? DaemonEndpoint.Default;
        _options = options ?? new DaemonClientOptions();
        _options.Validate();
    }

    /// <summary>
    ///     Asks whether a daemon answers, and who it is.
    /// </summary>
    /// <returns>The protocol version, process id, and start time of the daemon.</returns>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <remarks>
    ///     Ping works across protocol versions: a daemon of another version answers, and the caller can read the
    ///     version from the result.
    /// </remarks>
    public DaemonPingResult Ping()
    {
        var response = Send(new DaemonRequest { Command = DaemonProtocol.PingCommand }, _options.ResponseTimeout);

        // A daemon of another version may answer in a form that this client cannot read; its version is still known
        if (response.Ping == null && response.Version != DaemonProtocol.ProtocolVersion)
        {
            return new DaemonPingResult(response.Version, 0, DateTimeOffset.MinValue);
        }

        return response.Ping ?? throw MissingPayload(DaemonProtocol.PingCommand);
    }

    /// <summary>
    ///     Gets the daemon and every camera that it holds open.
    /// </summary>
    /// <returns>The status.</returns>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the daemon speaks another protocol version.</exception>
    public DaemonStatusResult GetStatus()
    {
        var response = Send(new DaemonRequest { Command = DaemonProtocol.StatusCommand }, _options.ResponseTimeout);
        return response.Status ?? throw MissingPayload(DaemonProtocol.StatusCommand);
    }

    /// <summary>
    ///     Opens a camera in the daemon and waits until it delivers its first frame, so that the next snap is
    ///     immediate.
    /// </summary>
    /// <param name="camera">The index, identifier, or name of the camera.</param>
    /// <param name="options">The format request and warm-up; only the size, the frame rate, and the warm-up are sent. Ignored when the camera is already open.</param>
    /// <returns>The camera and whether it was already open.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is null.</exception>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonRequestException">Thrown when the daemon cannot open the camera; the daemon keeps running.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the daemon speaks another protocol version.</exception>
    public DaemonOpenResult Open(string camera, CameraOpenOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(camera);
        var response = Send(
            WithOptions(new DaemonRequest { Command = DaemonProtocol.OpenCommand, Camera = camera }, options),
            _options.LongResponseTimeout);
        return response.Open ?? throw MissingPayload(DaemonProtocol.OpenCommand);
    }

    /// <summary>
    ///     Closes one open camera in the daemon.
    /// </summary>
    /// <param name="camera">The index, identifier, or name of the camera.</param>
    /// <returns>The camera that was closed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is null.</exception>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonRequestException">Thrown when no such camera is open; the daemon keeps running.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the daemon speaks another protocol version.</exception>
    public DaemonCloseResult Close(string camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        var response = Send(
            new DaemonRequest { Command = DaemonProtocol.CloseCommand, Camera = camera },
            _options.LongResponseTimeout);
        return response.Close ?? throw MissingPayload(DaemonProtocol.CloseCommand);
    }

    /// <summary>
    ///     Closes every open camera in the daemon.
    /// </summary>
    /// <returns>The cameras that were closed; empty when none was open, which is not an error.</returns>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the daemon speaks another protocol version.</exception>
    public DaemonCloseResult CloseAll()
    {
        var response = Send(
            new DaemonRequest { Command = DaemonProtocol.CloseCommand, All = true },
            _options.LongResponseTimeout);
        return response.Close ?? throw MissingPayload(DaemonProtocol.CloseCommand);
    }

    /// <summary>
    ///     Saves one picture of a camera through the daemon.
    /// </summary>
    /// <param name="request">What to capture and where to save it; the output path must be absolute.</param>
    /// <returns>The file that was written, its size, and the camera.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the request or one of its values is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the output path is empty or not absolute.</exception>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonRequestException">
    ///     Thrown when the daemon cannot take the picture (unknown camera, camera that cannot be opened or delivers no
    ///     frame, invalid crop or options, file that cannot be written); the daemon keeps running.
    /// </exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the daemon speaks another protocol version.</exception>
    /// <remarks>
    ///     The path must be absolute because the daemon runs in another working directory than the caller; a caller
    ///     with a relative path resolves it against its own directory first. The file is written by the daemon, with
    ///     the rights of the same user. A camera that is not open is opened and stays open. The capture options of the
    ///     request apply only to a camera that is opened by this call; when the camera is already open in another
    ///     format, the picture is taken anyway and <see cref="SnapResult.RequestedFormat"/> names the format that
    ///     the request would have selected. With the camera <c>all</c> the daemon composes the cameras that are open
    ///     in it into one picture and reports a <see cref="DaemonErrorKind.NoCameraOpen"/> failure when there is none.
    /// </remarks>
    public SnapResult Snap(SnapRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Camera);
        ArgumentNullException.ThrowIfNull(request.Outputs);
        ArgumentNullException.ThrowIfNull(request.Options);
        if (request.Outputs.Count == 0)
        {
            throw new ArgumentException("Give at least one output file.", nameof(request));
        }

        foreach (var output in request.Outputs)
        {
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(output.Path);
            if (string.IsNullOrWhiteSpace(output.Path) || !Path.IsPathFullyQualified(output.Path))
            {
                throw new ArgumentException(
                    $"The output path '{output.Path}' must be an absolute path, because the daemon runs in another directory.",
                    nameof(request));
            }
        }

        var daemonRequest = WithOptions(
            new DaemonRequest
            {
                Command = DaemonProtocol.SnapCommand,
                Camera = request.Camera,
                Outputs = request.Outputs
                    .Select(output => WithOutput(new DaemonOutputRequest { Path = output.Path }, output.Options ?? ImageOutputOptions.None))
                    .ToList()
            },
            request.Options);
        var response = Send(daemonRequest, _options.LongResponseTimeout);
        return response.Snap ?? throw MissingPayload(DaemonProtocol.SnapCommand);
    }

    /// <summary>
    ///     Asks the daemon to close every camera and stop.
    /// </summary>
    /// <returns>The cameras that were closed.</returns>
    /// <exception cref="DaemonNotRunningException">Thrown when no daemon runs for the endpoint.</exception>
    /// <exception cref="DaemonException">Thrown when the daemon does not accept the connection or does not answer in time.</exception>
    /// <remarks>
    ///     Shutdown works across protocol versions, so a daemon of another version can always be stopped. The call
    ///     returns when the daemon has answered; the process ends a moment later, which a caller can detect with
    ///     <see cref="DaemonEndpoint.IsDaemonLockHeld"/>.
    /// </remarks>
    public DaemonCloseResult Shutdown()
    {
        var response = Send(new DaemonRequest { Command = DaemonProtocol.ShutdownCommand }, _options.LongResponseTimeout);

        // A daemon of another version may have a payload that this client cannot read; the answer is still a success
        return response.Close ?? new DaemonCloseResult([]);
    }

    /// <summary>
    ///     Adds the open options of a caller to a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="options">The options, or <see langword="null"/> for none.</param>
    /// <returns>The request with the size, frame rate, and warm-up of the options.</returns>
    /// <remarks>
    ///     Only the options that the protocol carries are sent; the timeouts of the daemon's sessions are the
    ///     daemon's own. The options are validated by the daemon, which reports an invalid one as a failed request.
    ///     The warm-up travels as whole milliseconds, rounded up, so that a positive warm-up never silently becomes
    ///     zero (the precision of the protocol is one millisecond).
    /// </remarks>
    private static DaemonRequest WithOptions(DaemonRequest request, CameraOpenOptions? options)
    {
        if (options == null)
        {
            return request;
        }

        return request with
        {
            CaptureWidth = options.Width,
            CaptureHeight = options.Height,
            FramesPerSecond = options.FramesPerSecond,
            WarmUpMilliseconds = (int)Math.Min(int.MaxValue, Math.Ceiling(options.WarmUp.TotalMilliseconds))
        };
    }

    /// <summary>
    ///     Adds the output options of a snap to a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="output">The output options: region, scale, and grid.</param>
    /// <returns>
    ///     The request with the region as <c>crop</c>, <c>region</c>, or <c>cells</c> (whichever way it was named), the
    ///     scale as <c>maxSize</c> or <c>scale</c>, and the grid as <c>grid</c> and, when it is not the default,
    ///     <c>gridSize</c>.
    /// </returns>
    /// <remarks>
    ///     The grid size is sent when it differs from the default and a grid is drawn or cells are named, so that the
    ///     daemon names cells with the grid that the caller chose; a grid size that nothing uses is left out, because
    ///     the daemon refuses it (an in-process caller ignores it). The
    ///     values are validated by the daemon with the same factories, which reports an invalid one as a failed
    ///     request.
    /// </remarks>
    private static DaemonOutputRequest WithOutput(DaemonOutputRequest request, ImageOutputOptions output)
    {
        // The daemon refuses a grid size that nothing uses, so it is sent only when a grid is drawn or cells name it
        var gridUsed = output.ShowGrid || (output.Region is { } named && named.TryGetCells(out _));
        var result = request with
        {
            Grid = output.ShowGrid ? true : null,
            GridSize = gridUsed && output.Grid != ImageGrid.Default ? output.Grid.ToString() : null
        };
        if (output.Region is { } region)
        {
            if (region.TryGetPixels(out var pixels))
            {
                result = result with { Crop = pixels };
            }
            else if (region.TryGetFractions(out var fractions))
            {
                result = result with
                {
                    Region = new DaemonFractionRegion(fractions.X, fractions.Y, fractions.Width, fractions.Height)
                };
            }
            else if (region.TryGetCells(out var cells))
            {
                result = result with { Cells = cells.ToString() };
            }
        }

        if (output.Scale is { } scale)
        {
            if (scale.TryGetMaxSize(out var maxSize))
            {
                result = result with { MaxSize = maxSize };
            }
            else if (scale.TryGetFactor(out var factor))
            {
                result = result with { Scale = factor };
            }
        }

        return result;
    }

    /// <summary>
    ///     Builds the failure for an answer that lacks the payload of its command.
    /// </summary>
    /// <param name="command">The command that was sent.</param>
    /// <returns>The exception.</returns>
    private static DaemonProtocolException MissingPayload(string command) =>
        new($"The daemon answered '{command}' without the expected result. Run 'agentvision stop' and then 'agentvision start'.");

    /// <summary>
    ///     Sends one request and returns the successful response, or throws the failure.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="responseTimeout">How long to wait for the answer.</param>
    /// <returns>The response, which has <see cref="DaemonResponse.Ok"/> set.</returns>
    /// <exception cref="DaemonNotRunningException">Thrown when the lock file shows no daemon.</exception>
    /// <exception cref="DaemonException">Thrown when connecting or reading fails or times out.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the answer cannot be understood or has another version.</exception>
    /// <exception cref="DaemonRequestException">Thrown when the daemon reports a failure.</exception>
    /// <remarks>
    ///     The connect blocks the calling thread itself. <c>NamedPipeClientStream.ConnectAsync</c> is no real
    ///     asynchronous operation on Windows: it runs the blocking connect on a thread-pool thread. Many clients that
    ///     connect at once (agents calling concurrently, or a host that uses the client from many tasks) would
    ///     then occupy the pool for up to the connect timeout, and a process that also hosts the daemon would starve the
    ///     accept loop that they wait for.
    /// </remarks>
    private DaemonResponse Send(DaemonRequest request, TimeSpan responseTimeout)
    {
        // Step 1: without a lock holder there is no daemon, and a leftover pipe must not be waited for
        if (!_endpoint.IsDaemonLockHeld())
        {
            throw new DaemonNotRunningException(
                "The AgentVision daemon is not running. Start it with 'agentvision start'.");
        }

        // Step 2: connect within the limit
        using var pipe = new NamedPipeClientStream(".", _endpoint.PipeName, PipeDirection.InOut, ClientPipeOptions);
        try
        {
            pipe.Connect((int)Math.Min(int.MaxValue, Math.Ceiling(_options.ConnectTimeout.TotalMilliseconds)));
        }
        catch (TimeoutException exception)
        {
            throw new DaemonException(
                $"The AgentVision daemon did not accept the connection within {Seconds(_options.ConnectTimeout)} seconds. " +
                "It may be starting or stuck; try again, or run 'agentvision stop' and then 'agentvision start'.",
                exception);
        }
        catch (IOException exception)
        {
            throw new DaemonException($"The AgentVision daemon could not be reached: {exception.Message}", exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            // The pipe exists but its access control refuses this user (the daemon of another user)
            throw new DaemonException(
                "The AgentVision daemon refused the connection: its pipe belongs to another user or is not accessible " +
                $"to this one ({exception.Message}). Stop that daemon, or run both as the same user.",
                exception);
        }

        // Step 3: one line out, one line in, both within the limit
        string? line;
        try
        {
            line = ExchangeAsync(pipe, request, responseTimeout).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException exception)
        {
            throw new DaemonException(
                $"The AgentVision daemon did not answer within {Seconds(responseTimeout)} seconds. " +
                "It may be stuck; run 'agentvision stop' and then 'agentvision start'.",
                exception);
        }
        catch (IOException exception)
        {
            throw new DaemonException(
                $"The connection to the AgentVision daemon broke before it answered: {exception.Message}", exception);
        }

        // Step 4: understand the answer
        return Interpret(request, line);
    }

    /// <summary>
    ///     Writes the request line to a connected pipe and reads the response line.
    /// </summary>
    /// <param name="pipe">The connected pipe.</param>
    /// <param name="request">The request.</param>
    /// <param name="responseTimeout">How long the write and the read may take together.</param>
    /// <returns>The response line, or <see langword="null"/> when the daemon closed the connection without one.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the timeout passes.</exception>
    /// <exception cref="IOException">Thrown when the connection breaks.</exception>
    private static async Task<string?> ExchangeAsync(NamedPipeClientStream pipe, DaemonRequest request, TimeSpan responseTimeout)
    {
        using var timeout = new CancellationTokenSource(responseTimeout);
        await DaemonProtocol.WriteLineAsync(pipe, DaemonProtocol.Serialize(request), timeout.Token).ConfigureAwait(false);
        return await DaemonProtocol.ReadLineAsync(pipe, timeout.Token).ConfigureAwait(false);
    }

    /// <summary>
    ///     Checks a response line and turns a failure into its exception.
    /// </summary>
    /// <param name="request">The request that was sent.</param>
    /// <param name="line">The response line, or <see langword="null"/> when the daemon closed the connection without one.</param>
    /// <returns>The successful response.</returns>
    /// <exception cref="DaemonException">Thrown when the daemon closed the connection without an answer.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the answer cannot be understood or has another version.</exception>
    /// <exception cref="DaemonRequestException">Thrown when the daemon reports a failure.</exception>
    private static DaemonResponse Interpret(DaemonRequest request, string? line)
    {
        if (line == null)
        {
            throw new DaemonException(
                "The AgentVision daemon closed the connection without an answer. Try again; if it keeps happening, " +
                "run 'agentvision stop' and then 'agentvision start'.");
        }

        // The frozen envelope tells the version of any daemon, even when its payload cannot be read, so a
        // mismatch is reported as a mismatch and not as an unreadable payload
        var exempt = DaemonProtocol.IsVersionExempt(request.Command);
        if (DaemonProtocol.TryReadEnvelope(line, out var envelopeVersion, out var envelopeOk)
            && envelopeVersion != DaemonProtocol.ProtocolVersion)
        {
            if (!exempt)
            {
                throw VersionMismatch(envelopeVersion);
            }

            // A daemon of another version still answers ping and shutdown, and a success is a success
            if (envelopeOk)
            {
                return TryParseOrBare(line, envelopeVersion);
            }
        }

        var response = DaemonProtocol.ParseResponse(line);

        // The remedy is the same whether the client or the daemon noticed the mismatch
        if (response.Version != DaemonProtocol.ProtocolVersion && !exempt)
        {
            throw VersionMismatch(response.Version);
        }

        if (response.Ok)
        {
            return response;
        }

        var error = response.Error
                    ?? new DaemonError("internal", "The daemon reported a failure without a message.");
        if (error.ErrorKind == DaemonErrorKind.ProtocolVersion)
        {
            throw VersionMismatch(response.Version);
        }

        throw new DaemonRequestException(error.ErrorKind, error.Message);
    }

    /// <summary>
    ///     Reads a response of another protocol version as far as it can be read.
    /// </summary>
    /// <param name="line">The response line, whose envelope is valid and successful.</param>
    /// <param name="version">The protocol version of the daemon.</param>
    /// <returns>The response with its payload, or a bare success when the payload cannot be read.</returns>
    private static DaemonResponse TryParseOrBare(string line, int version)
    {
        try
        {
            return DaemonProtocol.ParseResponse(line);
        }
        catch (DaemonProtocolException)
        {
            return new DaemonResponse { Version = version, Ok = true };
        }
    }

    /// <summary>
    ///     Builds the failure for a daemon that speaks another protocol version.
    /// </summary>
    /// <param name="daemonVersion">The version that the daemon speaks.</param>
    /// <returns>The exception, whose message names both versions and the remedy.</returns>
    private static DaemonProtocolException VersionMismatch(int daemonVersion)
    {
        var daemon = daemonVersion.ToString(CultureInfo.InvariantCulture);
        var client = DaemonProtocol.ProtocolVersion.ToString(CultureInfo.InvariantCulture);
        return new DaemonProtocolException(
            "The AgentVision daemon speaks protocol version " + daemon + ", but this client speaks version " + client +
            ". The daemon was probably started by another version of AgentVision: " +
            "run 'agentvision stop' and then 'agentvision start'.");
    }

    /// <summary>
    ///     Formats a duration as seconds for a message.
    /// </summary>
    /// <param name="duration">The duration.</param>
    /// <returns>The number of seconds with up to one decimal, in the invariant culture.</returns>
    private static string Seconds(TimeSpan duration) =>
        duration.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);
}
