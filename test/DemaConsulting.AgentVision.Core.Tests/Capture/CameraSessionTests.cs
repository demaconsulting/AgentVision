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
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Unit tests for the CameraSession unit (and the CameraFrame it holds): holding the latest frame, the
///     warm-up, thread safety, closing, and device failures.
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
    ///     Test that disposing wakes a snapshot that waits, which then fails with an object-disposed exception.
    /// </summary>
    [Fact]
    public async Task CameraSession_Dispose_WhileWaiting_ThrowsObjectDisposed()
    {
        // Arrange: a session without a frame, and a snapshot that waits on another thread
        var source = TestCameras.Source();
        var session = TestCameras.Open(source);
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
