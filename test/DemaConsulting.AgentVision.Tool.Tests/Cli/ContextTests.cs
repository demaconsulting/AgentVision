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
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.False(context.Cameras);
        Assert.False(context.Snap);
        Assert.Null(context.Camera);
        Assert.Empty(context.Outputs);
        Assert.Null(context.ResultsFile);
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--version"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-v"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--help"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-h"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-?"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--silent"]);

        // Assert: verify expected behavior
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--validate"]);

        // Assert: verify expected behavior
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert: verify expected behavior
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act: execute the operation being tested
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: verify expected behavior
            // Verify log file was written
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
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
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the cameras command sets the cameras flag.
    /// </summary>
    [Fact]
    public void Context_Create_CamerasCommand_SetsCamerasTrue()
    {
        // Act: create a context from the cameras command
        using var context = Context.Create(["cameras"]);

        // Assert: the command is recorded, no action flag is set, and there is no error
        Assert.True(context.Cameras);
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the cameras command may stand among the options.
    /// </summary>
    [Fact]
    public void Context_Create_CamerasCommandAmongOptions_SetsCamerasAndOptions()
    {
        // Act: create a context with options before and after the command
        using var context = Context.Create(["--silent", "cameras", "--depth", "2"]);

        // Assert: the command and both options are recorded
        Assert.True(context.Cameras);
        Assert.True(context.Silent);
        Assert.Equal(2, context.HeadingDepth);
    }

    /// <summary>
    ///     Test creating a context with the cameras command twice throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_RepeatedCamerasCommand_ThrowsArgumentException()
    {
        // Act & Assert: the command can be given only once
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["cameras", "cameras"]));
        Assert.Contains("only once", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the snap command and all of its options.
    /// </summary>
    [Fact]
    public void Context_Create_SnapCommand_SetsSnapAndOptions()
    {
        // Act: create a context from the snap command with every option
        using var context = Context.Create(
            ["snap", "--camera", "Desk Camera", "--output", "frame.png", "--crop", "10,20,30,40", "--capture-width", "1280",
             "--capture-height", "720", "--fps", "29.97", "--warmup", "500"]);

        // Assert: the command and every option are recorded, and there is no error
        Assert.True(context.Snap);
        Assert.False(context.Cameras);
        Assert.Equal("Desk Camera", context.Camera);
        Assert.Equal("frame.png", context.Outputs[0].Path);
        Assert.Equal(new CropRectangle(10, 20, 30, 40), Options(context).Region!.Resolve(100, 100, ImageGrid.Default));
        Assert.Equal(1280, context.CaptureWidth);
        Assert.Equal(720, context.CaptureHeight);
        Assert.Equal(29.97, context.Fps);
        Assert.Equal(500, context.WarmupMilliseconds);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the snap options that were not given stay unset, so the library defaults apply.
    /// </summary>
    [Fact]
    public void Context_Create_SnapRequiredOptionsOnly_LeavesOptionalOptionsUnset()
    {
        // Act: create a context with only the required options
        using var context = Context.Create(["snap", "--camera", "0", "--output", "frame.jpg"]);

        // Assert: the optional options are not set
        Assert.True(context.Snap);
        Assert.Null(Options(context).Region);
        Assert.Null(Options(context).Scale);
        Assert.False(Options(context).ShowGrid);
        Assert.Equal(ImageGrid.Default, Options(context).Grid);
        Assert.Null(context.CaptureWidth);
        Assert.Null(context.CaptureHeight);
        Assert.Null(context.Fps);
        Assert.Null(context.WarmupMilliseconds);
    }

    /// <summary>
    ///     Test that the snap command and its options may stand among the other options in any order.
    /// </summary>
    [Fact]
    public void Context_Create_SnapOptionsAmongOtherOptions_SetsSnapAndOptions()
    {
        // Act: create a context with the command last and a general option in between
        using var context = Context.Create(
            ["--output", "frame.bmp", "--silent", "--camera", "1", "--warmup", "0", "snap"]);

        // Assert: everything is recorded, including a warm-up of zero
        Assert.True(context.Snap);
        Assert.True(context.Silent);
        Assert.Equal("1", context.Camera);
        Assert.Equal("frame.bmp", context.Outputs[0].Path);
        Assert.Equal(0, context.WarmupMilliseconds);
    }

    /// <summary>
    ///     Test that help can be asked for the snap command without giving its required options.
    /// </summary>
    [Fact]
    public void Context_Create_SnapWithHelp_DoesNotRequireOptions()
    {
        // Act: create a context that asks for the usage text
        using var context = Context.Create(["snap", "--help"]);

        // Assert: the command and the help flag are recorded and nothing is rejected
        Assert.True(context.Snap);
        Assert.True(context.Help);
        Assert.Null(context.Camera);
    }

    /// <summary>
    ///     Test that the snap command without a camera is rejected.
    /// </summary>
    [Fact]
    public void Context_Create_SnapWithoutCamera_ThrowsArgumentException()
    {
        // Act & Assert: the message names the missing option
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["snap", "--output", "frame.png"]));
        Assert.Contains("requires --camera", exception.Message);
    }

    /// <summary>
    ///     Test that the snap command without an output file is rejected.
    /// </summary>
    [Fact]
    public void Context_Create_SnapWithoutOutput_ThrowsArgumentException()
    {
        // Act & Assert: the message names the missing option
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["snap", "--camera", "0"]));
        Assert.Contains("requires --output", exception.Message);
    }

    /// <summary>
    ///     Test that every snap option without the snap command is rejected.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="value">A valid value of the option.</param>
    [Theory]
    [InlineData("--camera", "0")]
    [InlineData("--output", "frame.png")]
    [InlineData("--crop", "0,0,1,1")]
    [InlineData("--region", "0,0,1,1")]
    [InlineData("--cell", "C3")]
    [InlineData("--max-size", "640")]
    [InlineData("--scale", "0.5")]
    [InlineData("--grid-size", "4x3")]
    [InlineData("--capture-width", "640")]
    [InlineData("--capture-height", "480")]
    [InlineData("--fps", "30")]
    [InlineData("--warmup", "100")]
    public void Context_Create_SnapOptionWithoutSnap_ThrowsArgumentException(string option, string value)
    {
        // Act & Assert: the message names the option and the command it belongs to
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([option, value]));
        Assert.Contains(option, exception.Message);
        Assert.Contains("'snap'", exception.Message);
    }

    /// <summary>
    ///     Test that the snap and cameras commands cannot be combined.
    /// </summary>
    [Fact]
    public void Context_Create_SnapAndCameras_ThrowsArgumentException()
    {
        // Act & Assert: only one command is allowed
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["cameras", "snap", "--camera", "0", "--output", "frame.png"]));
        Assert.Contains("Only one command", exception.Message);
    }

    /// <summary>
    ///     Test that the snap command can be given only once.
    /// </summary>
    [Fact]
    public void Context_Create_RepeatedSnapCommand_ThrowsArgumentException()
    {
        // Act & Assert: the command can be given only once
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["snap", "snap"]));
        Assert.Contains("only once", exception.Message);
    }

    /// <summary>
    ///     Test that the region, scale, and grid options are all recorded in the output options, and that the region
    ///     and the scale resolve to what the values say.
    /// </summary>
    [Fact]
    public void Context_Create_SnapOutputOptions_RecordsRegionScaleAndGrid()
    {
        // Act: create a context with a cell range, a maximum size, and a grid of another size
        using var cells = Context.Create(
            ["snap", "--camera", "0", "--output", "f.png", "--cell", "c3:b2", "--max-size", "640", "--grid", "--grid-size", "4x3"]);
        using var fractions = Context.Create(
            ["snap", "--camera", "0", "--output", "f.png", "--region", "0.25,0.5,0.5,0.5", "--scale", "0.5"]);

        // Assert: the cells are normalized and resolved with the chosen grid, and the scale limits the long side
        Assert.Equal(new CropRectangle(1, 1, 2, 2), Options(cells).Region!.Resolve(4, 3, Options(cells).Grid));
        Assert.Equal((640, 360), Options(cells).Scale!.Resolve(1920, 1080));
        Assert.True(Options(cells).ShowGrid);
        Assert.Equal(new ImageGrid(4, 3), Options(cells).Grid);

        // Assert: the fractions and the factor are read with the invariant culture and resolve to pixels
        Assert.Equal(new CropRectangle(480, 540, 960, 540), Options(fractions).Region!.Resolve(1920, 1080, ImageGrid.Default));
        Assert.Equal((960, 540), Options(fractions).Scale!.Resolve(1920, 1080));
        Assert.False(Options(fractions).ShowGrid);
    }

    /// <summary>
    ///     Test that a grid size is accepted with a cell, which needs it to name the cells, without drawing the grid.
    /// </summary>
    [Fact]
    public void Context_Create_SnapGridSizeWithCell_IsAcceptedAndGridNotShown()
    {
        // Act: create a context with a cell and a grid size but no --grid
        using var context = Context.Create(
            ["snap", "--camera", "0", "--output", "f.png", "--cell", "B2", "--grid-size", "4x3"]);

        // Assert: the grid names the cell, and it is not drawn
        Assert.Equal(new ImageGrid(4, 3), Options(context).Grid);
        Assert.False(Options(context).ShowGrid);
        Assert.Equal(new CropRectangle(4, 4, 4, 4), Options(context).Region!.Resolve(16, 12, Options(context).Grid));
    }

    /// <summary>
    ///     Test that two ways to name the region, or two ways to scale, are rejected whichever order they are given in,
    ///     with a message that names both options.
    /// </summary>
    /// <param name="first">The first option and its value.</param>
    /// <param name="second">The second option and its value.</param>
    /// <param name="expected">The expected message start.</param>
    [Theory]
    [InlineData("--crop 0,0,1,1", "--region 0,0,1,1", "--crop and --region cannot be used together")]
    [InlineData("--region 0,0,1,1", "--crop 0,0,1,1", "--crop and --region cannot be used together")]
    [InlineData("--crop 0,0,1,1", "--cell C3", "--crop and --cell cannot be used together")]
    [InlineData("--cell C3", "--crop 0,0,1,1", "--crop and --cell cannot be used together")]
    [InlineData("--region 0,0,1,1", "--cell C3", "--region and --cell cannot be used together")]
    [InlineData("--cell C3", "--region 0,0,1,1", "--region and --cell cannot be used together")]
    [InlineData("--max-size 640", "--scale 0.5", "--max-size and --scale cannot be used together")]
    [InlineData("--scale 0.5", "--max-size 640", "--max-size and --scale cannot be used together")]
    public void Context_Create_SnapExclusiveOptions_ThrowsArgumentException(string first, string second, string expected)
    {
        // Arrange: a snap command with the two options
        var arguments = new[] { "snap", "--camera", "0", "--output", "f.png" }
            .Concat(first.Split(' '))
            .Concat(second.Split(' '))
            .ToArray();

        // Act & Assert: the message names both options
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments));
        Assert.Contains(expected, exception.Message);
    }

    /// <summary>
    ///     Test that a grid size without a grid or a cell is rejected, because it would have no effect.
    /// </summary>
    [Fact]
    public void Context_Create_SnapGridSizeWithoutGridOrCell_ThrowsArgumentException()
    {
        // Act & Assert: the message names what is missing
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--grid-size", "4x3"]));
        Assert.Contains("--grid-size requires --grid or --cell", exception.Message);
    }

    /// <summary>
    ///     Test that the grid flag without the snap command is rejected.
    /// </summary>
    [Fact]
    public void Context_Create_GridWithoutSnap_ThrowsArgumentException()
    {
        // Act & Assert: the flag belongs to the snap command, also for a command that does not accept it
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["open", "--camera", "0", "--grid"]));
        Assert.Contains("--grid", exception.Message);
        Assert.Contains("'snap'", exception.Message);
    }

    /// <summary>
    ///     Test that a region in fractions that is not four valid numbers inside the frame is rejected.
    /// </summary>
    /// <param name="region">The region value.</param>
    [Theory]
    [InlineData("0,0,1")]
    [InlineData("0,0,1,1,1")]
    [InlineData("a,b,c,d")]
    [InlineData("0.5,0,0.75,1")]
    [InlineData("0,0.5,1,0.75")]
    [InlineData("-0.1,0,0.5,0.5")]
    [InlineData("1,0,0.5,0.5")]
    [InlineData("0,0,0,0.5")]
    [InlineData("0,0,0.5,1.5")]
    [InlineData("NaN,0,0.5,0.5")]
    [InlineData("0,0,Infinity,0.5")]
    [InlineData("")]
    public void Context_Create_SnapRegionInvalid_ThrowsArgumentException(string region)
    {
        // Act & Assert: the message names the option and the expected form
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--region", region]));
        Assert.Contains("--region requires four numbers x,y,width,height as fractions", exception.Message);
    }

    /// <summary>
    ///     Test that a cell that is not a column letter and a row number, or two of them around a colon, is rejected.
    /// </summary>
    /// <param name="cell">The cell value.</param>
    [Theory]
    [InlineData("3C")]
    [InlineData("A0")]
    [InlineData("AA1")]
    [InlineData("A27")]
    [InlineData("C3:")]
    [InlineData("C3:D4:E5")]
    [InlineData("C03")]
    [InlineData("")]
    public void Context_Create_SnapCellInvalid_ThrowsArgumentException(string cell)
    {
        // Act & Assert: the message names the option and the expected form
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--cell", cell]));
        Assert.Contains("--cell requires one cell such as C3", exception.Message);
        Assert.Contains($"but got '{cell}'", exception.Message);
    }

    /// <summary>
    ///     Test that a maximum size that is not an integer from 1 to 8192 is rejected.
    /// </summary>
    /// <param name="value">An invalid value.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("8193")]
    [InlineData("big")]
    [InlineData("1.5")]
    public void Context_Create_SnapMaxSizeInvalid_ThrowsArgumentException(string value)
    {
        // Act & Assert: the message names the option and the range
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--max-size", value]));
        Assert.Contains("--max-size requires an integer between 1 and 8192", exception.Message);
    }

    /// <summary>
    ///     Test that a scale factor that is not a number above 0 and at most 1 is rejected.
    /// </summary>
    /// <param name="value">An invalid value.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-0.5")]
    [InlineData("1.5")]
    [InlineData("2")]
    [InlineData("half")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("")]
    public void Context_Create_SnapScaleInvalid_ThrowsArgumentException(string value)
    {
        // Act & Assert: the message names the option and says that a picture is never enlarged
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--scale", value]));
        Assert.Contains("--scale requires a number above 0 and at most 1", exception.Message);
    }

    /// <summary>
    ///     Test that a grid size that is not columns and rows from 1 to 26 is rejected.
    /// </summary>
    /// <param name="value">An invalid value.</param>
    [Theory]
    [InlineData("8")]
    [InlineData("0x6")]
    [InlineData("8x0")]
    [InlineData("27x6")]
    [InlineData("8x27")]
    [InlineData("axb")]
    [InlineData("8x6x2")]
    [InlineData("-8x6")]
    [InlineData("")]
    public void Context_Create_SnapGridSizeInvalid_ThrowsArgumentException(string value)
    {
        // Act & Assert: the message names the option and the form
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", "--grid", "--grid-size", value]));
        Assert.Contains("--grid-size requires columns and rows as CxR", exception.Message);
    }

    /// <summary>
    ///     Test that fractions and the scale factor are read with the invariant culture, so a dot is the decimal
    ///     separator everywhere.
    /// </summary>
    [Fact]
    public void Context_Create_SnapRegionAndScaleWithDecimalPoint_UsesInvariantCulture()
    {
        // Arrange: a culture whose decimal separator is a comma
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            // Act: create a context with fractional values
            using var context = Context.Create(
                ["snap", "--camera", "0", "--output", "f.png", "--region", "0.25,0.5,0.5,0.5", "--scale", "0.5"]);

            // Assert: the values mean a quarter, a half, and a half
            Assert.Equal(new CropRectangle(25, 50, 50, 50), Options(context).Region!.Resolve(100, 100, ImageGrid.Default));
            Assert.Equal((50, 50), Options(context).Scale!.Resolve(100, 100));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Test that a crop that is not four valid integers is rejected.
    /// </summary>
    /// <param name="crop">The crop value.</param>
    [Theory]
    [InlineData("1,2,3")]
    [InlineData("1,2,3,4,5")]
    [InlineData("a,b,c,d")]
    [InlineData("1,2,3,x")]
    [InlineData("1.5,2,3,4")]
    [InlineData("-1,0,10,10")]
    [InlineData("0,-1,10,10")]
    [InlineData("0,0,0,10")]
    [InlineData("0,0,10,0")]
    [InlineData("0,0,-5,10")]
    [InlineData("")]
    public void Context_Create_SnapCropInvalid_ThrowsArgumentException(string crop)
    {
        // Act & Assert: the message names the option and the expected form
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "frame.png", "--crop", crop]));
        Assert.Contains("--crop requires four integers x,y,width,height", exception.Message);
    }

    /// <summary>
    ///     Test that a crop or region that arrives as a single number, as PowerShell delivers an unquoted comma
    ///     list, gets the hint to quote the value.
    /// </summary>
    /// <param name="option">The region option.</param>
    /// <param name="value">The single number.</param>
    [Theory]
    [InlineData("--crop", "100")]
    [InlineData("--region", "0.25")]
    public void Context_Create_CropAndRegionWithSingleNumber_HintsToQuoteTheValue(string option, string value)
    {
        // Act: give the option one number
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", option, value]));

        // Assert: the usual message names the form, and the hint says to quote the value
        Assert.Contains($"but got '{value}'", exception.Message);
        Assert.Contains("Quote the value", exception.Message);
        Assert.Contains($"{option} \"x,y,w,h\"", exception.Message);
    }

    /// <summary>
    ///     Test that a crop or region that is not a single number does not get the hint to quote the value.
    /// </summary>
    /// <param name="option">The region option.</param>
    /// <param name="value">A wrong value that is not a single number.</param>
    [Theory]
    [InlineData("--crop", "1,2,3")]
    [InlineData("--crop", "a,b,c,d")]
    [InlineData("--region", "0,0,2,2")]
    public void Context_Create_CropAndRegionWithOtherError_GivesNoQuoteHint(string option, string value)
    {
        // Act: give the option four wrong parts
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "f.png", option, value]));

        // Assert: no hint, because quoting is not the problem
        Assert.DoesNotContain("Quote the value", exception.Message);
    }

    /// <summary>
    ///     Test that sizes and the warm-up that are not integers in range are rejected.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="value">An invalid value.</param>
    [Theory]
    [InlineData("--capture-width", "0")]
    [InlineData("--capture-width", "-5")]
    [InlineData("--capture-width", "wide")]
    [InlineData("--capture-height", "0")]
    [InlineData("--capture-height", "1.5")]
    [InlineData("--warmup", "-1")]
    [InlineData("--warmup", "60001")]
    [InlineData("--warmup", "soon")]
    public void Context_Create_SnapIntegerOptionInvalid_ThrowsArgumentException(string option, string value)
    {
        // Act & Assert: the message names the option
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "frame.png", option, value]));
        Assert.Contains($"{option} requires an integer between", exception.Message);
    }

    /// <summary>
    ///     Test that a frame rate that is not a number above zero is rejected.
    /// </summary>
    /// <param name="value">An invalid value.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-30")]
    [InlineData("fast")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("")]
    public void Context_Create_SnapFpsInvalid_ThrowsArgumentException(string value)
    {
        // Act & Assert: the message names the option
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "frame.png", "--fps", value]));
        Assert.Contains("--fps requires a number above 0", exception.Message);
    }

    /// <summary>
    ///     Test that every snap option without its value is rejected.
    /// </summary>
    /// <param name="option">The option.</param>
    [Theory]
    [InlineData("--camera")]
    [InlineData("--output")]
    [InlineData("--crop")]
    [InlineData("--region")]
    [InlineData("--cell")]
    [InlineData("--max-size")]
    [InlineData("--scale")]
    [InlineData("--grid-size")]
    [InlineData("--capture-width")]
    [InlineData("--capture-height")]
    [InlineData("--fps")]
    [InlineData("--warmup")]
    public void Context_Create_SnapOptionWithoutValue_ThrowsArgumentException(string option)
    {
        // Act & Assert: the option is the last argument, so its value is missing
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["snap", option]));
        Assert.Contains($"{option} requires", exception.Message);
    }

    /// <summary>
    ///     Test that an option followed by another option is a missing value, not a value that looks like an option.
    /// </summary>
    /// <param name="option">The option that takes a value.</param>
    /// <param name="next">The token that follows it.</param>
    [Theory]
    [InlineData("--camera", "--output")]
    [InlineData("--output", "--grid")]
    [InlineData("--crop", "--grid")]
    [InlineData("--region", "--grid")]
    [InlineData("--cell", "--grid")]
    [InlineData("--max-size", "--grid")]
    [InlineData("--scale", "--grid")]
    [InlineData("--grid-size", "--grid")]
    [InlineData("--capture-width", "--fps")]
    [InlineData("--capture-height", "--fps")]
    [InlineData("--fps", "--warmup")]
    [InlineData("--warmup", "--fps")]
    [InlineData("--log", "--silent")]
    [InlineData("--results", "--validate")]
    [InlineData("--result", "--validate")]
    [InlineData("--depth", "--validate")]
    [InlineData("--camera", "-h")]
    [InlineData("--output", "-?")]
    [InlineData("--log", "-v")]
    public void Context_Create_OptionFollowedByOption_ThrowsArgumentExceptionNamingTheOption(string option, string next)
    {
        // Act & Assert: the next token is an option, so the value of the first option is missing
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["snap", option, next, "f.png"]));
        Assert.Contains($"{option} requires", exception.Message);
    }

    /// <summary>
    ///     Test that a value that merely contains or starts with a single dash is still a value.
    /// </summary>
    [Fact]
    public void Context_Create_ValueWithSingleDash_IsAccepted()
    {
        // Act: a camera name and an output file that start with a single dash
        using var context = Context.Create(["snap", "--camera", "-Cam", "--output", "-f.png"]);

        // Assert: both are taken as values
        Assert.Equal("-Cam", context.Camera);
        Assert.Equal("-f.png", context.Outputs[0].Path);
    }

    /// <summary>
    ///     Test that the frame rate is read with the invariant culture, so a dot is the decimal separator everywhere.
    /// </summary>
    [Fact]
    public void Context_Create_SnapFpsWithDecimalPoint_UsesInvariantCulture()
    {
        // Arrange: a culture whose decimal separator is a comma
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            // Act: create a context with a fractional frame rate
            using var context = Context.Create(["snap", "--camera", "0", "--output", "f.png", "--fps", "7.5"]);

            // Assert: the value is 7.5
            Assert.Equal(7.5, context.Fps);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Test creating a context with an unknown command throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownCommand_ThrowsArgumentException()
    {
        // Act & Assert: a word that is not a known command is an unsupported argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["list"]));
        Assert.Contains("Unsupported argument 'list'", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias flag (legacy alias for --results).
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act: execute the operation using the legacy --result alias
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert: verify --result sets ResultsFile identically to --results
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the depth flag.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--depth", "3"]);

        // Assert: verify expected behavior
        Assert.Equal(3, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with no depth flag returns default heading depth of 1.
    /// </summary>
    [Fact]
    public void Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify default depth is 1
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-integer value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and zero value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and value exceeding maximum throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "7"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert - log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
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
    ///     Test that WriteWarning writes a "Warning:" line to stderr and leaves the exit code at zero.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_NotSilent_WritesWarningLineToStderrAndKeepsExitCode()
    {
        // Arrange: capture stderr and stdout
        var originalError = Console.Error;
        var originalOut = Console.Out;
        try
        {
            using var errWriter = new StringWriter();
            using var outWriter = new StringWriter();
            Console.SetError(errWriter);
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: write a warning
            context.WriteWarning("Something was ignored.");

            // Assert: the line is on stderr only, with its prefix, and nothing counts as an error
            Assert.Equal("Warning: Something was ignored." + Environment.NewLine, errWriter.ToString());
            Assert.Equal(string.Empty, outWriter.ToString());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that WriteWarning is suppressed on the console by --silent but still reaches the log file, with the
    ///     exit code at zero.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_SilentWithLog_SuppressesConsoleButLogsWarning()
    {
        // Arrange: stderr is captured and a log file is named
        var originalError = Console.Error;
        var logFile = Path.GetTempFileName();
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: write a warning in silent mode
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteWarning("Something was ignored.");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: nothing on stderr, the line in the log
            Assert.Equal(string.Empty, errWriter.ToString());
            Assert.Contains("Warning: Something was ignored.", File.ReadAllText(logFile));
        }
        finally
        {
            Console.SetError(originalError);
            File.Delete(logFile);
        }
    }

    /// <summary>
    ///     Test that the capture options of the previous release, --width and --height, are no longer arguments.
    /// </summary>
    /// <param name="option">The removed option.</param>
    [Theory]
    [InlineData("--width")]
    [InlineData("--height")]
    public void Context_Create_RemovedWidthAndHeightOptions_AreUnsupportedArguments(string option)
    {
        // Act & Assert: the old names are rejected like any unknown argument
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "frame.png", option, "640"]));
        Assert.Contains($"Unsupported argument '{option}'", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file (directory or invalid characters)
        // Use a directory path so it cannot be opened as a file
        var invalidLogPath = Path.GetTempPath(); // temp directory itself, not a file

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
    }

    /// <summary>
    ///     Test that --log into a folder that does not exist creates the folder and writes the log.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesFolderAndWritesLog()
    {
        // Arrange: a log file two folders below a temporary folder that does not exist
        var root = Path.Combine(Path.GetTempPath(), $"context_log_{Guid.NewGuid()}");
        var logFile = Path.Combine(root, "logs", "run.log");
        try
        {
            // Act: create the context and write one line
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Logged line");
            }

            // Assert: the folder was created and the log holds the line
            Assert.Contains("Logged line", File.ReadAllText(logFile));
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
    ///     Test that --log whose folder is an existing file throws InvalidOperationException that names the log file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderIsFile_ThrowsInvalidOperationException()
    {
        // Arrange: an existing file used as the folder of the log file
        var blocker = Path.GetTempFileName();
        try
        {
            // Act: create a context that logs below the file
            var exception = Assert.Throws<InvalidOperationException>(
                () => Context.Create(["--log", Path.Combine(blocker, "run.log")]));

            // Assert: the message says that the log file could not be opened
            Assert.StartsWith("Failed to open log file", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    /// <summary>
    ///     Test that argument errors carry no parameter name, so the printed message does not end in
    ///     <c>(Parameter 'args')</c>.
    /// </summary>
    /// <param name="arguments">The invalid arguments, separated by spaces.</param>
    [Theory]
    [InlineData("--unknown")]
    [InlineData("--depth")]
    [InlineData("--depth 9")]
    [InlineData("snap --camera 0 --output f.png --scale 2")]
    public void Context_Create_InvalidArguments_MessageHasNoParameterSuffix(string arguments)
    {
        // Act: parse the invalid arguments
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));

        // Assert: the exception has no parameter name and the message no parameter suffix
        Assert.Null(exception.ParamName);
        Assert.DoesNotContain("(Parameter", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that each daemon command is recorded, and only that command.
    /// </summary>
    /// <param name="command">The command word.</param>
    /// <param name="argumentsAfter">Further arguments that the command needs.</param>
    [Theory]
    [InlineData("start")]
    [InlineData("stop")]
    [InlineData("status")]
    [InlineData("open", "--camera", "0")]
    [InlineData("close", "--all")]
    public void Context_Create_DaemonCommand_SetsOnlyThatCommand(string command, params string[] argumentsAfter)
    {
        // Act: create a context from the command
        using var context = Context.Create([command, .. argumentsAfter]);

        // Assert: exactly the one command is recorded, no action flag is set, and there is no error
        var flags = new Dictionary<string, bool>
        {
            ["start"] = context.Start,
            ["stop"] = context.Stop,
            ["status"] = context.Status,
            ["open"] = context.Open,
            ["close"] = context.Close
        };
        Assert.Equal([command], flags.Where(flag => flag.Value).Select(flag => flag.Key));
        Assert.False(context.Cameras);
        Assert.False(context.Snap);
        Assert.False(context.DaemonHost);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the open command takes the camera and the format options.
    /// </summary>
    [Fact]
    public void Context_Create_OpenCommand_SetsCameraAndFormatOptions()
    {
        // Act: create a context from the open command with every option that it accepts
        using var context = Context.Create(
            ["open", "--camera", "Desk Camera", "--capture-width", "640", "--capture-height", "480", "--fps", "15", "--warmup", "0"]);

        // Assert: the command and every option are recorded
        Assert.True(context.Open);
        Assert.Equal("Desk Camera", context.Camera);
        Assert.Equal(640, context.CaptureWidth);
        Assert.Equal(480, context.CaptureHeight);
        Assert.Equal(15, context.Fps);
        Assert.Equal(0, context.WarmupMilliseconds);
    }

    /// <summary>
    ///     Test that the close command takes either a camera or all.
    /// </summary>
    [Fact]
    public void Context_Create_CloseCommand_AcceptsCameraOrAll()
    {
        // Act: create a context for each form
        using var one = Context.Create(["close", "--camera", "1"]);
        using var all = Context.Create(["--all", "close"]);

        // Assert: the camera form has the camera and not all, and the all form the reverse
        Assert.True(one.Close);
        Assert.Equal("1", one.Camera);
        Assert.False(one.All);
        Assert.True(all.Close);
        Assert.True(all.All);
        Assert.Null(all.Camera);
    }

    /// <summary>
    ///     Test that help can be asked for the commands that need options, without giving them.
    /// </summary>
    /// <param name="command">The command word.</param>
    [Theory]
    [InlineData("open")]
    [InlineData("close")]
    public void Context_Create_CommandWithHelp_DoesNotRequireOptions(string command)
    {
        // Act: create a context that asks for the usage text
        using var context = Context.Create([command, "--help"]);

        // Assert: the help flag is recorded and nothing is rejected
        Assert.True(context.Help);
    }

    /// <summary>
    ///     Test that the commands that need an option are rejected without it.
    /// </summary>
    /// <param name="arguments">The arguments, separated by a space.</param>
    /// <param name="expected">What the message must contain.</param>
    [Theory]
    [InlineData("open", "The 'open' command requires --camera")]
    [InlineData("open --capture-width 640", "The 'open' command requires --camera")]
    [InlineData("close", "requires --camera <index|id|name> or --all")]
    [InlineData("close --camera 0 --all", "either --camera <index|id|name> or --all, not both")]
    public void Context_Create_DaemonCommandWithoutRequiredOption_ThrowsArgumentException(string arguments, string expected)
    {
        // Act & Assert: the message names what is missing or what clashes
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
        Assert.Contains(expected, exception.Message);
    }

    /// <summary>
    ///     Test that an option is rejected with a command that does not accept it, and that the message names the
    ///     commands that do.
    /// </summary>
    /// <param name="arguments">The arguments, separated by a space.</param>
    /// <param name="expected">What the message must contain.</param>
    [Theory]
    [InlineData("start --output frame.png", "--output can be used only with the 'snap' command")]
    [InlineData("status --camera 0", "--camera can be used only with the 'snap', 'open', or 'close' command")]
    [InlineData("stop --capture-width 640", "--capture-width can be used only with the 'snap' or 'open' command")]
    [InlineData("close --camera 0 --capture-height 480", "--capture-height can be used only with the 'snap' or 'open' command")]
    [InlineData("open --camera 0 --output frame.png", "--output can be used only with the 'snap' command")]
    [InlineData("open --camera 0 --crop 0,0,1,1", "--crop can be used only with the 'snap' command")]
    [InlineData("close --camera 0 --warmup 5", "--warmup can be used only with the 'snap' or 'open' command")]
    [InlineData("cameras --all", "--all can be used only with the 'close' command")]
    [InlineData("snap --camera 0 --output f.png --all", "--all can be used only with the 'close' command")]
    [InlineData("--all", "--all can be used only with the 'close' command")]
    public void Context_Create_OptionWithWrongCommand_ThrowsArgumentExceptionNamingAcceptingCommands(
        string arguments,
        string expected)
    {
        // Act & Assert: the message names the option and the commands that accept it
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
        Assert.Contains(expected, exception.Message);
    }

    /// <summary>
    ///     Test that <c>--all-backends</c> is rejected without the <c>cameras</c> command and with every other command,
    ///     and that the cameras command accepts it.
    /// </summary>
    [Fact]
    public void Context_Create_AllBackendsWithoutCamerasCommand_ThrowsArgumentException()
    {
        // Arrange: the commands that do not list cameras, and the option alone

        // Act & Assert: every one of them rejects the option and names the command that accepts it
        foreach (var arguments in new[] { "--all-backends", "status --all-backends", "snap --camera 0 --output f.png --all-backends" })
        {
            var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
            Assert.Contains("--all-backends can be used only with the 'cameras' command", exception.Message);
        }

        // Act: the cameras command with the option
        using var context = Context.Create(["cameras", "--all-backends"]);

        // Assert: the option is recorded, and it is off by default
        Assert.True(context.AllBackends);
        using var plain = Context.Create(["cameras"]);
        Assert.False(plain.AllBackends);
    }

    /// <summary>
    ///     Test that two different commands are rejected, and that the message does not depend on their order.
    /// </summary>
    /// <param name="first">The first command word.</param>
    /// <param name="second">The second command word.</param>
    [Theory]
    [InlineData("start", "stop")]
    [InlineData("stop", "start")]
    [InlineData("status", "cameras")]
    [InlineData("start", "snap")]
    public void Context_Create_TwoDifferentCommands_ThrowsArgumentException(string first, string second)
    {
        // Act & Assert: only one command is allowed
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([first, second]));
        Assert.Contains("Only one command can be given", exception.Message);
        Assert.Contains($"'{first}'", exception.Message);
        Assert.Contains($"'{second}'", exception.Message);
    }

    /// <summary>
    ///     Test that a daemon command can be given only once.
    /// </summary>
    /// <param name="command">The command word.</param>
    [Theory]
    [InlineData("start")]
    [InlineData("stop")]
    [InlineData("status")]
    [InlineData("open")]
    [InlineData("close")]
    public void Context_Create_RepeatedDaemonCommand_ThrowsArgumentException(string command)
    {
        // Act & Assert: the command can be given only once
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([command, command]));
        Assert.Contains($"The '{command}' command can be given only once", exception.Message);
    }

    /// <summary>
    ///     Test that the hidden daemon argument is recorded and stands alone.
    /// </summary>
    [Fact]
    public void Context_Create_HiddenDaemonArgument_SetsDaemonHost()
    {
        // Act: create a context from the hidden argument, with a general option
        using var context = Context.Create(["--daemon", "--silent"]);

        // Assert: the context is the daemon host and no command is set
        Assert.True(context.DaemonHost);
        Assert.False(context.Start);
        Assert.False(context.Snap);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the hidden daemon argument cannot be combined with a command or a command option.
    /// </summary>
    /// <param name="arguments">The arguments, separated by a space.</param>
    [Theory]
    [InlineData("--daemon start")]
    [InlineData("--daemon snap --camera 0 --output f.png")]
    [InlineData("--daemon --camera 0")]
    [InlineData("status --daemon")]
    public void Context_Create_DaemonArgumentWithCommand_ThrowsArgumentException(string arguments)
    {
        // Act & Assert: the daemon host stands alone
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
        Assert.Contains("'--daemon' argument cannot be combined", exception.Message);
    }

    /// <summary>
    ///     Test that the options after an <c>--output</c> belong to that output only.
    /// </summary>
    [Fact]
    public void Context_Create_SeveralOutputs_OptionsBelongToTheOutputBeforeThem()
    {
        // Act: an overview with a scale and a grid, then a detail with a cell, then a plain output
        using var context = Context.Create(
            ["snap", "--camera", "1", "--output", "o.png", "--max-size", "640", "--grid", "--output", "d.png", "--cell", "A3:C5", "--output", "p.png"]);

        // Assert: three outputs in order, each with only its own options
        Assert.Equal(["o.png", "d.png", "p.png"], context.Outputs.Select(output => output.Path));
        var overview = context.Outputs[0].Options!;
        var detail = context.Outputs[1].Options!;
        var plain = context.Outputs[2].Options!;
        Assert.NotNull(overview.Scale);
        Assert.True(overview.ShowGrid);
        Assert.Null(overview.Region);
        Assert.Null(detail.Scale);
        Assert.False(detail.ShowGrid);
        Assert.Equal(new CropRectangle(0, 120, 240, 180), detail.Region!.Resolve(640, 360, detail.Grid));
        Assert.Null(plain.Region);
        Assert.Null(plain.Scale);
        Assert.False(plain.ShowGrid);
    }

    /// <summary>
    ///     Test that a picture option before the first output is rejected, and that the camera and capture options may
    ///     stand anywhere, among the outputs too.
    /// </summary>
    [Fact]
    public void Context_Create_OptionBeforeFirstOutput_ThrowsAndGlobalOptionsMayStandAnywhere()
    {
        // Act: a cell before the first output, and global options between and after the outputs
        var exception = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--cell", "C3", "--output", "f.png"]));
        using var context = Context.Create(["snap", "--output", "a.png", "--camera", "0", "--output", "b.png", "--warmup", "0", "--fps", "30"]);

        // Assert: the error says where the option belongs, and the global options are read as global
        Assert.Contains("--cell must come after the --output it applies to", exception.Message);
        Assert.Equal("0", context.Camera);
        Assert.Equal(0, context.WarmupMilliseconds);
        Assert.Equal(2, context.Outputs.Count);
    }

    /// <summary>
    ///     Test that a camera or capture option can be given only once, because it applies to the whole snap.
    /// </summary>
    /// <param name="arguments">The arguments, separated by a space.</param>
    [Theory]
    [InlineData("snap --camera 0 --output a.png --camera 1")]
    [InlineData("snap --camera 0 --output a.png --capture-width 640 --output b.png --capture-width 320")]
    [InlineData("snap --camera 0 --output a.png --fps 30 --fps 15")]
    [InlineData("snap --camera 0 --output a.png --warmup 1 --warmup 2")]
    public void Context_Create_RepeatedGlobalOption_ThrowsOnlyOnce(string arguments)
    {
        // Act & Assert: the message names the option and says that it applies to the whole snap
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
        Assert.Contains("can be given only once", exception.Message);
        Assert.Contains("the whole snap", exception.Message);
    }

    /// <summary>
    ///     Test that <c>--json</c> given twice is rejected like the other options that can be given only once, for a
    ///     command that accepts it.
    /// </summary>
    /// <param name="arguments">The arguments, separated by a space.</param>
    [Theory]
    [InlineData("cameras --json --json")]
    [InlineData("snap --json --camera 0 --output a.png --json")]
    [InlineData("status --json --json")]
    public void Context_Create_RepeatedJson_ThrowsOnlyOnce(string arguments)
    {
        // Act & Assert: the message names the option and says it can be given only once
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments.Split(' ')));
        Assert.Contains("--json can be given only once", exception.Message);
    }

    /// <summary>
    ///     Test that <c>--formats</c> is accepted for the cameras command only.
    /// </summary>
    [Fact]
    public void Context_Create_FormatsOption_AcceptedForCamerasOnly()
    {
        // Act: parse the option with the command that takes it, and with one that does not
        using var cameras = Context.Create(["cameras", "--formats"]);
        var other = Assert.Throws<ArgumentException>(() => Context.Create(["status", "--formats"]));

        // Assert: the cameras command has the option, the other command names the command that accepts it
        Assert.True(cameras.Formats);
        Assert.Contains("--formats", other.Message);
        Assert.Contains("'cameras'", other.Message);
    }

    /// <summary>
    ///     Test that two outputs with one file name, too many outputs, and exclusive options of one output are
    ///     rejected, naming the output.
    /// </summary>
    [Fact]
    public void Context_Create_BadOutputs_AreRejectedWithTheOutputNamed()
    {
        // Act: the same file twice, 17 outputs, and a crop with a cell in the second output
        var same = Assert.Throws<ArgumentException>(() => Context.Create(["snap", "--camera", "0", "--output", "a.png", "--output", "a.png"]));
        var many = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", .. Enumerable.Range(0, 17).SelectMany(index => new[] { "--output", $"f{index}.png" })]));
        var exclusive = Assert.Throws<ArgumentException>(
            () => Context.Create(["snap", "--camera", "0", "--output", "a.png", "--output", "b.png", "--crop", "0,0,1,1", "--cell", "C3"]));

        // Assert: each message says what is wrong
        Assert.Contains("'a.png' is given more than once", same.Message);
        Assert.Contains("At most 16 --output files", many.Message);
        Assert.StartsWith("output 2 (b.png): --crop and --cell cannot be used together", exclusive.Message);
    }

    /// <summary>
    ///     Test that a region or a grid is refused with the camera <c>all</c>, and that a scale is not.
    /// </summary>
    /// <param name="option">The option that is refused.</param>
    [Theory]
    [InlineData("--crop 0,0,1,1")]
    [InlineData("--region 0,0,1,1")]
    [InlineData("--cell C3")]
    [InlineData("--grid")]
    public void Context_Create_AllCamerasWithRegionOrGrid_ThrowsAndScaleIsAllowed(string option)
    {
        // Act: the option with all cameras, and a scale with all cameras
        string[] arguments = ["snap", "--camera", "all", "--output", "room.png", .. option.Split(' ')];
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(arguments));
        using var scaled = Context.Create(["snap", "--camera", "all", "--output", "room.png", "--max-size", "1280", "--output", "small.png", "--scale", "0.5"]);

        // Assert: the message says why, and the scales are recorded
        Assert.Contains($"{option.Split(' ')[0]} cannot be used with --camera all", exception.Message);
        Assert.NotNull(scaled.Outputs[0].Options!.Scale);
        Assert.NotNull(scaled.Outputs[1].Options!.Scale);
    }

    /// <summary>
    ///     Test that <c>--json</c> is accepted by every command and is rejected without one.
    /// </summary>
    [Fact]
    public void Context_Create_Json_AcceptedWithCommandsAndRejectedWithout()
    {
        // Act: every command with --json, and --json alone
        foreach (var command in new[] { "cameras", "status", "start", "stop" })
        {
            using var context = Context.Create([command, "--json"]);
            Assert.True(context.Json);
            Assert.Equal(command, context.CommandName);
        }

        using var close = Context.Create(["close", "--all", "--json"]);
        var alone = Assert.Throws<ArgumentException>(() => Context.Create(["--json"]));

        // Assert: the flag is recorded, and alone it names the commands that take it
        Assert.True(close.Json);
        Assert.Contains("--json can be used only with the 'cameras'", alone.Message);
    }

    /// <summary>
    ///     Gets the options of the first output of a context.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>The options.</returns>
    private static ImageOutputOptions Options(Context context) => context.Outputs[0].Options!;
}


