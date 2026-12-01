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
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="DaemonRequestHandler"/>: every command, the errors it maps, and the identity of its
///     pictures with the ones of the one-shot snapshot. The handler runs over a registry of fake cameras, with no pipe.
/// </summary>
public class DaemonRequestHandlerTests
{
    /// <summary>
    ///     Test that ping reports the protocol version, the process id, and the start time.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Ping_ReportsVersionProcessAndStart()
    {
        // Arrange: a handler
        var before = DateTimeOffset.UtcNow;
        using var registry = new CameraRegistry(TestCameras.Source());
        var handler = new DaemonRequestHandler(registry);

        // Act: ping
        var response = handler.Handle(Request(DaemonProtocol.PingCommand));

        // Assert: success with the identity of this process
        Assert.True(response.Ok);
        Assert.Equal(DaemonProtocol.ProtocolVersion, response.Ping!.ProtocolVersion);
        Assert.Equal(Environment.ProcessId, response.Ping.ProcessId);
        Assert.True(response.Ping.StartedAt >= before && response.Ping.StartedAt <= DateTimeOffset.UtcNow);
    }

    /// <summary>
    ///     Test that status lists no cameras when none is open, and every open camera otherwise.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Status_NoneAndTwoOpenCameras_ListsThem()
    {
        // Arrange: a handler over two cameras
        using var registry = new CameraRegistry(TestCameras.TwoCameraStreamingSource());
        var handler = new DaemonRequestHandler(registry);

        // Act: status with nothing open, then after opening both
        var empty = handler.Handle(Request(DaemonProtocol.StatusCommand));
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:b", warmUpMilliseconds: 0));
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:a", warmUpMilliseconds: 0));
        var two = handler.Handle(Request(DaemonProtocol.StatusCommand));

        // Assert: none, then both in listing order with their format and state
        Assert.True(empty.Ok);
        Assert.Empty(empty.Status!.Cameras);
        Assert.Equal(new[] { "Fake:a", "Fake:b" }, two.Status!.Cameras.Select(camera => camera.Camera.Id));
        Assert.All(two.Status.Cameras, camera => Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), camera.Camera.Format));
        Assert.All(two.Status.Cameras, camera => Assert.Equal(CameraRegistry.StreamingState, camera.State));
        Assert.Equal(new int?[] { 0, 1 }, two.Status.Cameras.Select(camera => camera.Camera.Index));
    }

    /// <summary>
    ///     Test that opening a camera that is not open opens it and reports it only once it has a frame.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Open_NewCamera_OpensAndWaitsForFirstFrame()
    {
        // Arrange: a handler over a streaming camera
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry);

        // Act: open it
        var response = handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Assert: it is open, new, and already delivering
        Assert.True(response.Ok);
        Assert.False(response.Open!.AlreadyOpen);
        Assert.Equal("Fake:0", response.Open.Camera.Id);
        Assert.Single(source.Devices);
        Assert.Equal(CameraRegistry.StreamingState, Assert.Single(registry.GetStatus()).State);
    }

    /// <summary>
    ///     Test that opening a camera that is already open reports the existing format and ignores the new options.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Open_AlreadyOpen_ReportsExistingFormatAndIgnoresOptions()
    {
        // Arrange: a camera with two formats, opened in the small one
        var camera = new CameraInfo(
            "Fake:0",
            "Two Formats",
            "Two Formats",
            "Fake",
            [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 30)]);
        var jpeg = SyntheticFrames.SolidJpeg(64, 48, 120);
        var source = new FakeCameraSource([camera])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index), index)
        };
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", width: 32, height: 24, warmUpMilliseconds: 0));

        // Act: open again asking for the large format
        var again = handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", width: 64, height: 48));

        // Assert: still the small format, reported as already open, and no second device
        Assert.True(again.Ok);
        Assert.True(again.Open!.AlreadyOpen);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), again.Open.Camera.Format);
        Assert.Single(source.Devices);
    }

    /// <summary>
    ///     Test that a camera that fails while it is being opened is closed again and reported.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Open_DeviceFaultsBeforeFirstFrame_ClosesAndReportsDisconnected()
    {
        // Arrange: a camera that never delivers, and a device that fails while it is being opened
        var source = TestCameras.Source();
        source.FaultOnOpen = new InvalidOperationException("cable");
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry);

        // Act: open, which waits for the first frame and finds the failure instead
        var response = handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Assert: the failure is reported, and nothing stays open
        Assert.False(response.Ok);
        Assert.Equal(DaemonErrorKind.CameraDisconnected, response.Error!.ErrorKind);
        Assert.Empty(registry.GetStatus());
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that closing one camera closes it, and that closing one that is not open is a camera-not-found error.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Close_OneCamera_ClosesItAndRejectsNotOpen()
    {
        // Arrange: two open cameras
        var source = TestCameras.TwoCameraStreamingSource();
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:a", warmUpMilliseconds: 0));
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:b", warmUpMilliseconds: 0));

        // Act: close the first, then the first again
        var closed = handler.Handle(Request(DaemonProtocol.CloseCommand, camera: "Alpha"));
        var notOpen = handler.Handle(Request(DaemonProtocol.CloseCommand, camera: "Alpha"));

        // Assert: the first closed, the second request is an error that names the camera, and Beta still streams
        Assert.True(closed.Ok);
        Assert.Equal("Fake:a", Assert.Single(closed.Close!.Closed).Id);
        Assert.False(notOpen.Ok);
        Assert.Equal(DaemonErrorKind.CameraNotFound, notOpen.Error!.ErrorKind);
        Assert.Contains("'Alpha' is not open", notOpen.Error.Message, StringComparison.Ordinal);
        Assert.Equal("Fake:b", Assert.Single(registry.GetStatus()).Camera.Id);
    }

    /// <summary>
    ///     Test that closing all cameras closes them, and that closing all with nothing open still succeeds.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Close_All_ClosesEverythingAndIsIdempotent()
    {
        // Arrange: two open cameras
        using var registry = new CameraRegistry(TestCameras.TwoCameraStreamingSource());
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:a", warmUpMilliseconds: 0));
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:b", warmUpMilliseconds: 0));

        // Act: close all twice
        var first = handler.Handle(Request(DaemonProtocol.CloseCommand, all: true));
        var second = handler.Handle(Request(DaemonProtocol.CloseCommand, all: true));

        // Assert: both closed the first time, none and no error the second time
        Assert.Equal(2, first.Close!.Closed.Count);
        Assert.True(second.Ok);
        Assert.Empty(second.Close!.Closed);
        Assert.Empty(registry.GetStatus());
    }

    /// <summary>
    ///     Test that a close without a camera, or with both a camera and all, is an invalid request.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Close_NoTargetOrBoth_IsInvalidRequest()
    {
        // Arrange: a handler
        using var registry = new CameraRegistry(TestCameras.Source());
        var handler = new DaemonRequestHandler(registry);

        // Act: close with nothing to close, and with both forms
        var neither = handler.Handle(Request(DaemonProtocol.CloseCommand));
        var both = handler.Handle(Request(DaemonProtocol.CloseCommand, camera: "0", all: true));

        // Assert: both are the caller's mistake
        Assert.Equal(DaemonErrorKind.InvalidRequest, neither.Error!.ErrorKind);
        Assert.Equal(DaemonErrorKind.InvalidRequest, both.Error!.ErrorKind);
    }

    /// <summary>
    ///     Test that a snap of a camera that is already open does not open it again and saves the latest frame.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_HotCamera_DoesNotOpenAgainAndWritesFile()
    {
        // Arrange: an open camera and an output folder
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Act: snap twice
        var first = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png")));
        var second = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("b.png")));

        // Assert: both written at the picture size, neither opened the camera, and only one device ever existed
        Assert.True(first.Ok && second.Ok);
        Assert.False(first.Snap!.Frames[0].OpenedNow);
        Assert.False(second.Snap!.Frames[0].OpenedNow);
        Assert.Equal((64, 48), (first.Snap.Outputs[0].Width, first.Snap.Outputs[0].Height));
        Assert.Equal(folder.File("a.png"), first.Snap.Outputs[0].Path);
        Assert.Equal((64, 48), ImageSize(folder.File("b.png")));
        Assert.Single(source.Devices);
    }

    /// <summary>
    ///     Test that the answer to a snap carries the mean brightness of the saved picture, the same value that the
    ///     one-shot snapshot reports for the same frames, so that a dark picture is told through the daemon as well.
    /// </summary>
    /// <param name="level">The gray level of the frames of the camera.</param>
    /// <param name="expectedDark">Whether the picture is expected to be very dark.</param>
    [Theory]
    [InlineData(10, true)]
    [InlineData(200, false)]
    public void DaemonRequestHandler_Handle_Snap_DarkOrBrightFrames_ReportsTheBrightnessOfTheOneShotSnapshot(byte level, bool expectedDark)
    {
        // Arrange: an open camera that streams frames of one gray level, and an equal camera for the one-shot snapshot
        using var registry = new CameraRegistry(TestCameras.StreamingSource(level));
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Act: snap through the handler, and take the same picture with the snapper
        var response = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png")));
        var oneShot = new CameraSnapper(TestCameras.StreamingSource(level))
            .Snap(new SnapRequest("0", folder.File("b.png")) { Options = TestCameras.QuickOptions() });

        // Assert: the answer carries the brightness, which is the one of the one-shot snapshot and tells dark from bright
        Assert.True(response.Ok);
        Assert.Equal(oneShot.Outputs[0].MeanBrightness, response.Snap!.Outputs[0].MeanBrightness);
        Assert.Equal(expectedDark, CameraImage.IsDark(response.Snap.Outputs[0].MeanBrightness));
    }

    /// <summary>
    ///     Test that a snap of a camera that is not open opens it, keeps it hot, and that the next snap does not open it
    ///     again.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_ColdCamera_OpensKeepsHotThenSecondSnapDoesNotReopen()
    {
        // Arrange: a handler over a camera that was never opened
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap twice
        var first = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), warmUpMilliseconds: 0));
        var second = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("b.png")));

        // Assert: the first opened the camera, the second did not, and the camera is still open
        Assert.True(first.Snap!.Frames[0].OpenedNow);
        Assert.False(second.Snap!.Frames[0].OpenedNow);
        Assert.Single(source.Devices);
        Assert.Single(registry.GetStatus());
    }

    /// <summary>
    ///     Test that a snap that names another capture format than the one an open camera streams in still succeeds, does
    ///     not open the camera again, and reports the format that the request would have selected.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_HotCameraOtherCaptureFormat_SucceedsAndReportsRequestedFormat()
    {
        // Arrange: a camera with two formats, opened without a request, which selects the larger one
        var source = TestCameras.TwoFormatStreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Act: snap and ask for the small format
        var response = handler.Handle(
            Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), width: 32, height: 24));

        // Assert: the picture exists, the camera stays in its open format, and the conflict is reported
        Assert.True(response.Ok);
        Assert.False(response.Snap!.Frames[0].OpenedNow);
        Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), response.Snap.Frames[0].Camera.Format);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), response.Snap.RequestedFormat);
        Assert.True(File.Exists(folder.File("a.png")));
        Assert.Single(source.Devices);
    }

    /// <summary>
    ///     Test that a snap whose capture options select the format that is open is no conflict, whatever the way the
    ///     options say it, and that a snap without capture options never is.
    /// </summary>
    /// <param name="width">The requested width, or zero for none.</param>
    /// <param name="height">The requested height, or zero for none.</param>
    /// <param name="fps">The requested frame rate, or zero for none.</param>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(64, 48, 0)]
    [InlineData(64, 0, 0)]
    [InlineData(0, 0, 30)]
    [InlineData(1000, 1000, 0)]
    public void DaemonRequestHandler_Handle_Snap_HotCameraSameFormatSelected_ReportsNoConflict(int width, int height, int fps)
    {
        // Arrange: a camera with two formats, opened without a request, which selects the larger one
        using var registry = new CameraRegistry(TestCameras.TwoFormatStreamingSource());
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Act: snap with options that select the open format (the size that is nearest to 1000x1000 is the larger one)
        var response = handler.Handle(
            Request(
                DaemonProtocol.SnapCommand,
                camera: "0",
                output: folder.File("a.png"),
                width: width == 0 ? null : width,
                height: height == 0 ? null : height,
                fps: fps == 0 ? null : fps));

        // Assert: success without a conflict
        Assert.True(response.Ok);
        Assert.Null(response.Snap!.RequestedFormat);
    }

    /// <summary>
    ///     Test that a snap of a camera that is not open opens it with the capture options of the request, which is no
    ///     conflict.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_ColdCameraWithCaptureOptions_OpensRequestedFormatWithoutConflict()
    {
        // Arrange: a camera with two formats that is not open
        var source = TestCameras.TwoFormatStreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap and ask for the small format
        var response = handler.Handle(
            Request(
                DaemonProtocol.SnapCommand,
                camera: "0",
                output: folder.File("a.png"),
                width: 32,
                height: 24,
                warmUpMilliseconds: 0));

        // Assert: the camera was opened in the requested format, and nothing conflicts
        Assert.True(response.Ok);
        Assert.True(response.Snap!.Frames[0].OpenedNow);
        Assert.Equal(new CameraFormat(32, 24, "JPEG", 30), response.Snap.Frames[0].Camera.Format);
        Assert.Null(response.Snap.RequestedFormat);
    }

    /// <summary>
    ///     Test that the picture of a snap that opens the camera is the picture of the one-shot snapshot with the same
    ///     capture options: both routes open the requested format and save the same bytes.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_CaptureOptions_SameFormatAndFileAsOneShotSnapshot()
    {
        // Arrange: the same two-format camera on two sources
        using var folder = new TempDirectory();
        var coldPath = folder.File("cold.png");
        var hotPath = folder.File("hot.png");
        var snapper = new CameraSnapper(TestCameras.TwoFormatStreamingSource());
        using var registry = new CameraRegistry(TestCameras.TwoFormatStreamingSource());
        var handler = new DaemonRequestHandler(registry);

        // Act: take the picture both ways, asking for the small format
        var options = TestCameras.QuickOptions() with { Width = 32, Height = 24 };
        var cold = snapper.Snap(new SnapRequest("0", coldPath) { Options = options });
        var hot = handler.Handle(
            Request(DaemonProtocol.SnapCommand, camera: "0", output: hotPath, width: 32, height: 24, warmUpMilliseconds: 0));

        // Assert: the same format was opened, no conflict exists on either route, and the files are identical
        Assert.True(hot.Ok);
        Assert.Equal(cold.Frames[0].Camera.Format, hot.Snap!.Frames[0].Camera.Format);
        Assert.Null(hot.Snap.RequestedFormat);
        Assert.Equal(File.ReadAllBytes(coldPath), File.ReadAllBytes(hotPath));
    }

    /// <summary>
    ///     Test that a picture saved through the daemon has exactly the bytes of a picture saved by the one-shot
    ///     snapshot of the same frame, for every file format, with and without a crop.
    /// </summary>
    /// <param name="fileName">The output file name, whose extension chooses the format.</param>
    /// <param name="cropped">Whether to crop the picture.</param>
    [Theory]
    [InlineData("same.png", false)]
    [InlineData("same.png", true)]
    [InlineData("same.jpg", false)]
    [InlineData("same.jpg", true)]
    [InlineData("same.jpeg", true)]
    [InlineData("same.bmp", false)]
    [InlineData("same.bmp", true)]
    public void DaemonRequestHandler_Handle_Snap_SameFrame_IdenticalFileToOneShotSnapshot(string fileName, bool cropped)
    {
        // Arrange: the same synthetic picture on two sources, one for the snapper and one for the daemon
        CropRectangle? crop = cropped ? new CropRectangle(10, 8, 20, 16) : null;
        using var folder = new TempDirectory();
        var coldPath = folder.File("cold-" + fileName);
        var hotPath = folder.File("hot-" + fileName);
        var snapper = new CameraSnapper(TestCameras.StreamingSource());
        using var registry = new CameraRegistry(TestCameras.StreamingSource());
        var handler = new DaemonRequestHandler(registry);

        // Act: take the picture both ways
        var cold = snapper.Snap(new SnapRequest("0", coldPath, crop is { } area ? TestCameras.CropOutput(area) : ImageOutputOptions.None)
        {
            Options = TestCameras.QuickOptions()
        });
        var hot = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: hotPath, crop: crop, warmUpMilliseconds: 0));

        // Assert: same size, same bytes
        Assert.True(hot.Ok);
        Assert.Equal((cold.Outputs[0].Width, cold.Outputs[0].Height), (hot.Snap!.Outputs[0].Width, hot.Snap.Outputs[0].Height));
        Assert.Equal(File.ReadAllBytes(coldPath), File.ReadAllBytes(hotPath));
    }

    /// <summary>
    ///     Test that a snap with several outputs saves each from one frame and reports one frame, and that a snap of all
    ///     cameras composes the open cameras or says that none is open.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_SeveralOutputsAndAllCameras_OneFrameAndComposite()
    {
        // Arrange: a handler over two cameras, a folder, and a request for two outputs
        using var registry = new CameraRegistry(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        var two = Request(DaemonProtocol.SnapCommand, camera: "Alpha", output: folder.File("a.png"), warmUpMilliseconds: 0) with
        {
            Outputs =
            [
                new DaemonOutputRequest { Path = folder.File("a.png") },
                new DaemonOutputRequest { Path = folder.File("b.png"), MaxSize = 32 }
            ]
        };
        var all = Request(DaemonProtocol.SnapCommand, camera: "all", output: folder.File("room.png"), warmUpMilliseconds: 0);

        // Act: snap all with none open, two outputs of one camera, and all with one camera open
        var none = handler.Handle(all);
        var severalOutputs = handler.Handle(two);
        var composite = handler.Handle(all);

        // Assert: none open is its own error kind, two outputs share one frame, and the composite has the open camera
        Assert.Equal(DaemonErrorKind.NoCameraOpen, none.Error!.ErrorKind);
        Assert.True(severalOutputs.Ok, severalOutputs.Error?.Message);
        Assert.Single(severalOutputs.Snap!.Frames);
        Assert.Equal([(64, 48), (32, 24)], severalOutputs.Snap.Outputs.Select(saved => (saved.Width, saved.Height)));
        Assert.True(composite.Ok, composite.Error?.Message);
        Assert.Equal("Alpha", Assert.Single(composite.Snap!.Frames).Camera.Name);
        Assert.Null(Assert.Single(composite.Snap.Outputs).Region);
    }

    /// <summary>
    ///     Test that requests that can be seen to fail without a camera are invalid requests, and that no camera is
    ///     opened for them.
    /// </summary>
    /// <param name="scenario">The scenario: which part of the request is wrong.</param>
    [Theory]
    [InlineData("relative")]
    [InlineData("no-output")]
    [InlineData("no-camera")]
    [InlineData("extension")]
    [InlineData("bad-width")]
    [InlineData("bad-crop")]
    public void DaemonRequestHandler_Handle_Snap_InvalidRequest_IsRejectedBeforeAnyCameraOpens(string scenario)
    {
        // Arrange: a handler, and a request that is wrong in one way
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        var request = scenario switch
        {
            "relative" => Request(DaemonProtocol.SnapCommand, camera: "0", output: "relative.png"),
            "no-output" => Request(DaemonProtocol.SnapCommand, camera: "0"),
            "no-camera" => Request(DaemonProtocol.SnapCommand, output: folder.File("a.png")),
            "extension" => Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.gif")),
            "bad-width" => Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), width: -5),
            _ => Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), crop: new CropRectangle(0, 0, 0, 5))
        };

        // Act: handle it
        var response = handler.Handle(request);

        // Assert: an invalid request, no device, and no file
        Assert.False(response.Ok);
        Assert.Equal(DaemonErrorKind.InvalidRequest, response.Error!.ErrorKind);
        Assert.Empty(source.Devices);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that output options that are wrong (two ways to name the region, two scales, values the library
    ///     refuses, a cell outside the grid) are invalid requests with the very message that the library gives to an
    ///     in-process caller, and that no camera is opened for them.
    /// </summary>
    /// <param name="scenario">The scenario: which part of the output options is wrong.</param>
    [Theory]
    [InlineData("two-regions")]
    [InlineData("two-scales")]
    [InlineData("bad-cells")]
    [InlineData("cell-outside-grid")]
    [InlineData("bad-grid-size")]
    [InlineData("grid-size-without-grid-or-cells")]
    [InlineData("bad-fractions")]
    [InlineData("bad-max-size")]
    [InlineData("bad-scale")]
    public void DaemonRequestHandler_Handle_Snap_InvalidOutputOptions_InvalidRequestWithLibraryMessage(string scenario)
    {
        // Arrange: a handler, a request that is wrong in one way, and the exception that an in-process caller gets
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        var path = folder.File("a.png");
        var (request, expected) = scenario switch
        {
            "two-regions" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, crop: new CropRectangle(0, 0, 8, 8), cells: "C3"),
                "Give only one of 'crop', 'region', and 'cells'."),
            "two-scales" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, maxSize: 100, scale: 0.5),
                "Give either 'maxSize' or 'scale', not both."),
            "bad-cells" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, cells: "3C"),
                WithoutParameter(Record.Exception(() => ImageRegion.FromCells("3C"))!)),
            "cell-outside-grid" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, cells: "I9"),
                WithoutParameter(Record.Exception(() => new ImageOutputOptions { Region = ImageRegion.FromCells("I9") }.Validate())!)),
            "bad-grid-size" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, grid: true, gridSize: "0x6"),
                WithoutParameter(Record.Exception(() => ImageGrid.Parse("0x6"))!)),
            "grid-size-without-grid-or-cells" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, gridSize: "4x3"),
                "'gridSize' requires 'grid' or 'cells', because it only sets the grid that is drawn or that names the cells."),
            "bad-fractions" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, region: new DaemonFractionRegion(0.5, 0, 0.75, 1)),
                WithoutParameter(Record.Exception(() => ImageRegion.FromFractions(0.5, 0, 0.75, 1))!)),
            "bad-max-size" => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, maxSize: 0),
                WithoutParameter(Record.Exception(() => ImageScale.FromMaxSize(0))!)),
            _ => (
                Request(DaemonProtocol.SnapCommand, camera: "0", output: path, scale: 2),
                WithoutParameter(Record.Exception(() => ImageScale.FromFactor(2))!))
        };

        // Act: handle it
        var response = handler.Handle(request);

        // Assert: an invalid request with the library's message, no device, and no file
        Assert.False(response.Ok);
        Assert.Equal(DaemonErrorKind.InvalidRequest, response.Error!.ErrorKind);
        Assert.Equal(expected, response.Error.Message);
        Assert.Empty(source.Devices);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that a snap with output options answers with the size of the frame and the region of the frame that
    ///     the picture shows, and that the picture has the size that the options give.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_CellsAndMaxSize_ReportsSourceSizeAndRegion()
    {
        // Arrange: a handler over a 320x240 camera
        using var registry = new CameraRegistry(TestCameras.GradientStreamingSource());
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        var path = folder.File("focus.png");

        // Act: snap cells C3 to D4 of the default 8x6 grid, scaled to at most 40 pixels
        var response = handler.Handle(
            Request(DaemonProtocol.SnapCommand, camera: "0", output: path, warmUpMilliseconds: 0, cells: "d4:c3", maxSize: 40));

        // Assert: cells are 40x40 pixels, so the block is 80x80 at 80,80, shown at 40x40 from a 320x240 frame
        Assert.True(response.Ok, response.Error?.Message);
        Assert.Equal((40, 40), (response.Snap!.Outputs[0].Width, response.Snap.Outputs[0].Height));
        Assert.Equal((320, 240), (response.Snap.Outputs[0].SourceWidth, response.Snap.Outputs[0].SourceHeight));
        Assert.Equal(new CropRectangle(80, 80, 80, 80), response.Snap.Outputs[0].Region);
        Assert.Equal((40, 40), ImageSize(path));
    }

    /// <summary>
    ///     Test that a crop outside the picture is an invalid request, and that the camera stays open for the next
    ///     request.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_CropOutsidePicture_InvalidRequestAndCameraStaysHot()
    {
        // Arrange: a handler and a crop that reaches past the 64x48 picture
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap with the crop, then without it
        var bad = handler.Handle(Request(
            DaemonProtocol.SnapCommand,
            camera: "0",
            output: folder.File("a.png"),
            crop: new CropRectangle(60, 40, 20, 20),
            warmUpMilliseconds: 0));
        var good = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("b.png")));

        // Assert: the crop is refused with a message that names the size, the camera is hot for the next request
        Assert.Equal(DaemonErrorKind.InvalidRequest, bad.Error!.ErrorKind);
        Assert.Contains("64x48", bad.Error.Message, StringComparison.Ordinal);
        Assert.True(good.Ok);
        Assert.False(good.Snap!.Frames[0].OpenedNow);
        Assert.False(File.Exists(folder.File("a.png")));
    }

    /// <summary>
    ///     Test that a snap into a folder that does not exist is an I/O error.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_MissingFolder_IsIoError()
    {
        // Arrange: an absolute path in a folder that does not exist
        using var registry = new CameraRegistry(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap there
        var response = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: Path.Combine(folder.Path, "missing", "a.png")));

        // Assert: an I/O error that names the folder
        Assert.Equal(DaemonErrorKind.Io, response.Error!.ErrorKind);
        Assert.Contains("missing", response.Error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a frame that cannot be decoded is an image error, and the camera stays hot.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_DamagedFrame_IsImageErrorAndCameraStaysHot()
    {
        // Arrange: a camera that delivers bytes that are no picture
        var source = TestCameras.Source();
        source.FrameFactory = index => SyntheticFrames.OpaqueFrame(index);
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap
        var response = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), warmUpMilliseconds: 0));

        // Assert: the decoder's failure is an image error; the camera works, so it stays open
        Assert.Equal(DaemonErrorKind.Image, response.Error!.ErrorKind);
        Assert.Single(registry.GetStatus());
    }

    /// <summary>
    ///     Test that a camera that cannot be opened is a camera-open error, and that an unknown camera is a
    ///     camera-not-found error; the handler works after both.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_OpenFailsOrUnknownCamera_MappedAndHandlerKeepsWorking()
    {
        // Arrange: a camera that cannot be opened
        var source = TestCameras.StreamingSource();
        source.OpenFailure = new CameraOpenException("busy");
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);

        // Act: snap the busy camera, an unknown camera, and then the busy camera after it was freed
        var busy = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png")));
        var unknown = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "9", output: folder.File("a.png")));
        source.OpenFailure = null;
        var freed = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), warmUpMilliseconds: 0));

        // Assert: each failure has its kind, and the handler serves the next request
        Assert.Equal(DaemonErrorKind.CameraOpen, busy.Error!.ErrorKind);
        Assert.Equal(DaemonErrorKind.CameraNotFound, unknown.Error!.ErrorKind);
        Assert.Contains("Available cameras", unknown.Error.Message, StringComparison.Ordinal);
        Assert.True(freed.Ok);
    }

    /// <summary>
    ///     Test that a hot camera that lost its device is replaced once, so that a camera that was plugged in again
    ///     works at the next snap.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Snap_HotCameraDisconnected_ReopensOnceAndSucceeds()
    {
        // Arrange: an open camera whose device then fails
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));
        source.LastDevice.Fault(new InvalidOperationException("unplugged"));

        // Act: snap
        var response = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "0", output: folder.File("a.png"), warmUpMilliseconds: 0));

        // Assert: the picture was taken from a fresh device, and the failed one was stopped
        Assert.True(response.Ok);
        Assert.True(response.Snap!.Frames[0].OpenedNow);
        Assert.Equal(2, source.Devices.Count);
        Assert.True(source.Devices[0].IsDisposed);
        Assert.True(File.Exists(folder.File("a.png")));
    }

    /// <summary>
    ///     Test that every documented failure maps to its kind, and that a failure that is not documented is an internal
    ///     error that is logged, while the handler keeps working.
    /// </summary>
    /// <param name="exception">The name of the exception that the camera source throws.</param>
    /// <param name="expected">The kind that the response must carry.</param>
    [Theory]
    [InlineData("CameraNotFound", DaemonErrorKind.CameraNotFound)]
    [InlineData("CameraOpen", DaemonErrorKind.CameraOpen)]
    [InlineData("CameraTimeout", DaemonErrorKind.CameraTimeout)]
    [InlineData("CameraDisconnected", DaemonErrorKind.CameraDisconnected)]
    [InlineData("ObjectDisposed", DaemonErrorKind.CameraDisconnected)]
    [InlineData("Argument", DaemonErrorKind.InvalidRequest)]
    [InlineData("ArgumentOutOfRange", DaemonErrorKind.InvalidRequest)]
    [InlineData("InvalidData", DaemonErrorKind.Image)]
    [InlineData("IO", DaemonErrorKind.Io)]
    [InlineData("DirectoryNotFound", DaemonErrorKind.Io)]
    [InlineData("UnauthorizedAccess", DaemonErrorKind.Io)]
    [InlineData("InvalidOperation", DaemonErrorKind.Internal)]
    [InlineData("NotSupported", DaemonErrorKind.Internal)]
    public void DaemonRequestHandler_Handle_SourceFailure_MappedToKindAndHandlerKeepsWorking(string exception, DaemonErrorKind expected)
    {
        // Arrange: a source whose camera list fails with the exception, and a log
        var logged = new List<string>();
        var source = new FakeCameraSource([TestCameras.Camera()])
        {
            Failure = exception switch
            {
                "CameraNotFound" => new CameraNotFoundException("x", []),
                "CameraOpen" => new CameraOpenException("open"),
                "CameraTimeout" => new CameraTimeoutException("timeout"),
                "CameraDisconnected" => new CameraDisconnectedException("gone"),
                "ObjectDisposed" => new ObjectDisposedException("camera"),
                "Argument" => new ArgumentException("argument"),
                "ArgumentOutOfRange" => new ArgumentOutOfRangeException(nameof(exception), "range"),
                "InvalidData" => new InvalidDataException("data"),
                "IO" => new IOException("io"),
                "DirectoryNotFound" => new DirectoryNotFoundException("folder"),
                "UnauthorizedAccess" => new UnauthorizedAccessException("denied"),
                "NotSupported" => new NotSupportedException("nope"),
                _ => new InvalidOperationException("boom")
            }
        };
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry, logged.Add);

        // Act: a request that needs the camera list, then a request that does not
        var failed = handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0"));
        var ping = handler.Handle(Request(DaemonProtocol.PingCommand));

        // Assert: the kind is the documented one, internal failures are logged, and the handler still answers
        Assert.False(failed.Ok);
        Assert.Equal(expected, failed.Error!.ErrorKind);
        Assert.Equal(expected == DaemonErrorKind.Internal, logged.Count > 0);
        Assert.True(ping.Ok);
    }

    /// <summary>
    ///     Test that a log that itself fails does not turn an unexpected failure into an exception: the client still gets
    ///     an internal-error response and the handler keeps working.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_UnexpectedFailureAndLogThrows_ReturnsInternalErrorAndKeepsWorking()
    {
        // Arrange: a source whose camera list fails unexpectedly, and a log that throws
        var source = new FakeCameraSource([TestCameras.Camera()]) { Failure = new InvalidOperationException("boom") };
        using var registry = new CameraRegistry(source);
        var handler = new DaemonRequestHandler(registry, _ => throw new IOException("the log disk is full"));

        // Act: a request that fails unexpectedly, then one that does not
        var failed = handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0"));
        var ping = handler.Handle(Request(DaemonProtocol.PingCommand));

        // Assert: the response is the internal error of the original failure, and the handler still answers
        Assert.False(failed.Ok);
        Assert.Equal(DaemonErrorKind.Internal, failed.Error!.ErrorKind);
        Assert.Contains("boom", failed.Error.Message, StringComparison.Ordinal);
        Assert.True(ping.Ok);
    }

    /// <summary>
    ///     Test that an unknown command is an invalid request that lists the commands.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_UnknownCommand_IsInvalidRequest()
    {
        // Arrange: a handler
        using var registry = new CameraRegistry(TestCameras.Source());
        var handler = new DaemonRequestHandler(registry);

        // Act: an unknown command
        var response = handler.Handle(Request("dance"));

        // Assert: invalid request that names the command and the known ones
        Assert.Equal(DaemonErrorKind.InvalidRequest, response.Error!.ErrorKind);
        Assert.Contains("'dance'", response.Error.Message, StringComparison.Ordinal);
        Assert.Contains("snap", response.Error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a request of another protocol version is refused, except for ping and shutdown.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_OtherVersion_RefusedExceptPingAndShutdown()
    {
        // Arrange: a handler over an open camera
        using var registry = new CameraRegistry(TestCameras.StreamingSource());
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "0", warmUpMilliseconds: 0));

        // Act: status, ping, and shutdown at version 99
        var status = handler.Handle(new DaemonRequest { Version = 99, Command = DaemonProtocol.StatusCommand });
        var ping = handler.Handle(new DaemonRequest { Version = 99, Command = DaemonProtocol.PingCommand });
        var wasRequested = handler.ShutdownRequested;
        var shutdown = handler.Handle(new DaemonRequest { Version = 99, Command = DaemonProtocol.ShutdownCommand });

        // Assert: status is refused with both versions in the message; ping and shutdown work
        Assert.Equal(DaemonErrorKind.ProtocolVersion, status.Error!.ErrorKind);
        Assert.Contains("99", status.Error.Message, StringComparison.Ordinal);
        Assert.True(ping.Ok);
        Assert.False(wasRequested);
        Assert.True(shutdown.Ok);
        Assert.True(handler.ShutdownRequested);
    }

    /// <summary>
    ///     Test that shutdown closes every camera, asks the transport to stop, and that no camera opens afterwards.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Handle_Shutdown_ClosesCamerasAndRefusesNewWork()
    {
        // Arrange: two open cameras
        var source = TestCameras.TwoCameraStreamingSource();
        using var registry = new CameraRegistry(source);
        using var folder = new TempDirectory();
        var handler = new DaemonRequestHandler(registry);
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:a", warmUpMilliseconds: 0));
        handler.Handle(Request(DaemonProtocol.OpenCommand, camera: "Fake:b", warmUpMilliseconds: 0));

        // Act: shut down, and then try to snap
        var shutdown = handler.Handle(Request(DaemonProtocol.ShutdownCommand));
        var afterwards = handler.Handle(Request(DaemonProtocol.SnapCommand, camera: "Fake:a", output: folder.File("a.png")));

        // Assert: both cameras reported closed and stopped, the transport is told, and later work fails cleanly
        Assert.True(shutdown.Ok);
        Assert.Equal(2, shutdown.Close!.Closed.Count);
        Assert.All(source.Devices, device => Assert.True(device.IsDisposed));
        Assert.True(handler.ShutdownRequested);
        Assert.False(afterwards.Ok);
        Assert.Equal(DaemonErrorKind.CameraDisconnected, afterwards.Error!.ErrorKind);
    }

    /// <summary>
    ///     Test that the constructor and Handle reject null.
    /// </summary>
    [Fact]
    public void DaemonRequestHandler_Constructor_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a handler
        using var registry = new CameraRegistry(TestCameras.Source());
        var handler = new DaemonRequestHandler(registry);

        // Act / Assert: null registry and null request are programming errors
        Assert.Throws<ArgumentNullException>(() => new DaemonRequestHandler(null!));
        Assert.Throws<ArgumentNullException>(() => handler.Handle(null!));
    }

    /// <summary>
    ///     Builds a request.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="camera">The camera selector.</param>
    /// <param name="output">The output path.</param>
    /// <param name="crop">The crop.</param>
    /// <param name="width">The requested width.</param>
    /// <param name="warmUpMilliseconds">The warm-up in milliseconds.</param>
    /// <param name="all">Whether the request applies to all cameras.</param>
    /// <param name="height">The requested height.</param>
    /// <param name="fps">The requested frame rate.</param>
    /// <param name="cells">The cells to keep.</param>
    /// <param name="maxSize">The longest side to scale to.</param>
    /// <param name="scale">The scale factor.</param>
    /// <param name="grid">Whether the grid is drawn.</param>
    /// <param name="gridSize">The size of the grid.</param>
    /// <param name="region">The fractional region.</param>
    /// <returns>The request.</returns>
    private static DaemonRequest Request(
        string command,
        string? camera = null,
        string? output = null,
        CropRectangle? crop = null,
        int? width = null,
        int? warmUpMilliseconds = null,
        bool? all = null,
        int? height = null,
        double? fps = null,
        string? cells = null,
        int? maxSize = null,
        double? scale = null,
        bool? grid = null,
        string? gridSize = null,
        DaemonFractionRegion? region = null) =>
        new()
        {
            Command = command,
            Camera = camera,
            Outputs = output == null
                ? null
                : [new DaemonOutputRequest
                {
                    Path = output,
                    Crop = crop,
                    Cells = cells,
                    MaxSize = maxSize,
                    Scale = scale,
                    Grid = grid,
                    GridSize = gridSize,
                    Region = region
                }],
            CaptureWidth = width,
            CaptureHeight = height,
            FramesPerSecond = fps,
            WarmUpMilliseconds = warmUpMilliseconds,
            All = all
        };

    /// <summary>
    ///     Gets the message of an exception without the parameter suffix, the way the daemon reports it.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The message up to the parameter suffix.</returns>
    private static string WithoutParameter(Exception exception)
    {
        var marker = exception.Message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return marker >= 0 ? exception.Message[..marker] : exception.Message;
    }

    /// <summary>
    ///     Reads the size of a picture file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The width and height in pixels.</returns>
    private static (int Width, int Height) ImageSize(string path)
    {
        using var surface = PngCodec.Load(path);
        return (surface.Width, surface.Height);
    }
}
