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
///     Turns a captured frame into a picture: decodes it, keeps a region, scales it down, draws a labeled grid, and
///     saves it as PNG, JPEG, or BMP.
/// </summary>
/// <remarks>
///     <para>
///         <b>When to use it.</b> Use this namespace after a frame was captured (see the <c>Capture</c> namespace) and
///         the picture is to be looked at, sent, or stored. <see cref="CameraImage"/> is the library's own image type,
///         so no type of the imaging library appears in the public API; <see cref="CameraImage.Decode"/> also loads
///         any JPEG, PNG, or BMP file image, such as a picture that the daemon wrote.
///     </para>
///     <para>
///         <b>The flow.</b> A frame becomes an image with <c>CameraFrame.ToImage</c>. An
///         <see cref="ImageOutputOptions"/> then describes what to do with it: <see cref="ImageRegion"/> selects the
///         part to keep (pixels, fractions of the frame, or cells of the grid such as <c>C3:D4</c>),
///         <see cref="ImageScale"/> shrinks it (a longest side or a factor; a picture is never enlarged), and
///         <see cref="ImageGrid"/> draws the labeled grid. The steps always run in the order region, scale, grid, and
///         <see cref="ImageOutputOptions.Apply"/> returns the result as a <see cref="RenderedImage"/>, which also
///         reports the size of the full frame and the region of it that the picture shows. When one picture of a frame
///         is all that is needed, <c>CameraFrame.Save</c> does decode, options, and save in one call and returns a
///         <see cref="SavedImageInfo"/> (whose <see cref="SavedImageInfo.IsDark"/> flags a very dark picture); a list of
///         paths and options saves several pictures of one decode. The example below uses <c>Apply</c> because it
///         shows the intermediate <see cref="RenderedImage"/>.
///     </para>
///     <para>
///         <b>Sizes.</b> Without a scale, a picture keeps the full resolution of the pixels that it shows: the whole
///         frame at the capture size, or a region at its full-resolution pixel count. The grid is always defined over
///         the full frame, so the cell names stay the same whatever region or scale is chosen. On a 3840x2160 frame
///         with the default 8x6 grid every cell is 480x360 pixels, so the block <c>C3:E5</c> is 1440x1080 pixels.
///         Look at the whole frame first, small and with the grid on, and then ask for the cells that matter.
///     </para>
///     <para>
///         <b>Thread safety and disposal.</b> A <see cref="CameraImage"/> owns its pixels and must be disposed; so
///         must a <see cref="RenderedImage"/>, which owns its image. An image is not thread-safe: do not use one
///         instance from several threads at once, although different instances may be used from different threads.
///         Cropping, scaling, and drawing a grid return a new, independent image. <see cref="ImageOutputOptions"/>,
///         <see cref="ImageRegion"/>, <see cref="ImageScale"/>, <see cref="ImageGrid"/>, and
///         <see cref="CropRectangle"/> are immutable and may be shared between threads.
///     </para>
///     <para>
///         <b>Dark pictures.</b> <see cref="RenderedImage.MeanBrightness"/> (and <see cref="CameraImage.MeasureBrightness"/>)
///         is a cheap measure, from 0 for black to 1 for white, of how bright a picture is; it is taken before the grid is
///         drawn. <see cref="CameraImage.IsDark(double)"/> is true below <see cref="CameraImage.DarkThreshold"/> (0.08, 8% of
///         full scale), which is what a dark room, a closed privacy shutter, or a covered lens produce. A dark picture is
///         still a valid picture; the measure only lets a program tell "nothing to see" from success.
///     </para>
///     <para>
///         <b>Cost.</b> Decoding grows with the pixel count: roughly 0.1 to 0.4 seconds for a 1080p JPEG and up to
///         about a second for 4K, depending on the machine and its load. Decode once and apply as many output options as needed to the
///         decoded image.
///     </para>
/// </remarks>
/// <example>
///     Capture one frame, take a quick look at the whole frame with the grid, then save the cells that matter at full
///     resolution:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
/// using DemaConsulting.AgentVision.Core.Imaging;
///
/// // Capture one frame from the first camera: opening is the slow step, and the session releases the camera on disposal.
/// using var session = new CameraOpener().Open("0");
/// var frame = session.Snapshot();
/// using var image = frame.ToImage();
///
/// // Glance: the whole frame, small, with the grid that names the cells.
/// var glance = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true };
/// using (var overview = glance.Apply(image))
/// {
///     overview.Image.Save("overview.png");
///     if (CameraImage.IsDark(overview.MeanBrightness))
///     {
///         Console.WriteLine("The picture is very dark: check the lighting, a privacy shutter, or the lens cover.");
///     }
/// }
///
/// // Focus: a block of cells at the full resolution of its pixels.
/// var focus = new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4") };
/// using var detail = focus.Apply(image);
/// detail.Image.Save("detail.png");
/// Console.WriteLine($"{detail.Image.Width}x{detail.Image.Height} of {detail.SourceWidth}x{detail.SourceHeight}");
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
