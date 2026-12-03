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

using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.SelfTest;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Unit tests for the Validation class.
/// </summary>
[Collection("Sequential")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: setup test conditions
        // No setup required — null is the input under test.

        // Act & Assert: invoke Run with null context and verify ArgumentNullException is thrown
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run prints a summary containing total, passed, and failed counts.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PrintsSummary()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation with silent context and log file
                Validation.Run(context);
            }

            // Assert: verify summary lines are written to log file
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Total Tests:", logContent);
            Assert.Contains("Passed:", logContent);
            Assert.Contains("Failed:", logContent);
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
    ///     Test that Run exits with code zero when all self-validation tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_ExitCodeIsZero()
    {
        // Arrange: create silent context for validation run
        using var context = Context.Create(["--silent"]);

        // Act: run validation with silent context
        Validation.Run(context);

        // Assert: verify exit code is zero indicating successful validation
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run writes a valid TRX file when the results path ends with .trx.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange: setup TRX file path for test results output
        var trxFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with TRX results output
            Validation.Run(context);

            // Assert: verify TRX file is created with expected content
            Assert.True(File.Exists(trxFile));
            var content = File.ReadAllText(trxFile);
            Assert.Contains("<TestRun", content);
        }
        finally
        {
            if (File.Exists(trxFile))
            {
                File.Delete(trxFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes a valid JUnit XML file when the results path ends with .xml.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange: setup XML file path for JUnit results output
        var xmlFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.xml");
        try
        {
            using var context = Context.Create(["--silent", "--results", xmlFile]);

            // Act: run validation with XML results output  
            Validation.Run(context);

            // Assert: verify XML file is created with JUnit format content
            Assert.True(File.Exists(xmlFile));
            var content = File.ReadAllText(xmlFile);
            Assert.Contains("<testsuites", content);
        }
        finally
        {
            if (File.Exists(xmlFile))
            {
                File.Delete(xmlFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run includes the cameras listing test and that it passes without any camera.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_IncludesCamerasTest()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation with silent context and log file
                Validation.Run(context);

                // Assert context state while still valid: the cameras test did not fail the run
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: the cameras test is listed as passed, with or without a camera on the machine
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("AgentVisionTool_CamerasList - Passed", logContent);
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
    ///     Test that Run does not write a results file when the extension is unsupported.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile()
    {
        // Arrange: setup unsupported file extension and log file to capture error output
        var jsonFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.json");
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--results", jsonFile, "--log", logFile]))
            {
                // Act: run validation with unsupported results file extension
                Validation.Run(context);

                // Assert context state while still valid: no results file and non-zero exit code
                Assert.False(File.Exists(jsonFile));
                Assert.Equal(1, context.ExitCode);
            }

            // Assert log content after disposal to ensure the log writer has been closed and flushed
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Unsupported results file format", logContent);
        }
        finally
        {
            if (File.Exists(jsonFile))
            {
                File.Delete(jsonFile);
            }

            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes the results file into a folder that does not exist yet, creating the folder.
    /// </summary>
    [Fact]
    public void Validation_Run_ResultsInMissingFolder_CreatesFolderAndWritesFile()
    {
        // Arrange: a results file two folders below a temporary folder that does not exist
        var root = Path.Combine(Path.GetTempPath(), $"validation_missing_{Guid.NewGuid()}");
        var trxFile = Path.Combine(root, "nested", "results.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with the results file in the missing folder
            Validation.Run(context);

            // Assert: the folder was created, the file written, and the run succeeded
            Assert.Contains("<TestRun", File.ReadAllText(trxFile));
            Assert.Equal(0, context.ExitCode);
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
    ///     Test that Run reports an error and exit code 1 when the folder of the results file is an existing file.
    /// </summary>
    [Fact]
    public void Validation_Run_ResultsFolderIsFile_WritesErrorAndExitCodeOne()
    {
        // Arrange: an existing file used as the folder of the results file, and a log to read the error from
        var blocker = Path.GetTempFileName();
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            int exitCode;
            using (var context = Context.Create(["--silent", "--log", logFile, "--results", Path.Combine(blocker, "results.trx")]))
            {
                // Act: run validation with the blocked results path
                Validation.Run(context);
                exitCode = context.ExitCode;
            }

            // Assert: the failure is one error line with a single prefix, and the exit code is 1
            var log = File.ReadAllText(logFile);
            Assert.Equal(1, exitCode);
            Assert.Contains("Error: Failed to write results file:", log, StringComparison.Ordinal);
            Assert.DoesNotContain("Error: Error", log, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(blocker);
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the header, the separator, and every row of the information table have the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllLinesHaveSameWidth()
    {
        // Arrange: a silent context that logs the report
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation
                Validation.Run(context);
            }

            // Assert: the table has a header, a separator, and five rows, all of one width
            var table = File.ReadAllLines(logFile).Where(line => line.StartsWith("| ", StringComparison.Ordinal)).ToList();
            Assert.Equal(7, table.Count);
            Assert.StartsWith("| Information", table[0], StringComparison.Ordinal);
            Assert.StartsWith("| :---", table[1], StringComparison.Ordinal);
            Assert.Single(table.Select(line => line.Length).Distinct());
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }
}
