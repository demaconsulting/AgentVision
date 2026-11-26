using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.Tests.TestSupport;

/// <summary>
///     What a run of a command wrote and returned.
/// </summary>
/// <param name="Output">The text written to the console output.</param>
/// <param name="Error">The text written to the console error channel.</param>
/// <param name="ExitCode">The exit code of the context.</param>
internal sealed record CommandResult(string Output, string Error, int ExitCode);

/// <summary>
///     Runs a command of the tool in this process with a real <see cref="Context"/> and captures what it writes.
/// </summary>
/// <remarks>
///     The console is process-wide state, so the tests that use this helper belong to the Sequential collection.
/// </remarks>
internal static class CommandCapture
{
    /// <summary>
    ///     Creates a context from command-line arguments, runs an action with it, and captures the console.
    /// </summary>
    /// <param name="run">The command to run with the context.</param>
    /// <param name="arguments">The command-line arguments of the context.</param>
    /// <returns>The captured output, error output, and exit code.</returns>
    public static CommandResult Run(Action<Context> run, params string[] arguments)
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

            run(context);

            return new CommandResult(outWriter.ToString(), errorWriter.ToString(), context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
