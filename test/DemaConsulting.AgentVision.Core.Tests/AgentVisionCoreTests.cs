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

using System.IO.Pipes;
using System.Reflection;
using System.Runtime.Versioning;
using System.Xml.Linq;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests;

/// <summary>
///     System-level tests for the AgentVisionCore library.
/// </summary>
/// <remarks>
///     The package-level tests load the compiled assembly by name and verify the properties that
///     every release of the library must retain: its identity, its metadata, its target framework,
///     and its independence from the tool.
/// </remarks>
public class AgentVisionCoreTests
{
    /// <summary>
    ///     The simple name of the AgentVisionCore library assembly, which is also its NuGet package ID.
    /// </summary>
    private const string LibraryAssemblyName = "DemaConsulting.AgentVision.Core";

    /// <summary>
    ///     The namespace of the natural entry point of the library, which must declare the most public types.
    /// </summary>
    private const string CaptureNamespace = "DemaConsulting.AgentVision.Core.Capture";

    /// <summary>
    ///     The namespaces of the public API: Cameras, Capture, Imaging, Daemon, and Daemon.Protocol.
    /// </summary>
    private static readonly string[] ExpectedNamespaces =
    [
        "DemaConsulting.AgentVision.Core.Cameras",
        CaptureNamespace,
        "DemaConsulting.AgentVision.Core.Imaging",
        "DemaConsulting.AgentVision.Core.Daemon",
        "DemaConsulting.AgentVision.Core.Daemon.Protocol"
    ];

    /// <summary>
    ///     Loads the AgentVisionCore library assembly by name.
    /// </summary>
    /// <returns>The loaded AgentVisionCore library assembly.</returns>
    private static Assembly LoadLibrary() => Assembly.Load(new AssemblyName(LibraryAssemblyName));

    /// <summary>
    ///     Test that the library assembly loads and carries the NuGet package name.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_HasPackageName()
    {
        // Arrange: no setup required; the library is referenced by this test project

        // Act: load the library assembly by its package name
        var assembly = LoadLibrary();

        // Assert: the loaded assembly carries the package name
        Assert.Equal(LibraryAssemblyName, assembly.GetName().Name);
    }

    /// <summary>
    ///     Test that the library assembly carries the package product and company metadata.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_HasPackageMetadata()
    {
        // Arrange: load the library assembly
        var assembly = LoadLibrary();

        // Act: read the product and company metadata attributes
        var product = assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product;
        var company = assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company;

        // Assert: the metadata identifies the package and its publisher
        Assert.Multiple(
            () => Assert.Equal(LibraryAssemblyName, product),
            () => Assert.Equal("DEMA Consulting", company));
    }

    /// <summary>
    ///     Test that the library assembly loaded by the test run targets the runtime the test runs on,
    ///     so each target framework run proves the library build for that runtime.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_TargetsRunningRuntime()
    {
        // Arrange: load the library assembly
        var assembly = LoadLibrary();

        // Act: read the target framework the assembly was compiled for
        var framework = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

        // Assert: the assembly targets the major .NET version the test is running on
        Assert.Equal($".NETCoreApp,Version=v{Environment.Version.Major}.0", framework);
    }

    /// <summary>
    ///     Test that the library assembly does not reference the AgentVision tool.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_DoesNotReferenceTool()
    {
        // Arrange: load the library assembly
        var assembly = LoadLibrary();

        // Act: list the names of every assembly the library references
        var references = assembly.GetReferencedAssemblies().Select(reference => reference.Name);

        // Assert: the library never depends on the tool, keeping the tool a thin front-end
        Assert.DoesNotContain("DemaConsulting.AgentVision.Tool", references);
    }

