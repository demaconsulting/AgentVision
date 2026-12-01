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

namespace DemaConsulting.AgentVision.Core.Tests.Imaging;

/// <summary>
///     Unit tests for the ImageGrid unit: grid size, cell names, parsing, and the pixels of cells on a frame.
/// </summary>
/// <remarks>
///     The unit is pure arithmetic and text handling, so the tests need neither pictures nor an imaging library.
/// </remarks>
public class ImageGridTests
{
    /// <summary>
    ///     Test that the default grid is eight columns by six rows.
    /// </summary>
    [Fact]
    public void ImageGrid_Default_IsEightBySix()
    {
        // Arrange / Act: the default grid
        var grid = ImageGrid.Default;

        // Assert: 8 columns by 6 rows, written as 8x6
        Assert.Equal((8, 6), (grid.Columns, grid.Rows));
        Assert.Equal("8x6", grid.ToString());
    }

    /// <summary>
    ///     Test that grids at the limits are accepted and grids outside them are rejected.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="valid">Whether the grid is valid.</param>
    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(26, 26, true)]
    [InlineData(0, 6, false)]
    [InlineData(27, 6, false)]
    [InlineData(8, 0, false)]
    [InlineData(8, 27, false)]
    [InlineData(-1, 6, false)]
    public void ImageGrid_Constructor_Limits_AcceptsOneToTwentySix(int columns, int rows, bool valid)
    {
        // Arrange / Act: create the grid
        var exception = Record.Exception(() => new ImageGrid(columns, rows));

        // Assert: limits are accepted, everything outside them is rejected with an out-of-range exception
        if (valid)
        {
            Assert.Null(exception);
        }
        else
        {
            Assert.IsType<ArgumentOutOfRangeException>(exception);
        }
    }

    /// <summary>
    ///     Test that cell names are a column letter and a one-based row number.
    /// </summary>
    /// <param name="column">The zero-based column.</param>
    /// <param name="row">The zero-based row.</param>
    /// <param name="expected">The expected name.</param>
    [Theory]
    [InlineData(0, 0, "A1")]
    [InlineData(2, 2, "C3")]
    [InlineData(7, 5, "H6")]
    [InlineData(25, 25, "Z26")]
    [InlineData(0, 9, "A10")]
    public void ImageGrid_CellName_ColumnAndRow_ReturnsLetterAndNumber(int column, int row, string expected)
    {
        // Arrange / Act: name the cell
        var name = ImageGrid.CellName(column, row);

        // Assert: the cell name, which is also the text form of a GridCell
        Assert.Equal(expected, name);
        Assert.Equal(expected, new GridCell(column, row).ToString());
    }

    /// <summary>
    ///     Test that a column or row outside the naming range is rejected.
    /// </summary>
    /// <param name="column">The zero-based column.</param>
    /// <param name="row">The zero-based row.</param>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(26, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 26)]
    public void ImageGrid_CellName_OutsideNamingRange_Throws(int column, int row)
    {
        // Arrange / Act / Assert: the name of a cell that cannot exist is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageGrid.CellName(column, row));
    }

    /// <summary>
    ///     Test that grid sizes are read in either letter case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="columns">The expected number of columns.</param>
    /// <param name="rows">The expected number of rows.</param>
    [Theory]
    [InlineData("8x6", 8, 6)]
    [InlineData("8X6", 8, 6)]
    [InlineData("1x1", 1, 1)]
    [InlineData("26x26", 26, 26)]
    [InlineData("4x3", 4, 3)]
    [InlineData("08x6", 8, 6)]
    public void ImageGrid_TryParse_ValidText_ReturnsGrid(string text, int columns, int rows)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParse(text, out var grid);

        // Assert: both numbers are read
        Assert.True(parsed);
        Assert.Equal((columns, rows), (grid.Columns, grid.Rows));
    }

    /// <summary>
    ///     Test that text that is not a grid size is refused, and reported with a message by Parse.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("8")]
    [InlineData("x6")]
    [InlineData("8x")]
    [InlineData("0x6")]
    [InlineData("27x6")]
    [InlineData("8x27")]
    [InlineData("8x6x2")]
    [InlineData("ax6")]
    [InlineData("-8x6")]
    [InlineData("+8x6")]
    [InlineData(" 8x6")]
    [InlineData("8 x6")]
    [InlineData("8.0x6")]
    [InlineData("99999999999x6")]
    public void ImageGrid_TryParse_InvalidText_ReturnsFalse(string? text)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParse(text, out var grid);
        var exception = Assert.Throws<ArgumentException>(() => ImageGrid.Parse(text));

        // Assert: nothing is read, and Parse explains the accepted form
        Assert.False(parsed);
        Assert.Equal(default, grid);
        Assert.Contains("CxR", exception.Message);
        Assert.Contains("8x6", exception.Message);
    }

    /// <summary>
    ///     Test that single cells are read in either letter case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="column">The expected zero-based column.</param>
    /// <param name="row">The expected zero-based row.</param>
    [Theory]
    [InlineData("A1", 0, 0)]
    [InlineData("c3", 2, 2)]
    [InlineData("C3", 2, 2)]
    [InlineData("H6", 7, 5)]
    [InlineData("b10", 1, 9)]
    [InlineData("Z26", 25, 25)]
    public void ImageGrid_TryParseCell_ValidText_ReturnsCell(string text, int column, int row)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParseCell(text, out var cell);

        // Assert: the cell and its canonical upper-case name
        Assert.True(parsed);
        Assert.Equal(new GridCell(column, row), cell);
        Assert.Equal(text.ToUpperInvariant(), cell.ToString());
    }

    /// <summary>
    ///     Test that text that is not a cell name is refused.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("3C")]
    [InlineData("A0")]
    [InlineData("A01")]
    [InlineData("AA1")]
    [InlineData("A27")]
    [InlineData("C")]
    [InlineData("C-1")]
    [InlineData("C+3")]
    [InlineData("A 1")]
    [InlineData("A1x")]
    [InlineData("C3:")]
    [InlineData("1")]
    public void ImageGrid_TryParseCell_InvalidText_ReturnsFalse(string? text)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParseCell(text, out var cell);

        // Assert: nothing is read
        Assert.False(parsed);
        Assert.Equal(default, cell);
    }

    /// <summary>
    ///     Test that one cell or two corners are read and normalized to the top-left and bottom-right corner.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The expected normalized range.</param>
    [Theory]
    [InlineData("C3", "C3")]
    [InlineData("c3", "C3")]
    [InlineData("C3:D4", "C3:D4")]
    [InlineData("D4:C3", "C3:D4")]
    [InlineData("D3:C4", "C3:D4")]
    [InlineData("c4:d3", "C3:D4")]
    [InlineData("C3:C3", "C3")]
    public void ImageGrid_TryParseCellRange_ValidText_ReturnsNormalizedRange(string text, string expected)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParseCellRange(text, out var range);

        // Assert: the corners are in canonical order, whichever order they were written in
        Assert.True(parsed);
        Assert.Equal(expected, range.ToString());
        Assert.Equal(range, ImageGrid.ParseCellRange(text));
    }

    /// <summary>
    ///     Test that text that is not a cell range is refused, and reported with a message by ParseCellRange.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C3:")]
    [InlineData(":C3")]
    [InlineData("C3:D4:E5")]
    [InlineData("C3-D4")]
    [InlineData("C3::D4")]
    [InlineData("C3:D")]
    [InlineData("3C")]
    public void ImageGrid_TryParseCellRange_InvalidText_ReturnsFalse(string? text)
    {
        // Arrange / Act: read the text
        var parsed = ImageGrid.TryParseCellRange(text, out var range);
        var exception = Assert.Throws<ArgumentException>(() => ImageGrid.ParseCellRange(text));

        // Assert: nothing is read, and the message gives an example of each accepted form
        Assert.False(parsed);
        Assert.Equal(default, range);
        Assert.Contains("C3", exception.Message);
        Assert.Contains("C3:D4", exception.Message);
    }

    /// <summary>
    ///     Test that a cell exists only inside the grid.
    /// </summary>
    [Fact]
    public void ImageGrid_Contains_Cell_IsTrueOnlyInsideTheGrid()
    {
        // Arrange: an 8x6 grid
        var grid = ImageGrid.Default;

        // Act / Assert: the corners exist, one past them does not
        Assert.True(grid.Contains(new GridCell(0, 0)));
        Assert.True(grid.Contains(new GridCell(7, 5)));
        Assert.False(grid.Contains(new GridCell(8, 0)));
        Assert.False(grid.Contains(new GridCell(0, 6)));
        Assert.False(grid.Contains(new GridCell(-1, 0)));
    }

    /// <summary>
    ///     Test the pixels of cells on a frame that divides evenly.
    /// </summary>
    [Fact]
    public void ImageGrid_GetCellBounds_EvenFrame_ReturnsEqualCells()
    {
        // Arrange: a 640x480 frame, which an 8x6 grid divides into cells of 80x80
        var grid = ImageGrid.Default;

        // Act / Assert: the first, an inner, and the last cell
        Assert.Equal(new CropRectangle(0, 0, 80, 80), grid.GetCellBounds(0, 0, 640, 480));
        Assert.Equal(new CropRectangle(80, 80, 80, 80), grid.GetCellBounds(1, 1, 640, 480));
        Assert.Equal(new CropRectangle(560, 400, 80, 80), grid.GetCellBounds(7, 5, 640, 480));
    }

    /// <summary>
    ///     Test that cells tile a frame whose size does not divide evenly, with no gap and no overlap.
    /// </summary>
    /// <param name="frameWidth">The width of the frame.</param>
    /// <param name="frameHeight">The height of the frame.</param>
    [Theory]
    [InlineData(100, 75)]
    [InlineData(641, 479)]
    [InlineData(8, 6)]
    [InlineData(1921, 1081)]
    public void ImageGrid_GetCellBounds_UnevenFrame_TilesTheFrameExactly(int frameWidth, int frameHeight)
    {
        // Arrange: an 8x6 grid
        var grid = ImageGrid.Default;

        // Act: the bounds of every cell
        var cells = new CropRectangle[grid.Columns, grid.Rows];
        for (var column = 0; column < grid.Columns; column++)
        {
            for (var row = 0; row < grid.Rows; row++)
            {
                cells[column, row] = grid.GetCellBounds(column, row, frameWidth, frameHeight);
            }
        }

        // Assert: every row of cells starts at 0, each cell starts where the previous one ends, and the last ends at
        // the width; the same for columns and the height; every cell has at least one pixel
        for (var row = 0; row < grid.Rows; row++)
        {
            Assert.Equal(0, cells[0, row].X);
            for (var column = 1; column < grid.Columns; column++)
            {
                Assert.Equal(cells[column - 1, row].X + cells[column - 1, row].Width, cells[column, row].X);
            }

            Assert.Equal(frameWidth, cells[grid.Columns - 1, row].X + cells[grid.Columns - 1, row].Width);
        }

        for (var column = 0; column < grid.Columns; column++)
        {
            Assert.Equal(0, cells[column, 0].Y);
            for (var row = 1; row < grid.Rows; row++)
            {
                Assert.Equal(cells[column, row - 1].Y + cells[column, row - 1].Height, cells[column, row].Y);
            }

            Assert.Equal(frameHeight, cells[column, grid.Rows - 1].Y + cells[column, grid.Rows - 1].Height);
        }

        Assert.All(cells.Cast<CropRectangle>(), cell => Assert.True(cell.Width >= 1 && cell.Height >= 1));
    }

    /// <summary>
    ///     Test the exact pixels of cells on a frame that does not divide evenly.
    /// </summary>
    [Fact]
    public void ImageGrid_GetCellBounds_UnevenFrame_UsesFloorOfTheEdges()
    {
        // Arrange: a 100x75 frame: the column edges are 0,12,25,37,50,62,75,87,100 (the same for the rows up to 75)
        var grid = ImageGrid.Default;

        // Act / Assert: cells are 12 or 13 pixels, and the last cell touches the frame edge
        Assert.Equal(new CropRectangle(25, 25, 12, 12), grid.GetCellBounds(2, 2, 100, 75));
        Assert.Equal(new CropRectangle(87, 62, 13, 13), grid.GetCellBounds(7, 5, 100, 75));
    }

    /// <summary>
    ///     Test that a range of cells covers exactly the union of its cells.
    /// </summary>
    [Fact]
    public void ImageGrid_GetRange_Block_IsTheUnionOfItsCells()
    {
        // Arrange: a frame that does not divide evenly and the block C3:D4
        var grid = ImageGrid.Default;
        var range = ImageGrid.ParseCellRange("C3:D4");

        // Act: the bounds of the block and of its corner cells
        var block = grid.GetRange(range, 641, 479);
        var first = grid.GetCellBounds(2, 2, 641, 479);
        var last = grid.GetCellBounds(3, 3, 641, 479);

        // Assert: the block runs from the top-left of the first cell to the bottom-right of the last cell
        Assert.Equal(first.X, block.X);
        Assert.Equal(first.Y, block.Y);
        Assert.Equal(last.X + last.Width, block.X + block.Width);
        Assert.Equal(last.Y + last.Height, block.Y + block.Height);
        Assert.Equal(new CropRectangle(160, 160, 160, 160), grid.GetRange(range, 640, 480));
    }

    /// <summary>
    ///     Test that a range built with its corners the wrong way round is read as the same block as the normalized one,
    ///     whichever corners are swapped, and never gives a negative size.
    /// </summary>
    [Theory]
    [InlineData(3, 3, 2, 2)]
    [InlineData(3, 2, 2, 3)]
    [InlineData(2, 3, 3, 2)]
    [InlineData(2, 2, 3, 3)]
    public void ImageGrid_GetRange_ReversedCorners_IsTheSameBlockAsNormalized(int firstColumn, int firstRow, int lastColumn, int lastRow)
    {
        // Arrange: the block C3:D4 written with each combination of corners, as a public value can be built
        var grid = ImageGrid.Default;
        var range = new GridCellRange(new GridCell(firstColumn, firstRow), new GridCell(lastColumn, lastRow));

        // Act: the bounds of the block on a frame that does not divide evenly
        var block = grid.GetRange(range, 641, 479);

        // Assert: the same rectangle as the parsed range C3:D4, with a positive size
        Assert.Equal(grid.GetRange(ImageGrid.ParseCellRange("C3:D4"), 641, 479), block);
        Assert.True(block.Width > 0 && block.Height > 0);
    }

    /// <summary>
    ///     Test that a custom grid has its own cell names and cell sizes.
    /// </summary>
    [Fact]
    public void ImageGrid_GetCellBounds_CustomGrid_UsesItsOwnCells()
    {
        // Arrange: a 4x3 grid
        var grid = new ImageGrid(4, 3);

        // Act / Assert: the last cell of the grid is D3 and covers the bottom-right quarter-by-third
        Assert.Equal(new CropRectangle(480, 320, 160, 160), grid.GetCellBounds(3, 2, 640, 480));
    }

    /// <summary>
    ///     Test that a cell outside the grid is rejected with a message that names the cell and the grid.
    /// </summary>
    /// <param name="cell">The cell, as text.</param>
    [Theory]
    [InlineData("H7")]
    [InlineData("I1")]
    [InlineData("A1:H7")]
    public void ImageGrid_GetRange_CellOutsideGrid_ThrowsWithMessage(string cell)
    {
        // Arrange: an 8x6 grid
        var grid = ImageGrid.Default;
        var range = ImageGrid.ParseCellRange(cell);

        // Act / Assert: the cell is rejected, and the message names it and the grid
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetRange(range, 640, 480));
        Assert.Contains("8x6", exception.Message);
        Assert.Contains(range.Last.ToString(), exception.Message);
    }

    /// <summary>
    ///     Test that a frame smaller than the grid is rejected, and one that has one pixel per cell is accepted.
    /// </summary>
    [Fact]
    public void ImageGrid_GetCellBounds_FrameSmallerThanGrid_Throws()
    {
        // Arrange: an 8x6 grid
        var grid = ImageGrid.Default;

        // Act / Assert: 7 pixels cannot hold 8 columns, 5 pixels cannot hold 6 rows, and 8x6 gives one pixel per cell
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetCellBounds(0, 0, 7, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetCellBounds(0, 0, 8, 5));
        Assert.Equal(new CropRectangle(7, 5, 1, 1), grid.GetCellBounds(7, 5, 8, 6));
    }

    /// <summary>
    ///     Test that the invalid default value of the struct is refused instead of dividing by zero.
    /// </summary>
    [Fact]
    public void ImageGrid_GetCellBounds_DefaultStruct_ThrowsInvalidOperation()
    {
        // Arrange: the default value of the struct has no columns and no rows
        var grid = default(ImageGrid);

        // Act / Assert: using it fails clearly
        Assert.Throws<InvalidOperationException>(() => grid.GetCellBounds(0, 0, 640, 480));
        Assert.Throws<InvalidOperationException>(() => grid.ColumnEdge(0, 640));
    }
}
