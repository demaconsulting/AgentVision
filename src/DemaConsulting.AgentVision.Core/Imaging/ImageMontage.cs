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
///     One picture of a montage with the label that names it.
/// </summary>
/// <param name="Label">The text drawn on the tile, for example <c>1: Integrated Webcam</c>.</param>
/// <param name="Image">The picture. The montage reads it and does not dispose it.</param>
public sealed record MontageTile(string Label, CameraImage Image);

/// <summary>
///     Where the tiles of a montage go: the size of the picture and the rectangle of every tile in it.
/// </summary>
/// <param name="Columns">The number of columns of tiles.</param>
/// <param name="Rows">The number of rows of tiles.</param>
/// <param name="Width">The width of the composed picture in pixels.</param>
/// <param name="Height">The height of the composed picture in pixels.</param>
/// <param name="Tiles">The rectangle of each tile's picture in the composed picture, in tile order.</param>
internal sealed record MontageLayout(int Columns, int Rows, int Width, int Height, IReadOnlyList<CropRectangle> Tiles);

/// <summary>
///     Composes the pictures of several cameras into one labeled picture, so that an agent sees a whole room with
///     one look.
/// </summary>
/// <remarks>
///     <para>
///         The tiles are arranged in <c>ceil(sqrt(n))</c> columns and as many rows as needed, filled in order. Every
///         cell is as large as the largest tile; a tile is fitted into its cell keeping its aspect ratio and centered,
///         with a gap between cells, on a dark gray background. The scale (a longest side, or a factor) applies to
///         the whole composed picture, never enlarges it, and when none is given the longest side is limited to
///         <see cref="DefaultMaxSize"/>; the picture never exceeds the 8192 pixel limit of the imaging library. Every
///         tile is resampled once, straight to its final size.
///     </para>
///     <para>
///         Each tile is labeled at its top-left corner with white text, a black outline, and a translucent black
///         plate, so that the label reads on light and dark scenes. The labels are drawn last, and the brightness is
///         measured before they are drawn, so that labels never hide a dark scene. The type has no state and is
///         thread-safe.
///     </para>
/// </remarks>
public static class ImageMontage
{
    /// <summary>
    ///     The longest side in pixels that a montage is limited to when the caller names no scale.
    /// </summary>
    public const int DefaultMaxSize = 1920;

    /// <summary>
    ///     The gap between cells and around the montage at the natural size, in pixels.
    /// </summary>
    private const int Gap = 8;

    /// <summary>
    ///     The label size as a fraction of the shorter side of its tile.
    /// </summary>
    private const float LabelSizeDivisor = 18f;

    /// <summary>
    ///     The smallest label size in pixels.
    /// </summary>
    private const float MinLabelSize = 12f;

    /// <summary>
    ///     The largest label size in pixels.
    /// </summary>
    private const float MaxLabelSize = 40f;

    /// <summary>
    ///     The height of a capital letter as a fraction of the text size.
    /// </summary>
    private const float CapHeightRatio = 0.73f;

    /// <summary>
    ///     The width of the label outline as a fraction of the text size.
    /// </summary>
    private const float OutlineRatio = 0.2f;

    /// <summary>
    ///     The background between the tiles.
    /// </summary>
    private static readonly Rgba32 Background = new(32, 32, 32, 255);

    /// <summary>
    ///     The translucent plate under a label.
    /// </summary>
    private static readonly Rgba32 Plate = new(0, 0, 0, 150);

    /// <summary>
    ///     The fill of a label.
    /// </summary>
    private static readonly Rgba32 White = new(255, 255, 255, 255);

    /// <summary>
    ///     The outline of a label.
    /// </summary>
    private static readonly Rgba32 Black = new(0, 0, 0, 255);

