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

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     The part of a camera frame to keep: a rectangle in pixels, a rectangle in fractions of the frame, or a block
///     of cells of an <see cref="ImageGrid"/>.
/// </summary>
/// <remarks>
///     <para>
///         The three ways of naming a region are different factories of one type, so a region is always exactly one
///         of them: asking for pixels and cells at once cannot be expressed. Which one suits depends on what the
///         caller knows. Pixels are exact but need the frame size, fractions are independent of the frame size, and
///         cells are the names that a grid overlay shows on a first look at the picture.
///     </para>
///     <para>
///         A region is resolved against the real size of the decoded frame (see <see cref="Resolve"/>), because a
///         camera can deliver another size than it announced. The result is always a rectangle in <b>full-frame
///         pixels</b>, which is what makes the picture reproducible: the same rectangle given as a crop reproduces
///         the picture, whichever way the region was named. The type is immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class ImageRegion
{
    /// <summary>
    ///     The tolerance for fractions that add up to just over one because of binary rounding, such as 0.7 + 0.3.
    /// </summary>
    private const double FractionTolerance = 1e-9;

    /// <summary>
    ///     The kind of the region, which decides how it is resolved.
    /// </summary>
    private enum RegionKind
    {
        /// <summary>A rectangle in pixels.</summary>
        Pixels,

        /// <summary>A rectangle in fractions of the frame.</summary>
        Fractions,

        /// <summary>A block of grid cells.</summary>
        Cells
    }

    /// <summary>
    ///     The kind of the region.
    /// </summary>
    private readonly RegionKind _kind;

    /// <summary>
    ///     The rectangle of a pixel region.
    /// </summary>
    private readonly CropRectangle _pixels;

    /// <summary>
    ///     The left, top, width, and height of a fraction region, as fractions of the frame.
    /// </summary>
    private readonly (double X, double Y, double Width, double Height) _fractions;

    /// <summary>
    ///     The cells of a cell region.
    /// </summary>
    private readonly GridCellRange _cells;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageRegion"/> class from the data of one kind.
    /// </summary>
    /// <param name="kind">The kind of the region.</param>
    /// <param name="pixels">The rectangle, for a pixel region.</param>
    /// <param name="fractions">The fractions, for a fraction region.</param>
    /// <param name="cells">The cells, for a cell region.</param>
    private ImageRegion(
        RegionKind kind,
        CropRectangle pixels,
        (double X, double Y, double Width, double Height) fractions,
        GridCellRange cells)
    {
        _kind = kind;
        _pixels = pixels;
        _fractions = fractions;
        _cells = cells;
    }

    /// <summary>
    ///     Creates a region from a rectangle in pixels of the full frame.
    /// </summary>
    /// <param name="area">The rectangle: a position that is not negative and a size that is positive.</param>
    /// <returns>The region. Whether it fits the frame is checked by <see cref="Resolve"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the position is negative or the width or height is not positive; the message names the
    ///     rectangle.
    /// </exception>
    public static ImageRegion FromPixels(CropRectangle area)
    {
        if (area.X < 0 || area.Y < 0 || area.Width <= 0 || area.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(area),
                $"The crop area {area} (x,y,width,height) is not valid: x and y must not be negative and " +
                "width and height must be positive.");
        }

        return new ImageRegion(RegionKind.Pixels, area, default, default);
    }

    /// <summary>
    ///     Creates a region from a rectangle in fractions of the full frame, which does not depend on the size of
    ///     the frame.
    /// </summary>
    /// <param name="x">The left edge as a fraction of the width: from 0 up to, but not including, 1.</param>
    /// <param name="y">The top edge as a fraction of the height: from 0 up to, but not including, 1.</param>
    /// <param name="width">The width as a fraction of the width of the frame: above 0, at most 1.</param>
    /// <param name="height">The height as a fraction of the height of the frame: above 0, at most 1.</param>
    /// <returns>The region.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a value is not a finite number, is outside its range, or the rectangle reaches past the right
    ///     or bottom edge (<c>x + width</c> or <c>y + height</c> above 1, within a tolerance of one billionth).
    /// </exception>
    public static ImageRegion FromFractions(double x, double y, double width, double height)
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{x},{y},{width},{height}");

        // Non-finite values fail every comparison below, so reject them first for a clear message
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(width) || !double.IsFinite(height))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"The region {text} (x,y,width,height as fractions) is not valid: every value must be a finite number.");
        }

        if (x < 0 || x >= 1 || y < 0 || y >= 1 || width <= 0 || width > 1 || height <= 0 || height > 1
            || x + width > 1 + FractionTolerance || y + height > 1 + FractionTolerance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"The region {text} (x,y,width,height as fractions) is not valid: x and y must be from 0 up to 1, " +
                "width and height above 0 and at most 1, and the region must not extend past the right or bottom edge.");
        }

        return new ImageRegion(RegionKind.Fractions, default, (x, y, width, height), default);
    }

    /// <summary>
    ///     Creates a region from the names of grid cells.
    /// </summary>
    /// <param name="text">One cell such as <c>C3</c>, or two opposite corners such as <c>C3:D4</c>.</param>
    /// <returns>The region. Whether the cells exist in a grid is checked by <see cref="Validate"/> and <see cref="Resolve"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the text is not one cell or two cells around a colon.</exception>
    public static ImageRegion FromCells(string? text) =>
        new(RegionKind.Cells, default, default, ImageGrid.ParseCellRange(text));

    /// <summary>
    ///     Checks the part of the region that needs a grid but no frame, so that a request can be refused before a
    ///     camera is opened.
    /// </summary>
    /// <param name="grid">The grid that cells refer to.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a cell region names a cell outside the grid.</exception>
    public void Validate(ImageGrid grid)
    {
        if (_kind == RegionKind.Cells)
        {
            grid.CheckRange(_cells);
        }
    }

    /// <summary>
    ///     Turns the region into a rectangle of pixels on a frame of a given size.
    /// </summary>
    /// <param name="frameWidth">The width of the full decoded frame in pixels.</param>
    /// <param name="frameHeight">The height of the full decoded frame in pixels.</param>
    /// <param name="grid">The grid that cells refer to; always defined over the full frame.</param>
    /// <returns>The region as a rectangle of full-frame pixels, which always lies inside the frame.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the frame size is not positive, a pixel rectangle does not fit inside the frame, a cell does
    ///     not exist in the grid, or the frame is smaller than the grid. The message names the region and the frame.
    /// </exception>
    /// <remarks>
    ///     A fraction rectangle is resolved with <c>left = round(x * width)</c> and <c>right = round((x + w) *
    ///     width)</c> (halves round away from zero), so that a region that ends at 1 ends exactly at the frame's
    ///     edge; the result is at least one pixel wide and high and is clamped to the frame. A cell region is the
    ///     union of its cells with the edges of <see cref="ImageGrid"/>. An <see cref="ImageRegion"/> does not expose
    ///     its values, so this method is the way to learn which pixels a region selects on a frame of a given size,
    ///     without decoding or cropping a picture.
    /// </remarks>
    public CropRectangle Resolve(int frameWidth, int frameHeight, ImageGrid grid)
    {
        if (frameWidth < 1 || frameHeight < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frameWidth),
                string.Create(CultureInfo.InvariantCulture, $"The frame size {frameWidth}x{frameHeight} is not valid."));
        }

        switch (_kind)
        {
            case RegionKind.Pixels:
                // A pixel rectangle must fit the real frame exactly; there is nothing sensible to clamp to
                if ((long)_pixels.X + _pixels.Width > frameWidth || (long)_pixels.Y + _pixels.Height > frameHeight)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(frameWidth),
                        $"The crop area {_pixels} (x,y,width,height) does not fit inside the {frameWidth}x{frameHeight} " +
                        "picture. Choose a smaller area.");
                }

                return _pixels;

            case RegionKind.Fractions:
                var (left, right) = ResolveSpan(_fractions.X, _fractions.Width, frameWidth);
                var (top, bottom) = ResolveSpan(_fractions.Y, _fractions.Height, frameHeight);
                return new CropRectangle(left, top, right - left, bottom - top);

            default:
                return grid.GetRange(_cells, frameWidth, frameHeight);
        }
    }

    /// <summary>
    ///     Gets the rectangle of a pixel region.
    /// </summary>
    /// <param name="area">The rectangle when the method returns <see langword="true"/>; otherwise the default value.</param>
    /// <returns><see langword="true"/> when this region was made from a pixel rectangle.</returns>
    /// <remarks>
    ///     Internal, so that the capture and daemon units can check or transmit a region without the region type
    ///     exposing its representation to every caller.
    /// </remarks>
    internal bool TryGetPixels(out CropRectangle area)
    {
        area = _kind == RegionKind.Pixels ? _pixels : default;
        return _kind == RegionKind.Pixels;
    }

    /// <summary>
    ///     Gets the fractions of a fraction region.
    /// </summary>
    /// <param name="fractions">The left, top, width, and height as fractions; zeros when this is another kind.</param>
    /// <returns><see langword="true"/> when this region was made from fractions.</returns>
    internal bool TryGetFractions(out (double X, double Y, double Width, double Height) fractions)
    {
        fractions = _kind == RegionKind.Fractions ? _fractions : default;
        return _kind == RegionKind.Fractions;
    }

    /// <summary>
    ///     Gets the cells of a cell region.
    /// </summary>
    /// <param name="cells">The cells when the method returns <see langword="true"/>; otherwise the default value.</param>
    /// <returns><see langword="true"/> when this region was made from cells.</returns>
    internal bool TryGetCells(out GridCellRange cells)
    {
        cells = _kind == RegionKind.Cells ? _cells : default;
        return _kind == RegionKind.Cells;
    }

    /// <summary>
    ///     Formats the region as text.
    /// </summary>
    /// <returns>
    ///     The pixel rectangle as <c>x,y,width,height</c>, the fractions as <c>x,y,width,height</c> in the
    ///     invariant culture, or the cells as <c>C3</c> or <c>C3:D4</c>.
    /// </returns>
    public override string ToString() => _kind switch
    {
        RegionKind.Pixels => _pixels.ToString(),
        RegionKind.Fractions => string.Create(
            CultureInfo.InvariantCulture,
            $"{_fractions.X},{_fractions.Y},{_fractions.Width},{_fractions.Height}"),
        _ => _cells.ToString()
    };

    /// <summary>
    ///     Resolves one axis of a fraction region to pixels.
    /// </summary>
    /// <param name="start">The start of the region as a fraction of the size, from 0 up to but not including 1.</param>
    /// <param name="extent">The extent of the region as a fraction of the size, above 0 and at most 1.</param>
    /// <param name="size">The size of the frame on this axis in pixels.</param>
    /// <returns>The first pixel and the pixel after the last one; at least one pixel apart and inside the frame.</returns>
    private static (int Start, int End) ResolveSpan(double start, double extent, int size)
    {
        // Round both edges instead of the size, so that adjacent fraction regions tile without gaps
        var first = (int)Math.Round(start * size, MidpointRounding.AwayFromZero);
        var last = (int)Math.Round((start + extent) * size, MidpointRounding.AwayFromZero);

        // A start just below 1 can round up to the size: keep at least the last pixel, then at least one pixel wide
        first = Math.Min(first, size - 1);
        last = Math.Clamp(last, first + 1, size);
        return (first, last);
    }
}
