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
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     Turns one request of the daemon protocol into one response: it is the whole behavior of the daemon with
///     the transport taken away.
/// </summary>
/// <remarks>
///     <para>
///         The handler performs no input or output of its own (besides the picture file that a snap writes), so
///         every command can be tested with fake cameras and without a pipe. It never throws for a failed request:
///         every expected failure becomes an error response with a precise kind, and a catch-all at the request
///         boundary turns anything unexpected into an <see cref="DaemonErrorKind.Internal"/> error, so that one bad
///         request can never stop the daemon.
///     </para>
///     <para>
///         A snap uses the same validation, pixel crop check, and decode/apply/save steps as <see cref="CameraSnapper"/>
///         (they are shared members of that unit), so a picture taken through the daemon is identical to one taken
///         in-process: the only difference is that the camera is already open.
///     </para>
///     <para>
///         The handler is thread-safe: requests are handled concurrently, and the registry arbitrates between them.
///     </para>
/// </remarks>
internal sealed class DaemonRequestHandler
{
    /// <summary>
    ///     The registry of open cameras.
    /// </summary>
    private readonly CameraRegistry _registry;

    /// <summary>
    ///     Receives a line about an unexpected failure, or <see langword="null"/>.
    /// </summary>
    private readonly Action<string>? _log;

    /// <summary>
    ///     The time at which the handler (and so the daemon) started.
    /// </summary>
    private readonly DateTimeOffset _startedAt = DateTimeOffset.UtcNow;

    /// <summary>
    ///     Zero until a shutdown was requested, one afterwards. Changed only with an interlocked operation.
    /// </summary>
    private int _shutdownRequested;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonRequestHandler"/> class.
    /// </summary>
    /// <param name="registry">The registry that holds the open cameras. Must not be null.</param>
    /// <param name="log">Receives a line for every unexpected failure; may be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="registry"/> is null.</exception>
    public DaemonRequestHandler(CameraRegistry registry, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _log = log;
    }

    /// <summary>
    ///     Gets a value that says that a <c>shutdown</c> request was handled, so that the transport must stop after it
    ///     has delivered the response.
    /// </summary>
    public bool ShutdownRequested => Volatile.Read(ref _shutdownRequested) != 0;

