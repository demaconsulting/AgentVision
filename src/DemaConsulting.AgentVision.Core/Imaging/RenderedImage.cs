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

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     The picture that <see cref="ImageOutputOptions.Apply"/> produced from a frame, together with what is
///     needed to describe it: the size of the frame it came from and the region of that frame it shows.
/// </summary>
/// <remarks>
///     The result owns its image, so it must be disposed when it is no longer needed. The image is independent of
///     the frame it was made from. The type is not thread-safe.
/// </remarks>
public sealed class RenderedImage : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="RenderedImage"/> class.
    /// </summary>
    /// <param name="image">The picture. The result takes ownership.</param>
    /// <param name="sourceWidth">The width of the frame in pixels.</param>
    /// <param name="sourceHeight">The height of the frame in pixels.</param>
    /// <param name="region">The region of the frame that the picture shows, in full-frame pixels.</param>
    /// <param name="meanBrightness">The mean brightness of the picture before the grid was drawn, from 0 to 1.</param>
    internal RenderedImage(CameraImage image, int sourceWidth, int sourceHeight, CropRectangle region, double meanBrightness)
    {
        Image = image;
        SourceWidth = sourceWidth;
        SourceHeight = sourceHeight;
        Region = region;
        MeanBrightness = meanBrightness;
    }

    /// <summary>
    ///     Gets the picture after the region, the scale, and the grid were applied. It is disposed with this result.
    /// </summary>
    public CameraImage Image { get; }

    /// <summary>
    ///     Gets the width in pixels of the full frame that the picture was made from.
    /// </summary>
    public int SourceWidth { get; }

    /// <summary>
    ///     Gets the height in pixels of the full frame that the picture was made from.
    /// </summary>
    public int SourceHeight { get; }

    /// <summary>
    ///     Gets the region of the full frame that the picture shows, in full-frame pixels. The whole frame when no
    ///     region was selected. Given as a crop, it reproduces the same picture.
    /// </summary>
    public CropRectangle Region { get; }

    /// <summary>
    ///     Gets the mean brightness of the picture, from 0 (black) to 1 (white), measured after the region and the
    ///     scale were applied and before the grid was drawn, so that the lines and names of the grid do not
    ///     brighten a dark picture.
    /// </summary>
    /// <remarks>
    ///     It is the value of <see cref="CameraImage.MeasureBrightness"/> for the picture that the options produced;
    ///     <see cref="CameraImage.IsDark(double)"/> says whether it is very dark.
    /// </remarks>
    public double MeanBrightness { get; }

    /// <summary>
    ///     Disposes the picture. Disposing more than once has no effect.
    /// </summary>
    public void Dispose() => Image.Dispose();
}
