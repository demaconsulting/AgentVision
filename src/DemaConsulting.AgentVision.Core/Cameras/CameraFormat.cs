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

namespace DemaConsulting.AgentVision.Core.Cameras;

/// <summary>
///     One video format that a camera offers: a frame size, a pixel format, and a frame rate.
/// </summary>
/// <remarks>
///     The format is a plain value so that applications can list, compare, and choose formats without
///     referencing the capture library that discovered them. Two formats are equal when all four values
///     are equal, which lets the enumerator drop duplicates the capture library may report. The documented
///     invariants are enforced, also by a <c>with</c> expression: an invalid value throws instead of producing a
///     format that no camera could offer.
/// </remarks>
/// <param name="Width">The frame width in pixels. Positive for every format a camera offers.</param>
/// <param name="Height">The frame height in pixels. Positive for every format a camera offers.</param>
/// <param name="PixelFormat">
///     The name of the pixel format, such as <c>JPEG</c>, <c>YUYV</c>, or <c>NV12</c>. Never empty.
/// </param>
/// <param name="FramesPerSecond">
///     The nominal frame rate in frames per second that the camera advertises for this format; zero when the camera
///     does not report a rate, never negative and never infinite or not a number. It is what the camera promises, not
///     a measurement: in dim light a camera can deliver
///     fewer frames per second than its format says (a "30 fps" format was measured at about 20 fps), which makes
///     frames up to one frame period older than they would be at the nominal rate.
/// </param>
/// <exception cref="ArgumentOutOfRangeException">
///     Thrown when the width or the height is not positive, or the frame rate is negative, infinite, or not a number.
/// </exception>
/// <exception cref="ArgumentException">Thrown when the pixel format is empty or white space.</exception>
public sealed record CameraFormat(int Width, int Height, string PixelFormat, double FramesPerSecond)
{
    /// <summary>
    ///     The validated width; set by the constructor and by <c>with</c> through <see cref="Width"/>.
    /// </summary>
    private readonly int _width = Positive(Width, nameof(Width));

    /// <summary>
    ///     The validated height.
    /// </summary>
    private readonly int _height = Positive(Height, nameof(Height));

    /// <summary>
    ///     The validated pixel format name.
    /// </summary>
    private readonly string _pixelFormat = Named(PixelFormat, nameof(PixelFormat));

    /// <summary>
    ///     The validated frame rate.
    /// </summary>
    private readonly double _framesPerSecond = Rate(FramesPerSecond, nameof(FramesPerSecond));

    /// <summary>
    ///     Gets the frame width in pixels; positive.
    /// </summary>
    public int Width
    {
        get => _width;
        init => _width = Positive(value, nameof(Width));
    }

    /// <summary>
    ///     Gets the frame height in pixels; positive.
    /// </summary>
    public int Height
    {
        get => _height;
        init => _height = Positive(value, nameof(Height));
    }

    /// <summary>
    ///     Gets the name of the pixel format; never empty.
    /// </summary>
    public string PixelFormat
    {
        get => _pixelFormat;
        init => _pixelFormat = Named(value, nameof(PixelFormat));
    }

    /// <summary>
    ///     Gets the nominal frame rate in frames per second; zero when the camera reports none, never negative.
    /// </summary>
    public double FramesPerSecond
    {
        get => _framesPerSecond;
        init => _framesPerSecond = Rate(value, nameof(FramesPerSecond));
    }

    /// <summary>
    ///     Describes the format in one line, for messages and listings.
    /// </summary>
    /// <returns>
    ///     The size, the pixel format, and the frame rate, for example <c>1920x1080 JPEG 30 fps</c>; the rate is written
    ///     with up to three decimals (<c>29.97 fps</c>) and left out when the camera reports none
    ///     (<c>1920x1080 JPEG</c>). The text does not depend on the culture of the thread.
    /// </returns>
    public override string ToString()
    {
        var size = string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height} {PixelFormat}");
        return FramesPerSecond > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{size} {FramesPerSecond:0.###} fps")
            : size;
    }

    /// <summary>
    ///     Checks that a size is positive.
    /// </summary>
    /// <param name="value">The size.</param>
    /// <param name="name">The name of the value, for the message.</param>
    /// <returns>The size.</returns>
    private static int Positive(int value, string name) =>
        value > 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, $"The {name.ToLowerInvariant()} of a format must be positive.");

    /// <summary>
    ///     Checks that a pixel format name is not empty.
    /// </summary>
    /// <param name="value">The name.</param>
    /// <param name="name">The name of the value, for the message.</param>
    /// <returns>The name.</returns>
    private static string Named(string value, string name)
    {
        if (value == null)
        {
            throw new ArgumentNullException(name);
        }

        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"The {name.ToLowerInvariant()} must not be empty.", name)
            : value;
    }

    /// <summary>
    ///     Checks that a frame rate is a finite number that is not negative.
    /// </summary>
    /// <param name="value">The frame rate.</param>
    /// <param name="name">The name of the value, for the message.</param>
    /// <returns>The frame rate.</returns>
    private static double Rate(double value, string name) =>
        double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The frame rate must be zero (not reported) or positive.");
}
