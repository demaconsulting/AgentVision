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
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Unit tests for the CamerasCommand class.
/// </summary>
[Collection("Sequential")]
public class CamerasCommandTests
{
    /// <summary>
    ///     Runs the command with the given cameras and returns what it wrote to the console.
    /// </summary>
    /// <param name="cameras">The cameras the fake source reports.</param>
    /// <param name="arguments">The command-line arguments of the context.</param>
    /// <param name="exitCode">Receives the exit code of the context.</param>
    /// <returns>The console output.</returns>
    private static string RunCommand(IReadOnlyList<CameraInfo> cameras, string[] arguments, out int exitCode) =>
        RunCommand(new FakeCameraSource(cameras), arguments, out exitCode);

    /// <summary>
    ///     Runs the command with the given source and returns what it wrote to the console.
    /// </summary>
    /// <param name="source">The source that reports the cameras.</param>
    /// <param name="arguments">The command-line arguments of the context.</param>
    /// <param name="exitCode">Receives the exit code of the context.</param>
    /// <returns>The console output.</returns>
    private static string RunCommand(ICameraSource source, string[] arguments, out int exitCode)
    {
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(arguments);

            CamerasCommand.Run(context, new CameraEnumerator(source));

            exitCode = context.ExitCode;
            return outWriter.ToString();
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     A source that reports a list the first time it is asked and nothing afterwards, like a camera that is
    ///     detached between two reads.
    /// </summary>
    /// <param name="first">The cameras of the first read.</param>
    private sealed class DetachingSource(IReadOnlyList<CameraInfo> first) : ICameraSource
    {
        /// <summary>
        ///     The number of reads so far.
        /// </summary>
        private int _reads;

        /// <summary>
        ///     Reports the cameras of the first read, and no camera after that.
        /// </summary>
        /// <returns>The cameras of this read.</returns>
        public IReadOnlyList<CameraInfo> GetCameras() => _reads++ == 0 ? first : [];

        /// <summary>
        ///     Never used: the listing opens no camera.
        /// </summary>
        /// <param name="camera">The camera.</param>
        /// <param name="format">The format.</param>
        /// <param name="frameArrived">The receiver of the frames.</param>
        /// <param name="faulted">The receiver of the failures.</param>
        /// <returns>Nothing; always throws.</returns>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public IDisposable Open(
            CameraInfo camera,
            CameraFormat format,
            Action<EncodedFrame> frameArrived,
            Action<Exception> faulted) => throw new NotSupportedException();
    }

    /// <summary>
    ///     Test that the command reports that no camera was found and still succeeds.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_NoCameras_WritesNoCamerasFoundAndExitCodeZero()
    {
        // Arrange: a source without cameras
        IReadOnlyList<CameraInfo> cameras = [];

        // Act: run the command
        var output = RunCommand(cameras, [], out var exitCode);

        // Assert: the plain message is written, and finding nothing is not an error
        Assert.Equal("No cameras found.", output.TrimEnd());
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Test that the command lists each camera with its details and formats.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_WithCameras_ListsCamerasAndFormats()
    {
        // Arrange: two cameras, the first with two formats of different widths
        IReadOnlyList<CameraInfo> cameras =
        [
            new CameraInfo(
                "V4L2:/dev/video0",
                "Desk Camera",
                "Desk Camera (V4L2)",
                "V4L2",
                [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 15)]),
            new CameraInfo("V4L2:/dev/video2", "Side Camera", "Side Camera (V4L2)", "V4L2", [])
        ];

        // Act: run the command with --formats
        var output = RunCommand(cameras, ["cameras", "--formats"], out var exitCode);

        // Assert: the summary, each camera under its index, and the aligned formats are written
        Assert.Equal(0, exitCode);
        Assert.Contains("Cameras found: 2", output);
        Assert.Contains("Camera 0: Desk Camera", output);
        Assert.Contains("  Id:          V4L2:/dev/video0", output);
        Assert.Contains("  Backend:     V4L2", output);
        Assert.Contains("  Description: Desk Camera (V4L2)", output);
        Assert.Contains("  Formats (2):", output);
        Assert.Contains("    1920x1080  JPEG  30 fps", output);
        Assert.Contains("    640x480    YUYV  15 fps", output);
        Assert.Contains("Camera 1: Side Camera", output);
        Assert.Contains("  Formats:     none that can be captured", output);
        Assert.DoesNotContain("Add --formats", output);
    }

