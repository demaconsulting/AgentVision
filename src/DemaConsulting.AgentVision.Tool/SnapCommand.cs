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
using System.Text;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.Utilities;

namespace DemaConsulting.AgentVision.Tool;

/// <summary>
///     Implements the <c>snap</c> command: saves one frame of a camera to a file, through the background daemon when
///     one runs and by opening and closing the camera in this process otherwise.
/// </summary>
/// <remarks>
///     The command is a thin front-end. Everything to do with the camera (choosing it, the format, the warm-up,
///     the crop, and saving the file) belongs to the AgentVision.Core library and is done by
///     <see cref="CameraSnapper"/> or, through the daemon, by <see cref="DaemonClient"/>; this unit only maps the
///     options of the <see cref="Context"/> to a request, chooses the route, reports the result or the error through
///     the context, and so decides the exit code. Problems of the camera,
///     the request, the daemon, or the file are expected and become a message and exit code 1; anything else
///     propagates to the entry point, as for the other commands.
/// </remarks>
internal static class SnapCommand
{
    /// <summary>
    ///     Takes one picture, through the daemon when one runs and with the cameras of the host otherwise.
    /// </summary>
    /// <param name="context">The context with the options and the output. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the <c>AGENTVISION_INSTANCE</c> environment variable is invalid.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the context lacks the camera or the output file, which a context created from a command line
    ///     that asks for the command always has.
    /// </exception>
    public static void Run(Context context) => Run(context, new CameraSnapper(), DaemonEndpoint.Default);

    /// <summary>
    ///     Takes one picture with the given snapper, never through a daemon.
    /// </summary>
    /// <param name="context">The context with the options and the output. Must not be null.</param>
    /// <param name="snapper">The snapper that takes the picture. Must not be null.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="context"/> or <paramref name="snapper"/> is null.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the context lacks the camera or the output file.
    /// </exception>
    /// <remarks>
    ///     This overload exists so tests can take a picture from a source that needs no hardware, and so that another
    ///     host of the command can supply its own snapper. It ignores any daemon of the machine, so that a test never
    ///     depends on one. The snapper closes the camera before it returns or throws.
    /// </remarks>
    public static void Run(Context context, CameraSnapper snapper) => Run(context, snapper, null);

    /// <summary>
    ///     Takes one picture through the daemon of the endpoint when one runs, and with the given snapper otherwise.
    /// </summary>
    /// <param name="context">The context with the options and the output. Must not be null.</param>
    /// <param name="snapper">The snapper that takes the picture when no daemon runs. Must not be null.</param>
    /// <param name="endpoint">
    ///     The endpoint of the daemon to prefer, or <see langword="null"/> to take the picture in this process
    ///     without looking for a daemon.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="context"/> or <paramref name="snapper"/> is null.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the context lacks the camera or the output file.
    /// </exception>
    /// <remarks>
    ///     <para>
    ///         The daemon is used when a process holds the lock of the endpoint. A daemon that is then unreachable or
    ///         speaks another protocol version is an error and not a reason to fall back: a second process that opens
    ///         the camera would fail or fight the daemon for it, and the message tells the user how to repair it.
    ///     </para>
    ///     <para>
    ///         The daemon runs in another working directory, so the client resolves the output path against its own
    ///         directory before it sends the request. The result line is built from the path the user typed, so it is
    ///         the same in both modes.
    ///     </para>
    /// </remarks>
    public static void Run(Context context, CameraSnapper snapper, DaemonEndpoint? endpoint)
    {
        // Reject missing collaborators before any output is produced
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(snapper);

        var request = BuildRequest(context);

        // Expected problems become one clear message and exit code 1
        try
        {
            // Create the folder of every output file when it does not exist, before either route writes the pictures;
            // a blank path names no folder, and the library reports it
            foreach (var output in request.Outputs.Where(output => !string.IsNullOrWhiteSpace(output.Path)))
            {
                PathHelpers.CreateParentDirectory(output.Path);
            }

            // Route to the daemon when one runs; otherwise take the picture in this process
            SnapResult result;
            if (endpoint != null && endpoint.IsDaemonLockHeld())
            {
                // The daemon runs in another directory: it gets absolute paths, and the result keeps the typed ones
                var absolute = new SnapRequest(
                    request.Camera,
                    request.Outputs.Select(output => output with { Path = Path.GetFullPath(output.Path) }).ToList())
                {
                    Options = request.Options
                };
                var daemonResult = new DaemonClient(endpoint).Snap(absolute);
                result = daemonResult with
                {
                    Outputs = daemonResult.Outputs.Select((saved, index) => saved with { Path = request.Outputs[index].Path }).ToList()
                };
            }
            else
            {
                result = snapper.Snap(request);
            }

            Report(context, request, result);
        }
        catch (Exception ex) when (ex is CameraException
                                       or DaemonException
                                       or ArgumentException
                                       or IOException
                                       or UnauthorizedAccessException
                                       or NotSupportedException
                                       or InvalidDataException)
        {
            context.ReportError(JsonOutput.ErrorKind(ex), WithOpenHint(context, ex, Describe(ex)));
        }
    }

