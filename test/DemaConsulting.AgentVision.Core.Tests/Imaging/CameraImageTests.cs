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
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Imaging;

/// <summary>
///     Unit tests for the CameraImage unit, which also provide the evidence for the crop, encode, resize, and draw
///     functions of the CanvasNet off-the-shelf item.
/// </summary>
/// <remarks>
///     Tests whose names contain <c>RealCanvasNet</c> are the evidence for the CanvasNet requirements. Pictures are
///     reloaded with CanvasNet's own codecs to check what was written or drawn.
/// </remarks>
public class CameraImageTests
{
    /// <summary>
    ///     Creates a lossless gradient picture of 40x30 pixels as a camera image.
    /// </summary>
    /// <returns>The image; the caller disposes it.</returns>
    private static CameraImage GradientImage()
    {
        using var source = SyntheticFrames.Gradient(40, 30);
        return CameraImage.Decode(SyntheticFrames.ToPng(source));
    }

    /// <summary>
    ///     Saves an image to a PNG stream and reloads it, to read its pixels.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The reloaded pixels; the caller disposes them.</returns>
    private static Surface Reload(CameraImage image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFileFormat.Png);
        stream.Position = 0;
        return PngCodec.Load(stream);
    }

    /// <summary>
    ///     Test that a decoded image reports the size of its picture.
    /// </summary>
    [Fact]
    public void CameraImage_Decode_Frame_ReportsSize()
    {
        // Arrange: a JPEG frame of 64x48
        var frame = SyntheticFrames.SolidJpeg(64, 48, 90);

        // Act: decode it
        using var image = CameraImage.Decode(frame);

        // Assert: the image has the size of the frame
        Assert.Equal((64, 48), (image.Width, image.Height));
    }

    /// <summary>
    ///     Test that cropping returns the pixels of the requested region.
    /// </summary>
    [Fact]
    public void CameraImage_Crop_RealCanvasNet_CopiesRegion()
    {
        // Arrange: a gradient picture, and a region away from the origin
        using var image = GradientImage();

        // Act: crop it and read the result back
        using var cropped = image.Crop(new CropRectangle(10, 5, 8, 6));
        using var pixels = Reload(cropped);

        // Assert: the size is the region's, and the pixels are those of the source at the region's position
        Assert.Equal((8, 6), (cropped.Width, cropped.Height));
        Assert.Equal(((byte)(10 * 4), (byte)(5 * 4), (byte)128), SyntheticFrames.PixelAt(pixels, 0, 0));
        Assert.Equal(((byte)(17 * 4), (byte)(10 * 4), (byte)128), SyntheticFrames.PixelAt(pixels, 7, 5));
    }

    /// <summary>
    ///     Test that a crop that touches the right and bottom edges is accepted.
    /// </summary>
    [Fact]
    public void CameraImage_Crop_ExactlyTheImage_ReturnsWholeImage()
    {
        // Arrange: a picture and a region equal to it
        using var image = GradientImage();

        // Act: crop the whole picture
        using var cropped = image.Crop(new CropRectangle(0, 0, 40, 30));

        // Assert: the full size is kept
        Assert.Equal((40, 30), (cropped.Width, cropped.Height));
    }

    /// <summary>
    ///     Test that a region that reaches past the right or bottom edge is rejected with a clear message.
    /// </summary>
    /// <param name="x">The left edge of the region.</param>
    /// <param name="y">The top edge of the region.</param>
    /// <param name="width">The width of the region.</param>
    /// <param name="height">The height of the region.</param>
    [Theory]
    [InlineData(30, 0, 11, 10)]
    [InlineData(0, 25, 10, 6)]
    [InlineData(40, 0, 1, 1)]
    public void CameraImage_Crop_OutsideImage_ThrowsWithMessage(int x, int y, int width, int height)
    {
        // Arrange: a 40x30 picture
        using var image = GradientImage();

        // Act / Assert: the region is rejected, and the message names the region and the picture size
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => image.Crop(new CropRectangle(x, y, width, height)));
        Assert.Contains($"{x},{y},{width},{height}", exception.Message);
        Assert.Contains("40x30", exception.Message);
    }

    /// <summary>
    ///     Test that a region without area or with a negative origin is rejected.
    /// </summary>
    /// <param name="x">The left edge of the region.</param>
    /// <param name="y">The top edge of the region.</param>
    /// <param name="width">The width of the region.</param>
    /// <param name="height">The height of the region.</param>
    [Theory]
    [InlineData(0, 0, 0, 10)]
    [InlineData(0, 0, 10, 0)]
    [InlineData(0, 0, -5, 10)]
    [InlineData(-1, 0, 10, 10)]
    [InlineData(0, -1, 10, 10)]
    public void CameraImage_Crop_ZeroSizeOrNegative_ThrowsArgumentOutOfRange(int x, int y, int width, int height)
    {
        // Arrange: a picture
        using var image = GradientImage();

        // Act / Assert: the region is rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Crop(new CropRectangle(x, y, width, height)));
    }

    /// <summary>
    ///     Test that the crop is independent of the picture it came from.
    /// </summary>
    [Fact]
    public void CameraImage_Crop_Result_IsIndependentOfSource()
    {
        // Arrange: a picture and a crop of it
        var image = GradientImage();
        using var cropped = image.Crop(new CropRectangle(2, 2, 10, 10));

        // Act: dispose the source and use the crop
        image.Dispose();
        using var pixels = Reload(cropped);

        // Assert: the crop is still complete, and the source can no longer be used
        Assert.Equal((10, 10), (pixels.Width, pixels.Height));
        Assert.Throws<ObjectDisposedException>(() => image.Crop(new CropRectangle(0, 0, 1, 1)));
    }

    /// <summary>
    ///     Test that CanvasNet itself rejects a region outside its surface, which is the behavior the library
    ///     relies on as a second line of defense behind its own check.
    /// </summary>
    [Fact]
    public void CameraImage_Crop_RealCanvasNet_RejectsOutside()
    {
        // Arrange: a CanvasNet surface of 10x10
        using var surface = SyntheticFrames.Solid(10, 10, 1, 2, 3);

        // Act / Assert: CanvasNet rejects a region past the edge and a region without area
        Assert.Throws<ArgumentOutOfRangeException>(() => surface.Crop(5, 5, 6, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => surface.Crop(0, 0, 0, 5));
    }

    /// <summary>
    ///     Test that scaling a picture down gives a picture of the requested size whose pixels are the average of the
    ///     pixels they cover.
    /// </summary>
    [Fact]
    public void CameraImage_Scale_RealCanvasNet_DownscalesToRequestedSize()
    {
        // Arrange: a picture of 8x8 whose columns alternate between black and white
        using var source = new Surface(8, 8);
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                var level = (byte)(x % 2 == 0 ? 0 : 255);
                source[x, y] = new Rgba32(level, level, level, 255);
            }
        }

        using var image = CameraImage.Decode(SyntheticFrames.ToPng(source));

        // Act: scale it down to 4x2 and read the pixels back
        using var scaled = image.Scale(4, 2);
        using var pixels = Reload(scaled);

        // Assert: the size is the requested one, and every pixel is the average of a black and a white column
        Assert.Equal((4, 2), (scaled.Width, scaled.Height));
        var (red, green, blue) = SyntheticFrames.PixelAt(pixels, 1, 1);
        Assert.InRange(red, 125, 130);
        Assert.InRange(green, 125, 130);
        Assert.InRange(blue, 125, 130);
    }

    /// <summary>
    ///     Test that scaling to the size that the picture already has gives an exact copy.
    /// </summary>
    [Fact]
    public void CameraImage_Scale_RealCanvasNet_KeepsSizeWhenUnchanged()
    {
        // Arrange: a gradient picture, in which every pixel is different
        using var image = GradientImage();

        // Act: scale it to its own size
        using var scaled = image.Scale(40, 30);
        using var original = Reload(image);
        using var copy = Reload(scaled);

        // Assert: every pixel is the same
        Assert.Equal((40, 30), (scaled.Width, scaled.Height));
        Assert.Empty(ImagePixels.Differences(original, copy));
    }

    /// <summary>
    ///     Test that the scaled picture does not share pixels with its source.
    /// </summary>
    [Fact]
    public void CameraImage_Scale_Result_IsIndependentOfSource()
    {
        // Arrange: a picture and a scaled copy of it
        var image = GradientImage();
        using var scaled = image.Scale(20, 15);

        // Act: dispose the source and use the copy
        image.Dispose();
        using var pixels = Reload(scaled);

        // Assert: the copy is complete, and the source can no longer be scaled
        Assert.Equal((20, 15), (pixels.Width, pixels.Height));
        Assert.Throws<ObjectDisposedException>(() => image.Scale(10, 10));
    }

    /// <summary>
    ///     Test that sizes that are not positive or are too large are rejected with a message that names the size.
    /// </summary>
    /// <param name="width">The requested width.</param>
    /// <param name="height">The requested height.</param>
    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    [InlineData(8193, 10)]
    [InlineData(10, 8193)]
    public void CameraImage_Scale_InvalidSize_ThrowsWithMessage(int width, int height)
    {
        // Arrange: a picture
        using var image = GradientImage();

        // Act / Assert: the size is rejected, and the message names it
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => image.Scale(width, height));
        Assert.Contains($"{width}x{height}", exception.Message);
    }

    /// <summary>
    ///     Test that drawing the grid returns a new image and leaves the source as it was.
    /// </summary>
    [Fact]
    public void CameraImage_DrawGrid_ReturnsIndependentCopy()
    {
        // Arrange: a frame
        var frame = ImagePixels.Solid(640, 480, 128);
        using var before = ImagePixels.Read(frame);

        // Act: draw the grid, then dispose the source
        using var drawn = frame.DrawGrid(ImageGrid.Default, new CropRectangle(0, 0, 640, 480), 640, 480);
        using var afterDraw = ImagePixels.Read(frame);
        frame.Dispose();
        using var result = ImagePixels.Read(drawn);

        // Assert: the source was not changed, and the result is still usable after the source is gone
        Assert.Empty(ImagePixels.Differences(before, afterDraw));
        Assert.NotEmpty(ImagePixels.Differences(before, result));
    }

    /// <summary>
    ///     Test that a visible region that is not inside the frame is rejected with a message that names both.
    /// </summary>
    /// <param name="x">The left edge of the region.</param>
    /// <param name="y">The top edge of the region.</param>
    /// <param name="width">The width of the region.</param>
    /// <param name="height">The height of the region.</param>
    [Theory]
    [InlineData(-1, 0, 100, 100)]
    [InlineData(0, 0, 0, 100)]
    [InlineData(0, 0, 641, 100)]
    [InlineData(0, 400, 100, 81)]
    public void CameraImage_DrawGrid_RegionOutsideFrame_ThrowsWithMessage(int x, int y, int width, int height)
    {
        // Arrange: a picture
        using var frame = ImagePixels.Solid(100, 100, 128);

        // Act / Assert: a region that is not inside the 640x480 frame is rejected
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => frame.DrawGrid(ImageGrid.Default, new CropRectangle(x, y, width, height), 640, 480));
        Assert.Contains($"{x},{y},{width},{height}", exception.Message);
        Assert.Contains("640x480", exception.Message);
    }

    /// <summary>
    ///     Test that a frame that is smaller than the grid, a disposed image, and the invalid default grid are rejected.
    /// </summary>
    [Fact]
    public void CameraImage_DrawGrid_InvalidInput_Throws()
    {
        // Arrange: a picture, and a disposed one
        using var frame = ImagePixels.Solid(100, 100, 128);
        var disposed = ImagePixels.Solid(100, 100, 128);
        disposed.Dispose();

        // Act / Assert: the frame is smaller than the grid; the image is disposed; the grid is the invalid default
        Assert.Throws<ArgumentOutOfRangeException>(
            () => frame.DrawGrid(ImageGrid.Default, new CropRectangle(0, 0, 4, 4), 4, 4));
        Assert.Throws<ObjectDisposedException>(
            () => disposed.DrawGrid(ImageGrid.Default, new CropRectangle(0, 0, 100, 100), 100, 100));
        Assert.Throws<InvalidOperationException>(
            () => frame.DrawGrid(default, new CropRectangle(0, 0, 100, 100), 100, 100));
    }

    /// <summary>
    ///     Test that a line drawn by the grid overlay changes the pixels along the line and nowhere between the
    ///     lines.
    /// </summary>
    [Fact]
    public void CameraImage_DrawGrid_RealCanvasNet_ChangesOnlyLinePixels()
    {
        // Arrange: a gray picture of 100x100 and a 2x2 grid, which has one vertical and one horizontal line at 50
        using var image = ImagePixels.Solid(100, 100, 128);
        using var before = Reload(image);

        // Act: draw the grid
        using var drawn = image.DrawGrid(new ImageGrid(2, 2), new CropRectangle(0, 0, 100, 100), 100, 100);
        using var after = Reload(drawn);

        // Assert: pixels on the lines changed, and pixels inside the cells, away from the labels, did not
        Assert.NotEqual(SyntheticFrames.PixelAt(before, 50, 30), SyntheticFrames.PixelAt(after, 50, 30));
        Assert.NotEqual(SyntheticFrames.PixelAt(before, 30, 50), SyntheticFrames.PixelAt(after, 30, 50));
        Assert.Equal(SyntheticFrames.PixelAt(before, 30, 30), SyntheticFrames.PixelAt(after, 30, 30));
        Assert.Equal(SyntheticFrames.PixelAt(before, 80, 80), SyntheticFrames.PixelAt(after, 80, 80));
        Assert.Equal(SyntheticFrames.PixelAt(before, 20, 80), SyntheticFrames.PixelAt(after, 20, 80));
    }

    /// <summary>
    ///     Test that a cell label is drawn as text with a light fill and a dark outline.
    /// </summary>
    [Fact]
    public void CameraImage_DrawGrid_RealCanvasNet_DrawsOutlinedLabel()
    {
        // Arrange: a medium gray picture of 200x200 with a 2x2 grid, whose cells are large enough for labels
        using var image = ImagePixels.Solid(200, 200, 128);
        using var before = Reload(image);

        // Act: draw the grid, and look at the top-left of the first cell, away from the lines at 100
        using var drawn = image.DrawGrid(new ImageGrid(2, 2), new CropRectangle(0, 0, 200, 200), 200, 200);
        using var after = Reload(drawn);
        var label = ImagePixels.Differences(before, after).Where(difference => difference.X < 60 && difference.Y < 40).ToList();
        var levels = label.Select(difference => SyntheticFrames.PixelAt(after, difference.X, difference.Y).Red).ToList();

        // Assert: the label changed pixels, white inside and with a dark outline, and the label is at the top-left
        Assert.NotEmpty(label);
        Assert.Contains(levels, level => level >= 220);
        Assert.Contains(levels, level => level <= 40);
    }

    /// <summary>
    ///     Test that each supported file type is written, and read back with the same size.
    /// </summary>
    /// <param name="fileName">The name of the file to write.</param>
    [Theory]
    [InlineData("picture.png")]
    [InlineData("picture.jpg")]
    [InlineData("picture.jpeg")]
    [InlineData("picture.bmp")]
    [InlineData("PICTURE.PNG")]
    [InlineData("Picture.JpG")]
    public void CameraImage_Save_Path_RealCanvasNet_RoundTrips(string fileName)
    {
        // Arrange: a picture and a folder for the file
        using var folder = new TempDirectory();
        using var image = GradientImage();
        var path = folder.File(fileName);

        // Act: save by path, and read the file back with CanvasNet's format detection
        image.Save(path);
        using var stream = File.OpenRead(path);
        using var reloaded = ImageDecoder.Load(stream);

        // Assert: the file holds a picture of the same size
        Assert.Equal((40, 30), (reloaded.Width, reloaded.Height));
    }

    /// <summary>
    ///     Test that a PNG file keeps the exact pixels.
    /// </summary>
    [Fact]
    public void CameraImage_Save_Png_RealCanvasNet_KeepsExactPixels()
    {
        // Arrange: a gradient picture
        using var image = GradientImage();

        // Act: save it as PNG to a stream and read it back
        using var reloaded = Reload(image);

        // Assert: the pixels are exactly those of the gradient
        Assert.Equal(((byte)(7 * 4), (byte)(9 * 4), (byte)128), SyntheticFrames.PixelAt(reloaded, 7, 9));
    }

    /// <summary>
    ///     Test that each stream format writes the signature of its file type.
    /// </summary>
    /// <param name="format">The format to write.</param>
    /// <param name="first">The expected first byte of the file.</param>
    /// <param name="second">The expected second byte of the file.</param>
    [Theory]
    [InlineData(ImageFileFormat.Png, 0x89, 0x50)]
    [InlineData(ImageFileFormat.Jpeg, 0xFF, 0xD8)]
    [InlineData(ImageFileFormat.Bmp, 0x42, 0x4D)]
    public void CameraImage_Save_Stream_RealCanvasNet_WritesFormatSignature(ImageFileFormat format, int first, int second)
    {
        // Arrange: a picture and a stream
        using var image = GradientImage();
        using var stream = new MemoryStream();

        // Act: write the picture in the format
        image.Save(stream, format);

        // Assert: the stream starts with the signature of the format
        var bytes = stream.ToArray();
        Assert.Equal([first, second], [bytes[0], bytes[1]]);
    }

    /// <summary>
    ///     Test that an unsupported extension is rejected with a message that lists the supported ones.
    /// </summary>
    /// <param name="fileName">The name of the file.</param>
    [Theory]
    [InlineData("picture.gif")]
    [InlineData("picture.tiff")]
    [InlineData("picture")]
    [InlineData("picture.")]
    public void CameraImage_Save_UnknownExtension_ThrowsListingSupported(string fileName)
    {
        // Arrange: a picture
        using var folder = new TempDirectory();
        using var image = GradientImage();

        // Act / Assert: the path is rejected, nothing is written, and the message lists the supported extensions
        var exception = Assert.Throws<ArgumentException>(() => image.Save(folder.File(fileName)));
        Assert.Contains(".png", exception.Message);
        Assert.Contains(".jpg", exception.Message);
        Assert.Contains(".bmp", exception.Message);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that a missing folder is reported as an I/O error.
    /// </summary>
    [Fact]
    public void CameraImage_Save_MissingFolder_ThrowsDirectoryNotFound()
    {
        // Arrange: a path in a folder that does not exist
        using var folder = new TempDirectory();
        using var image = GradientImage();

        // Act / Assert: the save fails with a directory error
        Assert.Throws<DirectoryNotFoundException>(() => image.Save(folder.File(Path.Combine("missing", "a.png"))));
    }

    /// <summary>
    ///     Test that null arguments are rejected.
    /// </summary>
    [Fact]
    public void CameraImage_Save_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a picture
        using var image = GradientImage();

        // Act / Assert: a null path and a null stream are rejected
        Assert.Throws<ArgumentNullException>(() => image.Save((string)null!));
        Assert.Throws<ArgumentNullException>(() => image.Save((Stream)null!, ImageFileFormat.Png));
    }

    /// <summary>
    ///     Test that an undefined format value is rejected.
    /// </summary>
    [Fact]
    public void CameraImage_Save_UndefinedFormat_ThrowsArgumentOutOfRange()
    {
        // Arrange: a picture and a stream
        using var image = GradientImage();
        using var stream = new MemoryStream();

        // Act / Assert: a format that does not exist is rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Save(stream, (ImageFileFormat)99));
    }

    /// <summary>
    ///     Test that the extension check reports the format of each supported extension.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="expected">Whether the path has a supported format.</param>
    [Theory]
    [InlineData("a.png", true)]
    [InlineData("dir/a.JPG", true)]
    [InlineData("a.jpeg", true)]
    [InlineData("a.bmp", true)]
    [InlineData("a.webp", false)]
    [InlineData("png", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void CameraImage_TryGetFormat_Path_ReportsSupport(string? path, bool expected)
    {
        // Arrange: no setup; the path is the input

        // Act: ask for the format
        var result = CameraImage.TryGetFormat(path, out _);

        // Assert: only the supported extensions have a format
        Assert.Equal(expected, result);
    }

    /// <summary>
    ///     Test that an image can no longer be used after it is disposed, and that disposing twice is harmless.
    /// </summary>
    [Fact]
    public void CameraImage_Dispose_Twice_IsHarmlessAndImageIsUnusable()
    {
        // Arrange: a picture
        var image = GradientImage();

        // Act: dispose it twice
        image.Dispose();
        var exception = Record.Exception(image.Dispose);

        // Assert: the second dispose does nothing and use fails clearly
        Assert.Null(exception);
        Assert.Throws<ObjectDisposedException>(() => image.Save(new MemoryStream(), ImageFileFormat.Png));
    }

    /// <summary>
    ///     Test that the size of an image stays readable after it is disposed (it is metadata fixed at creation) while
    ///     every operation on the pixels fails.
    /// </summary>
    [Fact]
    public void CameraImage_Dispose_SizeProperties_StayAvailableAfterDisposal()
    {
        // Arrange: a picture whose size is known, which is then disposed
        var image = GradientImage();
        var (width, height) = (image.Width, image.Height);
        image.Dispose();

        // Act / Assert: the size is still reported, and the pixels are gone
        Assert.True(width > 0 && height > 0);
        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.Throws<ObjectDisposedException>(() => image.Crop(new CropRectangle(0, 0, 1, 1)));
    }

    /// <summary>
    ///     Test that the brightness of a picture of one gray level is that level as a fraction of full scale, for a small
    ///     picture that is read pixel by pixel and for a large one that is sampled.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="level">The gray level of every pixel.</param>
    /// <param name="expected">The expected brightness.</param>
    [Theory]
    [InlineData(1, 1, 0, 0.0)]
    [InlineData(8, 6, 255, 1.0)]
    [InlineData(200, 120, 0, 0.0)]
    [InlineData(200, 120, 255, 1.0)]
    [InlineData(321, 77, 51, 0.2)]
    public void CameraImage_MeasureBrightness_SolidGray_IsLevelOverFullScale(int width, int height, byte level, double expected)
    {
        // Arrange: a picture of one gray level
        using var image = ImagePixels.Solid(width, height, level);

        // Act: measure it
        var brightness = image.MeasureBrightness();

        // Assert: the brightness is the level as a fraction of full scale
        Assert.Equal(expected, brightness, 6);
    }

    /// <summary>
    ///     Test that the colors count with the luminance weights, so that green is brighter than red, and red than blue.
    /// </summary>
    [Fact]
    public void CameraImage_MeasureBrightness_PrimaryColors_UseLuminanceWeights()
    {
        // Arrange: a pure red, a pure green, and a pure blue picture
        using var red = ImageOf(SyntheticFrames.Solid(16, 16, 255, 0, 0));
        using var green = ImageOf(SyntheticFrames.Solid(16, 16, 0, 255, 0));
        using var blue = ImageOf(SyntheticFrames.Solid(16, 16, 0, 0, 255));

        // Act / Assert: each is its weight of the Rec. 601 luminance
        Assert.Equal(0.299, red.MeasureBrightness(), 6);
        Assert.Equal(0.587, green.MeasureBrightness(), 6);
        Assert.Equal(0.114, blue.MeasureBrightness(), 6);
    }

    /// <summary>
    ///     Test that a picture that is half black and half white measures half, in the sampled and the pixel-by-pixel case, and
    ///     that the result does not change when it is measured again.
    /// </summary>
    /// <param name="width">The width in pixels, even.</param>
    /// <param name="height">The height in pixels.</param>
    [Theory]
    [InlineData(10, 4)]
    [InlineData(640, 360)]
    public void CameraImage_MeasureBrightness_HalfBlackHalfWhite_IsHalfAndRepeatable(int width, int height)
    {
        // Arrange: the left half is black and the right half is white
        var surface = new Surface(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var level = (byte)(x < width / 2 ? 0 : 255);
                surface[x, y] = new Rgba32(level, level, level, 255);
            }
        }

        using var image = ImageOf(surface);

        // Act: measure twice
        var first = image.MeasureBrightness();
        var second = image.MeasureBrightness();

        // Assert: half, and the same both times
        Assert.Equal(0.5, first, 6);
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Test that measuring a disposed image fails clearly.
    /// </summary>
    [Fact]
    public void CameraImage_MeasureBrightness_DisposedImage_ThrowsObjectDisposed()
    {
        // Arrange: a disposed picture
        var image = ImagePixels.Solid(4, 4, 100);
        image.Dispose();

        // Act / Assert: measuring it fails
        Assert.Throws<ObjectDisposedException>(() => image.MeasureBrightness());
    }

    /// <summary>
    ///     Test that a picture is very dark exactly when its brightness is below 8% of full scale.
    /// </summary>
    /// <param name="brightness">The mean brightness.</param>
    /// <param name="expected">Whether the picture is very dark.</param>
    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.02, true)]
    [InlineData(0.0799, true)]
    [InlineData(0.08, false)]
    [InlineData(0.2, false)]
    [InlineData(1.0, false)]
    [InlineData(double.NaN, false)]
    public void CameraImage_IsDark_Brightness_IsBelowEightPercent(double brightness, bool expected)
    {
        // Arrange / Act: ask about the brightness
        var dark = CameraImage.IsDark(brightness);

        // Assert: only a brightness below the threshold is dark, and the threshold is 8% of full scale
        Assert.Equal(expected, dark);
        Assert.Equal(0.08, CameraImage.DarkThreshold);
    }

    /// <summary>
    ///     Wraps pixels as an image through a lossless file.
    /// </summary>
    /// <param name="surface">The pixels; the method disposes them.</param>
    /// <returns>The image; the caller disposes it.</returns>
    private static CameraImage ImageOf(Surface surface)
    {
        using (surface)
        {
            return CameraImage.Decode(SyntheticFrames.ToPng(surface));
        }
    }
}
