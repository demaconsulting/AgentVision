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
///     How much to shrink a picture: to a longest side of a number of pixels, or by a factor.
/// </summary>
/// <remarks>
///     <para>
///         Shrinking is how an agent gets a quick first look at a large frame at a fraction of the cost in tokens
///         and bandwidth. A picture is <b>never enlarged</b>: a scale that would not make the picture smaller leaves
///         it as it is, because enlarging adds no information and only costs space. The aspect ratio is kept (up to
///         rounding to whole pixels, with at least one pixel on each side).
///     </para>
///     <para>
///         The two ways of naming a scale are different factories of one type, so a scale is always exactly one of
///         them. The type is immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class ImageScale
{
    /// <summary>
    ///     The largest longest side that can be asked for, which is the largest picture that the imaging library
    ///     supports.
    /// </summary>
    public const int MaxSizeLimit = 8192;

    /// <summary>
    ///     The longest side in pixels of a max-size scale, or zero for a factor scale.
    /// </summary>
    private readonly int _maxSize;

    /// <summary>
    ///     The factor of a factor scale, or zero for a max-size scale.
    /// </summary>
    private readonly double _factor;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageScale"/> class.
    /// </summary>
    /// <param name="maxSize">The longest side in pixels, or zero for a factor scale.</param>
    /// <param name="factor">The factor, or zero for a max-size scale.</param>
    private ImageScale(int maxSize, double factor)
    {
        _maxSize = maxSize;
        _factor = factor;
    }

    /// <summary>
    ///     Creates a scale that fits a picture into a longest side of a number of pixels.
    /// </summary>
    /// <param name="pixels">The largest allowed length of the longer side, from 1 to <see cref="MaxSizeLimit"/>.</param>
    /// <returns>The scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the number is outside its range.</exception>
    public static ImageScale FromMaxSize(int pixels)
    {
        if (pixels < 1 || pixels > MaxSizeLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pixels),
                pixels,
                $"The maximum size must be from 1 to {MaxSizeLimit} pixels.");
        }

        return new ImageScale(pixels, 0);
    }

    /// <summary>
    ///     Creates a scale that multiplies both sides of the picture by a factor.
    /// </summary>
    /// <param name="factor">The factor: above 0 and at most 1, so that the picture never grows.</param>
    /// <returns>The scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the factor is not a finite number above 0 and at most 1.</exception>
    public static ImageScale FromFactor(double factor)
    {
        // NaN fails the first comparison, so this also rejects it
        if (!(factor > 0 && factor <= 1))
        {
            throw new ArgumentOutOfRangeException(
                nameof(factor),
                factor,
                "The scale factor must be above 0 and at most 1 (a picture is never enlarged).");
        }

        return new ImageScale(0, factor);
    }

    /// <summary>
    ///     Determines the size of a picture after scaling.
    /// </summary>
    /// <param name="width">The width of the picture in pixels; must be positive.</param>
    /// <param name="height">The height of the picture in pixels; must be positive.</param>
    /// <returns>
    ///     The width and height after scaling, never larger than the given size and at least one pixel each. A
    ///     max-size scale returns the size unchanged when the longer side is already within the maximum, and
    ///     otherwise gives the longer side exactly the maximum and the other side in proportion. A factor scale
    ///     rounds each side to the nearest pixel (halves round up).
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the width or the height is not positive.</exception>
    /// <remarks>
    ///     An <see cref="ImageScale"/> does not expose its values, so this method is the way to learn what a scale
    ///     makes of a frame size without decoding or scaling a picture, for example to tell a caller the size of the
    ///     picture that <see cref="ImageOutputOptions.Apply"/> will produce.
    /// </remarks>
    public (int Width, int Height) Resolve(int width, int height)
    {
        if (width < 1 || height < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                string.Create(CultureInfo.InvariantCulture, $"The picture size {width}x{height} is not valid."));
        }

        // A factor scales both sides, with a floor of one pixel so that a tiny factor still gives a picture
        if (_maxSize == 0)
        {
            return (ScaleByFactor(width), ScaleByFactor(height));
        }

        // A maximum never enlarges: a picture that is small enough stays as it is
        var longest = Math.Max(width, height);
        if (longest <= _maxSize)
        {
            return (width, height);
        }

        return (ScaleToMax(width, longest), ScaleToMax(height, longest));
    }

    /// <summary>
    ///     Gets the longest side of a max-size scale.
    /// </summary>
    /// <param name="pixels">The longest side when the method returns <see langword="true"/>; otherwise zero.</param>
    /// <returns><see langword="true"/> when this scale was made with <see cref="FromMaxSize"/>.</returns>
    /// <remarks>
    ///     Internal, so that the daemon units can transmit a scale without exposing its representation.
    /// </remarks>
    internal bool TryGetMaxSize(out int pixels)
    {
        pixels = _maxSize;
        return _maxSize != 0;
    }

    /// <summary>
    ///     Gets the factor of a factor scale.
    /// </summary>
    /// <param name="factor">The factor when the method returns <see langword="true"/>; otherwise zero.</param>
    /// <returns><see langword="true"/> when this scale was made with <see cref="FromFactor"/>.</returns>
    internal bool TryGetFactor(out double factor)
    {
        factor = _factor;
        return _maxSize == 0;
    }

    /// <summary>
    ///     Formats the scale as text.
    /// </summary>
    /// <returns>The longest side in pixels, or the factor in the invariant culture.</returns>
    public override string ToString() =>
        _maxSize != 0
            ? _maxSize.ToString(CultureInfo.InvariantCulture)
            : _factor.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>
    ///     Scales one side by the factor.
    /// </summary>
    /// <param name="side">The side in pixels.</param>
    /// <returns>The rounded side, at least one pixel.</returns>
    private int ScaleByFactor(int side) =>
        (int)Math.Max(1, Math.Round(side * _factor, MidpointRounding.AwayFromZero));

    /// <summary>
    ///     Scales one side in proportion to the longer side being brought to the maximum.
    /// </summary>
    /// <param name="side">The side in pixels.</param>
    /// <param name="longest">The longer side of the picture in pixels.</param>
    /// <returns>The rounded side, at least one pixel; exactly the maximum for the longer side.</returns>
    private int ScaleToMax(int side, int longest) =>
        (int)Math.Max(1L, (((long)side * _maxSize) + (longest / 2)) / longest);
}
