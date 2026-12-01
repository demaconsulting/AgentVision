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
///     One picture file that a snapshot writes, and what to do with the frame before it is saved.
/// </summary>
/// <param name="Path">
///     The file to write. The extension (<c>.png</c>, <c>.jpg</c>, <c>.jpeg</c>, or <c>.bmp</c>) chooses the format.
/// </param>
/// <param name="Options">
///     What to do with the frame for this file: the region to keep, the scale, and the grid overlay, applied in that
///     order (see <see cref="ImageOutputOptions"/>). <see langword="null"/> saves the whole frame as it is. For the
///     snapshot of all cameras only the scale applies, and it shapes the whole composed picture.
/// </param>
public sealed record SnapOutput(string Path, ImageOutputOptions? Options = null);

/// <summary>
///     What a one-shot snapshot should do: which camera, which files to write, and how.
/// </summary>
/// <remarks>
///     All files are made from the same frame, each with its own region, scale, and grid. The values are checked by
///     <see cref="CameraSnapper.Snap"/> before any camera is touched.
/// </remarks>
/// <param name="Camera">
///     The camera to use: its index in the list that <c>CameraEnumerator.Enumerate</c> returns, its name, or the
///     identifier of one of its backend entries (which selects exactly that backend); or
///     <see cref="CameraSnapper.AllCameras"/> (<c>all</c>) for one picture that composes every camera. Windows lists
///     one physical camera once, whichever backends report it, and the camera opens through the preferred backend
///     (Media Foundation, then DirectShow). See <see cref="CameraOpener.Open(string, CameraOpenOptions?)"/> for the rule.
/// </param>
/// <param name="Outputs">The files to write, at least one and at most <see cref="CameraSnapper.MaxOutputs"/>, with different paths.</param>
public sealed record SnapRequest(string Camera, IReadOnlyList<SnapOutput> Outputs)
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SnapRequest"/> class that writes one file.
    /// </summary>
    /// <param name="camera">The camera to use; see <see cref="Camera"/>.</param>
    /// <param name="outputPath">The file to write.</param>
    /// <param name="output">What to do with the frame before it is saved; <see langword="null"/> saves it as it is.</param>
    public SnapRequest(string camera, string outputPath, ImageOutputOptions? output = null)
        : this(camera, [new SnapOutput(outputPath, output)])
    {
    }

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
///     A camera as a snapshot reports it.
/// </summary>
/// <param name="Index">The index of the camera in the list of cameras, or <see langword="null"/> when it is not in it.</param>
/// <param name="Id">The identifier of the backend entry that streamed.</param>
/// <param name="Name">The name of the camera.</param>
/// <param name="Backend">The capture backend that streamed.</param>
/// <param name="Format">The format that the camera streamed in, which can differ from the request.</param>
public sealed record SnapCameraInfo(int? Index, string Id, string Name, string Backend, CameraFormat Format);

/// <summary>
///     One frame that a snapshot used.
/// </summary>
/// <param name="Camera">The camera that delivered the frame: the backend entry that actually streamed.</param>
/// <param name="Width">The width of the full frame in pixels.</param>
/// <param name="Height">The height of the full frame in pixels.</param>
/// <param name="Sequence">The running number of the frame (see <see cref="CameraFrame.Sequence"/>).</param>
/// <param name="CapturedAt">The time at which the frame was received (see <see cref="CameraFrame.CapturedAt"/>).</param>
/// <param name="OpenedNow"><see langword="true"/> when the snapshot had to open the camera first, so it was slow.</param>
public sealed record SnapFrame(
    SnapCameraInfo Camera,
    int Width,
    int Height,
    long Sequence,
    DateTimeOffset CapturedAt,
    bool OpenedNow);

/// <summary>
///     What a one-shot snapshot produced.
/// </summary>
/// <param name="Outputs">
///     The files that were written, in the order of the request. Each reports its size, the region of the frame it
///     shows (in full-frame pixels, <see langword="null"/> for a composed picture), and its mean brightness; test it
///     with <see cref="CameraImage.IsDark(double)"/>: a very dark picture usually means a dark room, a closed privacy
///     shutter, or a covered lens. The pictures are saved in any case.
/// </param>
/// <param name="Frames">
///     The frames that the files were made from: one frame for a camera, whatever the number of files (so every file
///     shows the same moment), and one per camera for the snapshot of all cameras.
/// </param>
/// <param name="RequestedFormat">
///     The format that the request would have opened the camera with, set only by the daemon when the camera was
///     already open in another format (so the capture options of the request were ignored); <see langword="null"/>
///     otherwise.
/// </param>
public sealed record SnapResult(
    IReadOnlyList<SavedImageInfo> Outputs,
    IReadOnlyList<SnapFrame> Frames,
    CameraFormat? RequestedFormat = null);

