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
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="CameraRegistry"/>: single-flight opening, independent cameras, closing, eviction,
///     the camera list cache, and the status snapshot, with fake cameras and no pipe.
/// </summary>
public class CameraRegistryTests
{
    /// <summary>
    ///     The longest a test waits for something that should happen at once.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Test that many simultaneous requests for one camera open it exactly once.
    /// </summary>
    [Fact]
    public async Task CameraRegistry_GetOrOpen_ConcurrentRequestsForOneCamera_OpensOnce()
    {
        // Arrange: a registry over a streaming camera, and 20 requests that start together
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        using var start = new ManualResetEventSlim(false);
        var requests = Enumerable.Range(0, 20)
            .Select(_ => Task.Factory.StartNew(
                () =>
                {
                    start.Wait(Patience);
                    return registry.GetOrOpen("0", TestCameras.QuickOptions());
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default))
            .ToList();

        // Act: release them all at once
        start.Set();
        var results = await Task.WhenAll(requests);

        // Assert: one device was opened, every request got the same session, and exactly one request opened it
        Assert.Single(source.Devices);
        Assert.Single(results.Select(result => result.Session).Distinct());
        Assert.Equal(1, results.Count(result => !result.AlreadyOpen));
    }

    /// <summary>
    ///     Test that two cameras open in parallel: the open of one that waits does not hold up the other.
    /// </summary>
    [Fact]
    public async Task CameraRegistry_GetOrOpen_TwoCameras_OpenIndependentlyAndInParallel()
    {
        // Arrange: a source whose camera "a" cannot finish opening until camera "b" has opened
        using var bOpened = new ManualResetEventSlim(false);
        var inner = TestCameras.TwoCameraStreamingSource();
        var source = new GatedSource(inner, bOpened);
        using var registry = new CameraRegistry(source);

        // Act: ask for "a" first (it blocks inside the source), then for "b"
        var opensA = Task.Run(() => registry.GetOrOpen("Fake:a", TestCameras.QuickOptions()));
        await source.OpeningA.WaitAsync(Patience, TestContext.Current.CancellationToken);
        var opensB = Task.Run(() => registry.GetOrOpen("Fake:b", TestCameras.QuickOptions()));
        var results = await Task.WhenAll(opensA, opensB).WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert: both opened, which is only possible when the opens overlapped
        Assert.Equal(2, inner.Devices.Count);
        Assert.Equal("Fake:a", results[0].Session.Camera.Id);
        Assert.Equal("Fake:b", results[1].Session.Camera.Id);
    }

    /// <summary>
    ///     Test that asking again for an open camera returns its session without enumerating devices.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_AlreadyOpen_ReturnsSameSessionWithoutEnumerating()
    {
        // Arrange: an open camera
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        var first = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var calls = source.CallCount;

        // Act: ask again, by index and by name
        var byIndex = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var byName = registry.GetOrOpen("fake camera", TestCameras.QuickOptions());

        // Assert: the same session, reported as already open, and the devices were not listed again
        Assert.Same(first.Session, byIndex.Session);
        Assert.Same(first.Session, byName.Session);
        Assert.True(byIndex.AlreadyOpen);
        Assert.False(first.AlreadyOpen);
        Assert.Equal(calls, source.CallCount);
        Assert.Single(source.Devices);
    }

    /// <summary>
    ///     Test that options are ignored for a camera that is already open.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_AlreadyOpenWithOtherOptions_KeepsFirstFormat()
    {
        // Arrange: a camera with two formats, opened with the small one
        var camera = new CameraInfo(
            "Fake:0",
            "Two Formats",
            "Two Formats",
            "Fake",
            [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 30)]);
        var source = new FakeCameraSource([camera]);
        using var registry = new CameraRegistry(source);
        var small = new CameraOpenOptions { Width = 32, Height = 24, WarmUp = TimeSpan.Zero };
        var large = new CameraOpenOptions { Width = 64, Height = 48, WarmUp = TimeSpan.Zero };

        // Act: open with the small format, then ask for the large one
        var first = registry.GetOrOpen("0", small);
        var second = registry.GetOrOpen("0", large);

        // Assert: the camera keeps streaming in the first format
        Assert.Equal(32, first.Session.Format.Width);
        Assert.Equal(32, second.Session.Format.Width);
        Assert.True(second.AlreadyOpen);
    }

