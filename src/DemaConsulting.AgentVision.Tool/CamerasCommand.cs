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
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool;

/// <summary>
///     Implements the <c>cameras</c> command: lists the available cameras and the formats they support.
/// </summary>
/// <remarks>
///     The command is a thin front-end. All discovery, grouping, and ordering belongs to the AgentVision.Core
///     library; this unit only prints what <see cref="CameraEnumerator"/> returns, through <see cref="Context"/>
///     so that <c>--silent</c> and <c>--log</c> apply. One camera is listed once, however many backends report it;
///     with <c>--all-backends</c> the command lists every backend entry instead, so that the grouping can be
///     checked. Finding no camera is a normal result, not an error, so the exit code stays 0. The text listing is a
///     compact summary of each camera; <c>--formats</c> lists every format, and <c>--json</c> always does.
/// </remarks>
internal static class CamerasCommand
{
    /// <summary>
    ///     Lists the cameras of the host.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    public static void Run(Context context) => Run(context, new CameraEnumerator());

    /// <summary>
    ///     Lists the cameras that the given enumerator reports.
    /// </summary>
    /// <param name="context">The context that receives the output. Must not be null.</param>
    /// <param name="enumerator">The enumerator that lists the cameras. Must not be null.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="context"/> or <paramref name="enumerator"/> is null.
    /// </exception>
    /// <remarks>
    ///     This overload exists so tests can list cameras from a source that needs no hardware. Failures of
    ///     the enumerator propagate to the caller; the entry point reports them as unexpected errors.
    /// </remarks>
    public static void Run(Context context, CameraEnumerator enumerator)
    {
        // Reject missing collaborators before any output is produced
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(enumerator);

        // Read the cameras and the raw entries from one snapshot, so that attaching or removing a camera between two
        // reads cannot make the two views disagree
        var snapshot = enumerator.EnumerateAll();

        // The diagnostic listing shows the raw backend entries instead of the cameras
        if (context.Json)
        {
            context.WriteJsonResult(JsonOutput.Cameras(snapshot.Cameras, context.AllBackends ? snapshot.Backends : null));
            return;
        }

        if (context.AllBackends)
        {
            RunAllBackends(context, snapshot);
            return;
        }

        // Finding no camera is a valid answer: say so plainly and succeed
        var cameras = snapshot.Cameras;
        if (cameras.Count == 0)
        {
            context.WriteLine("No cameras found.");
            return;
        }

        // Summarize, then describe each camera under its index, which is its position in the list
        context.WriteLine($"Cameras found: {cameras.Count}");
        for (var index = 0; index < cameras.Count; index++)
        {
            if (context.Formats)
            {
                WriteCamera(context, index, cameras[index]);
            }
            else
            {
                WriteCompactCamera(context, index, cameras[index]);
            }
        }

        if (!context.Formats)
        {
            context.WriteLine("");
            context.WriteLine("Add --formats to list every format of each camera.");
        }
    }

    /// <summary>
    ///     Writes the compact description of one camera: its index, name, backends, and best resolution and frame rate.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="index">The position of the camera in the list.</param>
    /// <param name="camera">The camera to describe.</param>
    /// <remarks>
    ///     The "best" format is the largest picture, and the highest frame rate at that size. It describes what the
    ///     camera can deliver; the format that a snap actually opens with is chosen by the library (see
    ///     <c>--capture-width</c>, <c>--capture-height</c>, and <c>--fps</c>).
    /// </remarks>
    private static void WriteCompactCamera(Context context, int index, CameraInfo camera)
    {
        context.WriteLine("");
        context.WriteLine($"Camera {index}: {camera.Name}");

        // A camera that other backends report too says so, preferred backend first
        var backends = camera.Alternatives.Count > 0
            ? string.Join(", ", camera.Alternatives.Select(alternative => alternative.Backend).Prepend($"{camera.Backend} (preferred)"))
            : camera.Backend;
        context.WriteLine($"  Backends:    {backends}");

        if (camera.Formats.Count == 0)
        {
            context.WriteLine("  Best:        no format that can be captured");
            return;
        }

        var best = camera.Formats
            .OrderByDescending(format => (long)format.Width * format.Height)
            .ThenByDescending(format => format.FramesPerSecond)
            .First();
        var count = camera.Formats.Count == 1 ? "1 format" : $"{camera.Formats.Count} formats";
        context.WriteLine($"  Best:        {best.Width}x{best.Height} {best.PixelFormat} {FormatFrameRate(best.FramesPerSecond)} fps ({count})");
    }

