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
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Imaging;

/// <summary>
///     Subsystem tests for the Imaging subsystem: the frame decoder working with the camera image.
/// </summary>
public class ImagingSubsystemTests
{
    /// <summary>
    ///     Test that frames in every format a camera delivers become images of the right size.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Decode_JpegBmpPngFrames_ProduceImages()
    {
        // Arrange: a JPEG, a PNG, a 24-bit BMP, and a 32-bit BMP frame of the same 32x24 picture
        using var source = SyntheticFrames.Gradient(32, 24);
        byte[][] frames =
        [
            SyntheticFrames.ToJpeg(source),
            SyntheticFrames.ToPng(source),
            SyntheticFrames.Bmp(32, 24, 24, false, (x, y) => ((byte)(x * 4), (byte)(y * 4), 128)),
            SyntheticFrames.Bmp(32, 24, 32, true, (x, y) => ((byte)(x * 4), (byte)(y * 4), 128))
        ];

        // Act: decode every frame
        var sizes = frames.Select(frame =>
        {
            using var image = CameraImage.Decode(frame);
            return (image.Width, image.Height);
        }).ToList();

        // Assert: every frame has the size of the picture
        Assert.All(sizes, size => Assert.Equal((32, 24), size));
    }

    /// <summary>
    ///     Test that a JPEG frame without Huffman tables, as webcams send them, still becomes an image.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Decode_JpegWithoutHuffmanTables_ProducesImage()
    {
        // Arrange: a JPEG frame without tables
        var frame = SyntheticFrames.StripHuffmanTables(SyntheticFrames.SolidJpeg(48, 32, 120));

        // Act: decode it
        using var image = CameraImage.Decode(frame);

        // Assert: the picture has its size
        Assert.Equal((48, 32), (image.Width, image.Height));
    }

    /// <summary>
    ///     Test that a decoded frame can be cropped to a region.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Crop_Region_ProducesCroppedImage()
    {
        // Arrange: a decoded frame
        using var image = CameraImage.Decode(SyntheticFrames.SolidJpeg(64, 48, 100));

        // Act: crop a region
        using var cropped = image.Crop(new CropRectangle(8, 4, 20, 10));

        // Assert: the crop has the size of the region
        Assert.Equal((20, 10), (cropped.Width, cropped.Height));
    }

    /// <summary>
    ///     Test that a decoded and cropped frame is saved as PNG and as JPEG files that can be loaded again.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Save_PngAndJpeg_CanBeReloaded()
    {
        // Arrange: a decoded, cropped frame and a folder
        using var folder = new TempDirectory();
        using var image = CameraImage.Decode(SyntheticFrames.SolidJpeg(64, 48, 100));
        using var cropped = image.Crop(new CropRectangle(8, 4, 20, 10));

        // Act: save it twice, choosing the format by extension, and load both files
        cropped.Save(folder.File("crop.png"));
        cropped.Save(folder.File("crop.jpg"));
        using var png = PngCodec.Load(folder.File("crop.png"));
        using var jpeg = JpegCodec.Load(folder.File("crop.jpg"));

        // Assert: both files hold the cropped picture
        Assert.Equal((20, 10), (png.Width, png.Height));
        Assert.Equal((20, 10), (jpeg.Width, jpeg.Height));
    }

    /// <summary>
    ///     Test that a frame that cannot be decoded is reported as invalid data, whether it is empty, not a picture, or a
    ///     picture that was cut short.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Decode_InvalidFrames_ThrowInvalidData()
    {
        // Arrange: an empty frame, bytes that are no picture, and a JPEG that ends early
        var jpeg = SyntheticFrames.SolidJpeg(64, 48, 100);
        byte[][] frames = [[], [1, 2, 3, 4, 5, 6, 7, 8], jpeg[..(jpeg.Length / 2)]];

        // Act / Assert: every one is invalid data, the one kind of error that callers handle
        Assert.All(frames, frame => Assert.Throws<InvalidDataException>(() => CameraImage.Decode(frame)));
    }

