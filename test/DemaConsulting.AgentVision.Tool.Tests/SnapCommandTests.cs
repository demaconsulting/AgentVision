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
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Unit tests for the SnapCommand class.
/// </summary>
[Collection("Sequential")]
public class SnapCommandTests
{
    /// <summary>
    ///     The camera that the fake source reports, with a large and a small format.
    /// </summary>
    private static readonly CameraInfo DeskCamera = new(
        "Fake:0",
        "Desk Camera",
        "Desk Camera (Fake)",
        "Fake",
        [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 15)]);

    /// <summary>
    ///     What a run of the command wrote and returned.
    /// </summary>
    /// <param name="Output">The text written to the console output.</param>
    /// <param name="Error">The text written to the console error channel.</param>
    /// <param name="ExitCode">The exit code of the context.</param>
    private sealed record RunResult(string Output, string Error, int ExitCode);

    /// <summary>
    ///     Runs the command over a fake source and captures what it writes.
    /// </summary>
    /// <param name="source">The fake source.</param>
    /// <param name="arguments">The command-line arguments of the context.</param>
    /// <returns>The captured output, error output, and exit code.</returns>
    private static RunResult RunCommand(FakeCameraSource source, params string[] arguments)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errorWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errorWriter);
            using var context = Context.Create(arguments);

            SnapCommand.Run(context, new CameraSnapper(source));

            return new RunResult(outWriter.ToString(), errorWriter.ToString(), context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Creates a fake source with the desk camera.
    /// </summary>
    /// <returns>The source.</returns>
    private static FakeCameraSource CreateSource() => new([DeskCamera]);

    /// <summary>
    ///     Creates a folder for the output files of one test.
    /// </summary>
    /// <returns>The path of the new folder.</returns>
    private static string CreateFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"snap_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>
    ///     Reads the size of a picture file through the library.
    /// </summary>
    /// <param name="path">The picture file.</param>
    /// <returns>The width and height in pixels.</returns>
    private static (int Width, int Height) ReadSize(string path)
    {
        using var image = CameraImage.Decode(File.ReadAllBytes(path));
        return (image.Width, image.Height);
    }

    /// <summary>
    ///     Test that the result lines of a text snap come before its warnings, so that a reader sees what was saved
    ///     before what to check.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DarkPictureSeveralOutputs_ResultLinesComeBeforeWarnings()
    {
        // Arrange: a camera that sees nothing, two outputs, and one writer behind both console channels so that their order shows
        var folder = CreateFolder();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var combined = new StringWriter();
            var shared = TextWriter.Synchronized(combined);
            Console.SetOut(shared);
            Console.SetError(shared);
            using var context = Context.Create(
            [
                "snap", "--camera", "0", "--warmup", "0",
                "--output", Path.Combine(folder, "a.png"), "--output", Path.Combine(folder, "b.png")
            ]);

            // Act: take the pictures
            SnapCommand.Run(context, new CameraSnapper(new FakeCameraSource([DeskCamera]) { SolidLevel = 5 }));

            // Assert: both result lines precede the first warning
            var lines = combined.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            Assert.Equal(4, lines.Length);
            Assert.StartsWith("Saved ", lines[0], StringComparison.Ordinal);
            Assert.StartsWith("Saved ", lines[1], StringComparison.Ordinal);
            Assert.StartsWith("Warning: The saved picture ", lines[2], StringComparison.Ordinal);
            Assert.StartsWith("Warning: The saved picture ", lines[3], StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the command saves a picture of the fake camera and reports it.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_FakeCamera_SavesFileAndReportsIt()
    {
        // Arrange: a fake camera and an output file in a new folder
        var folder = CreateFolder();
        try
        {
            var path = Path.Combine(folder, "frame.png");

            // Act: snap camera 0 without warm-up
            var result = RunCommand(CreateSource(), "snap", "--camera", "0", "--output", path, "--warmup", "0");

            // Assert: the file has the size of the best format, the message reports it, and nothing failed
            Assert.Equal(0, result.ExitCode);
            Assert.Equal($"Saved {path} (64x48) from Desk Camera; frame 64x48, region 0,0,64,48; camera opened for this snap", result.Output.TrimEnd());
            Assert.Equal(string.Empty, result.Error);
            Assert.Equal((64, 48), ReadSize(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the command saves the region, scale, and grid that the options ask for, and that the line names the
    ///     size of the picture, the size of the frame, and the region of the frame in pixels.
    /// </summary>
    /// <param name="options">The output options of the command line, separated by spaces.</param>
    /// <param name="width">The expected width of the picture.</param>
    /// <param name="height">The expected height of the picture.</param>
    /// <param name="region">The expected region as the line prints it.</param>
    [Theory]
    [InlineData("--crop 8,6,32,24", 32, 24, "8,6,32,24")]
    [InlineData("--region 0.5,0.5,0.5,0.5", 32, 24, "32,24,32,24")]
    [InlineData("--cell B2", 8, 8, "8,8,8,8")]
    [InlineData("--cell b2:c3 --grid-size 4x3", 32, 32, "16,16,32,32")]
    [InlineData("--max-size 32", 32, 24, "0,0,64,48")]
    [InlineData("--scale 0.25", 16, 12, "0,0,64,48")]
    [InlineData("--grid", 64, 48, "0,0,64,48")]
    [InlineData("--cell C3:D4 --max-size 16 --grid", 16, 16, "16,16,16,16")]
    public void SnapCommand_Run_OutputOptions_SavesPictureAndReportsSizeFrameAndRegion(
        string options, int width, int height, string region)
    {
        // Arrange: a fake camera and an output file in a new folder
        var folder = CreateFolder();
        try
        {
            var path = Path.Combine(folder, "out.png");
            var arguments = new[] { "snap", "--camera", "0", "--output", path, "--warmup", "0" }
                .Concat(options.Split(' '))
                .ToArray();

            // Act: snap with the output options
            var result = RunCommand(CreateSource(), arguments);

            // Assert: the file and the line agree on the size, and the line names the frame and the region
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(
                $"Saved {path} ({width}x{height}) from Desk Camera; frame 64x48, region {region}; camera opened for this snap",
                result.Output.TrimEnd());
            Assert.Equal((width, height), ReadSize(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a cell outside the grid is an error of the command, before the camera is touched.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CellOutsideGrid_WritesErrorBeforeCameraIsTouched()
    {
        // Arrange: a fake camera
        var folder = CreateFolder();
        try
        {
            var source = CreateSource();

            // Act: snap a cell that does not exist in the 8x6 grid
            var result = RunCommand(
                source, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--cell", "I9");

            // Assert: an error that names the cell and the grid, no camera call, and no file
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error: The cell 'I9' does not exist in the 8x6 grid", result.Error);
            Assert.DoesNotContain("(Parameter", result.Error);
            Assert.Equal(0, source.OpenCount);
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the camera can be chosen by its name and that the camera is closed afterwards.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CameraByName_SavesFileAndClosesCamera()
    {
        // Arrange: a fake camera
        var folder = CreateFolder();
        try
        {
            var source = CreateSource();

            // Act: snap the camera by its name
            var result = RunCommand(
                source, "snap", "--camera", "Desk Camera", "--output", Path.Combine(folder, "a.jpg"), "--warmup", "0");

            // Assert: the file exists, and the one device that was opened was disposed
            Assert.Equal(0, result.ExitCode);
            Assert.True(File.Exists(Path.Combine(folder, "a.jpg")));
            Assert.Equal(1, source.OpenCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the crop, size, frame rate, and warm-up options reach the library.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_WithCropAndFormat_PassesOptions()
    {
        // Arrange: a fake camera with a large and a small format
        var folder = CreateFolder();
        try
        {
            var path = Path.Combine(folder, "crop.bmp");
            var source = CreateSource();

            // Act: ask for the small format and a region of it
            var result = RunCommand(
                source,
                "snap", "--camera", "0", "--output", path, "--capture-width", "32", "--capture-height", "24", "--fps", "15",
                "--crop", "4,2,8,6", "--warmup", "20");

            // Assert: the small format was opened and the file holds only the region
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(new CameraFormat(32, 24, "JPEG", 15), source.LastFormat);
            Assert.Equal((8, 6), ReadSize(path));
            Assert.Contains("(8x6)", result.Output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that an unknown camera gives an error message and exit code 1, and that no camera is opened.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CameraNotFound_WritesErrorAndExitCodeOne()
    {
        // Arrange: a fake source with one camera and a request for another
        var folder = CreateFolder();
        try
        {
            var path = Path.Combine(folder, "none.png");
            var source = CreateSource();

            // Act: snap camera 99
            var result = RunCommand(source, "snap", "--camera", "99", "--output", path);

            // Assert: the error names the camera on the error channel, nothing was opened or written
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error: Camera '99' was not found", result.Error);
            Assert.Contains("Desk Camera", result.Error);
            Assert.Equal(string.Empty, result.Output);
            Assert.Equal(0, source.OpenCount);
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a camera that cannot be opened gives an error message and exit code 1.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_OpenFailure_WritesErrorAndExitCodeOne()
    {
        // Arrange: a source whose camera cannot be opened, as when another program holds it
        var folder = CreateFolder();
        try
        {
            var source = new FakeCameraSource([DeskCamera]) { OpenFailure = new IOException("The camera is in use.") };

            // Act: snap the camera
            var result = RunCommand(source, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"));

            // Assert: the error names the camera and the cause
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error:", result.Error);
            Assert.Contains("Desk Camera", result.Error);
            Assert.False(File.Exists(Path.Combine(folder, "a.png")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a camera that fails while it is used gives an error message and exit code 1, and is released.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CameraFails_WritesErrorAndReleasesCamera()
    {
        // Arrange: a camera that reports a failure as soon as it is opened and delivers no frame
        var folder = CreateFolder();
        try
        {
            var source = new FakeCameraSource([DeskCamera])
            {
                Streams = false,
                FaultAfterOpen = new IOException("The camera was unplugged.")
            };

            // Act: snap the camera
            var result = RunCommand(
                source, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--warmup", "0");

            // Assert: the failure is reported, no file is written, and the camera was released
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error:", result.Error);
            Assert.False(File.Exists(Path.Combine(folder, "a.png")));
            Assert.Equal(1, source.OpenCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a missing output folder is created, so the picture is saved into it.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_OutputDirectoryMissing_CreatesFolderAndSaves()
    {
        // Arrange: an output file two folders below a temporary folder that does not exist
        var root = Path.Combine(Path.GetTempPath(), $"snap_missing_{Guid.NewGuid()}");
        var path = Path.Combine(root, "pictures", "frame.png");
        try
        {
            // Act: snap the camera
            var result = RunCommand(CreateSource(), "snap", "--camera", "0", "--output", path, "--warmup", "0");

            // Assert: the folder was created and the picture saved into it
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(string.Empty, result.Error);
            Assert.Equal((64, 48), ReadSize(path));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Test that an output folder that cannot be created (an existing file has its name) gives one error message
    ///     and exit code 1 before the camera is opened.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_OutputFolderIsFile_WritesErrorAndExitCodeOne()
    {
        // Arrange: an existing file used as the folder of the output file
        var blocker = Path.GetTempFileName();
        var source = CreateSource();
        try
        {
            // Act: snap the camera into the blocked folder
            var result = RunCommand(source, "snap", "--camera", "0", "--output", Path.Combine(blocker, "frame.png"));

            // Assert: one error line with a single prefix, exit code 1, and the camera was never opened
            Assert.Equal(1, result.ExitCode);
            Assert.StartsWith("Error: ", result.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", result.Error, StringComparison.Ordinal);
            Assert.Equal(0, source.OpenCount);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that an unsupported file extension gives a clear error message without library parameter details.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_UnsupportedExtension_WritesErrorWithoutParameterSuffix()
    {
        // Arrange: a request for a GIF file
        var source = CreateSource();

        // Act: snap the camera
        var result = RunCommand(source, "snap", "--camera", "0", "--output", "frame.gif");

        // Assert: the error lists what is supported, hides the parameter name of the library, and opens nothing
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("not supported", result.Error);
        Assert.Contains(".png", result.Error);
        Assert.DoesNotContain("(Parameter", result.Error);
        Assert.Equal(0, source.OpenCount);
    }

    /// <summary>
    ///     Test that a crop outside the picture gives an error message and exit code 1 before the camera is opened.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CropOutsidePicture_WritesErrorAndExitCodeOne()
    {
        // Arrange: a crop that reaches beyond the 64x48 picture
        var folder = CreateFolder();
        try
        {
            var source = CreateSource();

            // Act: snap the camera
            var result = RunCommand(
                source, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--crop", "60,40,10,10");

            // Assert: the error says that the area does not fit, and the camera was never opened
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("does not fit", result.Error);
            Assert.DoesNotContain("(Parameter", result.Error);
            Assert.Equal(0, source.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a silent context keeps the result off the console but still saves the file.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_SilentContext_WritesNothingToConsole()
    {
        // Arrange: a fake camera
        var folder = CreateFolder();
        try
        {
            var path = Path.Combine(folder, "quiet.png");

            // Act: snap with the silent flag
            var result = RunCommand(CreateSource(), "--silent", "snap", "--camera", "0", "--output", path, "--warmup", "0");

            // Assert: nothing reached the console, the run succeeded, and the file exists
            Assert.Equal(string.Empty, result.Output);
            Assert.Equal(string.Empty, result.Error);
            Assert.Equal(0, result.ExitCode);
            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a silent context still fails with exit code 1 when the camera is unknown.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_SilentContextWithError_StillExitsNonZero()
    {
        // Arrange / Act: snap an unknown camera with the silent flag
        var result = RunCommand(CreateSource(), "--silent", "snap", "--camera", "7", "--output", "none.png");

        // Assert: the console is quiet, and the exit code still reports the failure
        Assert.Equal(string.Empty, result.Error);
        Assert.Equal(1, result.ExitCode);
    }

    /// <summary>
    ///     Test that the result and the errors are also written to the log file when logging is on.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_LogFile_ReceivesOutput()
    {
        // Arrange: a fake camera, a folder, and a log file
        var folder = CreateFolder();
        try
        {
            var logFile = Path.Combine(folder, "snap.log");
            var path = Path.Combine(folder, "logged.png");

            // Act: a successful snap and a failed one, both logged
            RunCommand(
                CreateSource(),
                "--silent", "--log", logFile, "snap", "--camera", "0", "--output", path, "--warmup", "0");
            var failedLog = Path.Combine(folder, "failed.log");
            RunCommand(CreateSource(), "--silent", "--log", failedLog, "snap", "--camera", "5", "--output", path);

            // Assert: the log files hold the result and the error
            Assert.Contains("Saved ", File.ReadAllText(logFile));
            Assert.Contains("Error: Camera '5' was not found", File.ReadAllText(failedLog));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a context without the required options is rejected by the command that is called directly.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_ContextWithoutCamera_ThrowsInvalidOperationException()
    {
        // Arrange: a context that asks for help and so has no camera or output file
        using var context = Context.Create(["snap", "--help"]);

        // Act / Assert: the command refuses to run without them
        Assert.Throws<InvalidOperationException>(() => SnapCommand.Run(context, new CameraSnapper(CreateSource())));
    }

    /// <summary>
    ///     Test that a context without an output file is rejected by the command that is called directly.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_ContextWithoutOutput_ThrowsInvalidOperationException()
    {
        // Arrange: a context that has a camera but no output file
        using var context = Context.Create(["snap", "--camera", "0", "--help"]);

        // Act / Assert: the command refuses to run without it
        Assert.Throws<InvalidOperationException>(() => SnapCommand.Run(context, new CameraSnapper(CreateSource())));
    }

    /// <summary>
    ///     Test that a null context is rejected.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: a valid snapper
        var snapper = new CameraSnapper(CreateSource());

        // Act / Assert: a null context throws
        Assert.Throws<ArgumentNullException>(() => SnapCommand.Run(null!, snapper));
    }

    /// <summary>
    ///     Test that a null snapper is rejected.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_NullSnapper_ThrowsArgumentNullException()
    {
        // Arrange: a valid context
        using var context = Context.Create(["--silent"]);

        // Act / Assert: a null snapper throws
        Assert.Throws<ArgumentNullException>(() => SnapCommand.Run(context, null!));
    }

    /// <summary>
    ///     Runs the command with an endpoint, so that it routes to a daemon when one runs there.
    /// </summary>
    /// <param name="source">The fake source of the in-process snapper.</param>
    /// <param name="endpoint">The endpoint to prefer.</param>
    /// <param name="arguments">The command-line arguments of the context.</param>
    /// <returns>The captured output, error output, and exit code.</returns>
    private static RunResult RunRouted(FakeCameraSource source, DaemonEndpoint endpoint, params string[] arguments)
    {
        var result = CommandCapture.Run(
            context => SnapCommand.Run(context, new CameraSnapper(source), endpoint),
            arguments);
        return new RunResult(result.Output, result.Error, result.ExitCode);
    }

    /// <summary>
    ///     Test that a snap goes to the daemon when one runs, and that the camera is opened once for many snaps.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonRunning_RoutesToDaemonAndOpensCameraOnce()
    {
        // Arrange: a running daemon over a fake camera, and a local source that must stay unused
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            var local = CreateSource();
            var first = Path.Combine(folder, "first.png");
            var second = Path.Combine(folder, "second.png");

            // Act: snap the camera twice through the endpoint of the daemon
            var one = RunRouted(local, daemon.Endpoint, "snap", "--camera", "0", "--output", first, "--warmup", "0");
            var two = RunRouted(local, daemon.Endpoint, "snap", "--camera", "0", "--output", second, "--warmup", "0");

            // Assert: both pictures were saved by the daemon, which opened the camera once; this process opened none
            Assert.Equal(0, one.ExitCode);
            Assert.Equal(0, two.ExitCode);
            Assert.Equal((64, 48), ReadSize(first));
            Assert.Equal((64, 48), ReadSize(second));
            Assert.Equal(1, daemon.Source.OpenCount);
            Assert.Equal(0, local.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a missing output folder is created before a snap that goes to the daemon, so that the daemon saves
    ///     the picture into it.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonRunning_OutputDirectoryMissing_CreatesFolderAndDaemonSaves()
    {
        // Arrange: a running daemon over a fake camera, a local source that must stay unused, and an output file two
        // folders below a folder that does not exist yet
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            var local = CreateSource();
            var missing = Path.Combine(folder, "new", "pictures");
            var path = Path.Combine(missing, "frame.png");

            // Act: snap the camera through the endpoint of the daemon
            var result = RunRouted(local, daemon.Endpoint, "snap", "--camera", "0", "--output", path, "--warmup", "0");

            // Assert: the folder was created, the daemon saved the picture into it, and this process opened no camera
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(string.Empty, result.Error);
            Assert.True(Directory.Exists(missing), "The missing output folder must be created.");
            Assert.Equal((64, 48), ReadSize(path));
            Assert.Equal(1, daemon.Source.OpenCount);
            Assert.Equal(0, local.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the result line is the same whether the picture came from the daemon or from this process.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonOrInProcess_PrintsTheSameLine()
    {
        // Arrange: one folder, a running daemon, and an endpoint that nobody serves
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "frame.png");

            // Act: snap through the daemon, then in this process, with the same arguments
            var viaDaemon = RunRouted(
                CreateSource(), daemon.Endpoint, "snap", "--camera", "0", "--output", path, "--warmup", "0");
            var inProcess = RunRouted(
                CreateSource(), idle.NewEndpoint(), "snap", "--camera", "0", "--output", path, "--warmup", "0");

            // Assert: the two lines are equal
            Assert.Equal(0, viaDaemon.ExitCode);
            Assert.Equal(0, inProcess.ExitCode);
            Assert.Equal(inProcess.Output, viaDaemon.Output);
            Assert.Equal($"Saved {path} (64x48) from Desk Camera; frame 64x48, region 0,0,64,48; camera opened for this snap", viaDaemon.Output.TrimEnd());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the output options give the same line and the same picture bytes whether the daemon or this process
    ///     takes the picture.
    /// </summary>
    /// <param name="options">The output options of the command line, separated by spaces.</param>
    [Theory]
    [InlineData("--crop 8,6,32,24")]
    [InlineData("--region 0.25,0.25,0.5,0.5 --scale 0.5")]
    [InlineData("--cell C3:D4")]
    [InlineData("--max-size 32 --grid")]
    [InlineData("--cell B2:C3 --grid-size 4x3 --grid --max-size 24")]
    public void SnapCommand_Run_OutputOptionsDaemonOrInProcess_PrintsTheSameLineAndSavesTheSameBytes(string options)
    {
        // Arrange: one folder, a running daemon, and an endpoint that nobody serves
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "frame.png");
            var arguments = new[] { "snap", "--camera", "0", "--output", path, "--warmup", "0" }
                .Concat(options.Split(' '))
                .ToArray();

            // Act: snap through the daemon and keep the file, then snap in this process over the same file
            var viaDaemon = RunRouted(CreateSource(), daemon.Endpoint, arguments);
            var daemonBytes = File.ReadAllBytes(path);
            File.Delete(path);
            var inProcess = RunRouted(CreateSource(), idle.NewEndpoint(), arguments);

            // Assert: the lines are equal, and so are the bytes of the pictures
            Assert.Equal(0, viaDaemon.ExitCode);
            Assert.Equal(0, inProcess.ExitCode);
            Assert.Equal(inProcess.Output, viaDaemon.Output);
            Assert.Equal(daemonBytes, File.ReadAllBytes(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the command takes the picture in this process when no daemon runs.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_NoDaemon_TakesPictureInProcess()
    {
        // Arrange: an endpoint that nobody serves, and a local source
        var folder = CreateFolder();
        using var idle = new TempFolder();
        try
        {
            var local = CreateSource();

            // Act: snap with that endpoint
            var result = RunRouted(
                local, idle.NewEndpoint(), "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--warmup", "0");

            // Assert: this process opened the camera and closed it again
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(1, local.OpenCount);
            Assert.Equal(1, local.DisposeCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the overload without an endpoint never uses a daemon, so that tests do not depend on one.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_SnapperOverload_IgnoresRunningDaemon()
    {
        // Arrange: a running daemon, and a local source
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            var local = CreateSource();

            // Act: snap with the overload that takes only the snapper
            var result = RunCommand(
                local, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--warmup", "0");

            // Assert: the picture came from this process
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(1, local.OpenCount);
            Assert.Equal(0, daemon.Source.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a snap that names another capture format than the one the daemon holds a camera open in still saves
    ///     the picture, exits 0, and warns on stderr with the open format and the way to change it.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonCameraOpenInOtherFormat_SavesPictureAndWarnsOnStderr()
    {
        // Arrange: a daemon whose camera 0 is opened by a first snap in its default (largest) format
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            var path = Path.Combine(folder, "second.png");
            RunRouted(
                CreateSource(), daemon.Endpoint, "snap", "--camera", "0", "--output", Path.Combine(folder, "first.png"), "--warmup", "0");

            // Act: snap again and ask for the small format
            var result = RunRouted(
                CreateSource(),
                daemon.Endpoint,
                "snap", "--camera", "0", "--output", path, "--capture-width", "32", "--capture-height", "24");

            // Assert: the picture is in the open format, the result line is the usual one, and the warning is on stderr
            Assert.Equal(0, result.ExitCode);
            Assert.Equal($"Saved {path} (64x48) from Desk Camera; frame 64x48, region 0,0,64,48", result.Output.TrimEnd());
            Assert.Equal((64, 48), ReadSize(path));
            Assert.StartsWith("Warning: ", result.Error);
            Assert.Contains("already open in 64x48 JPEG 30 fps", result.Error);
            Assert.Contains("32x24 JPEG 15 fps", result.Error);
            Assert.Contains("agentvision close --camera 0", result.Error);
            Assert.Contains("agentvision open --camera 0 --capture-width 32 --capture-height 24", result.Error);
            Assert.Equal(1, daemon.Source.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the commands the warning suggests can be copied and run when the camera name has a space.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonConflictWithSpaceInCameraName_SuggestsQuotedCommands()
    {
        // Arrange: a daemon whose camera is opened by a first snap, by its name with a space
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            RunRouted(
                CreateSource(), daemon.Endpoint, "snap", "--camera", "Desk Camera", "--output", Path.Combine(folder, "first.png"),
                "--warmup", "0");

            // Act: snap again by the name and ask for the small format
            var result = RunRouted(
                CreateSource(),
                daemon.Endpoint,
                "snap", "--camera", "Desk Camera", "--output", Path.Combine(folder, "second.png"), "--capture-width", "32");

            // Assert: the suggested commands quote the name, so each reads back as one argument
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("agentvision close --camera \"Desk Camera\"'", result.Error);
            Assert.Contains("agentvision open --camera \"Desk Camera\" --capture-width 32'", result.Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that an argument of a suggested command is quoted only when it needs it.
    /// </summary>
    /// <param name="value">The argument.</param>
    /// <param name="expected">The text in the suggested command.</param>
    [Theory]
    [InlineData("0", "0")]
    [InlineData("Webcam", "Webcam")]
    [InlineData("Desk Camera", "\"Desk Camera\"")]
    [InlineData("Cam \"One\"", "\"Cam \\\"One\\\"\"")]
    [InlineData("", "\"\"")]
    [InlineData("Fake:0", "Fake:0")]
    public void SnapCommand_QuoteArgument_Value_QuotesOnlyWhenNeeded(string value, string expected)
    {
        // Act & Assert: whitespace, quotes, and the empty value are quoted; a plain value is not
        Assert.Equal(expected, SnapCommand.QuoteArgument(value));
    }

    /// <summary>
    ///     Test that the warm-up of the command line reaches the options of opening a camera, and is left to the library
    ///     default when it is not given.
    /// </summary>
    [Fact]
    public void SnapCommand_BuildOpenOptions_Warmup_IsForwardedOrLeftToTheLibraryDefault()
    {
        // Arrange: a context with a warm-up and one without
        using var given = Context.Create(["snap", "--camera", "0", "--output", "f.png", "--warmup", "20"]);
        using var none = Context.Create(["snap", "--camera", "0", "--output", "f.png"]);

        // Act: map both to the options of opening a camera
        var forwarded = SnapCommand.BuildOpenOptions(given);
        var defaulted = SnapCommand.BuildOpenOptions(none);

        // Assert: the given warm-up is in milliseconds, and the other is the default of the library
        Assert.Equal(TimeSpan.FromMilliseconds(20), forwarded.WarmUp);
        Assert.Equal(new CameraOpenOptions().WarmUp, defaulted.WarmUp);
    }

    /// <summary>
    ///     Test that no warning is written when the capture options select the format that is open, when none is given,
    ///     and when the snap itself opens the camera with them.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonNoConflict_WritesNoWarning()
    {
        // Arrange: a daemon, and a folder for the pictures
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            string Snap(string name, params string[] options) =>
                RunRouted(
                    CreateSource(),
                    daemon.Endpoint,
                    ["snap", "--camera", "0", "--output", Path.Combine(folder, name), "--warmup", "0", .. options]).Error;

            // Act: the first snap opens the camera in the small format with the options; then ask for that format again,
            // for nothing, and for the size that selects the same format
            var opening = Snap("a.png", "--capture-width", "32", "--capture-height", "24");
            var same = Snap("b.png", "--capture-width", "32", "--capture-height", "24");
            var none = Snap("c.png");
            var widthOnly = Snap("d.png", "--capture-width", "32");

            // Assert: no warning in any of them
            Assert.Equal(string.Empty, opening + same + none + widthOnly);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a very dark picture is saved and reported as usual and gets one warning that names the brightness and
    ///     the likely causes, with exit code 0, with the same words and the same result line on both routes.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DarkPicture_WarnsOnStderrOnBothRoutesAndKeepsExitCodeZero()
    {
        // Arrange: a camera that sees nothing (gray level 5, which is 2% of full scale), a running daemon over an equal
        // camera, and an endpoint that nobody serves
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]) { SolidLevel = 5 });
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "dark.png");
            var arguments = new[] { "snap", "--camera", "0", "--output", path, "--warmup", "0" };

            // Act: take the picture through the daemon and in this process
            var viaDaemon = RunRouted(CreateSource(), daemon.Endpoint, arguments);
            var inProcess = RunRouted(new FakeCameraSource([DeskCamera]) { SolidLevel = 5 }, idle.NewEndpoint(), arguments);

            // Assert: success with the usual line, the picture exists, and the warning is the same one on both routes
            const string warning = "Warning: The saved picture is very dark (mean brightness 2% of full scale). " +
                                   "Check the lighting, a privacy shutter, or the lens cover, then snap again.";
            Assert.Equal(0, viaDaemon.ExitCode);
            Assert.Equal(0, inProcess.ExitCode);
            Assert.Equal($"Saved {path} (64x48) from Desk Camera; frame 64x48, region 0,0,64,48; camera opened for this snap", viaDaemon.Output.TrimEnd());
            Assert.Equal(inProcess.Output, viaDaemon.Output);
            Assert.Equal(warning, viaDaemon.Error.TrimEnd());
            Assert.Equal(warning, inProcess.Error.TrimEnd());
            Assert.Equal((64, 48), ReadSize(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the warning appears exactly below 8% of full scale: a gray level of 20 (7.8%) is dark and a level of
    ///     21 (8.2%) and a bright picture are not, on both routes.
    /// </summary>
    /// <param name="level">The gray level of the picture.</param>
    /// <param name="expectedWarning">Whether the warning is expected.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    [InlineData(200, false)]
    public void SnapCommand_Run_BrightnessAroundThreshold_WarnsOnlyBelowEightPercentOnBothRoutes(byte level, bool expectedWarning)
    {
        // Arrange: a daemon and a local source whose cameras see one gray level, and an endpoint that nobody serves
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]) { SolidLevel = level });
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "frame.png");
            var arguments = new[] { "snap", "--camera", "0", "--output", path, "--warmup", "0" };

            // Act: take the picture through the daemon and in this process
            var viaDaemon = RunRouted(CreateSource(), daemon.Endpoint, arguments);
            var inProcess = RunRouted(new FakeCameraSource([DeskCamera]) { SolidLevel = level }, idle.NewEndpoint(), arguments);

            // Assert: both succeed, and both warn or neither does
            Assert.Equal(0, viaDaemon.ExitCode);
            Assert.Equal(0, inProcess.ExitCode);
            Assert.Equal(expectedWarning, viaDaemon.Error.Contains("very dark", StringComparison.Ordinal));
            Assert.Equal(expectedWarning, inProcess.Error.Contains("very dark", StringComparison.Ordinal));
            Assert.Equal(inProcess.Error, viaDaemon.Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that --silent suppresses the warning about a dark picture on the console, that --log keeps it, and that
    ///     the exit code stays 0.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DarkPictureWarning_SilentSuppressesAndLogKeeps()
    {
        // Arrange: a camera that sees nothing, and a log file
        var folder = CreateFolder();
        try
        {
            var log = Path.Combine(folder, "snap.log");

            // Act: snap silently into a log
            var result = RunCommand(
                new FakeCameraSource([DeskCamera]) { SolidLevel = 0 },
                "snap", "--camera", "0", "--output", Path.Combine(folder, "dark.png"), "--warmup", "0", "--silent", "--log", log);

            // Assert: nothing on the console, success, and the warning in the log
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(string.Empty, result.Output + result.Error);
            Assert.Contains("Warning: The saved picture is very dark", File.ReadAllText(log), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that --silent suppresses the warning on the console, that --log keeps it, and that the exit code stays 0.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_ConflictWarning_SilentSuppressesAndLogKeeps()
    {
        // Arrange: a daemon whose camera is open in the large format, and a log file
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            RunRouted(
                CreateSource(), daemon.Endpoint, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.png"), "--warmup", "0");
            var log = Path.Combine(folder, "snap.log");

            // Act: snap with the small format, silently, into a log
            var result = RunRouted(
                CreateSource(),
                daemon.Endpoint,
                "snap", "--camera", "0", "--output", Path.Combine(folder, "b.png"), "--capture-width", "32", "--silent", "--log", log);

            // Assert: nothing on the console, success, and the warning in the log
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(string.Empty, result.Output + result.Error);
            Assert.Contains("Warning: ", File.ReadAllText(log));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the in-process route opens the camera itself, so that its capture options always apply and no
    ///     warning can arise, and that it prints the same line as a daemon that opens the camera with the same options.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_CaptureOptionsOnColdCamera_SameLineAndNoWarningOnBothRoutes()
    {
        // Arrange: a daemon that has not opened the camera, and an endpoint that nobody serves
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "frame.png");
            var arguments = new[] { "snap", "--camera", "0", "--output", path, "--capture-width", "32", "--capture-height", "24", "--warmup", "0" };

            // Act: take the picture through the daemon and in this process
            var viaDaemon = RunRouted(CreateSource(), daemon.Endpoint, arguments);
            var local = CreateSource();
            var inProcess = RunRouted(local, idle.NewEndpoint(), arguments);

            // Assert: both opened the small format, print the same line, and warn about nothing
            Assert.Equal(new CameraFormat(32, 24, "JPEG", 15), daemon.Source.LastFormat);
            Assert.Equal(new CameraFormat(32, 24, "JPEG", 15), local.LastFormat);
            Assert.Equal(inProcess.Output, viaDaemon.Output);
            Assert.Equal(string.Empty, viaDaemon.Error + inProcess.Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a camera that cannot be opened without a capture option gets the hint about the capture format
    ///     on both routes, and that no hint is given when the user already chose a format.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_OpenFailure_HintNamesCaptureOptionsOnlyWithoutThem()
    {
        // Arrange: a source and a daemon whose camera cannot be opened (the bandwidth of the USB hub is used up)
        var folder = CreateFolder();
        var failing = new FakeCameraSource([DeskCamera]) { OpenFailure = new IOException("Not enough USB bandwidth.") };
        using var daemon = TestDaemon.Start(new FakeCameraSource([DeskCamera]) { OpenFailure = new IOException("Not enough USB bandwidth.") });
        using var idle = new TempFolder();
        try
        {
            var path = Path.Combine(folder, "a.png");

            // Act: snap in process and through the daemon, without and with a capture option
            var inProcess = RunRouted(failing, idle.NewEndpoint(), "snap", "--camera", "0", "--output", path);
            var viaDaemon = RunRouted(CreateSource(), daemon.Endpoint, "snap", "--camera", "0", "--output", path);
            var withOption = RunRouted(failing, idle.NewEndpoint(), "snap", "--camera", "0", "--output", path, "--capture-width", "640");

            // Assert: the hint names the remedy for the first two and is absent from the third
            foreach (var result in new[] { inProcess, viaDaemon })
            {
                Assert.Equal(1, result.ExitCode);
                Assert.Contains("--capture-width 1280 --capture-height 720", result.Error);
                Assert.Contains("USB hub", result.Error);
            }

            Assert.Equal(1, withOption.ExitCode);
            Assert.DoesNotContain("USB hub", withOption.Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a relative output path is made absolute before it is sent, because the daemon runs elsewhere, and
    ///     that the printed line keeps the path as it was typed.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_RelativeOutputWithDaemon_SendsAbsolutePathAndPrintsTypedPath()
    {
        // Arrange: a daemon that records the request and answers with a snap result
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var answer = WireJson.Success(
            "snap",
            new SnapResult(
                [new SavedImageInfo("unused", 10, 8, 0.5, new CropRectangle(2, 4, 10, 8), 20, 16)],
                [new SnapFrame(
                    new SnapCameraInfo(0, "Fake:0", "Desk Camera", "Fake", new CameraFormat(20, 16, "JPEG", 30)),
                    20,
                    16,
                    1,
                    DateTimeOffset.UnixEpoch,
                    false)]));
        string? received = null;
        using var scripted = new ScriptedDaemon(endpoint, answer, line => received = line);

        // Act: snap to a relative path
        var result = RunRouted(CreateSource(), endpoint, "snap", "--camera", "0", "--output", Path.Combine("sub", "rel.png"));

        // Assert: the request carries the absolute path, and the line shows what the user typed
        Assert.Equal(0, result.ExitCode);
        Assert.NotNull(received);
        var output = WireJson.Output(received);
        Assert.NotNull(output);
        Assert.True(Path.IsPathFullyQualified(output));
        Assert.Equal(Path.GetFullPath(Path.Combine("sub", "rel.png")), output);
        Assert.Equal(
            $"Saved {Path.Combine("sub", "rel.png")} (10x8) from Desk Camera; frame 20x16, region 2,4,10,8",
            result.Output.TrimEnd());
    }

    /// <summary>
    ///     Test that a failure of the daemon is an error of the command, without a parameter name, and that the daemon
    ///     goes on.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonReportsErrors_WritesErrorAndDaemonSurvives()
    {
        // Arrange: a running daemon, and a folder for the output
        var folder = CreateFolder();
        using var daemon = TestDaemon.Start(CreateSource());
        try
        {
            var local = CreateSource();

            // Act: ask for an unknown camera, then for an unsupported file type
            var unknown = RunRouted(
                local, daemon.Endpoint, "snap", "--camera", "99", "--output", Path.Combine(folder, "a.png"));
            var badType = RunRouted(
                local, daemon.Endpoint, "snap", "--camera", "0", "--output", Path.Combine(folder, "a.gif"));

            // Assert: each is an error on the error channel, without a parameter suffix, and the daemon still answers
            Assert.Equal(1, unknown.ExitCode);
            Assert.Contains("Error: Camera '99' was not found", unknown.Error);
            Assert.Equal(1, badType.ExitCode);
            Assert.Contains("Error: ", badType.Error);
            Assert.DoesNotContain("(Parameter", badType.Error);
            Assert.Equal(string.Empty, unknown.Output + badType.Output);
            Assert.Equal(Environment.ProcessId, daemon.Client.Ping().ProcessId);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a daemon of another protocol version is an error with the way to replace it, and that the command
    ///     does not fall back to taking the picture itself.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_DaemonOfOtherVersion_WritesErrorWithRemedyAndDoesNotFallBack()
    {
        // Arrange: a daemon that answers every request with a protocol version error, as a version 1 daemon would
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();
        var answer = WireJson.Failure(DaemonErrorKind.ProtocolVersion, "other version", version: 1);
        using var scripted = new ScriptedDaemon(endpoint, answer);
        var local = CreateSource();

        // Act: snap
        var result = RunRouted(local, endpoint, "snap", "--camera", "0", "--output", folder.File("a.png"), "--warmup", "0");

        // Assert: the error names the commands that replace the daemon, and this process opened no camera
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("agentvision stop", result.Error);
        Assert.Equal(0, local.OpenCount);
    }
}
