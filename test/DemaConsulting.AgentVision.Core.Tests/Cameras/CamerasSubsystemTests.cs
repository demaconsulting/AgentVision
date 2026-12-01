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
using FlashCap;
using FlashCap.Utilities;

namespace DemaConsulting.AgentVision.Core.Tests.Cameras;

/// <summary>
///     Subsystem tests for the Cameras subsystem: the camera enumerator working with the FlashCap camera
///     source and with a custom source.
/// </summary>
public class CamerasSubsystemTests
{
    /// <summary>
    ///     Test that FlashCap descriptors pass through the source and the enumerator to an ordered list.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_Enumeration_FlashCapDescriptorThroughEnumerator_ReportsOrderedCameras()
    {
        // Arrange: descriptors in an unordered sequence, one characteristic of which FlashCap cannot capture
        var source = new FlashCapCameraSource(() =>
        [
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.V4L2,
                "/dev/video2",
                "Side Camera",
                "Side Camera",
                new VideoCharacteristics(PixelFormats.YUYV, 640, 480, new Fraction(30, 1))),
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.DirectShow,
                "path-a",
                "Desk Camera",
                "Desk Camera (DirectShow)",
                new VideoCharacteristics(PixelFormats.YUYV, 640, 480, new Fraction(30, 1)),
                new VideoCharacteristics(PixelFormats.Unknown, 3840, 2160, new Fraction(30, 1)),
                new VideoCharacteristics(PixelFormats.JPEG, 1920, 1080, new Fraction(30, 1)))
        ]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the name order, the identifiers, the names, and the format order and exclusion all apply
        Assert.Equal(["DirectShow:path-a", "V4L2:/dev/video2"], cameras.Select(camera => camera.Id));
        Assert.Equal(["Desk Camera", "Side Camera"], cameras.Select(camera => camera.Name));
        Assert.Equal(["Desk Camera (DirectShow)", "Side Camera"], cameras.Select(camera => camera.Description));
        Assert.Equal(["DirectShow", "V4L2"], cameras.Select(camera => camera.Backend));
        Assert.Equal(
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 30)],
            cameras[0].Formats);
    }

    /// <summary>
    ///     Test that the FlashCap descriptors of one device that two backends report become one preferred camera,
    ///     while the legacy backend entry is hidden, through the real FlashCap translation.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_Grouping_FlashCapDescriptorsOfOneDevice_ReportOnePreferredCamera()
    {
        // Arrange: FlashCap descriptors of one webcam for DirectShow, Media Foundation, and Video for Windows, in the
        // identity form that the backends really use
        var characteristics = new VideoCharacteristics(PixelFormats.JPEG, 1280, 720, new Fraction(30, 1));
        var source = new FlashCapCameraSource(() =>
        [
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.VideoForWindows,
                "0",
                "Default",
                "Default",
                characteristics),
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.DirectShow,
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
                "Integrated Webcam",
                "Integrated Webcam",
                characteristics),
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.MediaFoundation,
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global",
                "Integrated Webcam",
                "Integrated Webcam",
                characteristics)
        ]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate the cameras, and list the backend entries
        var cameras = enumerator.Enumerate();
        var entries = enumerator.EnumerateBackends();

        // Assert: one camera of the Media Foundation backend with the DirectShow entry as its alternative, and three
        // raw entries
        var camera = Assert.Single(cameras);
        Assert.Equal("MediaFoundation", camera.Backend);
        Assert.Equal("DirectShow", Assert.Single(camera.Alternatives).Backend);
        Assert.Equal(3, entries.Count);
    }

    /// <summary>
    ///     Test that the camera that the FlashCap translation reports for one device reads as one line with its
    ///     backends, and that its formats read as one line each.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_ReadableText_FlashCapDescriptorsOfOneDevice_DescribeCameraAndFormats()
    {
        // Arrange: FlashCap descriptors of one webcam for DirectShow and Media Foundation; the first one offers a JPEG
        // format at 30 frames per second
        var characteristics = new VideoCharacteristics(PixelFormats.JPEG, 1280, 720, new Fraction(30, 1));
        var source = new FlashCapCameraSource(() =>
        [
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.DirectShow,
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
                "Integrated Webcam",
                "Integrated Webcam",
                characteristics),
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.MediaFoundation,
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global",
                "Integrated Webcam",
                "Integrated Webcam",
                characteristics)
        ]);

        // Act: enumerate the cameras and describe the camera and its format
        var camera = Assert.Single(new CameraEnumerator(source).Enumerate());

        // Assert: the preferred backend leads, and the format reads as size, pixel format, and rate
        Assert.Equal("Integrated Webcam (MediaFoundation + DirectShow, 1 format)", camera.ToString());
        Assert.Equal("1280x720 JPEG 30 fps", Assert.Single(camera.Formats).ToString());
    }

    /// <summary>
    ///     Test that FlashCap finding no device gives an empty list through the enumerator.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_Enumeration_FlashCapReportsNone_ReturnsEmptyList()
    {
        // Arrange: a FlashCap source that finds no descriptor
        var enumerator = new CameraEnumerator(new FlashCapCameraSource(() => []));

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the list is empty, and that is not an error
        Assert.Empty(cameras);
    }

    /// <summary>
    ///     Test that a custom source is used instead of FlashCap.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_Enumeration_CustomSource_IsUsedInsteadOfFlashCap()
    {
        // Arrange: a custom source with a camera that FlashCap could never report
        var source = new FakeCameraSource(
        [
            new CameraInfo("Custom:1", "Custom Camera", "Custom Camera", "Custom", [new CameraFormat(320, 240, "RGB24", 10)])
        ]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: exactly the custom camera is reported, and the custom source was asked once
        Assert.Equal("Custom:1", Assert.Single(cameras).Id);
        Assert.Equal(1, source.CallCount);
    }

    /// <summary>
    ///     Test that a camera of the FlashCap source can be opened, streams its frames to the callback, and stops
    ///     when the handle is disposed.
    /// </summary>
    [Fact]
    public async Task CamerasSubsystem_Streaming_FlashCapFakeDescriptor_DeliversStartAndStop()
    {
        // Arrange: a FlashCap source whose descriptor yields a fake FlashCap device, and the camera as the enumerator lists it
        var fake = new FakeFlashCapDevice("/dev/video0", "Desk Camera");
        var source = new FlashCapCameraSource(() =>
        [
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.V4L2,
                "/dev/video0",
                "Desk Camera",
                "Desk Camera",
                new VideoCharacteristics(PixelFormats.JPEG, 64, 48, new Fraction(30, 1)))
            {
                OpenDevice = () => fake
            }
        ]);
        var camera = new CameraEnumerator(source).Enumerate()[0];
        var delivered = new TaskCompletionSource<EncodedFrame>(TaskCreationOptions.RunContinuationsAsynchronously);

        // Act: open the camera, let it deliver a frame, and close it
        var handle = source.Open(camera, camera.Formats[0], frame => delivered.TrySetResult(frame), _ => { });
        fake.InjectJpeg(SyntheticFrames.SolidJpeg(64, 48, 90), 3);
        var frame = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        handle.Dispose();

        // Assert: the device was started, the frame arrived as a picture of the right size, and the device was stopped
        using var image = CameraImage.Decode(frame.Data);
        Assert.Equal((64, 48), (image.Width, image.Height));
        Assert.Equal(1, fake.StartCount);
        Assert.Equal(1, fake.StopCount);
        Assert.Equal(1, fake.DisposeCount);
    }

    /// <summary>
    ///     Test that a camera that cannot be opened is reported with an open exception that names the camera, and that
    ///     nothing stays open.
    /// </summary>
    [Fact]
    public void CamerasSubsystem_Streaming_FlashCapDeviceFailsToOpen_ThrowsCameraOpenException()
    {
        // Arrange: a FlashCap source whose device is held by another application
        var source = new FlashCapCameraSource(() =>
        [
            new FakeCaptureDeviceDescriptor(
                DeviceTypes.V4L2,
                "/dev/video0",
                "Desk Camera",
                "Desk Camera",
                new VideoCharacteristics(PixelFormats.JPEG, 64, 48, new Fraction(30, 1)))
            {
                OpenDevice = () => throw new IOException("device busy")
            }
        ]);
        var camera = new CameraEnumerator(source).Enumerate()[0];

        // Act / Assert: the failure is the library's open exception, with the camera and the cause in the message
        var exception = Assert.Throws<CameraOpenException>(
            () => source.Open(camera, camera.Formats[0], _ => { }, _ => { }));
        Assert.Contains("'Desk Camera'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("device busy", exception.Message, StringComparison.Ordinal);
    }
}
