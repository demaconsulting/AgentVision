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
///     What to do with a camera frame before it is saved: select a region, scale it down, and draw a labeled grid
///     over it. Every part is optional.
/// </summary>
/// <remarks>
///     <para>
///         The steps always run in the same order: <b>select the region, scale the result, then draw the grid</b>.
///         The grid is defined over the <em>full</em> frame (see <see cref="ImageGrid"/>), so the labels are the
///         same whatever region or scale is chosen: an agent can take a quick, scaled look at the whole frame with
///         the grid on, and then ask for the cells that matter at a larger scale.
///     </para>
///     <para>
///         The type is an immutable value: create it with an object initializer. One instance can be shared and
///         applied to any number of frames from any thread. <see cref="None"/> is the identity.
///     </para>
/// </remarks>
public sealed record ImageOutputOptions
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageOutputOptions"/> class with no region, no scale, and no
    ///     grid: the same as <see cref="None"/>.
    /// </summary>
    /// <remarks>
    ///     Set only the parts to apply with an object initializer, for example
    ///     <c>new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }</c>.
    /// </remarks>
    public ImageOutputOptions()
    {
        // The defaults are set on the properties.
    }

    /// <summary>
    ///     Gets the options that change nothing: the whole frame, unscaled, without a grid.
    /// </summary>
    public static ImageOutputOptions None { get; } = new();

    /// <summary>
    ///     Gets the region of the frame to keep, or <see langword="null"/> to keep the whole frame.
    /// </summary>
    public ImageRegion? Region { get; init; }

    /// <summary>
    ///     Gets how to shrink the selected region, or <see langword="null"/> to keep its size.
    /// </summary>
    public ImageScale? Scale { get; init; }

    /// <summary>
    ///     Gets the grid that is laid over the full frame: it names the cells of a cell region and is drawn when
    ///     <see cref="ShowGrid"/> is set. The default is 8 columns by 6 rows.
    /// </summary>
    public ImageGrid Grid { get; init; } = ImageGrid.Default;

    /// <summary>
    ///     Gets a value indicating whether to draw the grid and the cell names over the picture.
    /// </summary>
    public bool ShowGrid { get; init; }

    /// <summary>
    ///     Checks everything that can be checked without a frame, so that a wrong request fails before a camera is
    ///     opened and a frame is waited for.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the grid is the invalid default value (no columns or rows).</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a cell region names a cell outside the grid.</exception>
    /// <remarks>
    ///     A region and a scale cannot be created in an invalid state, so only the part that relates two values
    ///     (cells and the grid) and the invalid default grid remain to be checked here. Whether a pixel rectangle
    ///     fits, and whether the frame is large enough for the grid, depends on the frame and is checked by
    ///     <see cref="Apply"/>.
    /// </remarks>
    public void Validate()
    {
        // A default(ImageGrid) has no columns or rows and cannot name or draw anything
        if (Grid.Columns < 1 || Grid.Rows < 1)
        {
            throw new ArgumentException(
                "The grid is the invalid default value of ImageGrid: use ImageGrid.Default, ImageGrid.Parse, " +
                "or the constructor.");
        }

        Region?.Validate(Grid);
    }

    /// <summary>
    ///     Applies the options to a frame: selects the region, scales it, and draws the grid.
    /// </summary>
    /// <param name="source">The full decoded frame. It is not changed and not disposed.</param>
    /// <returns>
    ///     The picture, with the size of the frame, the region that it shows in full-frame pixels, and its mean
    ///     brightness (measured before the grid is drawn). The caller
    ///     must dispose it. The picture is always independent of <paramref name="source"/>, also for
    ///     <see cref="None"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the options are invalid (see <see cref="Validate"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the region does not fit the frame (the message names the region and the frame), or a grid is
    ///     needed and the frame is smaller than the grid.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when <paramref name="source"/> has been disposed.</exception>
    public RenderedImage Apply(CameraImage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Validate();

        // Step 1: the region, resolved against the real size of the decoded frame, in full-frame pixels
        var frameWidth = source.Width;
        var frameHeight = source.Height;
        var region = Region?.Resolve(frameWidth, frameHeight, Grid)
                     ?? new CropRectangle(0, 0, frameWidth, frameHeight);
        if (ShowGrid)
        {
            Grid.CheckFrame(frameWidth, frameHeight);
        }

        // Step 2: copy the region, which gives the result its own pixels even when the whole frame is kept
        var current = source.Crop(region);
        try
        {
            // Step 3: scale the region down; a scale that leaves the size unchanged costs nothing
            if (Scale is { } scale)
            {
                var (width, height) = scale.Resolve(current.Width, current.Height);
                if (width != current.Width || height != current.Height)
                {
                    var scaled = current.Scale(width, height);
                    current.Dispose();
                    current = scaled;
                }
            }

            // Step 4: measure the brightness of the picture that is kept, before the grid adds bright lines and names
            var brightness = current.MeasureBrightness();

            // Step 5: draw the grid last, so that lines and labels are sharp at the final size
            if (ShowGrid)
            {
                var drawn = current.DrawGrid(Grid, region, frameWidth, frameHeight);
                current.Dispose();
                current = drawn;
            }

            return new RenderedImage(current, frameWidth, frameHeight, region, brightness);
        }
        catch
        {
            // No result is returned, so nobody else can release the intermediate picture
            current.Dispose();
            throw;
        }
    }
}