    /// <summary>
    ///     Test that a cropped image is independent of the frame it came from: it stays valid and unchanged when the
    ///     frame is disposed, and a second crop of the same frame is not affected by the first.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Crop_FrameDisposedAndSecondCrop_ImagesAreIndependent()
    {
        // Arrange: a frame with a position-dependent picture, and two crops of it
        var frame = CameraImage.Decode(SyntheticFrames.ToPng(SyntheticFrames.PositionGradient(64, 48)));
        var first = frame.Crop(new CropRectangle(8, 4, 20, 10));
        var second = frame.Crop(new CropRectangle(30, 20, 20, 10));
        using var firstBefore = ImagePixels.Read(first);

        // Act: dispose the frame, then read both crops again
        frame.Dispose();
        using var firstAfter = ImagePixels.Read(first);
        using var secondPixels = ImagePixels.Read(second);

        // Assert: the first crop is unchanged, the crops show different parts, and each has its own size
        try
        {
            Assert.Empty(ImagePixels.Differences(firstBefore, firstAfter));
            Assert.Equal((20, 10), (first.Width, first.Height));
            Assert.Equal((20, 10), (second.Width, second.Height));
            Assert.NotEmpty(ImagePixels.Differences(firstAfter, secondPixels));
        }
        finally
        {
            first.Dispose();
            second.Dispose();
        }
    }

