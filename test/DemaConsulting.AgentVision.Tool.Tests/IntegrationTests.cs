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

using System.Text.RegularExpressions;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;
using DemaConsulting.AgentVision.Tool.Utilities;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Testing;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     System-level integration tests that run the AgentVision Tool application via dotnet.
/// </summary>
[Collection("Sequential")]
public class IntegrationTests
{
    /// <summary>
    ///     The path of the built tool assembly that the tests run with the dotnet host.
    /// </summary>
    private readonly string _dllPath;

    /// <summary>
    ///     Initialize test by locating the AgentVision Tool DLL.
    /// </summary>
    public IntegrationTests()
    {
        // The DLL should be in the same directory as the test assembly
        // because the test project references the main project
        var baseDir = AppContext.BaseDirectory;
        _dllPath = PathHelpers.SafePathCombine(baseDir, "DemaConsulting.AgentVision.Tool.dll");

        Assert.True(File.Exists(_dllPath), $"Could not find AgentVision Tool DLL at {_dllPath}");
    }

    /// <summary>
    ///     Test that version flag outputs version information.
    /// </summary>
    [Fact]
    public void AgentVisionTool_VersionFlag_Provided_OutputsVersion()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with version flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version");

        // Assert: version string is printed; no banner or errors
        Assert.Equal(0, exitCode);
        Assert.Matches(@"\d+\.\d+\.\d+", output);
        Assert.DoesNotContain("Error", output);
        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that help flag outputs usage information.
    /// </summary>
    [Fact]
    public void AgentVisionTool_HelpFlag_Provided_OutputsUsageInformation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with help flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--help");

