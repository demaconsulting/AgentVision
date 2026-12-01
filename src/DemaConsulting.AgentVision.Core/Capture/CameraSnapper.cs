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

using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Capture;

/// <summary>
///     What a one-shot snapshot should do: which camera, where to save, and how.
/// </summary>
/// <remarks>
///     The values are checked by <see cref="CameraSnapper.Snap"/> before any camera is touched.
/// </remarks>
/// <param name="Camera">
///     The camera to use: its index in the list that <c>CameraEnumerator.Enumerate</c> returns, its name, or the
///     identifier of one of its backend entries. Windows lists one physical camera once, whichever backends report it,
///     and the camera opens through the preferred backend (Media Foundation, then DirectShow); the identifier of a
///     backend entry selects exactly that backend. See
///     <see cref="CameraOpener.Open(string, CameraOpenOptions?)"/> for the rule.
/// </param>
/// <param name="OutputPath">
///     The file to write. The extension (<c>.png</c>, <c>.jpg</c>, <c>.jpeg</c>, or <c>.bmp</c>) chooses the format.
/// </param>
public sealed record SnapRequest(string Camera, string OutputPath)
{
    /// <summary>
    ///     Gets what to do with the frame before it is saved: the region to keep, the scale, and the grid overlay.
    ///     The default saves the whole frame as it is.
    /// </summary>
    /// <remarks>
    ///     The steps run in the order region, scale, grid (see <see cref="ImageOutputOptions"/>). A region that is a
    ///     pixel rectangle is checked against the chosen capture format before the camera is opened; every region is
    ///     checked again against the decoded frame, which is what counts.
    /// </remarks>
    public ImageOutputOptions Output { get; init; } = ImageOutputOptions.None;

    /// <summary>
    ///     Gets the format request (the capture size and frame rate), warm-up, and timeouts. The defaults suit a
    ///     typical webcam.
    /// </summary>
    /// <remarks>
    ///     The capture format is decided when a camera is opened. For a one-shot snapshot, which opens the camera
    ///     itself, the request always applies; the background daemon applies it only to a camera it opens.
    /// </remarks>
    public CameraOpenOptions Options { get; init; } = new();
}

/// <summary>
///     What a one-shot snapshot produced.
/// </summary>
/// <param name="OutputPath">The file that was written, as it was requested.</param>
/// <param name="Width">The width of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="Height">The height of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="SourceWidth">The width in pixels of the full frame that the picture was made from.</param>
/// <param name="SourceHeight">The height in pixels of the full frame that the picture was made from.</param>
/// <param name="Region">
///     The region of the full frame that the picture shows, in full-frame pixels; the whole frame when no region was
///     selected. Given as a crop, it reproduces the picture.
/// </param>
/// <param name="MeanBrightness">
///     The mean brightness of the saved picture from 0 (black) to 1 (white), measured before the grid was drawn (see
///     <see cref="RenderedImage.MeanBrightness"/>). Test it with <see cref="CameraImage.IsDark(double)"/>: a very dark
///     picture usually means a dark room, a closed privacy shutter, or a covered lens. The picture is saved in any
///     case.
/// </param>
/// <param name="Camera">
///     The camera that was used: the backend entry that actually streamed, which is an entry from
///     <see cref="CameraInfo.Alternatives"/> when the preferred backend could not be opened or delivered no frame.
/// </param>
/// <param name="Format">The format that the camera streamed in, which can differ from the request.</param>
public sealed record SnapResult(
    string OutputPath,
    int Width,
    int Height,
    int SourceWidth,
    int SourceHeight,
    CropRectangle Region,
    double MeanBrightness,
    CameraInfo Camera,
    CameraFormat Format);