    /// <summary>
    ///     Test that an image is saved as a BMP file too, chosen by the extension, and that an extension that is not
    ///     supported is refused without writing a file.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Save_BmpAndUnsupportedExtension_WritesBmpAndRefusesTheOther()
    {
        // Arrange: a decoded frame and a folder
        using var folder = new TempDirectory();
        using var image = CameraImage.Decode(SyntheticFrames.SolidJpeg(64, 48, 100));

        // Act: save as BMP, and try an extension that no codec writes
        image.Save(folder.File("picture.bmp"));
        var refusal = Assert.Throws<ArgumentException>(() => image.Save(folder.File("picture.gif")));

        // Assert: the BMP file reads back as a picture of the same size, and nothing was written for the other
        using var reloaded = CameraImage.Decode(File.ReadAllBytes(folder.File("picture.bmp")));
        Assert.Equal((64, 48), (reloaded.Width, reloaded.Height));
        Assert.Contains(".gif", refusal.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.File("picture.gif")));
    }

    /// <summary>
    ///     Test that a decoded frame is scaled down by a maximum size and by a factor, and never enlarged.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Scale_MaxSizeAndFactor_ShrinkButNeverEnlarge()
    {
        // Arrange: a decoded 640x480 frame
        using var frame = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 480, 100));

        // Act: apply a maximum size, a factor, and a maximum that is larger than the frame
        using var byMax = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(320) }.Apply(frame);
        using var byFactor = new ImageOutputOptions { Scale = ImageScale.FromFactor(0.25) }.Apply(frame);
        using var larger = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(1000) }.Apply(frame);

        // Assert: the aspect ratio is kept, and a picture that is small enough keeps its size
        Assert.Equal((320, 240), (byMax.Image.Width, byMax.Image.Height));
        Assert.Equal((160, 120), (byFactor.Image.Width, byFactor.Image.Height));
        Assert.Equal((640, 480), (larger.Image.Width, larger.Image.Height));
    }

    /// <summary>
    ///     Test that a region selected by pixels, by fractions, and by cells is cut from the decoded frame, and that the
    ///     region of the full frame is reported.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Region_PixelsFractionsAndCells_SelectTheSameArea()
    {
        // Arrange: a decoded 640x480 frame, and the same area (160,160,160,160) named three ways
        using var frame = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 480, 100));
        ImageRegion[] regions =
        [
            ImageRegion.FromPixels(new CropRectangle(160, 160, 160, 160)),
            ImageRegion.FromFractions(0.25, 1.0 / 3.0, 0.25, 1.0 / 3.0),
            ImageRegion.FromCells("C3:D4")
        ];

        // Act: select each region
        var rendered = regions.Select(region => new ImageOutputOptions { Region = region }.Apply(frame)).ToList();

        // Assert: every picture is 160x160 and reports the same full-frame area and frame size
        try
        {
            Assert.All(rendered, picture => Assert.Equal((160, 160), (picture.Image.Width, picture.Image.Height)));
            Assert.All(rendered, picture => Assert.Equal(new CropRectangle(160, 160, 160, 160), picture.Region));
            Assert.All(rendered, picture => Assert.Equal((640, 480), (picture.SourceWidth, picture.SourceHeight)));
        }
        finally
        {
            rendered.ForEach(picture => picture.Dispose());
        }
    }

    /// <summary>
    ///     Test that a grid over the full frame is drawn after the region and the scale, and that the result can be saved.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Grid_RegionScaleAndOverlay_ProducesSavedPicture()
    {
        // Arrange: a decoded frame, the cells C3:D4 at a maximum size of 100 with the grid, and a folder
        using var folder = new TempDirectory();
        using var frame = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 480, 128));
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("C3:D4"),
            Scale = ImageScale.FromMaxSize(100),
            ShowGrid = true
        };

        // Act: apply the options, save the picture, and load the file
        using var rendered = options.Apply(frame);
        rendered.Image.Save(folder.File("focus.png"));
        using var saved = PngCodec.Load(folder.File("focus.png"));
        using var plain = new ImageOutputOptions { Region = options.Region, Scale = options.Scale }.Apply(frame);
        using var plainPixels = ImagePixels.Read(plain.Image);

        // Assert: the file holds the scaled region and the region is reported
        Assert.Equal((100, 100), (saved.Width, saved.Height));
        Assert.Equal(new CropRectangle(160, 160, 160, 160), rendered.Region);

        // Assert: the grid was drawn after the scale, on the picture at its final size: the only cell boundary inside
        // the region (240 in the frame, 80 into the region) is at 50 in the 100-pixel picture, in both directions, and
        // the border of the picture is untouched
        var differences = ImagePixels.Differences(plainPixels, saved);
        var row = differences.Where(difference => difference.Y == 75).Select(difference => difference.X).ToList();
        var column = differences.Where(difference => difference.X == 75).Select(difference => difference.Y).ToList();
        Assert.Contains(50, row);
        Assert.All(row, x => Assert.InRange(x, 47, 52));
        Assert.Contains(50, column);
        Assert.All(column, y => Assert.InRange(y, 47, 52));
        Assert.DoesNotContain(differences, difference => difference.X is 0 or 99 || difference.Y is 0 or 99);

        // Assert: every cell of the region has its full-frame label: C3, D3, C4, and D4 each change pixels near the
        // top-left of the cell's visible part, so four labels are drawn
        Assert.Contains(differences, difference => difference.X is >= 4 and < 20 && difference.Y is >= 4 and < 20);
        Assert.Contains(differences, difference => difference.X is >= 54 and < 70 && difference.Y is >= 4 and < 20);
        Assert.Contains(differences, difference => difference.X is >= 4 and < 20 && difference.Y is >= 54 and < 70);
        Assert.Contains(differences, difference => difference.X is >= 54 and < 70 && difference.Y is >= 54 and < 70);
    }

    /// <summary>
    ///     Test that the brightness of a decoded frame, the picture of the output pipeline, and the verdict agree: a black
    ///     frame is very dark with and without the grid, a lit one is not.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Brightness_DarkAndLitFrames_AreToldApartWithAndWithoutGrid()
    {
        // Arrange: a nearly black and a lit frame, and options that scale with and without the grid
        using var dark = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 480, 6));
        using var lit = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 480, 180));
        var plain = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(320) };
        var gridded = plain with { ShowGrid = true };

        // Act: render both frames both ways
        using var darkPlain = plain.Apply(dark);
        using var darkGrid = gridded.Apply(dark);
        using var litPlain = plain.Apply(lit);
        using var litGrid = gridded.Apply(lit);

        // Assert: the dark frame is very dark either way, and the lit one is not
        Assert.True(CameraImage.IsDark(darkPlain.MeanBrightness));
        Assert.True(CameraImage.IsDark(darkGrid.MeanBrightness));
        Assert.False(CameraImage.IsDark(litPlain.MeanBrightness));
        Assert.False(CameraImage.IsDark(litGrid.MeanBrightness));
        Assert.Equal(darkPlain.MeanBrightness, dark.MeasureBrightness(), 2);
    }

    /// <summary>
    ///     Test that frames of different sizes are composed into one labeled picture that can be saved and decoded
    ///     again, with the brightness of the pictures and not of their labels.
    /// </summary>
    [Fact]
    public void ImagingSubsystem_Montage_FramesOfDifferentSizes_AreComposedSavedAndDecoded()
    {
        // Arrange: a dark and a lit frame of different sizes, decoded as the camera frames are
        using var dark = CameraImage.Decode(SyntheticFrames.SolidJpeg(640, 360, 6));
        using var lit = CameraImage.Decode(SyntheticFrames.SolidJpeg(320, 240, 200));
        using var folder = new TempDirectory();
        var path = folder.File("montage.png");

        // Act: compose with a maximum size, save, and decode again
        using var montage = ImageMontage.Compose(
            [new MontageTile("0: Dark", dark), new MontageTile("1: Lit", lit)],
            ImageScale.FromMaxSize(400),
            out var brightness);
        montage.Save(path);
        using var decoded = CameraImage.Decode(File.ReadAllBytes(path));

        // Assert: the picture has the scale's longest side, survives the file, and its brightness is between both frames
        Assert.Equal(400, Math.Max(decoded.Width, decoded.Height));
        Assert.Equal((montage.Width, montage.Height), (decoded.Width, decoded.Height));
        Assert.InRange(brightness, 0.05, 0.8);
    }
}
