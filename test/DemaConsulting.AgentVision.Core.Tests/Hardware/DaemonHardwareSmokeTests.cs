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

using System.Diagnostics;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Hardware;

/// <summary>
///     A smoke test that runs the daemon against a real camera of the machine. It is opt-in: it runs only when the
///     environment variable <c>AGENTVISION_HARDWARE_TESTS</c> is <c>1</c>, which <c>build.ps1 -Hardware</c> sets.
/// </summary>
/// <remarks>
///     <para>
///         The test is not linked to any requirement: a skipped test cannot be evidence, and the standard build must
///         pass on machines without a camera. It runs an in-process <see cref="DaemonServer"/> on a unique endpoint
///         with the real <see cref="FlashCapCameraSource"/>, so it checks what the camera-less suite cannot: that a real
///         device stays hot in the daemon and that the second snap is much faster than the first.
///     </para>
///     <para>
///         The test holds the <see cref="HardwareLock"/> that all hardware test hosts share, because one process at a
///         time can open a camera. Cameras of the legacy VideoForWindows backend are left out, as in
///         <see cref="CameraHardwareSmokeTests"/>.
///     </para>
/// </remarks>
[Collection("Sequential")]
public sealed class DaemonHardwareSmokeTests : IDisposable
{
    /// <summary>
    ///     The name of the environment variable that switches the hardware tests on.
    /// </summary>
    private const string SwitchName = "AGENTVISION_HARDWARE_TESTS";

    /// <summary>
    ///     The message that explains why the tests were skipped.
    /// </summary>
    private const string SkipReason = "Hardware tests are opt-in: set AGENTVISION_HARDWARE_TESTS=1 (build.ps1 -Hardware).";

    /// <summary>
    ///     The lock that keeps the other test hosts away from the cameras, or <c>null</c> when the hardware tests are
    ///     switched off.
    /// </summary>
    private readonly HardwareLock? _hardwareLock;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonHardwareSmokeTests"/> class. When the hardware tests are
    ///     switched on, it waits until no other test host runs a hardware test.
    /// </summary>
    public DaemonHardwareSmokeTests()
    {
        _hardwareLock = HardwareEnabled ? new HardwareLock() : null;
    }

    /// <summary>
    ///     Gets a value that says whether the hardware tests are switched on.
    /// </summary>
    public static bool HardwareEnabled => Environment.GetEnvironmentVariable(SwitchName) == "1";

    /// <summary>
    ///     Releases the lock, after the test has closed its cameras.
    /// </summary>
    public void Dispose()
    {
        _hardwareLock?.Dispose();
    }

    /// <summary>
    ///     Opens the first real camera through an in-process daemon, snaps twice, and closes everything.
    /// </summary>
    /// <returns>A task that completes when the daemon has stopped.</returns>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(DaemonHardwareSmokeTests))]
    public async Task DaemonHardware_Snap_FirstCamera_SecondSnapIsMuchFasterThanFirst()
    {
        // Arrange: the first camera that FlashCap can open, and a daemon that serves the real cameras
        var camera = new CameraEnumerator().Enumerate()
            .Where(candidate => candidate.Formats.Count > 0)
            .FirstOrDefault(candidate => candidate.Backend != nameof(FlashCap.DeviceTypes.VideoForWindows));
        Assert.SkipWhen(camera == null, "This machine has no camera that can be opened.");
        using var folder = new TempDirectory();
        using var cancel = new CancellationTokenSource();
        var endpoint = TestDaemon.NewEndpoint(folder);
        var server = new DaemonServer(new FlashCapCameraSource(), endpoint);
        var run = server.RunAsync(cancel.Token);
        var client = new DaemonClient(endpoint);

        try
        {
            // Act: snap the camera twice and time both, then close it and shut the daemon down
            var firstTimer = Stopwatch.GetTimestamp();
            var first = client.Snap(new SnapRequest(camera.Id, folder.File("first.png")));
            var firstTime = Stopwatch.GetElapsedTime(firstTimer);
            var secondTimer = Stopwatch.GetTimestamp();
            var second = client.Snap(new SnapRequest(camera.Id, folder.File("second.png")));
            var secondTime = Stopwatch.GetElapsedTime(secondTimer);
            var closed = client.CloseAll();

            // Assert: both pictures exist, the first opened the camera, the second did not, and the second was faster
            Assert.True(new FileInfo(first.Outputs[0].Path).Length > 0);
            Assert.True(new FileInfo(second.Outputs[0].Path).Length > 0);
            Assert.True(first.Frames[0].OpenedNow);
            Assert.False(second.Frames[0].OpenedNow);
            Assert.Single(closed.Closed);
            Assert.True(
                secondTime < firstTime,
                $"The first snap took {firstTime.TotalMilliseconds:0} ms and the second {secondTime.TotalMilliseconds:0} ms.");
        }
        finally
        {
            await cancel.CancelAsync();
            await run.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        }
    }
}