    /// <summary>
    ///     Test that the default listing is compact: the index, name, backends, and best size and frame rate of each
    ///     camera, without the list of formats, and with a pointer to <c>--formats</c>.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_WithoutFormatsOption_ListsCompactSummary()
    {
        // Arrange: a camera with a small and a large format, and one without a usable format
        IReadOnlyList<CameraInfo> cameras =
        [
            new CameraInfo(
                "V4L2:/dev/video0",
                "Desk Camera",
                "Desk Camera (V4L2)",
                "V4L2",
                [new CameraFormat(640, 480, "YUYV", 30), new CameraFormat(1920, 1080, "YUYV", 5), new CameraFormat(1920, 1080, "JPEG", 30)]),
            new CameraInfo("V4L2:/dev/video2", "Side Camera", "Side Camera (V4L2)", "V4L2", [])
        ];

        // Act: run the command without options
        var output = RunCommand(cameras, ["cameras"], out var exitCode);

        // Assert: the summary line per camera, no format table, and the pointer to the option
        Assert.Equal(0, exitCode);
        Assert.Contains("Camera 0: Desk Camera", output);
        Assert.Contains("  Backends:    V4L2", output);
        Assert.Contains("  Best:        1920x1080 JPEG 30 fps (3 formats)", output);
        Assert.Contains("Camera 1: Side Camera", output);
        Assert.Contains("  Best:        no format that can be captured", output);
        Assert.DoesNotContain("Formats (", output);
        Assert.DoesNotContain("640x480", output);
        Assert.DoesNotContain("  Id:", output);
        Assert.Contains("Add --formats to list every format of each camera.", output);
    }

    /// <summary>
    ///     Test that a fractional frame rate is printed with the invariant culture and without trailing zeros.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_FractionalFrameRate_FormatsWithoutTrailingZeros()
    {
        // Arrange: formats with a fractional, a whole, and a long frame rate
        IReadOnlyList<CameraInfo> cameras =
        [
            new CameraInfo(
                "V4L2:/dev/video0",
                "Camera",
                "Camera",
                "V4L2",
                [
                    new CameraFormat(1280, 720, "YUYV", 29.97),
                    new CameraFormat(640, 480, "YUYV", 30.0),
                    new CameraFormat(320, 240, "YUYV", 29.97002997)
                ])
        ];

        // Act: run the command with --formats
        var output = RunCommand(cameras, ["cameras", "--formats"], out _);

        // Assert: the rates use a dot, at most three decimals, and no trailing zeros
        Assert.Contains("  29.97 fps", output);
        Assert.Contains("  30 fps", output);
        Assert.DoesNotContain("30.0", output);
        Assert.DoesNotContain("29.9700", output);
    }

