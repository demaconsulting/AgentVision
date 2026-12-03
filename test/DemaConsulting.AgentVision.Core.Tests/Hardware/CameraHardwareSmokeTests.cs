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
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Hardware;

/// <summary>
///     Smoke tests that run against the real cameras of the machine. They are opt-in: they run only when the
///     environment variable <c>AGENTVISION_HARDWARE_TESTS</c> is <c>1</c>, which <c>build.ps1 -Hardware</c> sets.
/// </summary>
/// <remarks>
///     <para>
///         The tests are not linked to any requirement: a skipped test cannot be evidence, and the standard build
///         must pass on machines without a camera. They exist so that the developer of a machine with cameras can
///         check, in one command, what the camera-less suite cannot: real devices, real drivers, and real latency.
///     </para>
///     <para>
///         A test that needs more cameras than the machine has is skipped and says so. The camera list holds one entry
///         per physical camera, because one physical camera appears once per backend on Windows and cannot be opened twice.
///     </para>
///     <para>
///         One process at a time can open a camera, but the test hosts of the two target frameworks run at the same
///         time. Each test therefore holds the exclusive <see cref="HardwareLock"/> (a lock file in the temporary
///         folder, shared with the daemon hardware tests) for its whole run, so the hardware tests of all test hosts
///         run one after another. The lock belongs to the user and the machine; it is released by the operating system
///         when a test host ends, even if it crashes.
///     </para>
/// </remarks>
[Collection("Sequential")]
public sealed class CameraHardwareSmokeTests : IDisposable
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
    ///     Gets a value that says whether the hardware tests are switched on.
    /// </summary>
    public static bool HardwareEnabled => Environment.GetEnvironmentVariable(SwitchName) == "1";

    /// <summary>
    ///     The lock that keeps the test hosts of the other target frameworks away from the cameras, or
    ///     <c>null</c> when the hardware tests are switched off.
    /// </summary>
    private readonly HardwareLock? _hardwareLock;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraHardwareSmokeTests"/> class. When the hardware tests are
    ///     switched on, it waits until no other test host runs a hardware test.
    /// </summary>
    public CameraHardwareSmokeTests()
    {
        _hardwareLock = HardwareEnabled ? new HardwareLock() : null;
    }

    /// <summary>
    ///     Releases the lock, after the test has closed its cameras.
    /// </summary>
    public void Dispose()
    {
        _hardwareLock?.Dispose();
    }

    /// <summary>
    ///     Lists the cameras of the machine, one per physical camera, and skips the test when there are too few.
    /// </summary>
    /// <param name="minimum">The number of cameras the test needs.</param>
    /// <returns>The cameras, at least <paramref name="minimum"/> of them.</returns>
    /// <remarks>
    ///     The list already holds one entry per physical camera, through its preferred backend; the legacy
    ///     VideoForWindows entries (FlashCap cannot open them from a console host) are not part of it.
    /// </remarks>
    private static List<CameraInfo> RequireCameras(int minimum)
    {
        var cameras = new CameraEnumerator().Enumerate()
            .Where(camera => camera.Formats.Count > 0)
            .ToList();
        Assert.SkipWhen(cameras.Count < minimum, $"The test needs {minimum} camera(s); this machine has {cameras.Count}.");
        return cameras;
    }

    /// <summary>
    ///     Opens every camera of the machine by its index, one after another, with the backend fallback, and checks that
    ///     each one streams through one of its own backends (normally the preferred one).
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Open_EachCameraByIndex_UsesItsPreferredBackendAndStreams()
    {
        // Arrange: every camera of the machine, one entry per physical camera
        var cameras = RequireCameras(1);
        var opener = new CameraOpener();

        for (var index = 0; index < cameras.Count; index++)
        {
            // Act: select the camera by its index as the tool does, open it with the first-frame fallback, and decode a frame
            var camera = new CameraEnumerator().Find(index);
            using var session = opener.OpenWithFirstFrame(camera);
            using var image = session.Snapshot().ToImage();

            // Assert: the camera streams through the preferred backend or one of its alternatives, and the picture is real;
            // a fallback is allowed but is reported to the person who runs the test
            var backends = new[] { camera }.Concat(camera.Alternatives).Select(entry => entry.Backend).ToList();
            Assert.Contains(session.Camera.Backend, backends);
            Assert.True(image.Width > 0 && image.Height > 0);
            TestContext.Current.SendDiagnosticMessage(
                $"Camera {index} '{camera.Name}': preferred {camera.Backend}, streamed through {session.Camera.Backend}, " +
                $"{image.Width}x{image.Height}.");
        }
    }

    /// <summary>
    ///     Opens the first camera with the defaults, takes a snapshot, and decodes it.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Open_FirstCameraDefaults_SnapshotDecodes()
    {
        // Arrange: the first camera of the machine
        var camera = RequireCameras(1)[0];

        // Act: open it with the defaults and take a snapshot
        using var session = new CameraOpener().Open(camera);
        var frame = session.Snapshot();
        using var image = frame.ToImage();

        // Assert: the picture has a plausible size and the camera reports the format that was opened
        Assert.True(image.Width > 0 && image.Height > 0);
        Assert.Contains(session.Format, camera.Formats);
    }

    /// <summary>
    ///     Opens every camera at once, keeps them streaming, and takes a snapshot from each.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Open_EveryCameraAtOnce_EachSnapshotDecodes()
    {
        // Arrange: every camera of the machine
        var cameras = RequireCameras(1);
        var opener = new CameraOpener();
        var sessions = new List<CameraSession>();

        try
        {
            // Act: open them all, then snapshot each while all stay open
            sessions.AddRange(cameras.Select(camera => opener.Open(camera)));
            var sizes = sessions.Select(session =>
            {
                using var image = session.Snapshot().ToImage();
                return (image.Width, image.Height);
            }).ToList();

            // Assert: every camera delivered a picture
            Assert.All(sizes, size => Assert.True(size.Width > 0 && size.Height > 0));
        }
        finally
        {
            sessions.ForEach(session => session.Dispose());
        }
    }

    /// <summary>
    ///     Opens a camera by its identifier and by its name.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Open_ByIdAndByName_OpenSameCamera()
    {
        // Arrange: the first camera of the machine
        var camera = RequireCameras(1)[0];
        var opener = new CameraOpener();

        // Act: open it by identifier, close it, and open it again by name
        using (var byId = opener.Open(camera.Id))
        {
            Assert.Equal(camera.Id, byId.Camera.Id);
        }

        using var byName = opener.Open(camera.Name);

        // Assert: the name reaches a camera of that name
        Assert.Equal(camera.Name, byName.Camera.Name);
    }

    /// <summary>
    ///     Opens two cameras and closes them in either order.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Close_TwoCamerasEitherOrder_ReleasesBoth()
    {
        // Arrange: two different cameras
        var cameras = RequireCameras(2);
        var opener = new CameraOpener();

        // Act: open both and close the first before the second, then the second before the first
        for (var round = 0; round < 2; round++)
        {
            var first = opener.Open(cameras[0]);
            var second = opener.Open(cameras[1]);
            first.Snapshot();
            second.Snapshot();
            var order = round == 0 ? new[] { first, second } : [second, first];
            order[0].Dispose();
            order[1].Dispose();

            // Assert: both are closed
            Assert.True(first.IsClosed && second.IsClosed);
        }
    }

    /// <summary>
    ///     Measures that a snapshot of a camera that is already streaming returns without waiting.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Snapshot_AfterFirst_ReturnsInUnder50Milliseconds()
    {
        // Arrange: an open camera whose first snapshot has returned
        var camera = RequireCameras(1)[0];
        using var session = new CameraOpener().Open(camera);
        session.Snapshot();

        // Act: take 20 more snapshots and time the slowest
        var slowest = TimeSpan.Zero;
        for (var count = 0; count < 20; count++)
        {
            var started = Stopwatch.GetTimestamp();
            session.Snapshot();
            var elapsed = Stopwatch.GetElapsedTime(started);
            slowest = elapsed > slowest ? elapsed : slowest;
        }

        // Assert: no snapshot of a streaming camera waits
        Assert.True(slowest < TimeSpan.FromMilliseconds(50), $"The slowest snapshot took {slowest.TotalMilliseconds:0.0} ms.");
    }

    /// <summary>
    ///     Saves a cropped PNG and a cropped JPEG through the one-shot snapper.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(CameraHardwareSmokeTests))]
    public void CameraHardware_Snap_CroppedPngAndJpeg_WritesFiles()
    {
        // Arrange: the first camera of the machine and a folder
        var camera = RequireCameras(1)[0];
        using var folder = new TempDirectory();
        var snapper = new CameraSnapper();
        var crop = new CropRectangle(0, 0, 32, 32);

        // Act: snap twice, once to each format
        var png = snapper.Snap(new SnapRequest(camera.Id, folder.File("crop.png"), TestCameras.CropOutput(crop))).Outputs[0];
        var jpeg = snapper.Snap(new SnapRequest(camera.Id, folder.File("crop.jpg"), TestCameras.CropOutput(crop))).Outputs[0];

        // Assert: both files exist with the size of the crop
        Assert.Equal((32, 32), (png.Width, png.Height));
        Assert.Equal((32, 32), (jpeg.Width, jpeg.Height));
        Assert.True(new FileInfo(png.Path).Length > 0);
        Assert.True(new FileInfo(jpeg.Path).Length > 0);
    }
}
