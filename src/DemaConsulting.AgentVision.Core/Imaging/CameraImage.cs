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
using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     A decoded picture from a camera: its pixels can be cropped, scaled, given a labeled grid, and saved as PNG,
///     JPEG, or BMP.
/// </summary>
/// <remarks>
///     <para>
///         The type is the library's own image type: it hides the imaging library behind it, so no type of that
///         library appears in the public API. An image owns its pixels, so it must be disposed when it is no
///         longer needed; cropping, scaling, and drawing a grid return a new image that owns its own pixels and
///         that is independent of the source image.
///     </para>
///     <para>
///         An image is not thread-safe: do not use one instance from several threads at once. Different
///         instances, including a source image and its crops, may be used from different threads.
///     </para>
/// </remarks>
public sealed class CameraImage : IDisposable
{
    /// <summary>
    ///     The mean brightness below which a picture counts as very dark: 8% of full scale.
    /// </summary>
    /// <remarks>
    ///     A picture of a lit room has a mean far above this, and the picture of a camera whose lens is covered, or of a
    ///     dark room, is well below it, because a camera's own noise floor and the compression of the frame leave a
    ///     fully dark scene at a few percent. Eight percent (a mean level of about 20 out of 255) sits between the two,
    ///     so the dark pictures are flagged and a picture of a dimly lit scene is not.
    /// </remarks>
    public const double DarkThreshold = 0.08;

    /// <summary>
    ///     The most samples that the brightness measurement takes along each side of the picture.
    /// </summary>
    private const int BrightnessSamplesPerSide = 64;

    /// <summary>
    ///     The quality that JPEG files are saved with: high enough that text and faces stay legible, far
    ///     smaller than lossless.
    /// </summary>
    private const int JpegQuality = 90;

    /// <summary>
    ///     The pixels of the image, or <see langword="null"/> after the image is disposed.
    /// </summary>
    private Surface? _surface;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraImage"/> class that owns the given pixels.
    /// </summary>
    /// <param name="surface">The decoded pixels. The image takes ownership.</param>
    private CameraImage(Surface surface)
    {
        _surface = surface;
        Width = surface.Width;
        Height = surface.Height;
    }

    /// <summary>
    ///     Wraps pixels that were composed inside the library into an image.
    /// </summary>
    /// <param name="surface">The pixels. The image takes ownership.</param>
    /// <returns>The image.</returns>
    internal static CameraImage FromSurface(Surface surface) => new(surface);

    /// <summary>
    ///     Gets the pixels for the library units that compose pictures.
    /// </summary>
    /// <returns>The pixels, which stay owned by this image.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    internal Surface GetPixels() => GetSurface();

    /// <summary>
    ///     Gets the width of the image in pixels. The value is fixed when the image is created and stays available after
    ///     the image is disposed.
    /// </summary>
    public int Width { get; }

    /// <summary>
    ///     Gets the height of the image in pixels. The value is fixed when the image is created and stays available
    ///     after the image is disposed.
    /// </summary>
    public int Height { get; }

    /// <summary>
    ///     Decodes the bytes of an image file, such as the encoded data of a captured frame.
    /// </summary>
    /// <param name="encoded">The complete bytes of a JPEG, PNG, or BMP file.</param>
    /// <returns>The decoded image. The caller must dispose it.</returns>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the bytes are not a supported image or are damaged (for example a frame cut short). A
    ///     JPEG that lacks Huffman tables, as many webcams send, is repaired and decodes normally.
    /// </exception>
    /// <remarks>
    ///     This is the way to load a picture that did not come from a <see cref="Capture.CameraFrame"/>, for example
    ///     the file that a daemon wrote for <c>DaemonClient.Snap</c>, so that it can be cropped, scaled, or given a
    ///     grid. Decoding costs time in proportion to the pixel count: see <see cref="Capture.CameraFrame.ToImage"/>.
    /// </remarks>
    public static CameraImage Decode(ReadOnlyMemory<byte> encoded) => new(FrameDecoder.Decode(encoded));

    /// <summary>
    ///     Determines the image file format that a path asks for, from its extension.
    /// </summary>
    /// <param name="path">A file path or name. May be null or empty, which has no format.</param>
    /// <param name="format">
    ///     When the method returns <see langword="true"/>, the format of the file; otherwise
    ///     <see cref="ImageFileFormat.Png"/>.
    /// </param>
    /// <returns>
    ///     <see langword="true"/> when the extension is <c>.png</c>, <c>.jpg</c>, <c>.jpeg</c>, or <c>.bmp</c>
    ///     (any letter case); otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     <see cref="CameraImage.Save(string)"/> and the snapper validate the extension themselves and report an
    ///     unsupported one with an exception before a picture is taken.
    /// </remarks>
    internal static bool TryGetFormat(string? path, out ImageFileFormat format)
    {
        // A missing or extension-less path has no format
        var extension = string.IsNullOrEmpty(path) ? string.Empty : Path.GetExtension(path);
        switch (extension.ToLowerInvariant())
        {
            case ".png":
                format = ImageFileFormat.Png;
                return true;
            case ".jpg":
            case ".jpeg":
                format = ImageFileFormat.Jpeg;
                return true;
            case ".bmp":
                format = ImageFileFormat.Bmp;
                return true;
            default:
                format = ImageFileFormat.Png;
                return false;
        }
    }