    /// <summary>
    ///     Test that the index of the camera in the camera list is reported.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_ByName_ReportsIndexOfTheListing()
    {
        // Arrange: two cameras
        using var registry = new CameraRegistry(TestCameras.TwoCameraStreamingSource());

        // Act: open the second by name
        var opened = registry.GetOrOpen("beta", TestCameras.QuickOptions());

        // Assert: the index is its place in the listing
        Assert.Equal(1, opened.Index);
    }

    /// <summary>
    ///     Test that a camera that nobody listed before is found after the list is read again.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_CameraAttachedLater_IsFoundAfterListRefresh()
    {
        // Arrange: a registry that has listed one camera and opened it
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Act: a second camera is attached, and the registry is asked for it by name
        source.Cameras = [TestCameras.Camera(), TestCameras.Camera("Fake:new", "Newcomer")];
        var opened = registry.GetOrOpen("Newcomer", TestCameras.QuickOptions());

        // Assert: the cached list missed, the list was read again, and the new camera is open
        Assert.Equal("Fake:new", opened.Session.Camera.Id);
        Assert.Equal(2, source.Devices.Count);
    }

    /// <summary>
    ///     Test that an unknown camera and an empty selector are reported with the documented exceptions.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_UnknownOrEmptySelector_ThrowsDocumentedExceptions()
    {
        // Arrange: a registry over one camera
        using var registry = new CameraRegistry(TestCameras.StreamingSource());

        // Act / Assert: nothing matches, and an empty selector is invalid
        Assert.Throws<CameraNotFoundException>(() => registry.GetOrOpen("99", TestCameras.QuickOptions()));
        Assert.Throws<CameraNotFoundException>(() => registry.GetOrOpen("No Such Camera", TestCameras.QuickOptions()));
        Assert.Throws<ArgumentException>(() => registry.GetOrOpen(" ", TestCameras.QuickOptions()));
        Assert.Throws<ArgumentNullException>(() => registry.GetOrOpen(null!, TestCameras.QuickOptions()));
    }

    /// <summary>
    ///     Test that a camera that fails to open leaves nothing behind and can be opened later.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_OpenFails_LeavesNothingOpenAndCanRetry()
    {
        // Arrange: a source that cannot open its camera
        var source = TestCameras.StreamingSource();
        source.OpenFailure = new CameraOpenException("busy");
        using var registry = new CameraRegistry(source);

        // Act: fail once, then let the camera open
        Assert.Throws<CameraOpenException>(() => registry.GetOrOpen("0", TestCameras.QuickOptions()));
        var statusAfterFailure = registry.GetStatus();
        source.OpenFailure = null;
        var opened = registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Assert: the failure left no session, and the retry works
        Assert.Empty(statusAfterFailure);
        Assert.False(opened.AlreadyOpen);
    }

    /// <summary>
    ///     Test that the open sessions are listed in index order and that a camera that is not open is not listed.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOpenSessions_TwoCamerasOneOpen_ListsOnlyTheOpenOneWithItsIndex()
    {
        // Arrange: two cameras, of which only the second is opened
        using var registry = new CameraRegistry(TestCameras.TwoCameraStreamingSource());
        var none = registry.GetOpenSessions();
        registry.GetOrOpen("Beta", TestCameras.QuickOptions()).Session.Snapshot();
        var one = registry.GetOpenSessions();
        registry.GetOrOpen("Alpha", TestCameras.QuickOptions()).Session.Snapshot();

        // Act: list the sessions with both open
        var both = registry.GetOpenSessions();

        // Assert: none, then the second camera with index 1, then both in index order
        Assert.Empty(none);
        Assert.Equal(1, Assert.Single(one).Index);
        Assert.Equal([0, 1], both.Select(opened => opened.Index!.Value));
        Assert.All(both, opened => Assert.True(opened.AlreadyOpen));
    }

    /// <summary>
    ///     Test that invalid options are rejected when a camera has to be opened.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_InvalidOptions_ThrowsAndOpensNothing()
    {
        // Arrange: a registry and options with a negative width
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);

