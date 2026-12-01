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
///     Unit tests for the GridOverlay unit, which draws the labeled grid, through the public operations that use it
///     (<see cref="CameraImage.DrawGrid"/> and <see cref="ImageOutputOptions.Apply"/>).
/// </summary>
/// <remarks>
///     The tests check observable output on solid pictures: which pixels differ from the source (lines, labels) and
///     which are identical (everything else). They never compare exact antialiased values, so they hold for any
///     faithful drawing and need no camera hardware.
/// </remarks>
public class GridOverlayTests
{
    /// <summary>
    ///     The width of the frame that most tests draw on; an 8x6 grid gives cells of 80x80 pixels.
    /// </summary>
    private const int FrameWidth = 640;

    /// <summary>
    ///     The height of the frame that most tests draw on.
    /// </summary>
    private const int FrameHeight = 480;

    /// <summary>
    ///     Draws the default grid over a whole frame.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The picture with the grid; the caller disposes it.</returns>
    private static CameraImage DrawWholeFrame(CameraImage frame) =>
        frame.DrawGrid(ImageGrid.Default, new CropRectangle(0, 0, frame.Width, frame.Height), frame.Width, frame.Height);

    /// <summary>
    ///     Test that drawing the grid keeps the size of the picture.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_WholeFrame_KeepsDimensions()
    {
        // Arrange: a solid frame
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);

        // Act: draw the grid
        using var drawn = DrawWholeFrame(frame);