    /// <summary>
    ///     Copies a rectangular region of the image into a new image.
    /// </summary>
    /// <param name="area">The region to copy, in pixels from the top-left corner of this image.</param>
    /// <returns>A new image of the size of the region. The caller must dispose it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the region has a negative position, a width or height that is not positive, or does not
    ///     lie completely inside the image. The message names the region and the size of the image.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    /// <remarks>
    ///     The result owns its own pixels, so changing or disposing either image never affects the other.
    /// </remarks>
    public CameraImage Crop(CropRectangle area)
    {
        var surface = GetSurface();

        // Check the region first so that the message names the region and the image, which the imaging
        // library's own message does not
        if (area.X < 0 || area.Y < 0 || area.Width <= 0 || area.Height <= 0
            || (long)area.X + area.Width > Width || (long)area.Y + area.Height > Height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(area),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The crop area {0} (x,y,width,height) does not fit inside the {1}x{2} image: " +
                    "x and y must not be negative, width and height must be positive, and the area must not extend " +
                    "past the right or bottom edge.",
                    area,
                    Width,
                    Height));
        }

        return new CameraImage(surface.Crop(area.X, area.Y, area.Width, area.Height));
    }

    /// <summary>
    ///     Shrinks the picture to a size, resampling it, into a new image.
    /// </summary>
    /// <param name="width">The width of the result in pixels, from 1 to 8192.</param>
    /// <param name="height">The height of the result in pixels, from 1 to 8192.</param>
    /// <returns>A new image of the requested size. The caller must dispose it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the width or the height is below 1 or above the largest picture size that the imaging library
    ///     supports (8192); the message names the requested size.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    /// <remarks>
    ///     <para>
    ///         A side that shrinks is averaged over the pixels it covers (so thin features fade instead of
    ///         disappearing), and a side that grows is interpolated smoothly. The result owns its own pixels; when
    ///         the size is unchanged it is an exact copy. The aspect ratio is not preserved by this method: callers
    ///         choose the size, normally with <see cref="ImageScale"/>.
    ///     </para>
    /// </remarks>
    public CameraImage Scale(int width, int height)
    {
        var surface = GetSurface();

        // Check the size first so that the message names the request, which the imaging library's own message does not
        if (width < 1 || height < 1 || width > Surface.MaxDimension || height > Surface.MaxDimension)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The size {0}x{1} is not valid: width and height must be from 1 to {2} pixels.",
                    width,
                    height,
                    Surface.MaxDimension));
        }

        return new CameraImage(surface.Resize(width, height, ResamplingMode.Auto));
    }

    /// <summary>
    ///     Draws the labeled grid over a copy of the picture.
    /// </summary>
    /// <param name="grid">The grid, which is defined over the full frame.</param>
    /// <param name="visibleRegion">
    ///     The part of the full frame that this picture shows, in full-frame pixels: the whole frame
    ///     (<c>0,0,frameWidth,frameHeight</c>) when the picture is the whole frame, whatever its scale.
    /// </param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <returns>
    ///     A new image of the same size as this picture, with the grid lines and the cell names drawn over it. The
    ///     caller must dispose it.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the visible region is not inside the frame, the frame size is not positive, or the frame is
    ///     smaller than the grid.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the grid is the invalid default value.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    /// <remarks>
    ///     <para>
    ///         Lines and names are those of the full frame, mapped to the picture through the visible region, so
    ///         the names do not change with the region or the scale; only the boundaries strictly inside the
    ///         picture are drawn. This picture is not changed.
    ///     </para>
    /// </remarks>
    public CameraImage DrawGrid(ImageGrid grid, CropRectangle visibleRegion, int frameWidth, int frameHeight)
    {
        var surface = GetSurface();

        // The region must lie inside the frame, and the frame must have a pixel for every cell
        if (frameWidth < 1 || frameHeight < 1 || visibleRegion.X < 0 || visibleRegion.Y < 0
            || visibleRegion.Width <= 0 || visibleRegion.Height <= 0
            || (long)visibleRegion.X + visibleRegion.Width > frameWidth
            || (long)visibleRegion.Y + visibleRegion.Height > frameHeight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(visibleRegion),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The visible region {0} (x,y,width,height) does not fit inside the {1}x{2} frame.",
                    visibleRegion,
                    frameWidth,
                    frameHeight));
        }

        grid.CheckFrame(frameWidth, frameHeight);

        // Draw on a copy, so that this picture stays what it was; release the copy if drawing fails
        var copy = surface.Clone();
        try
        {
            GridOverlay.Draw(copy, grid, visibleRegion, frameWidth, frameHeight);
            return new CameraImage(copy);
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Measures how bright the picture is, as the mean luminance of a grid of sample pixels.
    /// </summary>
    /// <returns>
    ///     The mean brightness from 0 (black) to 1 (white), the weighted average of the red, green, and blue values
    ///     of the sampled pixels (Rec. 601 weights, 0.299, 0.587, and 0.114, applied to the stored values without
    ///     gamma correction) divided by 255.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    /// <remarks>
    ///     The measurement is cheap and does not depend on the picture size: it reads at most 64 by 64 pixels spread
    ///     evenly over the picture (every pixel of a smaller picture), so even a 4K picture costs a few thousand
    ///     reads. Being a sample, it can differ slightly from the mean of every pixel, which is good enough to tell
    ///     a dark picture from a lit one; compare it with <see cref="DarkThreshold"/> through
    ///     <see cref="IsDark(double)"/>. The result is the same for the same pixels. The image is not changed.
    /// </remarks>
    public double MeasureBrightness()
    {
        var surface = GetSurface();

        // Sample the centers of an even grid of at most 64 x 64 cells; a smaller picture is read pixel by pixel
        var columns = Math.Min(Width, BrightnessSamplesPerSide);
        var rows = Math.Min(Height, BrightnessSamplesPerSide);
        var total = 0.0;
        for (var row = 0; row < rows; row++)
        {
            var y = (int)((((2L * row) + 1) * Height) / (2L * rows));
            for (var column = 0; column < columns; column++)
            {
                var x = (int)((((2L * column) + 1) * Width) / (2L * columns));
                var pixel = surface[x, y];
                total += (0.299 * pixel.R) + (0.587 * pixel.G) + (0.114 * pixel.B);
            }
        }

        return total / ((double)columns * rows * 255.0);
    }

    /// <summary>
    ///     Tells whether a mean brightness is so low that the picture is very dark.
    /// </summary>
    /// <param name="meanBrightness">The mean brightness from 0 to 1, as <see cref="MeasureBrightness"/> returns it.</param>
    /// <returns>
    ///     <see langword="true"/> when <paramref name="meanBrightness"/> is below <see cref="DarkThreshold"/> (8% of
    ///     full scale); otherwise <see langword="false"/>. A value that is not a number is not dark.
    /// </returns>
    /// <remarks>
    ///     A very dark picture usually means that the room is dark, a privacy shutter is closed, or the lens is
    ///     covered; the picture itself is still valid.
    /// </remarks>
    public static bool IsDark(double meanBrightness) => meanBrightness < DarkThreshold;

    /// <summary>
    ///     Saves the image to a file, in the format that the file extension names.
    /// </summary>
    /// <param name="path">
    ///     The file to write: <c>.png</c>, <c>.jpg</c>, <c>.jpeg</c>, or <c>.bmp</c> (any letter case). An
    ///     existing file is overwritten. The directory must exist.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is empty or its extension is not supported; the message lists the
    ///     supported extensions.
    /// </exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, for example when the directory is missing.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be written.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    public void Save(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var surface = GetSurface();

        // The extension is the only statement of the wanted format, so an unknown one must fail loudly
        if (!TryGetFormat(path, out var format))
        {
            throw new ArgumentException(
                $"The output file '{path}' has an extension that is not supported. Use .png, .jpg, .jpeg, or .bmp.",
                nameof(path));
        }

        // Write through a file stream that is closed on every path, so a failed save never holds the file open
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        Write(surface, stream, format);
    }

    /// <summary>
    ///     Writes the image to a stream in the given format.
    /// </summary>
    /// <param name="stream">The writable stream that receives the complete image file. It is not closed.</param>
    /// <param name="format">The file format to write.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="format"/> is not a defined format.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    public void Save(Stream stream, ImageFileFormat format)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Write(GetSurface(), stream, format);
    }

    /// <summary>
    ///     Releases the pixels of the image. Disposing more than once has no effect.
    /// </summary>
    public void Dispose()
    {
        _surface?.Dispose();
        _surface = null;
    }

    /// <summary>
    ///     Writes pixels to a stream with the codec of the format.
    /// </summary>
    /// <param name="surface">The pixels to write.</param>
    /// <param name="stream">The stream that receives the file.</param>
    /// <param name="format">The file format.</param>
    private static void Write(Surface surface, Stream stream, ImageFileFormat format)
    {
        // A camera picture is opaque, so the formats that can drop the alpha channel do: files are smaller
        switch (format)
        {
            case ImageFileFormat.Png:
                PngCodec.Save(surface, stream, PngColorType.Rgb);
                break;
            case ImageFileFormat.Jpeg:
                JpegCodec.Save(surface, stream, JpegQuality);
                break;
            case ImageFileFormat.Bmp:
                BmpCodec.Save(surface, stream, BmpBitDepth.Bit24);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, "The image file format is not supported.");
        }
    }

    /// <summary>
    ///     Gets the pixels, or fails when the image has been disposed.
    /// </summary>
    /// <returns>The pixels of the image.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when this image has been disposed.</exception>
    private Surface GetSurface() =>
        _surface ?? throw new ObjectDisposedException(nameof(CameraImage));
}
