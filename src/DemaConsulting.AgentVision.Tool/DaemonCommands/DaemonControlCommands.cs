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

using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.DaemonCommands;

/// <summary>
///     Implements the commands that control a running daemon: <c>stop</c>, <c>status</c>, <c>open</c>, and
///     <c>close</c>.
/// </summary>
/// <remarks>
///     <para>
///         The commands are thin front-ends for the library's <see cref="DaemonClient"/>: each maps the options of
///         the <see cref="Context"/> to one call, prints the answer through the context, and so decides the exit
///         code. A failure that the user can cause or repair (no daemon, an unknown camera, a camera that cannot be
///         opened, a daemon that does not answer) is written as <c>Error: ...</c> and gives exit code 1; the daemon
///         keeps running after a failed request.
///     </para>
///     <para>
///         Commands that ask for nothing to be there are idempotent and exit 0 when it is not: <c>stop</c> and
///         <c>status</c> with no daemon, and <c>close --all</c> with no daemon or no open camera. Commands that name
///         something that must exist fail when it does not: <c>open</c> needs a daemon, and <c>close --camera</c>
///         needs an open camera.
///     </para>
/// </remarks>
internal static class DaemonControlCommands
{
    /// <summary>
    ///     How long <c>stop</c> waits for the daemon to end after it has acknowledged the shutdown.
    /// </summary>
    private static readonly TimeSpan StopPatience = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     The pause between two checks that the daemon has ended.
    /// </summary>
    private static readonly TimeSpan StopPoll = TimeSpan.FromMilliseconds(50);

    /// <summary>
    ///     Stops the daemon of the current user.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    public static void Stop(Context context) => Stop(context, DaemonEndpoint.Default);

    /// <summary>
    ///     Stops the daemon of an endpoint: it closes its cameras and ends, and the command waits until it has.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <param name="endpoint">The endpoint of the daemon. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <remarks>
    ///     No daemon is not a failure: the wanted state is reached, so the command says so and exits 0. The command
    ///     returns only when the lock of the daemon is free, so a script can start a new daemon or replace the
    ///     program files straight after it. It works with a daemon of another protocol version, which is the way to
    ///     get rid of one.
    /// </remarks>
    public static void Stop(Context context, DaemonEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);

