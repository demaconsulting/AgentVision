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

using System.Globalization;
using System.Text.Json.Nodes;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Tool.Utilities;

namespace DemaConsulting.AgentVision.Tool.Cli;

/// <summary>
///     A warning of a command, as it is reported in the JSON result.
/// </summary>
/// <param name="Kind">The stable kind of the warning, for example <c>darkPicture</c>.</param>
/// <param name="Message">The message for a person.</param>
/// <param name="Output">The output file that the warning is about, or <see langword="null"/>.</param>
internal sealed record JsonWarning(string Kind, string Message, string? Output = null);

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     The longest warm-up that <c>--warmup</c> accepts: one minute, far beyond what any camera needs.
    /// </summary>
    private const int MaxWarmupMilliseconds = 60000;

    /// <summary>
    ///     The warnings of a command that are reported in the JSON result.
    /// </summary>
    private readonly List<JsonWarning> _warnings = [];

    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>cameras</c> command was specified.
    /// </summary>
    public bool Cameras { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>snap</c> command was specified.
    /// </summary>
    public bool Snap { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>start</c> command was specified.
    /// </summary>
    public bool Start { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>stop</c> command was specified.
    /// </summary>
    public bool Stop { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>status</c> command was specified.
    /// </summary>
    public bool Status { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>open</c> command was specified.
    /// </summary>
    public bool Open { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>close</c> command was specified.
    /// </summary>
    public bool Close { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether <c>--all</c> was given, which makes the <c>close</c> command close every
    ///     open camera.
    /// </summary>
    public bool All { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether <c>--all-backends</c> was given, which makes the <c>cameras</c> command list
    ///     every backend entry that the capture library reports instead of one entry per physical camera.
    /// </summary>
    public bool AllBackends { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether <c>--formats</c> was given, which makes the text output of the <c>cameras</c>
    ///     command list every format of each camera instead of the compact summary.
    /// </summary>
    public bool Formats { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the hidden <c>--daemon</c> argument was given, which makes this process
    ///     the background daemon host. It is how the <c>start</c> command launches its own process and is not
    ///     listed in the usage text.
    /// </summary>
    public bool DaemonHost { get; private init; }

    /// <summary>
    ///     Gets the camera of the <c>snap</c>, <c>open</c>, and <c>close</c> commands (index, identifier, or name), or
    ///     <see langword="null"/> when <c>--camera</c> was not given.
    /// </summary>
    public string? Camera { get; private init; }

    /// <summary>
    ///     Gets the files that the <c>snap</c> command writes, each with what to do with the frame before it is saved:
    ///     the region to keep (<c>--crop</c>, <c>--region</c>, or <c>--cell</c>), the scale (<c>--max-size</c> or
    ///     <c>--scale</c>), and the grid (<c>--grid</c> and <c>--grid-size</c>). The options that follow an
    ///     <c>--output</c> belong to that output only. Empty when <c>--output</c> was not given.
    /// </summary>
    public IReadOnlyList<SnapOutput> Outputs { get; private init; } = [];

    /// <summary>
    ///     Gets a value indicating whether <c>--json</c> was given, which makes the command write exactly one JSON
    ///     object to stdout instead of text.
    /// </summary>
    public bool Json { get; private init; }

    /// <summary>
    ///     Gets the word of the command that was given (<c>cameras</c>, <c>snap</c>, <c>start</c>, <c>stop</c>,
    ///     <c>status</c>, <c>open</c>, or <c>close</c>), or <see langword="null"/> when none was given.
    /// </summary>
    public string? CommandName { get; private init; }

    /// <summary>
    ///     Gets the warnings that a command reported while <see cref="Json"/> is set; they travel in the JSON object
    ///     instead of being written to stderr.
    /// </summary>
    public IReadOnlyList<JsonWarning> Warnings => _warnings;
    /// <summary>
    ///     Gets the requested capture width in pixels, or <see langword="null"/> for no preference.
    /// </summary>
    public int? CaptureWidth { get; private init; }

    /// <summary>
    ///     Gets the requested capture height in pixels, or <see langword="null"/> for no preference.
    /// </summary>
    public int? CaptureHeight { get; private init; }

    /// <summary>
    ///     Gets the requested frame rate in frames per second, or <see langword="null"/> for no preference.
    /// </summary>
    public double? Fps { get; private init; }

    /// <summary>
    ///     Gets the warm-up in milliseconds, or <see langword="null"/> for the default of the library.
    /// </summary>
    public int? WarmupMilliseconds { get; private init; }

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the heading depth for markdown output (default is 1).
    /// </summary>
    public int HeadingDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentException">Thrown when arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            Cameras = parser.Cameras,
            Snap = parser.Snap,
            Start = parser.Start,
            Stop = parser.Stop,
            Status = parser.Status,
            Open = parser.Open,
            Close = parser.Close,
            All = parser.All,
            AllBackends = parser.AllBackends,
            Formats = parser.Formats,
            DaemonHost = parser.DaemonHost,
            Camera = parser.Camera,
            Outputs = parser.BuildOutputs(),
            Json = parser.Json,
            CommandName = parser.CommandName,
            CaptureWidth = parser.CaptureWidth,
            CaptureHeight = parser.CaptureHeight,
            Fps = parser.Fps,
            WarmupMilliseconds = parser.WarmupMilliseconds,
            ResultsFile = parser.ResultsFile,
            HeadingDepth = parser.HeadingDepth
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            result.OpenLogFile(parser.LogFile);
        }

        return result;
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The folder of the log file is created when it does not exist.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the file cannot be opened.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Create the folder of the log file when it does not exist
            PathHelpers.CreateParentDirectory(logFile);

            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(logFile, append: false) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context.
        // Expected exceptions include IOException, UnauthorizedAccessException, ArgumentException,
        // NotSupportedException, and other file system-related exceptions.
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Helper class for parsing command-line arguments
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>The word of the <c>cameras</c> command.</summary>
        private const string CamerasName = "cameras";

        /// <summary>The word of the <c>snap</c> command.</summary>
        private const string SnapName = "snap";

        /// <summary>The word of the <c>start</c> command.</summary>
        private const string StartName = "start";

        /// <summary>The word of the <c>stop</c> command.</summary>
        private const string StopName = "stop";

        /// <summary>The word of the <c>status</c> command.</summary>
        private const string StatusName = "status";

        /// <summary>The word of the <c>open</c> command.</summary>
        private const string OpenName = "open";

        /// <summary>The word of the <c>close</c> command.</summary>
        private const string CloseName = "close";

        /// <summary>
        ///     The commands in the order in which an error message names two of them, which keeps the message the same
        ///     whichever order the user typed them in.
        /// </summary>
        private static readonly string[] CommandOrder =
            [SnapName, CamerasName, StartName, StopName, StatusName, OpenName, CloseName];

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     The commands that were given, in the order they were given. Each command is a whole run of its
        ///     own, so validation insists on at most one.
        /// </summary>
        private readonly List<string> _commands = [];

        /// <summary>
        ///     Gets a value indicating whether the <c>cameras</c> command was specified.
        /// </summary>
        public bool Cameras => _commands.Contains(CamerasName);

        /// <summary>
        ///     Gets a value indicating whether the <c>snap</c> command was specified.
        /// </summary>
        public bool Snap => _commands.Contains(SnapName);

        /// <summary>
        ///     Gets a value indicating whether the <c>start</c> command was specified.
        /// </summary>
        public bool Start => _commands.Contains(StartName);

        /// <summary>
        ///     Gets a value indicating whether the <c>stop</c> command was specified.
        /// </summary>
        public bool Stop => _commands.Contains(StopName);

        /// <summary>
        ///     Gets a value indicating whether the <c>status</c> command was specified.
        /// </summary>
        public bool Status => _commands.Contains(StatusName);

        /// <summary>
        ///     Gets a value indicating whether the <c>open</c> command was specified.
        /// </summary>
        public bool Open => _commands.Contains(OpenName);

        /// <summary>
        ///     Gets a value indicating whether the <c>close</c> command was specified.
        /// </summary>
        public bool Close => _commands.Contains(CloseName);

        /// <summary>
        ///     Gets a value indicating whether <c>--all</c> was specified.
        /// </summary>
        public bool All { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether <c>--all-backends</c> was specified.
        /// </summary>
        public bool AllBackends { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether <c>--formats</c> was specified.
        /// </summary>
        public bool Formats { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the hidden <c>--daemon</c> argument was specified.
        /// </summary>
        public bool DaemonHost { get; private set; }

        /// <summary>
        ///     Gets the camera of the <c>snap</c>, <c>open</c>, and <c>close</c> commands.
        /// </summary>
        public string? Camera { get; private set; }

        /// <summary>
        ///     Gets the word of the command that was given, or <see langword="null"/> when none was.
        /// </summary>
        public string? CommandName => _commands.Count > 0 ? _commands[0] : null;

        /// <summary>
        ///     Gets a value indicating whether <c>--json</c> was specified.
        /// </summary>
        public bool Json { get; private set; }

        /// <summary>
        ///     Builds the output files of the <c>snap</c> command, each with its own options.
        /// </summary>
        /// <returns>The outputs in the order of the <c>--output</c> options.</returns>
        public IReadOnlyList<SnapOutput> BuildOutputs() =>
            _outputs.Select(output => new SnapOutput(output.Path, output.Build())).ToList();

        /// <summary>
        ///     The <c>--output</c> files in the order given, each with the options that follow it.
        /// </summary>
        private readonly List<OutputBuilder> _outputs = [];

        /// <summary>
        ///     Collects the options that follow one <c>--output</c>.
        /// </summary>
        private sealed class OutputBuilder(string path)
        {
            /// <summary>Gets the file to write.</summary>
            public string Path { get; } = path;

            /// <summary>Gets or sets the region of <c>--crop</c>.</summary>
            public ImageRegion? Crop { get; set; }

            /// <summary>Gets or sets the region of <c>--region</c>.</summary>
            public ImageRegion? Fraction { get; set; }

            /// <summary>Gets or sets the region of <c>--cell</c>.</summary>
            public ImageRegion? Cell { get; set; }

            /// <summary>Gets or sets the scale of <c>--max-size</c>.</summary>
            public ImageScale? MaxSize { get; set; }

            /// <summary>Gets or sets the scale of <c>--scale</c>.</summary>
            public ImageScale? Factor { get; set; }

            /// <summary>Gets or sets the grid of <c>--grid-size</c>.</summary>
            public ImageGrid? GridSize { get; set; }

            /// <summary>Gets or sets a value indicating whether <c>--grid</c> was given.</summary>
            public bool ShowGrid { get; set; }

            /// <summary>
            ///     Gets the first option of this output that picks a region or draws a grid, which the picture of all
            ///     cameras cannot have.
            /// </summary>
            /// <returns>The option, or <see langword="null"/> when there is none.</returns>
            public string? FirstRegionOrGridOption()
            {
                if (Crop != null)
                {
                    return "--crop";
                }

                if (Fraction != null)
                {
                    return "--region";
                }

                if (Cell != null)
                {
                    return "--cell";
                }

                if (ShowGrid)
                {
                    return "--grid";
                }

                return GridSize != null ? "--grid-size" : null;
            }

            /// <summary>
            ///     Builds the options of the output.
            /// </summary>
            /// <returns>The region, scale, and grid.</returns>
            public ImageOutputOptions Build() => new()
            {
                Region = Crop ?? Fraction ?? Cell,
                Scale = MaxSize ?? Factor,
                Grid = GridSize ?? ImageGrid.Default,
                ShowGrid = ShowGrid
            };
        }

        /// <summary>
        ///     The per-output options that were given before any <c>--output</c>; they are reported once the command is
        ///     known, so that an option of the wrong command is still named as such first.
        /// </summary>
        private readonly List<string> _orphanOptions = [];

        /// <summary>
        ///     Takes the values of the per-output options that no <c>--output</c> owns, which are an error anyway.
        /// </summary>
        private readonly OutputBuilder _orphan = new(string.Empty);

        /// <summary>
        ///     Gets the output that the options after it belong to.
        /// </summary>
        /// <param name="option">The option that is being read, for the message.</param>
        /// <returns>The latest <c>--output</c>; an unused holder, and a note for the validation, when there is none.</returns>
        private OutputBuilder CurrentOutput(string option)
        {
            if (_outputs.Count > 0)
            {
                return _outputs[^1];
            }

            _orphanOptions.Add(option);
            return _orphan;
        }

        /// <summary>
        ///     Rejects a global option that is given a second time.
        /// </summary>
        /// <param name="option">The option.</param>
        /// <param name="alreadyGiven">Whether the option was already given.</param>
        /// <param name="reason">The explanation that follows the message, with its leading punctuation.</param>
        /// <exception cref="ArgumentException">Thrown when the option was already given.</exception>
        private static void RejectRepeat(string option, bool alreadyGiven, string reason = ": it applies to the whole snap, not to one output")
        {
            if (alreadyGiven)
            {
                throw new ArgumentException($"{option} can be given only once{reason}");
            }
        }
        /// <summary>
        ///     Gets the requested capture width.
        /// </summary>
        public int? CaptureWidth { get; private set; }

        /// <summary>
        ///     Gets the requested capture height.
        /// </summary>
        public int? CaptureHeight { get; private set; }

        /// <summary>
        ///     Gets the requested frame rate.
        /// </summary>
        public double? Fps { get; private set; }

        /// <summary>
        ///     Gets the warm-up in milliseconds.
        /// </summary>
        public int? WarmupMilliseconds { get; private set; }

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the heading depth for markdown output.
        /// </summary>
        public int HeadingDepth { get; private set; } = 1;

        /// <summary>
        ///     Parses command-line arguments
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }

            ValidateCombination();
        }

        /// <summary>
        ///     Checks that the commands and options that were given belong together.
        /// </summary>
        /// <exception cref="ArgumentException">
        ///     Thrown when two commands are given, an option is given without a command that accepts it, or a
        ///     command lacks an option it requires.
        /// </exception>
        private void ValidateCombination()
        {
            // The hidden daemon host argument stands alone: this process is the daemon, not a command of a user
            if (DaemonHost)
            {
                if (_commands.Count > 0 || GetGivenOptions().Any(option => option.Given))
                {
                    throw new ArgumentException("The '--daemon' argument cannot be combined with a command or a command option");
                }

                return;
            }

            // Only one command may be given, because each command is a whole run of its own
            if (_commands.Count > 1)
            {
                var pair = CommandOrder.Where(_commands.Contains).Take(2).ToArray();
                throw new ArgumentException($"Only one command can be given: use either '{pair[0]}' or '{pair[1]}'");
            }

            // An option does nothing without a command that accepts it, which is almost certainly a mistake
            var command = _commands.Count == 1 ? _commands[0] : null;
            foreach (var (name, given, accepted) in GetGivenOptions())
            {
                if (given && (command == null || !accepted.Contains(command)))
                {
                    throw new ArgumentException($"{name} can be used only with {DescribeCommands(accepted)}");
                }
            }

            // A picture option belongs to the --output before it, so it cannot come first
            if (_orphanOptions.Count > 0)
            {
                throw new ArgumentException($"{_orphanOptions[0]} must come after the --output it applies to");
            }

            // The ways to name a region, and the ways to scale, exclude each other within one output
            for (var index = 0; index < _outputs.Count; index++)
            {
                var output = _outputs[index];
                var where = $"output {index + 1} ({output.Path}): ";
                CheckExclusive(where, "--crop", output.Crop != null, "--region", output.Fraction != null);
                CheckExclusive(where, "--crop", output.Crop != null, "--cell", output.Cell != null);
                CheckExclusive(where, "--region", output.Fraction != null, "--cell", output.Cell != null);
                CheckExclusive(where, "--max-size", output.MaxSize != null, "--scale", output.Factor != null);

                // A grid size has no effect unless a grid is drawn or cells are named with it
                if (output.GridSize != null && !output.ShowGrid && output.Cell == null)
                {
                    throw new ArgumentException($"{where}--grid-size requires --grid or --cell, because it only sets the grid that is drawn or that names the cells");
                }
            }

            // Several outputs: a limit, and each file once
            if (_outputs.Count > CameraSnapper.MaxOutputs)
            {
                throw new ArgumentException($"At most {CameraSnapper.MaxOutputs} --output files can be given, but {_outputs.Count} were");
            }

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            for (var index = 0; index < _outputs.Count; index++)
            {
                var full = System.IO.Path.GetFullPath(_outputs[index].Path);
                if (_outputs.Take(index).Any(other => string.Equals(System.IO.Path.GetFullPath(other.Path), full, comparison)))
                {
                    throw new ArgumentException($"The output file '{_outputs[index].Path}' is given more than once");
                }
            }

            // The picture of all cameras shows every camera: a region or a grid has nothing to apply to
            if (Camera != null && CameraSnapper.IsAllCameras(Camera))
            {
                foreach (var output in _outputs)
                {
                    if (output.FirstRegionOrGridOption() is { } option)
                    {
                        throw new ArgumentException(
                            $"{option} cannot be used with --camera all: the picture shows every camera. " +
                            "--max-size and --scale shape the whole picture");
                    }
                }
            }

            // The commands need their options, unless the user only asked for help or the version
            if (command != null && !Help && !Version)
            {
                CheckRequiredOptions(command);
            }
        }

        /// <summary>
        ///     Rejects two options that cannot be combined.
        /// </summary>
        /// <param name="where">The place of the options for the message, such as <c>output 2 (a.png): </c>.</param>
        /// <param name="first">The name of the first option.</param>
        /// <param name="firstGiven">Whether the first option was given.</param>
        /// <param name="second">The name of the second option.</param>
        /// <param name="secondGiven">Whether the second option was given.</param>
        /// <exception cref="ArgumentException">Thrown when both options were given.</exception>
        private static void CheckExclusive(string where, string first, bool firstGiven, string second, bool secondGiven)
        {
            if (firstGiven && secondGiven)
            {
                throw new ArgumentException($"{where}{first} and {second} cannot be used together: give only one of them");
            }
        }

        /// <summary>
        ///     Checks that a command has the options it requires.
        /// </summary>
        /// <param name="command">The command that was given.</param>
        /// <exception cref="ArgumentException">Thrown when a required option is missing or two exclusive ones are given.</exception>
        private void CheckRequiredOptions(string command)
        {
            switch (command)
            {
                case SnapName when Camera == null:
                case OpenName when Camera == null:
                    throw new ArgumentException($"The '{command}' command requires --camera <index|id|name>");

                case SnapName when _outputs.Count == 0:
                    throw new ArgumentException("The 'snap' command requires --output <file>");

                case CloseName when Camera == null && !All:
                    throw new ArgumentException("The 'close' command requires --camera <index|id|name> or --all");

                case CloseName when Camera != null && All:
                    throw new ArgumentException("The 'close' command takes either --camera <index|id|name> or --all, not both");
            }
        }

        /// <summary>
        ///     Lists every option that belongs to some command, whether it was given, and the commands that accept it.
        /// </summary>
        /// <returns>The options in the order in which a stray one is reported.</returns>
        private IEnumerable<(string Name, bool Given, string[] Accepted)> GetGivenOptions()
        {
            yield return ("--camera", Camera != null, [SnapName, OpenName, CloseName]);
            yield return ("--output", _outputs.Count > 0, [SnapName]);
            yield return ("--crop", _outputs.Any(output => output.Crop != null), [SnapName]);
            yield return ("--region", _outputs.Any(output => output.Fraction != null), [SnapName]);
            yield return ("--cell", _outputs.Any(output => output.Cell != null), [SnapName]);
            yield return ("--max-size", _outputs.Any(output => output.MaxSize != null), [SnapName]);
            yield return ("--scale", _outputs.Any(output => output.Factor != null), [SnapName]);
            yield return ("--grid", _outputs.Any(output => output.ShowGrid), [SnapName]);
            yield return ("--grid-size", _outputs.Any(output => output.GridSize != null), [SnapName]);
            yield return ("--capture-width", CaptureWidth != null, [SnapName, OpenName]);
            yield return ("--capture-height", CaptureHeight != null, [SnapName, OpenName]);
            yield return ("--fps", Fps != null, [SnapName, OpenName]);
            yield return ("--warmup", WarmupMilliseconds != null, [SnapName, OpenName]);
            yield return ("--all", All, [CloseName]);
            yield return ("--all-backends", AllBackends, [CamerasName]);
            yield return ("--formats", Formats, [CamerasName]);
            yield return ("--json", Json, [CamerasName, SnapName, StartName, StopName, StatusName, OpenName, CloseName]);
            foreach (var orphan in _orphanOptions)
            {
                yield return (orphan, true, [SnapName]);
            }
        }

        /// <summary>
        ///     Words the commands that accept an option for an error message.
        /// </summary>
        /// <param name="commands">The accepting commands, one or more.</param>
        /// <returns>For example <c>the 'snap' command</c> or <c>the 'snap', 'open', or 'close' command</c>.</returns>
        private static string DescribeCommands(string[] commands)
        {
            var quoted = commands.Select(command => $"'{command}'").ToArray();
            var list = quoted.Length switch
            {
                1 => quoted[0],
                2 => $"{quoted[0]} or {quoted[1]}",
                _ => string.Join(", ", quoted[..^1]) + ", or " + quoted[^1]
            };
            return $"the {list} command";
        }

        /// <summary>
        ///     Records a command, which may be given only once.
        /// </summary>
        /// <param name="command">The command word.</param>
        /// <exception cref="ArgumentException">Thrown when the command was already given.</exception>
        private void AddCommand(string command)
        {
            // A command may be given only once; repeating it is almost certainly a mistake
            if (_commands.Contains(command))
            {
                throw new ArgumentException($"The '{command}' command can be given only once");
            }

            _commands.Add(command);
        }

        /// <summary>
        ///     Parses a single argument
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "cameras":
                case "snap":
                case "start":
                case "stop":
                case "status":
                case "open":
                case "close":
                    AddCommand(arg);
                    return index;

                case "--all":
                    All = true;
                    return index;

                case "--all-backends":
                    AllBackends = true;
                    return index;

                case "--formats":
                    Formats = true;
                    return index;

                case "--daemon":
                    // Hidden: the start command launches its own process with this argument; it is not in the usage text
                    DaemonHost = true;
                    return index;

                case "--json":
                    RejectRepeat(arg, Json, ": it switches the whole result to JSON");
                    Json = true;
                    return index;

                case "--camera":
                    RejectRepeat(arg, Camera != null);
                    Camera = GetRequiredStringArgument(arg, args, index, "a camera index, identifier, or name argument");
                    return index + 1;

                case "--output":
                    _outputs.Add(new OutputBuilder(GetRequiredStringArgument(arg, args, index, "an output filename argument")));
                    return index + 1;

                case "--crop":
                    CurrentOutput(arg).Crop = ImageRegion.FromPixels(GetRequiredCropArgument(arg, args, index));
                    return index + 1;

                case "--region":
                    CurrentOutput(arg).Fraction = GetRequiredFractionRegionArgument(arg, args, index);
                    return index + 1;

                case "--cell":
                    CurrentOutput(arg).Cell = GetRequiredCellArgument(arg, args, index);
                    return index + 1;

                case "--max-size":
                    CurrentOutput(arg).MaxSize = ImageScale.FromMaxSize(GetRequiredIntArgument(
                        arg, args, index, "a longest side in pixels", 1, ImageScale.MaxSizeLimit));
                    return index + 1;

                case "--scale":
                    CurrentOutput(arg).Factor = GetRequiredScaleArgument(arg, args, index);
                    return index + 1;

                case "--grid":
                    CurrentOutput(arg).ShowGrid = true;
                    return index;

                case "--grid-size":
                    CurrentOutput(arg).GridSize = GetRequiredGridSizeArgument(arg, args, index);
                    return index + 1;

                case "--capture-width":
                    RejectRepeat(arg, CaptureWidth != null);
                    CaptureWidth = GetRequiredIntArgument(arg, args, index, "a capture width in pixels");
                    return index + 1;

                case "--capture-height":
                    RejectRepeat(arg, CaptureHeight != null);
                    CaptureHeight = GetRequiredIntArgument(arg, args, index, "a capture height in pixels");
                    return index + 1;

                case "--fps":
                    RejectRepeat(arg, Fps != null);
                    Fps = GetRequiredFrameRateArgument(arg, args, index);
                    return index + 1;

                case "--warmup":
                    RejectRepeat(arg, WarmupMilliseconds != null);
                    WarmupMilliseconds = GetRequiredIntArgument(
                        arg, args, index, "a warm-up in milliseconds", 0, MaxWarmupMilliseconds);
                    return index + 1;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--results":
                case "--result":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--depth":
                    HeadingDepth = GetRequiredIntArgument(arg, args, index, "a heading depth argument", 1, 6);
                    return index + 1;

                default:
                    // No parameter name: Program prints the message, which must not end in "(Parameter 'args')"
                    throw new ArgumentException($"Unsupported argument '{arg}'");
            }
        }

        /// <summary>
        ///     Gets a required string argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <returns>Argument value</returns>
        /// <remarks>
        ///     A value is missing when the arguments end or when the next token is itself an option (it starts with
        ///     <c>--</c>, or is <c>-?</c>, <c>-h</c>, or <c>-v</c>): <c>--camera --output f.png</c> is a missing
        ///     camera, not a camera named <c>--output</c>.
        /// </remarks>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            if (index >= args.Length || IsOptionToken(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }

        /// <summary>
        ///     Determines whether a token is an option and so cannot be the value of the option before it.
        /// </summary>
        /// <param name="token">The token.</param>
        /// <returns><see langword="true"/> for a token that starts with <c>--</c> or is <c>-?</c>, <c>-h</c>, or <c>-v</c>.</returns>
        private static bool IsOptionToken(string token) =>
            token.StartsWith("--", StringComparison.Ordinal) || token is "-?" or "-h" or "-v";

        /// <summary>
        ///     Gets a required integer argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <param name="min">Minimum valid value (inclusive)</param>
        /// <param name="max">Maximum valid value (inclusive)</param>
        /// <returns>Argument value as an integer in [min, max]</returns>
        private static int GetRequiredIntArgument(string arg, string[] args, int index, string description, int min = 1, int max = int.MaxValue)
        {
            var value = GetRequiredStringArgument(arg, args, index, description);
            if (!int.TryParse(value, out var result) || result < min || result > max)
            {
                throw new ArgumentException($"{arg} requires an integer between {min} and {max} for {description}");
            }

            return result;
        }

        /// <summary>
        ///     Gets a required crop region argument in the form <c>x,y,width,height</c>
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The crop region</returns>
        private static CropRectangle GetRequiredCropArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a region argument x,y,width,height");

            // Four integers, in the invariant culture so that the result does not depend on the machine
            var parts = value.Split(',');
            var numbers = new int[4];
            var valid = parts.Length == numbers.Length;
            for (var i = 0; valid && i < numbers.Length; i++)
            {
                valid = int.TryParse(
                    parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]);
            }

            if (!valid || numbers[0] < 0 || numbers[1] < 0 || numbers[2] <= 0 || numbers[3] <= 0)
            {
                throw new ArgumentException(
                    $"{arg} requires four integers x,y,width,height, where x and y are not negative and " +
                    $"width and height are positive, but got '{value}'{QuoteHint(arg, value)}");
            }

            return new CropRectangle(numbers[0], numbers[1], numbers[2], numbers[3]);
        }

        /// <summary>
        ///     Gets a required fraction region argument in the form <c>x,y,width,height</c>
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The region, in fractions of the frame</returns>
        private static ImageRegion GetRequiredFractionRegionArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a region argument x,y,width,height as fractions");

            // Four numbers, in the invariant culture so that the result does not depend on the machine
            var parts = value.Split(',');
            var numbers = new double[4];
            var valid = parts.Length == numbers.Length;
            for (var i = 0; valid && i < numbers.Length; i++)
            {
                valid = double.TryParse(
                    parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]);
            }

            // The library decides what a valid fraction region is, so that every route agrees
            try
            {
                if (valid)
                {
                    return ImageRegion.FromFractions(numbers[0], numbers[1], numbers[2], numbers[3]);
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // Reported below with the text that the user typed
            }

            throw new ArgumentException(
                $"{arg} requires four numbers x,y,width,height as fractions of the frame, where x and y are from 0 " +
                $"up to 1, width and height are above 0 and at most 1, and the region stays inside the frame, but got '{value}'" +
                QuoteHint(arg, value));
        }

        /// <summary>
        ///     Gets the hint to append to the error of a four-number option that received a single number.
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="value">The value that was given</param>
        /// <returns>
        ///     The hint to quote the value when <paramref name="value"/> is a single number, which is what
        ///     PowerShell delivers for an unquoted comma list such as <c>100,50,400,300</c>; otherwise an empty string.
        /// </returns>
        private static string QuoteHint(string arg, string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
                ? $". Quote the value, because PowerShell splits an unquoted comma list into separate arguments, as in {arg} \"x,y,w,h\""
                : string.Empty;

        /// <summary>
        ///     Gets a required cell argument such as <c>C3</c> or <c>C3:D4</c>
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The region of the cells</returns>
        private static ImageRegion GetRequiredCellArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a cell such as C3, or two corners such as C3:D4");
            try
            {
                return ImageRegion.FromCells(value);
            }
            catch (ArgumentException)
            {
                throw new ArgumentException(
                    $"{arg} requires one cell such as C3 or two opposite corners such as C3:D4 (a column letter A " +
                    $"to Z and a row number 1 to {ImageGrid.MaxRows}), but got '{value}'");
            }
        }

        /// <summary>
        ///     Gets a required scale factor argument, a number above zero and at most one
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The scale</returns>
        private static ImageScale GetRequiredScaleArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a scale factor");
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var factor)
                || !(factor > 0 && factor <= 1))
            {
                throw new ArgumentException(
                    $"{arg} requires a number above 0 and at most 1 (a picture is never enlarged), but got '{value}'");
            }

            return ImageScale.FromFactor(factor);
        }

        /// <summary>
        ///     Gets a required grid size argument in the form <c>CxR</c>
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The grid</returns>
        private static ImageGrid GetRequiredGridSizeArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a grid size such as 8x6");
            if (!ImageGrid.TryParse(value, out var grid))
            {
                throw new ArgumentException(
                    $"{arg} requires columns and rows as CxR, for example 8x6 (1 to {ImageGrid.MaxColumns} columns " +
                    $"and 1 to {ImageGrid.MaxRows} rows), but got '{value}'");
            }

            return grid;
        }

        /// <summary>
        ///     Gets a required frame rate argument, a number above zero
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>The frame rate in frames per second</returns>
        private static double GetRequiredFrameRateArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a frame rate in frames per second");
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                || !double.IsFinite(result)
                || result <= 0)
            {
                throw new ArgumentException(
                    $"{arg} requires a number above 0 for a frame rate in frames per second, but got '{value}'");
            }

            return result;
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <remarks>
    ///     Output is written to stdout. When <see cref="Silent"/> is <c>true</c>, stdout output is
    ///     suppressed, but the message is still written to the log file when one is open.
    /// </remarks>
    public void WriteLine(string message)
    {
        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <remarks>
    ///     <c>_hasErrors</c> is set to <c>true</c> unconditionally, so <see cref="ExitCode"/> will
    ///     return 1 regardless of whether <see cref="Silent"/> suppresses the console output.
    ///     Stderr output is suppressed when <see cref="Silent"/> is <c>true</c>, but the message
    ///     is still written to the log file when one is open.
    /// </remarks>
    public void WriteError(string message)
    {
        // Mark that we have encountered errors
        _hasErrors = true;

        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes a warning to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The warning to write, without the <c>Warning:</c> prefix.</param>
    /// <remarks>
    ///     The line is written as <c>Warning: ...</c> to stderr, in yellow. Unlike <see cref="WriteError"/> a warning
    ///     does not change <see cref="ExitCode"/>: the command succeeded, and the warning only tells the user about
    ///     something that was ignored or may surprise them. Stderr output is suppressed when <see cref="Silent"/> is
    ///     <c>true</c>, but the line is still written to the log file when one is open.
    /// </remarks>
    public void WriteWarning(string message)
    {
        var line = $"Warning: {message}";

        // Write to error console unless silent mode is enabled; the exit code stays as it is
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Error.WriteLine(line);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(line);
    }

    /// <summary>
    ///     Reports a warning: as <c>Warning: ...</c> on stderr in text mode, and in the <c>warnings</c> of the JSON
    ///     result with <c>--json</c>.
    /// </summary>
    /// <param name="kind">The stable kind of the warning, for example <c>darkPicture</c>.</param>
    /// <param name="message">The message, without the <c>Warning:</c> prefix.</param>
    /// <param name="output">The output file that the warning is about, or <see langword="null"/>.</param>
    public void AddWarning(string kind, string message, string? output = null)
    {
        if (Json)
        {
            _warnings.Add(new JsonWarning(kind, message, output));
            return;
        }

        WriteWarning(message);
    }

    /// <summary>
    ///     Reports a failure of a command: <c>Error: ...</c> on stderr in text mode, and one JSON object on stdout
    ///     with <c>--json</c>. Either way the exit code becomes 1.
    /// </summary>
    /// <param name="kind">The stable kind of the error, for example <c>cameraNotFound</c>.</param>
    /// <param name="message">The message for a person, without the <c>Error:</c> prefix.</param>
    public void ReportError(string kind, string message)
    {
        if (!Json)
        {
            WriteError($"Error: {message}");
            return;
        }

        _hasErrors = true;
        var result = new JsonObject
        {
            ["ok"] = false,
            ["command"] = CommandName,
            ["error"] = new JsonObject { ["kind"] = kind, ["message"] = message },
            ["warnings"] = WarningsToJson()
        };
        WriteLine(JsonOutput.Serialize(result));
    }

    /// <summary>
    ///     Writes the successful result of a command as one JSON object on stdout.
    /// </summary>
    /// <param name="members">The members of the command, which follow <c>ok</c> and <c>command</c>.</param>
    public void WriteJsonResult(JsonObject members)
    {
        var result = new JsonObject { ["ok"] = true, ["command"] = CommandName };
        foreach (var member in members.ToList())
        {
            members.Remove(member.Key);
            result[member.Key] = member.Value;
        }

        result["warnings"] = WarningsToJson();
        WriteLine(JsonOutput.Serialize(result));
    }

    /// <summary>
    ///     Builds the <c>warnings</c> array of a JSON result.
    /// </summary>
    /// <returns>The warnings, empty when there are none.</returns>
    private JsonArray WarningsToJson()
    {
        var array = new JsonArray();
        foreach (var warning in _warnings)
        {
            var item = new JsonObject { ["kind"] = warning.Kind, ["message"] = warning.Message };
            if (warning.Output != null)
            {
                item["output"] = warning.Output;
            }

            array.Add(item);
        }

        return array;
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        _logWriter?.Dispose();
        _logWriter = null;
    }
}