    /// <summary>
    ///     Test that an application can enumerate the cameras of its own source through the public API.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Cameras_CustomSource_Enumerated_ReportsCameras()
    {
        // Arrange: a custom source with one camera, and an enumerator that uses it
        var source = new FakeCameraSource(
        [
            new CameraInfo(
                "Custom:1",
                "Custom Camera",
                "Custom Camera (custom)",
                "Custom",
                [new CameraFormat(1280, 720, "NV12", 30), new CameraFormat(640, 480, "YUYV", 15)])
        ]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the identifier, name, and every format with its size, pixel format, and frame rate are reported
        var camera = Assert.Single(cameras);
        Assert.Equal("Custom:1", camera.Id);
        Assert.Equal("Custom Camera", camera.Name);
        Assert.Equal(
            [new CameraFormat(1280, 720, "NV12", 30), new CameraFormat(640, 480, "YUYV", 15)],
            camera.Formats);
    }

    /// <summary>
    ///     Test that a source without cameras gives an empty list and not an error.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Cameras_NoneAttached_ReturnsEmptyList()
    {
        // Arrange: an enumerator whose source has no camera
        var enumerator = new CameraEnumerator(new FakeCameraSource([]));

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the list is empty, which is a valid answer and not an error
        Assert.NotNull(cameras);
        Assert.Empty(cameras);
    }

    /// <summary>
    ///     Test that a camera that several backends report is one camera that the index, the name, and the identifier of
    ///     a backend entry all select, and that opens through the preferred backend.
    /// </summary>
    [Fact]
    public void AgentVisionCore_PhysicalCameras_FakeBackendEntries_OneCameraSelectableByIndexNameAndId()
    {
        // Arrange: a streaming source that reports one webcam through DirectShow and Media Foundation, and a legacy
        // Video for Windows entry that cannot be opened
        const string directShowId = @"DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global";
        const string mediaFoundationId = @"MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global";
        var jpeg = SyntheticFrames.SolidJpeg(TestCameras.FrameWidth, TestCameras.FrameHeight, 200);
        CameraFormat[] formats = [new(TestCameras.FrameWidth, TestCameras.FrameHeight, "JPEG", 30)];
        var source = new FakeCameraSource(
        [
            new CameraInfo("VideoForWindows:0", "Default", "Default", "VideoForWindows", formats),
            new CameraInfo(directShowId, "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new CameraInfo(mediaFoundationId, "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
        var enumerator = new CameraEnumerator(source);
        var opener = new CameraOpener(source);

        // Act: list the cameras, find the camera three ways and by the other backend's identifier, and open it by index
        // and by name
        var cameras = enumerator.Enumerate();
        var byIndex = enumerator.Find(0);
        var byName = enumerator.Find("desk webcam");
        var byId = enumerator.Find(mediaFoundationId);
        var byOtherId = enumerator.Find(directShowId);
        using var openedByIndex = opener.Open("0", TestCameras.QuickOptions());
        using var openedByName = opener.Open("Desk Webcam", TestCameras.QuickOptions());

        // Assert: one camera is listed, the three selectors find it, the other identifier finds that entry alone, and
        // both ways of opening use the preferred backend
        var camera = Assert.Single(cameras);
        Assert.Equal(mediaFoundationId, camera.Id);
        Assert.Equal(camera.Id, byIndex.Id);
        Assert.Equal(camera.Id, byName.Id);
        Assert.Equal(camera.Id, byId.Id);
        Assert.Equal(directShowId, byOtherId.Id);
        Assert.Empty(byOtherId.Alternatives);
        Assert.Equal(mediaFoundationId, openedByIndex.Camera.Id);
        Assert.Equal(mediaFoundationId, openedByName.Camera.Id);
    }

    /// <summary>
    ///     Test that a camera whose preferred backend fails to open is still snapped, through the other backend, and
    ///     that the identifier of the failing backend is refused as it is.
    /// </summary>
    [Fact]
    public void AgentVisionCore_PhysicalCameras_FakeBackendEntries_FirstBackendFails_SnapsThroughTheOther()
    {
        // Arrange: one webcam that Media Foundation and DirectShow report; Media Foundation fails to open
        using var folder = new TempDirectory();
        var source = TestCameras.TwoBackendStreamingSource();
        source.OpeningHook = camera =>
        {
            if (camera.Backend == "MediaFoundation")
            {
                throw new CameraOpenException("Media Foundation says no.");
            }
        };
        var snapper = new CameraSnapper(source);

        // Act: snap the camera by index, and snap it again through the identifier of the failing backend
        var result = snapper.Snap(new SnapRequest("0", folder.File("desk.png")) { Options = TestCameras.QuickOptions() });
        var exact = Assert.Throws<CameraOpenException>(
            () => snapper.Snap(new SnapRequest("MediaFoundation:desk", folder.File("exact.png")) { Options = TestCameras.QuickOptions() }));

        // Assert: the picture came through DirectShow; the exact request failed with the backend's own reason
        Assert.True(File.Exists(folder.File("desk.png")));
        Assert.Equal("DirectShow:desk", result.Frames[0].Camera.Id);
        Assert.Contains("Media Foundation says no", exact.Message);
        Assert.False(File.Exists(folder.File("exact.png")));
    }

    /// <summary>
    ///     Test that a camera that several backends report reads as one line with its name, its backends, and its
    ///     formats, and that each format reads as one line.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Cameras_FakeBackendEntries_ReadableText_DescribesCameraAndFormats()
    {
        // Arrange: a source that reports one webcam through DirectShow and Media Foundation, with the formats of
        // the backend that is preferred
        CameraFormat[] formats = [new(1920, 1080, "JPEG", 30), new(640, 480, "YUYV", 15)];
        var source = new FakeCameraSource(
        [
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", [formats[0]]),
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ]);

        // Act: list the cameras and describe the camera and its formats
        var camera = Assert.Single(new CameraEnumerator(source).Enumerate());

        // Assert: the preferred backend leads, the other follows, and the count is the one of the preferred entry
        Assert.Equal("Desk Webcam (MediaFoundation + DirectShow, 2 formats)", camera.ToString());
        Assert.Equal(["1920x1080 JPEG 30 fps", "640x480 YUYV 15 fps"], camera.Formats.Select(format => format.ToString()));
    }

    /// <summary>
    ///     Test that the default enumerator, which asks the real FlashCap of this machine, completes with
    ///     or without a camera.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Cameras_DefaultSource_Enumerated_DoesNotThrow()
    {
        // Arrange: the default enumerator; the result depends on the machine's cameras
        var enumerator = new CameraEnumerator();

        // Act: enumerate the cameras
        var exception = Record.Exception(() => enumerator.Enumerate());

        // Assert: enumeration completed; a machine without a camera gives an empty list, not a failure
        Assert.Null(exception);
    }

    /// <summary>
    ///     The longest a test waits for something that should happen at once.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that a hot camera hands out its latest frame at once, repeatedly, and that the frame decodes.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_Snapshot_ReturnsLatestFrameImmediately()
    {
        // Arrange: an open camera that has delivered a dark and then a bright frame
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 10, 1));
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 240, 2));

        // Act: take several snapshots, and decode the last
        var first = session.Snapshot();
        var second = session.Snapshot();
        using var image = second.ToImage();

        // Assert: both snapshots are the newest frame, which decodes to the picture that the camera delivered
        Assert.Equal((2, 2), (first.Sequence, second.Sequence));
        Assert.Equal((64, 48), (image.Width, image.Height));
    }

    /// <summary>
    ///     Test that an index, an identifier, and a name each open the same camera.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_OpenByIndexIdAndName_OpensSameCamera()
    {
        // Arrange: a source with two cameras
        var source = new FakeCameraSource([TestCameras.Camera("Fake:a", "Alpha"), TestCameras.Camera("Fake:b", "Beta")]);
        var opener = new CameraOpener(source);

        // Act: open Beta by index, by identifier, and by name
        using var byIndex = opener.Open("1", TestCameras.QuickOptions());
        using var byId = opener.Open("Fake:b", TestCameras.QuickOptions());
        using var byName = opener.Open("BETA", TestCameras.QuickOptions());

        // Assert: all three sessions belong to Beta
        Assert.All(new[] { byIndex, byId, byName }, session => Assert.Equal("Fake:b", session.Camera.Id));
    }

    /// <summary>
    ///     Test that a requested size and frame rate are opened when the camera offers them.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_RequestedFormat_IsOpened()
    {
        // Arrange: a camera with three sizes and rates
        var source = new FakeCameraSource(
        [
            new CameraInfo(
                "Fake:0",
                "Cam",
                "Cam",
                "Fake",
                [
                    new CameraFormat(1920, 1080, "JPEG", 30),
                    new CameraFormat(1280, 720, "JPEG", 60),
                    new CameraFormat(640, 480, "JPEG", 30)
                ])
        ]);

        // Act: open with a request for 1280x720 at 60 frames per second
        using var session = new CameraOpener(source).Open(
            "0",
            new CameraOpenOptions { Width = 1280, Height = 720, FramesPerSecond = 60, WarmUp = TimeSpan.Zero });

        // Assert: the camera is opened with that format
        Assert.Equal(new CameraFormat(1280, 720, "JPEG", 60), session.Format);
    }