/// <summary>
///     Takes one picture: opens a camera, lets it warm up, saves one frame as one or several files (each with its
///     own region, scale, and grid), and closes the camera again. For <c>all</c> it composes every camera into one
///     picture.
/// </summary>
/// <remarks>
///     <para>
///         The unit exists so that "take a picture" is one library call and a front-end stays thin. It is the cold
///         path: every call pays the camera's start-up and warm-up time (for all cameras, the time of every camera,
///         one after the other). Applications that need many pictures use <see cref="CameraOpener"/> and keep the
///         <see cref="CameraSession"/>.
///     </para>
///     <para>
///         Everything that can be checked without the camera (the output paths and their extensions, the folders, the
///         output options such as cells against the grid, a pixel crop against the size of the format that will be
///         used) is checked first, so a wrong request fails at once instead of after the warm-up. The camera is
///         always closed, also when a step fails. The type keeps no state besides its source.
///     </para>
/// </remarks>
public sealed class CameraSnapper
{
    /// <summary>
    ///     The camera selector that composes every camera into one picture.
    /// </summary>
    public const string AllCameras = "all";

    /// <summary>
    ///     The most files that one snapshot writes.
    /// </summary>
    public const int MaxOutputs = 16;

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
    ///     Takes one picture and saves it as every file of the request.
    /// </summary>
    /// <param name="request">What to capture and where to save it.</param>
    /// <returns>The files that were written and the frame (or frames) that they were made from.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="request"/>, its <see cref="SnapRequest.Camera"/> or
    ///     <see cref="SnapRequest.Outputs"/>, a path, or its <see cref="SnapRequest.Options"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the camera is empty, there is no output or more than <see cref="MaxOutputs"/>, two outputs name
    ///     the same file, a path is empty or its extension is not supported (the message lists the supported ones), the
    ///     camera name is shared by several cameras, the output options are invalid, or a region or grid is combined
    ///     with <see cref="AllCameras"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is invalid, a cell is outside the grid, or the region does not fit inside the
    ///     picture (a pixel crop is checked against the chosen format before the camera is opened, and every region
    ///     again against the decoded frame).
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder of an output path does not exist.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches the request (or there is no camera at all).</exception>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the camera cannot be opened or offers no usable format; for a camera with several backends,
    ///     when none of them could be opened and delivered a frame (the message names every backend).
    /// </exception>
    /// <exception cref="CameraTimeoutException">
    ///     Thrown when the camera delivers no frame in time (a camera with a second backend tries it first).
    /// </exception>
    /// <exception cref="CameraDisconnectedException">Thrown when the camera fails while it is used.</exception>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <exception cref="IOException">Thrown when a file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when a file may not be written.</exception>
    /// <remarks>
    ///     <para>
    ///         The camera is closed before the method returns or throws. An existing output file is overwritten. All
    ///         files of a camera are made from one frame: the result lists that frame once.
    ///     </para>
    ///     <para>
    ///         With <see cref="AllCameras"/> every camera of <c>CameraEnumerator.Enumerate</c> is opened one after the
    ///         other, one frame of each is taken, and the frames are composed into one labeled picture (see
    ///         <see cref="ImageMontage"/>). It costs the start-up of every camera, and one camera that fails fails the
    ///         whole snapshot.
    ///     </para>
    /// </remarks>
    public SnapResult Snap(SnapRequest request)
    {
        // Step 1: everything that does not need the camera
        ValidateRequest(request);

        // Step 2: choose the camera and the format now, so that a crop outside the picture fails before the warm-up
        var cameras = new CameraEnumerator(_source).Enumerate();
        if (IsAllCameras(request.Camera))
        {
            return SnapAll(request, cameras);
        }

        var camera = NarrowToEntriesThatFit(request, CameraSelector.SelectCamera(cameras, request.Camera));

        // Step 3: open (falling back to another backend of the camera when the preferred one does not open or does
        // not deliver a frame), take one frame, and always close the camera
        using var session = new CameraOpener(_source).OpenWithFirstFrame(camera, request.Options);
        var frame = session.Snapshot();

        // Step 4: decode once, apply every output's options against the real size (the camera may deliver another
        // size than it announced), save each
        var saved = frame.SaveAll(request.Outputs.Select(output => (output.Path, output.Options)));
        return new SnapResult(saved, [DescribeFrame(session, frame, IndexOf(cameras, session.Camera), saved[0], openedNow: true)]);
    }

