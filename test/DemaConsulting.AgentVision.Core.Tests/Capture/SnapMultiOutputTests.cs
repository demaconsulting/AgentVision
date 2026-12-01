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

using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Tests of the several outputs of one snapshot, and of the picture of all cameras, in process and through the
///     daemon.
/// </summary>
public class SnapMultiOutputTests
{
    /// <summary>
    ///     Test that every output of one snapshot is made from the same frame: one frame is reported, and two outputs
    ///     without options are the same bytes although every frame of the camera is different.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_SeveralOutputs_AreMadeFromTheSameFrame()
    {
        // Arrange: a camera whose every frame has another level, so that two frames would never give equal files
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        source.FrameFactory = index => SyntheticFrames.SolidFrame(64, 48, (byte)(20 + (index % 200)), index);
        var request = new SnapRequest(
            "0",
            [
                new SnapOutput(folder.File("a.png")),
                new SnapOutput(folder.File("b.png")),
                new SnapOutput(folder.File("c.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(32) })
            ])
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: take the pictures
        var result = new CameraSnapper(source).Snap(request);

        // Assert: one frame, three outputs in order, equal bytes for equal options, and the scaled one is smaller
        Assert.Single(result.Frames);
        Assert.Equal(3, result.Outputs.Count);
        Assert.Equal(request.Outputs.Select(output => output.Path), result.Outputs.Select(output => output.Path));
        Assert.Equal(File.ReadAllBytes(folder.File("a.png")), File.ReadAllBytes(folder.File("b.png")));
        Assert.Equal((32, 24), (result.Outputs[2].Width, result.Outputs[2].Height));
        Assert.All(result.Outputs, output => Assert.Equal((64, 48), (output.SourceWidth, output.SourceHeight)));
        Assert.True(Assert.Single(source.Devices).IsDisposed);
    }

    /// <summary>
    ///     Test that a snapshot with no output, too many outputs, or the same file twice is refused before any camera is
    ///     opened.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_BadOutputLists_AreRefusedBeforeOpen()
    {
        // Arrange: a source that records whether it was asked
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        var snapper = new CameraSnapper(source);
        var many = Enumerable.Range(0, CameraSnapper.MaxOutputs + 1).Select(index => new SnapOutput(folder.File($"f{index}.png"))).ToList();

        // Act / Assert: each list is refused, and the source never opened a device
        Assert.Throws<ArgumentException>(() => snapper.Snap(new SnapRequest("0", [])));
        var tooMany = Assert.Throws<ArgumentException>(() => snapper.Snap(new SnapRequest("0", many)));
        var twice = Assert.Throws<ArgumentException>(
            () => snapper.Snap(new SnapRequest("0", [new SnapOutput(folder.File("a.png")), new SnapOutput(folder.File("a.png"))])));
        Assert.Contains("16", tooMany.Message);
        Assert.Contains("more than once", twice.Message);
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that a failing output (a crop outside the frame) refuses the whole snapshot before a file is written.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_OneBadOutput_WritesNoFile()
    {
        // Arrange: a good output and one whose crop does not fit the 64x48 picture
        using var folder = new TempDirectory();
        var request = new SnapRequest(
            "0",
            [
                new SnapOutput(folder.File("good.png")),
                new SnapOutput(folder.File("bad.png"), TestCameras.CropOutput(new CropRectangle(60, 40, 20, 20)))
            ])
        {
            Options = TestCameras.QuickOptions()
        };

        // Act / Assert: the snapshot is refused, and nothing was written
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraSnapper(TestCameras.StreamingSource()).Snap(request));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that the camera <c>all</c> composes every camera into one labeled picture, reports every camera, and
    ///     closes them all.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_AllCameras_ComposesEveryCameraIntoOnePicture()
    {
        // Arrange: two cameras and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.TwoCameraStreamingSource();
        var path = folder.File("room.png");
        var request = new SnapRequest("all", path, new ImageOutputOptions { Scale = ImageScale.FromMaxSize(100) })
        {
            Options = TestCameras.QuickOptions()
        };

        // Act: take the picture
        var result = new CameraSnapper(source).Snap(request);

        // Assert: one composite, no region, both cameras with their indexes, the scale applied, and all devices closed
        var saved = Assert.Single(result.Outputs);
        Assert.Null(saved.Region);
        Assert.Equal(100, Math.Max(saved.Width, saved.Height));
        Assert.Equal(["Alpha", "Beta"], result.Frames.Select(frame => frame.Camera.Name));
        Assert.Equal([0, 1], result.Frames.Select(frame => frame.Camera.Index!.Value));
        using var picture = PngCodec.Load(path);
        Assert.Equal((saved.Width, saved.Height), (picture.Width, picture.Height));
        Assert.Equal(2, source.Devices.Count);
        Assert.All(source.Devices, device => Assert.True(device.IsDisposed));
    }

    /// <summary>
    ///     Test that a region or a grid with the camera <c>all</c> is refused, and that no camera at all is not found.
    /// </summary>
    [Fact]
    public void CameraSnapper_Snap_AllCamerasWithRegionOrWithoutCameras_IsRefused()
    {
        // Arrange: a folder and a source without cameras
        using var folder = new TempDirectory();
        var withCell = new SnapRequest("all", folder.File("a.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("A1") });
        var withGrid = new SnapRequest("ALL", folder.File("b.png"), new ImageOutputOptions { ShowGrid = true });

        // Act / Assert: the region and the grid are refused before a camera is touched, and no camera is not found
        var source = TestCameras.TwoCameraStreamingSource();
        Assert.Throws<ArgumentException>(() => new CameraSnapper(source).Snap(withCell));
        Assert.Throws<ArgumentException>(() => new CameraSnapper(source).Snap(withGrid));
        Assert.Empty(source.Devices);
        Assert.Throws<CameraNotFoundException>(
            () => new CameraSnapper(new FakeCameraSource([])).Snap(new SnapRequest("all", folder.File("c.png"))));
    }

    /// <summary>
    ///     Test that several outputs through the daemon are the very files of the one-shot snapshot, with one frame.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_Snap_SeveralOutputs_IdenticalToOneShotSnapshotWithOneFrame()
    {
        // Arrange: a daemon and a snapper over the same picture, and two outputs
        await using var daemon = TestDaemon.Start(TestCameras.GradientStreamingSource());
        using var folder = new TempDirectory();
        SnapOutput[] Outputs(string prefix) =>
        [
            new SnapOutput(folder.File(prefix + "-glance.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(160), ShowGrid = true }),
            new SnapOutput(folder.File(prefix + "-focus.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4") })
        ];

        // Act: take both ways
        var cold = new CameraSnapper(TestCameras.GradientStreamingSource())
            .Snap(new SnapRequest("0", Outputs("cold")) { Options = TestCameras.QuickOptions() });
        var hot = daemon.Client.Snap(new SnapRequest("0", Outputs("hot")) { Options = TestCameras.QuickOptions() });

        // Assert: the same sizes and regions, the same bytes, and one frame each
        Assert.Single(cold.Frames);
        Assert.Single(hot.Frames);
        for (var index = 0; index < 2; index++)
        {
            Assert.Equal((cold.Outputs[index].Width, cold.Outputs[index].Height, cold.Outputs[index].Region), (hot.Outputs[index].Width, hot.Outputs[index].Height, hot.Outputs[index].Region));
        }

        Assert.Equal(
            await File.ReadAllBytesAsync(folder.File("cold-glance.png"), TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(folder.File("hot-glance.png"), TestContext.Current.CancellationToken));
        Assert.Equal(
            await File.ReadAllBytesAsync(folder.File("cold-focus.png"), TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(folder.File("hot-focus.png"), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Test that the camera <c>all</c> through the daemon composes the cameras that are open in it, and that with
    ///     none open the error says how to open cameras.
    /// </summary>
    [Fact]
    public async Task DaemonSubsystem_Snap_AllCameras_UsesOpenCamerasAndReportsNoneOpen()
    {
        // Arrange: a daemon with two cameras, none open
        await using var daemon = TestDaemon.Start(TestCameras.TwoCameraStreamingSource());
        using var folder = new TempDirectory();
        var request = new SnapRequest("all", folder.File("room.png")) { Options = TestCameras.QuickOptions() };

        // Act: snap all with none open, then open both and snap again
        var none = Assert.Throws<DaemonRequestException>(() => daemon.Client.Snap(request));
        daemon.Client.Open("0", TestCameras.QuickOptions());
        daemon.Client.Open("1", TestCameras.QuickOptions());
        var result = daemon.Client.Snap(request);

        // Assert: the first failed with the kind and the hint, the second composed both cameras without opening one
        Assert.Equal(DaemonErrorKind.NoCameraOpen, none.Kind);
        Assert.Contains("agentvision open --camera", none.Message);
        Assert.Equal(["Alpha", "Beta"], result.Frames.Select(frame => frame.Camera.Name));
        Assert.All(result.Frames, frame => Assert.False(frame.OpenedNow));
        Assert.Null(Assert.Single(result.Outputs).Region);
        Assert.True(File.Exists(folder.File("room.png")));
        Assert.Equal(2, daemon.Source.Devices.Count);
    }
}
