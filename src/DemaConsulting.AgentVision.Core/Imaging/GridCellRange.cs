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
///     A rectangular block of cells of an <see cref="ImageGrid"/>: one cell, or the cells between two opposite
///     corners.
/// </summary>
/// <remarks>
///     The range is normalized when it is parsed by <see cref="ImageGrid.TryParseCellRange"/>: the first cell is
///     the top-left corner and the last cell the bottom-right corner, whichever order the corners were written in.
///     A range that is built directly with the corners the other way round is accepted too:
///     <see cref="ImageGrid.GetRange"/> reads it as the same block. Like <see cref="GridCell"/>, the range is a plain
///     value that is checked against a grid when it is used.
/// </remarks>
/// <param name="First">The top-left cell of the range.</param>
/// <param name="Last">The bottom-right cell of the range; equal to the first cell for a single cell.</param>
public readonly record struct GridCellRange(GridCell First, GridCell Last)
{
    /// <summary>
    ///     Formats the range as the text that people write: <c>C3</c> for one cell, <c>C3:D4</c> for a block.
    /// </summary>
    /// <returns>The cell name, or the two corner names separated by a colon.</returns>
    public override string ToString() => First == Last ? First.ToString() : $"{First}:{Last}";
}