        Guard(context, () =>
        {
            if (!endpoint.IsDaemonLockHeld())
            {
                WriteStopped(context, endpoint, wasRunning: false);
                return;
            }

            // Ask the daemon to close its cameras and end; it answers before the process has gone
            try
            {
                new DaemonClient(endpoint).Shutdown();
            }
            catch (DaemonNotRunningException)
            {
                // The daemon ended between the check and the request: the wanted state is reached
                WriteStopped(context, endpoint, wasRunning: false);
                return;
            }

            // The lock is free once the process has ended, which is when the daemon is really gone
            var started = Stopwatch.GetTimestamp();
            while (endpoint.IsDaemonLockHeld())
            {
                if (Stopwatch.GetElapsedTime(started) >= StopPatience)
                {
                    context.ReportError(
                        "daemon",
                        $"The AgentVision daemon acknowledged the stop request but was still running after {StopPatience.TotalSeconds:0} seconds.");
                    return;
                }

                Thread.Sleep(StopPoll);
            }

            WriteStopped(context, endpoint, wasRunning: true);
        });
    }

    /// <summary>
    ///     Reports the outcome of <c>stop</c>.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="endpoint">The endpoint of the daemon, which names the instance.</param>
    /// <param name="wasRunning">Whether a daemon was running and has been stopped.</param>
    private static void WriteStopped(Context context, DaemonEndpoint endpoint, bool wasRunning)
    {
        if (context.Json)
        {
            context.WriteJsonResult(new JsonObject { ["wasRunning"] = wasRunning, ["instance"] = InstanceName(endpoint) });
            return;
        }

        context.WriteLine(wasRunning ? "AgentVision daemon stopped." : "The AgentVision daemon is not running.");
    }

    /// <summary>
    ///     Shows the daemon of the current user and the cameras it holds open.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    public static void Status(Context context) => Status(context, DaemonEndpoint.Default);

    /// <summary>
    ///     Shows the daemon of an endpoint and the cameras it holds open.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <param name="endpoint">The endpoint of the daemon. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <remarks>
    ///     No daemon is a valid answer, not an error: the command says so and exits 0, so a script can ask before it
    ///     decides to start one. Both answers name the instance in use (<c>default</c> when the
    ///     <c>AGENTVISION_INSTANCE</c> environment variable is not set), so that an agent that shares the machine
    ///     can see which daemon it is talking to.
    /// </remarks>
    public static void Status(Context context, DaemonEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);

        Guard(context, () =>
        {
            if (!endpoint.IsDaemonLockHeld())
            {
                WriteNotRunning(context, endpoint);
                return;
            }

            DaemonStatusResult status;
            try
            {
                status = new DaemonClient(endpoint).GetStatus();
            }
            catch (DaemonNotRunningException)
            {
                WriteNotRunning(context, endpoint);
                return;
            }

            WriteStatus(context, status, endpoint);
        });
    }

    /// <summary>
    ///     Opens a camera in the daemon of the current user.
    /// </summary>
    /// <param name="context">The context with the camera and the format options. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the context lacks the camera.</exception>
    public static void Open(Context context) => Open(context, DaemonEndpoint.Default);

    /// <summary>
    ///     Opens a camera in the daemon of an endpoint, so that the next <c>snap</c> of it is immediate.
    /// </summary>
    /// <param name="context">The context with the camera and the format options. Must not be null.</param>
    /// <param name="endpoint">The endpoint of the daemon. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the context lacks the camera.</exception>
    /// <remarks>
    ///     The daemon must run: the command does not start it, because a camera that is opened in a daemon that was
    ///     never asked for would surprise the user. The error says how to start it. A camera that is already open stays
    ///     as it is; the format options apply only when the daemon opens the camera.
    /// </remarks>
    public static void Open(Context context, DaemonEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);
        var camera = context.Camera
                     ?? throw new InvalidOperationException("The 'open' command requires --camera <index|id|name>");

        Guard(context, () =>
        {
            var result = new DaemonClient(endpoint).Open(camera, SnapCommand.BuildOpenOptions(context));
            if (context.Json)
            {
                context.WriteJsonResult(new JsonObject { ["camera"] = JsonOutput.DaemonCamera(result.Camera), ["alreadyOpen"] = result.AlreadyOpen });
                return;
            }

            var description = $"camera {Label(result.Camera)}: {result.Camera.Name} ({FormatFormat(result.Camera)})";
            if (!result.AlreadyOpen)
            {
                context.WriteLine($"Opened {description}");
                return;
            }

            // The daemon ignored the format options of an open camera; tell the user why they had no effect
            var optionsGiven = context.CaptureWidth != null || context.CaptureHeight != null || context.Fps != null
                               || context.WarmupMilliseconds != null;
            context.WriteLine(
                optionsGiven
                    ? $"Already open: {description}. The capture options (--capture-width, --capture-height, --fps) and --warmup apply only when a camera is opened; run 'agentvision close --camera {SnapCommand.QuoteArgument(camera)}' and open it again to change them."
                    : $"Already open: {description}.");
        });
    }

    /// <summary>
    ///     Closes one camera, or every camera, in the daemon of the current user.
    /// </summary>
    /// <param name="context">The context with <c>--camera</c> or <c>--all</c>. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the context has neither the camera nor <c>--all</c>.</exception>
    public static void Close(Context context) => Close(context, DaemonEndpoint.Default);

    /// <summary>
    ///     Closes one camera, or every camera, in the daemon of an endpoint.
    /// </summary>
    /// <param name="context">The context with <c>--camera</c> or <c>--all</c>. Must not be null.</param>
    /// <param name="endpoint">The endpoint of the daemon. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the context has neither the camera nor <c>--all</c>.</exception>
    /// <remarks>
    ///     <c>--all</c> is idempotent: with no open camera, or no daemon at all, nothing is left open, so it says so
    ///     and exits 0. <c>--camera</c> names a camera that must be open; when it is not, or there is no daemon, the
    ///     command fails with exit code 1.
    /// </remarks>
    public static void Close(Context context, DaemonEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);
        if (context.Camera == null && !context.All)
        {
            throw new InvalidOperationException("The 'close' command requires --camera <index|id|name> or --all");
        }

        Guard(context, () =>
        {
            if (context.All)
            {
                CloseAll(context, endpoint);
                return;
            }

            var result = new DaemonClient(endpoint).Close(context.Camera!);
            if (context.Json)
            {
                WriteClosedJson(context, daemonRunning: true, result);
                return;
            }

            var closed = result.Closed.FirstOrDefault();
            context.WriteLine(
                closed == null ? "Closed the camera." : $"Closed camera {Label(closed)}: {closed.Name}");
        });
    }

    /// <summary>
    ///     Closes every camera of a daemon, or does nothing when there is no daemon.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="endpoint">The endpoint of the daemon.</param>
    private static void CloseAll(Context context, DaemonEndpoint endpoint)
    {
        if (!endpoint.IsDaemonLockHeld())
        {
            WriteNotRunningClose(context);
            return;
        }

        DaemonCloseResult result;
        try
        {
            result = new DaemonClient(endpoint).CloseAll();
        }
        catch (DaemonNotRunningException)
        {
            WriteNotRunningClose(context);
            return;
        }

        if (context.Json)
        {
            WriteClosedJson(context, daemonRunning: true, result);
            return;
        }

        if (result.Closed.Count == 0)
        {
            context.WriteLine("No camera was open.");
            return;
        }

        var names = string.Join(", ", result.Closed.Select(camera => $"{Label(camera)}: {camera.Name}"));
        context.WriteLine($"Closed {result.Closed.Count} {(result.Closed.Count == 1 ? "camera" : "cameras")} ({names}).");
    }

    /// <summary>
    ///     Reports <c>close --all</c> when no daemon runs, so that no camera is open.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    private static void WriteNotRunningClose(Context context)
    {
        if (context.Json)
        {
            WriteClosedJson(context, daemonRunning: false, new DaemonCloseResult([]));
            return;
        }

        context.WriteLine("The AgentVision daemon is not running, so no camera is open.");
    }

    /// <summary>
    ///     Writes the JSON result of <c>close</c>.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="daemonRunning">Whether a daemon was running.</param>
    /// <param name="result">The cameras that were closed.</param>
    private static void WriteClosedJson(Context context, bool daemonRunning, DaemonCloseResult result)
    {
        var closed = new JsonArray();
        foreach (var camera in result.Closed)
        {
            closed.Add(JsonOutput.DaemonCamera(camera));
        }

        context.WriteJsonResult(new JsonObject { ["daemonRunning"] = daemonRunning, ["closed"] = closed });
    }

    /// <summary>
    ///     Runs a command body and reports the failures that a user can cause or repair.
    /// </summary>
    /// <param name="context">The context that receives the error.</param>
    /// <param name="body">The command body.</param>
    /// <remarks>
    ///     The failures are the library's <see cref="DaemonException"/> family (no daemon, no answer, another protocol
    ///     version, or a request that the daemon refused), a lock file that may not be opened, and an invalid camera
    ///     argument. Each becomes <c>Error: ...</c> with exit code 1. Anything else is a defect and propagates to the
    ///     entry point.
    /// </remarks>
    private static void Guard(Context context, Action body)
    {
        try
        {
            body();
        }
        catch (Exception ex) when (ex is DaemonException or IOException or UnauthorizedAccessException)
        {
            // A camera that cannot be opened gets the hint about the capture format (only open can cause it)
            context.ReportError(JsonOutput.ErrorKind(ex), SnapCommand.WithOpenHint(context, ex, ex.Message));
        }
    }

    /// <summary>
    ///     Writes the answer of <c>status</c> when no daemon runs: the plain fact and the instance that was asked.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="endpoint">The endpoint of the daemon, which names the instance.</param>
    private static void WriteNotRunning(Context context, DaemonEndpoint endpoint)
    {
        if (context.Json)
        {
            context.WriteJsonResult(new JsonObject
            {
                ["running"] = false,
                ["instance"] = InstanceName(endpoint),
                ["processId"] = null,
                ["protocol"] = null,
                ["startedAt"] = null,
                ["cameras"] = new JsonArray()
            });
            return;
        }

        context.WriteLine("The AgentVision daemon is not running.");
        context.WriteLine($"  Instance:  {InstanceName(endpoint)}");
    }

    /// <summary>
    ///     Gets the instance name to show for an endpoint.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <returns>The instance name, or <c>default</c> for the user's one daemon.</returns>
    private static string InstanceName(DaemonEndpoint endpoint) => endpoint.Instance ?? "default";

    /// <summary>
    ///     Writes the status of the daemon and its cameras, in the style of the <c>cameras</c> command.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="status">The status.</param>
    /// <param name="endpoint">The endpoint of the daemon, which names the instance.</param>
    private static void WriteStatus(Context context, DaemonStatusResult status, DaemonEndpoint endpoint)
    {
        if (context.Json)
        {
            var cameras = new JsonArray();
            foreach (var open in status.Cameras)
            {
                var camera = JsonOutput.DaemonCamera(open.Camera);
                camera["openedAt"] = open.OpenedAt.ToString("o", CultureInfo.InvariantCulture);
                camera["framesReceived"] = open.FramesReceived;
                camera["lastFrameAgeSeconds"] = open.LastFrameAgeSeconds;
                camera["state"] = open.State;
                cameras.Add(camera);
            }

            context.WriteJsonResult(new JsonObject
            {
                ["running"] = true,
                ["instance"] = InstanceName(endpoint),
                ["processId"] = status.ProcessId,
                ["protocol"] = status.ProtocolVersion,
                ["startedAt"] = status.StartedAt.ToString("o", CultureInfo.InvariantCulture),
                ["cameras"] = cameras
            });
            return;
        }

        context.WriteLine("AgentVision daemon is running.");
        context.WriteLine($"  Instance:  {InstanceName(endpoint)}");
        context.WriteLine($"  Process:   {status.ProcessId}");
        context.WriteLine($"  Protocol:  {status.ProtocolVersion}");
        context.WriteLine(
            $"  Started:   {status.StartedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}" +
            $" (up {FormatDuration(DateTimeOffset.UtcNow - status.StartedAt)})");

        if (status.Cameras.Count == 0)
        {
            context.WriteLine("Open cameras: none");
            return;
        }

        context.WriteLine($"Open cameras: {status.Cameras.Count}");
        foreach (var open in status.Cameras)
        {
            context.WriteLine("");
            context.WriteLine($"Camera {Label(open.Camera)}: {open.Camera.Name}");
            context.WriteLine($"  Id:          {open.Camera.Id}");
            context.WriteLine($"  Backend:     {open.Camera.Backend}");
            context.WriteLine($"  Format:      {FormatFormat(open.Camera)}");
            context.WriteLine($"  Open for:    {FormatDuration(DateTimeOffset.UtcNow - open.OpenedAt)}");
            context.WriteLine($"  Frames:      {open.FramesReceived.ToString(CultureInfo.InvariantCulture)}");
            context.WriteLine(
                open.LastFrameAgeSeconds is { } age
                    ? $"  Last frame:  {age.ToString("0.00", CultureInfo.InvariantCulture)} s ago"
                    : "  Last frame:  none yet");
            context.WriteLine($"  State:       {open.State}");
        }
    }

    /// <summary>
    ///     Gets the label of a camera: its index when it has one, and its identifier otherwise.
    /// </summary>
    /// <param name="camera">The camera.</param>
    /// <returns>The label.</returns>
    private static string Label(DaemonCameraSummary camera) =>
        camera.Index?.ToString(CultureInfo.InvariantCulture) ?? camera.Id;

    /// <summary>
    ///     Describes the format that a camera streams in.
    /// </summary>
    /// <param name="camera">The camera.</param>
    /// <returns>For example <c>1280x720 JPEG 30 fps</c>.</returns>
    private static string FormatFormat(DaemonCameraSummary camera) => camera.Format.ToString();

    /// <summary>
    ///     Formats a duration as hours, minutes, and seconds.
    /// </summary>
    /// <param name="duration">The duration; a negative one (a clock that moved) counts as zero.</param>
    /// <returns>For example <c>00:12:34</c>; the hours may exceed two digits.</returns>
    private static string FormatDuration(TimeSpan duration)
    {
        var positive = duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{(long)positive.TotalHours:00}:{positive.Minutes:00}:{positive.Seconds:00}");
    }
}