        // Assert: the size is unchanged
        Assert.Equal((FrameWidth, FrameHeight), (drawn.Width, drawn.Height));
    }

    /// <summary>
    ///     Test that the pixels along a grid line differ from the source, on dark, medium, and light pictures, and
    ///     that the pixels inside the cells are untouched.
    /// </summary>
    /// <param name="level">The gray level of the frame.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(255)]
    public void GridOverlay_Draw_GridLines_ChangePixelsOnTheLinesOnly(byte level)
    {
        // Arrange: a solid frame; the grid has vertical lines at x = 80, 160, ... and horizontal lines at y = 80, ...
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, level);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid and read the pixels
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);

        // Assert: pixels on a vertical line and on a horizontal line differ from the source, in every cell row and
        // column that was tested
        foreach (var lineX in new[] { 80, 240, 560 })
        {
            Assert.NotEqual(SyntheticFrames.PixelAt(before, lineX, 45), SyntheticFrames.PixelAt(after, lineX, 45));
            Assert.NotEqual(SyntheticFrames.PixelAt(before, lineX - 1, 300), SyntheticFrames.PixelAt(after, lineX - 1, 300));
        }

        foreach (var lineY in new[] { 80, 240, 400 })
        {
            Assert.NotEqual(SyntheticFrames.PixelAt(before, 45, lineY), SyntheticFrames.PixelAt(after, 45, lineY));
            Assert.NotEqual(SyntheticFrames.PixelAt(before, 300, lineY - 1), SyntheticFrames.PixelAt(after, 300, lineY - 1));
        }

        // Assert: a pixel inside each cell, away from the lines and from the label at the top-left, is unchanged
        for (var row = 0; row < 6; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                var x = (column * 80) + 50;
                var y = (row * 80) + 50;
                Assert.Equal(SyntheticFrames.PixelAt(before, x, y), SyntheticFrames.PixelAt(after, x, y));
            }
        }
    }

    /// <summary>
    ///     Test that no line is drawn on the border of the picture.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_PictureBorder_HasNoLine()
    {
        // Arrange: a solid frame
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);

        // Assert: the outermost row and column are untouched, away from the cell labels as well as at the corners
        foreach (var (x, y) in new[] { (0, 45), (0, 300), (639, 45), (639, 300), (45, 0), (300, 0), (45, 479), (300, 479), (0, 0), (639, 479) })
        {
            Assert.Equal(SyntheticFrames.PixelAt(before, x, y), SyntheticFrames.PixelAt(after, x, y));
        }
    }

    /// <summary>
    ///     Test that a boundary one pixel from the edge of the picture does not paint the border of the picture, even
    ///     though the lines are wider than one pixel, and that the line itself is still drawn next to the border.
    /// </summary>
    /// <param name="vertical">Whether the boundary is a vertical line (otherwise a horizontal one).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GridOverlay_Draw_BoundaryOnePixelFromEdge_LeavesTheBorderUntouched(bool vertical)
    {
        // Arrange: a picture that shows a strip of the frame starting one pixel before the boundary at 80
        var region = vertical ? new CropRectangle(79, 0, 200, FrameHeight) : new CropRectangle(0, 79, FrameWidth, 200);
        using var frame = ImagePixels.Solid(region.Width, region.Height, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid of the full frame on it
        using var drawn = frame.DrawGrid(ImageGrid.Default, region, FrameWidth, FrameHeight);
        using var after = ImagePixels.Read(drawn);

        // Assert: no pixel of the outermost ring changed
        var changedBorder = ImagePixels.Differences(before, after)
            .Where(pixel => pixel.X == 0 || pixel.Y == 0 || pixel.X == region.Width - 1 || pixel.Y == region.Height - 1)
            .ToList();
        Assert.Empty(changedBorder);

        // Assert: the line next to the border was drawn
        var lineSide = vertical ? (1, 60) : (60, 1);
        Assert.NotEqual(
            SyntheticFrames.PixelAt(before, lineSide.Item1, lineSide.Item2),
            SyntheticFrames.PixelAt(after, lineSide.Item1, lineSide.Item2));
    }

    /// <summary>
    ///     Test that every line is on its cell boundary at every row and column of the picture: on a solid picture the
    ///     changed pixels of the lines are exactly the pixels within the stroke width of a boundary.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_WholeFrame_ChangesOnlyPixelsNearTheBoundariesAndLabels()
    {
        // Arrange: a solid frame
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid and find every changed pixel
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);
        var changed = ImagePixels.Differences(before, after);

        // Assert: along the whole of every vertical and horizontal boundary the pixels changed (the lines run from edge
        // to edge, except for the untouched border), so the lines are complete
        foreach (var lineX in Enumerable.Range(1, 7).Select(index => index * 80))
        {
            for (var y = 1; y < FrameHeight - 1; y++)
            {
                Assert.True(
                    before[lineX, y] != after[lineX, y] || before[lineX - 1, y] != after[lineX - 1, y],
                    $"The vertical boundary at x={lineX} has no line at y={y}.");
            }
        }

        foreach (var lineY in Enumerable.Range(1, 5).Select(index => index * 80))
        {
            for (var x = 1; x < FrameWidth - 1; x++)
            {
                Assert.True(
                    before[x, lineY] != after[x, lineY] || before[x, lineY - 1] != after[x, lineY - 1],
                    $"The horizontal boundary at y={lineY} has no line at x={x}.");
            }
        }

        // Assert: every changed pixel is near a boundary or inside the label corner of a cell (the top-left 60x40 pixels)
        Assert.All(changed, pixel => Assert.True(
            Math.Abs(pixel.X - (Math.Round(pixel.X / 80.0) * 80)) <= 2
            || Math.Abs(pixel.Y - (Math.Round(pixel.Y / 80.0) * 80)) <= 2
            || ((pixel.X % 80) < 60 && (pixel.Y % 80) < 40),
            $"Pixel {pixel} is neither near a boundary nor in a label."));
    }

    /// <summary>
    ///     Test that on a large picture, where the strokes are wider, every changed pixel is still near a cell boundary or
    ///     inside the label corner of a cell, so the wider lines change nothing elsewhere.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_LargeFrame_RealCanvasNet_ChangesOnlyWideLineAndLabelPixels()
    {
        // Arrange: a 1280x960 frame with the default grid: cells of 160x160 pixels, and strokes 2.4 times as wide as at 400
        using var frame = ImagePixels.Solid(1280, 960, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid and find every changed pixel
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);
        var changed = ImagePixels.Differences(before, after);

        // Assert: the lines are wider than on the small picture (a pixel three away from a boundary changes), and every
        // changed pixel is within the stroke width of a boundary or inside the label corner (the top-left 120x80 pixels)
        Assert.Contains(changed, pixel => pixel.Y == 300 && Math.Abs(pixel.X - 320) == 3);
        Assert.All(changed, pixel => Assert.True(
            Math.Abs(pixel.X - (Math.Round(pixel.X / 160.0) * 160)) <= 5
            || Math.Abs(pixel.Y - (Math.Round(pixel.Y / 160.0) * 160)) <= 5
            || ((pixel.X % 160) < 120 && (pixel.Y % 160) < 80),
            $"Pixel {pixel} is neither near a boundary nor in a label."));
    }

    /// <summary>
    ///     Test that a cell label is drawn at the top-left of the cell, and that it has a light fill and a dark
    ///     outline so that it can be read on any background.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_CellLabel_IsOutlinedText()
    {
        // Arrange: a medium gray frame, on which both white and black stand out
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid, and look at the top-left of cell C3 (160,160), away from the lines at x=160 and y=160
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);
        var labelPixels = new List<(byte Red, byte Green, byte Blue)>();
        for (var y = 165; y < 190; y++)
        {
            for (var x = 165; x < 200; x++)
            {
                if (!before[x, y].Equals(after[x, y]))
                {
                    labelPixels.Add(SyntheticFrames.PixelAt(after, x, y));
                }
            }
        }

        // Assert: the label changed pixels, with white inside and a dark outline around it
        Assert.NotEmpty(labelPixels);
        Assert.Contains(labelPixels, pixel => pixel.Red >= 220);
        Assert.Contains(labelPixels, pixel => pixel.Red <= 40);
    }

    /// <summary>
    ///     Test that only the lines inside a selected region are drawn, mapped to the picture of the region.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_Region_DrawsOnlyInnerLinesAtMappedPositions()
    {
        // Arrange: the cells B2:C3, which are 160x160 pixels at (80,80); the only inner boundaries are x=160 and y=160
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        var options = new ImageOutputOptions { Region = ImageRegion.FromCells("B2:C3"), ShowGrid = true };
        using var plain = new ImageOutputOptions { Region = options.Region }.Apply(frame);

        // Act: apply the options, and compare with the same region without the grid
        using var rendered = options.Apply(frame);
        using var before = ImagePixels.Read(plain.Image);
        using var after = ImagePixels.Read(rendered.Image);
        var differences = ImagePixels.Differences(before, after);

        // Assert: on a row away from the labels, only the columns around the one inner line (at 80 in the picture)
        // differ, and none at the border of the picture
        var row = differences.Where(difference => difference.Y == 60).Select(difference => difference.X).ToList();
        Assert.Contains(79, row);
        Assert.Contains(80, row);
        Assert.All(row, x => Assert.InRange(x, 77, 82));

        // Assert: the same for a column away from the labels and the horizontal line at 80 in the picture
        var column = differences.Where(difference => difference.X == 60).Select(difference => difference.Y).ToList();
        Assert.Contains(79, column);
        Assert.Contains(80, column);
        Assert.All(column, y => Assert.InRange(y, 77, 82));
    }

    /// <summary>
    ///     Test that the lines move with a scaled region, because the grid is drawn after the scale.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_ScaledRegion_MapsLinesToTheScaledPicture()
    {
        // Arrange: the cells B2:C3 scaled to 80 pixels, so the inner line at 80 in the region is at 40
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("B2:C3"),
            Scale = ImageScale.FromMaxSize(80),
            ShowGrid = true
        };
        using var plain = new ImageOutputOptions { Region = options.Region, Scale = options.Scale }.Apply(frame);

        // Act: apply the options, and compare with the same region and scale without the grid
        using var rendered = options.Apply(frame);
        using var before = ImagePixels.Read(plain.Image);
        using var after = ImagePixels.Read(rendered.Image);
        var row = ImagePixels.Differences(before, after).Where(difference => difference.Y == 30).Select(difference => difference.X).ToList();

        // Assert: the picture keeps the scaled size, and the line is at 40
        Assert.Equal((80, 80), (rendered.Image.Width, rendered.Image.Height));
        Assert.Contains(39, row);
        Assert.Contains(40, row);
        Assert.All(row, x => Assert.InRange(x, 37, 42));
    }

    /// <summary>
    ///     Test that a region shows the names of the full frame: the cell C3 and the cell D4 carry different labels.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_RegionOfOneCell_LabelsWithTheFullFrameName()
    {
        // Arrange: a frame, and the same grid options for the cells C3 and D4
        using var frame = ImagePixels.Solid(FrameWidth, FrameHeight, 128);
        using var c3 = new ImageOutputOptions { Region = ImageRegion.FromCells("C3"), ShowGrid = true }.Apply(frame);
        using var d4 = new ImageOutputOptions { Region = ImageRegion.FromCells("D4"), ShowGrid = true }.Apply(frame);
        using var plain = new ImageOutputOptions { Region = ImageRegion.FromCells("C3") }.Apply(frame);

        // Act: read the pictures
        using var c3Pixels = ImagePixels.Read(c3.Image);
        using var d4Pixels = ImagePixels.Read(d4.Image);
        using var plainPixels = ImagePixels.Read(plain.Image);

        // Assert: both have a label (no lines exist inside a single cell), and the labels differ, so the label is the
        // name of the cell in the full frame (C3 and D4) and not the name in the region (A1 for both)
        Assert.NotEmpty(ImagePixels.Differences(plainPixels, c3Pixels));
        Assert.NotEmpty(ImagePixels.Differences(plainPixels, d4Pixels));
        Assert.NotEmpty(ImagePixels.Differences(c3Pixels, d4Pixels));
    }

    /// <summary>
    ///     Test that the label of a one-cell close-up is the very text that the full-frame picture shows for that cell:
    ///     the pixels of the label are identical to those of the label in the full-frame picture, so the text is the
    ///     full-frame name and not the name in the region.
    /// </summary>
    /// <param name="cell">The cell of the close-up.</param>
    /// <param name="column">The zero-based column of the cell.</param>
    /// <param name="row">The zero-based row of the cell.</param>
    [Theory]
    [InlineData("C3", 2, 2)]
    [InlineData("D4", 3, 3)]
    [InlineData("H6", 7, 5)]
    public void GridOverlay_Draw_RegionOfOneCell_LabelIsIdenticalToTheFullFrameLabel(string cell, int column, int row)
    {
        // Arrange: a small frame (cells of 40x40 pixels, so that the text size is the same minimum in the whole picture
        // and in the close-up), the whole frame with its grid, and a close-up of one cell with the same grid
        using var frame = ImagePixels.Solid(320, 240, 128);
        using var whole = DrawWholeFrame(frame);
        using var closeUp = new ImageOutputOptions { Region = ImageRegion.FromCells(cell), ShowGrid = true }.Apply(frame);
        using var plain = new ImageOutputOptions { Region = ImageRegion.FromCells(cell) }.Apply(frame);
        using var wholePixels = ImagePixels.Read(whole);
        using var closeUpPixels = ImagePixels.Read(closeUp.Image);
        using var plainPixels = ImagePixels.Read(plain.Image);

        // Act: compare the corner of the cell where the label sits (clear of the lines at the cell boundary)
        var mismatches = new List<(int X, int Y)>();
        var labelPixels = 0;
        for (var y = 3; y < 22; y++)
        {
            for (var x = 3; x < 32; x++)
            {
                if (!closeUpPixels[x, y].Equals(wholePixels[(column * 40) + x, (row * 40) + y]))
                {
                    mismatches.Add((x, y));
                }

                if (!closeUpPixels[x, y].Equals(plainPixels[x, y]))
                {
                    labelPixels++;
                }
            }
        }

        // Assert: the label is there, and it is the same drawing as the label of that cell in the full frame
        Assert.True(labelPixels > 20, "The close-up has no label.");
        Assert.Empty(mismatches);
    }

    /// <summary>
    ///     Test that a label that does not fit its cell is left out and that the lines remain.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_TinyCells_OmitLabelsButKeepLines()
    {
        // Arrange: a 20x20 frame with a 2x2 grid, which has cells of 10x10 pixels: too small for a legible label
        using var frame = ImagePixels.Solid(20, 20, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid
        using var drawn = frame.DrawGrid(new ImageGrid(2, 2), new CropRectangle(0, 0, 20, 20), 20, 20);
        using var after = ImagePixels.Read(drawn);
        var differences = ImagePixels.Differences(before, after);

        // Assert: the lines at 10 are drawn, and nothing else is: every changed pixel is near a line
        Assert.NotEmpty(differences);
        Assert.All(differences, difference => Assert.True(
            difference.X is >= 8 and <= 11 || difference.Y is >= 8 and <= 11,
            $"Pixel {difference} is not on a grid line."));
    }

    /// <summary>
    ///     Test that a grid with one cell draws no line and does not fail.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_SingleCellGrid_HasNoLines()
    {
        // Arrange: a frame and a grid of one cell
        using var frame = ImagePixels.Solid(200, 150, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid
        using var drawn = frame.DrawGrid(new ImageGrid(1, 1), new CropRectangle(0, 0, 200, 150), 200, 150);
        using var after = ImagePixels.Read(drawn);

        // Assert: the center of the picture is untouched (no line crosses it), and the label A1 is at the top-left
        Assert.Equal(SyntheticFrames.PixelAt(before, 100, 75), SyntheticFrames.PixelAt(after, 100, 75));
        Assert.Equal(SyntheticFrames.PixelAt(before, 0, 75), SyntheticFrames.PixelAt(after, 0, 75));
        Assert.NotEmpty(ImagePixels.Differences(before, after));
    }

    /// <summary>
    ///     Test that the overlay draws something but never covers the picture, also on a modest picture where the
    ///     cells are only 40 pixels wide.
    /// </summary>
    [Fact]
    public void GridOverlay_Draw_SmallFrame_DoesNotCoverThePicture()
    {
        // Arrange: a 320x240 picture of one color
        using var frame = ImagePixels.Solid(320, 240, 128);
        using var before = ImagePixels.Read(frame);
        using var drawn = DrawWholeFrame(frame);
        using var after = ImagePixels.Read(drawn);

        // Act: find the changed pixels
        var changed = ImagePixels.Differences(before, after);

        // Assert: something was drawn, but far less than the whole picture
        Assert.NotEmpty(changed);
        Assert.True(changed.Count < (before.Width * before.Height) / 2, "The overlay must not cover the picture.");
    }
}
