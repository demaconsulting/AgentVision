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

using System.Text.Json.Serialization;

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     What was written when a picture was saved: the file and what the picture shows.
/// </summary>
/// <remarks>
///     The value is plain data, so it can be printed, compared, and sent on. It is what
///     <c>CameraFrame.Save</c> returns; the region and the source size are given for a picture that was made from
///     one frame and are <see langword="null"/> for a picture that was composed from several frames.
/// </remarks>
/// <param name="Path">The file that was written, as it was requested.</param>
/// <param name="Width">The width of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="Height">The height of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="MeanBrightness">
///     The mean brightness of the saved picture from 0 (black) to 1 (white), measured before the grid was drawn (see
///     <see cref="RenderedImage.MeanBrightness"/>). Test it with <see cref="CameraImage.IsDark(double)"/>: a very dark
///     picture usually means a dark room, a closed privacy shutter, or a covered lens. The picture is saved in any
///     case.
/// </param>
/// <param name="Region">
///     The region of the full frame that the picture shows, in full-frame pixels; the whole frame when no region was
///     selected. Given as a crop, it reproduces the picture. <see langword="null"/> when the picture does not show one
///     region of one frame.
/// </param>
/// <param name="SourceWidth">
///     The width in pixels of the full frame that the picture was made from, or <see langword="null"/> when the picture
///     was not made from one frame.
/// </param>
/// <param name="SourceHeight">
///     The height in pixels of the full frame that the picture was made from, or <see langword="null"/> when the
///     picture was not made from one frame.
/// </param>
public sealed record SavedImageInfo(
    string Path,
    int Width,
    int Height,
    double MeanBrightness,
    CropRectangle? Region,
    int? SourceWidth,
    int? SourceHeight)
{
    /// <summary>
    ///     Gets a value that says that the saved picture is very dark: <see cref="MeanBrightness"/> is below
    ///     <see cref="CameraImage.DarkThreshold"/> (see <see cref="CameraImage.IsDark(double)"/>).
    /// </summary>
    /// <remarks>
    ///     A very dark picture usually means a dark room, a closed privacy shutter, or a covered lens. The picture is
    ///     saved in any case. The value is derived, so it is not part of the daemon protocol.
    /// </remarks>
    [JsonIgnore]
    public bool IsDark => CameraImage.IsDark(MeanBrightness);
}