    /// <summary>
    ///     Lists every backend entry that the capture library reports, with the camera that each one belongs to.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="snapshot">The entries and the cameras they were grouped into, from one enumeration.</param>
    /// <remarks>
    ///     The entries are the evidence for the grouping: a user who sees one camera twice, or an entry that is missing,
    ///     can compare identifiers here. An entry that the normal list hides is shown, marked as not listed.
    /// </remarks>
    private static void RunAllBackends(Context context, CameraEnumeration snapshot)
    {
        // The entries and the cameras they were grouped into
        var entries = snapshot.Backends;
        if (entries.Count == 0)
        {
            context.WriteLine("No backend entries found.");
            return;
        }

        var cameras = snapshot.Cameras;

        // Describe each entry, with the index of its camera and whether it is the preferred entry of that camera
        context.WriteLine($"Backend entries found: {entries.Count}");
        foreach (var entry in entries)
        {
            context.WriteLine("");
            context.WriteLine($"Backend entry: {entry.Name} ({entry.Backend})");
            context.WriteLine($"  Id:          {entry.Id}");
            context.WriteLine($"  Description: {entry.Description}");
            context.WriteLine($"  Camera:      {DescribeMembership(cameras, entry)}");
            WriteFormats(context, entry);
        }
    }

    /// <summary>
    ///     Says which listed camera a backend entry belongs to.
    /// </summary>
    /// <param name="cameras">The listed cameras.</param>
    /// <param name="entry">The backend entry.</param>
    /// <returns>For example <c>0 (preferred entry)</c>, <c>0 (alternative to MediaFoundation)</c>, or a note that it is not listed.</returns>
    private static string DescribeMembership(IReadOnlyList<CameraInfo> cameras, CameraInfo entry)
    {
        for (var index = 0; index < cameras.Count; index++)
        {
            var camera = cameras[index];
            if (string.Equals(camera.Id, entry.Id, StringComparison.Ordinal))
            {
                return $"{index} (preferred entry)";
            }

            if (camera.Alternatives.Any(alternative => string.Equals(alternative.Id, entry.Id, StringComparison.Ordinal)))
            {
                return $"{index} (alternative to {camera.Backend})";
            }
        }

        return "not listed (this backend cannot be opened)";
    }

    /// <summary>
    ///     Writes the description of one camera.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="index">The position of the camera in the list.</param>
    /// <param name="camera">The camera to describe.</param>
    private static void WriteCamera(Context context, int index, CameraInfo camera)
    {
        context.WriteLine("");
        context.WriteLine($"Camera {index}: {camera.Name}");
        context.WriteLine($"  Id:          {camera.Id}");
        context.WriteLine($"  Backend:     {camera.Backend}");

        // A camera that other backends report too says so, preferred backend first
        if (camera.Alternatives.Count > 0)
        {
            var backends = camera.Alternatives.Select(alternative => alternative.Backend).Prepend($"{camera.Backend} (preferred)");
            context.WriteLine($"  Backends:    {string.Join(", ", backends)}");
        }

        context.WriteLine($"  Description: {camera.Description}");
        WriteFormats(context, camera);
    }

    /// <summary>
    ///     Writes the formats of one camera or backend entry.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="camera">The camera or entry whose formats are written.</param>
    private static void WriteFormats(Context context, CameraInfo camera)
    {
        // A camera may offer no format that can be captured; it is still listed
        if (camera.Formats.Count == 0)
        {
            context.WriteLine("  Formats:     none that can be captured");
            return;
        }

        // Pad the size and pixel format columns to their longest entry so the formats line up
        context.WriteLine($"  Formats ({camera.Formats.Count}):");
        var sizes = camera.Formats.Select(format => $"{format.Width}x{format.Height}").ToList();
        var sizeWidth = sizes.Max(size => size.Length);
        var pixelWidth = camera.Formats.Max(format => format.PixelFormat.Length);
        for (var i = 0; i < camera.Formats.Count; i++)
        {
            var format = camera.Formats[i];
            var size = sizes[i].PadRight(sizeWidth);
            var pixel = format.PixelFormat.PadRight(pixelWidth);
            context.WriteLine($"    {size}  {pixel}  {FormatFrameRate(format.FramesPerSecond)} fps");
        }
    }

    /// <summary>
    ///     Formats a frame rate with the invariant culture, with at most three decimals and no trailing zeros.
    /// </summary>
    /// <param name="framesPerSecond">The frame rate in frames per second.</param>
    /// <returns>The frame rate text, such as <c>30</c> or <c>29.97</c>.</returns>
    private static string FormatFrameRate(double framesPerSecond) =>
        framesPerSecond.ToString("0.###", CultureInfo.InvariantCulture);
}
