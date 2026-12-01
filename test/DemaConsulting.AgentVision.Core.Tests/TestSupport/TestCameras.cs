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
using DemaConsulting.CanvasNet.Canvas;

namespace DemaConsulting.AgentVision.Core.Tests.TestSupport;

/// <summary>
///     Ready-made cameras, sources, and sessions for the capture tests.
/// </summary>
internal static class TestCameras
{
    /// <summary>
    ///     The width of the frames of the test cameras, in pixels.
    /// </summary>
    public const int FrameWidth = 64;

    /// <summary>
    ///     The height of the frames of the test cameras, in pixels.
    /// </summary>
    public const int FrameHeight = 48;

    /// <summary>
    ///     Creates a camera whose only format is a 64x48 JPEG at 30 frames per second.
    /// </summary>
    /// <param name="id">The identifier of the camera.</param>
    /// <param name="name">The name of the camera.</param>
    /// <returns>The camera.</returns>
    public static CameraInfo Camera(string id = "Fake:0", string name = "Fake Camera") =>
        new(id, name, name + " (Fake)", "Fake", [new CameraFormat(FrameWidth, FrameHeight, "JPEG", 30)]);

    /// <summary>
    ///     Creates a fake source with one camera that does not stream by itself; the test emits frames.
    /// </summary>
    /// <returns>The source.</returns>
    public static FakeCameraSource Source() => new([Camera()]);

    /// <summary>
    ///     Creates a fake source with one camera that streams bright 64x48 JPEG frames by itself.
    /// </summary>
    /// <param name="level">The gray level of the frames.</param>
    /// <returns>The source.</returns>
    public static FakeCameraSource StreamingSource(byte level = 200)
    {
        // The frame is made once; every frame of the stream is a copy, because a source never reuses an array
        var jpeg = SyntheticFrames.SolidJpeg(FrameWidth, FrameHeight, level);
        return new FakeCameraSource([Camera()])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates a fake source with two cameras, "Fake:a" (Alpha) and "Fake:b" (Beta), that stream bright 64x48 JPEG
    ///     frames by themselves once opened.
    /// </summary>
    /// <param name="level">The gray level of the frames.</param>
    /// <returns>The source.</returns>
    public static FakeCameraSource TwoCameraStreamingSource(byte level = 200)
    {
        var jpeg = SyntheticFrames.SolidJpeg(FrameWidth, FrameHeight, level);
        return new FakeCameraSource([Camera("Fake:a", "Alpha"), Camera("Fake:b", "Beta")])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates a fake source with one physical camera that two backends report (Media Foundation and DirectShow, the
    ///     same name, so the camera is listed once through Media Foundation, with DirectShow as its alternative) and that
    ///     streams bright 64x48 JPEG frames by itself.
    /// </summary>
    /// <returns>The source.</returns>
    public static FakeCameraSource TwoBackendStreamingSource()
    {
        var jpeg = SyntheticFrames.SolidJpeg(FrameWidth, FrameHeight, 200);
        CameraFormat[] formats = [new(FrameWidth, FrameHeight, "JPEG", 30)];
        return new FakeCameraSource(
        [
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates a fake source with one camera that offers a 64x48 and a 32x24 JPEG format at 30 frames per second and
    ///     streams bright 64x48 JPEG frames by itself.
    /// </summary>
    /// <returns>The source; a camera opened without a request streams in the larger format.</returns>
    public static FakeCameraSource TwoFormatStreamingSource()
    {
        var camera = new CameraInfo(
            "Fake:0",
            "Two Formats",
            "Two Formats",
            "Fake",
            [new CameraFormat(FrameWidth, FrameHeight, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 30)]);
        var jpeg = SyntheticFrames.SolidJpeg(FrameWidth, FrameHeight, 200);
        return new FakeCameraSource([camera])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates a fake source with one camera that streams a deterministic gradient picture of a given size by
    ///     itself, so that the pixels of every region differ from each other (the colors never repeat, see
    ///     <see cref="SyntheticFrames.PositionGradient"/>).
    /// </summary>
    /// <param name="width">The width of the frames in pixels.</param>
    /// <param name="height">The height of the frames in pixels.</param>
    /// <returns>The source; the camera announces exactly this size as its only format.</returns>
    public static FakeCameraSource GradientStreamingSource(int width = 320, int height = 240)
    {
        var camera = new CameraInfo(
            "Fake:0",
            "Gradient Camera",
            "Gradient Camera",
            "Fake",
            [new CameraFormat(width, height, "JPEG", 30)]);
        var jpeg = SyntheticFrames.ToJpeg(SyntheticFrames.PositionGradient(width, height));
        return new FakeCameraSource([camera])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates a fake source with one camera that streams 64x48 JPEG frames whose left half is black and whose right
    ///     half is white, so that a region of the frame is dark or bright depending on the half that it shows.
    /// </summary>
    /// <returns>The source; the camera announces the 64x48 size.</returns>
    public static FakeCameraSource HalfDarkStreamingSource()
    {
        using var surface = new Surface(FrameWidth, FrameHeight);
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                var level = (byte)(x < FrameWidth / 2 ? 0 : 255);
                surface[x, y] = new Rgba32(level, level, level, 255);
            }
        }

        var jpeg = SyntheticFrames.ToJpeg(surface);
        return new FakeCameraSource([Camera()])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Creates output options that keep a pixel region and change nothing else.
    /// </summary>
    /// <param name="area">The region in pixels of the full frame.</param>
    /// <returns>The options.</returns>
    public static ImageOutputOptions CropOutput(CropRectangle area) =>
        new() { Region = ImageRegion.FromPixels(area) };

    /// <summary>
    ///     Options without warm-up and with short waits, so that tests are fast.
    /// </summary>
    /// <returns>The options.</returns>
    public static CameraOpenOptions QuickOptions() =>
        new() { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    ///     Opens the first camera of a source with quick options.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="options">The options; quick options when null.</param>
    /// <param name="timeProvider">The clock of the session; the system clock when null.</param>
    /// <returns>The session; the caller disposes it.</returns>
    public static CameraSession Open(FakeCameraSource source, CameraOpenOptions? options = null, TimeProvider? timeProvider = null) =>
        new CameraOpener(source, timeProvider ?? TimeProvider.System).Open("0", options ?? QuickOptions());
}