    /// <summary>
    ///     Composes the tiles into one labeled picture.
    /// </summary>
    /// <param name="tiles">The pictures and their labels, in the order they are placed. At least one.</param>
    /// <param name="scale">
    ///     How to shrink the composed picture, or <see langword="null"/> to limit its longest side to
    ///     <see cref="DefaultMaxSize"/>.
    /// </param>
    /// <param name="meanBrightness">The mean brightness of the composed picture from 0 to 1, measured before the labels were drawn.</param>
    /// <returns>The composed picture. The caller must dispose it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tiles"/>, one of its tiles, or the picture or label of a tile is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there is no tile.</exception>
    public static CameraImage Compose(IReadOnlyList<MontageTile> tiles, ImageScale? scale, out double meanBrightness)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (tiles.Count == 0)
        {
            throw new ArgumentException("A montage needs at least one picture.", nameof(tiles));
        }

        // Every tile needs a picture and a label before anything is measured
        foreach (var tile in tiles)
        {
            ArgumentNullException.ThrowIfNull(tile);
            ArgumentNullException.ThrowIfNull(tile.Image);
            ArgumentNullException.ThrowIfNull(tile.Label);
        }

        // Step 1: the geometry, which needs no pixels
        var layout = ComputeLayout(tiles.Select(tile => (tile.Image.Width, tile.Image.Height)).ToList(), scale);

