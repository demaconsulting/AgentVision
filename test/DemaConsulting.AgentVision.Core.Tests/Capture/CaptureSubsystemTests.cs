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

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Subsystem tests for the Capture subsystem: the selector, the opener, the session, and the snapper working
///     together with a fake camera source and the Imaging subsystem for the frames they decode.
/// </summary>
public class CaptureSubsystemTests
{
    /// <summary>
    ///     The longest a test waits for something that should happen at once.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that a snapshot returns the newest frame of a hot camera without waiting.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_HotFrame_SnapshotAfterEmit_ReturnsNewestFrame()
    {
        // Arrange: a camera that is open, and two frames delivered after it
        var source = TestCameras.Source();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 40, 1));
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 220, 2));

        // Act: take a snapshot and decode it
        var frame = session.Snapshot();
        using var image = frame.ToImage();

        // Assert: the frame is the newest one
        Assert.Equal(2, frame.Sequence);
        Assert.Equal((64, 48), (image.Width, image.Height));
    }

    /// <summary>
    ///     Test that an index, an identifier, and a name open the same camera.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Selection_IndexIdName_ReachDeviceOfSameCamera()
    {
        // Arrange: a source with two cameras, listed in an order that differs from their position order
        var source = new FakeCameraSource([TestCameras.Camera("Fake:b", "Second"), TestCameras.Camera("Fake:a", "First")]);
        var opener = new CameraOpener(source);

        // Act: open the camera that sorts first in each of the three ways
        using var byIndex = opener.Open("0", TestCameras.QuickOptions());
        using var byId = opener.Open("Fake:a", TestCameras.QuickOptions());
        using var byName = opener.Open("first", TestCameras.QuickOptions());

        // Assert: all three devices belong to the same camera
        Assert.All(source.Devices, device => Assert.Equal("Fake:a", device.Camera.Id));
        Assert.Equal(3, source.Devices.Count);
    }

    /// <summary>
    ///     Test that a name that several cameras of one backend share is refused with guidance, and that no camera is
    ///     opened for it.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Selection_AmbiguousName_RefusedWithGuidanceAndNothingOpened()
    {
        // Arrange: two cameras of one backend with the same name
        var source = new FakeCameraSource(
        [
            TestCameras.Camera("Fake:a", "Twin"),
            TestCameras.Camera("Fake:b", "Twin")
        ]);
        var opener = new CameraOpener(source);

        // Act / Assert: the name is refused and says to use the index or the identifier; nothing was opened
        var exception = Assert.Throws<ArgumentException>(() => opener.Open("Twin", TestCameras.QuickOptions()));
        Assert.Contains("index or the identifier", exception.Message, StringComparison.Ordinal);
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that an index and a name open the preferred backend of a camera that two backends report, and that the
    ///     identifier of the other backend entry opens exactly that backend.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Selection_BackendEntriesOfOneCamera_OpenPreferredOrExactEntry()
    {
        // Arrange: one camera that Media Foundation and DirectShow both report, with the same name
        CameraFormat[] formats = [new(TestCameras.FrameWidth, TestCameras.FrameHeight, "JPEG", 30)];
        var source = new FakeCameraSource(
        [
            new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ]);
        var opener = new CameraOpener(source);

        // Act: open it by index, by name, and by the identifier of the DirectShow entry
        using var byIndex = opener.Open("0", TestCameras.QuickOptions());
        using var byName = opener.Open("desk webcam", TestCameras.QuickOptions());
        using var byDirectShowId = opener.Open("DirectShow:desk", TestCameras.QuickOptions());

        // Assert: the first two use the preferred backend, and the identifier uses exactly the backend it names
        Assert.Equal(
            ["MediaFoundation:desk", "MediaFoundation:desk", "DirectShow:desk"],
            source.Devices.Select(device => device.Camera.Id));
        Assert.Empty(source.Devices[2].Camera.Alternatives);
    }

    /// <summary>
    ///     Test that a requested format and the default are passed to the source.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_FormatSelection_RequestAndDefault_PassChosenFormatToSource()
    {
        // Arrange: a camera with full HD, HD, and VGA formats
        var camera = new CameraInfo(
            "Fake:0",
            "Cam",
            "Cam",
            "Fake",
            [
                new CameraFormat(1920, 1080, "JPEG", 30),
                new CameraFormat(1280, 720, "JPEG", 30),
                new CameraFormat(640, 480, "JPEG", 30)
            ]);
        var source = new FakeCameraSource([camera]);
        var opener = new CameraOpener(source);

        // Act: open once with a request for HD and once without a request
        using var requested = opener.Open("0", new CameraOpenOptions { Width = 1280, Height = 720, WarmUp = TimeSpan.Zero });
        using var defaulted = opener.Open("0", new CameraOpenOptions { WarmUp = TimeSpan.Zero });

        // Assert: the request got HD, the default got the highest resolution (full HD)
        Assert.Equal(new CameraFormat(1280, 720, "JPEG", 30), source.Devices[0].Format);
        Assert.Equal(new CameraFormat(1920, 1080, "JPEG", 30), source.Devices[1].Format);
    }

    /// <summary>
    ///     Test that options that make no sense are refused before any camera is touched.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_FormatSelection_InvalidOptions_RefusedBeforeAnyCameraIsOpened()
    {
        // Arrange: a source with one camera
        var source = TestCameras.Source();
        var opener = new CameraOpener(source);

        // Act / Assert: a zero width, a negative frame rate, and a negative warm-up are all refused, and the source was
        // not asked to open anything
        Assert.Throws<ArgumentOutOfRangeException>(() => opener.Open("0", new CameraOpenOptions { Width = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => opener.Open("0", new CameraOpenOptions { FramesPerSecond = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => opener.Open("0", new CameraOpenOptions { WarmUp = TimeSpan.FromSeconds(-1) }));
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that frames that arrive during the warm-up are not served.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_WarmUp_FramesBeforeWarmUp_AreNotServed()
    {
        // Arrange: a camera with a 400 ms warm-up on a clock that the test moves, and a dark frame delivered at once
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
    ///     Test that two cameras can be open at once and that closing one leaves the other streaming.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Independence_TwoSessions_CloseOneKeepsOther()
    {
        // Arrange: two cameras, both open, with a frame each
        var source = new FakeCameraSource([TestCameras.Camera("Fake:0", "One"), TestCameras.Camera("Fake:1", "Two")]);
        var opener = new CameraOpener(source);
        using var one = opener.Open("0", TestCameras.QuickOptions());
        using var two = opener.Open("1", TestCameras.QuickOptions());
        source.Devices[0].Emit(SyntheticFrames.OpaqueFrame(1));
        source.Devices[1].Emit(SyntheticFrames.OpaqueFrame(2));
        Assert.Equal(1, one.Snapshot().Sequence);

        // Act: close the first camera, then deliver another frame to the second
        one.Dispose();
        source.Devices[1].Emit(SyntheticFrames.OpaqueFrame(3));

        // Assert: the first device is stopped and the second keeps streaming
        Assert.True(source.Devices[0].IsDisposed);
        Assert.False(source.Devices[1].IsDisposed);
        Assert.Equal(3, two.Snapshot().Sequence);
        Assert.Throws<ObjectDisposedException>(one.Snapshot);
    }

    /// <summary>
    ///     Test that snapshots from many threads succeed while the camera keeps delivering frames.
    /// </summary>
    [Fact]
    public async Task CaptureSubsystem_ThreadSafety_ConcurrentSnapshotsWhileFramesArrive_AllSucceed()
    {
        // Arrange: a camera that streams real pictures by itself
        var source = TestCameras.StreamingSource();
        using var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        session.Snapshot();

        // Act: six threads take 100 snapshots and decode every tenth
        var workers = Enumerable.Range(0, 6)
            .Select(_ => Task.Run(
                () =>
                {
                    for (var count = 0; count < 100; count++)
                    {
                        var frame = session.Snapshot();
                        if (count % 10 == 0)
                        {
                            using var image = frame.ToImage();
                            Assert.Equal(64, image.Width);
                        }
                    }
                },
                TestContext.Current.CancellationToken))
            .ToArray();

        // Assert: all threads finish without a failure
        await Task.WhenAll(workers).WaitAsync(Patience, TestContext.Current.CancellationToken);
        Assert.All(workers, worker => Assert.True(worker.IsCompletedSuccessfully));
    }

    /// <summary>
    ///     Test that closing a session stops its device.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Close_DisposeStopsDevice()
    {
        // Arrange: an open session
        var source = TestCameras.Source();
        var session = new CameraOpener(source).Open("0", TestCameras.QuickOptions());
        Assert.False(source.LastDevice.IsDisposed);

        // Act: close it
        session.Dispose();

        // Assert: the device is stopped, and the session is closed
        Assert.True(source.LastDevice.IsDisposed);
        Assert.True(session.IsClosed);
    }

    /// <summary>
    ///     Test that every kind of failure is reported with its documented exception type.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Errors_EachFailure_ThrowsDocumentedException()
    {
        // Arrange: a source with one camera
        var source = TestCameras.Source();
        var opener = new CameraOpener(source);

        // Act / Assert: an unknown camera, a failing open, a silent camera, and a faulting camera each have their type
        Assert.Throws<CameraNotFoundException>(() => opener.Open("Nope", TestCameras.QuickOptions()));

        source.OpenFailure = new IOException("busy");
        Assert.Throws<CameraOpenException>(() => opener.Open("0", TestCameras.QuickOptions()));
        source.OpenFailure = null;

        using (var silent = opener.Open(
                   "0",
                   new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(100) }))
        {
            Assert.Throws<CameraTimeoutException>(silent.Snapshot);
        }

        using var faulting = opener.Open("0", TestCameras.QuickOptions());
        source.LastDevice.Fault(new IOException("unplugged"));
        Assert.Throws<CameraDisconnectedException>(faulting.Snapshot);
        Assert.IsAssignableFrom<CameraException>(Record.Exception(faulting.Snapshot));
    }

    /// <summary>
    ///     Test that the one-shot snap makes several views from one frame and composes all cameras, with the camera
    ///     opener, the frame, and the imaging library working together.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Snap_SeveralOutputsAndAllCameras_OneFrameAndOneLabeledPicture()
    {
        // Arrange: two cameras, a folder, and a request for two views of one camera
        using var folder = new TempDirectory();
        var source = TestCameras.TwoCameraStreamingSource();
        var snapper = new CameraSnapper(source);

        // Act: two views of Beta, then every camera in one picture
        var views = snapper.Snap(new SnapRequest(
            "Beta",
            [new SnapOutput(folder.File("v1.png")), new SnapOutput(folder.File("v2.png"), TestCameras.CropOutput(new CropRectangle(0, 0, 16, 16)))])
        {
            Options = TestCameras.QuickOptions()
        });
        var room = snapper.Snap(new SnapRequest("all", folder.File("room.png")) { Options = TestCameras.QuickOptions() });

        // Assert: one frame for the views, two outputs from it, a composite of both cameras, and every device closed
        Assert.Equal("Beta", Assert.Single(views.Frames).Camera.Name);
        Assert.Equal([(64, 48), (16, 16)], views.Outputs.Select(saved => (saved.Width, saved.Height)));
        Assert.Equal(2, room.Frames.Count);
        Assert.Null(Assert.Single(room.Outputs).Region);
        Assert.All(source.Devices, device => Assert.True(device.IsDisposed));
    }

    /// <summary>
    ///     Test that the one-shot snap opens, saves, and closes the camera.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_OneShot_Snap_OpensSavesAndCloses()
    {
        // Arrange: a streaming camera, a folder, and a request with a crop
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var path = folder.File("one-shot.png");
        var request = new SnapRequest("0", path, TestCameras.CropOutput(new CropRectangle(0, 0, 32, 24))) { Options = TestCameras.QuickOptions() };

        // Act: snap
        var result = new CameraSnapper(source).Snap(request);

        // Assert: the camera was opened once and closed, and the file holds the cropped picture
        Assert.Single(source.Devices);
        Assert.True(source.LastDevice.IsDisposed);
        using var saved = CameraImage.Decode(File.ReadAllBytes(path));
        Assert.Equal((32, 24), (saved.Width, saved.Height));
        Assert.Equal((32, 24), (result.Outputs[0].Width, result.Outputs[0].Height));
    }

    /// <summary>
    ///     Test that the one-shot snap closes the camera when a step after the open fails, and that it saves nothing.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_OneShot_Snap_StepFails_ClosesCameraAndSavesNothing()
    {
        // Arrange: a camera that delivers frames that cannot be decoded, and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        source.FrameFactory = index => SyntheticFrames.OpaqueFrame(index);
        var path = folder.File("failed.png");
        var request = new SnapRequest("0", path) { Options = TestCameras.QuickOptions() };

        // Act / Assert: the frame is damaged, so the snap fails; the camera was opened and is closed again
        Assert.Throws<InvalidDataException>(() => new CameraSnapper(source).Snap(request));
        Assert.Single(source.Devices);
        Assert.True(source.LastDevice.IsDisposed);
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Test that the one-shot snap draws the grid on the picture after the region and the scale: the grid lines are at
    ///     the cell boundaries of the scaled region, and nothing else of the picture changes.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_OneShot_Snap_Grid_IsDrawnOnTheSavedPicture()
    {
        // Arrange: a camera that delivers a gray 64x48 picture, the whole frame with a 2x2 grid
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource(128);
        var output = new ImageOutputOptions { ShowGrid = true, Grid = new ImageGrid(2, 2) };
        var gridPath = folder.File("grid.png");
        var plainPath = folder.File("plain.png");
        var withGrid = new SnapRequest("0", gridPath, output) { Options = TestCameras.QuickOptions() };
        var plain = new SnapRequest("0", plainPath, ImageOutputOptions.None) { Options = TestCameras.QuickOptions() };

        // Act: take both pictures
        new CameraSnapper(source).Snap(withGrid);
        new CameraSnapper(source).Snap(plain);
        using var gridImage = CameraImage.Decode(File.ReadAllBytes(gridPath));
        using var plainImage = CameraImage.Decode(File.ReadAllBytes(plainPath));
        using var gridPixels = ImagePixels.Read(gridImage);
        using var plainPixels = ImagePixels.Read(plainImage);
        var differences = ImagePixels.Differences(plainPixels, gridPixels);

        // Assert: the pictures have the same size, the cell boundary (x=32 and y=24) is drawn along its whole length
        // inside the picture, and the border is as it was
        Assert.Equal((plainImage.Width, plainImage.Height), (gridImage.Width, gridImage.Height));
        Assert.Contains(differences, difference => difference.X == 32 && difference.Y == 10);
        Assert.Contains(differences, difference => difference.X == 10 && difference.Y == 24);
        Assert.DoesNotContain(differences, difference => difference.X == 0 || difference.Y == 0 || difference.X == 63 || difference.Y == 47);
    }

    /// <summary>
    ///     Test that the one-shot snap reports the brightness of the saved picture, so that a camera that sees nothing is
    ///     told from a lit one, and that the dark picture is saved all the same.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_OneShot_Snap_DarkAndLitCamera_ReportBrightnessAndSaveBoth()
    {
        // Arrange: a dark and a lit camera, and a folder
        using var folder = new TempDirectory();
        var options = TestCameras.QuickOptions();

        // Act: snap both
        var dark = new CameraSnapper(TestCameras.StreamingSource(3))
            .Snap(new SnapRequest("0", folder.File("dark.png")) { Options = options });
        var lit = new CameraSnapper(TestCameras.StreamingSource(190))
            .Snap(new SnapRequest("0", folder.File("lit.png")) { Options = options });

        // Assert: only the dark picture is very dark, and both files exist
        Assert.True(CameraImage.IsDark(dark.Outputs[0].MeanBrightness));
        Assert.False(CameraImage.IsDark(lit.Outputs[0].MeanBrightness));
        Assert.True(File.Exists(folder.File("dark.png")));
        Assert.True(File.Exists(folder.File("lit.png")));
    }

    /// <summary>
    ///     Test that the one-shot snap with a region, a scale, and a grid saves the picture and reports the frame and
    ///     the region of the frame that the picture shows, and closes the camera.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_OneShot_Snap_OutputOptions_ReportsFrameAndRegion()
    {
        // Arrange: a camera that delivers 320x240, and cells C3 to D4 scaled to at most 40 pixels with a grid
        using var folder = new TempDirectory();
        var source = TestCameras.GradientStreamingSource();
        var path = folder.File("focus.png");
        var request = new SnapRequest(
            "0",
            path,
            new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4"), Scale = ImageScale.FromMaxSize(40), ShowGrid = true })
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: snap
        var result = new CameraSnapper(source).Snap(request);

        // Assert: the picture has the scaled size, the result names the frame and the full-frame region, camera closed
        using var saved = CameraImage.Decode(File.ReadAllBytes(path));
        Assert.Equal((40, 40), (saved.Width, saved.Height));
        Assert.Equal((320, 240), (result.Outputs[0].SourceWidth, result.Outputs[0].SourceHeight));
        Assert.Equal(new CropRectangle(80, 80, 80, 80), result.Outputs[0].Region);
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the statistics of a session show frames counted and a fresh frame age while a camera streams.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_Statistics_StreamingCamera_FramesAndAgeAreReported()
    {
        // Arrange: a camera that was opened on a clock that the test moves, and delivered three frames
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var session = new CameraOpener(source, time).Open("0", TestCameras.QuickOptions());
        foreach (var index in new long[] { 1, 2, 3 })
        {
            source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 100, index));
        }

        session.Snapshot();

        // Act: let time pass since the latest frame
        time.Advance(TimeSpan.FromSeconds(1));

        // Assert: frames are counted, the age is the time since the latest frame, and the open time is known
        Assert.Equal(3, session.FramesReceived);
        Assert.Equal(TimeSpan.FromSeconds(1), session.LastFrameAge);
        Assert.Equal(ManualTimeProvider.Start, session.OpenedAt);
    }

    /// <summary>
    ///     Test that the shared snapshot steps produce the same file as the one-shot snapshot.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_SharedSteps_ValidateAndSave_MatchOneShotSnapshot()
    {
        // Arrange: a folder, a request, and a hot camera with the same picture as the one-shot camera
        using var folder = new TempDirectory();
        var crop = new CropRectangle(5, 5, 20, 10);
        var oneShotPath = folder.File("one-shot.png");
        var sharedPath = folder.File("shared.png");
        new CameraSnapper(TestCameras.StreamingSource()).Snap(
            new SnapRequest("0", oneShotPath, TestCameras.CropOutput(crop)) { Options = TestCameras.QuickOptions() });
        using var session = new CameraOpener(TestCameras.StreamingSource()).Open("0", TestCameras.QuickOptions());
        var request = new SnapRequest("0", sharedPath, TestCameras.CropOutput(crop)) { Options = TestCameras.QuickOptions() };

        // Act: validate, check the crop against the format, and save the frame with the shared steps
        CameraSnapper.ValidateRequest(request);
        CameraSnapper.CheckCropFitsFormat(request, session.Camera, session.Format);
        var saved = session.Snapshot().Save(sharedPath, request.Outputs[0].Options);

        // Assert: the size, the region, and the bytes are the ones of the one-shot snapshot
        Assert.Equal((20, 10), (saved.Width, saved.Height));
        Assert.Equal(crop, saved.Region);
        Assert.Equal(File.ReadAllBytes(oneShotPath), File.ReadAllBytes(sharedPath));
    }

    /// <summary>
    ///     Test that a frame of a hot camera saved with the options of a scenario is byte-identical to the picture of
    ///     the one-shot snapshot of the same camera with the same options.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_FrameSave_HotFrameWithOptions_MatchesOneShotSnapshot()
    {
        // Arrange: a folder, the glance-then-focus scenario, and a one-shot picture of a gradient camera
        using var folder = new TempDirectory();
        var options = TestOutputs.Create("cell-grid-max-size");
        var oneShot = new CameraSnapper(TestCameras.GradientStreamingSource()).Snap(
            new SnapRequest("0", folder.File("one-shot.png"), options) { Options = TestCameras.QuickOptions() }).Outputs[0];
        using var session = new CameraOpener(TestCameras.GradientStreamingSource()).Open("0", TestCameras.QuickOptions());

        // Act: save a frame of the hot camera with the same options
        var saved = session.Snapshot().Save(folder.File("hot.png"), options);

        // Assert: the result describes the same picture, and the files are the same bytes
        Assert.Equal((oneShot.Width, oneShot.Height, oneShot.Region), (saved.Width, saved.Height, saved.Region));
        Assert.Equal(oneShot.MeanBrightness, saved.MeanBrightness);
        Assert.Equal(File.ReadAllBytes(folder.File("one-shot.png")), File.ReadAllBytes(folder.File("hot.png")));
    }

    /// <summary>
    ///     Test that a camera whose preferred backend fails still snaps through the alternative, and that selecting
    ///     the failing backend by its identifier does not.
    /// </summary>
    [Fact]
    public void CaptureSubsystem_BackendFallback_FakeSourceFailingFirstBackend_StillSnaps()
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
        var snapper = new CameraSnapper(source);

        // Act: snap by index, and by the identifier of the failing backend
        var result = snapper.Snap(new SnapRequest("0", folder.File("fallback.png")) { Options = TestCameras.QuickOptions() });
        var exact = Assert.Throws<CameraOpenException>(
            () => snapper.Snap(new SnapRequest("MediaFoundation:desk", folder.File("exact.png")) { Options = TestCameras.QuickOptions() }));

        // Assert: the picture exists and came from DirectShow; the exact request failed and wrote nothing
        Assert.True(File.Exists(folder.File("fallback.png")));
        Assert.Equal("DirectShow", result.Frames[0].Camera.Backend);
        Assert.Contains("Media Foundation says no", exact.Message);
        Assert.False(File.Exists(folder.File("exact.png")));
    }
}
