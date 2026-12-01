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

using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Unit tests for the CameraSnapper unit: the one-shot open, snap, crop, save, and close.
/// </summary>
public class CameraSnapperTests
{
    /// <summary>
    ///     Test that a null source and a null request are rejected.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: no setup; null is the input under test

        // Act / Assert: a null source and a null request are rejected
        Assert.Throws<ArgumentNullException>(() => new CameraSnapper(null!));
        Assert.Throws<ArgumentNullException>(() => new CameraSnapper(TestCameras.Source()).Snap(null!));
    }

    /// <summary>
    ///     Test that the default snapper can be created without a camera.
    /// </summary>
    [Fact]
    public void CameraSnapper_Constructor_Default_CreatesSnapper()
    {
        // Arrange / Act: create the default snapper, which asks the real FlashCap only when it snaps
        var snapper = new CameraSnapper();

        // Assert: the snapper exists
        Assert.NotNull(snapper);
    }

    /// <summary>
    ///     Test that a snap writes the picture and reports it.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_Valid_WritesImageAndReturnsResult()
    {
        // Arrange: a streaming fake camera and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var path = folder.File("snap.png");
        var request = new SnapRequest("Fake Camera", path) { Options = TestCameras.QuickOptions() };

        // Act: take the picture
        var result = new CameraSnapper(source).Snap(request);

        // Assert: the file exists with the frame's size, the result reports it, and the camera was closed
        using var saved = PngCodec.Load(path);
        Assert.Equal((64, 48), (saved.Width, saved.Height));
        Assert.Equal(path, result.Outputs[0].Path);
        Assert.Equal((64, 48), (result.Outputs[0].Width, result.Outputs[0].Height));
        Assert.Equal("Fake:0", result.Frames[0].Camera.Id);
        Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), result.Frames[0].Camera.Format);
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that a snap of a very dark scene and one of a bright scene report their brightness, that only the dark
    ///     one counts as very dark, and that both pictures are saved.
    /// </summary>
    /// <param name="level">The gray level of the frames of the camera.</param>
    /// <param name="expectedDark">Whether the picture is expected to be very dark.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(200, false)]
    [InlineData(255, false)]
    public void CameraSnapper_Snap_DarkOrBrightFrames_ReportsMeanBrightness(byte level, bool expectedDark)
    {
        // Arrange: a camera that streams frames of one gray level
        using var folder = new TempDirectory();
        var path = folder.File("snap.png");
        var request = new SnapRequest("0", path) { Options = TestCameras.QuickOptions() };

        // Act: take the picture
        var result = new CameraSnapper(TestCameras.StreamingSource(level)).Snap(request);

        // Assert: the brightness is about the level (a JPEG frame is not exact), the verdict is the expected one, and the
        // picture is saved in any case
        Assert.Equal(level / 255.0, result.Outputs[0].MeanBrightness, 1);
        Assert.Equal(expectedDark, CameraImage.IsDark(result.Outputs[0].MeanBrightness));
        Assert.True(File.Exists(path));
    }

    /// <summary>
    ///     Test that the brightness is the one of the saved picture: a region of a frame that is half black and half
    ///     white is as dark as the half that it shows.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_RegionOfHalfDarkFrame_ReportsBrightnessOfTheRegion()
    {
        // Arrange: a camera whose frames have a black left half and a white right half, and two requests
        using var folder = new TempDirectory();
        var source = TestCameras.HalfDarkStreamingSource();
        var left = new SnapRequest("0", folder.File("left.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 32, 48)))
        {
            Options = TestCameras.QuickOptions()
        };
        var right = new SnapRequest("0", folder.File("right.png"), TestCameras.CropOutput(new CropRectangle(32, 0, 32, 48))) { Options = left.Options };

        // Act: take both pictures
        var darkResult = new CameraSnapper(source).Snap(left);
        var brightResult = new CameraSnapper(source).Snap(right);

        // Assert: the left region is very dark and the right one is not
        Assert.True(CameraImage.IsDark(darkResult.Outputs[0].MeanBrightness));
        Assert.False(CameraImage.IsDark(brightResult.Outputs[0].MeanBrightness));
    }

    /// <summary>
    ///     Test that a crop is applied before saving.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_WithCrop_SavesCroppedSize()
    {
        // Arrange: a streaming fake camera and a request that keeps a 16x12 region
        using var folder = new TempDirectory();
        var path = folder.File("snap.jpg");
        var request = new SnapRequest("0", path, TestCameras.CropOutput(new CropRectangle(8, 4, 16, 12))) { Options = TestCameras.QuickOptions() };

        // Act: take the picture
        var result = new CameraSnapper(TestCameras.StreamingSource()).Snap(request);

        // Assert: the file and the result have the size of the region
        using var saved = JpegCodec.Load(path);
        Assert.Equal((16, 12), (saved.Width, saved.Height));
        Assert.Equal((16, 12), (result.Outputs[0].Width, result.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that an unsupported extension is rejected before any camera is touched.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_UnsupportedExtension_ThrowsBeforeOpen()
    {
        // Arrange: a source and a request for a GIF file
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", folder.File("snap.gif"));

        // Act / Assert: the request is rejected with the supported extensions, and the source was not even asked
        var exception = Assert.Throws<ArgumentException>(() => new CameraSnapper(source).Snap(request));
        Assert.Contains(".png", exception.Message);
        Assert.Equal(0, source.CallCount);
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that an empty output path is rejected before any camera is touched.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_EmptyOutputPath_ThrowsBeforeOpen()
    {
        // Arrange: a source and a request without an output path
        var source = TestCameras.StreamingSource();

        // Act / Assert: the request is rejected and the source was not asked
        Assert.Throws<ArgumentException>(() => new CameraSnapper(source).Snap(new SnapRequest("0", " ")));
        Assert.Equal(0, source.CallCount);
    }

    /// <summary>
    ///     Test that a missing output folder is rejected before any camera is touched.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_MissingFolder_ThrowsBeforeOpen()
    {
        // Arrange: a source and an output path in a folder that does not exist
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", folder.File(Path.Combine("missing", "snap.png")));

        // Act / Assert: the request is rejected, naming the folder, and no device was opened
        var exception = Assert.Throws<DirectoryNotFoundException>(() => new CameraSnapper(source).Snap(request));
        Assert.Contains("missing", exception.Message);
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that a crop outside the format of the camera is rejected before the camera is opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_CropOutsideFormat_ThrowsBeforeOpen()
    {
        // Arrange: a camera that delivers 64x48 and a crop that reaches past the right edge
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", folder.File("snap.png"), TestCameras.CropOutput(new CropRectangle(60, 0, 10, 10)));

        // Act / Assert: the crop is rejected with the size of the picture, and no device was opened
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(source).Snap(request));
        Assert.Contains("64x48", exception.Message);
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that output options that are not valid without a frame (a cell outside the grid) are rejected before
    ///     the camera is opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_CellOutsideGrid_ThrowsBeforeOpen()
    {
        // Arrange: a cell that does not exist in the default 8x6 grid
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", folder.File("snap.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("I9") });

        // Act / Assert: the cell is rejected with a message that names it, and the source was not asked
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(source).Snap(request));
        Assert.Contains("I9", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, source.CallCount);
    }

    /// <summary>
    ///     Test that invalid options are rejected before the camera is opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_InvalidOptions_ThrowsBeforeOpen()
    {
        // Arrange: options with a negative warm-up
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", folder.File("snap.png")) { Options = new CameraOpenOptions { WarmUp = TimeSpan.FromSeconds(-1) } };

        // Act / Assert: the options are rejected and the source was not asked
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(source).Snap(request));
        Assert.Equal(0, source.CallCount);
    }

    /// <summary>
    ///     Test that an unknown camera is reported and nothing is written.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_UnknownCamera_ThrowsNotFoundAndWritesNothing()
    {
        // Arrange: a source with one camera
        using var folder = new TempDirectory();
        var request = new SnapRequest("99", folder.File("snap.png"));

        // Act / Assert: the camera is not found, and no file was written
        Assert.Throws<CameraNotFoundException>(() => new CameraSnapper(TestCameras.StreamingSource()).Snap(request));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that a crop that fits the announced format but not the frame that arrives is rejected, and the
    ///     camera is still closed.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_CropOutsideDecodedFrame_ThrowsAndDisposesDevice()
    {
        // Arrange: a camera that announces 640x480 but delivers 64x48 frames, and a crop that fits the announcement
        using var folder = new TempDirectory();
        var jpeg = SyntheticFrames.SolidJpeg(64, 48, 100);
        var source = new FakeCameraSource(
        [
            new CameraInfo(
                "Fake:0",
                "Liar",
                "Liar",
                "Fake",
                [new CameraFormat(640, 480, "JPEG", 30)])
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.Zero, index)
        };
        var request = new SnapRequest("0", folder.File("snap.png"), TestCameras.CropOutput(new CropRectangle(100, 100, 10, 10)))
        {
            Options = TestCameras.QuickOptions()
        };

        // Act / Assert: the crop is rejected against the real size, the camera is closed, and nothing is written
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(source).Snap(request));
        Assert.True(source.LastDevice.IsDisposed);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that the camera is closed when saving fails.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_SaveFails_StillDisposesDevice()
    {
        // Arrange: an output path that is an existing folder, so that the save fails after the camera was used
        using var folder = new TempDirectory();
        var path = folder.File("snap.png");
        Directory.CreateDirectory(path);
        var source = TestCameras.StreamingSource();
        var request = new SnapRequest("0", path) { Options = TestCameras.QuickOptions() };

        // Act / Assert: the save fails with an access or I/O error, and the camera was closed
        Assert.ThrowsAny<Exception>(() => new CameraSnapper(source).Snap(request));
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the camera is closed when it delivers no frame.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_Timeout_StillDisposesDevice()
    {
        // Arrange: a camera that never delivers a frame, and a short first-frame timeout
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(100) };
        var request = new SnapRequest("0", folder.File("snap.png")) { Options = options };

        // Act / Assert: the snap times out, and the camera was closed
        Assert.Throws<CameraTimeoutException>(() => new CameraSnapper(source).Snap(request));
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the camera is closed when the frame cannot be decoded.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_DamagedFrame_ThrowsInvalidDataAndDisposesDevice()
    {
        // Arrange: a camera that delivers bytes that are no picture
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        source.FrameFactory = index => SyntheticFrames.OpaqueFrame(index % 200);
        var request = new SnapRequest("0", folder.File("snap.png")) { Options = TestCameras.QuickOptions() };

        // Act / Assert: decoding fails with invalid data, and the camera was closed
        Assert.Throws<InvalidDataException>(() => new CameraSnapper(source).Snap(request));
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the shared validation step accepts a good request and rejects the requests that the snapper
    ///     rejects, without touching any camera.
    /// </summary>
    [Fact]
    public void CameraSnapper_ValidateRequest_GoodAndBadRequests_AcceptedAndRejected()
    {
        // Arrange: a folder, and requests that are good, empty, of an unsupported type, and with a cell outside the grid
        using var folder = new TempDirectory();
        var good = new SnapRequest("0", folder.File("a.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 8, 8)));
        var empty = new SnapRequest("0", " ");
        var gif = new SnapRequest("0", folder.File("a.gif"));
        var crop = new SnapRequest("0", folder.File("a.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("Z26") });

        // Act / Assert: the step needs no camera, and gives the exceptions of the snapper
        CameraSnapper.ValidateRequest(good);
        Assert.Throws<ArgumentException>(() => CameraSnapper.ValidateRequest(empty));
        Assert.Throws<ArgumentException>(() => CameraSnapper.ValidateRequest(gif));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraSnapper.ValidateRequest(crop));
        Assert.Throws<ArgumentNullException>(() => CameraSnapper.ValidateRequest(null!));
    }

    /// <summary>
    ///     Test that the shared crop check compares the crop with the format, and accepts no crop.
    /// </summary>
    [Fact]
    public void CameraSnapper_CheckCropFitsFormat_CropInsideAndOutside_AcceptedAndRejected()
    {
        // Arrange: a camera with a 64x48 format, and three requests
        var camera = TestCameras.Camera();
        var format = camera.Formats[0];
        var none = new SnapRequest("0", "a.png");
        var inside = new SnapRequest("0", "a.png", TestCameras.CropOutput(new CropRectangle(32, 24, 32, 24)));
        var outside = new SnapRequest("0", "a.png", TestCameras.CropOutput(new CropRectangle(33, 24, 32, 24)));

        // Act / Assert: no crop and the whole picture fit; one pixel too far does not, and the message says why
        CameraSnapper.CheckCropFitsFormat(none, camera, format);
        CameraSnapper.CheckCropFitsFormat(inside, camera, format);
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => CameraSnapper.CheckCropFitsFormat(outside, camera, format));
        Assert.Contains("64x48", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that every way to select a region and to scale gives the size, the frame size, and the region of the
    ///     frame that the result reports, and that the saved file has that size.
    /// </summary>
    /// <param name="scenario">The output scenario of <see cref="TestOutputs"/>.</param>
    /// <param name="width">The expected width of the picture.</param>
    /// <param name="height">The expected height of the picture.</param>
    /// <param name="x">The expected left edge of the region in full-frame pixels.</param>
    /// <param name="y">The expected top edge of the region in full-frame pixels.</param>
    /// <param name="regionWidth">The expected width of the region in full-frame pixels.</param>
    /// <param name="regionHeight">The expected height of the region in full-frame pixels.</param>
    [Theory]
    [InlineData("none", 320, 240, 0, 0, 320, 240)]
    [InlineData("crop", 160, 120, 40, 30, 160, 120)]
    [InlineData("region", 160, 120, 80, 60, 160, 120)]
    [InlineData("cell", 40, 40, 80, 80, 40, 40)]
    [InlineData("cell-range", 80, 80, 80, 80, 80, 80)]
    [InlineData("max-size", 160, 120, 0, 0, 320, 240)]
    [InlineData("scale", 160, 120, 0, 0, 320, 240)]
    [InlineData("grid", 320, 240, 0, 0, 320, 240)]
    [InlineData("grid-size", 320, 240, 0, 0, 320, 240)]
    [InlineData("cell-grid-max-size", 60, 60, 80, 80, 80, 80)]
    public void CameraSnapper_Snap_OutputOptions_ReportsSizeSourceAndRegion(
        string scenario, int width, int height, int x, int y, int regionWidth, int regionHeight)
    {
        // Arrange: a camera that delivers a 320x240 picture and a folder
        using var folder = new TempDirectory();
        var path = folder.File("snap.png");
        var request = new SnapRequest("0", path, TestOutputs.Create(scenario)) { Options = TestCameras.QuickOptions() };

        // Act: take the picture
        var result = new CameraSnapper(TestCameras.GradientStreamingSource()).Snap(request);

        // Assert: the result and the file agree on the size, and the result names the frame and the region
        using var saved = PngCodec.Load(path);
        Assert.Equal((width, height), (saved.Width, saved.Height));
        Assert.Equal((width, height), (result.Outputs[0].Width, result.Outputs[0].Height));
        Assert.Equal((320, 240), (result.Outputs[0].SourceWidth, result.Outputs[0].SourceHeight));
        Assert.Equal(new CropRectangle(x, y, regionWidth, regionHeight), result.Outputs[0].Region);
    }

    /// <summary>
    ///     Test that a picture is never enlarged: a maximum size above the picture and a factor of one leave the size
    ///     as it is.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_MaxSizeAboveFrameAndFactorOne_NeverEnlarges()
    {
        // Arrange: a 320x240 camera and two requests that would not make the picture smaller
        using var folder = new TempDirectory();
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        var large = new SnapRequest("0", folder.File("large.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(1000) })
        {
            Options = TestCameras.QuickOptions()
        };
        var one = new SnapRequest("0", folder.File("one.png"), new ImageOutputOptions { Scale = ImageScale.FromFactor(1) })
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: take both pictures
        var first = snapper.Snap(large);
        var second = snapper.Snap(one);

        // Assert: neither picture grew
        Assert.Equal((320, 240), (first.Outputs[0].Width, first.Outputs[0].Height));
        Assert.Equal((320, 240), (second.Outputs[0].Width, second.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that a frame of another size than the camera announced is what the region is resolved against, so that
    ///     fractions and cells always describe the picture that was really taken.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_FrameLargerThanAnnounced_RegionResolvedAgainstRealFrame()
    {
        // Arrange: a camera that announces 64x48 but delivers 128x96
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        source.FrameFactory = index => SyntheticFrames.SolidFrame(128, 96, 100, index);
        var path = folder.File("snap.png");
        var request = new SnapRequest("0", path, new ImageOutputOptions { Region = ImageRegion.FromFractions(0.5, 0.5, 0.5, 0.5) })
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: take the picture
        var result = new CameraSnapper(source).Snap(request);

        // Assert: the fractions apply to 128x96, and the result says so
        Assert.Equal((128, 96), (result.Outputs[0].SourceWidth, result.Outputs[0].SourceHeight));
        Assert.Equal(new CropRectangle(64, 48, 64, 48), result.Outputs[0].Region);
        Assert.Equal((64, 48), (result.Outputs[0].Width, result.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that the grid is drawn on the picture: it changes pixels and not the size.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_Grid_ChangesPixelsButNotSize()
    {
        // Arrange: two requests for the same picture, one with the grid
        using var folder = new TempDirectory();
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        var plainPath = folder.File("plain.png");
        var gridPath = folder.File("grid.png");
        var plain = new SnapRequest("0", plainPath) { Options = TestCameras.QuickOptions() };
        var grid = new SnapRequest("0", gridPath, TestOutputs.Create("grid")) { Options = TestCameras.QuickOptions() };

        // Act: take both
        snapper.Snap(plain);
        snapper.Snap(grid);

        // Assert: same size, but the lines and labels changed pixels
        using var plainPixels = PngCodec.Load(plainPath);
        using var gridPixels = PngCodec.Load(gridPath);
        Assert.Equal((plainPixels.Width, plainPixels.Height), (gridPixels.Width, gridPixels.Height));
        Assert.NotEmpty(ImagePixels.Differences(plainPixels, gridPixels));
    }

    /// <summary>
    ///     Test that the grid is drawn after the region and the scale: the lines of the scaled picture are where the
    ///     cell boundaries of the full frame fall in the picture, and the picture without a grid is otherwise the same.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_RegionScaleGrid_DrawsGridOverTheScaledRegion()
    {
        // Arrange: cells C3:D4 of a 320x240 frame (80,80,80,80), scaled to 60 pixels; the only inner boundaries are the
        // cell boundary at 40 in the region, which is at 30 in the scaled picture, in both directions
        using var folder = new TempDirectory();
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        var gridPath = folder.File("grid.png");
        var plainPath = folder.File("plain.png");
        var gridOptions = new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4"), Scale = ImageScale.FromMaxSize(60), ShowGrid = true };
        var withGrid = new SnapRequest("0", gridPath, gridOptions) { Options = TestCameras.QuickOptions() };
        var without = new SnapRequest("0", plainPath, gridOptions with { ShowGrid = false }) { Options = TestCameras.QuickOptions() };

        // Act: take both pictures and compare them pixel by pixel
        snapper.Snap(withGrid);
        snapper.Snap(without);
        using var gridImage = CameraImage.Decode(File.ReadAllBytes(gridPath));
        using var plainImage = CameraImage.Decode(File.ReadAllBytes(plainPath));
        using var gridPixels = ImagePixels.Read(gridImage);
        using var plainPixels = ImagePixels.Read(plainImage);
        var differences = ImagePixels.Differences(plainPixels, gridPixels);

        // Assert: along a row away from the labels the changed pixels are only around x=30, and along a column only
        // around y=30, so the grid was drawn on the scaled region and the border stays as it was
        var row = differences.Where(difference => difference.Y == 50).Select(difference => difference.X).ToList();
        var column = differences.Where(difference => difference.X == 50).Select(difference => difference.Y).ToList();
        Assert.Contains(30, row);
        Assert.All(row, x => Assert.InRange(x, 27, 32));
        Assert.Contains(30, column);
        Assert.All(column, y => Assert.InRange(y, 27, 32));
        Assert.DoesNotContain(differences, difference => difference.X == 0 || difference.Y == 0 || difference.X == 59 || difference.Y == 59);
    }

    /// <summary>
    ///     Test that a pixel crop takes the pixels of its position in a picture whose colors never repeat, so a crop
    ///     that starts at the wrong place would show in the colors.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_PixelCrop_TakesThePixelsOfItsPosition()
    {
        // Arrange: a 320x240 camera whose red grows with x and green grows with y, and a crop at (200,100)
        using var folder = new TempDirectory();
        var path = folder.File("crop.png");
        var request = new SnapRequest("0", path, TestCameras.CropOutput(new CropRectangle(200, 100, 100, 100)))
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: take the picture
        new CameraSnapper(TestCameras.GradientStreamingSource()).Snap(request);
        using var image = CameraImage.Decode(File.ReadAllBytes(path));
        using var pixels = ImagePixels.Read(image);

        // Assert: the corners have the colors of their full-frame positions (red = x * 255 / 319, green = y * 255 / 239),
        // within what the JPEG of the frame loses
        foreach (var (x, y) in new[] { (0, 0), (99, 0), (0, 99), (99, 99) })
        {
            var pixel = SyntheticFrames.PixelAt(pixels, x, y);
            Assert.InRange(pixel.Red, ((200 + x) * 255 / 319) - 8, ((200 + x) * 255 / 319) + 8);
            Assert.InRange(pixel.Green, ((100 + y) * 255 / 239) - 8, ((100 + y) * 255 / 239) + 8);
        }
    }

    /// <summary>
    ///     Test the whole pipeline of region, scale, and grid, and that the cell names are the names of the full frame
    ///     whichever way the region is named: one block of cells named as cells, as the pixels of that block, and as
    ///     fractions gives the same bytes, and another block does not.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_RegionScaleGrid_CellNamesStableAcrossWaysToNameTheRegion()
    {
        // Arrange: cells C3 to D4 of the 8x6 grid on a 320x240 frame are 80,80,80,80, which is a quarter by a third
        using var folder = new TempDirectory();
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        var scale = ImageScale.FromMaxSize(60);
        var byCell = new ImageOutputOptions { Region = ImageRegion.FromCells("d4:c3"), Scale = scale, ShowGrid = true };
        var byPixels = byCell with { Region = ImageRegion.FromPixels(new CropRectangle(80, 80, 80, 80)) };
        var byFractions = byCell with { Region = ImageRegion.FromFractions(0.25, 1.0 / 3, 0.25, 1.0 / 3) };
        var otherCells = byCell with { Region = ImageRegion.FromCells("D3:E4") };
        var paths = new[] { "cell.png", "pixels.png", "fractions.png", "other.png" }.Select(folder.File).ToArray();

        // Act: take the four pictures
        var results = new[] { byCell, byPixels, byFractions, otherCells }
            .Select((output, index) => snapper.Snap(new SnapRequest("0", paths[index], output)
            {
                Options = TestCameras.QuickOptions()
            }))
            .ToArray();

        // Assert: the three ways to name the region agree on the region, the scaled size, and every byte
        Assert.All(results.Take(3), result => Assert.Equal(new CropRectangle(80, 80, 80, 80), result.Outputs[0].Region));
        Assert.All(results.Take(3), result => Assert.Equal((60, 60), (result.Outputs[0].Width, result.Outputs[0].Height)));
        Assert.Equal(File.ReadAllBytes(paths[0]), File.ReadAllBytes(paths[1]));
        Assert.Equal(File.ReadAllBytes(paths[0]), File.ReadAllBytes(paths[2]));
        Assert.NotEqual(File.ReadAllBytes(paths[0]), File.ReadAllBytes(paths[3]));
        Assert.Equal(new CropRectangle(120, 80, 80, 80), results[3].Outputs[0].Region);
    }

    /// <summary>
    ///     Test that a snap of a camera whose preferred backend fails takes the picture through the alternative and
    ///     reports the backend that was used.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_PreferredBackendFails_UsesAlternativeAndReportsIt()
    {
        // Arrange: one camera that two backends report; Media Foundation fails to open
        using var folder = new TempDirectory();
        var source = TestCameras.TwoBackendStreamingSource();
        source.OpeningHook = camera =>
        {
            if (camera.Backend == "MediaFoundation")
            {
                throw new CameraOpenException("Media Foundation says no.");
            }
        };
        var path = folder.File("snap.png");

        // Act: snap the camera by name
        var result = new CameraSnapper(source).Snap(new SnapRequest("Desk Webcam", path) { Options = TestCameras.QuickOptions() });

        // Assert: the picture was taken, the result names the DirectShow entry that streamed, and the camera was closed
        using var saved = PngCodec.Load(path);
        Assert.Equal((64, 48), (saved.Width, saved.Height));
        Assert.Equal("DirectShow", result.Frames[0].Camera.Backend);
        Assert.Equal("DirectShow:desk", result.Frames[0].Camera.Id);
        Assert.True(Assert.Single(source.Devices).IsDisposed);
    }

    /// <summary>
    ///     Test that a snap of a camera whose preferred backend opens but stays silent takes the picture through the
    ///     alternative.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_PreferredBackendSilent_UsesAlternativeAndReleasesBoth()
    {
        // Arrange: Media Foundation opens but delivers no frame; the first frame is allowed 200 ms, which the streaming backend meets many times over
        using var folder = new TempDirectory();
        var source = TestCameras.TwoBackendStreamingSource();
        source.SilentFor = camera => camera.Backend == "MediaFoundation";
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(200) };

        // Act: snap the camera by index
        var result = new CameraSnapper(source).Snap(new SnapRequest("0", folder.File("snap.png")) { Options = options });

        // Assert: DirectShow delivered the picture, and both devices were released
        Assert.Equal("DirectShow", result.Frames[0].Camera.Backend);
        Assert.Equal(2, source.Devices.Count);
    }

    /// <summary>
    ///     Test that a preferred backend without a usable format does not stop the snap: the alternative takes the
    ///     picture and the unusable backend is never opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_PreferredBackendHasNoUsableFormat_UsesAlternativeWithoutOpeningPreferred()
    {
        // Arrange: Media Foundation offers only a pixel format that cannot become a picture; DirectShow offers JPEG
        using var folder = new TempDirectory();
        var jpeg = SyntheticFrames.SolidJpeg(TestCameras.FrameWidth, TestCameras.FrameHeight, 200);
        var source = new FakeCameraSource(
        [
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", [new CameraFormat(64, 48, "RGB8", 30)]),
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", [new CameraFormat(64, 48, "JPEG", 30)])
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };

        // Act: snap the camera by name, with a crop that fits the picture of the alternative
        var result = new CameraSnapper(source).Snap(
            new SnapRequest("Desk Webcam", folder.File("snap.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 32, 24)))
            {
                Options = TestCameras.QuickOptions()
            });

        // Assert: DirectShow delivered the picture, and only that backend was opened
        Assert.Equal("DirectShow", result.Frames[0].Camera.Backend);
        Assert.Equal("DirectShow:desk", Assert.Single(source.Devices).Camera.Id);
    }

    /// <summary>
    ///     Test that a pixel crop that fits only the fallback backend is not rejected because the preferred backend
    ///     has a smaller picture: the preferred backend is left out and the fallback takes the picture.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_CropFitsOnlyAlternativeBackend_UsesAlternative()
    {
        // Arrange: Media Foundation offers 64x48, DirectShow 128x96, and the camera delivers 128x96 pictures
        using var folder = new TempDirectory();
        var jpeg = SyntheticFrames.SolidJpeg(128, 96, 200);
        var source = new FakeCameraSource(
        [
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", [new CameraFormat(64, 48, "JPEG", 30)]),
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", [new CameraFormat(128, 96, "JPEG", 30)])
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
        var path = folder.File("snap.png");

        // Act: snap with a crop that reaches past the 64x48 picture of the preferred backend
        var result = new CameraSnapper(source).Snap(
            new SnapRequest("Desk Webcam", path, TestCameras.CropOutput(new CropRectangle(80, 40, 40, 40)))
            {
                Options = TestCameras.QuickOptions()
            });

        // Assert: DirectShow delivered the cropped picture, and only that backend was opened
        using var saved = PngCodec.Load(path);
        Assert.Equal((40, 40), (saved.Width, saved.Height));
        Assert.Equal("DirectShow", result.Frames[0].Camera.Backend);
        Assert.Equal("DirectShow:desk", Assert.Single(source.Devices).Camera.Id);
    }

    /// <summary>
    ///     Test that a pixel crop that fits no backend of the camera is rejected before any is opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_CropFitsNoBackend_ThrowsBeforeOpen()
    {
        // Arrange: Media Foundation offers 64x48 and DirectShow 128x96; the crop is wider than both
        using var folder = new TempDirectory();
        var source = new FakeCameraSource(
        [
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", [new CameraFormat(64, 48, "JPEG", 30)]),
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", [new CameraFormat(128, 96, "JPEG", 30)])
        ]);

        // Act / Assert: the crop is rejected with the size of the first backend, and nothing was opened
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(source).Snap(
            new SnapRequest("Desk Webcam", folder.File("snap.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 200, 10)))
            {
                Options = TestCameras.QuickOptions()
            }));
        Assert.Contains("64x48", exception.Message);
        Assert.Empty(source.Devices);
    }
}