    /// <summary>
    ///     Test that without a request the highest resolution that is fast enough is opened.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_NoRequest_OpensDefaultFormat()
    {
        // Arrange: a camera that offers 4K, full HD, and VGA
        var source = new FakeCameraSource(
        [
            new CameraInfo(
                "Fake:0",
                "Cam",
                "Cam",
                "Fake",
                [
                    new CameraFormat(3840, 2160, "JPEG", 30),
                    new CameraFormat(1920, 1080, "JPEG", 30),
                    new CameraFormat(640, 480, "JPEG", 30)
                ])
        ]);

        // Act: open without a request
        using var session = new CameraOpener(source).Open("0", new CameraOpenOptions { WarmUp = TimeSpan.Zero });

        // Assert: 4K, the highest resolution that offers at least 15 frames per second
        Assert.Equal(new CameraFormat(3840, 2160, "JPEG", 30), session.Format);
    }

    /// <summary>
    ///     Test that frames that arrive during the warm-up are not served.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_WarmUp_DarkFramesAreNotServed()
    {
        // Arrange: a camera with a 400 ms warm-up on a clock that the test moves, that delivers a dark frame at once
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.FromMilliseconds(400), FirstFrameTimeout = TimeSpan.FromSeconds(10) };
        using var session = new CameraOpener(source, time).Open("0", options);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 5, 1));

        // Act: let the warm-up pass, deliver a bright frame, and take a snapshot
        time.Advance(TimeSpan.FromMilliseconds(400));
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 200, 2));
        var frame = session.Snapshot();

        // Assert: the bright frame is served, never the dark one
        Assert.Equal(2, frame.Sequence);
    }

    /// <summary>
    ///     Test that two cameras stream independently and that closing one leaves the other open.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_TwoFakeCameras_CloseOne_OtherKeepsStreaming()
    {
        // Arrange: two cameras, both open and streaming
        var source = new FakeCameraSource([TestCameras.Camera("Fake:0", "One"), TestCameras.Camera("Fake:1", "Two")]);
        var opener = new CameraOpener(source);
        var one = opener.Open("0", TestCameras.QuickOptions());
        using var two = opener.Open("1", TestCameras.QuickOptions());
        source.Devices[0].Emit(SyntheticFrames.OpaqueFrame(1));
        source.Devices[1].Emit(SyntheticFrames.OpaqueFrame(2));

        // Act: close the first camera and deliver another frame to the second
        one.Dispose();
        source.Devices[1].Emit(SyntheticFrames.OpaqueFrame(3));

        // Assert: the first is closed, and the second still serves its newest frame
        Assert.True(one.IsClosed);
        Assert.Equal(3, two.Snapshot().Sequence);
    }

    /// <summary>
    ///     Test that many threads can snapshot a streaming camera at the same time.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Capture_FakeCamera_ConcurrentSnapshots_AllReturnFrames()
    {
        // Arrange: a camera that streams by itself
        using var session = new CameraOpener(TestCameras.StreamingSource()).Open("0", TestCameras.QuickOptions());
        session.Snapshot();

        // Act: eight threads take 200 snapshots each
        var workers = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(
                () => Enumerable.Range(0, 200).Select(_ => session.Snapshot()).ToList(),
                TestContext.Current.CancellationToken))
            .ToArray();
        var results = await Task.WhenAll(workers).WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: every snapshot returned a frame
        Assert.All(results, frames => Assert.Equal(200, frames.Count));
        Assert.All(results.SelectMany(frames => frames), Assert.NotNull);
    }

    /// <summary>
    ///     Test that closing a camera stops the device and that snapshots of the closed session fail.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_FakeCamera_Dispose_StopsDeviceAndRejectsSnapshot()
    {
        // Arrange: an open camera with a frame
        var source = TestCameras.Source();
        var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));

        // Act: close it
        session.Dispose();

        // Assert: the device is stopped, and snapshots fail
        Assert.True(source.LastDevice.IsDisposed);
        Assert.Throws<ObjectDisposedException>(session.Snapshot);
    }

    /// <summary>
    ///     Test that an unknown camera gives the not-found exception, which lists the cameras that exist.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_UnknownCamera_ThrowsCameraNotFound()
    {
        // Arrange: a source with one camera
        var opener = new CameraOpener(TestCameras.Source());

        // Act / Assert: opening an unknown camera is reported, with the available cameras in the message
        var exception = Assert.Throws<CameraNotFoundException>(() => opener.Open("Missing"));
        Assert.Contains("Fake Camera", exception.Message);
    }

    /// <summary>
    ///     Test that a camera that cannot be opened gives the open exception.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_OpenFails_ThrowsCameraOpen()
    {
        // Arrange: a source whose camera is held by another application
        var source = TestCameras.Source();
        source.OpenFailure = new IOException("held by another application");

        // Act / Assert: opening fails with the open exception, which names the camera and the cause
        var exception = Assert.Throws<CameraOpenException>(() => new CameraOpener(source).Open("0"));
        Assert.Contains("held by another application", exception.Message);
    }

    /// <summary>
    ///     Test that a camera that fails while open gives the disconnected exception.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_DeviceFaults_ThrowsCameraDisconnected()
    {
        // Arrange: an open camera that then fails
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        source.LastDevice.Fault(new IOException("unplugged"));

        // Act / Assert: snapshots fail with the disconnected exception
        Assert.Throws<CameraDisconnectedException>(session.Snapshot);
    }

    /// <summary>
    ///     Test that a camera that delivers no frame gives the timeout exception.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Capture_NoFrame_ThrowsCameraTimeout()
    {
        // Arrange: an open camera that delivers nothing, with a short first-frame timeout
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(100) };
        using var session = new CameraOpener(TestCameras.Source()).Open("0", options);

        // Act / Assert: the first snapshot times out
        Assert.Throws<CameraTimeoutException>(session.Snapshot);
    }

    /// <summary>
    ///     Test that a captured frame can be cropped and saved as PNG and as JPEG.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Imaging_CapturedFrame_CropAndSave_WritesPngAndJpeg()
    {
        // Arrange: a captured frame and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 180, 1));

        // Act: decode the snapshot, crop it, and save the crop in both formats
        using var image = session.Snapshot().ToImage();
        using var cropped = image.Crop(new CropRectangle(10, 10, 20, 16));
        cropped.Save(folder.File("crop.png"));
        cropped.Save(folder.File("crop.jpg"));

        // Assert: both files exist, and the crop has the size of the region
        Assert.Equal((20, 16), (cropped.Width, cropped.Height));
        Assert.True(new FileInfo(folder.File("crop.png")).Length > 0);
        Assert.True(new FileInfo(folder.File("crop.jpg")).Length > 0);
    }

    /// <summary>
    ///     Test that a captured frame can be cut to grid cells, scaled down, given the labeled grid, and saved.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Imaging_CapturedFrame_RegionScaleAndGrid_WritesPicture()
    {
        // Arrange: a captured frame, the glance-then-focus options (cells C3:D4 at a maximum of 100 pixels with the
        // grid), and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(640, 480, 128, 1));
        var options = new ImageOutputOptions
        {
            Region = ImageRegion.FromCells("C3:D4"),
            Scale = ImageScale.FromMaxSize(100),
            ShowGrid = true
        };

        // Act: decode the snapshot, apply the options, and save the picture
        using var image = session.Snapshot().ToImage();
        using var rendered = options.Apply(image);
        rendered.Image.Save(folder.File("focus.png"));

        // Assert: the file exists, the picture is the scaled region, and the full-frame region and size are reported
        Assert.True(new FileInfo(folder.File("focus.png")).Length > 0);
        Assert.Equal((100, 100), (rendered.Image.Width, rendered.Image.Height));
        Assert.Equal(new CropRectangle(160, 160, 160, 160), rendered.Region);
        Assert.Equal((640, 480), (rendered.SourceWidth, rendered.SourceHeight));
    }

    /// <summary>
    ///     Test that a captured frame can be selected by fractions of the frame, saved as a BMP file, and that a file
    ///     name with an unsupported extension is refused.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Imaging_CapturedFrame_FractionRegionAndBmp_WritesPictureAndRefusesOtherExtension()
    {
        // Arrange: a captured 64x48 frame and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var options = new ImageOutputOptions { Region = ImageRegion.FromFractions(0.25, 0.5, 0.5, 0.5) };

        // Act: select the area at 25% across, 50% down, half the width and half the height, and save it as BMP; then
        // try another extension
        using var image = session.Snapshot().ToImage();
        using var rendered = options.Apply(image);
        rendered.Image.Save(folder.File("part.bmp"));
        var refused = Assert.Throws<ArgumentException>(() => rendered.Image.Save(folder.File("part.tiff")));

        // Assert: the region is the fraction of the frame in pixels, the BMP file reads back with its size, and nothing
        // was written for the other extension
        Assert.Equal(new CropRectangle(16, 24, 32, 24), rendered.Region);
        using var reloaded = CameraImage.Decode(File.ReadAllBytes(folder.File("part.bmp")));
        Assert.Equal((32, 24), (reloaded.Width, reloaded.Height));
        Assert.Contains(".tiff", refused.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.File("part.tiff")));
    }

    /// <summary>
    ///     Test that a captured frame is saved in one call, in the format that the extension names, with the options of
    ///     the glance-then-focus flow, and that the call reports what it wrote.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Imaging_CapturedFrame_FrameSave_WritesPictureByExtensionWithOptions()
    {
        // Arrange: a captured 640x480 frame, a folder, and the options of a small overview with the grid
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(640, 480, 128, 1));
        var frame = session.Snapshot();
        var overview = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(160), ShowGrid = true };

        // Act: save the whole frame as a PNG and a BMP, and the overview as a JPEG; then try another extension
        var whole = frame.Save(folder.File("whole.png"));
        frame.Save(folder.File("whole.bmp"));
        var small = frame.Save(folder.File("overview.jpg"), overview);
        var refused = Assert.Throws<ArgumentException>(() => frame.Save(folder.File("whole.tiff")));

        // Assert: the sizes are reported and read back from the files, the overview is smaller, and nothing was
        // written for the other extension
        Assert.Equal((640, 480), (whole.Width, whole.Height));
        Assert.Equal((160, 120), (small.Width, small.Height));
        Assert.Equal(new CropRectangle(0, 0, 640, 480), small.Region);
        using var reloaded = CameraImage.Decode(File.ReadAllBytes(folder.File("overview.jpg")));
        Assert.Equal((160, 120), (reloaded.Width, reloaded.Height));
        using var bitmap = CameraImage.Decode(File.ReadAllBytes(folder.File("whole.bmp")));
        Assert.Equal((640, 480), (bitmap.Width, bitmap.Height));
        Assert.Contains(".tiff", refused.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.File("whole.tiff")));
    }

    /// <summary>
    ///     Test that one call saves several views of one frame, and the camera all composes every camera, in one call and
    ///     through a daemon, with the real image libraries on every platform.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Snap_FakeCameras_SeveralOutputsAndAllCameras_InProcessAndThroughDaemon()
    {
        // Arrange: a daemon with both cameras open, a snapper over the same cameras, and a folder
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());
        daemon.Client.Open("1", TestCameras.QuickOptions());
        var snapper = new CameraSnapper(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        SnapOutput[] Views(string prefix) =>
        [
            new SnapOutput(folder.File(prefix + "-overview.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(32), ShowGrid = true }),
            new SnapOutput(folder.File(prefix + "-detail.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("A1:B2") })
        ];

        // Act: two views of one camera and the picture of all cameras, both ways
        var coldViews = snapper.Snap(new SnapRequest("Alpha", Views("cold")) { Options = TestCameras.QuickOptions() });
        var hotViews = daemon.Client.Snap(new SnapRequest("Alpha", Views("hot")));
        var coldRoom = snapper.Snap(new SnapRequest("all", folder.File("cold-room.png")) { Options = TestCameras.QuickOptions() });
        var hotRoom = daemon.Client.Snap(new SnapRequest("all", folder.File("hot-room.png")));

        // Assert: one frame for the views, the same files both ways, and both cameras labeled in the same picture
        Assert.Single(coldViews.Frames);
        Assert.Single(hotViews.Frames);
        Assert.Equal(
            await File.ReadAllBytesAsync(folder.File("cold-detail.png"), TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(folder.File("hot-detail.png"), TestContext.Current.CancellationToken));
        Assert.Equal(["Alpha", "Beta"], coldRoom.Frames.Select(frame => frame.Camera.Name));
        Assert.Equal(["Alpha", "Beta"], hotRoom.Frames.Select(frame => frame.Camera.Name));
        Assert.Equal((coldRoom.Outputs[0].Width, coldRoom.Outputs[0].Height), (hotRoom.Outputs[0].Width, hotRoom.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that one call opens a camera, saves one cropped picture, and closes the camera, with the
    ///     real image libraries on every platform.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Snap_FakeCamera_SavesCroppedPng()
    {
        // Arrange: a streaming camera, and a request that crops a region and saves a PNG
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var path = folder.File("snap.png");
        var request = new SnapRequest("0", path, TestCameras.CropOutput(new CropRectangle(4, 4, 24, 16)))
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: snap
        var result = new CameraSnapper(source).Snap(request);

        // Assert: the picture was saved with the size of the crop, and the camera was closed
        Assert.Equal((24, 16), (result.Outputs[0].Width, result.Outputs[0].Height));
        Assert.True(File.Exists(path));
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test the product promise of glance, then focus, end to end: a small picture of the whole frame with the grid
    ///     and a picture of the cells of interest, taken both in one call and through a hot camera of the daemon, are
    ///     identical, and the result names the frame and the region.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Snap_FakeCamera_GlanceThenFocus_IdenticalInProcessAndThroughDaemon()
    {
        // Arrange: a daemon with its camera open, a one-shot snapper over the same picture, and the two requests
        await using var daemon = TestDaemon.Start(TestCameras.GradientStreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());
        var snapper = new CameraSnapper(TestCameras.GradientStreamingSource());
        using var folder = new TempDirectory();
        var glance = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(160), ShowGrid = true };
        var focus = new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4"), Scale = ImageScale.FromMaxSize(800), ShowGrid = true };

        // Act: take both pictures both ways
        var oneShot = new[] { glance, focus }
            .Select((output, index) => snapper.Snap(new SnapRequest("0", folder.File($"cold{index}.png"), output)
            {
                Options = TestCameras.QuickOptions()
            }).Outputs[0])
            .ToArray();
        var hot = new[] { glance, focus }
            .Select((output, index) => daemon.Client.Snap(new SnapRequest("0", folder.File($"hot{index}.png"), output)).Outputs[0])
            .ToArray();

        // Assert: the glance is small and shows the whole frame, the focus shows the cells at their own size, and the
        // daemon saved the very same bytes and reported the very same frame and region
        Assert.Equal((160, 120, new CropRectangle(0, 0, 320, 240)), (oneShot[0].Width, oneShot[0].Height, oneShot[0].Region!.Value));
        Assert.Equal((80, 80, new CropRectangle(80, 80, 80, 80)), (oneShot[1].Width, oneShot[1].Height, oneShot[1].Region!.Value));
        for (var index = 0; index < oneShot.Length; index++)
        {
            Assert.Equal((oneShot[index].SourceWidth, oneShot[index].SourceHeight), (hot[index].SourceWidth, hot[index].SourceHeight));
            Assert.Equal(oneShot[index].Region, hot[index].Region);
            Assert.Equal(
                await File.ReadAllBytesAsync(folder.File($"cold{index}.png"), TestContext.Current.CancellationToken),
                await File.ReadAllBytesAsync(folder.File($"hot{index}.png"), TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    ///     Test the product promise of the dark-picture signal: a camera that sees nothing and a lit one are told apart by
    ///     the result of a snap, with the same value in one call and through a hot camera of the daemon, so that a
    ///     front-end can warn about a dark picture whichever way it took it.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Snap_DarkAndLitCamera_BrightnessTellsThemApartInProcessAndThroughDaemon()
    {
        // Arrange: a dark and a lit camera, each in a daemon with its camera open and as a one-shot snapper
        await using var darkDaemon = TestDaemon.Start(TestCameras.StreamingSource(4));
        await using var litDaemon = TestDaemon.Start(TestCameras.StreamingSource(180));
        darkDaemon.Client.Open("0", TestCameras.QuickOptions());
        litDaemon.Client.Open("0", TestCameras.QuickOptions());
        using var folder = new TempDirectory();
        var options = TestCameras.QuickOptions();

        // Act: take a picture of each both ways
        var darkOneShot = new CameraSnapper(TestCameras.StreamingSource(4))
            .Snap(new SnapRequest("0", folder.File("dark-cold.png")) { Options = options });
        var litOneShot = new CameraSnapper(TestCameras.StreamingSource(180))
            .Snap(new SnapRequest("0", folder.File("lit-cold.png")) { Options = options });
        var darkHot = darkDaemon.Client.Snap(new SnapRequest("0", folder.File("dark-hot.png")));
        var litHot = litDaemon.Client.Snap(new SnapRequest("0", folder.File("lit-hot.png")));

        // Assert: only the dark camera is very dark, and the daemon reports what the one-shot snapshot reports
        Assert.True(CameraImage.IsDark(darkOneShot.Outputs[0].MeanBrightness));
        Assert.True(CameraImage.IsDark(darkHot.Outputs[0].MeanBrightness));
        Assert.False(CameraImage.IsDark(litOneShot.Outputs[0].MeanBrightness));
        Assert.False(CameraImage.IsDark(litHot.Outputs[0].MeanBrightness));
        Assert.Equal(darkOneShot.Outputs[0].MeanBrightness, darkHot.Outputs[0].MeanBrightness);
        Assert.Equal(litOneShot.Outputs[0].MeanBrightness, litHot.Outputs[0].MeanBrightness);
    }

    /// <summary>
    ///     Test the product promise of the daemon: after a camera is opened, a snap does not open it again.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Daemon_FakeCamera_HotSnapAfterOpen_ReturnsWithoutReopening()
    {
        // Arrange: a daemon over a streaming camera, with the camera opened through the client
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: snap three times, the last one cropped
        var first = daemon.Client.Snap(new SnapRequest("0", folder.File("1.png")));
        var second = daemon.Client.Snap(new SnapRequest("0", folder.File("2.jpg")));
        var third = daemon.Client.Snap(new SnapRequest("0", folder.File("3.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 16, 16))));

        // Assert: the camera was opened once, no snap had to open it, and the crop was applied
        Assert.Single(daemon.Source.Devices);
        Assert.All(new[] { first, second, third }, result => Assert.False(result.Frames[0].OpenedNow));
        Assert.Equal((64, 48), (first.Outputs[0].Width, first.Outputs[0].Height));
        Assert.Equal((16, 16), (third.Outputs[0].Width, third.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that a snap that asks for another capture format than the one a hot camera streams in still returns the
    ///     picture and tells the caller which format the request would have selected, without opening the camera again.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Daemon_FakeCamera_SnapWithOtherCaptureFormat_SucceedsAndReportsRequestedFormat()
    {
        // Arrange: a daemon over a camera with a large and a small format, opened without a request (the large one)
        await using var daemon = TestDaemon.Start(TestCameras.TwoFormatStreamingSource());
        using var folder = new TempDirectory();
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: snap asking for the small format, then asking for nothing
        var conflicting = daemon.Client.Snap(
            new SnapRequest("0", folder.File("a.png")) { Options = new CameraOpenOptions { Width = 32, Height = 24 } });
        var plain = daemon.Client.Snap(new SnapRequest("0", folder.File("b.png")));

        // Assert: the picture came from the open format, the request's format is reported, the camera was opened once
        Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), conflicting.Frames[0].Camera.Format);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), conflicting.RequestedFormat);
        Assert.True(File.Exists(folder.File("a.png")));
        Assert.Null(plain.RequestedFormat);
        Assert.Single(daemon.Source.Devices);
    }

    /// <summary>
    ///     Test the wire protocol of the daemon as another program would use it: one JSON line out, one JSON line in,
    ///     with a version, and a refusal of another version.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_DaemonProtocol_WireLine_AnswersPingAndRefusesOtherVersion()
    {
        // Arrange: a daemon
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());

        // Act: send hand-written lines
        var ping = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":3,\"cmd\":\"ping\"}");
        var other = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":7,\"cmd\":\"status\"}");

        // Assert: the answers are single JSON lines that carry the version, and the other version is refused
        Assert.StartsWith("{\"v\":3,\"ok\":true,\"ping\":{", ping, StringComparison.Ordinal);
        Assert.Contains("\"processId\":" + Environment.ProcessId, ping, StringComparison.Ordinal);
        Assert.StartsWith("{\"v\":3,\"ok\":false,\"error\":{\"kind\":\"protocolVersion\"", other, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test the operations that the daemon offers its clients, end to end: open a camera, list the open cameras, snap
    ///     it, close it, and open and close all of them again.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_Daemon_FakeCamera_OpenStatusSnapCloseOperations_AllWork()
    {
        // Arrange: a daemon over two cameras and a folder
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();

        // Act: open one camera, list, snap it, close it, then open both and close all
        var opened = daemon.Client.Open("Alpha", TestCameras.QuickOptions());
        var listed = daemon.Client.GetStatus();
        var snapped = daemon.Client.Snap(new SnapRequest("Alpha", folder.File("alpha.png")));
        var closedOne = daemon.Client.Close("Alpha");
        daemon.Client.Open("0", TestCameras.QuickOptions());
        daemon.Client.Open("1", TestCameras.QuickOptions());
        var closedAll = daemon.Client.CloseAll();
        var listedAfter = daemon.Client.GetStatus();

        // Assert: each operation reported what it did, and the pictures and the devices agree
        Assert.False(opened.AlreadyOpen);
        Assert.Equal("Fake:a", Assert.Single(listed.Cameras).Camera.Id);
        Assert.Equal("Fake:a", snapped.Frames[0].Camera.Id);
        Assert.False(snapped.Frames[0].OpenedNow);
        Assert.True(File.Exists(folder.File("alpha.png")));
        Assert.Equal("Fake:a", Assert.Single(closedOne.Closed).Id);
        Assert.Equal(2, closedAll.Closed.Count);
        Assert.Empty(listedAfter.Cameras);
        Assert.All(daemon.Source.Devices, device => Assert.True(device.IsDisposed));
    }

    /// <summary>
    ///     Test the wire protocol across versions: a daemon is recognized by a client of another version that sends ping,
    ///     and is stopped by its shutdown, which closes the cameras and frees the endpoint.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_DaemonProtocol_OtherVersionLines_PingRecognizesAndShutdownStopsDaemon()
    {
        // Arrange: a daemon with an open camera
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        daemon.Client.Open("0", TestCameras.QuickOptions());

        // Act: hand-written lines of another protocol version: ping, a command that needs the version, and shutdown
        var ping = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":7,\"cmd\":\"ping\"}");
        var status = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":7,\"cmd\":\"status\"}");
        var shutdown = await RawPipe.ExchangeAsync(daemon.Endpoint, "{\"v\":7,\"cmd\":\"shutdown\"}");
        var outcome = await daemon.WaitForStopAsync();

        // Assert: ping answers as the daemon with its own version, status is refused, and shutdown stops the daemon
        // after it closed the camera and released the endpoint
        Assert.StartsWith("{\"v\":3,\"ok\":true,\"ping\":{", ping, StringComparison.Ordinal);
        Assert.StartsWith("{\"v\":3,\"ok\":false,\"error\":{\"kind\":\"protocolVersion\"", status, StringComparison.Ordinal);
        Assert.StartsWith("{\"v\":3,\"ok\":true,\"close\":{", shutdown, StringComparison.Ordinal);
        Assert.Equal(DaemonRunOutcome.Stopped, outcome);
        Assert.True(daemon.Source.LastDevice.IsDisposed);
        Assert.False(daemon.Endpoint.IsDaemonLockHeld());
    }

    /// <summary>
    ///     Test that the daemon is reachable only through a per-user pipe that only the current user may use.
    /// </summary>
    [Fact]
    public void AgentVisionCore_DaemonSecurity_EndpointsAndPipeOptions_ArePerUserAndCurrentUserOnly()
    {
        // Arrange / Act: the endpoints of two users, and of the same user with an instance
        var alice = new DaemonEndpoint(userName: "alice");
        var bob = new DaemonEndpoint(userName: "bob");
        var aliceInstance = new DaemonEndpoint("work", userName: "alice");

        // Assert: every user and instance has its own pipe, and both ends of the pipe require the current user
        Assert.Equal(3, new[] { alice.PipeName, bob.PipeName, aliceInstance.PipeName }.Distinct().Count());
        Assert.True(DaemonServer.ServerPipeOptions.HasFlag(PipeOptions.CurrentUserOnly));
        Assert.True(DaemonClient.ClientPipeOptions.HasFlag(PipeOptions.CurrentUserOnly));
    }

    /// <summary>
    ///     Test that many clients are served at the same time and that a bad request does not stop the daemon.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_DaemonConcurrency_ManyClientsAndBadRequest_AllServedAndDaemonSurvives()
    {
        // Arrange: a daemon with two cameras, and 16 snaps that start together
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        using var start = new ManualResetEventSlim(false);
        var snaps = Enumerable.Range(0, 16)
            .Select(index => Task.Factory.StartNew(
                () =>
                {
                    start.Wait(TimeSpan.FromSeconds(30));
                    return daemon.Client.Snap(new SnapRequest(index % 2 == 0 ? "Alpha" : "Beta", folder.File($"{index}.png"))
                    {
                        Options = TestCameras.QuickOptions()
                    });
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default))
            .ToList();

        // Act: release them, then send a request that fails
        start.Set();
        var results = await Task.WhenAll(snaps).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        var failure = Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(new SnapRequest("9", folder.File("x.png"))));
        var stillAnswers = daemon.Client.Ping();

        // Assert: every snap was served, the failure carries its kind, and the daemon still answers
        Assert.Equal(16, results.Length);
        Assert.Equal(DaemonErrorKind.CameraNotFound, failure.Kind);
        Assert.Equal(Environment.ProcessId, stillAnswers.ProcessId);
    }

    /// <summary>
    ///     Test that one daemon runs per endpoint and that the leftovers of a crashed daemon do not block the next one.
    /// </summary>
    [Fact]
    public async Task AgentVisionCore_DaemonStaleEndpoint_SecondDaemonAndLeftovers_OneDaemonAndNextStarts()
    {
        // Arrange: an endpoint with a stale lock file, served by a first daemon
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        await File.WriteAllTextAsync(endpoint.LockFilePath, string.Empty, TestContext.Current.CancellationToken);
        var first = new DaemonServer(TestCameras.StreamingSource(), endpoint);
        using var cancel = new CancellationTokenSource();
        var firstRun = first.RunAsync(cancel.Token);
        var second = new DaemonServer(
            TestCameras.StreamingSource(),
            endpoint,
            new DaemonServerOptions { LockPatience = TimeSpan.FromMilliseconds(50) });

        // Act: start the second daemon while the first lives, stop the first, and start a third
        var secondOutcome = await second.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        var pingFirst = new DaemonClient(endpoint).Ping();
        await cancel.CancelAsync();
        await firstRun.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        var third = new DaemonServer(TestCameras.StreamingSource(), endpoint);
        using var cancelThird = new CancellationTokenSource();
        var thirdRun = third.RunAsync(cancelThird.Token);
        var pingThird = new DaemonClient(endpoint).Ping();
        await cancelThird.CancelAsync();
        var thirdOutcome = await thirdRun.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        // Assert: the second stepped aside, the first answered, and a new daemon started after the first ended
        Assert.Equal(DaemonRunOutcome.AlreadyRunning, secondOutcome);
        Assert.Equal(Environment.ProcessId, pingFirst.ProcessId);
        Assert.Equal(Environment.ProcessId, pingThird.ProcessId);
        Assert.Equal(DaemonRunOutcome.Stopped, thirdOutcome);
    }

    /// <summary>
    ///     Test that no FlashCap type appears in the public API of the library, so a FlashCap upgrade
    ///     cannot break consumers.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_PublicApiExposesNoFlashCapTypes()
    {
        // Arrange / Act: find the types of FlashCap that appear in public signatures of the library
        var leaked = PublicTypesInNamespace("FlashCap");

        // Assert: none are exposed
        Assert.Empty(leaked);
    }

    /// <summary>
    ///     Test that no CanvasNet type appears in the public API of the library, so a CanvasNet upgrade
    ///     cannot break consumers.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_PublicApiExposesNoCanvasNetTypes()
    {
        // Arrange / Act: find the types of CanvasNet that appear in public signatures of the library
        var leaked = PublicTypesInNamespace("DemaConsulting.CanvasNet");

        // Assert: none are exposed
        Assert.Empty(leaked);
    }

    /// <summary>
    ///     Test that the wire plumbing and the implementation helpers are not part of the public API, so a consumer sees
    ///     only what it can use and the protocol can change without breaking anyone.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_PublicApiExposesNoWirePlumbing()
    {
        // Arrange: the library and the names of the types and members that must stay internal
        var assembly = LoadLibrary();
        var exported = assembly.GetExportedTypes().Select(type => type.Name).ToList();
        var plumbing = new[] { "DaemonProtocol", "DaemonRequest", "DaemonResponse", "DaemonError", "DaemonFractionRegion" };

        // Act: look the types up by name and read the visibility of the members
        var plumbingTypes = plumbing.Select(name => assembly.GetType($"{typeof(DaemonClient).Namespace}.{name}")).ToList();
        var publicStatic = BindingFlags.Public | BindingFlags.Static;

        // Assert: the types exist but are not exported, and the helper members are not public
        Assert.All(plumbing, name => Assert.DoesNotContain(name, exported));
        Assert.All(plumbingTypes, type => Assert.NotNull(type));
        Assert.Null(typeof(CameraImage).GetMethod("TryGetFormat", publicStatic));
        Assert.Null(typeof(CameraOpenOptions).GetField("MaxDuration", publicStatic));
        Assert.Null(typeof(ImageGrid).GetMethod("ColumnEdge", BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(ImageGrid).GetMethod("RowEdge", BindingFlags.Public | BindingFlags.Instance));

        // The protocol version is available to consumers through the client
        Assert.NotNull(typeof(DaemonClient).GetField(nameof(DaemonClient.ProtocolVersion), publicStatic));
    }

    /// <summary>
    ///     Test that the Capture namespace declares the most public types and that the public API has exactly the five
    ///     documented namespaces, so that an API reference that starts at the namespace with the most types starts at
    ///     the natural entry point of the library.
    /// </summary>
    [Fact]
    public void AgentVisionCore_Assembly_Loaded_PublicApiCaptureHasTheMostTypes()
    {
        // Arrange / Act: count the exported types of each namespace
        var counts = LoadLibrary().GetExportedTypes()
            .GroupBy(type => type.Namespace)
            .ToDictionary(group => group.Key!, group => group.Count());
        var capture = counts[CaptureNamespace];

        // Assert: these five namespaces, and Capture has more types than each of the others
        Assert.Equal(ExpectedNamespaces.Order(StringComparer.Ordinal), counts.Keys.Order(StringComparer.Ordinal));
        Assert.All(
            counts.Where(pair => pair.Key != CaptureNamespace),
            pair => Assert.True(capture > pair.Value, $"{pair.Key} has {pair.Value} public types, Capture has {capture}."));
    }

    /// <summary>
    ///     Test that every namespace of the public API is documented with a summary, remarks, and an example, because
    ///     the namespace page is the first thing that a consumer reads.
    /// </summary>
    [Fact]
    public void AgentVisionCore_XmlDocs_EveryNamespaceHasSummaryRemarksAndExample()
    {
        // Arrange: the documentation file that the build writes next to the assembly
        var members = LoadDocumentationMembers();

        // Act: find the documentation carrier of every namespace
        var carriers = ExpectedNamespaces.ToDictionary(name => name, name => members.GetValueOrDefault($"T:{name}.NamespaceDoc"));

        // Assert: each carrier exists and has the three parts, each with text, and the example has code
        Assert.All(
            carriers,
            pair =>
            {
                var carrier = pair.Value;
                Assert.NotNull(carrier);
                Assert.False(string.IsNullOrWhiteSpace(carrier.Element("summary")?.Value), $"{pair.Key} has no summary.");
                Assert.False(string.IsNullOrWhiteSpace(carrier.Element("remarks")?.Value), $"{pair.Key} has no remarks.");
                Assert.False(string.IsNullOrWhiteSpace(carrier.Element("example")?.Element("code")?.Value), $"{pair.Key} has no example code.");
            });
    }

    /// <summary>
    ///     Test that every public type that can be constructed documents its constructor, including the records whose
    ///     constructor is implicit unless it is written out, so that the API reference has no undocumented members.
    /// </summary>
    [Fact]
    public void AgentVisionCore_XmlDocs_EveryConstructibleTypeDocumentsItsConstructor()
    {
        // Arrange: the documentation members, and the exported types that have a public or protected constructor
        var members = LoadDocumentationMembers();
        var types = LoadLibrary().GetExportedTypes()
            .Where(type => type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(constructor => constructor.IsPublic || constructor.IsFamily))
            .ToList();

        // Act: find the types whose constructor has no documentation with a summary
        var undocumented = types
            .Where(type =>
            {
                var prefix = $"M:{type.FullName!.Replace('+', '.')}.#ctor";
                return !members.Any(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal)
                                            && !string.IsNullOrWhiteSpace(pair.Value.Element("summary")?.Value));
            })
            .Select(type => type.FullName)
            .ToList();

        // Assert: none, and the check looked at a meaningful number of types
        Assert.Empty(undocumented);
        Assert.True(types.Count > 20, $"Only {types.Count} constructible types were found.");
    }

    /// <summary>
    ///     Test that the documentation of the library does not refer to the command line, because the library is used
    ///     by programs that have none, and a consumer must not be sent to a tool that it does not have.
    /// </summary>
    [Fact]
    public void AgentVisionCore_XmlDocs_DoNotReferenceTheCommandLine()
    {
        // Arrange: the whole text of the documentation file
        var text = File.ReadAllText(LibraryDocumentationPath());

        // Act: look for the command of the tool and the words that describe it
        var found = new[] { "agentvision ", "command line", "command-line", " CLI" }
            .Where(phrase => text.Contains(phrase, StringComparison.Ordinal))
            .ToList();

        // Assert: none appears
        Assert.Empty(found);
    }

    /// <summary>
    ///     Gets the path of the XML documentation file that the build writes next to the library.
    /// </summary>
    /// <returns>The full path of the file.</returns>
    private static string LibraryDocumentationPath()
    {
        // The documentation file has the name of the assembly and lies next to it in the output folder
        var path = Path.ChangeExtension(LoadLibrary().Location, ".xml");
        Assert.True(File.Exists(path), $"The documentation file '{path}' does not exist.");
        return path;
    }

    /// <summary>
    ///     Reads the members of the XML documentation file of the library.
    /// </summary>
    /// <returns>The member elements by their documentation identifier, such as <c>T:Namespace.Type</c>.</returns>
    private static Dictionary<string, XElement> LoadDocumentationMembers() =>
        XDocument.Load(LibraryDocumentationPath())
            .Descendants("member")
            .ToDictionary(member => member.Attribute("name")!.Value, member => member);

    /// <summary>
    ///     Finds the types of a third-party namespace that appear in the public signatures of the library.
    /// </summary>
    /// <param name="namespacePrefix">The namespace prefix of the third-party library.</param>
    /// <returns>The full names of the types that leak into the public API.</returns>
    private static List<string?> PublicTypesInNamespace(string namespacePrefix)
    {
        // Load the library and collect every type used in its public signatures
        var assembly = LoadLibrary();
        var used = new List<Type>();
        foreach (var type in assembly.GetExportedTypes())
        {
            // An interface has no base type
            if (type.BaseType != null)
            {
                used.Add(type.BaseType);
            }

            used.AddRange(type.GetInterfaces());
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                // Non-public members are not part of the API, so only visible signatures count
                switch (member)
                {
                    case PropertyInfo property when property.GetMethod?.IsPublic == true:
                        used.Add(property.PropertyType);
                        break;
                    case MethodBase { IsPublic: true } method:
                        used.AddRange(method.GetParameters().Select(parameter => parameter.ParameterType));
                        if (method is MethodInfo info)
                        {
                            used.Add(info.ReturnType);
                        }

                        break;
                    case FieldInfo { IsPublic: true } field:
                        used.Add(field.FieldType);
                        break;
                }
            }
        }

        // Find any used type, including the type arguments of generic types, that belongs to the namespace
        return used
            .SelectMany(ExpandType)
            .Where(type => type.Namespace?.StartsWith(namespacePrefix, StringComparison.Ordinal) == true)
            .Select(type => type.FullName)
            .ToList();
    }

    /// <summary>
    ///     Expands a type into itself and every type it is built from: element types of arrays and
    ///     references, and the type arguments of generic types.
    /// </summary>
    /// <param name="type">The type to expand.</param>
    /// <returns>The type and the types it is built from.</returns>
    private static IEnumerable<Type> ExpandType(Type type)
    {
        yield return type;

        // Arrays, references, and pointers are built from their element type
        if (type.HasElementType)
        {
            foreach (var inner in ExpandType(type.GetElementType()!))
            {
                yield return inner;
            }
        }

        // Generic types are built from their type arguments
        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                foreach (var inner in ExpandType(argument))
                {
                    yield return inner;
                }
            }
        }
    }
}
