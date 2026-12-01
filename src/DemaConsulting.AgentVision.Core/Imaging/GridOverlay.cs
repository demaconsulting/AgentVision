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

using System.Numerics;
using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.Drawing;
using DemaConsulting.CanvasNet.Fonts;
using DemaConsulting.CanvasNet.Geometry;
using DemaConsulting.CanvasNet.Rendering;
using CanvasPainter = DemaConsulting.CanvasNet.Rendering.Canvas;

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     Draws the labeled grid of an <see cref="ImageGrid"/> over a picture.
/// </summary>
/// <remarks>
///     <para>
///         The unit is the only place, besides <see cref="CameraImage"/>, that draws with the imaging library. It
///         works on the picture that is already scaled: the grid lines are the boundaries of the cells of the
///         <b>full frame</b> that lie strictly inside the visible region (never on the border of the picture), mapped
///         to the picture with <c>x = (gridX - region.X) * pictureWidth / region.Width</c> (the same for y). Each
///         line is drawn twice, a wide semi-transparent dark line under a thin white line, so that it is visible on
///         light and on dark scenes. The strokes are wider than a pixel, so the outermost ring of pixels of the
///         picture is saved before the lines are drawn and put back afterwards: a boundary that lies close to the
///         edge of the picture is still drawn, but never on the border itself.
///     </para>
///     <para>
///         Each cell gets its full-frame name (such as <c>C3</c>) at the top-left of the part of the cell that is
///         visible, in white with a black outline so that it is readable on any background. The font is the bundled
///         bold sans-serif font of the imaging library (no dependency on the fonts of the operating system) and its
///         size grows with the picture, within a legible range. A label that does not fit the visible part of its
///         cell is left out and the lines remain. The unit has no state and is thread-safe.
///     </para>
/// </remarks>
internal static class GridOverlay
{
    /// <summary>
    ///     The text size as a fraction of the shorter side of the picture, so that labels scale with the picture.
    /// </summary>
    private const float TextSizeDivisor = 30f;

    /// <summary>
    ///     The smallest text size in pixels; below this a label is no longer legible.
    /// </summary>
    private const float MinTextSize = 10f;

    /// <summary>
    ///     The largest text size in pixels; larger labels hide the picture and gain nothing.
    /// </summary>
    private const float MaxTextSize = 48f;

    /// <summary>
    ///     The height of a capital letter or digit of the font as a fraction of the text size, which places the
    ///     baseline below the top of the label.
    /// </summary>
    private const float CapHeightRatio = 0.73f;

    /// <summary>
    ///     The width in pixels of the thin line at the smallest picture size; larger pictures scale it.
    /// </summary>
    private const float BaseLineWidth = 1f;

    /// <summary>
    ///     The width of the wide dark line as a multiple of the thin line.
    /// </summary>
    private const float DarkLineFactor = 3f;

    /// <summary>
    ///     The shorter side of the picture in pixels at which the lines have their base width; larger pictures get
    ///     proportionally wider lines.
    /// </summary>
    private const float LineScaleReference = 400f;

    /// <summary>
    ///     The width of the outline of a label as a fraction of the text size.
    /// </summary>
    private const float OutlineRatio = 0.2f;

    /// <summary>
    ///     The thin line and the fill of the labels.
    /// </summary>
    private static readonly Rgba32 White = new(255, 255, 255, 255);

    /// <summary>
    ///     The outline of the labels.
    /// </summary>
    private static readonly Rgba32 Black = new(0, 0, 0, 255);

    /// <summary>
    ///     The wide line under the thin white one: dark but see-through, so that the scene stays visible.
    /// </summary>
    private static readonly Rgba32 DarkLine = new(0, 0, 0, 170);

    /// <summary>
    ///     Draws the grid onto a picture, in place.
    /// </summary>
    /// <param name="surface">The picture to draw on; the visible region of the frame, already scaled.</param>
    /// <param name="grid">The grid, defined over the full frame.</param>
    /// <param name="region">The part of the full frame that the picture shows, in full-frame pixels.</param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <remarks>
    ///     The caller has validated the arguments (see <see cref="CameraImage.DrawGrid"/>). Coordinates are computed in
    ///     floating point from the cell boundaries of the full frame, so a scaled picture keeps every line on the
    ///     boundary that it belongs to.
    /// </remarks>
    internal static void Draw(Surface surface, ImageGrid grid, CropRectangle region, int frameWidth, int frameHeight)
    {
        var width = surface.Width;
        var height = surface.Height;
        var scaleX = width / (double)region.Width;
        var scaleY = height / (double)region.Height;
        var painter = new CanvasPainter(surface);

        // Step 1: the lines, at the cell boundaries that lie strictly inside the visible region
        var builder = new PathBuilder();
        var lines = 0;
        for (var index = 1; index < grid.Columns; index++)
        {
            var edge = grid.ColumnEdge(index, frameWidth);
            if (edge > region.X && edge < region.X + region.Width)
            {
                var x = (float)((edge - region.X) * scaleX);
                builder.MoveTo(new Vector2(x, 0)).LineTo(new Vector2(x, height));
                lines++;
            }
        }

        for (var index = 1; index < grid.Rows; index++)
        {
            var edge = grid.RowEdge(index, frameHeight);
            if (edge > region.Y && edge < region.Y + region.Height)
            {
                var y = (float)((edge - region.Y) * scaleY);
                builder.MoveTo(new Vector2(0, y)).LineTo(new Vector2(width, y));
                lines++;
            }
        }

        // Two passes over the same lines: the wide dark one first, then the thin white one on top. The strokes are
        // wide, so a boundary one pixel from the edge of the picture would reach the border; the border is saved
        // first and put back afterwards, so that no line is ever drawn on it.
        if (lines > 0)
        {
            var border = SaveBorder(surface);
            var path = builder.Build();
            var thin = BaseLineWidth * Math.Max(1f, Math.Min(width, height) / LineScaleReference);
            painter.StrokePath(path, new StrokeStyle(thin * DarkLineFactor), DarkLine);
            painter.StrokePath(path, new StrokeStyle(thin), White);
            RestoreBorder(surface, border);
        }

        // Step 2: the labels, in the top-left corner of the visible part of each cell
        DrawLabels(painter, grid, region, frameWidth, frameHeight, width, height);
    }