    /// <summary>
    ///     Test that a silent context keeps the listing off the console.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_SilentContext_WritesNothingToConsole()
    {
        // Arrange: a source with one camera and the silent flag
        IReadOnlyList<CameraInfo> cameras = [new CameraInfo("V4L2:/dev/video0", "Camera", "Camera", "V4L2", [])];

        // Act: run the command with the silent flag
        var output = RunCommand(cameras, ["--silent"], out var exitCode);

        // Assert: nothing reached the console, and the run still succeeded
        Assert.Equal(string.Empty, output);
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Test that the listing is also written to the log file when logging is on.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_LogFile_ReceivesOutput()
    {
        // Arrange: a source with one camera and a unique log file
        IReadOnlyList<CameraInfo> cameras = [new CameraInfo("V4L2:/dev/video0", "Log Camera", "Camera", "V4L2", [])];
        var logFile = Path.Combine(Path.GetTempPath(), $"cameras_test_{Guid.NewGuid()}.log");
        try
        {
            // Act: run the command with a silent context that logs
            RunCommand(cameras, ["--silent", "--log", logFile], out _);

            // Assert: the log file holds the listing
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Cameras found: 1", logContent);
            Assert.Contains("Camera 0: Log Camera", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     The entries that a Windows machine reports for one integrated webcam, plus the legacy entry.
    /// </summary>
    private static readonly CameraInfo[] WindowsEntries =
    [
        new(
            @"DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
            "Integrated Webcam",
            "Integrated Webcam (DirectShow)",
            "DirectShow",
            [new CameraFormat(1920, 1080, "JPEG", 30)]),
        new(
            @"MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global",
            "Integrated Webcam",
            "Integrated Webcam (MediaFoundation)",
            "MediaFoundation",
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(1920, 1080, "NV12", 30)]),
        new("VideoForWindows:0", "Default", "Default", "VideoForWindows", [new CameraFormat(640, 480, "RGB24", 30)])
    ];

    /// <summary>
    ///     Test that the backend entries of one device are listed as one camera that names its backends, with the
    ///     preferred entry first and the legacy entry left out.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_BackendEntriesOfOneDevice_ListsOneCameraWithItsBackends()
    {
        // Arrange: the entries of one webcam through two backends and the legacy one

        // Act: run the command
        var output = RunCommand(WindowsEntries, ["cameras"], out var exitCode);

        // Assert: one camera, the backends line and the best format in the compact form, and no legacy entry
        Assert.Equal(0, exitCode);
        Assert.Contains("Cameras found: 1", output);
        Assert.Contains("Camera 0: Integrated Webcam", output);
        Assert.Contains("  Backends:    MediaFoundation (preferred), DirectShow", output);
        Assert.Contains("  Best:        1920x1080 JPEG 30 fps (2 formats)", output);
        Assert.DoesNotContain("Camera 1", output);
        Assert.DoesNotContain("VideoForWindows", output);

        // Assert: with --formats the preferred entry's details and all of its formats follow
        var detailed = RunCommand(WindowsEntries, ["cameras", "--formats"], out _);
        Assert.Contains("  Backend:     MediaFoundation", detailed);
        Assert.Contains("  Backends:    MediaFoundation (preferred), DirectShow", detailed);
        Assert.Contains("  Formats (2):", detailed);
    }

    /// <summary>
    ///     Test that <c>--all-backends</c> lists every entry, says which camera each belongs to, and marks the entry that
    ///     the normal list hides.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_AllBackends_ListsEveryEntryAndTheUnusableOne()
    {
        // Arrange: the same entries

        // Act: run the command with the option
        var output = RunCommand(WindowsEntries, ["cameras", "--all-backends"], out var exitCode);

        // Assert: three entries; the two usable ones name their camera, and the legacy one says it is not listed
        Assert.Equal(0, exitCode);
        Assert.Contains("Backend entries found: 3", output);
        Assert.Contains("Backend entry: Integrated Webcam (DirectShow)", output);
        Assert.Contains("Backend entry: Integrated Webcam (MediaFoundation)", output);
        Assert.Contains("Backend entry: Default (VideoForWindows)", output);
        Assert.Contains("  Camera:      0 (preferred entry)", output);
        Assert.Contains("  Camera:      0 (alternative to MediaFoundation)", output);
        Assert.Contains("  Camera:      not listed (this backend cannot be opened)", output);
        Assert.Contains("  Id:          VideoForWindows:0", output);
    }

    /// <summary>
    ///     Test that <c>--all-backends</c> over a source whose cameras change between reads still shows one consistent
    ///     picture, because the command reads the source once.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_AllBackendsSourceChangesBetweenReads_UsesOneSnapshot()
    {
        // Arrange: a source that reports the Windows entries once and nothing after that

        // Act: run the command as text and as JSON
        var text = RunCommand(new DetachingSource(WindowsEntries), ["cameras", "--all-backends"], out var exitCode);
        var json = RunCommand(new DetachingSource(WindowsEntries), ["cameras", "--all-backends", "--json"], out _);

        // Assert: the entries and the camera index come from the same read, so no entry is wrongly "not listed"
        Assert.Equal(0, exitCode);
        Assert.Contains("Backend entries found: 3", text);
        Assert.Contains("  Camera:      0 (preferred entry)", text);
        Assert.Contains("  Camera:      0 (alternative to MediaFoundation)", text);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(1, document.RootElement.GetProperty("cameras").GetArrayLength());
        Assert.Equal(2, document.RootElement.GetProperty("cameras")[0].GetProperty("backends").GetArrayLength());
        Assert.True(document.RootElement.GetProperty("allBackends").GetBoolean());
        Assert.Equal(1, document.RootElement.GetProperty("unusable").GetArrayLength());
    }

    /// <summary>
    ///     Test that <c>--all-backends</c> over a source without entries says so and still succeeds.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_AllBackendsWithoutEntries_SaysNoneAndSucceeds()
    {
        // Arrange: a source without entries

        // Act: run the command with the option
        var output = RunCommand([], ["cameras", "--all-backends"], out var exitCode);

        // Assert: the plain message, and exit code 0
        Assert.Equal("No backend entries found.", output.TrimEnd());
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Test that a null context is rejected.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: a valid enumerator
        var enumerator = new CameraEnumerator(new FakeCameraSource([]));

        // Act / Assert: a null context throws
        Assert.Throws<ArgumentNullException>(() => CamerasCommand.Run(null!, enumerator));
    }

    /// <summary>
    ///     Test that a null enumerator is rejected.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_NullEnumerator_ThrowsArgumentNullException()
    {
        // Arrange: a valid context
        using var context = Context.Create(["--silent"]);

        // Act / Assert: a null enumerator throws
        Assert.Throws<ArgumentNullException>(() => CamerasCommand.Run(context, null!));
    }
}
