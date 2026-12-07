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

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Unit tests for the Program class.
/// </summary>
[Collection("Sequential")]
public class ProgramTests
{
    /// <summary>
    ///     Test that Run with version flag displays version only.
    /// </summary>
    [Fact]
    public void Program_Run_WithVersionFlag_DisplaysVersionOnly()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--version"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.DoesNotContain("Copyright", output);
            Assert.DoesNotContain("AgentVision Tool version", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with help flag displays usage information.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_DisplaysUsageInformation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Commands:", output);
            Assert.Contains("cameras", output);
            Assert.Contains("Options:", output);
            Assert.Contains("--version", output);
            Assert.Contains("--help", output);
            Assert.Contains($"{HelpCommand.ToolName} help [topic]", output);
            Assert.EndsWith(HelpCommand.Default.Footer, output.TrimEnd());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage text shows the quick start first and fits one screen.
    /// </summary>
    [Fact]
    public void Program_Run_Help_QuickStartComesFirstAndFitsOneScreen()
    {
        // Act: print the usage text
        var result = CommandCapture.Run(Program.Run, "--help");
        var output = result.Output;

        // Assert: the quick start comes before the commands and the options, and has the whole workflow in order
        Assert.Equal(0, result.ExitCode);
        var quickStart = output.IndexOf("Quick start", StringComparison.Ordinal);
        Assert.True(quickStart >= 0, "The usage text has no quick start.");
        Assert.True(quickStart < output.IndexOf("Commands:", StringComparison.Ordinal));
        Assert.True(quickStart < output.IndexOf("Options:", StringComparison.Ordinal));
        var steps = new[]
        {
            $"{HelpCommand.ToolName} cameras",
            $"{HelpCommand.ToolName} start",
            $"{HelpCommand.ToolName} snap --camera N --output overview.png --max-size 640 --grid",
            $"{HelpCommand.ToolName} snap --camera N --output detail.png --cell C3:D4",
            $"{HelpCommand.ToolName} snap --camera all --output room.png --max-size 1280",
            $"{HelpCommand.ToolName} stop",
            $"{HelpCommand.ToolName} snap --camera N --output frame.png"
        };
        var position = quickStart;
        foreach (var step in steps)
        {
            var found = output.IndexOf(step, position, StringComparison.Ordinal);
            Assert.True(found >= 0, $"The quick start lacks '{step}' in order.");
            position = found + step.Length;
        }

        // Assert: the no-daemon cost, the pre-warm, the several outputs from one frame, the camera selection, the
        // JSON option, and the resolution trade-off are stated
        Assert.Contains("No daemon? snap opens the camera itself (several seconds)", output);
        Assert.Contains("Pre-warm a camera in the daemon", output);
        Assert.Contains("several --output in one snap share ONE frame", output);
        Assert.Contains("Every camera in one labeled picture", output);
        Assert.Contains("--output FILE", output);
        Assert.Contains("options after it apply to it", output);
        Assert.Contains("--json", output);
        Assert.Contains("lower: faster; higher: sharper", output);
        Assert.Contains("(help json-output)", output);

        // Assert: the quoting rule is stated, and the pointers to the topics follow the options
        Assert.Contains("quote it", output);
        Assert.Contains($"{HelpCommand.ToolName} help getting-started", output);
        Assert.Contains($"{HelpCommand.ToolName} help snap-output", output);
        Assert.Contains($"{HelpCommand.ToolName} help daemon", output);
        Assert.True(output.IndexOf("Options:", StringComparison.Ordinal) < output.IndexOf("More:", StringComparison.Ordinal));
        Assert.EndsWith(HelpCommand.Default.Footer, output.TrimEnd());

        // Assert: the body, after the three banner lines, fits one screen
        var body = output.TrimEnd().Split('\n').Length - 3;
        Assert.True(body <= 50, $"The usage text has {body} lines after the banner; the maximum is 50.");
    }

    /// <summary>
    ///     Test that every line of the usage text fits an 80-column terminal.
    /// </summary>
    [Fact]
    public void Program_Run_Help_LinesFitEightyColumns()
    {
        // Act: print the usage text
        var result = CommandCapture.Run(Program.Run, "--help");

        // Assert: no line, banner included, is wider than 80 columns
        Assert.Equal(0, result.ExitCode);
        foreach (var line in result.Output.Replace("\r", string.Empty).Split('\n'))
        {
            Assert.True(line.Length <= 80, $"The usage line is {line.Length} columns wide: '{line}'");
        }
    }

    /// <summary>
    ///     Test that Run with validate flag runs validation.
    /// </summary>
    [Fact]
    public void Program_Run_WithValidateFlag_RunsValidation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act: execute the operation being tested, over a source without cameras
            Program.Run(context, new FakeCameraSource([]));

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Total Tests:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with no arguments displays the banner and the guidance for a missing command.
    /// </summary>
    [Fact]
    public void Program_Run_NoArguments_DisplaysDefaultBehavior()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("AgentVision Tool version", output);
            Assert.Contains("Copyright", output);
            Assert.Contains("No command given.", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     The camera that the fake source reports.
    /// </summary>
    private static readonly CameraInfo DeskCamera = new(
        "Fake:0",
        "Desk Camera",
        "Desk Camera (Fake)",
        "Fake",
        [new CameraFormat(64, 48, "JPEG", 30)]);

    /// <summary>
    ///     Test that Run with the cameras command lists the cameras of the source it is given.
    /// </summary>
    [Fact]
    public void Program_Run_CamerasCommand_ListsCamerasOfSource()
    {
        // Arrange: setup test conditions; a fake source, so the result does not depend on the machine
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["cameras"]);

            // Act: execute the operation being tested
            Program.Run(context, new FakeCameraSource([DeskCamera]));

            // Assert: no banner is printed, the camera of the source is listed, and the run succeeds
            var output = outWriter.ToString();
            Assert.DoesNotContain("AgentVision Tool version", output);
            Assert.Contains("Cameras found: 1", output);
            Assert.Contains("Camera 0: Desk Camera", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with the cameras command and <c>--all-backends</c> lists the backend entries of the source,
    ///     where the normal list shows one camera.
    /// </summary>
    [Fact]
    public void Program_Run_CamerasAllBackends_ListsBackendEntries()
    {
        // Arrange: one device that two backends report, and a legacy entry
        CameraInfo[] entries =
        [
            new("DirectShow:\\\\?\\usb#vid_1&pid_1#6&aa&0&0000#{65e8773d}\\global", "Webcam", "Webcam", "DirectShow", []),
            new("MediaFoundation:\\\\?\\usb#vid_1&pid_1#6&aa&0&0000#{e5323777}\\global", "Webcam", "Webcam", "MediaFoundation", []),
            new("VideoForWindows:0", "Default", "Default", "VideoForWindows", [])
        ];

        // Act: run the command with and without the option
        var normal = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource(entries)), "cameras");
        var all = CommandCapture.Run(
            context => Program.Run(context, new FakeCameraSource(entries)),
            "cameras",
            "--all-backends");

        // Assert: one camera in the normal list, three entries with the option, and both succeed
        Assert.Contains("Cameras found: 1", normal.Output);
        Assert.Contains("Backend entries found: 3", all.Output);
        Assert.Contains("Backend entry: Default (VideoForWindows)", all.Output);
        Assert.Equal(0, normal.ExitCode);
        Assert.Equal(0, all.ExitCode);
    }

    /// <summary>
    ///     Test that Run with the cameras command reports that there are none when the source has none.
    /// </summary>
    [Fact]
    public void Program_Run_CamerasCommandWithoutCameras_ReportsNone()
    {
        // Act: run the command over a source without cameras
        var result = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource([])), "cameras");

