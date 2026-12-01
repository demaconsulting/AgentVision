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

namespace DemaConsulting.AgentVision.Core.Imaging;

/// <summary>
///     A grid of named cells laid over a whole camera frame, such as 8 columns by 6 rows with the cells
///     <c>A1</c> to <c>H6</c>.
/// </summary>
/// <remarks>
///     <para>
///         The grid gives an agent a shared vocabulary for "that part of the picture": a first look at the frame
///         shows the grid, and the next picture asks for the cells of interest by name. Columns are letters
///         (<c>A</c> is the leftmost) and rows are numbers (<c>1</c> is the top), so the grid has at most 26
///         columns and 26 rows.
///     </para>
///     <para>
///         The grid is always defined over the <b>full frame</b>, never over a region of it, so a cell has the same
///         name and the same pixels whatever region or scale a picture is saved with. The edges of cell number
///         <c>i</c> of <c>n</c> on a side of <c>size</c> pixels are at <c>floor(i * size / n)</c>, so neighboring
///         cells tile the frame exactly, with no gap and no overlap, even when the size does not divide evenly.
///     </para>
///     <para>
///         The type is an immutable value, and every member is thread-safe. The default value (zero columns and
///         rows) is not a valid grid; use <see cref="Default"/> or the constructor.
///     </para>
/// </remarks>
public readonly record struct ImageGrid
{
    /// <summary>
    ///     The largest number of columns, which are named by the letters A to Z.
    /// </summary>
    public const int MaxColumns = 26;

    /// <summary>
    ///     The largest number of rows, which keeps the cell names short (a letter and at most two digits).
    /// </summary>
    public const int MaxRows = 26;

    /// <summary>
    ///     The number of columns of the default grid.
    /// </summary>
    private const int DefaultColumns = 8;

    /// <summary>
    ///     The number of rows of the default grid.
    /// </summary>
    private const int DefaultRows = 6;

    /// <summary>
    ///     The letters that separate the columns from the rows in the text of a grid size.
    /// </summary>
    private static readonly char[] SizeSeparators = ['x', 'X'];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageGrid"/> struct.
    /// </summary>
    /// <param name="columns">The number of columns, from 1 to <see cref="MaxColumns"/>.</param>
    /// <param name="rows">The number of rows, from 1 to <see cref="MaxRows"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the number of columns or rows is outside its range; the message names the limit.
    /// </exception>
    public ImageGrid(int columns, int rows)
    {
        // Reject a grid that cannot be named or drawn, so that every instance with a size is usable
        if (columns < 1 || columns > MaxColumns)
        {
            throw new ArgumentOutOfRangeException(
                nameof(columns),
                columns,
                $"The grid must have 1 to {MaxColumns} columns (the columns are named A to Z).");
        }

        if (rows < 1 || rows > MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rows),
                rows,
                $"The grid must have 1 to {MaxRows} rows.");
        }

        Columns = columns;
        Rows = rows;
    }

    /// <summary>
    ///     Gets the grid that is used when none is chosen: 8 columns by 6 rows, which suits a 4:3 or 16:9 picture.
    /// </summary>
    public static ImageGrid Default => new(DefaultColumns, DefaultRows);

    /// <summary>
    ///     Gets the number of columns; zero only for the invalid default value of the struct.
    /// </summary>
    public int Columns { get; }

    /// <summary>
    ///     Gets the number of rows; zero only for the invalid default value of the struct.
    /// </summary>
    public int Rows { get; }

    /// <summary>
    ///     Gets the name of a column.
    /// </summary>
    /// <param name="column">The zero-based column, from 0 to <see cref="MaxColumns"/> minus one.</param>
    /// <returns>The letter of the column: <c>A</c> for 0, <c>B</c> for 1, and so on.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the column is outside 0 to 25.</exception>
    public static string ColumnName(int column)
    {
        if (column < 0 || column >= MaxColumns)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                column,
                $"The column must be from 0 (A) to {MaxColumns - 1} (Z).");
        }

        return ((char)('A' + column)).ToString();
    }

    /// <summary>
    ///     Gets the name of a cell.
    /// </summary>
    /// <param name="column">The zero-based column, from 0 to 25.</param>
    /// <param name="row">The zero-based row, from 0 to 25.</param>
    /// <returns>The column letter followed by the one-based row number, such as <c>C3</c> for column 2, row 2.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the column or the row is outside 0 to 25.</exception>
    public static string CellName(int column, int row)
    {
        var letter = ColumnName(column);
        if (row < 0 || row >= MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(row),
                row,
                $"The row must be from 0 (1) to {MaxRows - 1} ({MaxRows}).");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{letter}{row + 1}");
    }

    /// <summary>
    ///     Reads a grid size written as <c>CxR</c>, such as <c>8x6</c>.
    /// </summary>
    /// <param name="text">The text: columns, the letter <c>x</c> in either case, and rows. May be null.</param>
    /// <param name="grid">When the method returns <see langword="true"/>, the grid; otherwise the invalid default.</param>
    /// <returns>
    ///     <see langword="true"/> when both numbers are plain decimal digits and inside their ranges (1 to 26);
    ///     otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryParse(string? text, out ImageGrid grid)
    {
        grid = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        // Exactly two numbers around one x: anything else (signs, spaces, a second x) is not a grid size, because
        // the number parser accepts plain digits only
        var separator = text.IndexOfAny(SizeSeparators);
        if (separator < 0
            || !TryParseCount(text[..separator], MaxColumns, out var columns)
            || !TryParseCount(text[(separator + 1)..], MaxRows, out var rows))
        {
            return false;
        }

        grid = new ImageGrid(columns, rows);
        return true;
    }

    /// <summary>
    ///     Reads a grid size written as <c>CxR</c>, such as <c>8x6</c>, and reports a mistake with a message.
    /// </summary>
    /// <param name="text">The text: columns, the letter <c>x</c> in either case, and rows.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the text is not two plain numbers from 1 to 26 separated by <c>x</c>; the message states
    ///     the accepted form.
    /// </exception>
    public static ImageGrid Parse(string? text) =>
        TryParse(text, out var grid)
            ? grid
            : throw new ArgumentException(
                $"The grid size '{text}' is not valid: use columns and rows as CxR, for example 8x6 " +
                $"(1 to {MaxColumns} columns and 1 to {MaxRows} rows).",
                nameof(text));

    /// <summary>
    ///     Reads the name of one cell, such as <c>C3</c> or <c>c3</c>.
    /// </summary>
    /// <param name="text">The text: one letter A to Z in either case and a row number from 1 to 26. May be null.</param>
    /// <param name="cell">When the method returns <see langword="true"/>, the cell; otherwise the default value.</param>
    /// <returns>
    ///     <see langword="true"/> when the text is a letter followed by a plain row number without a sign or a
    ///     leading zero; otherwise <see langword="false"/>. Whether the cell exists in a particular grid is not
    ///     decided here.
    /// </returns>
    public static bool TryParseCell(string? text, out GridCell cell)
    {
        cell = default;

        // A cell name is one letter and one or two digits
        if (string.IsNullOrEmpty(text) || text.Length < 2 || text.Length > 3)
        {
            return false;
        }

        // The column letter, in either case
        var letter = char.ToUpperInvariant(text[0]);
        if (letter < 'A' || letter > 'Z')
        {
            return false;
        }

        // The row number: digits only, and no leading zero (which also rules out row 0)
        var digits = text.AsSpan(1);
        if (digits[0] < '1' || digits[0] > '9')
        {
            return false;
        }

        foreach (var digit in digits)
        {
            if (digit < '0' || digit > '9')
            {
                return false;
            }
        }

        var row = int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        if (row > MaxRows)
        {
            return false;
        }

        cell = new GridCell(letter - 'A', row - 1);
        return true;
    }

    /// <summary>
    ///     Reads one cell, such as <c>C3</c>, or two opposite corners of a block of cells, such as <c>C3:D4</c>.
    /// </summary>
    /// <param name="text">The text. May be null.</param>
    /// <param name="range">
    ///     When the method returns <see langword="true"/>, the range with its corners normalized (top-left first);
    ///     otherwise the default value.
    /// </param>
    /// <returns>
    ///     <see langword="true"/> when the text is one valid cell name or two valid cell names separated by one
    ///     colon, in either corner order; otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryParseCellRange(string? text, out GridCellRange range)
    {
        range = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        // One cell, or exactly two cells around one colon
        var parts = text.Split(':');
        if (parts.Length > 2 || !TryParseCell(parts[0], out var first))
        {
            return false;
        }

        var last = first;
        if (parts.Length == 2 && !TryParseCell(parts[1], out last))
        {
            return false;
        }

        // Normalize so that the first cell is the top-left corner whichever corners were written
        range = new GridCellRange(
            new GridCell(Math.Min(first.Column, last.Column), Math.Min(first.Row, last.Row)),
            new GridCell(Math.Max(first.Column, last.Column), Math.Max(first.Row, last.Row)));
        return true;
    }

    /// <summary>
    ///     Reads one cell or a block of cells and reports a mistake with a message.
    /// </summary>
    /// <param name="text">The text, such as <c>C3</c> or <c>C3:D4</c>.</param>
    /// <returns>The range with its corners normalized.</returns>
    /// <exception cref="ArgumentException">Thrown when the text is not valid; the message states the accepted form.</exception>
    public static GridCellRange ParseCellRange(string? text) =>
        TryParseCellRange(text, out var range)
            ? range
            : throw new ArgumentException(
                $"The cell '{text}' is not valid: use one cell such as C3, or two opposite corners such as C3:D4 " +
                $"(a column letter A to Z and a row number 1 to {MaxRows}).",
                nameof(text));

    /// <summary>
    ///     Determines whether a cell exists in this grid.
    /// </summary>
    /// <param name="cell">The cell to test.</param>
    /// <returns><see langword="true"/> when the column and the row are inside the grid.</returns>
    public bool Contains(GridCell cell) =>
        cell.Column >= 0 && cell.Column < Columns && cell.Row >= 0 && cell.Row < Rows;

    /// <summary>
    ///     Gets the position of the left edge of a column on a frame, which is also the right edge of the column
    ///     before it.
    /// </summary>
    /// <param name="index">The edge: 0 is the left edge of the frame and <see cref="Columns"/> the right edge.</param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <returns>The column of pixels at which the edge lies: <c>floor(index * frameWidth / Columns)</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the index is outside 0 to <see cref="Columns"/>.</exception>
    internal int ColumnEdge(int index, int frameWidth)
    {
        EnsureValid();
        if (index < 0 || index > Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The column edge must be from 0 to {Columns}.");
        }

        return (int)((long)index * frameWidth / Columns);
    }

    /// <summary>
    ///     Gets the position of the top edge of a row on a frame, which is also the bottom edge of the row above it.
    /// </summary>
    /// <param name="index">The edge: 0 is the top edge of the frame and <see cref="Rows"/> the bottom edge.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <returns>The row of pixels at which the edge lies: <c>floor(index * frameHeight / Rows)</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the index is outside 0 to <see cref="Rows"/>.</exception>
    internal int RowEdge(int index, int frameHeight)
    {
        EnsureValid();
        if (index < 0 || index > Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The row edge must be from 0 to {Rows}.");
        }

        return (int)((long)index * frameHeight / Rows);
    }

    /// <summary>
    ///     Gets the pixels of one cell on a full frame.
    /// </summary>
    /// <param name="column">The zero-based column.</param>
    /// <param name="row">The zero-based row.</param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <returns>The cell as a rectangle in full-frame pixels; neighboring cells share edges and never overlap.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the cell does not exist in this grid (the message names the cell and the grid), or the frame
    ///     is smaller than the grid so that a cell would have no pixels.
    /// </exception>
    public CropRectangle GetCellBounds(int column, int row, int frameWidth, int frameHeight) =>
        GetRange(new GridCellRange(new GridCell(column, row), new GridCell(column, row)), frameWidth, frameHeight);

    /// <summary>
    ///     Gets the pixels of a block of cells on a full frame.
    /// </summary>
    /// <param name="range">
    ///     The block, from its top-left to its bottom-right cell. A range whose corners are written the other way round
    ///     (as a public value can be) is normalized, exactly like the text <c>D4:C3</c> is when it is parsed.
    /// </param>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <returns>The union of the cells as a rectangle in full-frame pixels; its width and height are never negative.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a corner does not exist in this grid (the message names the cell and the grid), or the frame
    ///     is smaller than the grid so that a cell would have no pixels.
    /// </exception>
    public CropRectangle GetRange(GridCellRange range, int frameWidth, int frameHeight)
    {
        CheckRange(range);
        CheckFrame(frameWidth, frameHeight);

        // The block runs from the left/top edge of its first cell to the right/bottom edge of its last cell, whichever
        // corners the range names first
        var firstColumn = Math.Min(range.First.Column, range.Last.Column);
        var lastColumn = Math.Max(range.First.Column, range.Last.Column);
        var firstRow = Math.Min(range.First.Row, range.Last.Row);
        var lastRow = Math.Max(range.First.Row, range.Last.Row);
        var left = ColumnEdge(firstColumn, frameWidth);
        var top = RowEdge(firstRow, frameHeight);
        var right = ColumnEdge(lastColumn + 1, frameWidth);
        var bottom = RowEdge(lastRow + 1, frameHeight);
        return new CropRectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    ///     Formats the grid as <c>CxR</c>, the form that <see cref="TryParse"/> reads.
    /// </summary>
    /// <returns>The number of columns, the letter <c>x</c>, and the number of rows.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Columns}x{Rows}");

    /// <summary>
    ///     Checks that the cells of a range exist in this grid.
    /// </summary>
    /// <param name="range">The range to check.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a corner is outside the grid; the message names the cell.</exception>
    /// <remarks>
    ///     Needs no frame, so that an option set can be checked before any camera is opened.
    /// </remarks>
    internal void CheckRange(GridCellRange range)
    {
        EnsureValid();
        CheckCell(range.First);
        CheckCell(range.Last);
    }

    /// <summary>
    ///     Checks that one cell exists in this grid.
    /// </summary>
    /// <param name="cell">The cell to check.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the cell is outside the grid; the message names the cell.</exception>
    private void CheckCell(GridCell cell)
    {
        if (Contains(cell))
        {
            return;
        }

        // A cell that cannot even be named (a hand-made value) is described by its numbers instead
        var name = cell.Column is >= 0 and < MaxColumns && cell.Row is >= 0 and < MaxRows
            ? cell.ToString()
            : string.Create(CultureInfo.InvariantCulture, $"column {cell.Column}, row {cell.Row}");
        var size = ToString();
        var lastColumn = ColumnName(Columns - 1);
        var rows = Rows;
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"The cell '{name}' does not exist in the {size} grid (columns A to {lastColumn}, rows 1 to {rows}).");
        throw new ArgumentOutOfRangeException(
            nameof(cell),
            text + " Choose a cell inside the grid or use a larger grid.");
    }

    /// <summary>
    ///     Checks that a frame has at least one pixel for every cell of this grid.
    /// </summary>
    /// <param name="frameWidth">The width of the full frame in pixels.</param>
    /// <param name="frameHeight">The height of the full frame in pixels.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the frame is smaller than the grid in either direction.</exception>
    internal void CheckFrame(int frameWidth, int frameHeight)
    {
        EnsureValid();
        if (frameWidth < Columns || frameHeight < Rows)
        {
            var size = ToString();
            var text = string.Create(
                CultureInfo.InvariantCulture,
                $"The {frameWidth}x{frameHeight} picture is too small for a {size} grid:");
            throw new ArgumentOutOfRangeException(
                nameof(frameWidth),
                text + " every cell needs at least one pixel.");
        }
    }

    /// <summary>
    ///     Fails when this is the invalid default value of the struct, which has no columns or rows.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the grid has no columns or no rows.</exception>
    private void EnsureValid()
    {
        if (Columns < 1 || Rows < 1)
        {
            throw new InvalidOperationException(
                "The grid is the invalid default value of ImageGrid: create it with ImageGrid.Default, " +
                "ImageGrid.Parse, or the constructor.");
        }
    }

    /// <summary>
    ///     Reads a number of columns or rows: plain decimal digits from 1 to a limit.
    /// </summary>
    /// <param name="text">The text of the number.</param>
    /// <param name="limit">The largest accepted value.</param>
    /// <param name="value">The number when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text is a number from 1 to the limit.</returns>
    private static bool TryParseCount(string text, int limit, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1 && value <= limit;
}