    /// <summary>
    ///     Lists the pixels of the outermost ring of a picture, each pixel once.
    /// </summary>
    /// <param name="width">The width of the picture in pixels.</param>
    /// <param name="height">The height of the picture in pixels.</param>
    /// <returns>The positions of the pixels in the first and last row and the first and last column.</returns>
    private static IEnumerable<(int X, int Y)> BorderPixels(int width, int height)
    {
        for (var x = 0; x < width; x++)
        {
            yield return (x, 0);
            if (height > 1)
            {
                yield return (x, height - 1);
            }
        }

        for (var y = 1; y < height - 1; y++)
        {
            yield return (0, y);
            if (width > 1)
            {
                yield return (width - 1, y);
            }
        }
    }

    /// <summary>
    ///     Copies the pixels of the outermost ring of a picture.
    /// </summary>
    /// <param name="surface">The picture.</param>
    /// <returns>The pixels, in the order of <see cref="BorderPixels"/>.</returns>
    private static Rgba32[] SaveBorder(Surface surface) =>
        BorderPixels(surface.Width, surface.Height).Select(pixel => surface[pixel.X, pixel.Y]).ToArray();

    /// <summary>
    ///     Puts back the pixels of the outermost ring that <see cref="SaveBorder"/> copied.
    /// </summary>
    /// <param name="surface">The picture.</param>
    /// <param name="border">The saved pixels.</param>
    private static void RestoreBorder(Surface surface, Rgba32[] border)
    {
        var index = 0;
        foreach (var (x, y) in BorderPixels(surface.Width, surface.Height))
        {
            surface[x, y] = border[index++];
        }
    }

    /// <summary>
    ///     Draws the name of every cell that is visible and has room for it.
    /// </summary>
    /// <param name="painter">The painter on the picture.</param>
    /// <param name="grid">The grid, defined over the full frame.</param>
    /// <param name="region">The part of the full frame that the picture shows, in full-frame pixels.</param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <param name="width">The width of the picture in pixels.</param>
    /// <param name="height">The height of the picture in pixels.</param>
    private static void DrawLabels(
        CanvasPainter painter,
        ImageGrid grid,
        CropRectangle region,
        int frameWidth,
        int frameHeight,
        int width,
        int height)
    {
        var font = SystemFontCatalog.LoadBundledFallback(serif: false, fixedPitch: false, bold: true, italic: false);
        var size = Math.Clamp(Math.Min(width, height) / TextSizeDivisor, MinTextSize, MaxTextSize);
        var padding = Math.Max(2f, size / 4f);
        var capHeight = size * CapHeightRatio;
        var outline = new StrokeStyle(Math.Max(2f, size * OutlineRatio), LineCap.Round, LineJoin.Round);
        var scaleX = width / (double)region.Width;
        var scaleY = height / (double)region.Height;

        for (var row = 0; row < grid.Rows; row++)
        {
            for (var column = 0; column < grid.Columns; column++)
            {
                // The part of the cell that the picture shows, in full-frame pixels
                var cell = grid.GetCellBounds(column, row, frameWidth, frameHeight);
                var left = Math.Max(cell.X, region.X);
                var top = Math.Max(cell.Y, region.Y);
                var right = Math.Min(cell.X + cell.Width, region.X + region.Width);
                var bottom = Math.Min(cell.Y + cell.Height, region.Y + region.Height);
                if (left >= right || top >= bottom)
                {
                    continue;
                }

                // The same part in picture pixels; the label sits inside it, with padding all around
                var x = (float)((left - region.X) * scaleX);
                var y = (float)((top - region.Y) * scaleY);
                var visibleWidth = (float)((right - left) * scaleX);
                var visibleHeight = (float)((bottom - top) * scaleY);
                var name = ImageGrid.CellName(column, row);
                var textWidth = TextRenderer.MeasureText(name, font, size).Width;
                if (textWidth + (2 * padding) > visibleWidth || capHeight + (2 * padding) > visibleHeight)
                {
                    continue;
                }

                // The outline first, then the fill on top, so that the letters stay crisp and readable
                var path = TextRenderer.CreateTextPath(name, font, size, x + padding, y + padding + capHeight, TextAlign.Left);
                painter.StrokePath(path, outline, Black);
                painter.FillPath(path, White);
            }
        }
    }
}