    /// <summary>
    ///     Says whether a camera selector asks for the composed picture of all cameras.
    /// </summary>
    /// <param name="camera">The selector.</param>
    /// <returns><see langword="true"/> for <see cref="AllCameras"/> in any letter case.</returns>
    public static bool IsAllCameras(string camera) =>
        string.Equals(camera?.Trim(), AllCameras, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Checks everything about a request that does not need a camera.
    /// </summary>
    /// <param name="request">The request to check.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when the request, its camera, outputs, or paths, or its options are null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there is no output or too many, two outputs name the same file, a path is empty or its extension
    ///     is not supported, the output options are invalid, or a region or grid is combined with all cameras.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option or the output options are not valid.</exception>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder of an output path does not exist.</exception>
    /// <remarks>
    ///     The step is shared with the background daemon (<c>DaemonRequestHandler</c>), so that a picture that is
    ///     taken through the daemon is validated by exactly the rules of the one-shot snapshot. It touches no
    ///     camera and writes nothing.
    /// </remarks>
    internal static void ValidateRequest(SnapRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Camera);
        ArgumentNullException.ThrowIfNull(request.Outputs);
        ArgumentNullException.ThrowIfNull(request.Options);
        request.Options.Validate(nameof(request));

        if (request.Outputs.Count == 0)
        {
            throw new ArgumentException("Give at least one output file.", nameof(request));
        }

        if (request.Outputs.Count > MaxOutputs)
        {
            throw new ArgumentException(
                $"At most {MaxOutputs} output files can be made from one snapshot, but {request.Outputs.Count} were given.",
                nameof(request));
        }

        var all = IsAllCameras(request.Camera);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var seen = new List<string>();
        for (var index = 0; index < request.Outputs.Count; index++)
        {
            var output = request.Outputs[index];
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(output.Path);
            ValidateOutputPath(output.Path);

            // The part of the output options that needs no frame: cells against the grid, a valid grid
            var options = output.Options ?? ImageOutputOptions.None;
            options.Validate();
            if (all && (options.Region != null || options.ShowGrid))
            {
                throw new ArgumentException(
                    $"A region (crop, region, or cell) and a grid cannot be used with camera '{AllCameras}': the picture " +
                    "shows every camera. A maximum size or a scale shapes the whole picture.",
                    nameof(request));
            }

            var full = Path.GetFullPath(output.Path);
            if (seen.Any(other => string.Equals(other, full, comparison)))
            {
                throw new ArgumentException($"The output file '{output.Path}' is given more than once.", nameof(request));
            }

            seen.Add(full);
        }
    }

