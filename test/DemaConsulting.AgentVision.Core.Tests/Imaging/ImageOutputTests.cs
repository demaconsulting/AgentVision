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
using DemaConsulting.CanvasNet.Canvas;

namespace DemaConsulting.AgentVision.Core.Tests.Imaging;

/// <summary>
///     Unit tests for the ImageOutput unit: the region, the scale, the options, and the pipeline that applies them
///     to a frame.
/// </summary>
/// <remarks>
///     The region and scale mathematics need no picture. The pipeline tests use synthetic pictures of known size and
///     the real imaging library, and check sizes and the region that is reported; where the grid is drawn is checked
///     by the GridOverlay tests.
/// </remarks>
public class ImageOutputTests
{
    /// <summary>
    ///     The grid that the region tests resolve cells against.
    /// </summary>
    private static readonly ImageGrid Grid = ImageGrid.Default;

    /// <summary>
    ///     Test that a pixel rectangle that fits is returned unchanged, including one that exactly fits.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    [Theory]
    [InlineData(0, 0, 640, 480)]
    [InlineData(639, 479, 1, 1)]
    [InlineData(10, 20, 30, 40)]
    public void ImageRegion_Resolve_PixelsThatFit_AreUnchanged(int x, int y, int width, int height)
    {
        // Arrange: a pixel region on a 640x480 frame
        var region = ImageRegion.FromPixels(new CropRectangle(x, y, width, height));

        // Act: resolve it
        var area = region.Resolve(640, 480, Grid);

        // Assert: the rectangle is the one that was asked for
        Assert.Equal(new CropRectangle(x, y, width, height), area);
    }