/// <summary>
///     Takes one picture: opens a camera, lets it warm up, saves one frame (with the optional region, scale, and
///     grid of the output options), and closes the camera again.
/// </summary>
/// <remarks>
///     <para>
///         The unit exists so that "take a picture" is one library call and a front-end stays thin. It is the cold
///         path: every call pays the camera's start-up and warm-up time. Applications that
///         need many pictures use <see cref="CameraOpener"/> and keep the <see cref="CameraSession"/>.
///     </para>
///     <para>
///         Everything that can be checked without the camera (the output path and its extension, the folder, the
///         output options such as cells against the grid, a pixel crop against the size of the format that will be
///         used) is checked first, so a wrong request
///         fails at once instead of after the warm-up. The camera is always closed, also when a step fails. The type
///         keeps no state besides its source.
///     </para>
/// </remarks>
public sealed class CameraSnapper
{
    /// <summary>
    ///     The source that lists and opens the cameras.
    /// </summary>
    private readonly ICameraSource _source;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraSnapper"/> class that uses the cameras of the host.
    /// </summary>
    public CameraSnapper()
        : this(new FlashCapCameraSource())
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraSnapper"/> class that uses the cameras of a source.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public CameraSnapper(ICameraSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
    }

    /// <summary>
    ///     Takes one picture and saves it.
    /// </summary>
    /// <param name="request">What to capture and where to save it.</param>
    /// <returns>The file that was written and the size and camera it came from.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="request"/>, its <see cref="SnapRequest.Camera"/> or
    ///     <see cref="SnapRequest.OutputPath"/>, its <see cref="SnapRequest.Options"/>, or its
    ///     <see cref="SnapRequest.Output"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the camera or output path is empty, the output extension is not supported (the message lists the
    ///     supported ones), the camera name is shared by several cameras, or the output options are
    ///     invalid (the grid is the invalid default value with no columns or rows).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is invalid, a cell is outside the grid, or the region does not fit inside the
    ///     picture (a pixel crop is checked against the chosen format before the camera is opened, and every region
    ///     again against the decoded frame).
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder of the output path does not exist.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches the request.</exception>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the camera cannot be opened or offers no usable format; for a camera with several backends,
    ///     when none of them could be opened and delivered a frame (the message names every backend).
    /// </exception>
    /// <exception cref="CameraTimeoutException">
    ///     Thrown when the camera delivers no frame in time (a camera with a second backend tries it first).
    /// </exception>
    /// <exception cref="CameraDisconnectedException">Thrown when the camera fails while it is used.</exception>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be written.</exception>
    /// <remarks>
    ///     The camera is closed before the method returns or throws. An existing output file is overwritten.
    /// </remarks>
    public SnapResult Snap(SnapRequest request)
    {
        // Step 1: everything that does not need the camera
        ValidateRequest(request);

        // Step 2: choose the camera and the format now, so that a crop outside the picture fails before the warm-up
        var cameras = new CameraEnumerator(_source).Enumerate();
        var camera = CameraSelector.SelectCamera(cameras, request.Camera);
        var format = CameraSelector.SelectFormat(camera, request.Options);
        CheckCropFitsFormat(request, camera, format);

        // Step 3: open (falling back to another backend of the camera when the preferred one does not open or does
        // not deliver a frame), take one frame, and always close the camera
        using var session = new CameraOpener(_source).OpenWithFirstFrame(camera, request.Options);
        var frame = session.Snapshot();

        // Step 4: decode, apply the output options against the real size (the camera may deliver another size than it
        // announced), save
        var saved = SaveFrame(frame, request.Output, request.OutputPath);

        return new SnapResult(
            request.OutputPath,
            saved.Width,
            saved.Height,
            saved.SourceWidth,
            saved.SourceHeight,
            saved.Region,
            saved.MeanBrightness,
            session.Camera,
            session.Format);
    }

    /// <summary>
    ///     Checks everything about a request that does not need a camera.
    /// </summary>
    /// <param name="request">The request to check.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when the request, its camera or output path, its options, or its output options are null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the output path is empty or its extension is not supported, or the output options are invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option or the output options are not valid.</exception>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder of the output path does not exist.</exception>
    /// <remarks>
    ///     The step is shared with the background daemon (<c>DaemonRequestHandler</c>), so that a picture that is
    ///     taken through the daemon is validated by exactly the rules of the one-shot snapshot. It touches no
    ///     camera and writes nothing.
    /// </remarks>
    internal static void ValidateRequest(SnapRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Camera);
        ArgumentNullException.ThrowIfNull(request.OutputPath);
        ArgumentNullException.ThrowIfNull(request.Options);

        request.Options.Validate(nameof(request));
        ArgumentNullException.ThrowIfNull(request.Output);
        ValidateOutputPath(request.OutputPath);

        // The part of the output options that needs no frame: cells against the grid, a valid grid
        request.Output.Validate();
    }

    /// <summary>
    ///     Checks that the pixel crop of a request fits inside the picture that a camera delivers in a format.
    /// </summary>
    /// <param name="request">The request whose region is checked; any region that is not a pixel rectangle is not checked here.</param>
    /// <param name="camera">The camera, for the message.</param>
    /// <param name="format">The format that the camera streams in.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the crop reaches past the picture.</exception>
    /// <remarks>
    ///     Shared with the background daemon, which checks against the format of the camera that is already open.
    ///     The check is against the announced size; <see cref="SaveFrame"/> checks again against the real one.
    ///     Fractions and cells are relative to the frame and cannot reach past it, so only a pixel rectangle is
    ///     checked.
    /// </remarks>
    internal static void CheckCropFitsFormat(SnapRequest request, CameraInfo camera, CameraFormat format)
    {
        if (request.Output.Region is { } region
            && region.TryGetPixels(out var area)
            && ((long)area.X + area.Width > format.Width || (long)area.Y + area.Height > format.Height))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                $"The crop area {area} (x,y,width,height) does not fit inside the {format.Width}x{format.Height} " +
                $"picture that camera '{camera.Name}' will deliver. Choose a smaller area or another size.");
        }
    }

    /// <summary>
    ///     Decodes a frame, applies the output options, and saves the result as the file that the extension names.
    /// </summary>
    /// <param name="frame">The frame to save.</param>
    /// <param name="output">What to do with the frame: select the region, scale it, draw the grid.</param>
    /// <param name="outputPath">The file to write; an existing file is overwritten.</param>
    /// <returns>
    ///     The size of the saved picture, the size of the full frame, the region of the frame that the picture shows
    ///     in full-frame pixels, and the mean brightness of the saved picture before the grid (0 to 1).
    /// </returns>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <exception cref="ArgumentException">Thrown when the output options are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the region does not fit the decoded frame.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be written.</exception>
    /// <remarks>
    ///     The options are applied to the real decoded size, because a camera can deliver another size than it
    ///     announced. This is the one place that decodes, applies the options, and saves; it is shared with the
    ///     background daemon, so that a picture is identical whether it comes from a camera that was just opened or
    ///     from one that has been hot for hours.
    /// </remarks>
    internal static (int Width, int Height, int SourceWidth, int SourceHeight, CropRectangle Region, double MeanBrightness) SaveFrame(
        CameraFrame frame,
        ImageOutputOptions output,
        string outputPath)
    {
        using var image = frame.ToImage();
        using var rendered = output.Apply(image);
        rendered.Image.Save(outputPath);
        return (rendered.Image.Width, rendered.Image.Height, rendered.SourceWidth, rendered.SourceHeight, rendered.Region, rendered.MeanBrightness);
    }

    /// <summary>
    ///     Checks the output path without touching the camera.
    /// </summary>
    /// <param name="outputPath">The path to check.</param>
    /// <exception cref="ArgumentException">Thrown when the path is empty or the extension is not supported.</exception>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder of the path does not exist.</exception>
    private static void ValidateOutputPath(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("The output path must not be empty.", nameof(outputPath));
        }

        if (!CameraImage.TryGetFormat(outputPath, out _))
        {
            throw new ArgumentException(
                $"The output file '{outputPath}' has an extension that is not supported. Use .png, .jpg, .jpeg, or .bmp.",
                nameof(outputPath));
        }

        // A missing folder would only surface after the warm-up, when the picture is saved
        var folder = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
        {
            throw new DirectoryNotFoundException($"The folder '{folder}' of the output file does not exist.");
        }
    }
}
