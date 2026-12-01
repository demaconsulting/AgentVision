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

using System.Diagnostics;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Program runner class for integration testing.
/// </summary>
internal static class Runner
{
    /// <summary>
    ///     Runs the specified program and captures its output.
    /// </summary>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int Run(out string output, string program, params string[] arguments) =>
        RunInDirectory(out output, null, program, arguments);

    /// <summary>
    ///     Runs the specified program in a working directory and captures its output.
    /// </summary>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="workingDirectory">Working directory for the process, or null for the current directory.</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int RunInDirectory(
        out string output,
        string? workingDirectory,
        string program,
        params string[] arguments) =>
        RunWithEnvironment(out output, workingDirectory, null, program, arguments);

    /// <summary>
    ///     Runs the specified program with extra environment variables and captures its output.
    /// </summary>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="workingDirectory">Working directory for the process, or null for the current directory.</param>
    /// <param name="environment">
    ///     Environment variables to set for the process on top of the inherited ones, or null for none. The
    ///     daemon tests use this to give each test its own <c>AGENTVISION_INSTANCE</c>.
    /// </param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    /// <remarks>
    ///     The output is read to its end, so a program that leaves a long-lived child holding its output handles makes
    ///     this method wait for that child. That is what the tests of the <c>start</c> command rely on to prove that
    ///     the daemon inherits nothing of its caller.
    /// </remarks>
    public static int RunWithEnvironment(
        out string output,
        string? workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        string program,
        params string[] arguments)
    {
        var exitCode = RunWithChannels(out var stdout, out var stderr, workingDirectory, environment, program, arguments);
        output = stdout + stderr;
        return exitCode;
    }

    /// <summary>
    ///     Runs the specified program and captures its standard output and standard error separately, so that a test can
    ///     assert which channel a message was written to.
    /// </summary>
    /// <param name="stdout">What the program wrote to its standard output.</param>
    /// <param name="stderr">What the program wrote to its standard error.</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int RunSeparate(out string stdout, out string stderr, string program, params string[] arguments) =>
        RunWithChannels(out stdout, out stderr, null, null, program, arguments);

    /// <summary>
    ///     Runs the specified program with extra environment variables and captures its standard output and standard
    ///     error separately.
    /// </summary>
    /// <param name="stdout">What the program wrote to its standard output.</param>
    /// <param name="stderr">What the program wrote to its standard error.</param>
    /// <param name="workingDirectory">Working directory for the process, or null for the current directory.</param>
    /// <param name="environment">Environment variables to set for the process, or null for none.</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int RunWithChannels(
        out string stdout,
        out string stderr,
        string? workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        string program,
        params string[] arguments)
    {
        // Construct the start information
        var startInfo = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Set the working directory if one was provided
        if (workingDirectory != null)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        // Add the environment variables if any were provided
        if (environment != null)
        {
            foreach (var (name, value) in environment)
            {
                startInfo.Environment[name] = value;
            }
        }

        // Add the arguments
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Start the process
        using var process = Process.Start(startInfo) ??
                            throw new InvalidOperationException("Failed to start process");

        // Read output asynchronously to avoid buffer overflow
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        // Wait for the process to exit
        process.WaitForExit();

        // Return what each channel received and the exit code
        stdout = outputTask.GetAwaiter().GetResult();
        stderr = errorTask.GetAwaiter().GetResult();
        return process.ExitCode;
    }
}