    /// <summary>
    ///     Reports the result of a snap: one line per output, or one JSON object, and the warnings.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="request">The request, for the camera as the user named it.</param>
    /// <param name="result">The result of either route.</param>
    private static void Report(Context context, SnapRequest request, SnapResult result)
    {
        if (context.Json)
        {
            // The warnings travel inside the JSON object, which is written last
            AddWarnings(context, request, result);
            var cameras = new System.Text.Json.Nodes.JsonArray();
            foreach (var frame in result.Frames)
            {
                cameras.Add(JsonOutput.SnapCamera(frame));
            }

            var outputs = new System.Text.Json.Nodes.JsonArray();
            foreach (var saved in result.Outputs)
            {
                outputs.Add(JsonOutput.SnapOutput(saved));
            }

            context.WriteJsonResult(new System.Text.Json.Nodes.JsonObject { ["cameras"] = cameras, ["outputs"] = outputs });
            return;
        }

        // The result lines come first and the warnings after them, so that a reader sees what was saved before what to check
        foreach (var saved in result.Outputs)
        {
            context.WriteLine(DescribeSaved(saved, result.Frames));
        }

        AddWarnings(context, request, result);
    }

    /// <summary>
    ///     Reports the warnings of a snap: a capture format conflict and every very dark picture.
    /// </summary>
    /// <param name="context">The context that receives the warnings.</param>
    /// <param name="request">The request, for the camera as the user named it.</param>
    /// <param name="result">The result of either route.</param>
    private static void AddWarnings(Context context, SnapRequest request, SnapResult result)
    {
        // The camera was hot in another format than the request names: the picture is taken, but say so
        if (result.RequestedFormat is { } wanted)
        {
            context.AddWarning("captureFormatConflict", DescribeConflict(context, request.Camera, result.Frames[0].Camera.Format, wanted));
        }

        // A very dark picture is saved all the same, and each one says so
        foreach (var saved in result.Outputs)
        {
            WarnWhenDark(context, saved, result.Outputs.Count > 1);
        }
    }

    /// <summary>
    ///     Writes the one result line of an output, which is the same for both routes.
    /// </summary>
    /// <param name="saved">The saved file, with the path as the user typed it.</param>
    /// <param name="frames">The frames that the files were made from.</param>
    /// <returns>
    ///     For example <c>Saved f.png (640x360) from Webcam; frame 1920x1080, region 0,0,1920,1080</c>. The region is
    ///     written the way <c>--crop</c> takes it, so that it can be fed back to reproduce the picture. A picture
    ///     that composes several cameras names them: <c>Saved room.png (1280x720) from 2 cameras (0: A, 1: B)</c>. When
    ///     the snap had to open a camera (so it was slow), the line ends with <c>; camera opened for this snap</c>.
    /// </returns>
    private static string DescribeSaved(SavedImageInfo saved, IReadOnlyList<SnapFrame> frames)
    {
        var opened = frames.Any(frame => frame.OpenedNow) ? "; camera opened for this snap" : string.Empty;
        if (saved.Region is not { } region)
        {
            var names = string.Join(", ", frames.Select(frame => $"{frame.Camera.Index?.ToString(CultureInfo.InvariantCulture) ?? "?"}: {frame.Camera.Name}"));
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Saved {saved.Path} ({saved.Width}x{saved.Height}) from {frames.Count} {(frames.Count == 1 ? "camera" : "cameras")} ({names}){opened}");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Saved {saved.Path} ({saved.Width}x{saved.Height}) from {frames[0].Camera.Name}; frame {saved.SourceWidth}x{saved.SourceHeight}, region {region}{opened}");
    }

