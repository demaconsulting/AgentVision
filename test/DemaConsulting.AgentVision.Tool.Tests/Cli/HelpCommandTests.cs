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
using System.Text.RegularExpressions;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Testing;

namespace DemaConsulting.AgentVision.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the HelpCommand class.
/// </summary>
public class HelpCommandTests
{
    /// <summary>
    ///     The widest line a printed help card may have.
    /// </summary>
    private const int MaxLineWidth = 120;

    /// <summary>
    ///     The terminal width at which the prose of every printed help card must fit.
    /// </summary>
    private const int TerminalWidth = 80;

    /// <summary>
    ///     The version the width test prints for the <c>{{version}}</c> token: a long prerelease version
    ///     with a commit hash, fixed so that the measured width does not depend on how the build stamps the
    ///     tool (a local build prints <c>0.0.0+hash</c>, a CI build <c>0.0.0-run.N+hash</c>).
    /// </summary>
    private const string RepresentativeVersion = "10.0.0-preview.123+0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    ///     Test that the help verb alone prints the topic index and exits with code 0.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: run the help verb
        var answered = command.TryRun(["help"], out var exitCode);

        // Assert: the command answered, succeeded, and listed every root topic as a row of the topic table
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        var text = output.ToString();
        var header = $"Help topics ({HelpCommand.ToolName} help <topic>):";
        Assert.Contains(header, text);
        var indexSection = text[(text.IndexOf(header, StringComparison.Ordinal) + header.Length)..];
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
    }

    /// <summary>
    ///     Prints a help card with the shipped options and returns what it wrote.
    /// </summary>
    /// <param name="id">The id of the card.</param>
    /// <returns>The output text.</returns>
    private static string PrintCard(string id)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);
        var answered = command.TryRun(["help", id], out var exitCode);
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        return output.ToString();
    }

    /// <summary>
    ///     Test that the getting-started topic holds the whole basic workflow, so that nothing else must be read.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_GettingStarted_ContainsWholeWorkflow()
    {
        // Act: print the topic, with the line wrapping of the output removed
        var text = Flatten(PrintCard("getting-started"));

        // Assert: the steps of the workflow, in order, with their commands
        var position = 0;
        foreach (var step in new[]
                 {
                     "agentvision cameras",
                     "agentvision start",
                     "agentvision snap --camera N --output overview.png --max-size 640 --grid",
                     "agentvision snap --camera N --output detail.png --cell C3:D4",
                     "agentvision stop"
                 })
        {
            var found = text.IndexOf(step, position, StringComparison.Ordinal);
            Assert.True(found >= 0, $"The topic lacks '{step}' in order.");
            position = found + step.Length;
        }

        // Assert: the no-daemon one-liner, the size rule, the sharing, and the quoting are on the same page
        Assert.Contains("agentvision snap --camera N --output frame.png", text);
        Assert.Contains("full-resolution pixels", text);
        Assert.Contains("AGENTVISION_INSTANCE", text);
        Assert.Contains("--crop \"100,50,400,300\"", text);
    }

    /// <summary>
    ///     Test that the snap-output topic states the size semantics first.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_SnapOutput_StatesSizeSemantics()
    {
        // Act: print the topic, with the line wrapping of the output removed
        var text = Flatten(PrintCard("snap-output"));

        // Assert: the whole frame, the full-resolution rule, and the cell arithmetic are stated before the options
        Assert.Contains("whole capture frame", text);
        Assert.Contains("3840x2160", text);
        Assert.Contains("full-resolution pixels", text);
        Assert.Contains("1440x1080", text);
        Assert.Contains("480x360", text);
        Assert.True(
            text.IndexOf("1440x1080", StringComparison.Ordinal) < text.IndexOf("--grid-size CxR", StringComparison.Ordinal),
            "The sizes must come before the grid size option.");
    }

    /// <summary>
    ///     Test that the daemon topic explains how agents that share a machine select their own daemon, for both shells.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_Daemon_ShowsInstanceSharingForBothShells()
    {
        // Act: print the topic
        var text = PrintCard("daemon");

        // Assert: the per-user daemon, the variable, and the snippets for PowerShell and bash
        Assert.Contains("one daemon per user", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("$env:AGENTVISION_INSTANCE = 'agent1'", text);
        Assert.Contains("export AGENTVISION_INSTANCE=agent1", text);
        Assert.Contains("prints the instance name in use", text);
    }

    /// <summary>
    ///     Test that the help topics state the first-snap cost and the pre-warm, the resolution trade-off, the rule for a
    ///     camera name that several backends share and the recommended entry, and the troubleshooting of dark and
    ///     placeholder pictures.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_Topics_StateCostTradeOffNameRuleAndTroubleshooting()
    {
        // Act: print the topics, with the line wrapping of the output removed
        var gettingStarted = Flatten(PrintCard("getting-started"));
        var snapOutput = Flatten(PrintCard("snap-output"));
        var snap = Flatten(PrintCard("snap"));
        var cameras = Flatten(PrintCard("cameras"));
        var open = Flatten(PrintCard("open"));

        // Assert: the first snap opens the camera, which takes seconds, and open after start pre-warms it
        Assert.Contains("the first snap of a camera opens it", gettingStarted);
        Assert.Contains("agentvision open --camera N", gettingStarted);
        Assert.Contains("several seconds", gettingStarted);
        Assert.Contains("the first snap of a camera opens it (several seconds)", open);

        // Assert: a high capture resolution gives zoom detail but slower overviews, and a lower one the reverse
        Assert.Contains("every snap decodes the full frame", snapOutput);
        Assert.Contains("A lower capture size makes every snap faster, at the cost of zoom detail", snapOutput);

        // Assert: a camera is listed once, whichever backends report it, and a name picks that camera
        Assert.Contains("a name picks that camera and opens it through its preferred backend", snap);
        Assert.Contains("not an error", cameras);
        Assert.Contains("V4L2", cameras);
        Assert.Contains("the number, the name, and the `Id` of any entry all reach the same open camera", cameras);
        Assert.Contains("one hot camera for each physical camera", cameras);

        // Assert: dark pictures and placeholder pictures are troubleshot in the cameras topic, which snap points to
        Assert.Contains("Very dark picture", cameras);
        Assert.Contains("Check the lighting, a privacy shutter, or the lens cover", cameras);
        Assert.Contains("Camera off\" placeholder", cameras);
        Assert.Contains("privacy setting of the operating system", cameras);
        Assert.Contains("for dark pictures", snap);
    }

    /// <summary>
    ///     Test that the cameras topic explains the one entry per physical camera, the preferred backend, the hidden
    ///     legacy entry, the grouping rule, and the all-backends listing.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_Cameras_ExplainsOneEntryPerCameraAndAllBackends()
    {
        // Act: print the topic, with the line wrapping of the output removed
        var cameras = Flatten(PrintCard("cameras"));

        // Assert: the camera is listed once with its preferred backend, and the other backends are named
        Assert.Contains("One entry per camera", cameras);
        Assert.Contains("preferred entry: `MediaFoundation`, then `DirectShow`, then `AVFoundation`, then `V4L2`", cameras);
        Assert.Contains("Backends: MediaFoundation (preferred), DirectShow", cameras);

        // Assert: the grouping rule, the hidden legacy entry, and the way to see every entry
        Assert.Contains("so two cameras of one model stay two cameras", cameras);
        Assert.Contains("joins a camera of the same name only when that camera has no entry of the same backend yet", cameras);
        Assert.Contains("so it is never listed", cameras);
        Assert.Contains("lists every entry that each backend reports", cameras);
        Assert.Contains("selects exactly that backend", cameras);
        Assert.Contains("close it first or to use the number or the name", cameras);
    }

    /// <summary>
    ///     Test that every topic that describes the snap size says that <c>--output</c> is required, and none claims
    ///     that a snap can run without an output file.
    /// </summary>
    /// <param name="id">The id of the card.</param>
    [Theory]
    [InlineData("getting-started")]
    [InlineData("snap")]
    [InlineData("snap-output")]
    public void HelpCommand_TryRun_SizeTopics_StateThatOutputIsRequired(string id)
    {
        // Act: print the topic, with the line wrapping of the output removed
        var text = Flatten(PrintCard(id));

        // Assert: the output file is always required, and the size rule is tied to the region, scale, and grid options
        Assert.Contains("`--output` is always required", text);
        Assert.Contains("With no region, scale, or grid option", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("no output option", text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Collapses every run of white space to one space, so that a phrase can be found however the output wraps it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text on one line.</returns>
    private static string Flatten(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

    /// <summary>
    ///     Test that the shipped catalog passes validation with warnings treated as errors; the
    ///     validation covers the expected topics, the purpose tags, and the command examples.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_PassesValidation()
    {
        // Arrange: validate exactly the composition the tool ships, with warnings as errors; the card size limit
        // keeps 300 characters of headroom under the default 6000, because the rendered size depends on the
        // version text, which is longer in a CI build than in a local one
        var configuration = HelpCommand.CreateOptions().GetCatalogConfiguration();
        var options = new HelpValidationOptions { WarningsAreErrors = true, MaxCardChars = 5700 };

        // Act: validate the catalog; the validator throws an exception that lists every defect
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(configuration, options));

        // Assert: no defect was found
        Assert.True(exception is null, exception is HelpCatalogException hce ? string.Join("\n", hce.Problems) : exception?.Message);
    }

    /// <summary>
    ///     Test that every card prints in lines no wider than the maximum line width.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card with the shipped options but a fixed version, with its links and tokens
        // expanded, and measure its widest line
        var widths = catalog.Cards.Select(card =>
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            var shipped = HelpCommand.CreateOptions(output, error);
            var cli = HelpCli.Create(new HelpCliOptions
            {
                ToolName = shipped.ToolName,
                Version = RepresentativeVersion,
                ConfigureCatalog = shipped.ConfigureCatalog,
                CommandTemplate = shipped.CommandTemplate,
                DefaultWidth = shipped.DefaultWidth,
                Output = output,
                Error = error
            });
            var answered = cli.TryRun(["help", card.Id], out var exitCode);
            return (card.Id, Answered: answered, ExitCode: exitCode, Width: output.ToString().Split('\n').Max(line => line.TrimEnd('\r').Length));
        }).ToList();

        // Assert: every card was answered with exit code 0, and none has a line wider than the maximum
        Assert.NotEmpty(widths);
        Assert.All(widths, width =>
        {
            Assert.True(width.Answered, $"Card '{width.Id}' was not answered.");
            Assert.Equal(0, width.ExitCode);
            Assert.True(
                width.Width <= MaxLineWidth,
                $"Card '{width.Id}' has a line of {width.Width} characters; the maximum is {MaxLineWidth}.");
        });
    }

    /// <summary>
    ///     Test that every card printed at the terminal width of 80 columns has no prose line wider than 80
    ///     columns; lines inside fenced code blocks keep their breaks and are left to the 120-column test.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCardAtTerminalWidth_ProseFitsTerminalWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card in text format at the terminal width with a fixed version, and collect
        // the lines outside fenced code blocks that are wider than the terminal
        var results = catalog.Cards.Select(card =>
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            var shipped = HelpCommand.CreateOptions(output, error);
            var cli = HelpCli.Create(new HelpCliOptions
            {
                ToolName = shipped.ToolName,
                Version = RepresentativeVersion,
                ConfigureCatalog = shipped.ConfigureCatalog,
                CommandTemplate = shipped.CommandTemplate,
                DefaultWidth = shipped.DefaultWidth,
                Output = output,
                Error = error
            });
            var answered = cli.TryRun(
                ["help", card.Id, "--width", TerminalWidth.ToString(CultureInfo.InvariantCulture)],
                out var exitCode);
            return (card.Id, Answered: answered, ExitCode: exitCode, WideLines: FindWideProseLines(output.ToString()));
        }).ToList();

        // Assert: every card was answered and printed, and none has a prose line wider than the terminal
        Assert.NotEmpty(results);
        Assert.All(results, result =>
        {
            Assert.True(result.Answered, $"Card '{result.Id}' was not answered by the help command.");
            Assert.Equal(0, result.ExitCode);
            Assert.True(
                result.WideLines.Count == 0,
                $"Card '{result.Id}' has prose lines wider than {TerminalWidth} columns:\n"
                + string.Join("\n", result.WideLines));
        });
    }

    /// <summary>
    ///     Finds the lines of printed help text that are outside fenced code blocks and wider than the
    ///     terminal width.
    /// </summary>
    /// <param name="text">The printed help text.</param>
    /// <returns>The wide prose lines, in order.</returns>
    private static List<string> FindWideProseLines(string text)
    {
        var wideLines = new List<string>();
        var inFence = false;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            if (!inFence && line.Length > TerminalWidth)
            {
                wideLines.Add(line);
            }
        }

        return wideLines;
    }
}
