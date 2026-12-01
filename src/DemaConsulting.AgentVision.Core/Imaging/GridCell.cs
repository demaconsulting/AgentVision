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
///     One cell of an <see cref="ImageGrid"/>, identified by its zero-based column and row.
/// </summary>
/// <remarks>
///     The cell is a plain value: whether it exists depends on the grid it is used with, so the values are not
///     validated on construction. The text form is the name that people use for the cell, such as <c>C3</c> (column
///     C, row 3), which labels the grid overlay and is accepted by <see cref="ImageGrid.TryParseCell"/>.
/// </remarks>
/// <param name="Column">The zero-based column; 0 is column A.</param>
/// <param name="Row">The zero-based row; 0 is row 1.</param>
public readonly record struct GridCell(int Column, int Row)
{
    /// <summary>
    ///     Formats the cell as its name, a column letter followed by the one-based row number.
    /// </summary>
    /// <returns>The name, such as <c>C3</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the column or row is outside the range that a grid can have (columns A-Z, rows 1-26).
    /// </exception>
    public override string ToString() => ImageGrid.CellName(Column, Row);
}