        // Assert: usage text contains required sections and key flags
        Assert.Equal(0, exitCode);
        Assert.Contains("Usage:", output);
        Assert.Contains("Options:", output);
        Assert.Contains("--version", output);
        Assert.Contains("--help", output);
    }

    /// <summary>
    ///     Test that the usage text of the built tool starts with the quick start, before the commands and options.
    /// </summary>
    [Fact]
    public void AgentVisionTool_HelpFlag_Provided_ShowsQuickStartFirst()
    {
        // Act: run the tool with help flag
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--help");

        // Assert: the quick start with the glance and focus commands comes before the command list
        Assert.Equal(0, exitCode);
        var quickStart = output.IndexOf("Quick start", StringComparison.Ordinal);
        Assert.True(quickStart >= 0, "The usage text has no quick start.");
        Assert.True(quickStart < output.IndexOf("Commands:", StringComparison.Ordinal));
        Assert.Contains("--output overview.png --max-size 640 --grid", output);
        Assert.Contains("--output detail.png --cell C3:D4", output);
    }

    /// <summary>
    ///     Test that a crop that arrives as a single number, as an unquoted PowerShell comma list does, is rejected
    ///     with the hint to quote the value.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_CropSingleNumber_HintsToQuoteTheValue()
    {
        // Act: run the snap command with a crop of one number
        var exitCode = Runner.Run(
            out var output, "dotnet", _dllPath, "snap", "--camera", "0", "--output", "frame.png", "--crop", "100");

        // Assert: the error names the option and tells how to write the value
        Assert.NotEqual(0, exitCode);
        Assert.Contains("--crop requires four integers x,y,width,height", output);
        Assert.Contains("Quote the value", output);
    }

    /// <summary>
    ///     Test that no arguments displays the tool banner and runs default logic.
    /// </summary>
    [Fact]
    public void AgentVisionTool_NoArguments_Invoked_DisplaysBanner()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with no arguments
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath);

        // Assert: banner is displayed with tool name and copyright, the guidance names the help, and the exit code is success
        Assert.Equal(0, exitCode);
        Assert.Contains("AgentVision Tool version", output);
        Assert.Contains("Copyright", output);
        Assert.Contains("No command given.", output);
    }

    /// <summary>
    ///     Test that the commands print no banner, so that their output is only what was asked for.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Banner_CommandsPrintNoBanner()
    {
        // Arrange: a daemon instance of its own, so that status never reaches a daemon of the machine
        var environment = new Dictionary<string, string>
        {
            [DaemonEndpoint.InstanceVariableName] = "t" + Guid.NewGuid().ToString("N")[..8]
        };

        // Act and Assert: the cameras and status commands print the banner on neither channel
        foreach (var command in new[] { "cameras", "status" })
        {
            var exitCode = Runner.RunWithChannels(
                out var stdout, out var stderr, null, environment, "dotnet", _dllPath, command);

            Assert.Equal(0, exitCode);
            Assert.False(string.IsNullOrWhiteSpace(stdout), $"The {command} command printed nothing.");
            Assert.DoesNotContain("AgentVision Tool version", stdout + stderr);
            Assert.DoesNotContain("Copyright", stdout + stderr);
        }
    }

    /// <summary>
    ///     Test that <c>--json</c> makes <c>cameras</c> and <c>status</c> write exactly one JSON object on stdout, and that
    ///     a mistake in the arguments is a JSON error with exit code 1, with nothing on stderr.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Json_CommandsAndErrors_WriteOneObjectOnStdout()
    {
        // Arrange: a daemon instance of its own, so that status never reaches a daemon of the machine
        var environment = new Dictionary<string, string>
        {
            [DaemonEndpoint.InstanceVariableName] = "t" + Guid.NewGuid().ToString("N")[..8]
        };

        // Act and Assert: the cameras and status commands print one object each
        foreach (var command in new[] { "cameras", "status" })
        {
            var exitCode = Runner.RunWithChannels(
                out var stdout, out var stderr, null, environment, "dotnet", _dllPath, command, "--json");

            Assert.Equal(0, exitCode);
            Assert.Equal(string.Empty, stderr);
            using var document = System.Text.Json.JsonDocument.Parse(stdout.Trim());
            Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(command, document.RootElement.GetProperty("command").GetString());
        }

        // Act and Assert: a snap without --output is an error object on stdout
        var failed = Runner.RunWithChannels(
            out var errorOut, out var errorErr, null, environment, "dotnet", _dllPath, "snap", "--camera", "0", "--json");
        Assert.Equal(1, failed);
        Assert.Equal(string.Empty, errorErr);
        using var error = System.Text.Json.JsonDocument.Parse(errorOut.Trim());
        Assert.False(error.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("invalidArguments", error.RootElement.GetProperty("error").GetProperty("kind").GetString());
    }

    /// <summary>
    ///     Test that the options of a picture belong to the <c>--output</c> before them: one that comes before the
    ///     first <c>--output</c> is refused, and so is a region together with the camera <c>all</c>.
    /// </summary>
    [Fact]
    public void AgentVisionTool_SeveralOutputs_MisplacedAndCombinedOptions_AreRefused()
    {
        // Act: a cell before the output, and a cell with all cameras
        var before = Runner.RunWithChannels(
            out _, out var beforeError, null, null, "dotnet", _dllPath, "snap", "--camera", "0", "--cell", "C3", "--output", "f.png");
        var all = Runner.RunWithChannels(
            out _, out var allError, null, null, "dotnet", _dllPath, "snap", "--camera", "all", "--output", "f.png", "--cell", "C3");

        // Assert: both fail with a message that says what to change, before a camera is touched
        Assert.Equal(1, before);
        Assert.Contains("--cell must come after the --output it applies to", beforeError);
        Assert.Equal(1, all);
        Assert.Contains("--cell cannot be used with --camera all", allError);
    }

    /// <summary>
    ///     Test that the built tool snaps several views of one camera and all cameras into one picture, over fake cameras,
    ///     with the command parsed and run as the program does.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_SeveralOutputsAndAllCameras_ThroughTheProgram()
    {
        // Arrange: two fake cameras, a folder, and a daemon instance of its own so that no daemon takes the snap
        using var folder = new TempFolder();
        var source = new FakeCameraSource(
        [
            new CameraInfo("Fake:0", "Desk Camera", "Desk", "Fake", [new CameraFormat(64, 48, "JPEG", 30)]),
            new CameraInfo("Fake:1", "Window Camera", "Window", "Fake", [new CameraFormat(32, 24, "JPEG", 30)])
        ]);
        var variable = DaemonEndpoint.InstanceVariableName;
        var original = Environment.GetEnvironmentVariable(variable);

        try
        {
            Environment.SetEnvironmentVariable(variable, "t" + Guid.NewGuid().ToString("N")[..8]);

            // Act: two views of the first camera, then every camera in one picture
            var views = CommandCapture.Run(
                context => Program.Run(context, source),
                "snap", "--camera", "0", "--warmup", "0",
                "--output", folder.File("overview.png"), "--max-size", "32", "--grid",
                "--output", folder.File("detail.png"), "--cell", "A1");
            var room = CommandCapture.Run(
                context => Program.Run(context, source),
                "snap", "--camera", "all", "--warmup", "0", "--output", folder.File("room.png"));

            // Assert: one line per picture, every file exists, and the room names both cameras
            Assert.Equal(0, views.ExitCode);
            Assert.Equal(2, views.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
            Assert.Equal(0, room.ExitCode);
            Assert.Contains("from 2 cameras (0: Desk Camera, 1: Window Camera)", room.Output);
            Assert.True(File.Exists(folder.File("overview.png")) && File.Exists(folder.File("detail.png")) && File.Exists(folder.File("room.png")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, original);
        }
    }

    /// <summary>
    ///     Test that help, validation, and a run without arguments print the banner first.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Banner_HelpValidateAndNoArguments_PrintBanner()
    {
        // Act and Assert: each of the three runs starts its output with the banner
        foreach (var arguments in new[] { new[] { "--help" }, ["--validate"], Array.Empty<string>() })
        {
            var exitCode = Runner.Run(out var output, "dotnet", [_dllPath, .. arguments]);

            Assert.Equal(0, exitCode);
            Assert.StartsWith("AgentVision Tool version", output.TrimStart());
            Assert.Contains("Copyright (c) DEMA Consulting", output);
        }
    }

    /// <summary>
    ///     Test that the cameras command lists the cameras or reports that there are none, and succeeds.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Cameras_CamerasCommand_ExitsSuccessfully()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the cameras command; the result depends on the machine's cameras
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "cameras");

        // Assert: one of the two results is reported, and finding no camera is not an error
        Assert.Equal(0, exitCode);
        Assert.True(
            output.Contains("No cameras found.") || output.Contains("Cameras found:"),
            $"Neither camera result was reported: {output}");
    }

    /// <summary>
    ///     Test that the cameras command lists one camera for each physical device when two backends report it, over
    ///     fake entries, because the build machines have no camera.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Cameras_FakeBackendEntries_ListsOneCameraPerPhysicalDevice()
    {
        // Arrange: two physical cameras of one model, each reported by two backends, and a legacy entry
        const string first = @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000";
        const string second = @"\\?\usb#vid_0c45&pid_674f&mi_00#6&2aa7c1d3&0&0000";
        CameraFormat[] formats = [new(1280, 720, "JPEG", 30)];
        CameraInfo[] entries =
        [
            new($@"DirectShow:{first}#{{65e8773d}}\global", "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new($@"MediaFoundation:{first}#{{e5323777}}\global", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats),
            new($@"DirectShow:{second}#{{65e8773d}}\global", "Desk Webcam", "Desk Webcam", "DirectShow", formats),
            new($@"MediaFoundation:{second}#{{e5323777}}\global", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats),
            new("VideoForWindows:0", "Default", "Default", "VideoForWindows", formats)
        ];

        // Act: run the tool with the cameras command over those entries
        var result = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource(entries)), "cameras");

        // Assert: two cameras, each through two backends, and nothing of the legacy entry
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Cameras found: 2", result.Output);
        Assert.Contains("Camera 0: Desk Webcam", result.Output);
        Assert.Contains("Camera 1: Desk Webcam", result.Output);
        Assert.Equal(2, result.Output.Split("MediaFoundation (preferred), DirectShow").Length - 1);
        Assert.DoesNotContain("VideoForWindows", result.Output);
    }

    /// <summary>
    ///     Test that the cameras command accepts <c>--all-backends</c> in the built tool and succeeds on any machine.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Cameras_AllBackendsFlag_ExitsSuccessfully()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the cameras command and the option; the result depends on the machine's cameras
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "cameras",
            "--all-backends");

        // Assert: one of the two results is reported, and finding no entry is not an error
        Assert.Equal(0, exitCode);
        Assert.True(
            output.Contains("No backend entries found.") || output.Contains("Backend entries found:"),
            $"Neither backend result was reported: {output}");
    }

    /// <summary>
    ///     Test that the snap command reports an unknown camera on stderr and exits non-zero, on any machine.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_UnknownCamera_ReportsErrorAndExitsNonZero()
    {
        // Arrange: an output file that must not be created
        var path = Path.Combine(Path.GetTempPath(), $"integration_snap_{Guid.NewGuid()}.png");

        // Act: snap camera 99, which no machine has, so no camera is opened
        var exitCode = Runner.RunSeparate(
            out var stdout,
            out var stderr,
            "dotnet",
            _dllPath,
            "snap",
            "--camera",
            "99",
            "--output",
            path);

        // Assert: a clear message on stderr only, a non-zero exit code, and no file
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error: Camera '99' was not found", stderr);
        Assert.DoesNotContain("Error", stdout);
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Test that the snap command rejects a crop that is not four integers.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_InvalidCrop_ReportsErrorAndExitsNonZero()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the snap command with a malformed crop
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "snap",
            "--camera",
            "0",
            "--output",
            "frame.png",
            "--crop",
            "10,20");

        // Assert: the error names the option and the expected form
        Assert.NotEqual(0, exitCode);
        Assert.Contains("--crop requires four integers x,y,width,height", output);
    }

    /// <summary>
    ///     Test that the snap command rejects output options that cannot be combined or are not valid, with the exit
    ///     code of an error and a message that names the options, before any camera is looked up.
    /// </summary>
    /// <param name="options">The output options, separated by spaces.</param>
    /// <param name="expected">The text that the message contains.</param>
    [Theory]
    [InlineData("--crop 0,0,10,10 --region 0,0,1,1", "--crop and --region cannot be used together")]
    [InlineData("--crop 0,0,10,10 --cell C3", "--crop and --cell cannot be used together")]
    [InlineData("--region 0,0,1,1 --cell C3", "--region and --cell cannot be used together")]
    [InlineData("--max-size 640 --scale 0.5", "--max-size and --scale cannot be used together")]
    [InlineData("--grid-size 4x3", "--grid-size requires --grid or --cell")]
    [InlineData("--region 0,0,2,1", "--region requires four numbers")]
    [InlineData("--cell 3C", "--cell requires one cell")]
    [InlineData("--max-size 0", "--max-size requires an integer between 1 and 8192")]
    [InlineData("--scale 1.5", "--scale requires a number above 0 and at most 1")]
    [InlineData("--grid --grid-size 0x6", "--grid-size requires columns and rows as CxR")]
    [InlineData("--cell I9", "does not exist in the 8x6 grid")]
    public void AgentVisionTool_Snap_InvalidOutputOptions_ReportErrorAndExitNonZero(string options, string expected)
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the snap command with the options; a camera that no machine has is never reached
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            [_dllPath, "snap", "--camera", "99", "--output", "frame.png", .. options.Split(' ')]);

        // Assert: the error names the problem, and it is not the missing camera
        Assert.NotEqual(0, exitCode);
        Assert.Contains(expected, output);
        Assert.DoesNotContain("not found", output);
    }

    /// <summary>
    ///     Test that the snap command rejects a missing output file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_MissingOutput_ReportsErrorAndExitsNonZero()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the snap command without --output
        var exitCode = Runner.RunSeparate(
            out var stdout,
            out var stderr,
            "dotnet",
            _dllPath,
            "snap",
            "--camera",
            "0");

        // Assert: the error names the missing option on stderr only
        Assert.NotEqual(0, exitCode);
        Assert.Contains("requires --output", stderr);
        Assert.DoesNotContain("requires --output", stdout);
    }

    /// <summary>
    ///     Test that the capture options of the previous release, --width and --height, are unsupported arguments of the
    ///     tool, so that a script that still uses them fails at once.
    /// </summary>
    /// <param name="option">The removed option.</param>
    [Theory]
    [InlineData("--width")]
    [InlineData("--height")]
    public void AgentVisionTool_Snap_RemovedWidthAndHeightOptions_ReportUnsupportedArgumentAndExitNonZero(string option)
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the snap command with a removed option
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "snap",
            "--camera",
            "0",
            "--output",
            "frame.png",
            option,
            "640");

        // Assert: the option is rejected by name
        Assert.NotEqual(0, exitCode);
        Assert.Contains($"Unsupported argument '{option}'", output);
    }

    /// <summary>
    ///     Test that --capture-width, --capture-height, and --fps are accepted by snap and open, and that they are read
    ///     before the camera is looked up.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_CaptureOptions_AreAcceptedBeforeCameraLookup()
    {
        // Arrange: an output file that must not be created
        var path = Path.Combine(Path.GetTempPath(), $"integration_capture_{Guid.NewGuid()}.png");

        // Act: snap camera 99 (which no machine has) with the three capture options
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "snap",
            "--camera",
            "99",
            "--output",
            path,
            "--capture-width",
            "640",
            "--capture-height",
            "480",
            "--fps",
            "30");

        // Assert: the options parsed, and the only error is the unknown camera
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error: Camera '99' was not found", output);
        Assert.DoesNotContain("Unsupported argument", output);
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Test that a snap that asks for another capture format than the one a hot camera streams in saves the picture,
    ///     exits 0, and writes the warning to the error channel only. The daemon runs in this process over fake
    ///     cameras, because the build machines have no camera.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_CaptureFormatConflict_WarnsOnStderrAndExitsZero()
    {
        // Arrange: a daemon over a camera with a large and a small format, opened by a first snap in the large one
        var camera = new CameraInfo(
            "Fake:0",
            "Desk Camera",
            "Desk Camera (Fake)",
            "Fake",
            [new CameraFormat(64, 48, "JPEG", 30), new CameraFormat(32, 24, "JPEG", 15)]);
        using var daemon = TestDaemon.Start(new FakeCameraSource([camera]));
        var folder = Path.Combine(Path.GetTempPath(), $"integration_conflict_{Guid.NewGuid()}");
        Directory.CreateDirectory(folder);
        try
        {
            var snapper = new CameraSnapper(new FakeCameraSource([camera]));
            var first = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", Path.Combine(folder, "first.png"), "--warmup", "0");

            // Act: snap again, asking for the small format
            var second = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", Path.Combine(folder, "second.png"), "--capture-width", "32");

            // Assert: success with the usual line on stdout, and the warning, naming the remedy, on stderr only
            Assert.Equal(0, first.ExitCode);
            Assert.Equal(string.Empty, first.Error);
            Assert.Equal(0, second.ExitCode);
            Assert.Contains("Saved", second.Output);
            Assert.DoesNotContain("Warning", second.Output);
            Assert.StartsWith("Warning: ", second.Error);
            Assert.Contains("agentvision close --camera 0", second.Error);
            Assert.True(File.Exists(Path.Combine(folder, "second.png")));
            Assert.Equal(1, daemon.Source.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a snap of a very dark picture saves it, prints the usual line on stdout, exits 0, and writes the
    ///     warning to the error channel only, through the daemon and in process. The daemon runs in this process over fake
    ///     cameras, because the build machines have no camera.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_DarkPicture_WarnsOnStderrAndExitsZero()
    {
        // Arrange: a camera that sees nothing, through a daemon and in process
        var camera = new CameraInfo("Fake:0", "Desk Camera", "Desk Camera (Fake)", "Fake", [new CameraFormat(64, 48, "JPEG", 30)]);
        using var daemon = TestDaemon.Start(new FakeCameraSource([camera]) { SolidLevel = 4 });
        var folder = Path.Combine(Path.GetTempPath(), $"integration_dark_{Guid.NewGuid()}");
        Directory.CreateDirectory(folder);
        try
        {
            var snapper = new CameraSnapper(new FakeCameraSource([camera]) { SolidLevel = 4 });

            // Act: snap through the daemon, and in process with an endpoint that nobody serves
            var viaDaemon = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", Path.Combine(folder, "daemon.png"), "--warmup", "0");
            var inProcess = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper),
                "snap", "--camera", "0", "--output", Path.Combine(folder, "local.png"), "--warmup", "0");

            // Assert: success with the usual line on stdout, the picture exists, and the warning is on stderr only
            foreach (var result in new[] { viaDaemon, inProcess })
            {
                Assert.Equal(0, result.ExitCode);
                Assert.StartsWith("Saved ", result.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("Warning", result.Output, StringComparison.Ordinal);
                Assert.StartsWith("Warning: The saved picture is very dark", result.Error, StringComparison.Ordinal);
                Assert.Contains("lighting", result.Error, StringComparison.Ordinal);
            }

            Assert.True(File.Exists(Path.Combine(folder, "daemon.png")));
            Assert.True(File.Exists(Path.Combine(folder, "local.png")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test the glance-then-focus workflow of the tool: a small picture of the whole frame with the grid, then a
    ///     picture of cells, each printing one line that names the picture, the frame, and the region in full-frame
    ///     pixels, and the focus can be reproduced by a crop of that region. The daemon runs in this process over fake
    ///     cameras, because the build machines have no camera.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Snap_GlanceThenFocus_PrintsFrameAndRegionAndCropReproducesFocus()
    {
        // Arrange: a daemon over a camera that delivers a 64x48 gradient, and a folder for the pictures
        var camera = new CameraInfo("Fake:0", "Desk Camera", "Desk Camera (Fake)", "Fake", [new CameraFormat(64, 48, "JPEG", 30)]);
        using var daemon = TestDaemon.Start(new FakeCameraSource([camera]));
        var folder = Path.Combine(Path.GetTempPath(), $"integration_glance_{Guid.NewGuid()}");
        Directory.CreateDirectory(folder);
        try
        {
            var snapper = new CameraSnapper(new FakeCameraSource([camera]));
            var glance = Path.Combine(folder, "glance.png");
            var focus = Path.Combine(folder, "focus.png");
            var again = Path.Combine(folder, "again.png");

            // Act: glance at the whole frame with the grid, focus on cells C3 to D4, and crop the printed region
            var first = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", glance, "--warmup", "0", "--max-size", "32", "--grid");
            var second = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", focus, "--cell", "C3:D4", "--max-size", "800");
            var third = CommandCapture.Run(
                context => SnapCommand.Run(context, snapper, daemon.Endpoint),
                "snap", "--camera", "0", "--output", again, "--crop", "16,16,16,16");

            // Assert: the glance is half the frame, the focus is the 16x16 block at 16,16, and the crop gives the same picture
            Assert.Equal($"Saved {glance} (32x24) from Desk Camera; frame 64x48, region 0,0,64,48; camera opened for this snap", first.Output.TrimEnd());
            Assert.Equal($"Saved {focus} (16x16) from Desk Camera; frame 64x48, region 16,16,16,16", second.Output.TrimEnd());
            Assert.Equal($"Saved {again} (16x16) from Desk Camera; frame 64x48, region 16,16,16,16", third.Output.TrimEnd());
            Assert.All(new[] { first, second, third }, result => Assert.Equal(0, result.ExitCode));
            Assert.Equal(File.ReadAllBytes(focus), File.ReadAllBytes(again));
            Assert.Equal(1, daemon.Source.OpenCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that validate flag runs self-validation and outputs summary.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateFlag_Provided_RunsValidation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with validate flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate");

        // Assert: validation summary is present; exit code is success
        Assert.Equal(0, exitCode);
        Assert.Contains("Total Tests:", output);
        Assert.Contains("Passed:", output);
    }

    /// <summary>
    ///     Test that validate with --results flag generates a TRX file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithTrxResults_Requested_GeneratesTrxFile()
    {
        // Arrange: temporary TRX results file path
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with TRX results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid TRX structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var trxContent = File.ReadAllText(resultsFile);
            Assert.Contains("<TestRun", trxContent);
            Assert.Contains("</TestRun>", trxContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with --result (legacy alias) flag generates a results file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ResultAlias_LegacyFlag_WritesResultsFile()
    {
        // Arrange: temporary TRX results file path; use legacy --result alias
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with legacy --result alias
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--result",
                resultsFile);

            // Assert: results file is created; exit code is success
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created for legacy --result alias");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with an unsupported results extension returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero()
    {
        // Arrange: unsupported results file extension triggers WriteError → ExitCode 1
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.bad");

        try
        {
            // Act: run validation with unsupported extension
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: non-zero exit code indicates the error path was triggered
            Assert.NotEqual(0, exitCode);
            Assert.False(File.Exists(resultsFile), "No file should be created for unsupported extension");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with a results path that cannot be written (its folder is an existing file) returns a
    ///     non-zero exit code and says why.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithUnwritableResultsPath_WriteFails_ReturnsNonZero()
    {
        // Arrange: a results file whose folder is an existing file, so that the folder cannot be created
        var blocker = Path.GetTempFileName();
        var resultsFile = Path.Combine(blocker, "results.trx");

        try
        {
            // Act: run validation with the unwritable path
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: the failure is reported once and exits non-zero, and the blocking file is untouched
            Assert.NotEqual(0, exitCode);
            Assert.Contains("Error: Failed to write results file", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", output, StringComparison.Ordinal);
            Assert.True(File.Exists(blocker), "The blocking file must remain a file.");
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that validate with a results path in a folder that does not exist creates the folder and the file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithResultsInMissingFolder_CreatesFolderAndFile()
    {
        // Arrange: a results file below a temporary folder that does not exist
        var folder = Path.Combine(Path.GetTempPath(), $"integration_missing_{Guid.NewGuid()}");
        var resultsFile = Path.Combine(folder, "nested", "results.trx");

        try
        {
            // Act: run validation with the results file in the missing folder
            var exitCode = Runner.Run(
                out _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: the run succeeded and the results file was written into the new folder
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "The results file must be written into the created folder.");
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Test that silent flag suppresses output.
    /// </summary>
    [Fact]
    public void AgentVisionTool_SilentFlag_Provided_SuppressesOutput()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with --version and --silent to produce deterministic silent output
        var exitCode = Runner.RunSeparate(
            out var stdout,
            out var stderr,
            "dotnet",
            _dllPath,
            "--version",
            "--silent");

        // Assert: no output on either channel in silent mode
        Assert.Equal(0, exitCode);
        Assert.True(string.IsNullOrWhiteSpace(stdout), $"Expected no stdout in silent mode but got: {stdout}");
        Assert.True(string.IsNullOrWhiteSpace(stderr), $"Expected no stderr in silent mode but got: {stderr}");
    }

    /// <summary>
    ///     Test that log flag writes output to a file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_LogFlag_Provided_WritesOutputToFile()
    {
        // Arrange: temporary log file path
        var logFile = Path.GetTempFileName();

        try
        {
            // Act: run the tool with log flag
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--log",
                logFile);

            // Assert: log file is created and contains tool output; console output matches
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(logFile), "Log file was not created");

            var logContent = File.ReadAllText(logFile);
            Assert.Contains("AgentVision Tool version", logContent);
            Assert.Contains("AgentVision Tool version", output);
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
    ///     Test that the log flag with a path in a folder that does not exist creates the folder and writes the log.
    /// </summary>
    [Fact]
    public void AgentVisionTool_LogFlag_MissingFolder_CreatesFolderAndLog()
    {
        // Arrange: a log file below a temporary folder that does not exist
        var folder = Path.Combine(Path.GetTempPath(), $"integration_log_{Guid.NewGuid()}");
        var logFile = Path.Combine(folder, "logs", "tool.log");

        try
        {
            // Act: run the tool with the log flag
            var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--log", logFile);

            // Assert: the run succeeded and the log was written into the created folder
            Assert.Equal(0, exitCode);
            Assert.Contains("AgentVision Tool version", File.ReadAllText(logFile));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Test that the log flag with a folder that cannot be created (an existing file has its name) reports one
    ///     error and exits 1.
    /// </summary>
    [Fact]
    public void AgentVisionTool_LogFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: an existing file used as the folder of the log file
        var blocker = Path.GetTempFileName();

        try
        {
            // Act: run the tool with the blocked log path
            var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--log", Path.Combine(blocker, "tool.log"));

            // Assert: the error is reported once, without a parameter suffix, and the exit code is 1
            Assert.Equal(1, exitCode);
            Assert.Contains("Error: Failed to open log file", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", output, StringComparison.Ordinal);
            Assert.DoesNotContain("(Parameter", output, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that validate with --results flag generates a JUnit XML file.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile()
    {
        // Arrange: temporary XML results file path
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.xml");

        try
        {
            // Act: run validation with JUnit XML results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid JUnit structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var xmlContent = File.ReadAllText(resultsFile);
            Assert.Contains("<testsuites", xmlContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that an unknown argument causes an error message and non-zero exit code.
    /// </summary>
    [Fact]
    public void AgentVisionTool_UnknownArgument_Provided_ReturnsError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with an unknown argument
        var exitCode = Runner.RunSeparate(
            out var stdout,
            out var stderr,
            "dotnet",
            _dllPath,
            "--unknown");

        // Assert: non-zero exit code and the error naming the unrecognized flag on stderr only
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error", stderr);
        Assert.Contains("--unknown", stderr);
        Assert.DoesNotContain("(Parameter", stderr);
        Assert.DoesNotContain("Error", stdout);
    }

    /// <summary>
    ///     Test that validate with depth flag outputs headings at the specified depth.
    /// </summary>
    [Fact]
    public void AgentVisionTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run validation with heading depth 3
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate",
            "--depth",
            "3");

        // Assert: output contains level-3 markdown headings
        Assert.Equal(0, exitCode);
        Assert.Contains("###", output);
    }

    /// <summary>
    ///     Test that the help verb lists the help topics.
    /// </summary>
    [Fact]
    public void AgentVisionTool_HelpTopics_HelpVerb_ListsTopics()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the help verb
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help");

        // Assert: every topic is a row of the topic table, without the banner
        Assert.Equal(0, exitCode);
        var header = $"Help topics ({HelpCommand.ToolName} help <topic>):";
        Assert.Contains(header, output);
        var indexSection = output[(output.IndexOf(header, StringComparison.Ordinal) + header.Length)..];
        var blank = Regex.Match(indexSection, @"\r?\n[ \t]*\r?\n");
        if (blank.Success)
        {
            indexSection = indexSection[..blank.Index];
        }

        foreach (var topic in HelpCommand.RootCardIds)
        {
            Assert.True(
                Regex.IsMatch(indexSection, $"(?m)^[ \\t]*{Regex.Escape(topic)}[ \\t]{{2,}}\\S"),
                $"The topic index has no row for '{topic}'.");
        }

        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that an unknown help topic returns the usage-error exit code.
    /// </summary>
    [Fact]
    public void AgentVisionTool_HelpTopics_UnknownTopic_ReturnsUsageError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for a topic that does not exist
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help",
            "no-such-topic");

        // Assert: exit code 2 and a message that names the topic
        Assert.Equal(2, exitCode);
        Assert.Contains("no-such-topic", output);
    }

    /// <summary>
    ///     Test that every command example in the help cards gives the result that its card states.
    /// </summary>
    [Fact]
    public void AgentVisionTool_HelpExamples_AllCommandExamples_GiveStatedResults()
    {
        // Arrange: the catalog the tool ships, and a daemon instance of its own so that no example reaches a real daemon
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());
        var environment = new Dictionary<string, string>
        {
            [DaemonEndpoint.InstanceVariableName] = "t" + Guid.NewGuid().ToString("N")[..8]
        };

        // Act: run every command example against the built tool in the runner's scratch folder; the runner
        // compares the exit codes and the 'expect' fragments. A tool whose examples read input files that the
        // user does not author copies them from the test project into invocation.WorkingDirectory here first.
        var report = HelpExampleRunner.Run(catalog, invocation =>
        {
            var exitCode = Runner.RunWithEnvironment(
                out var output,
                invocation.WorkingDirectory,
                environment,
                "dotnet",
                [_dllPath, .. invocation.Arguments]);
            return new HelpExampleOutcome(exitCode, output);
        });

        // Assert: the cards hold command examples, and every one gave the result its card states
        Assert.True(report.CommandsRun > 0, "The help cards contain no command examples.");
        report.AssertSucceeded();
    }

    /// <summary>
    ///     Test that a wrong combination of daemon commands and options is rejected with an error and exit code 1, and
    ///     that the hidden daemon argument is not in the usage text.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_InvalidOptions_ReportErrorAndExitNonZero()
    {
        // Arrange: the combinations that must fail before any daemon is touched
        var combinations = new (string[] Arguments, string Expected)[]
        {
            (["start", "--output", "frame.png"], "--output can be used only with the 'snap' command"),
            (["open"], "The 'open' command requires --camera"),
            (["close"], "requires --camera <index|id|name> or --all"),
            (["close", "--camera", "0", "--all"], "not both"),
            (["start", "stop"], "Only one command can be given"),
            (["--all"], "--all can be used only with the 'close' command")
        };

        // Act & Assert: each one prints its error and exits 1
        foreach (var (arguments, expected) in combinations)
        {
            var exitCode = Runner.Run(out var output, "dotnet", [_dllPath, .. arguments]);
            Assert.Equal(1, exitCode);
            Assert.Contains(expected, output);
        }

        // Act & Assert: the usage text lists the daemon commands and hides the daemon argument
        Runner.Run(out var usage, "dotnet", _dllPath, "--help");
        Assert.Contains("  start ", usage);
        Assert.Contains("  close ", usage);
        Assert.DoesNotContain("--daemon", usage);
    }

    /// <summary>
    ///     Runs the tool in a child process, in the background, with the instance of a scope, and waits for it with a
    ///     time limit, so that a command that does not return fails the test instead of hanging it.
    /// </summary>
    /// <param name="scope">The daemon scope whose instance the command uses.</param>
    /// <param name="arguments">The arguments of the tool.</param>
    /// <returns>The exit code and output of the tool.</returns>
    private static (int ExitCode, string Output) RunWithinLimit(DaemonProcessScope scope, params string[] arguments)
    {
        var task = Task.Run(
            () =>
            {
                var exitCode = scope.Run(out var output, arguments);
                return (exitCode, output);
            },
            CancellationToken.None);
        Assert.True(task.Wait(TimeSpan.FromSeconds(120), CancellationToken.None), $"'{string.Join(' ', arguments)}' did not return.");
        return task.Result;
    }

    /// <summary>
    ///     Test that start returns promptly while its caller reads the output to the end, that the daemon it started
    ///     keeps running detached, that start is idempotent, that status shows the daemon, and that stop ends it.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt()
    {
        // Arrange: a daemon scope with its own instance, which stops and removes the daemon at the end
        using var scope = new DaemonProcessScope();

        // Act: start (the runner reads the output to its end, so a daemon that inherited the handles would hang it),
        // start again, ask for the status, stop, and stop again
        var start = RunWithinLimit(scope, "start");
        var startAgain = RunWithinLimit(scope, "start");
        var status = RunWithinLimit(scope, "status");
        var processId = DaemonProcessScope.ParseProcessId(start.Output);
        var runningAfterStart = DaemonProcessScope.IsRunning(processId);
        var stop = RunWithinLimit(scope, "stop");
        var endedAfterStop = DaemonProcessScope.WaitForExit(processId, TimeSpan.FromSeconds(30));
        var stopAgain = RunWithinLimit(scope, "stop");

        // Assert: the daemon ran as its own process, a second start found it, status described it, and stop ended it
        Assert.Equal(0, start.ExitCode);
        Assert.Contains($"AgentVision daemon started (process {processId}).", start.Output);
        Assert.True(runningAfterStart);
        Assert.Equal(0, startAgain.ExitCode);
        Assert.Contains($"AgentVision daemon is already running (process {processId}).", startAgain.Output);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("AgentVision daemon is running.", status.Output);
        Assert.Contains($"  Instance:  {scope.Endpoint.Instance}", status.Output);
        Assert.Contains($"Process:   {processId}", status.Output);
        Assert.Contains("Open cameras: none", status.Output);
        Assert.Equal(0, stop.ExitCode);
        Assert.Contains("AgentVision daemon stopped.", stop.Output);
        Assert.True(endedAfterStop, "The daemon process was still running after stop.");
        Assert.False(scope.Endpoint.IsDaemonLockHeld());
        Assert.Equal(0, stopAgain.ExitCode);
        Assert.Contains("not running", stopAgain.Output);
    }

    /// <summary>
    ///     Test that two start commands at the same time both succeed and leave exactly one daemon.
    /// </summary>
    [Fact]
    public async Task AgentVisionTool_Daemon_StartTwiceAtOnce_BothSucceedWithOneDaemon()
    {
        // Arrange: a daemon scope
        using var scope = new DaemonProcessScope();

        // Act: run two start commands in parallel, then ask for the status
        var first = Task.Run(() => RunWithinLimit(scope, "start"), TestContext.Current.CancellationToken);
        var second = Task.Run(() => RunWithinLimit(scope, "start"), TestContext.Current.CancellationToken);
        var results = await Task.WhenAll(first, second);
        var status = RunWithinLimit(scope, "status");

        // Assert: both reported a daemon, and they name the same process, which the status confirms
        Assert.Equal(0, results[0].ExitCode);
        Assert.Equal(0, results[1].ExitCode);
        var processId = DaemonProcessScope.ParseProcessId(status.Output);
        Assert.Equal(processId, DaemonProcessScope.ParseProcessId(results[0].Output));
        Assert.Equal(processId, DaemonProcessScope.ParseProcessId(results[1].Output));
    }

    /// <summary>
    ///     Test that stop with no daemon succeeds and says so.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_StopWithoutDaemon_ExitsZeroAndSaysNotRunning()
    {
        // Arrange: a daemon scope whose instance nobody serves
        using var scope = new DaemonProcessScope();

        // Act: stop and ask for the status
        var stop = RunWithinLimit(scope, "stop");
        var status = RunWithinLimit(scope, "status");

        // Assert: both succeed and say that no daemon runs
        Assert.Equal(0, stop.ExitCode);
        Assert.Contains("The AgentVision daemon is not running.", stop.Output);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("The AgentVision daemon is not running.", status.Output);
    }

    /// <summary>
    ///     Test that open and close of one camera fail without a daemon, that close all succeeds, and that open says
    ///     how to start the daemon.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_OpenAndCloseWithoutDaemon_FailOrSucceedAsDocumented()
    {
        // Arrange: a daemon scope whose instance nobody serves
        using var scope = new DaemonProcessScope();

        // Act: open a camera, close a camera, and close all
        var open = RunWithinLimit(scope, "open", "--camera", "0");
        var close = RunWithinLimit(scope, "close", "--camera", "0");
        var closeAll = RunWithinLimit(scope, "close", "--all");

        // Assert: open fails with the hint, close of one camera fails, and close all succeeds
        Assert.Equal(1, open.ExitCode);
        Assert.Contains("agentvision start", open.Output);
        Assert.Equal(1, close.ExitCode);
        Assert.Contains("not running", close.Output);
        Assert.Equal(0, closeAll.ExitCode);
        Assert.Contains("no camera is open", closeAll.Output);
    }

    /// <summary>
    ///     Test that a request that the daemon refuses is an error of the command and leaves the daemon running, for
    ///     snap, open, and close.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_RefusedRequests_ReportErrorsAndDaemonSurvives()
    {
        // Arrange: a daemon scope with a running daemon
        using var scope = new DaemonProcessScope();
        var path = Path.Combine(Path.GetTempPath(), $"integration_daemon_snap_{Guid.NewGuid()}.png");
        Assert.Equal(0, RunWithinLimit(scope, "start").ExitCode);

        // Act: snap, open, and close a camera that no machine has, close all, and ask for the status
        var snap = RunWithinLimit(scope, "snap", "--camera", "99", "--output", path);
        var open = RunWithinLimit(scope, "open", "--camera", "99");
        var close = RunWithinLimit(scope, "close", "--camera", "99");
        var closeAll = RunWithinLimit(scope, "close", "--all");
        var status = RunWithinLimit(scope, "status");

        // Assert: each failure is an error with exit code 1 and no file, close all succeeds, and the daemon answers
        Assert.Equal(1, snap.ExitCode);
        Assert.Contains("Error: Camera '99' was not found", snap.Output);
        Assert.False(File.Exists(path));
        Assert.Equal(1, open.ExitCode);
        Assert.Contains("Error: Camera '99' was not found", open.Output);
        Assert.Equal(1, close.ExitCode);
        Assert.Contains("Error: Camera '99' was not found", close.Output);
        Assert.Equal(0, closeAll.ExitCode);
        Assert.Contains("No camera was open.", closeAll.Output);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("AgentVision daemon is running.", status.Output);
    }

    /// <summary>
    ///     Test that a daemon that was killed leaves no daemon behind, and that start works again afterwards.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_KilledDaemon_StartReplacesIt()
    {
        // Arrange: a running daemon
        using var scope = new DaemonProcessScope();
        var start = RunWithinLimit(scope, "start");
        var firstId = DaemonProcessScope.ParseProcessId(start.Output);

        // Act: kill the daemon the hard way, ask for the status, and start again
        using (var process = System.Diagnostics.Process.GetProcessById(firstId))
        {
            process.Kill();
            process.WaitForExit();
        }

        var status = RunWithinLimit(scope, "status");
        var restart = RunWithinLimit(scope, "start");

        // Assert: the dead daemon is not reported, and a new one started in its place
        Assert.Contains("not running", status.Output);
        Assert.Equal(0, restart.ExitCode);
        Assert.Contains("started", restart.Output);
        Assert.NotEqual(firstId, DaemonProcessScope.ParseProcessId(restart.Output));
    }

    /// <summary>
    ///     Test that the hidden daemon argument runs the daemon silently, without a banner, and that the daemon ends
    ///     cleanly with exit code 0 when it is stopped.
    /// </summary>
    [Fact]
    public async Task AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly()
    {
        // Arrange: a daemon scope, and the daemon run directly as a child process with its output captured
        using var scope = new DaemonProcessScope();
        var startInfo = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(_dllPath);
        startInfo.ArgumentList.Add("--daemon");
        startInfo.Environment[DaemonEndpoint.InstanceVariableName] = scope.Instance;
        using var daemon = System.Diagnostics.Process.Start(startInfo)
                           ?? throw new InvalidOperationException("Failed to start process");
        var output = daemon.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = daemon.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        // Act: wait until the daemon answers, then stop it through the tool
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var status = RunWithinLimit(scope, "status");
        while (!status.Output.Contains("is running") && System.Diagnostics.Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(60))
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            status = RunWithinLimit(scope, "status");
        }

        var stop = RunWithinLimit(scope, "stop");
        var ended = daemon.WaitForExit(TimeSpan.FromSeconds(30));

        // Assert: it ran as the daemon, ended with exit code 0, and printed nothing at all
        Assert.Contains("AgentVision daemon is running.", status.Output);
        Assert.Equal(0, stop.ExitCode);
        Assert.True(ended, "The daemon process did not end after stop.");
        Assert.Equal(0, daemon.ExitCode);
        Assert.Equal(string.Empty, await output + await error);
    }

    /// <summary>
    ///     Test that a daemon that gets SIGTERM closes its cameras, ends with exit code 0, and releases its lock. It
    ///     runs on Linux only, because Windows has no signal to send.
    /// </summary>
    [Fact]
    public void AgentVisionTool_Daemon_SigtermOnLinux_StopsGracefully()
    {
        // Arrange: skip elsewhere, then start a daemon through the tool
        Assert.SkipUnless(OperatingSystem.IsLinux(), "SIGTERM can be sent on Linux only.");
        using var scope = new DaemonProcessScope();
        var processId = DaemonProcessScope.ParseProcessId(RunWithinLimit(scope, "start").Output);

        // Act: send SIGTERM and wait for the process to end
        using var kill = System.Diagnostics.Process.Start("kill", ["-TERM", processId.ToString(System.Globalization.CultureInfo.InvariantCulture)])
                         ?? throw new InvalidOperationException("Failed to start process");
        kill.WaitForExit();
        var ended = DaemonProcessScope.WaitForExit(processId, TimeSpan.FromSeconds(30));

        // Assert: the daemon ended on its own and released its lock
        Assert.True(ended, "The daemon did not end after SIGTERM.");
        Assert.False(scope.Endpoint.IsDaemonLockHeld());
    }
}