    /// <summary>
    ///     Handles one request.
    /// </summary>
    /// <param name="request">The request, as <see cref="DaemonProtocol.ParseRequest"/> read it.</param>
    /// <returns>The response; failures are responses, not exceptions.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is null.</exception>
    /// <remarks>
    ///     The call can take a long time (a snap of a camera that is not open opens it first), so a transport calls it
    ///     on a thread of its own. A request of another protocol version is refused except for <c>ping</c> and
    ///     <c>shutdown</c>, which every version understands.
    /// </remarks>
    public DaemonResponse Handle(DaemonRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            // A request of another version may mean anything by its options: only the exempt commands are served
            if (request.Version != DaemonProtocol.ProtocolVersion && !DaemonProtocol.IsVersionExempt(request.Command))
            {
                return DaemonResponse.Failure(
                    DaemonErrorKind.ProtocolVersion,
                    $"The daemon speaks protocol version {DaemonProtocol.ProtocolVersion}, but the request uses " +
                    $"version {request.Version}.");
            }

            return request.Command switch
            {
                DaemonProtocol.PingCommand => Ping(),
                DaemonProtocol.StatusCommand => Status(),
                DaemonProtocol.OpenCommand => Open(request),
                DaemonProtocol.CloseCommand => Close(request),
                DaemonProtocol.SnapCommand => Snap(request),
                DaemonProtocol.ShutdownCommand => Shutdown(),
                _ => DaemonResponse.Failure(
                    DaemonErrorKind.InvalidRequest,
                    $"The command '{request.Command}' is not known. The commands are ping, status, open, close, " +
                    "snap, and shutdown.")
            };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Every failure of a request is the request's alone: map the expected ones precisely, and report anything
            // else as an internal error, so that the daemon survives whatever one request does
            return MapFailure(exception);
        }
    }

    /// <summary>
    ///     Answers <c>ping</c>.
    /// </summary>
    /// <returns>The response with the protocol version, the process id, and the start time.</returns>
    private DaemonResponse Ping() =>
        new()
        {
            Ok = true,
            Ping = new DaemonPingResult(DaemonProtocol.ProtocolVersion, Environment.ProcessId, _startedAt)
        };

    /// <summary>
    ///     Answers <c>status</c>.
    /// </summary>
    /// <returns>The response with the daemon and every open camera.</returns>
    private DaemonResponse Status()
    {
        var cameras = _registry.GetStatus()
            .Select(entry => new DaemonCameraStatus(
                Summarize(entry.Camera, entry.Format, entry.Index),
                entry.OpenedAt,
                entry.FramesReceived,
                entry.LastFrameAge?.TotalSeconds,
                entry.State))
            .ToList();
        return new DaemonResponse
        {
            Ok = true,
            Status = new DaemonStatusResult(DaemonProtocol.ProtocolVersion, Environment.ProcessId, _startedAt, cameras)
        };
    }

    /// <summary>
    ///     Answers <c>open</c>: opens the camera and waits for its first frame, or reports that it is open.
    /// </summary>
    /// <param name="request">The request with the camera and the options.</param>
    /// <returns>The response with the camera and whether it was open before.</returns>
    /// <remarks>
    ///     A camera that is opened now is only reported open once it has delivered a frame: the point of opening
    ///     ahead of time is that the first snap is then immediate. A camera that delivers no frame is closed again and
    ///     the failure is reported, so that a failed open leaves nothing behind. A camera that is already open is
    ///     reported as it is: the options of the request are ignored (close the camera to change them).
    /// </remarks>
    private DaemonResponse Open(DaemonRequest request)
    {
        var camera = RequireText(request.Camera, "camera");
        var opened = _registry.GetOrOpen(camera, BuildOptions(request));
        if (!opened.AlreadyOpen)
        {
            WaitForFirstFrame(opened.Session);
        }

        return new DaemonResponse
        {
            Ok = true,
            Open = new DaemonOpenResult(
                Summarize(opened.Session.Camera, opened.Session.Format, opened.Index),
                opened.AlreadyOpen)
        };
    }

    /// <summary>
    ///     Answers <c>close</c>: closes one camera, or all of them.
    /// </summary>
    /// <param name="request">The request with the camera or the all flag.</param>
    /// <returns>The response with the cameras that were closed.</returns>
    /// <remarks>
    ///     Closing all cameras is idempotent and always succeeds. Closing one camera that is not open is an error of
    ///     kind <see cref="DaemonErrorKind.CameraNotFound"/>, because the caller named something that does not exist
    ///     as an open camera.
    /// </remarks>
    private DaemonResponse Close(DaemonRequest request)
    {
        // Exactly one of the two forms: a camera, or all of them
        if (request.All == true)
        {
            if (!string.IsNullOrWhiteSpace(request.Camera))
            {
                throw new ArgumentException("Give either a camera or all, not both.");
            }

            return CloseResponse(_registry.CloseAll());
        }

        var selector = RequireText(request.Camera, "camera");
        var closed = _registry.Close(selector);
        return closed == null
            ? DaemonResponse.Failure(DaemonErrorKind.CameraNotFound, $"Camera '{selector}' is not open.")
            : CloseResponse([closed]);
    }

    /// <summary>
    ///     Answers <c>snap</c>: saves one picture of a camera that is open, opening it first when it is not.
    /// </summary>
    /// <param name="request">The request with the camera, the absolute output path, the output options, and the capture options.</param>
    /// <returns>The response with the file, its size, and the camera.</returns>
    /// <remarks>
    ///     Everything that can be checked without a camera is checked first, with the rules of
    ///     <see cref="CameraSnapper"/>. The output path must be absolute, because the daemon's working directory is
    ///     not the caller's. A session that lost its camera is replaced once by a fresh one (an unplugged camera that was
    ///     plugged in again works at the next snap); a session that fails on its first frame is closed again. The
    ///     capture options of the request apply only when the snap opens the camera; for a camera that is already hot
    ///     the snap completes anyway and the response carries the format that the request would have selected, when it
    ///     differs from the open one (the client turns that into a warning).
    /// </remarks>
    private DaemonResponse Snap(DaemonRequest request)
    {
        // Step 1: validate everything that does not need the camera, before anything is opened
        var selector = RequireText(request.Camera, "camera");
        if (request.Outputs == null || request.Outputs.Count == 0)
        {
            throw new ArgumentException("The request needs the 'outputs' member with at least one file.");
        }

        var outputs = new List<SnapOutput>(request.Outputs.Count);
        foreach (var spec in request.Outputs)
        {
            var path = RequireText(spec.Path, "outputs[].path");
            if (!Path.IsPathFullyQualified(path))
            {
                throw new ArgumentException(
                    $"The output path '{path}' is not absolute. The daemon does not know the working directory of the caller.");
            }

            outputs.Add(new SnapOutput(path, BuildOutput(spec)));
        }

        var options = BuildOptions(request);
        var snapRequest = new SnapRequest(selector, outputs) { Options = options };
        CameraSnapper.ValidateRequest(snapRequest);
        if (CameraSnapper.IsAllCameras(selector))
        {
            return SnapAll(snapRequest);
        }

        // Step 2: the camera, hot or opened now, and a pixel crop against the format that it really streams in
        var opened = _registry.GetOrOpen(selector, options);
        CameraSnapper.CheckCropFitsFormat(snapRequest, opened.Session.Camera, opened.Session.Format);

        // Step 3: the frame, with one fresh start for a camera that was lost while it was hot
        var frame = TakeFrame(selector, options, ref opened);

        // Step 4: decode once, apply every output's options, and save each, with the very method of the one-shot snapshot
        var saved = frame.SaveAll(outputs.Select(output => (output.Path, output.Options)));
        return new DaemonResponse
        {
            Ok = true,
            Snap = new SnapResult(
                saved,
                [CameraSnapper.DescribeFrame(opened.Session, frame, opened.Index, saved[0], !opened.AlreadyOpen)],
                FindFormatConflict(options, opened))
        };
    }

    /// <summary>
    ///     Answers a <c>snap</c> of <c>all</c>: composes the latest frame of every open camera into one picture.
    /// </summary>
    /// <param name="request">The validated request.</param>
    /// <returns>The response with the files and the frame of every camera, or the error that no camera is open.</returns>
    private DaemonResponse SnapAll(SnapRequest request)
    {
        var open = _registry.GetOpenSessions();
        if (open.Count == 0)
        {
            return DaemonResponse.Failure(
                DaemonErrorKind.NoCameraOpen,
                "No camera is open in the daemon. Open the cameras you want with 'agentvision open --camera <n>', " +
                "or stop the daemon so that snap opens every camera itself.");
        }

        var tiles = new List<MontageTile>(open.Count);
        var frames = new List<SnapFrame>(open.Count);
        try
        {
            foreach (var camera in open)
            {
                var frame = TakeFrameOrEvict(camera.Session);
                var image = frame.ToImage();
                var label = camera.Index is { } index ? $"{index}: {camera.Session.Camera.Name}" : camera.Session.Camera.Name;
                tiles.Add(new MontageTile(label, image));
                frames.Add(CameraSnapper.DescribeFrame(
                    camera.Session,
                    frame,
                    camera.Index,
                    new SavedImageInfo(string.Empty, image.Width, image.Height, 0, null, null, null),
                    openedNow: false));
            }

            return new DaemonResponse { Ok = true, Snap = new SnapResult(CameraSnapper.SaveMontages(tiles, request.Outputs), frames) };
        }
        finally
        {
            foreach (var tile in tiles)
            {
                tile.Image.Dispose();
            }
        }
    }

    /// <summary>
    ///     Builds the output options of one file of a snap request with the factories of the library.
    /// </summary>
    /// <param name="request">The file of the request.</param>
    /// <returns>The options; not yet validated against a grid.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when two ways to name the region, or two scales, are given, a <c>gridSize</c> comes without
    ///     <c>grid</c> or <c>cells</c>, or a value is not valid; the message is
    ///     the one that the library gives to an in-process caller, so both routes report a mistake the same way.
    /// </exception>
    private static ImageOutputOptions BuildOutput(DaemonOutputRequest request)
    {
        // Step 1: at most one way to name the region, and at most one way to scale
        var regions = new[] { request.Crop != null, request.Region != null, request.Cells != null }.Count(given => given);
        if (regions > 1)
        {
            throw new ArgumentException("Give only one of 'crop', 'region', and 'cells'.");
        }

        if (request.MaxSize != null && request.Scale != null)
        {
            throw new ArgumentException("Give either 'maxSize' or 'scale', not both.");
        }

        // A grid size has no effect unless a grid is drawn or cells are named with it, which the tool also refuses
        if (request.GridSize != null && request.Grid != true && request.Cells == null)
        {
            throw new ArgumentException(
                "'gridSize' requires 'grid' or 'cells', because it only sets the grid that is drawn or that names the cells.");
        }

        // Step 2: the same factories that an in-process caller uses, so that a bad value has the same message
        ImageRegion? region = null;
        if (request.Crop is { } crop)
        {
            region = ImageRegion.FromPixels(crop);
        }
        else if (request.Region is { } fractions)
        {
            region = ImageRegion.FromFractions(fractions.X, fractions.Y, fractions.Width, fractions.Height);
        }
        else if (request.Cells != null)
        {
            region = ImageRegion.FromCells(request.Cells);
        }

        ImageScale? scale = null;
        if (request.MaxSize is { } maxSize)
        {
            scale = ImageScale.FromMaxSize(maxSize);
        }
        else if (request.Scale is { } factor)
        {
            scale = ImageScale.FromFactor(factor);
        }

        return new ImageOutputOptions
        {
            Region = region,
            Scale = scale,
            Grid = request.GridSize != null ? ImageGrid.Parse(request.GridSize) : ImageGrid.Default,
            ShowGrid = request.Grid == true
        };
    }

    /// <summary>
    ///     Finds out whether a snap asked for another capture format than the one the camera is open in.
    /// </summary>
    /// <param name="options">The options of the request.</param>
    /// <param name="opened">The camera that served the snap.</param>
    /// <returns>
    ///     The format that the request would have opened the camera with, or <see langword="null"/> when the camera
    ///     was opened by this snap, the request names no capture option, or the request selects the open format.
    /// </returns>
    /// <remarks>
    ///     The capture format is decided when a camera is opened, so the options of a snap are ignored by a camera
    ///     that is hot. The snap still succeeds; the conflict is reported so that the client can say how to change the
    ///     format. The selection is compared, not the raw numbers: asking for 1280 wide when the camera streams the
    ///     1280x720 format it offers is no conflict.
    /// </remarks>
    private static CameraFormat? FindFormatConflict(CameraOpenOptions options, OpenedCamera opened)
    {
        if (!opened.AlreadyOpen || (options.Width == null && options.Height == null && options.FramesPerSecond == null))
        {
            return null;
        }

        var wanted = CameraSelector.SelectFormat(opened.Session.Camera, options);
        return wanted == opened.Session.Format ? null : wanted;
    }

    /// <summary>
    ///     Answers <c>shutdown</c>: closes every camera and tells the transport to stop.
    /// </summary>
    /// <returns>The response with the cameras that were closed.</returns>
    /// <remarks>
    ///     The registry refuses to open cameras from now on, so a request that races with the shutdown cannot leave a
    ///     camera open behind the daemon.
    /// </remarks>
    private DaemonResponse Shutdown()
    {
        // Refuse new cameras first, then close the ones that are open
        Interlocked.Exchange(ref _shutdownRequested, 1);
        return CloseResponse(_registry.Shutdown());
    }

    /// <summary>
    ///     Takes the latest frame of the camera, replacing a session that lost its camera once.
    /// </summary>
    /// <param name="selector">The selector that named the camera.</param>
    /// <param name="options">The options for a camera that has to be opened again.</param>
    /// <param name="opened">The camera; replaced by the fresh session when the old one had to be replaced.</param>
    /// <returns>The frame.</returns>
    private CameraFrame TakeFrame(string selector, CameraOpenOptions options, ref OpenedCamera opened)
    {
        try
        {
            return opened.Session.Snapshot();
        }
        catch (CameraDisconnectedException) when (opened.AlreadyOpen)
        {
            // The hot camera stopped delivering: drop it and start afresh once; a second failure is the answer
            _registry.Evict(opened.Session);
            opened = _registry.GetOrOpen(selector, options);
            return TakeFrameOrEvict(opened.Session);
        }
        catch (CameraException)
        {
            // A camera that cannot deliver is not kept, as the one-shot snapshot would not keep it
            _registry.Evict(opened.Session);
            throw;
        }
    }

    /// <summary>
    ///     Takes the latest frame of a session and removes the session when it cannot deliver one.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>The frame.</returns>
    private CameraFrame TakeFrameOrEvict(CameraSession session)
    {
        try
        {
            return session.Snapshot();
        }
        catch (CameraException)
        {
            _registry.Evict(session);
            throw;
        }
    }

    /// <summary>
    ///     Waits for the first frame of a session that was just opened, and closes the session when none comes.
    /// </summary>
    /// <param name="session">The session that was just opened.</param>
    private void WaitForFirstFrame(CameraSession session) => TakeFrameOrEvict(session);

    /// <summary>
    ///     Builds the open options of a request: the defaults, changed by what the request states.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The options; not yet validated.</returns>
    private static CameraOpenOptions BuildOptions(DaemonRequest request)
    {
        var defaults = new CameraOpenOptions();
        return defaults with
        {
            Width = request.CaptureWidth,
            Height = request.CaptureHeight,
            FramesPerSecond = request.FramesPerSecond,
            WarmUp = request.WarmUpMilliseconds is { } warmUp ? TimeSpan.FromMilliseconds(warmUp) : defaults.WarmUp
        };
    }

    /// <summary>
    ///     Returns a request text that must be present.
    /// </summary>
    /// <param name="value">The value of the member.</param>
    /// <param name="name">The name of the member, for the message.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is missing or empty.</exception>
    private static string RequireText(string? value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"The request needs the '{name}' member.")
            : value;

    /// <summary>
    ///     Describes a camera for a response.
    /// </summary>
    /// <param name="camera">The camera.</param>
    /// <param name="format">The format that it streams in.</param>
    /// <param name="index">The index of the camera, if known.</param>
    /// <returns>The description.</returns>
    private static DaemonCameraSummary Summarize(CameraInfo camera, CameraFormat format, int? index) =>
        new(index, camera.Id, camera.Name, camera.Backend, format);

    /// <summary>
    ///     Builds the response to <c>close</c> and <c>shutdown</c>.
    /// </summary>
    /// <param name="closed">The cameras that were closed.</param>
    /// <returns>The response.</returns>
    private static DaemonResponse CloseResponse(IReadOnlyList<ClosedCamera> closed) =>
        new()
        {
            Ok = true,
            Close = new DaemonCloseResult(
                closed.Select(camera => Summarize(camera.Camera, camera.Format, camera.Index)).ToList())
        };

    /// <summary>
    ///     Turns the failure of a request into an error response.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>The error response, with the kind that says what the client can do about it.</returns>
    /// <remarks>
    ///     The order matters: the most specific types come first. A failure that is not one of the documented ones
    ///     is logged with its type and reported as <see cref="DaemonErrorKind.Internal"/>.
    /// </remarks>
    private DaemonResponse MapFailure(Exception exception)
    {
        switch (exception)
        {
            case CameraNotFoundException:
                return DaemonResponse.Failure(DaemonErrorKind.CameraNotFound, exception.Message);
            case CameraOpenException:
                return DaemonResponse.Failure(DaemonErrorKind.CameraOpen, exception.Message);
            case CameraTimeoutException:
                return DaemonResponse.Failure(DaemonErrorKind.CameraTimeout, exception.Message);
            case CameraDisconnectedException:
                return DaemonResponse.Failure(DaemonErrorKind.CameraDisconnected, exception.Message);
            case ObjectDisposedException:
                return DaemonResponse.Failure(
                    DaemonErrorKind.CameraDisconnected,
                    "The camera was closed, or the daemon is stopping, while the request ran. Try again.");
            case ArgumentException:
                // Also covers ArgumentOutOfRangeException and ArgumentNullException
                return DaemonResponse.Failure(DaemonErrorKind.InvalidRequest, StripParameterName(exception));
            case InvalidDataException:
                return DaemonResponse.Failure(
                    DaemonErrorKind.Image,
                    $"The camera frame could not be decoded into a picture: {exception.Message}");
            case IOException:
            case UnauthorizedAccessException:
                // DirectoryNotFoundException is an IOException
                return DaemonResponse.Failure(DaemonErrorKind.Io, exception.Message);
            default:
                Log(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Unexpected failure while handling a request: {exception}"));
                return DaemonResponse.Failure(
                    DaemonErrorKind.Internal,
                    $"The daemon failed unexpectedly ({exception.GetType().Name}: {exception.Message}). It keeps running.");
        }
    }

    /// <summary>
    ///     Writes a line to the injected log without ever letting a failure of the log escape.
    /// </summary>
    /// <param name="message">The line to log.</param>
    /// <remarks>
    ///     The log is only a diagnostic aid; a log that throws must not turn a handled failure into an unhandled one,
    ///     so the request still gets its <see cref="DaemonErrorKind.Internal"/> response.
    /// </remarks>
    private void Log(string message)
    {
        try
        {
            _log?.Invoke(message);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Deliberately ignored: a failing diagnostic log must not change the response to the client
        }
    }

    /// <summary>
    ///     Gets the message of an argument exception without the "Parameter name" line that the framework appends.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The message for a person.</returns>
    private static string StripParameterName(Exception exception)
    {
        var message = exception.Message;
        var marker = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return marker >= 0 ? message[..marker] : message;
    }
}
