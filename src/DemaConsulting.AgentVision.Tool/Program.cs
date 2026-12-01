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
    ///         <see cref="ArgumentException"/> and <see cref="InvalidOperationException"/> are treated as
    ///         expected errors: their messages are written to stderr and exit code 1 is returned without
    ///         a stack trace. Any other exception is written to stderr and then re-thrown so that the
    ///         runtime can record it in event logs.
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
        catch (ArgumentException ex)
        {
            // Print expected argument exceptions and return error code
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (InvalidOperationException ex)
        {
            // Print expected operation exceptions and return error code
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            // Print unexpected exceptions and re-throw to generate event logs
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Dispatch is priority-ordered: the hidden daemon host argument first (it prints no banner), then the version
    ///     check, then help, then self-validation, then the <c>cameras</c> command, then the <c>snap</c> command, then
    ///     the daemon commands (<c>start</c>, <c>stop</c>, <c>status</c>, <c>open</c>, and <c>close</c>), then the
    ///     default tool behavior. Only the highest-priority matching action is executed per invocation.
    /// </remarks>
    public static void Run(Context context)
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

        // Print application banner
        PrintBanner(context);

        // Priority 2: Help
        if (context.Help)
        {
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation
        if (context.Validate)
        {
            Validation.Run(context);
            return;
        }

        // Priority 4: The cameras command
        if (context.Cameras)
        {
            CamerasCommand.Run(context);
            return;
        }

        // Priority 5: The snap command
        if (context.Snap)
        {
            SnapCommand.Run(context);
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
    ///     Prints usage information, ending with a pointer to the built-in help topics.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintHelp(Context context)
    {
        context.WriteLine($"Usage: {HelpCommand.ToolName} [options] [command]");
        context.WriteLine($"       {HelpCommand.ToolName} help [topic]");
        context.WriteLine("");
        context.WriteLine("Commands:");
        context.WriteLine("  cameras                    List the available cameras and the formats they support");
        context.WriteLine("  snap                       Save one picture of a camera to a file");
        context.WriteLine("  start                      Start the background daemon that keeps cameras open");
        context.WriteLine("  stop                       Stop the daemon and close its cameras");
        context.WriteLine("  status                     Show the daemon and the cameras it holds open");
        context.WriteLine("  open                       Open a camera in the daemon so that snap is instant");
        context.WriteLine("  close                      Close one camera (--camera) or every camera (--all) in the daemon");
        context.WriteLine("");
        context.WriteLine("Options of the snap, open, and close commands:");
        context.WriteLine("  --camera <camera>          The camera: its index, identifier, or name (required by snap, open, and close)");
        context.WriteLine("  --all                      Close every open camera (close only; instead of --camera)");
        context.WriteLine("");
        context.WriteLine("Options of the snap command:");
        context.WriteLine("  --output <file>            The file to write: .png, .jpg, .jpeg, or .bmp (required)");
        context.WriteLine("  --crop <x,y,w,h>           Keep only this region of the picture, in pixels");
        context.WriteLine("  --region <x,y,w,h>         Keep only this region, as fractions of the frame from 0 to 1");
        context.WriteLine("  --cell <c>[:<c>]           Keep one grid cell such as C3, or a block of cells such as C3:D4");
        context.WriteLine("  --max-size <px>            Shrink so that the longer side is at most this many pixels");
        context.WriteLine("  --scale <factor>           Shrink both sides by this factor, above 0 and at most 1");
        context.WriteLine("  --grid                     Draw a labeled grid over the picture (A1 at the top left)");
        context.WriteLine("  --grid-size <cols>x<rows>  The grid size, default 8x6 (needs --grid or --cell)");
        context.WriteLine("");
        context.WriteLine("Options of the snap and open commands (the capture format is decided when a camera is opened):");
        context.WriteLine("  --capture-width <px>       Capture at this width (default: the highest resolution that offers at least 15 fps)");
        context.WriteLine("  --capture-height <px>      Capture at this height");
        context.WriteLine("  --fps <n>                  Prefer this frame rate");
        context.WriteLine("  --warmup <ms>              Discard frames for this long after the camera starts (default: 1000)");
        context.WriteLine("");
        context.WriteLine("Options:");
        context.WriteLine("  -v, --version              Display version information");
        context.WriteLine("  -?, -h, --help             Display this help message");
        context.WriteLine("  --silent                   Suppress console output");
        context.WriteLine("  --validate                 Run self-validation");
        context.WriteLine("  --results <file>           Write validation results to file (.trx or .xml)");
        context.WriteLine("  --depth <#>                Set heading depth for markdown output (default: 1)");
        context.WriteLine("  --log <file>               Write output to log file");
        context.WriteLine("");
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
        context.WriteLine($"No command given. Run '{HelpCommand.ToolName} --help' for usage or '{HelpCommand.ToolName} help' for help topics.");
    }
}