        // Assert: the plain fact is reported, with exit code 0
        Assert.Contains("No cameras found.", result.Output);
        Assert.Equal(0, result.ExitCode);
    }

    /// <summary>
    ///     Test that Run with the snap command runs it: a camera that does not exist is reported as an error.
    /// </summary>
    [Fact]
    public void Program_Run_SnapCommand_RunsSnap()
    {
        // Arrange: the snap command for camera 99, which the fake source lacks, and a daemon instance of its own
        var path = Path.Combine(Path.GetTempPath(), $"program_snap_{Guid.NewGuid()}.png");
        var source = new FakeCameraSource([DeskCamera]);

        // Act: execute the operation being tested
        var result = RunWithOwnInstance(
            context => Program.Run(context, source), "snap", "--camera", "99", "--output", path);

        // Assert: no banner is on stdout, the snap command ran and reported the camera on stderr, and the run failed
        Assert.DoesNotContain("AgentVision Tool version", result.Output);
        Assert.Contains("Error: Camera '99' was not found", result.Error);
        Assert.Equal(1, result.ExitCode);
        Assert.False(File.Exists(path));
        Assert.Equal(0, source.OpenCount);
    }

    /// <summary>
    ///     Test that the usage text lists the snap command and its options.
    /// </summary>
    [Fact]
    public void Program_Run_Help_ListsSnapAndOptions()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: the command and each of its options are listed
            var output = outWriter.ToString();
            Assert.Contains("snap", output);
            foreach (var option in new[]
                     {
                         "--camera", "--output", "--crop", "--region", "--cell", "--max-size", "--scale", "--grid",
                         "--grid-size", "--capture-width", "--capture-height", "--fps", "--warmup"
                     })
            {
                Assert.Contains(option, output);
            }

            Assert.DoesNotContain("--width", output.Replace("--capture-width", string.Empty));
            Assert.DoesNotContain("--height", output.Replace("--capture-height", string.Empty));

            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage text says that the output file is required and does not contradict itself about it.
    /// </summary>
    [Fact]
    public void Program_Run_Help_StatesThatOutputIsRequired()
    {
        // Act: print the usage text
        var result = CommandCapture.Run(Program.Run, "--help");

        // Assert: the snap options state that --output is required, and the old contradictory wording is gone
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Snap options (--output is required; repeat it, one per picture", result.Output);
        Assert.Contains("--output FILE", result.Output);
        Assert.DoesNotContain("(required)", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("no output option", result.Output, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Test that Run without a command points to the usage text and the help topics.
    /// </summary>
    [Fact]
    public void Program_Run_NoCommand_DisplaysGuidance()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: the guidance names both the usage text and the help topics, and is not an error
            var output = outWriter.ToString();
            Assert.Contains($"{HelpCommand.ToolName} --help", output);
            Assert.Contains($"{HelpCommand.ToolName} help", output);
            Assert.DoesNotContain("Cameras found", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that version property returns non-empty version string.
    /// </summary>
    [Fact]
    public void Program_Version_ReturnsNonEmptyString()
    {
        // Act: execute the operation being tested
        var version = Program.Version;

        // Assert: verify expected behavior
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Test that Main with invalid arguments returns non-zero exit code.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode()
    {
        // Arrange: redirect stderr to suppress error output during test
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: invalid arguments produce a non-zero exit code
            Assert.Equal(1, result);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main answers the help verb from the help cards before the options are parsed.
    /// </summary>
    [Fact]
    public void Program_Main_WithHelpVerb_PrintsHelpIndex()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            // Act: invoke Main with the help verb, which is not an option
            var result = Program.Main(["help"]);

            // Assert: the topic index is printed without the banner, and the exit code is success
            var output = outWriter.ToString();
            Assert.Equal(0, result);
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
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short version flag -v displays version.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortVersionFlag_DisplaysVersion()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-v"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -h displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortHelpFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-h"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -? displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithQuestionMarkFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-?"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Runs the program logic for a command line with a unique daemon instance of its own, so that the daemon
    ///     commands never reach a daemon of the machine, and captures the output.
    /// </summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <returns>The captured output, error output, and exit code.</returns>
    private static CommandResult RunWithOwnInstance(params string[] arguments) =>
        RunWithOwnInstance(Program.Run, arguments);

    /// <summary>
    ///     Runs a program action for a command line with a unique daemon instance of its own, and captures the output.
    /// </summary>
    /// <param name="run">The action that runs the program logic with the context.</param>
    /// <param name="arguments">The command-line arguments.</param>
    /// <returns>The captured output, error output, and exit code.</returns>
    private static CommandResult RunWithOwnInstance(Action<Context> run, params string[] arguments)
    {
        var variable = DaemonEndpoint.InstanceVariableName;
        var original = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, "t" + Guid.NewGuid().ToString("N")[..8]);
            return CommandCapture.Run(run, arguments);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, original);
        }
    }

    /// <summary>
    ///     Test that the usage text lists the daemon commands and their options, and hides the daemon host argument.
    /// </summary>
    [Fact]
    public void Program_Run_Help_ListsDaemonCommandsAndHidesDaemonArgument()
    {
        // Act: print the usage text
        var result = CommandCapture.Run(Program.Run, "--help");

        // Assert: every daemon command and the new option are listed, and the hidden argument is not
        Assert.Equal(0, result.ExitCode);
        foreach (var command in new[] { "start ", "stop ", "status ", "open ", "close " })
        {
            Assert.Contains($"  {command}", result.Output);
        }

        Assert.Contains("--all", result.Output);
        Assert.DoesNotContain("--daemon", result.Output);
    }

    /// <summary>
    ///     Test that the status command is dispatched and answers when no daemon runs.
    /// </summary>
    [Fact]
    public void Program_Run_StatusCommand_WithoutDaemon_SaysNotRunning()
    {
        // Act: run the status command against an instance that nobody serves
        var result = RunWithOwnInstance("status");

        // Assert: the plain fact without a banner, with exit code 0, and the instance that was asked
        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("AgentVision Tool version", result.Output);
        Assert.Contains("The AgentVision daemon is not running.", result.Output);
        Assert.Contains("  Instance:  t", result.Output);
    }

    /// <summary>
    ///     Test that the stop command is dispatched and succeeds when no daemon runs.
    /// </summary>
    [Fact]
    public void Program_Run_StopCommand_WithoutDaemon_SucceedsAndSaysNotRunning()
    {
        // Act: run the stop command against an instance that nobody serves
        var result = RunWithOwnInstance("stop");

        // Assert: nothing to stop is no error
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("not running", result.Output);
    }

    /// <summary>
    ///     Test that the open command is dispatched and fails when no daemon runs.
    /// </summary>
    [Fact]
    public void Program_Run_OpenCommand_WithoutDaemon_ReportsErrorWithStartHint()
    {
        // Act: run the open command against an instance that nobody serves
        var result = RunWithOwnInstance("open", "--camera", "0");

        // Assert: the error says how to start the daemon, and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("agentvision start", result.Error);
    }

    /// <summary>
    ///     Test that the close command is dispatched.
    /// </summary>
    [Fact]
    public void Program_Run_CloseCommand_AllWithoutDaemon_SucceedsAndSaysNoCameraIsOpen()
    {
        // Act: run the close command against an instance that nobody serves
        var result = RunWithOwnInstance("close", "--all");

        // Assert: nothing is open, which is no error
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("no camera is open", result.Output);
    }

    /// <summary>
    ///     Test that the cameras command prints no banner.
    /// </summary>
    [Fact]
    public void Program_Run_CamerasCommand_PrintsNoBanner()
    {
        // Act: run the command over a source with one camera, and over a source without cameras
        var withCamera = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource([DeskCamera])), "cameras");
        var withoutCamera = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource([])), "cameras");

        // Assert: neither output has a banner line, and each starts with the answer
        foreach (var result in new[] { withCamera, withoutCamera })
        {
            Assert.Equal(0, result.ExitCode);
            Assert.DoesNotContain("AgentVision Tool version", result.Output);
            Assert.DoesNotContain("Copyright", result.Output);
        }

        Assert.StartsWith("Cameras found: 1", withCamera.Output.TrimStart());
        Assert.StartsWith("No cameras found.", withoutCamera.Output.TrimStart());
    }

    /// <summary>
    ///     Test that the snap command prints no banner, neither when it fails nor when its arguments are rejected.
    /// </summary>
    [Fact]
    public void Program_Run_SnapCommand_PrintsNoBanner()
    {
        // Arrange: a camera that the fake source lacks, and a daemon instance of its own
        var path = Path.Combine(Path.GetTempPath(), $"program_snap_banner_{Guid.NewGuid()}.png");
        var source = new FakeCameraSource([DeskCamera]);

        // Act: run the snap command, which fails because the camera does not exist
        var result = RunWithOwnInstance(
            context => Program.Run(context, source), "snap", "--camera", "99", "--output", path);

        // Assert: neither channel has a banner, and the error is the first thing on the error channel
        Assert.Equal(1, result.ExitCode);
        Assert.DoesNotContain("AgentVision Tool version", result.Output + result.Error);
        Assert.DoesNotContain("Copyright", result.Output + result.Error);
        Assert.StartsWith("Error:", result.Error.TrimStart());
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Test that the daemon control commands print no banner.
    /// </summary>
    [Fact]
    public void Program_Run_DaemonControlCommands_PrintNoBanner()
    {
        // Act and Assert: each command, against an instance that nobody serves, prints no banner on either channel
        foreach (var arguments in new[]
                 {
                     new[] { "status" },
                     ["stop"],
                     ["open", "--camera", "0"],
                     ["close", "--all"]
                 })
        {
            var result = RunWithOwnInstance(arguments);

            Assert.DoesNotContain("AgentVision Tool version", result.Output + result.Error);
            Assert.DoesNotContain("Copyright", result.Output + result.Error);
        }
    }

    /// <summary>
    ///     Test that help, self-validation, and a run without arguments print the banner first.
    /// </summary>
    [Fact]
    public void Program_Run_HelpValidateNoArguments_PrintBanner()
    {
        // Act: run the three, self-validation over a source without cameras
        var help = CommandCapture.Run(Program.Run, "--help");
        var validate = CommandCapture.Run(context => Program.Run(context, new FakeCameraSource([])), "--validate");
        var none = CommandCapture.Run(Program.Run);

        // Assert: each output starts with the three banner lines, once
        foreach (var result in new[] { help, validate, none })
        {
            Assert.Equal(0, result.ExitCode);
            var lines = result.Output.TrimStart().Split('\n');
            Assert.StartsWith("AgentVision Tool version", lines[0]);
            Assert.StartsWith("Copyright (c) DEMA Consulting", lines[1]);
            Assert.Equal(1, result.Output.Split("AgentVision Tool version").Length - 1);
        }
    }

    /// <summary>
    ///     Test that IsExpectedError classifies argument, operation, file, data, camera, and daemon failures as
    ///     expected errors.
    /// </summary>
    /// <param name="kind">The kind of exception to classify.</param>
    [Theory]
    [InlineData("Argument")]
    [InlineData("InvalidOperation")]
    [InlineData("IO")]
    [InlineData("DirectoryNotFound")]
    [InlineData("UnauthorizedAccess")]
    [InlineData("Format")]
    [InlineData("InvalidData")]
    [InlineData("CameraNotFound")]
    [InlineData("Daemon")]
    public void Program_IsExpectedError_ExpectedFailure_ReturnsTrue(string kind)
    {
        // Arrange: an exception of the kind
        Exception exception = kind switch
        {
            "Argument" => new ArgumentException("bad"),
            "InvalidOperation" => new InvalidOperationException("bad"),
            "IO" => new IOException("bad"),
            "DirectoryNotFound" => new DirectoryNotFoundException("bad"),
            "UnauthorizedAccess" => new UnauthorizedAccessException("bad"),
            "Format" => new FormatException("bad"),
            "InvalidData" => new InvalidDataException("bad"),
            "CameraNotFound" => new CameraNotFoundException("0", []),
            _ => new DaemonException("bad")
        };

        // Act & Assert: the failure is expected
        Assert.True(Program.IsExpectedError(exception));
    }

    /// <summary>
    ///     Test that IsExpectedError leaves programming errors to the unexpected-error path.
    /// </summary>
    [Fact]
    public void Program_IsExpectedError_ProgrammingError_ReturnsFalse()
    {
        // Act & Assert: a null reference and an index error are not expected failures
        Assert.False(Program.IsExpectedError(new NullReferenceException()));
        Assert.False(Program.IsExpectedError(new IndexOutOfRangeException()));
    }

    /// <summary>
    ///     Test that Main reports an argument error without a parameter suffix and returns 1.
    /// </summary>
    [Fact]
    public void Program_Main_UnsupportedArgument_PrintsErrorWithoutParameterSuffix()
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an unknown argument
            var result = Program.Main(["--unknown"]);

            // Assert: one error line without "(Parameter 'args')", and exit code 1
            Assert.Equal(1, result);
            Assert.Equal("Error: Unsupported argument '--unknown'", errWriter.ToString().TrimEnd());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a log file whose folder is an existing file as an error and returns 1.
    /// </summary>
    [Fact]
    public void Program_Main_LogFolderIsFile_PrintsErrorAndReturnsOne()
    {
        // Arrange: an existing file used as the folder of the log file, and stderr captured
        var blocker = Path.GetTempFileName();
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with the blocked log path
            var result = Program.Main(["--log", Path.Combine(blocker, "run.log"), "--version"]);

            // Assert: one error line with a single prefix, and exit code 1
            var error = errWriter.ToString();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", error, StringComparison.Ordinal);
        }
        finally
        {
            Console.SetError(originalError);
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that Main writes the log file into a folder that does not exist yet, creating the folder.
    /// </summary>
    [Fact]
    public void Program_Main_LogInMissingFolder_CreatesFolderAndWritesLog()
    {
        // Arrange: a log file below a temporary folder that does not exist, and stdout captured
        var root = Path.Combine(Path.GetTempPath(), $"program_log_{Guid.NewGuid()}");
        var logFile = Path.Combine(root, "logs", "run.log");
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            // Act: invoke Main with the version query and the log file
            var result = Program.Main(["--log", logFile, "--version"]);

            // Assert: the run succeeded and the log holds the version
            Assert.Equal(0, result);
            Assert.Contains(Program.Version, File.ReadAllText(logFile));
        }
        finally
        {
            Console.SetOut(originalOut);
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Test that Run reports a results file whose folder is an existing file as an error and exit code 1.
    /// </summary>
    [Fact]
    public void Program_Run_ValidateResultsFolderIsFile_ReportsErrorAndExitCodeOne()
    {
        // Arrange: an existing file used as the folder of the results file, and a fake camera source
        var blocker = Path.GetTempFileName();
        var source = new FakeCameraSource([DeskCamera]);
        try
        {
            // Act: run self-validation with the blocked results path
            var result = RunWithOwnInstance(
                context => Program.Run(context, source), "--validate", "--results", Path.Combine(blocker, "results.trx"));

            // Assert: one error line with a single prefix, and exit code 1
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error: Failed to write results file:", result.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", result.Error, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that Run reports a snap output whose folder is an existing file as an error and exit code 1.
    /// </summary>
    [Fact]
    public void Program_Run_SnapOutputFolderIsFile_ReportsErrorAndExitCodeOne()
    {
        // Arrange: an existing file used as the folder of the output file, and a fake camera source
        var blocker = Path.GetTempFileName();
        var source = new FakeCameraSource([DeskCamera]);
        try
        {
            // Act: run the snap command into the blocked folder
            var result = RunWithOwnInstance(
                context => Program.Run(context, source), "snap", "--camera", "0", "--output", Path.Combine(blocker, "frame.png"));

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
}
