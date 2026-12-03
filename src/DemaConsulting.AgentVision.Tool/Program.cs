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

using System.Reflection;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.SelfTest;

namespace DemaConsulting.AgentVision.Tool;

/// <summary>
///     Main program entry point for the AgentVision Tool.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Gets the application version string.
    /// </summary>
    /// <remarks>
    ///     The version is read from the <see cref="AssemblyInformationalVersionAttribute"/> via
    ///     reflection on every access. There is no caching; callers that need the value more than
    ///     once should store the result locally.
    /// </remarks>
    public static string Version
    {
        get
        {
            // Get the assembly containing this program
            var assembly = typeof(Program).Assembly;

            // Try to get version from assembly attributes, fallback to AssemblyVersion, or default to 0.0.0
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "0.0.0";
        }
    }

    /// <summary>
    ///     Main entry point for the AgentVision Tool.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code: 0 for success, non-zero for failure.</returns>
    /// <exception cref="Exception">Thrown when an unexpected error occurs; re-thrown after writing to stderr.</exception>
    /// <remarks>
    ///     <para>
    ///         The <c>help</c> command is answered first, by <see cref="HelpCommand"/>, before the
    ///         command-line options are parsed: <c>help</c> is a command and not an option, so
    ///         <see cref="Context.Create"/> would reject it. Its exit code is returned as is.
    ///     </para>
    ///     <para>
    ///         Expected failures (see <see cref="IsExpectedError"/>) are reported as <c>Error: {message}</c> on
    ///         stderr (or as one JSON object with <c>--json</c>), and exit code 1 is returned without a stack trace.
    ///         Any other exception is written to stderr and then re-thrown so that the runtime can record it in event
    ///         logs.
    ///     </para>
    /// </remarks>
    public static int Main(string[] args)
    {
        try
        {
            // Answer the help command before the options are parsed
            if (HelpCommand.Default.TryRun(args, out var helpExitCode))
            {
                return helpExitCode;
            }

            // Create context from command-line arguments
            using var context = Context.Create(args);

            // Run the program logic
            Run(context);

            // Return the exit code from the context
            return context.ExitCode;
        }
        catch (Exception ex) when (IsExpectedError(ex))
        {
            // Print expected failures (bad arguments, file, data, camera, or daemon problems) and return error code
            return ReportFailure(args, ex);
        }
        catch (Exception ex)
        {
            // Print unexpected exceptions and re-throw to generate event logs
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    ///     Determines whether an exception is an expected failure that is reported as a plain error.
    /// </summary>
    /// <param name="ex">The exception that reached <see cref="Main"/>. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for argument and operation errors, file-system errors
    ///     (<see cref="IOException"/> and its subclasses, <see cref="UnauthorizedAccessException"/>), bad-data errors
    ///     (<see cref="FormatException"/>, <see cref="InvalidDataException"/>), and the camera and daemon errors of the
    ///     library (<see cref="CameraException"/>, <see cref="DaemonException"/>, which also covers a daemon reply
    ///     that cannot be parsed); otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     These failures come from what the user supplied (arguments, files, data) or from the camera and the
    ///     daemon, so a one-line <c>Error:</c> message and exit code 1 serve the user better than a stack trace and a
    ///     runtime crash code. The tool uses no network; a new parser or network exception is added here. Stateless
    ///     and thread-safe.
    /// </remarks>
    internal static bool IsExpectedError(Exception ex) =>
        ex is ArgumentException
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or FormatException
            or InvalidDataException
            or CameraException
            or DaemonException;

    /// <summary>
    ///     Reports an expected failure that reached <see cref="Main"/>, such as invalid arguments or a log file that
    ///     cannot be opened.
    /// </summary>
    /// <param name="args">The command-line arguments, which say whether <c>--json</c> was asked for.</param>
    /// <param name="exception">The expected failure (see <see cref="IsExpectedError"/>).</param>
    /// <returns>Exit code 1.</returns>
    /// <remarks>
    ///     With <c>--json</c> among the arguments the failure is one JSON object on stdout with the kind of the
    ///     failure (<c>invalidArguments</c> for an argument or operation error, see <see cref="JsonOutput.ErrorKind"/>)
    ///     and the first command word that was given; otherwise it is <c>Error: ...</c> on stderr.
    /// </remarks>
    private static int ReportFailure(string[] args, Exception exception)
    {
        var message = exception.Message;
        if (args.Contains("--json", StringComparer.Ordinal))
        {
            var commands = new[] { "cameras", "snap", "start", "stop", "status", "open", "close" };
            var result = new System.Text.Json.Nodes.JsonObject
            {
                ["ok"] = false,
                ["command"] = args.FirstOrDefault(arg => commands.Contains(arg, StringComparer.Ordinal)),
                ["error"] = new System.Text.Json.Nodes.JsonObject { ["kind"] = JsonOutput.ErrorKind(exception), ["message"] = message },
                ["warnings"] = new System.Text.Json.Nodes.JsonArray()
            };
            Console.WriteLine(JsonOutput.Serialize(result));
            return 1;
        }

        Console.Error.WriteLine($"Error: {message}");
        return 1;
    }

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Dispatch is priority-ordered: the hidden daemon host argument first (it prints no banner), then the version
    ///     check, then help, then self-validation, then the <c>cameras</c> command, then the <c>snap</c> command, then
    ///     the daemon commands (<c>start</c>, <c>stop</c>, <c>status</c>, <c>open</c>, and <c>close</c>), then the
    ///     default tool behavior. Only the highest-priority matching action is executed per invocation. The banner is
    ///     printed only for help, self-validation, and the default behavior; the version query and every command
    ///     print no banner, so that their output is only what was asked for.
    /// </remarks>
    public static void Run(Context context) => Run(context, null);

    /// <summary>
    ///     Runs the program logic based on the provided context, with the cameras of a given source.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <param name="cameraSource">
    ///     The source of the cameras for the <c>cameras</c> and <c>snap</c> commands and for self-validation, or
    ///     <see langword="null"/> for the cameras of the host.
    /// </param>
    /// <remarks>
    ///     This overload lets a test run the whole dispatch without camera hardware. The daemon commands are not
    ///     affected by the source: they reach the daemon of the current instance.
    /// </remarks>
    public static void Run(Context context, ICameraSource? cameraSource)
    {
        // Priority 0: the hidden daemon host argument; this process is the background daemon, which prints no banner
        if (context.DaemonHost)
        {
            DaemonHostCommand.Run(context);
            return;
        }

        // Priority 1: Version query
        if (context.Version)
        {
            context.WriteLine(Version);
            return;
        }

        // Priority 2: Help; the banner introduces the usage text
        if (context.Help)
        {
            PrintBanner(context);
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation; the banner heads the validation report
        if (context.Validate)
        {
            PrintBanner(context);
            Validation.Run(context, cameraSource);
            return;
        }

        // Priority 4: The cameras command
        if (context.Cameras)
        {
            CamerasCommand.Run(context, cameraSource == null ? new CameraEnumerator() : new CameraEnumerator(cameraSource));
            return;
        }

        // Priority 5: The snap command
        if (context.Snap)
        {
            if (cameraSource == null)
            {
                SnapCommand.Run(context);
            }
            else
            {
                SnapCommand.Run(context, new CameraSnapper(cameraSource), DaemonEndpoint.Default);
            }

            return;
        }

        // Priority 6: The daemon commands; the parser accepted at most one command
        if (RunDaemonCommand(context))
        {
            return;
        }

        // Priority 7: Default behavior when no action flag or command was given
        RunToolLogic(context);
    }

    /// <summary>
    ///     Runs the daemon command that the context asks for, if any.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <returns><see langword="true"/> when a daemon command was run; <see langword="false"/> when none was asked for.</returns>
    private static bool RunDaemonCommand(Context context)
    {
        if (context.Start)
        {
            StartCommand.Run(context);
        }
        else if (context.Stop)
        {
            DaemonControlCommands.Stop(context);
        }
        else if (context.Status)
        {
            DaemonControlCommands.Status(context);
        }
        else if (context.Open)
        {
            DaemonControlCommands.Open(context);
        }
        else if (context.Close)
        {
            DaemonControlCommands.Close(context);
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Prints the application banner.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintBanner(Context context)
    {
        context.WriteLine($"AgentVision Tool version {Version}");
        context.WriteLine("Copyright (c) DEMA Consulting");
        context.WriteLine("");
    }

    /// <summary>
    ///     Prints usage information, quick start first, ending with pointers to the built-in help topics.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <remarks>
    ///     The text is ordered by how often it is needed: the quick start of the common workflow first, then the
    ///     commands and the options, then one-line pointers to the help topics, and the footer of the help command
    ///     last. It is kept to about one screen, so the detail lives in the topics (see the Program design).
    /// </remarks>
    private static void PrintHelp(Context context)
    {
        const string tool = HelpCommand.ToolName;
        context.WriteLine($"Usage: {tool} [options] <command>");
        context.WriteLine($"       {tool} help [topic]");
        context.WriteLine("");
        context.WriteLine("Quick start (glance, then focus; several --output = several pictures of ONE frame):");
        context.WriteLine($"  {tool} cameras                   List the cameras, each once however many backends report it; <n> is its number");
        context.WriteLine($"  {tool} start                     Keep the cameras open, so that later snaps are instant ('open' pre-warms one)");
        context.WriteLine($"  {tool} snap --camera <n> --output overview.png --max-size 640 --grid --output detail.png --cell C3:D4");
        context.WriteLine($"  {tool} snap --camera all --output room.png --max-size 1280      Every camera in one labeled picture (no region or grid)");
        context.WriteLine($"  {tool} snap --camera <n> --output a.png --json                  Any command: one JSON object, not text (help json-output)");
        context.WriteLine($"  {tool} stop                      Close the cameras and end the daemon");
        context.WriteLine($"  No daemon? snap opens the camera itself (several seconds): {tool} snap --camera <n> --output frame.png");
        context.WriteLine("");
        context.WriteLine("Commands:");
        context.WriteLine("  cameras                    Compact list of the cameras (--formats: every format; --all-backends: every backend entry)");
        context.WriteLine("  snap                       Save one frame of a camera as one or several pictures");
        context.WriteLine("  start                      Start the background daemon that keeps cameras open");
        context.WriteLine("  stop                       Stop the daemon and close its cameras");
        context.WriteLine("  status                     Show the daemon, its instance name, and its open cameras");
        context.WriteLine("  open                       Pre-warm a camera in the daemon: the first snap of a camera otherwise opens it");
        context.WriteLine("  close                      Close one camera (--camera) or every camera (--all) in the daemon");
        context.WriteLine("");
        context.WriteLine("Snap options (--output is required, and repeatable: the options below it apply to that output):");
        context.WriteLine("  --camera <camera>          The camera's number, identifier, or name (a name shared by two cameras needs the number)");
        context.WriteLine("  --output <file>            The file to write: .png, .jpg, .jpeg, or .bmp; give it once per picture");
        context.WriteLine("  --crop <x,y,w,h>           Keep this region, in pixels (full resolution without a scale); quote it: --crop \"x,y,w,h\"");
        context.WriteLine("  --region <x,y,w,h>         Keep this region, as fractions of the frame from 0 to 1; quote it too");
        context.WriteLine("  --cell <c>[:<c>]           Keep one grid cell such as C3, or a block of cells such as C3:D4");
        context.WriteLine("  --max-size <px>            Shrink so the longer side is at most this many pixels (--scale <f>: by a factor)");
        context.WriteLine("  --grid                     Draw a labeled grid (A1 at the top left); --grid-size <cols>x<rows>, default 8x6");
        context.WriteLine("");
        context.WriteLine("Capture options of snap and open (once; the format is decided when a camera is opened):");
        context.WriteLine("  --capture-width <px>       Capture at this width (default: the highest resolution with 15+ fps)");
        context.WriteLine("  --capture-height <px>      Capture at this height (lower is faster, higher keeps zoom detail)");
        context.WriteLine("  --fps <n>, --warmup <ms>   Prefer this frame rate; discard frames after start (default: 1000 ms)");
        context.WriteLine("");
        context.WriteLine("Options:");
        context.WriteLine("  -v, --version              Display version information");
        context.WriteLine("  -?, -h, --help             Display this help message");
        context.WriteLine("  --json                     Write one JSON object instead of text (every command but help)");
        context.WriteLine("  --silent, --log <file>     Suppress console output; write the output to a log file");
        context.WriteLine("  --validate                 Run self-validation (--results <file> writes .trx or .xml; --depth <#> sets headings)");
        context.WriteLine("");
        context.WriteLine($"More: {tool} help getting-started   the whole workflow, step by step");
        context.WriteLine($"      {tool} help snap-output       several pictures, regions, cells, scale, grid, and all cameras");
        context.WriteLine($"      {tool} help json-output       the --json result of every command");
        context.WriteLine($"      {tool} help daemon            sharing a machine: set AGENTVISION_INSTANCE per agent");
        context.WriteLine($"      {tool} help cameras           one entry per camera and its backends; dark pictures");
        context.WriteLine(HelpCommand.Default.Footer);
    }

    /// <summary>
    ///     Runs the default tool behavior, used when neither an action flag nor a command is given.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Nothing was asked for, so the default behavior is guidance: one line that points to the usage text
    ///     and the built-in help topics. It is not an error, so the exit code stays 0.
    /// </remarks>
    private static void RunToolLogic(Context context)
    {
        PrintBanner(context);
        context.WriteLine($"No command given. Run '{HelpCommand.ToolName} --help' for usage or '{HelpCommand.ToolName} help' for help topics.");
    }
}
