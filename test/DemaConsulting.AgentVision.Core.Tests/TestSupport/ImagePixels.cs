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
using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.TestSupport;

/// <summary>
///     Helpers for the imaging tests that need a <see cref="CameraImage"/> of known pixels and need to read the
///     pixels of an image back.
/// </summary>
/// <remarks>
///     The library hides its imaging library, so a test creates an image by encoding a synthetic surface and
///     decoding it again, and reads an image by saving it to a lossless PNG stream and loading that.
/// </remarks>
internal static class ImagePixels
{
    /// <summary>
    ///     Creates an image of one color.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="level">The value of the red, green, and blue channels.</param>
    /// <returns>The image; the caller disposes it.</returns>
    public static CameraImage Solid(int width, int height, byte level)
    {
        using var surface = SyntheticFrames.Solid(width, height, level, level, level);
        return CameraImage.Decode(SyntheticFrames.ToPng(surface));
    }

    /// <summary>
    ///     Reads the pixels of an image through a lossless copy.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The pixels; the caller disposes them.</returns>
    public static Surface Read(CameraImage image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFileFormat.Png);
        stream.Position = 0;
        return PngCodec.Load(stream);
    }

    /// <summary>
    ///     Finds the pixels at which two pictures of the same size differ.
    /// </summary>
    /// <param name="first">The first pixels.</param>
    /// <param name="second">The second pixels, of the same size.</param>
    /// <returns>The positions (x, y) of every pixel that differs in any channel.</returns>
    public static List<(int X, int Y)> Differences(Surface first, Surface second)
    {
        var result = new List<(int X, int Y)>();
        for (var y = 0; y < first.Height; y++)
        {
            for (var x = 0; x < first.Width; x++)
            {
                if (!first[x, y].Equals(second[x, y]))
                {
                    result.Add((x, y));
                }
            }
        }

        return result;
    }
}