    /// <summary>
    ///     Reports the warning about a very dark picture, for both routes of <c>snap</c>.
    /// </summary>
    /// <param name="context">The context that receives the warning.</param>
    /// <param name="saved">The saved file, whose mean brightness from 0 to 1 the library measured.</param>
    /// <param name="named">Whether the message names the file, which it does when several files were written.</param>
    /// <remarks>
    ///     The library decides what is very dark (<see cref="CameraImage.IsDark(double)"/>); this unit only words the
    ///     warning. The picture was saved, so the exit code stays 0. The text reads, for example,
    ///     <c>Warning: The saved picture is very dark (mean brightness 2% of full scale). Check the lighting, a
    ///     privacy shutter, or the lens cover, then snap again.</c>
    /// </remarks>
    private static void WarnWhenDark(Context context, SavedImageInfo saved, bool named)
    {
        if (!saved.IsDark)
        {
            return;
        }

        var percent = (saved.MeanBrightness * 100).ToString("0.#", CultureInfo.InvariantCulture);
        var picture = named ? $"The saved picture {saved.Path}" : "The saved picture";
        context.AddWarning(
            "darkPicture",
            $"{picture} is very dark (mean brightness {percent}% of full scale). " +
            "Check the lighting, a privacy shutter, or the lens cover, then snap again.",
            saved.Path);
    }

    /// <summary>
    ///     Appends the hint about the capture format to the message of a failure to open a camera.
    /// </summary>
    /// <param name="context">The context whose capture options say whether the user already chose a format.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="message">The message of the failure.</param>
    /// <returns>
    ///     The message, followed by the hint when the camera could not be opened and no capture option was given;
    ///     otherwise the message unchanged.
    /// </returns>
    /// <remarks>
    ///     Without a capture option a camera opens at its highest resolution that offers at least 15 frames per
    ///     second, which several high-resolution cameras on one USB hub may not afford together. The hint names the
    ///     remedy so that an agent or user does not have to guess. It is shown for both routes of <c>snap</c> and
    ///     for <c>open</c>.
    /// </remarks>
    internal static string WithOpenHint(Context context, Exception exception, string message)
    {
        var openFailed = exception is CameraOpenException
                         || exception is DaemonRequestException { Kind: DaemonErrorKind.CameraOpen };
        var optionGiven = context.CaptureWidth != null || context.CaptureHeight != null || context.Fps != null;
        return openFailed && !optionGiven
            ? $"{message} Without a capture option the camera opens at its highest resolution that offers at " +
              "least 15 fps, which several cameras on one USB hub may not afford together: ask for a smaller " +
              "capture format, for example --capture-width 1280 --capture-height 720."
            : message;
    }

    /// <summary>
    ///     Describes a snap whose capture options were ignored because the camera was already open in another format.
    /// </summary>
    /// <param name="context">The context with the capture options as the user gave them.</param>
    /// <param name="camera">The camera as the user named it.</param>
    /// <param name="open">The format that the camera is open in.</param>
    /// <param name="wanted">The format that the capture options would have selected.</param>
    /// <returns>The warning text, which names the open format and how to change it.</returns>
    private static string DescribeConflict(Context context, string camera, CameraFormat open, CameraFormat wanted)
    {
        var typed = QuoteArgument(camera);
        return $"Camera {camera} is already open in {open}, so the capture options of this snap were ignored " +
               $"(they select {wanted}); the picture was taken in the open format. The capture format " +
               $"is decided when a camera is opened: run 'agentvision close --camera {typed}', then " +
               $"'agentvision open --camera {typed}{DescribeCaptureOptions(context)}'.";
    }

