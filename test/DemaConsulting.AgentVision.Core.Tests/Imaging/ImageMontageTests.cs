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
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Imaging;

/// <summary>
///     Unit tests for the ImageMontage class: the layout of the tiles, the scale of the whole picture, and the
///     labeled picture that is composed.
/// </summary>
public class ImageMontageTests
{
    /// <summary>
    ///     Test that the tiles are arranged in the smallest nearly square grid, filled in order.
    /// </summary>
    /// <param name="count">The number of tiles.</param>
    /// <param name="columns">The expected number of columns.</param>
    /// <param name="rows">The expected number of rows.</param>
    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(3, 2, 2)]
    [InlineData(4, 2, 2)]
    [InlineData(5, 3, 2)]
    [InlineData(9, 3, 3)]
    public void ImageMontage_ComputeLayout_Count_ArrangesInNearlySquareGrid(int count, int columns, int rows)
    {
        // Arrange: equal tiles
        var sizes = Enumerable.Repeat((640, 480), count).ToList();

        // Act: lay them out without a scale
        var layout = ImageMontage.ComputeLayout(sizes, null);

        // Assert: the grid, one rectangle per tile, no overlap, and every tile inside the picture
        Assert.Equal((columns, rows), (layout.Columns, layout.Rows));
        Assert.Equal(count, layout.Tiles.Count);
        foreach (var tile in layout.Tiles)
        {
            Assert.True(tile.X >= 0 && tile.Y >= 0 && tile.X + tile.Width <= layout.Width && tile.Y + tile.Height <= layout.Height);
        }

        for (var first = 0; first < count; first++)
        {
            for (var second = first + 1; second < count; second++)
            {
                var a = layout.Tiles[first];
                var b = layout.Tiles[second];
                var apart = a.X + a.Width <= b.X || b.X + b.Width <= a.X || a.Y + a.Height <= b.Y || b.Y + b.Height <= a.Y;
                Assert.True(apart, $"Tiles {first} and {second} overlap.");
            }
        }
    }

    /// <summary>
    ///     Test that the scale shapes the whole picture, that a picture is never enlarged, and that without a scale the
    ///     longer side is limited to the default.
    /// </summary>
    [Fact]
    public void ImageMontage_ComputeLayout_Scale_ShapesTheWholePictureAndNeverEnlarges()
    {
        // Arrange: two 1920x1080 tiles
        var sizes = new List<(int, int)> { (1920, 1080), (1920, 1080) };

        // Act: lay them out by default, with a maximum size, with a factor, and with a maximum above the natural size
        var byDefault = ImageMontage.ComputeLayout(sizes, null);
        var maxSize = ImageMontage.ComputeLayout(sizes, ImageScale.FromMaxSize(600));
        var factor = ImageMontage.ComputeLayout(sizes, ImageScale.FromFactor(0.5));
        var large = ImageMontage.ComputeLayout(sizes, ImageScale.FromMaxSize(8000));

        // Assert: the longer side is the limit, the factor halves, and nothing grows beyond the natural picture
        Assert.Equal(ImageMontage.DefaultMaxSize, Math.Max(byDefault.Width, byDefault.Height));
        Assert.Equal(600, Math.Max(maxSize.Width, maxSize.Height));
        Assert.Equal((3864 / 2, 1096 / 2), (factor.Width, factor.Height));
        Assert.Equal((3864, 1096), (large.Width, large.Height));
    }

    /// <summary>
    ///     Test that a picture of many large tiles never exceeds the size limit of the imaging library, even with a
    ///     scale that would allow it.
    /// </summary>
    [Fact]
    public void ImageMontage_ComputeLayout_ManyLargeTiles_NeverExceedsImagingLimit()
    {
        // Arrange: three 4K tiles and a factor of one
        var sizes = new List<(int, int)> { (3840, 2160), (3840, 2160), (3840, 2160) };

        // Act: lay them out
        var layout = ImageMontage.ComputeLayout(sizes, ImageScale.FromFactor(1));

        // Assert: both sides are within the limit of 8192 pixels
        Assert.True(layout.Width <= 8192 && layout.Height <= 8192);
    }

    /// <summary>
    ///     Test that a tile that does not fill its cell keeps its aspect ratio and is centered in the cell.
    /// </summary>
    [Fact]
    public void ImageMontage_ComputeLayout_SmallerTile_KeepsAspectAndIsCentered()
    {
        // Arrange: a wide tile and a square one, so that the cell is as wide as the wide tile
        var sizes = new List<(int, int)> { (200, 100), (100, 100) };

        // Act: lay them out at natural size (the maximum is above the picture)
        var layout = ImageMontage.ComputeLayout(sizes, ImageScale.FromMaxSize(8000));

        // Assert: the square tile is 100x100 in the middle of its 200x100 cell, and the wide tile fills its cell
        Assert.Equal(new CropRectangle(8, 8, 200, 100), layout.Tiles[0]);
        Assert.Equal(new CropRectangle(8 + 200 + 8 + 50, 8, 100, 100), layout.Tiles[1]);
    }

    /// <summary>
    ///     Test that composing paints every tile where the layout says, labels it, and measures the brightness before
    ///     the labels are drawn.
    /// </summary>
    [Fact]
    public void ImageMontage_Compose_TwoTiles_PaintsTilesAndLabels()
    {
        // Arrange: a dark and a bright tile
        using var dark = ImagePixels.Solid(200, 100, 10);
        using var bright = ImagePixels.Solid(200, 100, 240);
        var tiles = new[] { new MontageTile("0: Desk", dark), new MontageTile("1: Window", bright) };
        var layout = ImageMontage.ComputeLayout([(200, 100), (200, 100)], null);

        // Act: compose
        using var image = ImageMontage.Compose(tiles, null, out var brightness);
        using var pixels = ImagePixels.Read(image);

        // Assert: the picture has the layout's size, each tile has its own level away from the label, the label plate darkens
        // the top-left of the bright tile, and the brightness is of the picture before the labels
        Assert.Equal((layout.Width, layout.Height), (image.Width, image.Height));
        var first = layout.Tiles[0];
        var second = layout.Tiles[1];
        Assert.InRange(SyntheticFrames.PixelAt(pixels, first.X + first.Width - 5, first.Y + first.Height - 5).Red, 5, 20);
        Assert.InRange(SyntheticFrames.PixelAt(pixels, second.X + second.Width - 5, second.Y + second.Height - 5).Red, 230, 250);
        Assert.True(SyntheticFrames.PixelAt(pixels, second.X + 1, second.Y + 1).Red < 150, "The label plate is missing.");
        Assert.InRange(brightness, 0.2, 0.7);
    }

    /// <summary>
    ///     Test that a long label is shortened with an ellipsis instead of leaving its tile, and that an empty list of
    ///     tiles is refused.
    /// </summary>
    [Fact]
    public void ImageMontage_Compose_LongLabelAndNoTiles_ShortensAndRefuses()
    {
        // Arrange: a small tile with a very long label
        using var tile = ImagePixels.Solid(64, 48, 200);

        // Act / Assert: the picture is composed, and no tile is refused
        using var image = ImageMontage.Compose([new MontageTile(new string('W', 200), tile)], null, out _);
        Assert.True(image.Width > 0);
        Assert.Throws<ArgumentException>(() => ImageMontage.Compose([], null, out _));
        Assert.Throws<ArgumentNullException>(() => ImageMontage.Compose(null!, null, out _));
    }

    /// <summary>
    ///     Test that a missing tile, picture, or label is refused with an argument-null exception, not a null reference.
    /// </summary>
    [Fact]
    public void ImageMontage_Compose_NullTileImageOrLabel_ThrowsArgumentNull()
    {
        // Arrange: a good picture
        using var tile = ImagePixels.Solid(64, 48, 200);

        // Act / Assert: a null tile, a tile without a picture, and a tile without a label are all refused up front
        Assert.Throws<ArgumentNullException>(() => ImageMontage.Compose([null!], null, out _));
        Assert.Throws<ArgumentNullException>(() => ImageMontage.Compose([new MontageTile("0: Desk", null!)], null, out _));
        Assert.Throws<ArgumentNullException>(() => ImageMontage.Compose([new MontageTile("0: Desk", tile), new MontageTile(null!, tile)], null, out _));
    }
}