    /// <summary>
    ///     Test that a pixel rectangle that reaches past the frame is rejected with a message that names both.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    [Theory]
    [InlineData(1, 0, 640, 480)]
    [InlineData(0, 1, 640, 480)]
    [InlineData(640, 0, 1, 1)]
    [InlineData(0, 0, 641, 1)]
    public void ImageRegion_Resolve_PixelsPastTheEdge_ThrowsWithMessage(int x, int y, int width, int height)
    {
        // Arrange: a pixel region that does not fit a 640x480 frame
        var region = ImageRegion.FromPixels(new CropRectangle(x, y, width, height));

        // Act / Assert: resolving fails, and the message names the rectangle and the frame
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => region.Resolve(640, 480, Grid));
        Assert.Contains($"{x},{y},{width},{height}", exception.Message);
        Assert.Contains("640x480", exception.Message);
    }

    /// <summary>
    ///     Test that a pixel rectangle with a negative position or without area is rejected when it is created.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    [Theory]
    [InlineData(-1, 0, 10, 10)]
    [InlineData(0, -1, 10, 10)]
    [InlineData(0, 0, 0, 10)]
    [InlineData(0, 0, 10, 0)]
    [InlineData(0, 0, -5, 10)]
    public void ImageRegion_FromPixels_InvalidRectangle_ThrowsWithMessage(int x, int y, int width, int height)
    {
        // Arrange / Act / Assert: the rectangle is refused, and the message names it
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => ImageRegion.FromPixels(new CropRectangle(x, y, width, height)));
        Assert.Contains($"{x},{y},{width},{height}", exception.Message);
    }

    /// <summary>
    ///     Test that fractions are resolved to pixels on the real frame, rounding both edges.
    /// </summary>
    /// <param name="x">The left edge as a fraction.</param>
    /// <param name="y">The top edge as a fraction.</param>
    /// <param name="width">The width as a fraction.</param>
    /// <param name="height">The height as a fraction.</param>
    /// <param name="frameWidth">The width of the frame.</param>
    /// <param name="frameHeight">The height of the frame.</param>
    /// <param name="expected">The expected rectangle, as <c>x,y,width,height</c>.</param>
    [Theory]
    [InlineData(0, 0, 1, 1, 640, 480, "0,0,640,480")]
    [InlineData(0.25, 0.25, 0.5, 0.5, 640, 480, "160,120,320,240")]
    [InlineData(0.5, 0.5, 0.5, 0.5, 640, 480, "320,240,320,240")]
    [InlineData(0.5, 0.5, 0.5, 0.5, 101, 75, "51,38,50,37")]
    [InlineData(0.7, 0, 0.3, 1, 640, 480, "448,0,192,480")]
    [InlineData(0.5, 0.5, 0.001, 0.001, 100, 100, "50,50,1,1")]
    [InlineData(0.9999, 0.9999, 0.0001, 0.0001, 100, 100, "99,99,1,1")]
    public void ImageRegion_Resolve_Fractions_RoundBothEdges(
        double x,
        double y,
        double width,
        double height,
        int frameWidth,
        int frameHeight,
        string expected)
    {
        // Arrange: a fraction region
        var region = ImageRegion.FromFractions(x, y, width, height);

        // Act: resolve it on the frame
        var area = region.Resolve(frameWidth, frameHeight, Grid);

        // Assert: the rectangle, which never leaves the frame and ends exactly at the edge for a fraction of 1
        Assert.Equal(expected, area.ToString());
        Assert.True(area.X + area.Width <= frameWidth && area.Y + area.Height <= frameHeight);
    }

    /// <summary>
    ///     Test that invalid fractions are rejected when the region is created.
    /// </summary>
    /// <param name="x">The left edge as a fraction.</param>
    /// <param name="y">The top edge as a fraction.</param>
    /// <param name="width">The width as a fraction.</param>
    /// <param name="height">The height as a fraction.</param>
    [Theory]
    [InlineData(0.5, 0, 0.6, 1)]
    [InlineData(0, 0.5, 1, 0.6)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, 1, 0)]
    [InlineData(0, 0, 1.0001, 1)]
    [InlineData(1, 0, 0.5, 1)]
    [InlineData(0, 1, 1, 0.5)]
    [InlineData(-0.1, 0, 0.5, 1)]
    [InlineData(0, -0.1, 1, 0.5)]
    [InlineData(0, 0, -0.5, 1)]
    [InlineData(double.NaN, 0, 1, 1)]
    [InlineData(0, double.PositiveInfinity, 1, 1)]
    [InlineData(0, 0, double.PositiveInfinity, 1)]
    [InlineData(0, 0, 1, double.NaN)]
    public void ImageRegion_FromFractions_InvalidValues_ThrowsOutOfRange(double x, double y, double width, double height)
    {
        // Arrange / Act / Assert: the fractions are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageRegion.FromFractions(x, y, width, height));
    }

    /// <summary>
    ///     Test that cells are resolved to the full-frame pixels of the grid, including the cells at the frame edge.
    /// </summary>
    /// <param name="cells">The cells, as text.</param>
    /// <param name="expected">The expected rectangle, as <c>x,y,width,height</c>.</param>
    [Theory]
    [InlineData("A1", "0,0,80,80")]
    [InlineData("H6", "560,400,80,80")]
    [InlineData("c3", "160,160,80,80")]
    [InlineData("C3:D4", "160,160,160,160")]
    [InlineData("D4:C3", "160,160,160,160")]
    [InlineData("A1:H6", "0,0,640,480")]
    public void ImageRegion_Resolve_Cells_AreFullFramePixels(string cells, string expected)
    {
        // Arrange: a cell region
        var region = ImageRegion.FromCells(cells);

        // Act: resolve it on a 640x480 frame with the default grid
        var area = region.Resolve(640, 480, Grid);

        // Assert: the cells of the full frame
        Assert.Equal(expected, area.ToString());
    }

    /// <summary>
    ///     Test that cells are resolved against the grid that is given.
    /// </summary>
    [Fact]
    public void ImageRegion_Resolve_Cells_UseTheGivenGrid()
    {
        // Arrange: the last cell of a 4x3 grid
        var region = ImageRegion.FromCells("D3");

        // Act: resolve it
        var area = region.Resolve(640, 480, new ImageGrid(4, 3));

        // Assert: it is the bottom-right cell of that grid
        Assert.Equal(new CropRectangle(480, 320, 160, 160), area);
    }

    /// <summary>
    ///     Test that a cell outside the grid is rejected, before any frame exists and when resolving.
    /// </summary>
    [Fact]
    public void ImageRegion_Validate_CellOutsideGrid_ThrowsWithMessage()
    {
        // Arrange: a cell that the default grid does not have, and one that a larger grid has
        var region = ImageRegion.FromCells("H7");

        // Act / Assert: the default grid rejects it without a frame, and when resolving; a 8x8 grid accepts it
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => region.Validate(Grid));
        Assert.Contains("H7", exception.Message);
        Assert.Contains("8x6", exception.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => region.Resolve(640, 480, Grid));
        Assert.Null(Record.Exception(() => region.Validate(new ImageGrid(8, 8))));
    }

    /// <summary>
    ///     Test that text that is not a cell is rejected when a cell region is created.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("3C")]
    [InlineData("C3:D4:E5")]
    [InlineData(null)]
    public void ImageRegion_FromCells_InvalidText_ThrowsArgumentException(string? text)
    {
        // Arrange / Act / Assert: the text is refused
        Assert.Throws<ArgumentException>(() => ImageRegion.FromCells(text));
    }

    /// <summary>
    ///     Test that a frame size that is not positive is rejected when resolving.
    /// </summary>
    [Fact]
    public void ImageRegion_Resolve_EmptyFrame_Throws()
    {
        // Arrange: a region
        var region = ImageRegion.FromFractions(0, 0, 1, 1);

        // Act / Assert: there is nothing to resolve on an empty frame
        Assert.Throws<ArgumentOutOfRangeException>(() => region.Resolve(0, 480, Grid));
        Assert.Throws<ArgumentOutOfRangeException>(() => region.Resolve(640, 0, Grid));
    }

    /// <summary>
    ///     Test that a region is written the way the command line takes it.
    /// </summary>
    [Fact]
    public void ImageRegion_ToString_EachKind_UsesCommandLineForm()
    {
        // Arrange / Act / Assert: pixels, fractions in the invariant culture, and normalized cells
        Assert.Equal("1,2,3,4", ImageRegion.FromPixels(new CropRectangle(1, 2, 3, 4)).ToString());
        Assert.Equal("0.25,0.5,0.5,0.5", ImageRegion.FromFractions(0.25, 0.5, 0.5, 0.5).ToString());
        Assert.Equal("C3:D4", ImageRegion.FromCells("d4:c3").ToString());
    }

    /// <summary>
    ///     Test that a maximum size brings the longer side to the maximum and keeps the aspect ratio.
    /// </summary>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    /// <param name="maxSize">The maximum size.</param>
    /// <param name="expected">The expected size, as <c>width,height</c>.</param>
    [Theory]
    [InlineData(1920, 1080, 640, "640,360")]
    [InlineData(1080, 1920, 640, "360,640")]
    [InlineData(1000, 1000, 640, "640,640")]
    [InlineData(1921, 1081, 640, "640,360")]
    [InlineData(8000, 10, 100, "100,1")]
    [InlineData(10, 8000, 100, "1,100")]
    [InlineData(640, 480, 1, "1,1")]
    public void ImageScale_Resolve_MaxSize_FitsLongerSideAndKeepsAspect(int width, int height, int maxSize, string expected)
    {
        // Arrange: a maximum size
        var scale = ImageScale.FromMaxSize(maxSize);

        // Act: resolve it for the picture
        var (scaledWidth, scaledHeight) = scale.Resolve(width, height);

        // Assert: the size, with no side below one pixel and the longer side at the maximum
        Assert.Equal(expected, $"{scaledWidth},{scaledHeight}");
        Assert.Equal(maxSize, Math.Max(scaledWidth, scaledHeight));
    }

    /// <summary>
    ///     Test that a picture that is within the maximum is never enlarged.
    /// </summary>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    [Theory]
    [InlineData(640, 360)]
    [InlineData(320, 240)]
    [InlineData(1, 1)]
    [InlineData(100, 640)]
    public void ImageScale_Resolve_MaxSize_NeverEnlarges(int width, int height)
    {
        // Arrange: a maximum of 640 pixels
        var scale = ImageScale.FromMaxSize(640);

        // Act: resolve it for a picture that is within it
        var size = scale.Resolve(width, height);

        // Assert: the picture keeps its size
        Assert.Equal((width, height), size);
    }

    /// <summary>
    ///     Test that a factor scales both sides and rounds to the nearest pixel, with at least one pixel.
    /// </summary>
    /// <param name="factor">The factor.</param>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    /// <param name="expected">The expected size, as <c>width,height</c>.</param>
    [Theory]
    [InlineData(1.0, 640, 480, "640,480")]
    [InlineData(0.5, 640, 480, "320,240")]
    [InlineData(0.5, 5, 3, "3,2")]
    [InlineData(0.25, 1920, 1080, "480,270")]
    [InlineData(0.001, 100, 50, "1,1")]
    public void ImageScale_Resolve_Factor_ScalesBothSides(double factor, int width, int height, string expected)
    {
        // Arrange: a factor
        var scale = ImageScale.FromFactor(factor);

        // Act: resolve it for the picture
        var (scaledWidth, scaledHeight) = scale.Resolve(width, height);

        // Assert: the size, which is never larger than the picture
        Assert.Equal(expected, $"{scaledWidth},{scaledHeight}");
        Assert.True(scaledWidth <= width && scaledHeight <= height);
    }

    /// <summary>
    ///     Test that sizes outside the allowed range are rejected.
    /// </summary>
    /// <param name="maxSize">The maximum size.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(8193)]
    public void ImageScale_FromMaxSize_OutsideRange_ThrowsOutOfRange(int maxSize)
    {
        // Arrange / Act / Assert: the maximum is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageScale.FromMaxSize(maxSize));
    }

    /// <summary>
    ///     Test that the largest maximum size is accepted.
    /// </summary>
    [Fact]
    public void ImageScale_FromMaxSize_Limit_IsAccepted()
    {
        // Arrange / Act: the largest maximum, which leaves a smaller picture alone
        var size = ImageScale.FromMaxSize(ImageScale.MaxSizeLimit).Resolve(100, 50);

        // Assert: the picture is unchanged and the limit is the one of the imaging library
        Assert.Equal(8192, ImageScale.MaxSizeLimit);
        Assert.Equal((100, 50), size);
    }

    /// <summary>
    ///     Test that factors that would enlarge the picture, or that are not usable numbers, are rejected.
    /// </summary>
    /// <param name="factor">The factor.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-0.5)]
    [InlineData(1.01)]
    [InlineData(2)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ImageScale_FromFactor_OutsideRange_ThrowsOutOfRange(double factor)
    {
        // Arrange / Act / Assert: the factor is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageScale.FromFactor(factor));
    }

    /// <summary>
    ///     Test that a picture size that is not positive is rejected when resolving a scale.
    /// </summary>
    [Fact]
    public void ImageScale_Resolve_EmptyPicture_Throws()
    {
        // Arrange: a scale
        var scale = ImageScale.FromMaxSize(100);

        // Act / Assert: a picture without area is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => scale.Resolve(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => scale.Resolve(10, 0));
    }

    /// <summary>
    ///     Test that a scale is written the way the command line takes it.
    /// </summary>
    [Fact]
    public void ImageScale_ToString_EachKind_UsesCommandLineForm()
    {
        // Arrange / Act / Assert: a size in pixels and a factor in the invariant culture
        Assert.Equal("640", ImageScale.FromMaxSize(640).ToString());
        Assert.Equal("0.5", ImageScale.FromFactor(0.5).ToString());
    }

    /// <summary>
    ///     Test that the options without a region, scale, or grid return a copy of the whole frame.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_None_ReturnsIndependentCopyOfTheFrame()
    {
        // Arrange: a frame
        var source = ImagePixels.Solid(64, 48, 90);

        // Act: apply no options, and dispose the frame
        using var rendered = ImageOutputOptions.None.Apply(source);
        source.Dispose();

        // Assert: the result is the whole frame, still usable, and reports it
        Assert.Equal((64, 48), (rendered.Image.Width, rendered.Image.Height));
        Assert.Equal((64, 48), (rendered.SourceWidth, rendered.SourceHeight));
        Assert.Equal(new CropRectangle(0, 0, 64, 48), rendered.Region);
        using var pixels = ImagePixels.Read(rendered.Image);
        Assert.Equal(((byte)90, (byte)90, (byte)90), SyntheticFrames.PixelAt(pixels, 10, 10));
    }

    /// <summary>
    ///     Test that the region is selected first, then scaled, and that the region of the full frame is reported.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_CellRangeAndMaxSize_SelectsRegionThenScales()
    {
        // Arrange: a 640x480 frame, the cells B2:C3 (160x160 pixels at 80,80), and a maximum size of 100
        using var source = ImagePixels.Solid(640, 480, 100);
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("B2:C3"),
            Scale = ImageScale.FromMaxSize(100)
        };

        // Act: apply the options
        using var rendered = options.Apply(source);

        // Assert: the picture is the region scaled to 100 pixels, and the full-frame region and size are reported
        Assert.Equal((100, 100), (rendered.Image.Width, rendered.Image.Height));
        Assert.Equal(new CropRectangle(80, 80, 160, 160), rendered.Region);
        Assert.Equal((640, 480), (rendered.SourceWidth, rendered.SourceHeight));
    }

    /// <summary>
    ///     Test that a factor is applied to the selected region and not to the frame.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_FractionsAndFactor_ScalesTheRegion()
    {
        // Arrange: the central half of a 640x480 frame, scaled by 0.5
        using var source = ImagePixels.Solid(640, 480, 100);
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromFractions(0.25, 0.25, 0.5, 0.5),
            Scale = ImageScale.FromFactor(0.5)
        };

        // Act: apply the options
        using var rendered = options.Apply(source);

        // Assert: the region is 320x240 and the picture half of that
        Assert.Equal(new CropRectangle(160, 120, 320, 240), rendered.Region);
        Assert.Equal((160, 120), (rendered.Image.Width, rendered.Image.Height));
    }

    /// <summary>
    ///     Test that a pixel crop is applied to the real size of the frame.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_PixelCrop_ReturnsTheRegionSize()
    {
        // Arrange: a 64x48 frame and a crop
        using var source = ImagePixels.Solid(64, 48, 100);
        var options = new ImageOutputOptions { Region = ImageRegion.FromPixels(new CropRectangle(8, 4, 20, 10)) };

        // Act: apply the options
        using var rendered = options.Apply(source);

        // Assert: the picture has the size of the crop and reports the region
        Assert.Equal((20, 10), (rendered.Image.Width, rendered.Image.Height));
        Assert.Equal(new CropRectangle(8, 4, 20, 10), rendered.Region);
    }

    /// <summary>
    ///     Test that a region that does not fit the real frame is rejected with a message that names both.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_CropPastTheFrame_ThrowsWithMessage()
    {
        // Arrange: a 64x48 frame and a crop that reaches past it
        using var source = ImagePixels.Solid(64, 48, 100);
        var options = new ImageOutputOptions { Region = ImageRegion.FromPixels(new CropRectangle(50, 0, 20, 10)) };

        // Act / Assert: the crop is rejected, naming the crop and the frame
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => options.Apply(source));
        Assert.Contains("50,0,20,10", exception.Message);
        Assert.Contains("64x48", exception.Message);
    }

    /// <summary>
    ///     Test that the grid is applied after the region and the scale, and that the source frame is not changed.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_GridWithRegionAndScale_KeepsOutputSizeAndSource()
    {
        // Arrange: a 640x480 frame, the cell C3, a maximum size of 100, and the grid
        using var source = ImagePixels.Solid(640, 480, 128);
        using var before = ImagePixels.Read(source);
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("C3"),
            Scale = ImageScale.FromMaxSize(100),
            ShowGrid = true
        };

        // Act: apply the options
        using var rendered = options.Apply(source);
        using var after = ImagePixels.Read(source);

        // Assert: the overlay does not change the size, the region is the full-frame cell, and the source is unchanged
        Assert.Equal((80, 80), (rendered.Image.Width, rendered.Image.Height));
        Assert.Equal(new CropRectangle(160, 160, 80, 80), rendered.Region);
        Assert.Empty(ImagePixels.Differences(before, after));
    }

    /// <summary>
    ///     Test that the grid is drawn last: the picture is the cropped, scaled picture with the grid drawn on it at its
    ///     final size, pixel for pixel, which a grid drawn before the scale could not give.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_GridWithRegionAndScale_DrawsGridOnTheScaledPicture()
    {
        // Arrange: a 640x480 frame whose colors differ by position, the cells C3:F5 (160,160,320,240), scaled to 160x120
        using var source = CameraImage.Decode(SyntheticFrames.ToPng(SyntheticFrames.PositionGradient(640, 480)));
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("C3:F5"),
            Scale = ImageScale.FromMaxSize(160),
            ShowGrid = true
        };
        var region = new CropRectangle(160, 160, 320, 240);

        // Act: apply the options, and do the three steps by hand in the documented order
        using var rendered = options.Apply(source);
        using var cropped = source.Crop(region);
        using var scaled = cropped.Scale(160, 120);
        using var expected = scaled.DrawGrid(ImageGrid.Default, region, 640, 480);
        using var renderedPixels = ImagePixels.Read(rendered.Image);
        using var expectedPixels = ImagePixels.Read(expected);

        // Assert: the same picture, with the grid in it
        Assert.Equal((160, 120), (rendered.Image.Width, rendered.Image.Height));
        Assert.Empty(ImagePixels.Differences(expectedPixels, renderedPixels));
        using var plainScaled = ImagePixels.Read(scaled);
        Assert.NotEmpty(ImagePixels.Differences(plainScaled, renderedPixels));
    }

    /// <summary>
    ///     Test that a cell outside the grid is found by the validation, before any frame exists.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Validate_CellOutsideGrid_ThrowsAndLargerGridAccepts()
    {
        // Arrange: a cell that the default grid does not have
        var options = new ImageOutputOptions { Region = ImageRegion.FromCells("H7") };

        // Act / Assert: the default grid rejects it; a grid that has it accepts it; no options are valid
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        Assert.Null(Record.Exception((options with { Grid = new ImageGrid(8, 8) }).Validate));
        Assert.Null(Record.Exception(ImageOutputOptions.None.Validate));
    }

    /// <summary>
    ///     Test that the invalid default grid is rejected by the validation.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Validate_DefaultStructGrid_ThrowsArgumentException()
    {
        // Arrange: options with the invalid default value of the grid
        var options = new ImageOutputOptions { Grid = default };

        // Act / Assert: the options are refused
        Assert.Throws<ArgumentException>(options.Validate);
    }

    /// <summary>
    ///     Test that a frame that is smaller than the grid cannot have the grid drawn.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_GridOnTinyFrame_Throws()
    {
        // Arrange: a 4x4 frame, which an 8x6 grid cannot divide
        using var source = ImagePixels.Solid(4, 4, 100);

        // Act / Assert: the grid is refused, naming the frame and the grid
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new ImageOutputOptions { ShowGrid = true }.Apply(source));
        Assert.Contains("4x4", exception.Message);
        Assert.Contains("8x6", exception.Message);
    }

    /// <summary>
    ///     Test that the frame must be given, and that a disposed frame is refused.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_NullOrDisposedSource_Throws()
    {
        // Arrange: a frame that is disposed
        var source = ImagePixels.Solid(64, 48, 100);
        source.Dispose();

        // Act / Assert: no frame and a disposed frame are refused
        Assert.Throws<ArgumentNullException>(() => ImageOutputOptions.None.Apply(null!));
        Assert.Throws<ObjectDisposedException>(() => ImageOutputOptions.None.Apply(source));
    }

    /// <summary>
    ///     Test that disposing the result disposes its picture, and that disposing twice is harmless.
    /// </summary>
    [Fact]
    public void RenderedImage_Dispose_DisposesThePicture()
    {
        // Arrange: a result
        using var source = ImagePixels.Solid(64, 48, 100);
        var rendered = ImageOutputOptions.None.Apply(source);

        // Act: dispose it twice
        rendered.Dispose();
        var exception = Record.Exception(rendered.Dispose);

        // Assert: the second disposal does nothing, and the picture can no longer be used
        Assert.Null(exception);
        Assert.Throws<ObjectDisposedException>(() => rendered.Image.Save(new MemoryStream(), ImageFileFormat.Png));
    }

    /// <summary>
    ///     Test that a region reports the representation it was made from, and only that one, so that the daemon
    ///     client can send a region the way it was named.
    /// </summary>
    [Fact]
    public void ImageRegion_TryGet_EachKind_ReportsOnlyItsOwnRepresentation()
    {
        // Arrange: one region of each kind
        var pixels = ImageRegion.FromPixels(new CropRectangle(1, 2, 3, 4));
        var fractions = ImageRegion.FromFractions(0.25, 0.5, 0.5, 0.5);
        var cells = ImageRegion.FromCells("d4:c3");

        // Act / Assert: each kind answers for itself and refuses the others
        Assert.True(pixels.TryGetPixels(out var area));
        Assert.Equal(new CropRectangle(1, 2, 3, 4), area);
        Assert.False(pixels.TryGetFractions(out _));
        Assert.False(pixels.TryGetCells(out _));

        Assert.True(fractions.TryGetFractions(out var parts));
        Assert.Equal((0.25, 0.5, 0.5, 0.5), parts);
        Assert.False(fractions.TryGetPixels(out _));
        Assert.False(fractions.TryGetCells(out _));

        Assert.True(cells.TryGetCells(out var range));
        Assert.Equal("C3:D4", range.ToString());
        Assert.False(cells.TryGetPixels(out _));
        Assert.False(cells.TryGetFractions(out _));
    }

    /// <summary>
    ///     Test that a scale reports the representation it was made from, and only that one.
    /// </summary>
    [Fact]
    public void ImageScale_TryGet_EachKind_ReportsOnlyItsOwnRepresentation()
    {
        // Arrange: one scale of each kind
        var maxSize = ImageScale.FromMaxSize(640);
        var factor = ImageScale.FromFactor(0.5);

        // Act / Assert: each kind answers for itself and refuses the other
        Assert.True(maxSize.TryGetMaxSize(out var pixels));
        Assert.Equal(640, pixels);
        Assert.False(maxSize.TryGetFactor(out _));

        Assert.True(factor.TryGetFactor(out var value));
        Assert.Equal(0.5, value);
        Assert.False(factor.TryGetMaxSize(out _));
    }

    /// <summary>
    ///     Test that the rendered picture reports the brightness of the part that it shows: the cell on the dark half
    ///     of a frame is dark and the cell on the bright half is not.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_CellsOfDarkAndBrightHalf_ReportTheirOwnBrightness()
    {
        // Arrange: a 160x120 frame whose left half is black and right half is white, and one options value per half
        using var image = HalfDarkImage(160, 120);
        var darkCell = new ImageOutputOptions { Region = ImageRegion.FromCells("A1:D6") };
        var brightCell = new ImageOutputOptions { Region = ImageRegion.FromCells("E1:H6") };

        // Act: apply both, and the whole frame
        using var dark = darkCell.Apply(image);
        using var bright = brightCell.Apply(image);
        using var whole = ImageOutputOptions.None.Apply(image);

        // Assert: the brightness is that of the shown part, and only the dark part is very dark
        Assert.Equal(0.0, dark.MeanBrightness, 6);
        Assert.Equal(1.0, bright.MeanBrightness, 6);
        Assert.Equal(0.5, whole.MeanBrightness, 6);
        Assert.True(CameraImage.IsDark(dark.MeanBrightness));
        Assert.False(CameraImage.IsDark(bright.MeanBrightness));
    }

    /// <summary>
    ///     Test that the brightness is measured before the grid is drawn, so that the bright lines and names of the
    ///     grid do not hide that a picture is dark.
    /// </summary>
    [Fact]
    public void ImageOutputOptions_Apply_GridOverDarkFrame_BrightnessIgnoresTheGrid()
    {
        // Arrange: a black frame, scaled down, with and without the grid
        using var image = ImagePixels.Solid(640, 480, 0);
        var plain = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(320) };
        var gridded = plain with { ShowGrid = true };

        // Act: apply both
        using var withoutGrid = plain.Apply(image);
        using var withGrid = gridded.Apply(image);

        // Assert: both are black, although the grid has drawn lines over the second picture
        Assert.Equal(0.0, withoutGrid.MeanBrightness, 6);
        Assert.Equal(0.0, withGrid.MeanBrightness, 6);
        Assert.True(withGrid.Image.MeasureBrightness() > 0.0);
    }

    /// <summary>
    ///     Creates a picture whose left half is black and whose right half is white.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The image; the caller disposes it.</returns>
    private static CameraImage HalfDarkImage(int width, int height)
    {
        using var surface = new Surface(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var level = (byte)(x < width / 2 ? 0 : 255);
                surface[x, y] = new Rgba32(level, level, level, 255);
            }
        }

        return CameraImage.Decode(SyntheticFrames.ToPng(surface));
    }
}
