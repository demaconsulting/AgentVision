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

using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Capture;

/// <summary>
///     One frame that a <see cref="CameraSession"/> holds: the encoded picture and when it arrived.
/// </summary>
/// <remarks>
///     <para>
///         A frame is immutable, so a snapshot taken by one thread can be handed to others and kept for as long as
///         needed; the session replaces its latest frame with a new object and never changes one that it gave out.
///         Keeping the frame encoded makes taking a snapshot nearly free; the cost of decoding is paid only by
///         callers that need pixels (<see cref="ToImage"/>), and a daemon can forward the encoded bytes as they are.
///     </para>
///     <para>
///         The type is thread-safe: all of its members only read immutable state.
///     </para>
/// </remarks>
public sealed class CameraFrame
{
    /// <summary>
    ///     The monotonic timestamp (see <see cref="TimeProvider.GetTimestamp"/>) at which the frame arrived.
    /// </summary>
    private readonly long _arrivedTimestamp;

    /// <summary>
    ///     The clock that measured the arrival and measures the age.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraFrame"/> class.
    /// </summary>
    /// <param name="sequence">The running number of the frame as the camera reports it.</param>
    /// <param name="data">The bytes of the encoded image file. Not copied: the frame takes ownership.</param>
    /// <param name="arrivedTimestamp">The monotonic timestamp at which the frame arrived.</param>
    /// <param name="capturedAt">The wall-clock time at which the frame arrived.</param>
    /// <param name="timeProvider">The clock that produced <paramref name="arrivedTimestamp"/> and measures the age.</param>
    internal CameraFrame(long sequence, ReadOnlyMemory<byte> data, long arrivedTimestamp, DateTimeOffset capturedAt, TimeProvider timeProvider)
    {
        _time = timeProvider;
        Sequence = sequence;
        EncodedData = data;
        _arrivedTimestamp = arrivedTimestamp;
        CapturedAt = capturedAt;
    }

    /// <summary>
    ///     Gets the running number of the frame, as reported by the camera.
    /// </summary>
    /// <remarks>
    ///     Two snapshots with the same sequence number are the same frame, so a caller can tell whether a new
    ///     frame has arrived between two snapshots. The numbers are assigned by the camera source and increase with
    ///     every frame; a frame that the source never delivered (the library only keeps the latest one) leaves a gap.
    /// </remarks>
    public long Sequence { get; }

    /// <summary>
    ///     Gets the wall-clock time at which the library received the frame.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The time is taken when the frame handler of this process received the frame from the capture library
    ///         and is fixed from then on. It does not include what happens before that: the exposure of the sensor, the
    ///         transfer over USB, and the work of the driver, which the library cannot observe. The frame is therefore
    ///         older than this time says by that latency, which is typically up to one frame period (about 33 to 50 ms
    ///         at 20 to 30 frames per second) plus a bounded jitter of the transfer.
    ///     </para>
    ///     <para>
    ///         Use <see cref="Age"/>, not the difference to the current time that you compute yourself, to judge how
    ///         old a frame is: the age is measured with a monotonic clock that a change of the system time cannot
    ///         disturb.
    ///     </para>
    /// </remarks>
    public DateTimeOffset CapturedAt { get; }

    /// <summary>
    ///     Gets how long ago the frame arrived in this process, measured with a monotonic clock when the property is read.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The age is the current time minus <see cref="CapturedAt"/>, where <see cref="CapturedAt"/> is the moment
    ///         at which the frame handler of this process received the frame. It is not fixed when the frame is created,
    ///         so it keeps growing for as long as the caller holds the frame: the time that the caller spends decoding
    ///         (<see cref="ToImage"/>: roughly 0.1 to 0.4 seconds at 1080p and up to about a second at 4K), saving, or waiting is part of the
    ///         age. Read it right after <see cref="CameraSession.Snapshot"/> to judge whether the frame is fresh: then
    ///         it is at most about one camera frame period (see <see cref="Cameras.CameraFormat.FramesPerSecond"/>) plus
    ///         the time that the snapshot itself took.
    ///     </para>
    ///     <para>
    ///         Like <see cref="CapturedAt"/>, the age excludes the latency before the frame reached the library
    ///         (exposure, USB transfer, and driver), which cannot be observed from the process.
    ///     </para>
    /// </remarks>
    public TimeSpan Age => _time.GetElapsedTime(_arrivedTimestamp);

    /// <summary>
    ///     Gets the bytes of the frame as a complete JPEG, PNG, or BMP image file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The format follows the camera format that the session streams in (see
    ///         <see cref="CameraSession.Format"/> and <see cref="Cameras.CameraFormat.PixelFormat"/>): a camera that
    ///         streams JPEG or PNG delivers its frames as the device encoded them, and every other pixel
    ///         format, such as <c>YUYV</c> or <c>NV12</c>, is converted to an uncompressed 24-bit BMP. Use the bytes
    ///         as they are to write the file or to send it on without decoding; use <see cref="ToImage"/> when pixels
    ///         are needed (to crop, scale, or draw a grid, which <see cref="Imaging.ImageOutputOptions"/> does).
    ///     </para>
    ///     <para>
    ///         The memory is shared by every holder of the frame and must be treated as read-only.
    ///     </para>
    /// </remarks>
    public ReadOnlyMemory<byte> EncodedData { get; }

