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
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests.Cli;

/// <summary>
///     Subsystem tests for the CLI subsystem covering Context and Program integration.
/// </summary>
/// <remarks>
///     Program is the host that these tests drive the Context through. Every camera they reach is a fake source, so
///     the tests need no camera hardware and give the same result on every machine; the real cameras are covered only
///     by the opt-in hardware tests.
/// </remarks>
[Collection("Sequential")]
public class CliSubsystemTests
{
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
    ///     Creates a fake camera source with one camera.
    /// </summary>
    /// <returns>The source.</returns>
    private static FakeCameraSource CreateSource() => new([DeskCamera]);

    /// <summary>
    ///     Test that Context and Program work together to handle version flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits()
    {
        // Arrange: command line arguments with version flag; capture console output
        var args = new[] { "--version" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: version flag is parsed, version text is displayed, and exit code is success
            Assert.True(context.Version, "Context should parse version flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains(Program.Version, capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -v short version flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag()
    {
        // Arrange: command line arguments with -v short version flag; capture console output
        var args = new[] { "-v" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: version flag is parsed, version text is displayed, and exit code is success
            Assert.True(context.Version, "Context should parse -v flag as version");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains(Program.Version, capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle help flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits()
    {
        // Arrange: command line arguments with help flag; capture console output
        var args = new[] { "--help" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse help flag");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -? short help flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag()
    {
        // Arrange: command line arguments with -? short help flag; capture console output
        var args = new[] { "-?" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse -? flag as help");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -h short help flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag()
    {
        // Arrange: command line arguments with -h short help flag; capture console output
        var args = new[] { "-h" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse -h flag as help");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle validation flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits()
    {
        // Arrange: command line arguments with validate flag; capture console output
        var args = new[] { "--validate" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: validate flag is parsed, summary is output, and exit code is success
            Assert.True(context.Validate, "Context should parse validate flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains("Total Tests:", capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle silent flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput()
    {
        // Arrange: command line arguments with version and silent flags; capture console streams
        var args = new[] { "--version", "--silent" };
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var capturedOut = new StringWriter();
        using var capturedError = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);
            Console.SetError(capturedError);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: silent flag is parsed, exit code is success, and no console output is produced
            Assert.True(context.Silent, "Context should parse silent flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(string.Empty, capturedOut.ToString());
            Assert.Equal(string.Empty, capturedError.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle results flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile()
    {
        // Arrange: temporary results file path and validation command with results output
        var tempDir = Path.GetTempPath();
        var resultsFile = Path.Combine(tempDir, $"cli_test_{Guid.NewGuid()}.trx");
        var args = new[] { "--validate", "--silent", "--results", resultsFile };

        try
        {
            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: results flag is parsed, validation runs, and results file is written
            Assert.Equal(resultsFile, context.ResultsFile);
            Assert.Equal(0, context.ExitCode);
            Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
        }
        finally
        {
            // Cleanup
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle log flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile()
    {
        // Arrange: temporary log file path and version command with log output
        var tempDir = Path.GetTempPath();
        var logFile = Path.Combine(tempDir, $"cli_test_{Guid.NewGuid()}.log");
        var args = new[] { "--version", "--log", logFile };

        try
        {
            // Act: create context and run program logic
            using (var context = Context.Create(args))
            {
                Program.Run(context);

                // Assert: version flag is parsed and exit code is success
                Assert.True(context.Version, "Context should parse version flag");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: log file is written with version output
            Assert.True(File.Exists(logFile), "Log file should be created at specified path");
            var logContent = File.ReadAllText(logFile);
            Assert.False(string.IsNullOrWhiteSpace(logContent), "Log file should contain version output");
        }
        finally
        {
            // Cleanup
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that Program rejects unknown arguments, writes an error to stderr, and exits non-zero.
    /// </summary>
    [Fact]
    public void CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero()
    {
        // Arrange: unknown command-line argument
        var args = new[] { "--unknown-flag" };

        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke the actual CLI entry point with an unknown flag
            var result = Program.Main(args);

            // Assert: invalid arguments produce a non-zero exit code and an error on stderr
            Assert.Equal(1, result);
            var errorOutput = errWriter.ToString();
            Assert.False(string.IsNullOrWhiteSpace(errorOutput), "Program should write an error to stderr for unknown arguments");
            Assert.Contains("--unknown-flag", errorOutput);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context writes error messages to stderr.
    /// </summary>
    [Fact]
    public void CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr()
    {
        // Arrange: redirect stderr to capture error output
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: write an error message through the context
            context.WriteError("Test error message");

            // Assert: error is written to stderr and exit code reflects failure
            var errorOutput = errWriter.ToString();
            Assert.Contains("Test error message", errorOutput);
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the --result legacy alias for results.
    /// </summary>
    [Fact]
    public void CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile()
    {
        // Arrange: temporary results file path and validation command with legacy --result alias
        var tempDir = Path.GetTempPath();
        var resultsFile = Path.Combine(tempDir, $"cli_test_{Guid.NewGuid()}.trx");
        var args = new[] { "--validate", "--silent", "--result", resultsFile };

        try
        {
            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: legacy --result alias is parsed, validation runs, and results file is written
            Assert.Equal(resultsFile, context.ResultsFile);
            Assert.Equal(0, context.ExitCode);
            Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
        }
        finally
        {
            // Cleanup
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle depth flag with self-validation.
    /// </summary>
    [Fact]
    public void CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth()
    {
        // Arrange: command line with --validate, --depth 2, and a log file to capture output
        var tempDir = Path.GetTempPath();
        var logFile = Path.Combine(tempDir, $"cli_test_{Guid.NewGuid()}.log");
        var args = new[] { "--validate", "--silent", "--depth", "2", "--log", logFile };

        try
        {
            // Act: create context and run program logic
            using (var context = Context.Create(args))
            {
                Program.Run(context, CreateSource());

                // Assert: depth is parsed correctly
                Assert.Equal(2, context.HeadingDepth);
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: log contains level-2 heading
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("## DEMA Consulting", logContent);
        }
        finally
        {
            // Cleanup
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the help command prints a requested topic from the built-in help cards.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpCommand_TopicRequested_PrintsTopic()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: ask for the command-line topic
        var answered = command.TryRun(["help", "command-line"], out var exitCode);

        // Assert: the topic card is printed and the exit code is success
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        Assert.Contains("# Command-line options", output.ToString());
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the snap command workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_Snap_ArgumentsAreParsed()
    {
        // Arrange: the snap command with all options, for a camera that no machine has
        var path = Path.Combine(Path.GetTempPath(), $"cli_snap_{Guid.NewGuid()}.png");
        var args = new[]
        {
            "snap", "--camera", "99", "--output", path, "--crop", "0,0,10,10", "--capture-width", "640", "--capture-height", "480",
            "--fps", "30", "--warmup", "100"
        };
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var variable = DaemonEndpoint.InstanceVariableName;
        var originalInstance = Environment.GetEnvironmentVariable(variable);
        using var capturedOut = new StringWriter();
        using var capturedError = new StringWriter();

        try
        {
            // A unique daemon instance, so that no daemon of the machine takes the snap
            Environment.SetEnvironmentVariable(variable, "t" + Guid.NewGuid().ToString("N")[..8]);
            Console.SetOut(capturedOut);
            Console.SetError(capturedError);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: the command and every option are parsed, and the run reports the unknown camera
            Assert.True(context.Snap, "Context should parse the snap command");
            Assert.Equal("99", context.Camera);
            Assert.Equal(path, context.Outputs[0].Path);
            Assert.NotNull(context.Outputs[0].Options!.Region);
            Assert.Equal(640, context.CaptureWidth);
            Assert.Equal(480, context.CaptureHeight);
            Assert.Equal(30, context.Fps);
            Assert.Equal(100, context.WarmupMilliseconds);
            Assert.Equal(1, context.ExitCode);
            Assert.Contains("not found", capturedError.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            Environment.SetEnvironmentVariable(variable, originalInstance);
        }
    }

    /// <summary>
    ///     Test that Program rejects the snap command without its required option, writes an error to stderr, and
    ///     exits non-zero.
    /// </summary>
    [Fact]
    public void CliSubsystem_Snap_MissingRequiredOption_IsRejected()
    {
        // Arrange: the snap command without --output
        var args = new[] { "snap", "--camera", "0" };
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke the actual CLI entry point
            var result = Program.Main(args);

            // Assert: the entry point fails and names the missing option on stderr
            Assert.Equal(1, result);
            Assert.Contains("requires --output", errWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the cameras command workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_CamerasFlow_ContextAndProgram_ListsCameras()
    {
        // Arrange: the cameras command; capture console output
        var args = new[] { "cameras" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic over the fake source, so the list does not depend on the machine
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: the command is parsed, the camera of the fake source is listed, and the exit code is success
            Assert.True(context.Cameras, "Context should parse the cameras command");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Cameras found: 1", output);
            Assert.Contains("Camera 0: Desk Camera", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together for several outputs and JSON: the options of each output reach
    ///     the snap, and the result is one JSON object.
    /// </summary>
    [Fact]
    public void CliSubsystem_SeveralOutputsAndJson_ContextAndProgram_WritesOneObjectWithOutputs()
    {
        // Arrange: a unique daemon instance, so that no daemon of the machine takes the snap, and a folder
        var variable = DaemonEndpoint.InstanceVariableName;
        var original = Environment.GetEnvironmentVariable(variable);
        var folder = Path.Combine(Path.GetTempPath(), $"cli_multi_{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Environment.SetEnvironmentVariable(variable, "t" + Guid.NewGuid().ToString("N")[..8]);
            Console.SetOut(capturedOut);

            // Act: two outputs with their own options, as JSON
            using var context = Context.Create(
            [
                "snap", "--json", "--camera", "0", "--warmup", "0",
                "--output", Path.Combine(folder, "a.png"), "--max-size", "32",
                "--output", Path.Combine(folder, "b.png"), "--cell", "A1"
            ]);
            Program.Run(context, CreateSource());

            // Assert: each output has its own options, and one object reports both
            Assert.Equal(2, context.Outputs.Count);
            Assert.NotNull(context.Outputs[0].Options!.Scale);
            Assert.NotNull(context.Outputs[1].Options!.Region);
            Assert.Equal(0, context.ExitCode);
            using var document = System.Text.Json.JsonDocument.Parse(capturedOut.ToString().Trim());
            Assert.Equal(2, document.RootElement.GetProperty("outputs").GetArrayLength());
            Assert.True(File.Exists(Path.Combine(folder, "b.png")));
        }
        finally
        {
            Console.SetOut(originalOut);
            Environment.SetEnvironmentVariable(variable, original);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the <c>--json</c> output of the cameras command and of invalid arguments is one parseable object
    ///     through Context and Program, not only the output of a successful snap.
    /// </summary>
    [Fact]
    public void CliSubsystem_JsonCamerasAndParseError_ContextAndProgram_WriteOneObjectEach()
    {
        // Arrange: the console captured
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var capturedOut = new StringWriter();
        using var capturedError = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);
            Console.SetError(capturedError);

            // Act: list the cameras as JSON over the fake source
            using var context = Context.Create(["cameras", "--json"]);
            Program.Run(context, CreateSource());

            // Assert: one object with the camera, its formats, and no warnings
            Assert.Equal(0, context.ExitCode);
            using var listing = System.Text.Json.JsonDocument.Parse(capturedOut.ToString().Trim());
            Assert.True(listing.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("cameras", listing.RootElement.GetProperty("command").GetString());
            var camera = Assert.Single(listing.RootElement.GetProperty("cameras").EnumerateArray());
            Assert.Equal("Desk Camera", camera.GetProperty("name").GetString());
            Assert.Equal(1, camera.GetProperty("formats").GetArrayLength());
            Assert.Equal(0, listing.RootElement.GetProperty("warnings").GetArrayLength());

            // Act: arguments that the parser rejects, with --json among them
            capturedOut.GetStringBuilder().Clear();
            var exitCode = Program.Main(["cameras", "--json", "--unknown-option"]);

            // Assert: the failure is one object on stdout with the stable kind, nothing is on stderr, and the exit code is 1
            Assert.Equal(1, exitCode);
            Assert.Equal(string.Empty, capturedError.ToString());
            using var failure = System.Text.Json.JsonDocument.Parse(capturedOut.ToString().Trim());
            Assert.False(failure.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("invalidArguments", failure.RootElement.GetProperty("error").GetProperty("kind").GetString());
            Assert.Contains("--unknown-option", failure.RootElement.GetProperty("error").GetProperty("message").GetString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to list every backend entry when <c>--all-backends</c> is given.
    /// </summary>
    [Fact]
    public void CliSubsystem_AllBackendsFlow_ContextAndProgram_ListsBackendEntries()
    {
        // Arrange: the cameras command with the option; capture console output
        var args = new[] { "cameras", "--all-backends" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic over the fake source
            using var context = Context.Create(args);
            Program.Run(context, CreateSource());

            // Assert: the option is parsed, the entries are listed instead of the cameras, and the run succeeds
            Assert.True(context.AllBackends, "Context should parse the all-backends option");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Backend entries found: 1", output);
            Assert.Contains("Backend entry: Desk Camera", output);
            Assert.DoesNotContain("Cameras found", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the daemon commands are parsed by the context and dispatched by the program, with their options
    ///     validated per command and the hidden daemon argument kept out of the usage text.
    /// </summary>
    [Fact]
    public void CliSubsystem_DaemonCommands_ArgumentsAreParsedAndDispatched()
    {
        // Arrange: a unique daemon instance, so that no daemon of the machine is reached, and the console captured
        var variable = DaemonEndpoint.InstanceVariableName;
        var original = Environment.GetEnvironmentVariable(variable);
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Environment.SetEnvironmentVariable(variable, "t" + Guid.NewGuid().ToString("N")[..8]);
            Console.SetOut(capturedOut);

            // Act: parse the status command and run it through the program, then parse a wrong combination
            using var context = Context.Create(["status"]);
            Program.Run(context);
            var wrong = Assert.Throws<ArgumentException>(() => Context.Create(["close", "--output", "f.png"]));

            // Assert: the command was parsed and dispatched, and the wrong option was rejected naming its command
            Assert.True(context.Status);
            Assert.Equal(0, context.ExitCode);
            Assert.Contains("The AgentVision daemon is not running.", capturedOut.ToString());
            Assert.Contains("--output can be used only with the 'snap' command", wrong.Message);
        }
        finally
        {
            Console.SetOut(originalOut);
            Environment.SetEnvironmentVariable(variable, original);
        }
    }
}
