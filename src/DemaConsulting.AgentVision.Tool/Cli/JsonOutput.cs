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

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Tool.Cli;

/// <summary>
///     Builds the JSON that the commands write with <c>--json</c>: the member names, the error kinds, and the shape
///     of the shared objects, in one place so that the documented schema has one definition.
/// </summary>
/// <remarks>
///     <para>
///         Every result is one compact JSON object on one line of stdout with camel-case names: <c>ok</c>,
///         <c>command</c>, the members of the command, and <c>warnings</c>. A failure is
///         <c>{"ok":false,"command":...,"error":{"kind":...,"message":...},"warnings":[...]}</c> on stdout too, with the
///         exit code unchanged (1), so a program reads one stream. The type has no state and is thread-safe.
///     </para>
/// </remarks>
internal static class JsonOutput
{
    /// <summary>
    ///     The options of the writer: compact, with a relaxed encoder so that paths stay readable.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    /// <summary>
    ///     Writes a JSON node as one line of text.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The compact JSON text.</returns>
    public static string Serialize(JsonNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.ToJsonString(Options);
    }

    /// <summary>
    ///     Gets the stable error kind of a failure.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>
    ///     One of <c>invalidArguments</c>, <c>cameraNotFound</c>, <c>cameraOpen</c>, <c>cameraDisconnected</c>,
    ///     <c>cameraTimeout</c>, <c>noCameraOpen</c>, <c>daemonNotRunning</c>, <c>protocolVersion</c>, <c>daemon</c>,
    ///     <c>io</c>, <c>image</c>, or <c>internal</c>.
    /// </returns>
    public static string ErrorKind(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            CameraNotFoundException => "cameraNotFound",
            CameraOpenException => "cameraOpen",
            CameraTimeoutException => "cameraTimeout",
            CameraDisconnectedException => "cameraDisconnected",
            DaemonNotRunningException => "daemonNotRunning",
            DaemonProtocolException => "protocolVersion",
            DaemonRequestException request => request.Kind switch
            {
                DaemonErrorKind.CameraNotFound => "cameraNotFound",
                DaemonErrorKind.CameraOpen => "cameraOpen",
                DaemonErrorKind.CameraDisconnected => "cameraDisconnected",
                DaemonErrorKind.CameraTimeout => "cameraTimeout",
                DaemonErrorKind.InvalidRequest => "invalidArguments",
                DaemonErrorKind.Io => "io",
                DaemonErrorKind.Image => "image",
                DaemonErrorKind.ProtocolVersion => "protocolVersion",
                DaemonErrorKind.NoCameraOpen => "noCameraOpen",
                _ => "internal"
            },
            DaemonException => "daemon",
            ArgumentException => "invalidArguments",
            InvalidOperationException => "invalidArguments",
            InvalidDataException => "image",
            IOException or UnauthorizedAccessException => "io",
            _ => "internal"
        };
    }

    /// <summary>
    ///     Describes a camera format.
    /// </summary>
    /// <param name="format">The format.</param>
    /// <returns><c>{"width","height","pixelFormat","framesPerSecond"}</c>.</returns>
    public static JsonObject Format(CameraFormat format) => new()
    {
        ["width"] = format.Width,
        ["height"] = format.Height,
        ["pixelFormat"] = format.PixelFormat,
        ["framesPerSecond"] = format.FramesPerSecond
    };

    /// <summary>
    ///     Describes the formats of a camera.
    /// </summary>
    /// <param name="formats">The formats.</param>
    /// <returns>The array of formats.</returns>
    public static JsonArray Formats(IEnumerable<CameraFormat> formats)
    {
        var array = new JsonArray();
        foreach (var format in formats)
        {
            array.Add(Format(format));
        }

        return array;
    }

    /// <summary>
    ///     Describes the result of the <c>cameras</c> command.
    /// </summary>
    /// <param name="cameras">The listed cameras, in index order.</param>
    /// <param name="entries">The backend entries when <c>--all-backends</c> was given, otherwise <see langword="null"/>.</param>
    /// <returns>The members <c>allBackends</c>, <c>cameras</c>, and <c>unusable</c>.</returns>
    public static JsonObject Cameras(IReadOnlyList<CameraInfo> cameras, IReadOnlyList<CameraInfo>? entries)
    {
        var allBackends = entries != null;
        var list = new JsonArray();
        for (var index = 0; index < cameras.Count; index++)
        {
            var camera = cameras[index];
            var backends = new JsonArray();
            foreach (var entry in new[] { camera }.Concat(camera.Alternatives))
            {
                var backend = new JsonObject
                {
                    ["backend"] = entry.Backend,
                    ["id"] = entry.Id,
                    ["description"] = entry.Description,
                    ["preferred"] = ReferenceEquals(entry, camera),
                    ["formatCount"] = entry.Formats.Count
                };
                if (allBackends)
                {
                    backend["formats"] = Formats(entry.Formats);
                }

                backends.Add(backend);
            }

            list.Add(new JsonObject
            {
                ["index"] = index,
                ["name"] = camera.Name,
                ["description"] = camera.Description,
                ["id"] = camera.Id,
                ["backend"] = camera.Backend,
                ["formats"] = Formats(camera.Formats),
                ["backends"] = backends
            });
        }

        // The entries that the list hides (they cannot be opened) are reported with --all-backends
        var unusable = new JsonArray();
        if (entries != null)
        {
            var listed = cameras.SelectMany(camera => new[] { camera }.Concat(camera.Alternatives)).Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var entry in entries.Where(entry => !listed.Contains(entry.Id)))
            {
                unusable.Add(new JsonObject
                {
                    ["backend"] = entry.Backend,
                    ["id"] = entry.Id,
                    ["name"] = entry.Name,
                    ["description"] = entry.Description,
                    ["formatCount"] = entry.Formats.Count,
                    ["formats"] = Formats(entry.Formats),
                    ["reason"] = "This backend cannot be opened."
                });
            }
        }

        return new JsonObject { ["allBackends"] = allBackends, ["cameras"] = list, ["unusable"] = unusable };
    }

    /// <summary>
    ///     Describes a camera of a snapshot result.
    /// </summary>
    /// <param name="frame">The frame, which names the camera that streamed.</param>
    /// <returns>The camera with its capture format, the frame, and whether this snap opened it.</returns>
    public static JsonObject SnapCamera(SnapFrame frame) => new()
    {
        ["index"] = frame.Camera.Index,
        ["name"] = frame.Camera.Name,
        ["id"] = frame.Camera.Id,
        ["backend"] = frame.Camera.Backend,
        ["format"] = Format(frame.Camera.Format),
        ["openedNow"] = frame.OpenedNow,
        ["frame"] = new JsonObject
        {
            ["width"] = frame.Width,
            ["height"] = frame.Height,
            ["sequence"] = frame.Sequence,
            ["capturedAt"] = frame.CapturedAt.ToString("o", System.Globalization.CultureInfo.InvariantCulture)
        }
    };

    /// <summary>
    ///     Describes a saved output of a snapshot.
    /// </summary>
    /// <param name="saved">The saved file.</param>
    /// <returns>The path as typed, the full path, the size, the region, the brightness, and the dark flag.</returns>
    public static JsonObject SnapOutput(SavedImageInfo saved) => new()
    {
        ["path"] = saved.Path,
        ["fullPath"] = Path.GetFullPath(saved.Path),
        ["width"] = saved.Width,
        ["height"] = saved.Height,
        ["region"] = saved.Region is { } region
            ? new JsonObject { ["x"] = region.X, ["y"] = region.Y, ["width"] = region.Width, ["height"] = region.Height }
            : null,
        ["composite"] = saved.Region == null,
        ["meanBrightness"] = Math.Round(saved.MeanBrightness, 4),
        ["dark"] = saved.IsDark
    };

    /// <summary>
    ///     Describes a camera reference of the daemon commands.
    /// </summary>
    /// <param name="camera">The camera as the daemon reports it.</param>
    /// <returns>The index, name, identifier, backend, and format.</returns>
    public static JsonObject DaemonCamera(DaemonCameraSummary camera) => new()
    {
        ["index"] = camera.Index,
        ["name"] = camera.Name,
        ["id"] = camera.Id,
        ["backend"] = camera.Backend,
        ["format"] = Format(camera.Format)
    };
}