    /// <summary>
    ///     Quotes a command-line argument so that a suggested command can be copied and run.
    /// </summary>
    /// <param name="value">The argument as the user typed it, such as a camera name.</param>
    /// <returns>
    ///     The value unchanged when it has no whitespace and no double quote; otherwise the value in double quotes, with
    ///     each embedded double quote escaped by a backslash. A double-quoted value is read as one argument by
    ///     PowerShell, cmd, and POSIX shells alike, which is what a camera name with a space needs.
    /// </returns>
    internal static string QuoteArgument(string value)
    {
        // A plain value needs no quotes; anything with whitespace, and the empty string, gets them
        var needsQuotes = value.Length == 0 || value.Any(c => char.IsWhiteSpace(c) || c == '"');
        return needsQuotes ? $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\"" : value;
    }

    /// <summary>
    ///     Writes the capture options of the context the way they are typed on the command line.
    /// </summary>
    /// <param name="context">The context with the options.</param>
    /// <returns>Each given option with a leading space, for example <c> --capture-width 1280 --fps 30</c>.</returns>
    private static string DescribeCaptureOptions(Context context)
    {
        var text = new StringBuilder();
        if (context.CaptureWidth is { } width)
        {
            text.Append(CultureInfo.InvariantCulture, $" --capture-width {width}");
        }

        if (context.CaptureHeight is { } height)
        {
            text.Append(CultureInfo.InvariantCulture, $" --capture-height {height}");
        }

        if (context.Fps is { } fps)
        {
            text.Append(CultureInfo.InvariantCulture, $" --fps {fps}");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Maps the options of the context to a request of the library.
    /// </summary>
    /// <param name="context">The context with the options.</param>
    /// <returns>The request.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the camera or the output file is missing.</exception>
    private static SnapRequest BuildRequest(Context context)
    {
        var camera = context.Camera
                     ?? throw new InvalidOperationException("The 'snap' command requires --camera <index|id|name>");
        if (context.Outputs.Count == 0)
        {
            throw new InvalidOperationException("The 'snap' command requires --output <file>");
        }

        return new SnapRequest(camera, context.Outputs) { Options = BuildOpenOptions(context) };
    }

    /// <summary>
    ///     Maps the format options of the context to the options of opening a camera.
    /// </summary>
    /// <param name="context">The context with the options.</param>
    /// <returns>
    ///     The options; those that were not given keep the defaults of the library. The <c>open</c> command uses the
    ///     same mapping, so that both commands open a camera the same way.
    /// </returns>
    internal static CameraOpenOptions BuildOpenOptions(Context context)
    {
        // Options that were not given keep the defaults of the library
        var options = new CameraOpenOptions
        {
            Width = context.CaptureWidth,
            Height = context.CaptureHeight,
            FramesPerSecond = context.Fps
        };
        if (context.WarmupMilliseconds is { } warmup)
        {
            options = options with { WarmUp = TimeSpan.FromMilliseconds(warmup) };
        }

        return options;
    }

    /// <summary>
    ///     Gets the message of an exception without the parameter suffix that the runtime appends to argument
    ///     exceptions, which names a parameter of the library that means nothing on the command line.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The message.</returns>
    private static string Describe(Exception exception)
    {
        var message = exception.Message;
        if (exception is ArgumentException { ParamName: { Length: > 0 } name })
        {
            var suffix = $" (Parameter '{name}')";
            var position = message.IndexOf(suffix, StringComparison.Ordinal);
            if (position >= 0)
            {
                message = message.Remove(position, suffix.Length);
            }
        }

        return message;
    }
}