    /// <summary>
    ///     Decodes the frame into an image that can be cropped and saved.
    /// </summary>
    /// <returns>A new image owned by the caller, who must dispose it.</returns>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <remarks>
    ///     Decoding costs time that grows with the pixel count: it takes roughly 0.1 to 0.4 seconds for a
    ///     1080p JPEG and up to about a second for 4K, depending on the machine and its load. It is done on demand and on the calling
    ///     thread, never in the camera's capture thread, and each call decodes again and returns an independent
    ///     image. The cost is paid after the snapshot, so the <see cref="Age"/> of the frame grows by the same time:
    ///     take the snapshot, read what is needed from the frame, then decode. A caller that needs pixels only at
    ///     a lower resolution should open the camera at that resolution (see <see cref="CameraOpenOptions"/>).
    /// </remarks>
    public CameraImage ToImage() => CameraImage.Decode(EncodedData);

    /// <summary>
    ///     Decodes the frame, applies the output options, and saves the result as an image file: the one-call way to
    ///     write a picture of a frame.
    /// </summary>
    /// <param name="path">
    ///     The file to write. The extension chooses the format: <c>.png</c>, <c>.jpg</c> or <c>.jpeg</c> (JPEG), or
    ///     <c>.bmp</c>, in any letter case. An existing file is overwritten and the folder must exist.
    /// </param>
    /// <param name="options">
    ///     What to do with the frame before it is saved: the region to keep, the scale, and the grid overlay, applied
    ///     in that order (see <see cref="ImageOutputOptions"/>). <see langword="null"/> saves the whole frame as it
    ///     is.
    /// </param>
    /// <returns>
    ///     The file, the size of the saved picture, its mean brightness before the grid, and the region and size of
    ///     the frame that it shows (see <see cref="SavedImageInfo"/>); the region and the frame size are always given.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is empty or its extension is not supported (the message lists the
    ///     supported ones), or the output options are invalid. A bad path or option is reported before the frame is
    ///     decoded.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the region does not fit inside the decoded frame.</exception>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, for example when the folder is missing.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be written.</exception>
    /// <remarks>
    ///     <para>
    ///         The options apply to the real decoded size of the frame, because a camera can deliver another size than
    ///         it announced. The decoded image and the rendered picture are disposed before the method returns or
    ///         throws, and the file is closed on every path, so nothing stays open after a failure. Decoding costs
    ///         time (see <see cref="ToImage"/>), so call <see cref="ToImage"/> once and use
    ///         <see cref="ImageOutputOptions.Apply"/> when several pictures of one frame are needed.
    ///     </para>
    ///     <para>
    ///         The method is the single place that the library, the one-shot snapshot, and the daemon use to turn a
    ///         frame into a file, so a picture is the same whichever way it was taken.
    ///     </para>
    /// </remarks>
    public SavedImageInfo Save(string path, ImageOutputOptions? options = null)
    {
        // Step 1: everything that needs no pixels, so that a mistake fails before the costly decode
        var output = CheckOutput(path, options);

        // Step 2: decode, apply the options, save; the intermediates are released on every path
        using var image = ToImage();
        return SaveRendered(image, path, output);
    }

    /// <summary>
    ///     Decodes the frame once and saves it as several pictures, each with its own path and options: the way to
    ///     make an overview and zoomed details of exactly the same moment.
    /// </summary>
    /// <param name="outputs">
    ///     The files and what to do with the frame for each (region, scale, grid; <see langword="null"/> saves the whole
    ///     frame as it is). Every path and every option is checked before the frame is decoded.
    /// </param>
    /// <returns>One description per file, in the order of <paramref name="outputs"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="outputs"/> or a path is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a path is empty or its extension is not supported, or the options are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a region does not fit inside the decoded frame.</exception>
    /// <exception cref="InvalidDataException">Thrown when the frame is damaged and cannot be decoded.</exception>
    /// <exception cref="IOException">Thrown when a file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when a file may not be written.</exception>
    /// <remarks>
    ///     <para>
    ///         Decoding costs time (see <see cref="ToImage"/>) and is paid once, however many pictures are saved, which is
    ///         why this is better than calling <see cref="Save(string, ImageOutputOptions?)"/> several times. The files are
    ///         written in order; when one fails, the earlier files stay on disk and the exception is thrown.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<SavedImageInfo> SaveAll(IEnumerable<(string Path, ImageOutputOptions? Options)> outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        var checkedOutputs = outputs.Select(output => (output.Path, Options: CheckOutput(output.Path, output.Options))).ToList();

        using var image = ToImage();
        return checkedOutputs.Select(output => SaveRendered(image, output.Path, output.Options)).ToList();
    }

    /// <summary>
    ///     Checks a path and output options without decoding anything.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="options">The options, or <see langword="null"/> for none.</param>
    /// <returns>The options to apply.</returns>
    private static ImageOutputOptions CheckOutput(string path, ImageOutputOptions? options)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("The output path must not be empty.", nameof(path));
        }

        if (!CameraImage.TryGetFormat(path, out _))
        {
            throw new ArgumentException(
                $"The output file '{path}' has an extension that is not supported. Use .png, .jpg, .jpeg, or .bmp.",
                nameof(path));
        }

        var output = options ?? ImageOutputOptions.None;
        output.Validate();
        return output;
    }

    /// <summary>
    ///     Applies the options to a decoded frame and saves the result.
    /// </summary>
    /// <param name="image">The decoded frame.</param>
    /// <param name="path">The file to write.</param>
    /// <param name="output">The checked options.</param>
    /// <returns>The description of the file.</returns>
    private static SavedImageInfo SaveRendered(CameraImage image, string path, ImageOutputOptions output)
    {
        using var rendered = output.Apply(image);
        rendered.Image.Save(path);

        return new SavedImageInfo(
            path,
            rendered.Image.Width,
            rendered.Image.Height,
            rendered.MeanBrightness,
            rendered.Region,
            rendered.SourceWidth,
            rendered.SourceHeight);
    }
}