    /// <summary>
    ///     Checks that the pixel crops of a request fit inside the picture that a camera delivers in a format.
    /// </summary>
    /// <param name="request">The request whose regions are checked; any region that is not a pixel rectangle is not checked here.</param>
    /// <param name="camera">The camera, for the message.</param>
    /// <param name="format">The format that the camera streams in.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a crop reaches past the picture.</exception>
    /// <remarks>
    ///     Shared with the background daemon, which checks against the format of the camera that is already open.
    ///     The check is against the announced size; <see cref="CameraFrame.Save"/> checks again against the real one.
    ///     Fractions and cells are relative to the frame and cannot reach past it, so only a pixel rectangle is
    ///     checked.
    /// </remarks>
    internal static void CheckCropFitsFormat(SnapRequest request, CameraInfo camera, CameraFormat format)
    {
        foreach (var output in request.Outputs)
        {
            if (output.Options?.Region is { } region
                && region.TryGetPixels(out var area)
                && ((long)area.X + area.Width > format.Width || (long)area.Y + area.Height > format.Height))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(request),
                    $"The crop area {area} (x,y,width,height) of '{output.Path}' does not fit inside the " +
                    $"{format.Width}x{format.Height} picture that camera '{camera.Name}' will deliver. " +
                    "Choose a smaller area or another size.");
            }
        }
    }

    /// <summary>
    ///     Narrows a camera to the backend entries on which a request's pixel crops can work.
    /// </summary>
    /// <param name="request">The request whose regions are checked.</param>
    /// <param name="camera">The camera, with its alternative backends.</param>
    /// <returns>
    ///     The camera itself when every entry stays, otherwise a copy that keeps only the entries that the opener
    ///     could use and on which the crops fit, in the original order.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when no entry with a usable format can deliver a picture that holds the crops; the message is the
    ///     one for the first such entry.
    /// </exception>
    /// <remarks>
    ///     The check is against the format of the entry that will actually open, not of the first backend that has
    ///     a format: an entry without a usable format is kept (the opener skips it and names its failure), and an
    ///     entry that has a usable format but whose picture is too small for a crop is left out, so that the
    ///     fallback can still reach a backend with a larger picture. When no entry has a usable format the camera
    ///     is returned as it is and the opener reports the failure of every backend.
    /// </remarks>
    private static CameraInfo NarrowToEntriesThatFit(SnapRequest request, CameraInfo camera)
    {
        var kept = new List<CameraInfo>();
        ArgumentOutOfRangeException? firstMisfit = null;
        var anyUsable = false;
        foreach (var entry in camera.Alternatives.Prepend(camera))
        {
            CameraFormat format;
            try
            {
                format = CameraSelector.SelectFormat(entry, request.Options);
            }
            catch (CameraOpenException)
            {
                // Not usable: the opener skips it and reports it, so it stays in the list
                kept.Add(entry);
                continue;
            }

            anyUsable = true;
            try
            {
                CheckCropFitsFormat(request, entry, format);
                kept.Add(entry);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                firstMisfit ??= ex;
            }
        }

        if (!anyUsable || firstMisfit == null)
        {
            return camera;
        }

        // Some usable entry was dropped: when no usable entry is left, the crop is wrong for every backend
        if (!kept.Any(entry => CanStream(request, entry)))
        {
            throw firstMisfit;
        }

        return kept[0] with { Alternatives = kept.Skip(1).Select(entry => entry with { Alternatives = [] }).ToList() };
    }

    /// <summary>
    ///     Says whether an entry of a camera has a format that the request can stream in.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> when the entry has a usable format.</returns>
    private static bool CanStream(SnapRequest request, CameraInfo entry)
    {
        try
        {
            CameraSelector.SelectFormat(entry, request.Options);
            return true;
        }
        catch (CameraOpenException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Describes the frame that a snapshot used.
    /// </summary>
    /// <param name="session">The session that streamed it.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="index">The index of the camera, if known.</param>
    /// <param name="saved">A saved file made from the frame, which knows the size of the full frame.</param>
    /// <param name="openedNow"><see langword="true"/> when the snapshot opened the camera.</param>
    /// <returns>The description.</returns>
    internal static SnapFrame DescribeFrame(CameraSession session, CameraFrame frame, int? index, SavedImageInfo saved, bool openedNow) =>
        new(
            new SnapCameraInfo(index, session.Camera.Id, session.Camera.Name, session.Camera.Backend, session.Format),
            saved.SourceWidth ?? saved.Width,
            saved.SourceHeight ?? saved.Height,
            frame.Sequence,
            frame.CapturedAt,
            openedNow);

    /// <summary>
    ///     Finds the index of a camera in the list of cameras.
    /// </summary>
    /// <param name="cameras">The list.</param>
    /// <param name="camera">The camera, possibly another backend entry of a listed camera.</param>
    /// <returns>The index, or <see langword="null"/> when the camera is not in the list.</returns>
    internal static int? IndexOf(IReadOnlyList<CameraInfo> cameras, CameraInfo camera)
    {
        for (var index = 0; index < cameras.Count; index++)
        {
            if (string.Equals(cameras[index].GroupKeyOrId, camera.GroupKeyOrId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    ///     Composes labeled tiles and saves the picture as every file of the request.
    /// </summary>
    /// <param name="tiles">One tile per camera, in index order.</param>
    /// <param name="outputs">The files; only their scale applies, to the whole composed picture.</param>
    /// <returns>The files that were written; the region and source size are <see langword="null"/>.</returns>
    internal static IReadOnlyList<SavedImageInfo> SaveMontages(IReadOnlyList<MontageTile> tiles, IReadOnlyList<SnapOutput> outputs)
    {
        var saved = new List<SavedImageInfo>(outputs.Count);
        foreach (var output in outputs)
        {
            using var image = ImageMontage.Compose(tiles, output.Options?.Scale, out var brightness);
            image.Save(output.Path);
            saved.Add(new SavedImageInfo(output.Path, image.Width, image.Height, brightness, null, null, null));
        }

        return saved;
    }

    /// <summary>
    ///     Opens every camera one after the other, takes a frame of each, and composes them.
    /// </summary>
    /// <param name="request">The validated request.</param>
    /// <param name="cameras">The cameras, in index order.</param>
    /// <returns>The files and the frame of every camera.</returns>
    /// <exception cref="CameraNotFoundException">Thrown when there is no camera.</exception>
    private SnapResult SnapAll(SnapRequest request, IReadOnlyList<CameraInfo> cameras)
    {
        if (cameras.Count == 0)
        {
            throw new CameraNotFoundException(AllCameras, []);
        }

        // Each camera is opened, read once, decoded, and closed again before the next one is opened
        var tiles = new List<MontageTile>(cameras.Count);
        var frames = new List<SnapFrame>(cameras.Count);
        try
        {
            for (var index = 0; index < cameras.Count; index++)
            {
                using var session = new CameraOpener(_source).OpenWithFirstFrame(cameras[index], request.Options);
                var frame = session.Snapshot();
                var image = frame.ToImage();
                tiles.Add(new MontageTile($"{index}: {cameras[index].Name}", image));
                frames.Add(DescribeFrame(session, frame, index, new SavedImageInfo(string.Empty, image.Width, image.Height, 0, null, null, null), openedNow: true));
            }

            return new SnapResult(SaveMontages(tiles, request.Outputs), frames);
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
