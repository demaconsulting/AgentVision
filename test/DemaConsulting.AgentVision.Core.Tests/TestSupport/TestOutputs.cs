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

namespace DemaConsulting.AgentVision.Core.Tests.TestSupport;

/// <summary>
///     A table of named output options for tests that compare two routes to the same picture.
/// </summary>
/// <remarks>
///     The options are written for a 320x240 frame (see <see cref="TestCameras.GradientStreamingSource"/>), where
///     the default 8x6 grid has cells of 40x40 pixels, so that every scenario selects a region that is easy to
///     reason about.
/// </remarks>
internal static class TestOutputs
{
    /// <summary>
    ///     Creates the output options of a scenario.
    /// </summary>
    /// <param name="name">The name of the scenario: none, crop, region, cell, cell-range, max-size, scale, grid,
    ///     grid-size, or cell-grid-max-size.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the name is not a scenario.</exception>
    public static ImageOutputOptions Create(string name) =>
        name switch
        {
            "none" => ImageOutputOptions.None,
            "crop" => new ImageOutputOptions { Region = ImageRegion.FromPixels(new CropRectangle(40, 30, 160, 120)) },
            "region" => new ImageOutputOptions { Region = ImageRegion.FromFractions(0.25, 0.25, 0.5, 0.5) },
            "cell" => new ImageOutputOptions { Region = ImageRegion.FromCells("C3") },
            "cell-range" => new ImageOutputOptions { Region = ImageRegion.FromCells("D4:C3") },
            "max-size" => new ImageOutputOptions { Scale = ImageScale.FromMaxSize(160) },
            "scale" => new ImageOutputOptions { Scale = ImageScale.FromFactor(0.5) },
            "grid" => new ImageOutputOptions { ShowGrid = true },
            "grid-size" => new ImageOutputOptions { ShowGrid = true, Grid = ImageGrid.Parse("4x3") },
            "cell-grid-max-size" => new ImageOutputOptions
            {
                Region = ImageRegion.FromCells("C3:D4"),
                Scale = ImageScale.FromMaxSize(60),
                ShowGrid = true
            },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown output scenario.")
        };
}