        // Act / Assert: the options are checked before the camera is touched
        Assert.Throws<ArgumentOutOfRangeException>(
            () => registry.GetOrOpen("0", new CameraOpenOptions { Width = -1 }));
        Assert.Empty(source.Devices);
    }

    /// <summary>
    ///     Test that closing one camera stops its device and leaves the other camera streaming.
    /// </summary>
    [Fact]
    public void CameraRegistry_Close_OneOfTwoCameras_LeavesOtherStreaming()
    {
        // Arrange: two open cameras
        var source = TestCameras.TwoCameraStreamingSource();
        using var registry = new CameraRegistry(source);
        var alpha = registry.GetOrOpen("Fake:a", TestCameras.QuickOptions());
        var beta = registry.GetOrOpen("Fake:b", TestCameras.QuickOptions());

        // Act: close the first
        var closed = registry.Close("Alpha");

        // Assert: its device stopped, the second did not, and only the second is in the status
        Assert.NotNull(closed);
        Assert.Equal("Fake:a", closed.Camera.Id);
        Assert.True(alpha.Session.IsClosed);
        Assert.False(beta.Session.IsClosed);
        Assert.Equal(1, source.Devices.Count(device => device.IsDisposed));
        Assert.Equal("Fake:b", Assert.Single(registry.GetStatus()).Camera.Id);
    }

    /// <summary>
    ///     Test that closing a camera that is not open reports nothing, and an unknown camera is an error.
    /// </summary>
    [Fact]
    public void CameraRegistry_Close_NotOpenOrUnknown_ReturnsNullOrThrows()
    {
        // Arrange: a registry with one camera that was never opened
        using var registry = new CameraRegistry(TestCameras.StreamingSource());

        // Act / Assert: known but not open is null; unknown is an error
        Assert.Null(registry.Close("0"));
        Assert.Throws<CameraNotFoundException>(() => registry.Close("7"));
        Assert.Throws<ArgumentNullException>(() => registry.Close(null!));
    }

    /// <summary>
    ///     Test that a camera that was closed can be opened again.
    /// </summary>
    [Fact]
    public void CameraRegistry_Close_ThenGetOrOpen_OpensANewSession()
    {
        // Arrange: an open camera that is closed
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        var first = registry.GetOrOpen("0", TestCameras.QuickOptions());
        registry.Close("0");

        // Act: ask for it again
        var second = registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Assert: a new session on a new device
        Assert.NotSame(first.Session, second.Session);
        Assert.False(second.AlreadyOpen);
        Assert.Equal(2, source.Devices.Count);
    }

    /// <summary>
    ///     Test that closing everything is idempotent and stops every device exactly once.
    /// </summary>
    [Fact]
    public void CameraRegistry_CloseAll_TwiceWithTwoCameras_ClosesOnceAndSecondIsEmpty()
    {
        // Arrange: two open cameras
        var source = TestCameras.TwoCameraStreamingSource();
        using var registry = new CameraRegistry(source);
        registry.GetOrOpen("Fake:a", TestCameras.QuickOptions());
        registry.GetOrOpen("Fake:b", TestCameras.QuickOptions());

        // Act: close all, twice
        var first = registry.CloseAll();
        var second = registry.CloseAll();

        // Assert: both closed in listing order, nothing the second time, every device stopped once
        Assert.Equal(new[] { "Fake:a", "Fake:b" }, first.Select(camera => camera.Camera.Id));
        Assert.Empty(second);
        Assert.All(source.Devices, device => Assert.Equal(1, device.DisposeCount));
        Assert.Empty(registry.GetStatus());
    }

    /// <summary>
    ///     Test that a session that lost its camera is evicted, so that the next request opens the camera afresh.
    /// </summary>
    [Fact]
    public void CameraRegistry_Evict_FaultedSession_NextGetOrOpenOpensAgain()
    {
        // Arrange: an open camera whose device fails
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        var first = registry.GetOrOpen("0", TestCameras.QuickOptions());
        source.LastDevice.Fault(new InvalidOperationException("unplugged"));
        Assert.Throws<CameraDisconnectedException>(() => first.Session.Snapshot());

        // Act: evict the failed session and ask again
        registry.Evict(first.Session);
        var second = registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Assert: the old device is stopped and a new one streams
        Assert.True(first.Session.IsClosed);
        Assert.False(second.AlreadyOpen);
        Assert.Equal(2, source.Devices.Count);
        Assert.Equal(1, source.Devices[0].DisposeCount);
    }

    /// <summary>
    ///     Test that evicting a session that was already replaced does not remove the replacement.
    /// </summary>
    [Fact]
    public void CameraRegistry_Evict_ReplacedSession_KeepsTheNewSession()
    {
        // Arrange: a session that was evicted and replaced
        var source = TestCameras.StreamingSource();
        using var registry = new CameraRegistry(source);
        var old = registry.GetOrOpen("0", TestCameras.QuickOptions());
        registry.Evict(old.Session);
        var replacement = registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Act: a slow request evicts the old session once more
        registry.Evict(old.Session);

        // Assert: the replacement is untouched
        Assert.False(replacement.Session.IsClosed);
        Assert.Single(registry.GetStatus());
        Assert.Throws<ArgumentNullException>(() => registry.Evict(null!));
    }

    /// <summary>
    ///     Test that the status shows what a person needs to see: the camera, its format, since when it is open, how
    ///     many frames came, and how fresh the latest one is.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetStatus_StreamingCamera_ReportsOpenedAtFramesAndAge()
    {
        // Arrange: a camera that was opened on a clock that the test moves, and delivered three frames
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var registry = new CameraRegistry(source, time);
        var opened = registry.GetOrOpen("0", TestCameras.QuickOptions());
        foreach (var index in new long[] { 1, 2, 3 })
        {
            source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 100, index));
        }

        opened.Session.Snapshot();
        time.Advance(TimeSpan.FromSeconds(2));

        // Act: read the status
        var status = Assert.Single(registry.GetStatus());

        // Assert: the entry describes the camera, and shows the frames and the time since the latest one
        Assert.Equal("Fake:0", status.Camera.Id);
        Assert.Equal(0, status.Index);
        Assert.Equal(new CameraFormat(64, 48, "JPEG", 30), status.Format);
        Assert.Equal(ManualTimeProvider.Start, status.OpenedAt);
        Assert.Equal(3, status.FramesReceived);
        Assert.Equal(TimeSpan.FromSeconds(2), status.LastFrameAge);
        Assert.Equal(CameraRegistry.StreamingState, status.State);
    }

    /// <summary>
    ///     Test that a camera that has delivered no frame yet is reported as starting.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetStatus_NoFrameYet_StateStartingAndNoAge()
    {
        // Arrange: an open camera that has not delivered a frame
        using var registry = new CameraRegistry(TestCameras.Source());
        registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Act: read the status
        var status = Assert.Single(registry.GetStatus());

        // Assert: starting, with no frame age
        Assert.Equal(CameraRegistry.StartingState, status.State);
        Assert.Null(status.LastFrameAge);
        Assert.Equal(0, status.FramesReceived);
    }

    /// <summary>
    ///     Test that a camera whose frames stopped is reported as stale.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetStatus_FramesStopped_StateStale()
    {
        // Arrange: a camera that delivered one frame and a short stale-frame timeout, on a clock that the test moves
        var time = new ManualTimeProvider();
        var source = TestCameras.Source();
        using var registry = new CameraRegistry(source, time);
        var options = new CameraOpenOptions
        {
            WarmUp = TimeSpan.Zero,
            StaleFrameTimeout = TimeSpan.FromMilliseconds(50)
        };
        registry.GetOrOpen("0", options);
        source.LastDevice.Emit(SyntheticFrames.SolidFrame(64, 48, 100, 1));

        // Act: let the frame become older than the timeout
        time.Advance(TimeSpan.FromMilliseconds(100));
        var status = Assert.Single(registry.GetStatus());

        // Assert: stale
        Assert.Equal(CameraRegistry.StaleState, status.State);
    }

    /// <summary>
    ///     Test that shutting down closes every camera and refuses to open another one.
    /// </summary>
    [Fact]
    public void CameraRegistry_Shutdown_OpenCameras_ClosesThemAndRefusesNewOnes()
    {
        // Arrange: two open cameras
        var source = TestCameras.TwoCameraStreamingSource();
        var registry = new CameraRegistry(source);
        registry.GetOrOpen("Fake:a", TestCameras.QuickOptions());
        registry.GetOrOpen("Fake:b", TestCameras.QuickOptions());

        // Act: shut down, twice, and then dispose
        var closed = registry.Shutdown();
        var again = registry.Shutdown();
        registry.Dispose();

        // Assert: both stopped once, nothing opens any more, and the repeats close nothing
        Assert.Equal(2, closed.Count);
        Assert.Empty(again);
        Assert.All(source.Devices, device => Assert.Equal(1, device.DisposeCount));
        Assert.Throws<ObjectDisposedException>(() => registry.GetOrOpen("Fake:a", TestCameras.QuickOptions()));
    }

    /// <summary>
    ///     Test that disposing the registry stops the devices of its cameras.
    /// </summary>
    [Fact]
    public void CameraRegistry_Dispose_OpenCamera_StopsDevice()
    {
        // Arrange: an open camera
        var source = TestCameras.StreamingSource();
        var registry = new CameraRegistry(source);
        registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Act: dispose
        registry.Dispose();

        // Assert: the device is stopped
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the constructor rejects a null source.
    /// </summary>
    [Fact]
    public void CameraRegistry_Constructor_NullSource_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: no cameras can come from nothing
        Assert.Throws<ArgumentNullException>(() => new CameraRegistry(null!));
    }

    /// <summary>
    ///     The Media Foundation entry of the physical camera that <see cref="BackendsOfOneCameraSource"/> reports.
    /// </summary>
    private const string MediaFoundationId = @"MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global";

    /// <summary>
    ///     The DirectShow entry of the physical camera that <see cref="BackendsOfOneCameraSource"/> reports.
    /// </summary>
    private const string DirectShowId = @"DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global";

    /// <summary>
    ///     Creates a streaming source with one physical camera that two backends report.
    /// </summary>
    /// <returns>The source; the camera is listed once, through Media Foundation.</returns>
    private static FakeCameraSource BackendsOfOneCameraSource()
    {
        var jpeg = SyntheticFrames.SolidJpeg(TestCameras.FrameWidth, TestCameras.FrameHeight, 200);
        CameraFormat[] formats = [new(TestCameras.FrameWidth, TestCameras.FrameHeight, "JPEG", 30)];
        return new FakeCameraSource(
        [
            new CameraInfo(DirectShowId, "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new CameraInfo(MediaFoundationId, "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        ])
        {
            FrameFactory = index => new EncodedFrame((byte[])jpeg.Clone(), TimeSpan.FromMilliseconds(index * 33), index)
        };
    }

    /// <summary>
    ///     Test that the index, the name, and the identifier of the open entry of one physical camera all reach one
    ///     session, so the camera is opened once.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_IndexAndNameOfOneCamera_UseOneSession()
    {
        // Arrange: a camera that two backends report, which the list shows once
        var source = BackendsOfOneCameraSource();
        using var registry = new CameraRegistry(source);

        // Act: open it by index, then ask for it by name and by the identifier of the entry that is open
        var byIndex = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var byName = registry.GetOrOpen("desk webcam", TestCameras.QuickOptions());
        var byId = registry.GetOrOpen(MediaFoundationId, TestCameras.QuickOptions());

        // Assert: one device was opened, through the preferred backend, and every request got that session
        Assert.Single(source.Devices);
        Assert.Equal("MediaFoundation", byIndex.Session.Camera.Backend);
        Assert.Same(byIndex.Session, byName.Session);
        Assert.Same(byIndex.Session, byId.Session);
        Assert.True(byName.AlreadyOpen);
        Assert.True(byId.AlreadyOpen);
        Assert.Equal(0, byName.Index);
        Assert.Equal(0, Assert.Single(registry.GetStatus()).Index);
    }

    /// <summary>
    ///     Test that a request for the identifier of another backend entry than the one the camera is open through fails
    ///     and does not open the camera a second time.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_BackendIdOfCameraHotThroughAnotherBackend_ThrowsOpenException()
    {
        // Arrange: the camera is open through its preferred backend, Media Foundation
        var source = BackendsOfOneCameraSource();
        using var registry = new CameraRegistry(source);
        var opened = registry.GetOrOpen("0", TestCameras.QuickOptions());

        // Act: ask for the DirectShow entry of the same camera
        var exception = Assert.Throws<CameraOpenException>(() => registry.GetOrOpen(DirectShowId, TestCameras.QuickOptions()));

        // Assert: the message names the backend that is open and the way out, and nothing else was opened
        Assert.Contains("MediaFoundation", exception.Message);
        Assert.Contains("index or name", exception.Message);
        Assert.Single(source.Devices);
        Assert.False(opened.Session.IsClosed);
    }

    /// <summary>
    ///     Test that a camera opened through the identifier of one backend entry is found again by index and by name.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_BackendIdFirst_IndexAndNameReuseThatSession()
    {
        // Arrange: open the camera through its DirectShow entry
        var source = BackendsOfOneCameraSource();
        using var registry = new CameraRegistry(source);
        var opened = registry.GetOrOpen(DirectShowId, TestCameras.QuickOptions());

        // Act: ask for it by index and by name
        var byIndex = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var byName = registry.GetOrOpen("Desk Webcam", TestCameras.QuickOptions());

        // Assert: both reuse the DirectShow session, and the camera was opened once
        Assert.Equal("DirectShow", opened.Session.Camera.Backend);
        Assert.Same(opened.Session, byIndex.Session);
        Assert.Same(opened.Session, byName.Session);
        Assert.Single(source.Devices);
        Assert.Equal(0, byIndex.Index);
    }

    /// <summary>
    ///     Test that a camera whose preferred backend fails to open stays hot through the alternative, and that every way
    ///     of selecting the camera reaches that session.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_PreferredBackendFails_KeepsTheAlternativeHot()
    {
        // Arrange: one physical camera that two backends report; Media Foundation (the preferred one) fails to open
        var source = BackendsOfOneCameraSource();
        source.OpeningHook = camera =>
        {
            if (camera.Backend == "MediaFoundation")
            {
                throw new CameraOpenException("Media Foundation says no.");
            }
        };
        using var registry = new CameraRegistry(source);

        // Act: open by index, then ask again by index and by name
        var opened = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var byIndex = registry.GetOrOpen("0", TestCameras.QuickOptions());
        var byName = registry.GetOrOpen("Desk Webcam", TestCameras.QuickOptions());

        // Assert: DirectShow is hot, once, and every request reached it; the status shows it as camera 0
        Assert.Equal("DirectShow", opened.Session.Camera.Backend);
        Assert.False(opened.AlreadyOpen);
        Assert.Same(opened.Session, byIndex.Session);
        Assert.Same(opened.Session, byName.Session);
        Assert.Single(source.Devices);
        var status = Assert.Single(registry.GetStatus());
        Assert.Equal(0, status.Index);
        Assert.Equal("DirectShow", status.Camera.Backend);
    }

    /// <summary>
    ///     Test that a camera whose preferred backend opens but stays silent is kept hot through the alternative, and that
    ///     the silent device is released.
    /// </summary>
    [Fact]
    public void CameraRegistry_GetOrOpen_PreferredBackendSilent_KeepsTheAlternativeHot()
    {
        // Arrange: Media Foundation opens but delivers no frame; the first frame is allowed 200 ms, which the streaming backend meets many times over
        var source = BackendsOfOneCameraSource();
        source.SilentFor = camera => camera.Backend == "MediaFoundation";
        using var registry = new CameraRegistry(source);
        var options = new CameraOpenOptions { WarmUp = TimeSpan.Zero, FirstFrameTimeout = TimeSpan.FromMilliseconds(200) };

        // Act: open the camera by index
        var opened = registry.GetOrOpen("0", options);

        // Assert: DirectShow is hot and ready, and the silent Media Foundation device was released
        Assert.Equal("DirectShow", opened.Session.Camera.Backend);
        Assert.True(opened.Session.IsReady);
        Assert.Equal(2, source.Devices.Count);
        Assert.Equal(1, source.Devices[0].DisposeCount);
        Assert.False(source.Devices[1].IsDisposed);
    }

    /// <summary>
    ///     A source that delegates to a fake one, but lets camera "a" finish opening only after camera "b" has opened,
    ///     which proves that the opens overlap.
    /// </summary>
    /// <param name="inner">The fake source with the cameras "Fake:a" and "Fake:b".</param>
    /// <param name="bOpened">Set when camera "b" has opened.</param>
    private sealed class GatedSource(FakeCameraSource inner, ManualResetEventSlim bOpened) : ICameraSource
    {
        /// <summary>
        ///     The signal that the open of camera "a" has started.
        /// </summary>
        private readonly TaskCompletionSource _openingA = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        ///     Gets a task that completes when the open of camera "a" has started and waits.
        /// </summary>
        public Task OpeningA => _openingA.Task;

        /// <summary>
        ///     Lists the cameras of the inner source.
        /// </summary>
        /// <returns>The cameras.</returns>
        public IReadOnlyList<CameraInfo> GetCameras() => inner.GetCameras();

        /// <summary>
        ///     Opens a camera; camera "a" waits for camera "b" first.
        /// </summary>
        /// <param name="camera">The camera.</param>
        /// <param name="format">The format.</param>
        /// <param name="frameArrived">The frame receiver.</param>
        /// <param name="faulted">The failure receiver.</param>
        /// <returns>The device handle.</returns>
        public IDisposable Open(
            CameraInfo camera,
            CameraFormat format,
            Action<EncodedFrame> frameArrived,
            Action<Exception> faulted)
        {
            if (camera.Id == "Fake:a")
            {
                _openingA.TrySetResult();
                Assert.True(bOpened.Wait(Patience), "Camera b did not open while camera a was opening.");
            }

            var device = inner.Open(camera, format, frameArrived, faulted);
            if (camera.Id == "Fake:b")
            {
                bOpened.Set();
            }

            return device;
        }
    }
}
