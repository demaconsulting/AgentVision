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
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;
using DemaConsulting.CanvasNet.Codecs;

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Unit tests for the CameraSession unit (and the CameraFrame it holds): holding the latest frame, the
///     warm-up, thread safety, closing, device failures, and saving a frame as a picture.
/// </summary>
/// <remarks>
///     The tests drive a fake device by hand. Waits use events and generous bounds, and the tests of the warm-up and
///     of stale frames move a manual clock instead of sleeping, so no test depends on how fast the machine is.
/// </remarks>
public class CameraSessionTests
{
    /// <summary>
    ///     The longest a test waits for something that should happen at once, so that a failure is a failed
    ///     test and not a hung test run.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that a snapshot returns the most recent frame.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_AfterFrames_ReturnsLatest()
    {
        // Arrange: a session without warm-up that has received three frames
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        foreach (var index in new long[] { 1, 2, 3 })
        {
            source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(index));
        }

        // Act: take a snapshot
        var frame = session.Snapshot();

        // Assert: it is the last frame, with its data and arrival information
        Assert.Equal(3, frame.Sequence);
        Assert.Equal([(byte)3], frame.EncodedData.ToArray());
        Assert.True(frame.Age >= TimeSpan.Zero);
        Assert.True(frame.CapturedAt <= DateTimeOffset.UtcNow);
        Assert.True(session.IsReady);
    }

    /// <summary>
    ///     Test that repeated snapshots return the same frame until a new one arrives.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_Repeated_ReturnsSameFrameUntilNewArrives()
    {
        // Arrange: a session with one frame
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));

        // Act: take two snapshots, deliver a new frame, and take a third
        var first = session.Snapshot();
        var second = session.Snapshot();
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        var third = session.Snapshot();

        // Assert: the first two are the same frame object, the third is the new frame
        Assert.Same(first, second);
        Assert.Equal(2, third.Sequence);
    }

    /// <summary>
    ///     Test that the session reports its camera and the format that was opened.
    /// </summary>
    [Fact]
    public void CameraSession_Properties_AfterOpen_ReportCameraAndFormat()
    {
        // Arrange / Act: open a session
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);

        // Assert: it knows its camera and its format, is open, and is not ready before the first frame
        Assert.Equal("Fake:0", session.Camera.Id);
        Assert.Equal(source.Cameras[0].Formats[0], session.Format);
        Assert.False(session.IsClosed);
        Assert.False(session.IsReady);
    }

    /// <summary>
    ///     Test that the first snapshot waits for the first frame and returns it when it arrives.
    /// </summary>
    [Fact]
    public async Task CameraSession_Snapshot_FirstFrameArrivesLate_Waits()
    {
        // Arrange: a session with no frame yet, and a snapshot that waits on another thread
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        var waiting = Task.Run(() => session.Snapshot(), TestContext.Current.CancellationToken);

        // Act: deliver the first frame (whether the other thread already waits or not, it must get this frame)
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(7));

        // Assert: the waiting snapshot returns that frame
        var frame = await waiting.WaitAsync(Patience, TestContext.Current.CancellationToken);
        Assert.Equal(7, frame.Sequence);
    }

    /// <summary>
    ///     Test that a camera that delivers no frame gives a timeout with a helpful message.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_NoFrame_ThrowsTimeout()
    {
        // Arrange: a session that waits only 100 ms for the first frame, and never gets one
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(100) };
        using var session = TestCameras.Open(source, options);

        // Act / Assert: the snapshot times out, and the message names the camera
        var exception = Assert.Throws<CameraTimeoutException>(session.Snapshot);
        Assert.Contains("'Fake Camera'", exception.Message);
        Assert.Contains("no frame", exception.Message);
    }

    /// <summary>
    ///     Test that frames inside the warm-up are never served, and a later frame is.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_DarkFramesBeforeWarmUp_ServesLaterFrame()
    {
        // Arrange: a session with a 400 ms warm-up on a clock that the test moves, that receives a "dark" frame at once
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.FromMilliseconds(400), FirstFrameTimeout = TimeSpan.FromSeconds(10) };
        using var session = TestCameras.Open(source, options, time);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        Assert.False(session.IsReady);

        // Act: let the warm-up pass, deliver a "bright" frame, and take a snapshot
        time.Advance(TimeSpan.FromMilliseconds(400));
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        var frame = session.Snapshot();

        // Assert: the frame from after the warm-up is served, never the one from inside it
        Assert.Equal(2, frame.Sequence);
    }

    /// <summary>
    ///     Test that the first snapshot waits for the warm-up and the first frame after it.
    /// </summary>
    [Fact]
    public async Task CameraSession_Snapshot_WaitsThroughWarmUp_ThenReturnsFirstFrameAfterIt()
    {
        // Arrange: a session with a 300 ms warm-up on a clock that the test moves, and a snapshot that waits for the frame
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.FromMilliseconds(300), FirstFrameTimeout = TimeSpan.FromSeconds(10) };
        using var session = TestCameras.Open(source, options, time);
        var waiting = Task.Factory.StartNew(
            session.Snapshot,
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        // Act: deliver a frame inside the warm-up, let the warm-up pass, and deliver the next frame
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        time.Advance(TimeSpan.FromMilliseconds(300));
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        var frame = await waiting.WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: the frame from inside the warm-up was not served, the first one after it was
        Assert.Equal(2, frame.Sequence);
    }

    /// <summary>
    ///     Test that with no warm-up the first frame is served.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_ZeroWarmUp_ServesFirstFrame()
    {
        // Arrange: a session without warm-up
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);

        // Act: deliver one frame and take a snapshot
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        var frame = session.Snapshot();

        // Assert: the first frame is served
        Assert.Equal(1, frame.Sequence);
    }

    /// <summary>
    ///     Test that many threads can take snapshots while frames arrive.
    /// </summary>
    [Fact]
    public async Task CameraSession_Snapshot_ManyThreads_NoExceptionsAndValidFrames()
    {
        // Arrange: a session with one frame, and a camera thread that keeps delivering frames
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        using var stop = new CancellationTokenSource();
        var camera = Task.Run(
            () =>
            {
                long index = 2;
                while (!stop.IsCancellationRequested)
                {
                    source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(index % 200));
                    index++;
                    Thread.Yield();
                }
            },
            TestContext.Current.CancellationToken);

        // Act: eight threads take 500 snapshots each; the producer is always stopped, even when a snapshot or the
        // wait fails, so that no background task outlives the test
        List<List<CameraFrame>> results;
        try
        {
            var workers = Enumerable.Range(0, 8)
                .Select(_ => Task.Run(
                    () => Enumerable.Range(0, 500).Select(_ => session.Snapshot()).ToList(),
                    TestContext.Current.CancellationToken))
                .ToArray();
            results = (await Task.WhenAll(workers).WaitAsync(Patience, TestContext.Current.CancellationToken)).ToList();
        }
        finally
        {
            await stop.CancelAsync();
            await camera.WaitAsync(Patience, CancellationToken.None);
        }

        // Assert: every snapshot of every thread returned a frame with data
        Assert.All(results.SelectMany(frames => frames), frame => Assert.Equal(1, frame.EncodedData.Length));
    }

    /// <summary>
    ///     Test that disposing twice stops the device once.
    /// </summary>
    [Fact]
    public void CameraSession_Dispose_Twice_DisposesDeviceOnce()
    {
        // Arrange: an open session
        var source = TestCameras.Source();
        var session = TestCameras.Open(source);

        // Act: dispose it twice
        session.Dispose();
        session.Dispose();

        // Assert: the device was stopped exactly once, and the session reports that it is closed
        Assert.Equal(1, source.LastDevice.DisposeCount);
        Assert.True(session.IsClosed);
    }

    /// <summary>
    ///     Test that a concurrent disposer returns only after the first disposer has stopped the device.
    /// </summary>
    [Fact]
    public async Task CameraSession_Dispose_Concurrent_EveryCallerWaitsForTheDeviceToStop()
    {
        // Arrange: a session whose device holds its disposal until the test lets go
        var source = TestCameras.Source();
        var session = TestCameras.Open(source);
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        source.LastDevice.DisposeAction = () =>
        {
            entered.Set();
            release.Wait(Patience);
        };

        // Act: the first disposer is inside the device's disposal, and a second one disposes meanwhile
        var first = Task.Run(session.Dispose, TestContext.Current.CancellationToken);
        Assert.True(entered.Wait(Patience, TestContext.Current.CancellationToken));
        var second = Task.Run(session.Dispose, TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);

        // Assert: the second disposer has not returned while the device is still stopping, and both return after it
        Assert.False(second.IsCompleted);
        release.Set();
        await Task.WhenAll(first, second).WaitAsync(Patience, TestContext.Current.CancellationToken);
        Assert.Equal(1, source.LastDevice.DisposeCount);
        Assert.True(session.IsClosed);
    }

    /// <summary>
    ///     Test that a frame that is being published when disposal starts is not left behind as the latest frame.
    /// </summary>
    [Fact]
    public async Task CameraSession_Dispose_FramePublishInFlight_NoFrameIsServedAfterwards()
    {
        // Arrange: a session whose clock can hold a frame in the middle of its publication
        var clock = new HoldingTimeProvider();
        var source = TestCameras.Source();
        var session = TestCameras.Open(source, timeProvider: clock);
        clock.Arm();
        var publishing = Task.Run(() => source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1)), TestContext.Current.CancellationToken);
        Assert.True(clock.Entered.Wait(Patience, TestContext.Current.CancellationToken));

        // Act: disposal starts while the frame is in flight, and then the frame's publication finishes
        var disposing = Task.Run(session.Dispose, TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        clock.Release();
        await Task.WhenAll(publishing, disposing).WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: the session is closed and holds no frame, so nothing can be served after the disposal
        Assert.True(session.IsClosed);
        Assert.False(session.IsReady);
        Assert.Null(session.LastFrameAge);
        Assert.Throws<ObjectDisposedException>(session.Snapshot);
    }

    /// <summary>
    ///     A clock that can hold the caller of <c>GetUtcNow</c>, which the session calls while it publishes a frame.
    /// </summary>
    private sealed class HoldingTimeProvider : TimeProvider
    {
        /// <summary>
        ///     Whether the next <c>GetUtcNow</c> call is held.
        /// </summary>
        private volatile bool _armed;

        /// <summary>
        ///     Gets the event that is set when a caller is held.
        /// </summary>
        public ManualResetEventSlim Entered { get; } = new(false);

        /// <summary>
        ///     Gets the event that lets the held caller go.
        /// </summary>
        private ManualResetEventSlim Released { get; } = new(false);

        /// <summary>
        ///     Holds the next <c>GetUtcNow</c> call.
        /// </summary>
        public void Arm() => _armed = true;

        /// <summary>
        ///     Lets the held caller go.
        /// </summary>
        public void Release() => Released.Set();

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
        {
            if (_armed)
            {
                _armed = false;
                Entered.Set();
                Released.Wait(TimeSpan.FromSeconds(30));
            }

            return base.GetUtcNow();
        }
    }

    /// <summary>
    ///     Test that disposing wakes a snapshot that waits, which then fails with an object-disposed exception.
    /// </summary>
    [Fact]
    public async Task CameraSession_Dispose_WhileWaiting_ThrowsObjectDisposed()
    {
        // Arrange: a session without a frame, and a snapshot that waits on another thread
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        var waiting = Task.Run(session.Snapshot, TestContext.Current.CancellationToken);

        // Act: dispose the session
        session.Dispose();

        // Assert: the waiting snapshot fails with an object-disposed exception, and does not wait for the timeout
        await Assert.ThrowsAsync<ObjectDisposedException>(() => waiting.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Test that frames after disposal are ignored and snapshots fail.
    /// </summary>
    [Fact]
    public void CameraSession_Dispose_AfterDispose_FramesIgnoredAndSnapshotFails()
    {
        // Arrange: a session with a frame, which is then disposed
        var source = TestCameras.Source();
        var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        var kept = session.Snapshot();
        session.Dispose();

        // Act: a late frame arrives
        var exception = Record.Exception(() => source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2)));

        // Assert: the late frame does no harm, the session is not ready, snapshots fail, and the earlier frame is still valid
        Assert.Null(exception);
        Assert.False(session.IsReady);
        Assert.Throws<ObjectDisposedException>(session.Snapshot);
        Assert.Equal([(byte)1], kept.EncodedData.ToArray());
    }

    /// <summary>
    ///     Test that a device failure makes snapshots fail with a disconnected exception that carries the cause.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_DeviceFaulted_ThrowsDisconnected()
    {
        // Arrange: a session with a frame, and a device that then reports a failure
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        var cause = new IOException("the cable is gone");
        source.LastDevice.Fault(cause);

        // Act / Assert: snapshots fail, with the cause attached and in the message
        var exception = Assert.Throws<CameraDisconnectedException>(session.Snapshot);
        Assert.Same(cause, exception.InnerException);
        Assert.Contains("the cable is gone", exception.Message);
        Assert.Contains("'Fake Camera'", exception.Message);
    }

    /// <summary>
    ///     Test that a failure that arrives while a snapshot waits ends the wait.
    /// </summary>
    [Fact]
    public async Task CameraSession_Snapshot_FaultWhileWaiting_ThrowsDisconnected()
    {
        // Arrange: a session without a frame, and a snapshot that waits on another thread
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        var waiting = Task.Run(session.Snapshot, TestContext.Current.CancellationToken);

        // Act: the device fails
        source.LastDevice.Fault(new IOException("failure"));

        // Assert: the waiting snapshot fails with a disconnected exception
        await Assert.ThrowsAsync<CameraDisconnectedException>(() => waiting.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Test that a camera that stops delivering frames is reported as disconnected after the stale limit.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_FramesStop_ThrowsDisconnectedAfterStaleTimeout()
    {
        // Arrange: a session that treats a frame older than 100 ms as stale, on a clock that the test moves, with one frame
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, StaleFrameTimeout = TimeSpan.FromMilliseconds(100) };
        using var session = TestCameras.Open(source, options, time);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));

        // Act: let the frame become stale
        time.Advance(TimeSpan.FromMilliseconds(300));

        // Assert: the snapshot reports a disconnected camera instead of serving the old frame
        var exception = Assert.Throws<CameraDisconnectedException>(session.Snapshot);
        Assert.Contains("no new frame", exception.Message);
    }

    /// <summary>
    ///     Test that a frame decodes to an image when its data is a real picture.
    /// </summary>
    [Fact]
    public void CameraFrame_ToImage_JpegFrame_ReturnsImageOfFrameSize()
    {
        // Arrange: a session that received a real JPEG frame
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var frame = session.Snapshot();

        // Act: decode the frame twice
        using var first = frame.ToImage();
        using var second = frame.ToImage();

        // Assert: both images have the frame's size and are independent objects
        Assert.Equal((64, 48), (first.Width, first.Height));
        Assert.NotSame(first, second);
    }

    /// <summary>
    ///     Test that a frame with damaged data reports invalid data when it is decoded.
    /// </summary>
    [Fact]
    public void CameraFrame_ToImage_DamagedFrame_ThrowsInvalidData()
    {
        // Arrange: a session whose latest frame is not a picture
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        var frame = session.Snapshot();

        // Act / Assert: decoding fails with invalid data
        Assert.Throws<InvalidDataException>(frame.ToImage);
    }

    /// <summary>
    ///     Test that saving a frame to a PNG path writes the picture and returns its path, size, region, and brightness.
    /// </summary>
    [Fact]
    public void CameraFrame_Save_PngPath_WritesTheFrameAndReturnsItsSize()
    {
        // Arrange: a session that received a mid-gray 64x48 frame, and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var frame = session.Snapshot();

        // Act: save the frame without options
        var saved = frame.Save(folder.File("frame.png"));

        // Assert: the result describes the whole frame, and the file has that size
        Assert.Equal(folder.File("frame.png"), saved.Path);
        Assert.Equal((64, 48), (saved.Width, saved.Height));
        Assert.Equal(new CropRectangle(0, 0, 64, 48), saved.Region);
        Assert.Equal((64, 48), (saved.SourceWidth, saved.SourceHeight));
        Assert.InRange(saved.MeanBrightness, 0.45, 0.55);
        using var file = PngCodec.Load(folder.File("frame.png"));
        Assert.Equal((64, 48), (file.Width, file.Height));
    }

    /// <summary>
    ///     Test that the extension of the path chooses the format of the file, in any letter case.
    /// </summary>
    /// <param name="extension">The extension of the file.</param>
    /// <param name="signature">The bytes that every file of the format starts with, as hexadecimal text.</param>
    [Theory]
    [InlineData(".png", "89504E47")]
    [InlineData(".PNG", "89504E47")]
    [InlineData(".jpg", "FFD8")]
    [InlineData(".jpeg", "FFD8")]
    [InlineData(".bmp", "424D")]
    public void CameraFrame_Save_Extension_ChoosesTheFileFormat(string extension, string signature)
    {
        // Arrange: a session that received a real frame, and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var frame = session.Snapshot();

        // Act: save the frame under a name with the extension
        frame.Save(folder.File("frame" + extension));

        // Assert: the file starts with the signature of the format
        var bytes = File.ReadAllBytes(folder.File("frame" + extension));
        Assert.StartsWith(signature, Convert.ToHexString(bytes), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the options select the region, scale the picture, and draw the grid, and that the result reports
    ///     what the picture shows.
    /// </summary>
    [Fact]
    public void CameraFrame_Save_WithOptions_AppliesRegionScaleAndGrid()
    {
        // Arrange: a 320x240 gradient frame (the 8x6 grid has cells of 40x40 pixels), and a folder
        using var folder = new TempDirectory();
        var source = TestCameras.GradientStreamingSource();
        using var session = TestCameras.Open(source);
        var frame = session.Snapshot();
        var region = ImageRegion.FromCells("C3:D4");

        // Act: save the block of cells at full size, scaled to half, and scaled with the grid drawn
        var full = frame.Save(folder.File("full.png"), new ImageOutputOptions { Region = region });
        var half = frame.Save(folder.File("half.png"), new ImageOutputOptions { Region = region, Scale = ImageScale.FromMaxSize(40) });
        var grid = frame.Save(folder.File("grid.png"), new ImageOutputOptions { Region = region, Scale = ImageScale.FromMaxSize(40), ShowGrid = true });

        // Assert: the region is reported in full-frame pixels, the scale shrinks the picture, and the grid changes
        // the pixels but not the brightness, which is measured before it is drawn
        Assert.Equal((80, 80), (full.Width, full.Height));
        Assert.Equal(new CropRectangle(80, 80, 80, 80), full.Region);
        Assert.Equal((40, 40), (half.Width, half.Height));
        Assert.Equal(new CropRectangle(80, 80, 80, 80), half.Region);
        Assert.Equal((320, 240), (half.SourceWidth, half.SourceHeight));
        Assert.Equal(half.MeanBrightness, grid.MeanBrightness);
        using var plain = PngCodec.Load(folder.File("half.png"));
        using var gridded = PngCodec.Load(folder.File("grid.png"));
        Assert.NotEmpty(ImagePixels.Differences(plain, gridded));
    }

    /// <summary>
    ///     Test that several pictures of one frame are saved with their own options from one decode, that the pictures
    ///     report their brightness, and that a mistake in any output is reported before anything is written.
    /// </summary>
    [Fact]
    public void CameraFrame_SaveAll_SeveralOutputs_SavesEachWithItsOptionsAndChecksFirst()
    {
        // Arrange: a 320x240 gradient frame and a folder
        using var folder = new TempDirectory();
        using var session = TestCameras.Open(TestCameras.GradientStreamingSource());
        var frame = session.Snapshot();

        // Act: an overview and a detail of the same frame in one call
        var saved = frame.SaveAll(
        [
            (folder.File("overview.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(160) }),
            (folder.File("detail.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4") }),
            (folder.File("whole.jpg"), null)
        ]);

        // Assert: one description per file, in order, each made with its own options from the same frame
        Assert.Equal([folder.File("overview.png"), folder.File("detail.png"), folder.File("whole.jpg")], saved.Select(info => info.Path));
        Assert.Equal((160, 120), (saved[0].Width, saved[0].Height));
        Assert.Equal((80, 80), (saved[1].Width, saved[1].Height));
        Assert.Equal((320, 240), (saved[2].Width, saved[2].Height));
        Assert.All(saved, info => Assert.Equal((320, 240), (info.SourceWidth, info.SourceHeight)));
        Assert.All(saved, info => Assert.True(File.Exists(info.Path)));
        Assert.All(saved, info => Assert.False(info.IsDark));

        // A bad extension in the second output means that nothing is written for the first either
        var extra = folder.File("extra.png");
        Assert.Throws<ArgumentException>(() => frame.SaveAll([(extra, null), (folder.File("bad.gif"), null)]));
        Assert.False(File.Exists(extra));
        Assert.Throws<ArgumentNullException>(() => frame.SaveAll(null!));
    }

    /// <summary>
    ///     Test that a saved picture reports whether it is very dark, from its brightness and the dark threshold.
    /// </summary>
    /// <param name="level">The gray level of the frames.</param>
    /// <param name="expectedDark">Whether the saved picture counts as very dark.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(200, false)]
    public void SavedImageInfo_IsDark_FollowsMeanBrightness(byte level, bool expectedDark)
    {
        // Arrange: a camera whose frames have one gray level
        using var folder = new TempDirectory();
        using var session = TestCameras.Open(TestCameras.StreamingSource(level));

        // Act: save one frame
        var saved = session.Snapshot().Save(folder.File("frame.png"));

        // Assert: the flag agrees with the library's own test of the brightness
        Assert.Equal(expectedDark, saved.IsDark);
        Assert.Equal(CameraImage.IsDark(saved.MeanBrightness), saved.IsDark);
    }

    /// <summary>
    ///     Test that an unsupported extension, an empty path, and invalid options are reported before the frame is
    ///     decoded.
    /// </summary>
    [Fact]
    public void CameraFrame_Save_UnsupportedExtension_ThrowsBeforeDecoding()
    {
        // Arrange: a frame that cannot be decoded, so that a decode would throw InvalidDataException
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        var frame = session.Snapshot();
        var badGrid = new ImageOutputOptions { Grid = default };

        // Act / Assert: each mistake is an argument error, which proves that the decode was never attempted
        var extension = Assert.Throws<ArgumentException>(() => frame.Save(folder.File("frame.gif")));
        Assert.Contains(".png, .jpg, .jpeg, or .bmp", extension.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => frame.Save("  "));
        Assert.Throws<ArgumentNullException>(() => frame.Save(null!));
        Assert.Throws<ArgumentException>(() => frame.Save(folder.File("frame.png"), badGrid));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that no file stays open after a save, whether it succeeded or failed, so the file can be replaced and
    ///     deleted at once.
    /// </summary>
    [Fact]
    public void CameraFrame_Save_AnyOutcome_ReleasesTheFile()
    {
        // Arrange: a good frame, a damaged frame, and a folder with an existing picture
        using var folder = new TempDirectory();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var good = session.Snapshot();
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        var damaged = session.Snapshot();
        var outside = TestCameras.CropOutput(new CropRectangle(60, 40, 10, 10));

        // Act: save over the same name successfully, then fail by a region outside the frame and by damaged data
        good.Save(folder.File("frame.png"));
        good.Save(folder.File("frame.png"));
        Assert.Throws<ArgumentOutOfRangeException>(() => good.Save(folder.File("frame.png"), outside));
        Assert.Throws<InvalidDataException>(() => damaged.Save(folder.File("other.png")));

        // Assert: the file is not held open (it can be opened exclusively and deleted), a failed save created no file
        using (var stream = new FileStream(folder.File("frame.png"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.True(stream.Length > 0);
        }

        File.Delete(folder.File("frame.png"));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    /// <summary>
    ///     Test that the statistics count every frame, warm-up frames included, and that the age of the latest served
    ///     frame is unknown before the first one.
    /// </summary>
    [Fact]
    public void CameraSession_Statistics_FramesDuringAndAfterWarmUp_CountedAndAgeUnknownBeforeFirst()
    {
        // Arrange: a session with a long warm-up, so that the first frames are discarded, on a clock that the test moves
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var options = new CameraOpenOptions { WarmUp = TimeSpan.FromHours(1) };
        using var session = new CameraOpener(source, time).Open("0", options);

        // Act: deliver three frames that the warm-up discards
        foreach (var index in new long[] { 1, 2, 3 })
        {
            source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(index));
        }

        // Assert: the frames are counted, no frame is served yet, and the camera was opened at the start time
        Assert.Equal(3, session.FramesReceived);
        Assert.Null(session.LastFrameAge);
        Assert.False(session.IsReady);
        Assert.Equal(ManualTimeProvider.Start, session.OpenedAt);
    }

    /// <summary>
    ///     Test that the age of the latest frame is reported once a frame is served, and that the statistics stop
    ///     after the session is closed.
    /// </summary>
    [Fact]
    public void CameraSession_Statistics_ServedFrameThenDispose_AgeReportedThenFrozen()
    {
        // Arrange: a session without warm-up that received two frames, on a clock that the test moves
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        var session = TestCameras.Open(source, timeProvider: time);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        time.Advance(TimeSpan.FromSeconds(2));

        // Act: read the statistics, dispose, and deliver a late frame
        var age = session.LastFrameAge;
        var frames = session.FramesReceived;
        session.Dispose();
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(3));

        // Assert: the age was the time since the latest frame, the count was two, and neither moved after the disposal
        Assert.Equal(TimeSpan.FromSeconds(2), age);
        Assert.Equal(2, frames);
        Assert.Equal(2, session.FramesReceived);
        Assert.Null(session.LastFrameAge);
    }

    /// <summary>
    ///     Test that the age of a frame counts from the moment the frame arrived in the process, not from the moment of
    ///     the snapshot, and that the age and the capture time come from the clock that was injected, so that no
    ///     wall-clock time is involved.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_FrameArrivedBeforeSnapshot_AgeCountsFromArrivalNotFromSnapshot()
    {
        // Arrange: a session without warm-up on a clock that the test moves, and a frame that arrives at the start
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source, timeProvider: time);
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));

        // Act: let 230 ms pass before the caller asks for the snapshot, as when a caller is busy with something else
        time.Advance(TimeSpan.FromMilliseconds(230));
        var frame = session.Snapshot();

        // Assert: the frame is as old as the time since it arrived, and it was captured at the start of the clock
        Assert.Equal(TimeSpan.FromMilliseconds(230), frame.Age);
        Assert.Equal(ManualTimeProvider.Start, frame.CapturedAt);
    }

    /// <summary>
    ///     Test that the age of a frame keeps growing while the caller works with it, for example decoding it, and that
    ///     the capture time stays where it was, so the age must be read right after the snapshot to judge freshness.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_CallerWorkAfterwards_AgeGrowsWithClockButCapturedAtIsFixed()
    {
        // Arrange: a session without warm-up that holds one real picture, on a clock that the test moves
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source, timeProvider: time);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 128, 1));
        var frame = session.Snapshot();
        var ageAtSnapshot = frame.Age;

        // Act: the caller decodes the frame, which takes 350 ms on the clock, and then saves it, which takes 270 ms more
        using var image = frame.ToImage();
        time.Advance(TimeSpan.FromMilliseconds(350));
        var ageAfterDecode = frame.Age;
        time.Advance(TimeSpan.FromMilliseconds(270));
        var ageAfterSave = frame.Age;

        // Assert: the age was zero at the snapshot and grew with the clock only, and the capture time never moved
        Assert.Equal(TimeSpan.Zero, ageAtSnapshot);
        Assert.Equal(TimeSpan.FromMilliseconds(350), ageAfterDecode);
        Assert.Equal(TimeSpan.FromMilliseconds(620), ageAfterSave);
        Assert.Equal(ManualTimeProvider.Start, frame.CapturedAt);
    }

    /// <summary>
    ///     Test that frames are not queued: the snapshot serves the newest frame of a burst, its age counts from its own
    ///     arrival, and a frame that arrives after a snapshot is served with age zero while the clock has not moved.
    /// </summary>
    [Fact]
    public void CameraSession_Snapshot_BurstThenNewFrame_ServesNewestWithAgeFromItsOwnArrival()
    {
        // Arrange: a session without warm-up on a clock that the test moves
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var session = TestCameras.Open(source, timeProvider: time);

        // Act: three frames arrive 10 ms apart, and 5 ms after the last one the caller takes a snapshot
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(1));
        time.Advance(TimeSpan.FromMilliseconds(10));
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(2));
        time.Advance(TimeSpan.FromMilliseconds(10));
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(3));
        time.Advance(TimeSpan.FromMilliseconds(5));
        var newest = session.Snapshot();

        // A new frame arrives without the clock moving, and the caller takes another snapshot
        source.LastDevice.Emit(SyntheticFrames.OpaqueFrame(4));
        var fresh = session.Snapshot();

        // Assert: the burst was not queued, the newest frame is 5 ms old, and the fresh frame has age zero
        Assert.Equal(3, newest.Sequence);
        Assert.Equal(TimeSpan.FromMilliseconds(5), newest.Age);
        Assert.Equal(ManualTimeProvider.Start + TimeSpan.FromMilliseconds(20), newest.CapturedAt);
        Assert.Equal(4, fresh.Sequence);
        Assert.Equal(TimeSpan.Zero, fresh.Age);
    }
}