        // Step 2: every tile is resampled once, straight to its final size, onto the cleared canvas
        var canvas = new Surface(layout.Width, layout.Height);
        try
        {
            canvas.Clear(Background);
            for (var index = 0; index < tiles.Count; index++)
            {
                var rectangle = layout.Tiles[index];
                using var fitted = tiles[index].Image.Scale(rectangle.Width, rectangle.Height);
                Copy(fitted.GetPixels(), canvas, rectangle.X, rectangle.Y);
            }

            var image = CameraImage.FromSurface(canvas);
            meanBrightness = image.MeasureBrightness();

            // Step 3: the labels last, at the final size
            DrawLabels(canvas, layout, tiles);
            return image;
        }
        catch
        {
            canvas.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Works out the size of the composed picture and the rectangle of every tile.
    /// </summary>
    /// <param name="sizes">The size of each tile's picture, in order.</param>
    /// <param name="scale">The scale of the composed picture, or <see langword="null"/> for the default limit.</param>
    /// <returns>The layout.</returns>
    internal static MontageLayout ComputeLayout(IReadOnlyList<(int Width, int Height)> sizes, ImageScale? scale)
    {
        var count = sizes.Count;
        var columns = (int)Math.Ceiling(Math.Sqrt(count));
        var rows = (int)Math.Ceiling(count / (double)columns);

        // The natural canvas: every cell as large as the largest tile, with a gap around and between the cells
        var cellWidth = sizes.Max(size => size.Width);
        var cellHeight = sizes.Max(size => size.Height);
        var naturalWidth = (columns * cellWidth) + ((columns + 1) * Gap);
        var naturalHeight = (rows * cellHeight) + ((rows + 1) * Gap);

        // One factor for the whole picture; a scale never enlarges, and the library limit always holds
        var (targetWidth, targetHeight) = (scale ?? ImageScale.FromMaxSize(DefaultMaxSize)).Resolve(naturalWidth, naturalHeight);
        var factor = naturalWidth >= naturalHeight ? targetWidth / (double)naturalWidth : targetHeight / (double)naturalHeight;
        factor = Math.Min(factor, Surface.MaxDimension / (double)Math.Max(naturalWidth, naturalHeight));
        factor = Math.Min(factor, 1.0);
        var width = Math.Max(1, (int)Math.Round(naturalWidth * factor));
        var height = Math.Max(1, (int)Math.Round(naturalHeight * factor));

        // Each tile is fitted into its cell with its aspect ratio kept, and centered
        var placed = new List<CropRectangle>(count);
        for (var index = 0; index < count; index++)
        {
            var cellX = Gap + ((index % columns) * (cellWidth + Gap));
            var cellY = Gap + ((index / columns) * (cellHeight + Gap));
            var fit = Math.Min(cellWidth / (double)sizes[index].Width, cellHeight / (double)sizes[index].Height);
            var tileWidth = sizes[index].Width * fit;
            var tileHeight = sizes[index].Height * fit;
            var x = (int)Math.Round((cellX + ((cellWidth - tileWidth) / 2)) * factor);
            var y = (int)Math.Round((cellY + ((cellHeight - tileHeight) / 2)) * factor);
            var w = Math.Max(1, (int)Math.Round(tileWidth * factor));
            var h = Math.Max(1, (int)Math.Round(tileHeight * factor));
            x = Math.Clamp(x, 0, Math.Max(0, width - w));
            y = Math.Clamp(y, 0, Math.Max(0, height - h));
            placed.Add(new CropRectangle(x, y, Math.Min(w, width), Math.Min(h, height)));
        }

        return new MontageLayout(columns, rows, width, height, placed);
    }

    /// <summary>
    ///     Copies a picture onto the canvas.
    /// </summary>
    /// <param name="source">The picture.</param>
    /// <param name="canvas">The canvas.</param>
    /// <param name="left">The left edge in the canvas.</param>
    /// <param name="top">The top edge in the canvas.</param>
    private static void Copy(Surface source, Surface canvas, int left, int top)
    {
        for (var row = 0; row < source.Height; row++)
        {
            source.GetRowSpan(row)[..source.Width].CopyTo(canvas.GetRowSpan(top + row)[left..]);
        }
    }

    /// <summary>
    ///     Draws the label of every tile at its top-left corner.
    /// </summary>
    /// <param name="canvas">The composed picture.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="tiles">The tiles with their labels.</param>
    private static void DrawLabels(Surface canvas, MontageLayout layout, IReadOnlyList<MontageTile> tiles)
    {
        var painter = new CanvasPainter(canvas);
        var font = SystemFontCatalog.LoadBundledFallback(serif: false, fixedPitch: false, bold: true, italic: false);
        for (var index = 0; index < tiles.Count; index++)
        {
            var area = layout.Tiles[index];
            var size = Math.Clamp(Math.Min(area.Width, area.Height) / LabelSizeDivisor, MinLabelSize, MaxLabelSize);
            var padding = Math.Max(2f, size / 4f);
            var capHeight = size * CapHeightRatio;

            // A label wider than its tile is shortened with an ellipsis, so that it never leaves the tile
            var text = Shorten(tiles[index].Label, font, size, area.Width - (2 * padding));
            var textWidth = TextRenderer.MeasureText(text, font, size).Width;
            var plateWidth = Math.Min(area.Width, textWidth + (2 * padding));
            var plateHeight = Math.Min(area.Height, capHeight + (2 * padding));

            var plate = new PathBuilder()
                .MoveTo(new Vector2(area.X, area.Y))
                .LineTo(new Vector2(area.X + plateWidth, area.Y))
                .LineTo(new Vector2(area.X + plateWidth, area.Y + plateHeight))
                .LineTo(new Vector2(area.X, area.Y + plateHeight))
                .Close()
                .Build();
            painter.FillPath(plate, Plate);

            // The outline first, then the fill on top, so that the letters stay crisp
            var path = TextRenderer.CreateTextPath(
                text, font, size, area.X + padding, area.Y + padding + capHeight, TextAlign.Left);
            painter.StrokePath(path, new StrokeStyle(Math.Max(2f, size * OutlineRatio), LineCap.Round, LineJoin.Round), Black);
            painter.FillPath(path, White);
        }
    }

    /// <summary>
    ///     Shortens a label with an ellipsis until it fits a width.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The text size.</param>
    /// <param name="maxWidth">The width available for the text.</param>
    /// <returns>The label, or its start followed by <c>...</c>.</returns>
    private static string Shorten(string label, TrueTypeFont font, float size, float maxWidth)
    {
        if (TextRenderer.MeasureText(label, font, size).Width <= maxWidth)
        {
            return label;
        }

        for (var length = label.Length - 1; length > 0; length--)
        {
            var candidate = label[..length].TrimEnd() + "...";
            if (TextRenderer.MeasureText(candidate, font, size).Width <= maxWidth)
            {
                return candidate;
            }
        }

        return "...";
    }
}
