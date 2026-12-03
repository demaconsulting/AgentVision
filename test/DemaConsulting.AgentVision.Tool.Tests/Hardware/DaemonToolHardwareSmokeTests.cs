using System.Diagnostics;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.Hardware;

/// <summary>
///     A smoke test that runs the whole daemon workflow of the tool, through child processes, against a real camera of
///     the machine. It is opt-in: it runs only when the environment variable <c>AGENTVISION_HARDWARE_TESTS</c> is
///     <c>1</c>, which <c>build.ps1 -Hardware</c> sets.
/// </summary>
/// <remarks>
///     <para>
///         The test is not linked to any requirement: a skipped test cannot be evidence, and the standard build must
///         pass on machines without a camera. It runs the commands that an AI agent runs (<c>start</c>, <c>snap</c>
///         twice, a cropped JPEG, <c>status</c>, <c>stop</c>) against a daemon of its own instance, and checks what
///         the camera-less suite cannot: that a real device stays hot in the daemon process and that the second
///         picture is much faster than the first.
///     </para>
///     <para>
///         The test holds the <see cref="HardwareLock"/> that all hardware test hosts share, because one process at a
///         time can open a camera. It prefers the camera with the index 1 and takes the first one otherwise; cameras
///         of the legacy VideoForWindows backend are left out, because FlashCap cannot open them. It always stops its
///         daemon and removes its pictures.
///     </para>
/// </remarks>
[Collection("Sequential")]
public sealed class DaemonToolHardwareSmokeTests : IDisposable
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
    ///     Initializes a new instance of the <see cref="DaemonToolHardwareSmokeTests"/> class. When the hardware tests
    ///     are switched on, it waits until no other test host runs a hardware test.
    /// </summary>
    public DaemonToolHardwareSmokeTests()
    {
        _hardwareLock = HardwareEnabled ? new HardwareLock() : null;
    }

    /// <summary>
    ///     Gets a value that says whether the hardware tests are switched on.
    /// </summary>
    public static bool HardwareEnabled => Environment.GetEnvironmentVariable(SwitchName) == "1";

    /// <summary>
    ///     Releases the lock, after the test has stopped its daemon and so closed its cameras.
    /// </summary>
    public void Dispose()
    {
        _hardwareLock?.Dispose();
    }

    /// <summary>
    ///     Starts a daemon, takes two pictures and a cropped JPEG of a real camera through it, shows the status, and
    ///     stops the daemon.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(HardwareEnabled), SkipType = typeof(DaemonToolHardwareSmokeTests))]
    public void DaemonToolHardware_StartSnapTwiceCropStatusStop_SecondSnapIsMuchFasterThanFirst()
    {
        // Arrange: a camera that FlashCap can open (index 1 when it qualifies), a daemon scope, and a folder for the pictures
        var cameras = new CameraEnumerator().Enumerate();
        var candidates = cameras
            .Select((camera, index) => (camera, index))
            .Where(entry => entry.camera.Formats.Count > 0
                            && entry.camera.Backend != nameof(FlashCap.DeviceTypes.VideoForWindows))
            .ToList();
        Assert.SkipWhen(candidates.Count == 0, "This machine has no camera that can be opened.");
        var camera = (candidates.FirstOrDefault(entry => entry.index == 1) is { camera: not null } preferred
            ? preferred
            : candidates[0]).camera;
        using var scope = new DaemonProcessScope();
        var folder = Path.Combine(Path.GetTempPath(), "agentvision-hardware-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            // Act: start, snap twice (timed), snap a cropped JPEG, show the status, stop
            var start = scope.Run(out var startOutput, "start");
            var processId = DaemonProcessScope.ParseProcessId(startOutput);
            var firstTimer = Stopwatch.GetTimestamp();
            // The first snap opens the camera, so it names the capture format (a small one keeps the test light); the
            // later snaps use the camera as it is open
            var first = scope.Run(
                out var firstOutput, "snap", "--camera", camera.Id, "--output", Path.Combine(folder, "first.png"),
                "--capture-width", "640", "--capture-height", "480");
            var firstTime = Stopwatch.GetElapsedTime(firstTimer);
            var secondTimer = Stopwatch.GetTimestamp();
            var second = scope.Run(out var secondOutput, "snap", "--camera", camera.Id, "--output", Path.Combine(folder, "second.png"));
            var secondTime = Stopwatch.GetElapsedTime(secondTimer);
            var crop = scope.Run(
                out var cropOutput, "snap", "--camera", camera.Id, "--output", Path.Combine(folder, "crop.jpg"), "--crop", "0,0,64,48");
            var cell = scope.Run(
                out var cellOutput, "snap", "--camera", camera.Id, "--output", Path.Combine(folder, "cell.png"), "--cell", "C3:D4",
                "--max-size", "40", "--grid");
            var status = scope.Run(out var statusOutput, "status");
            var stop = scope.Run(out var stopOutput, "stop");
            var ended = DaemonProcessScope.WaitForExit(processId, TimeSpan.FromSeconds(30));

            // Assert: every command succeeded, the pictures exist, the status showed the open camera, the daemon is gone,
            // and the second picture was much faster than the first, which had to open the camera
            Assert.True(start == 0, startOutput);
            Assert.True(first == 0, firstOutput);
            Assert.True(second == 0, secondOutput);
            Assert.True(crop == 0, cropOutput);
            Assert.True(cell == 0, cellOutput);
            Assert.Contains("; frame ", cellOutput);
            Assert.Contains(", region ", cellOutput);
            Assert.Contains(camera.Name, statusOutput);
            Assert.Equal(0, status);
            Assert.True(stop == 0, stopOutput);
            Assert.True(ended, "The daemon process was still running after stop.");
            Assert.True(new FileInfo(Path.Combine(folder, "first.png")).Length > 0);
            Assert.True(new FileInfo(Path.Combine(folder, "second.png")).Length > 0);
            Assert.Contains("(64x48)", cropOutput);
            Assert.True(
                secondTime < firstTime,
                $"The first snap took {firstTime.TotalMilliseconds:0} ms and the second {secondTime.TotalMilliseconds:0} ms.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
