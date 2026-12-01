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

using System.Text.Json;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Tool.Cli;
using DemaConsulting.AgentVision.Tool.DaemonCommands;
using DemaConsulting.AgentVision.Tool.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Tool.Tests;

/// <summary>
///     Tests of the <c>--json</c> result of every command, and of the several outputs and the picture of all cameras
///     of the <c>snap</c> command.
/// </summary>
[Collection("Sequential")]
public class JsonAndMultiOutputTests
{
    /// <summary>
    ///     The camera of the fake sources.
    /// </summary>
    private static readonly CameraInfo Desk = new("Fake:0", "Desk Camera", "Desk (Fake)", "Fake", [new CameraFormat(64, 48, "JPEG", 30)]);

    /// <summary>
    ///     A second camera, so that all cameras have something to compose.
    /// </summary>
    private static readonly CameraInfo Window = new("Fake:1", "Window Camera", "Window (Fake)", "Fake", [new CameraFormat(32, 24, "JPEG", 30)]);

    /// <summary>
    ///     Runs the snap command over a fake source, never through a daemon.
    /// </summary>
    /// <param name="source">The fake source.</param>
    /// <param name="arguments">The command line.</param>
    /// <returns>What the command wrote and returned.</returns>
    private static CommandResult Snap(FakeCameraSource source, params string[] arguments) =>
        CommandCapture.Run(context => SnapCommand.Run(context, new CameraSnapper(source)), arguments);

    /// <summary>
    ///     Parses the single JSON line of a result.
    /// </summary>
    /// <param name="result">The result of a run with <c>--json</c>.</param>
    /// <returns>The parsed document.</returns>
    private static JsonDocument ParseOneObject(CommandResult result)
    {
        var line = Assert.Single(result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return JsonDocument.Parse(line);
    }

    /// <summary>
    ///     Test that several outputs are written with their own options and reported as one line each.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_SeveralOutputs_WritesEachWithItsOptionsAndOneLineEach()
    {
        // Arrange: a camera, and a folder for the files
        using var folder = new TempFolder();
        var overview = folder.File("overview.png");
        var detail = folder.File("detail.png");

        // Act: an overview with a grid and a one-cell detail from one snap
        var result = Snap(
            new FakeCameraSource([Desk]),
            "snap", "--camera", "0", "--warmup", "0", "--output", overview, "--max-size", "32", "--grid", "--output", detail, "--cell", "A1");

        // Assert: one result line per output in order, each with its own size and region
        Assert.Equal(0, result.ExitCode);
        var lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(
        [
            $"Saved {overview} (32x24) from Desk Camera; frame 64x48, region 0,0,64,48; camera opened for this snap",
            $"Saved {detail} (8x8) from Desk Camera; frame 64x48, region 0,0,8,8; camera opened for this snap"
        ],
        lines);
        Assert.True(File.Exists(overview));
        Assert.True(File.Exists(detail));
    }

    /// <summary>
    ///     Test that the JSON of a snap is one object with an array of outputs that all come from one frame.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_JsonSeveralOutputs_OneObjectWithOneFrameAndAnOutputEach()
    {
        // Arrange: a camera and a folder
        using var folder = new TempFolder();

        // Act: two outputs with --json
        var result = Snap(
            new FakeCameraSource([Desk]),
            "snap", "--json", "--camera", "0", "--warmup", "0",
            "--output", folder.File("a.png"), "--max-size", "32",
            "--output", folder.File("b.png"), "--crop", "8,8,16,16");

        // Assert: one object on stdout, nothing on stderr, one frame, and an output each with its region
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        using var document = ParseOneObject(result);
        var root = document.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("snap", root.GetProperty("command").GetString());
        var camera = Assert.Single(root.GetProperty("cameras").EnumerateArray());
        Assert.Equal("Desk Camera", camera.GetProperty("name").GetString());
        Assert.Equal(64, camera.GetProperty("format").GetProperty("width").GetInt32());
        Assert.True(camera.GetProperty("frame").GetProperty("sequence").GetInt64() >= 0);
        var outputs = root.GetProperty("outputs").EnumerateArray().ToList();
        Assert.Equal(2, outputs.Count);
        Assert.Equal(folder.File("a.png"), outputs[0].GetProperty("path").GetString());
        Assert.Equal(32, outputs[0].GetProperty("width").GetInt32());
        Assert.Equal(16, outputs[1].GetProperty("width").GetInt32());
        Assert.Equal(8, outputs[1].GetProperty("region").GetProperty("x").GetInt32());
        Assert.False(outputs[0].GetProperty("composite").GetBoolean());
        Assert.False(outputs[0].GetProperty("dark").GetBoolean());
        Assert.Equal(0, root.GetProperty("warnings").GetArrayLength());
    }

    /// <summary>
    ///     Test that a very dark picture is a warning in the JSON object and nothing on stderr.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_JsonDarkPicture_WarningIsInTheObjectAndNotOnStderr()
    {
        // Arrange: a camera that sees nothing
        using var folder = new TempFolder();

        // Act: snap with --json
        var result = Snap(
            new FakeCameraSource([Desk]) { SolidLevel = 2 },
            "snap", "--json", "--camera", "0", "--warmup", "0", "--output", folder.File("dark.png"));

        // Assert: the picture is saved, the exit code is 0, and the warning travels in the object
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        using var document = ParseOneObject(result);
        var warning = Assert.Single(document.RootElement.GetProperty("warnings").EnumerateArray());
        Assert.Equal("darkPicture", warning.GetProperty("kind").GetString());
        Assert.Equal(folder.File("dark.png"), warning.GetProperty("output").GetString());
        Assert.True(document.RootElement.GetProperty("outputs")[0].GetProperty("dark").GetBoolean());
    }

    /// <summary>
    ///     Test that an unknown camera is a JSON error with the stable kind on stdout, with the exit code 1.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_JsonUnknownCamera_ErrorObjectOnStdoutAndExitCodeOne()
    {
        // Arrange: a folder and a camera that does not exist
        using var folder = new TempFolder();

        // Act: snap camera 9 with --json
        var result = Snap(new FakeCameraSource([Desk]), "snap", "--json", "--camera", "9", "--output", folder.File("a.png"));

        // Assert: the error is an object on stdout, stderr is empty, and the exit code is 1
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        using var document = ParseOneObject(result);
        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("snap", document.RootElement.GetProperty("command").GetString());
        Assert.Equal("cameraNotFound", document.RootElement.GetProperty("error").GetProperty("kind").GetString());
        Assert.Contains("9", document.RootElement.GetProperty("error").GetProperty("message").GetString());
    }

    /// <summary>
    ///     Test that errors in the arguments are JSON too when <c>--json</c> is among them.
    /// </summary>
    [Fact]
    public void Program_Main_JsonWithInvalidArguments_WritesErrorObjectOnStdout()
    {
        // Arrange: capture the console
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var output = new StringWriter();
        using var error = new StringWriter();
        try
        {
            Console.SetOut(output);
            Console.SetError(error);

            // Act: a snap without --output, with --json
            var exitCode = Program.Main(["snap", "--json", "--camera", "0"]);

            // Assert: stdout has the error object with the command, stderr is empty, and the exit code is 1
            Assert.Equal(1, exitCode);
            Assert.Equal(string.Empty, error.ToString());
            using var document = JsonDocument.Parse(output.ToString().Trim());
            Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("snap", document.RootElement.GetProperty("command").GetString());
            Assert.Equal("invalidArguments", document.RootElement.GetProperty("error").GetProperty("kind").GetString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that <c>--camera all</c> composes every camera into one picture and reports every camera.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_AllCameras_ComposesOnePictureOfEveryCamera()
    {
        // Arrange: two cameras and a folder
        using var folder = new TempFolder();
        var room = folder.File("room.png");

        // Act: snap all cameras, in text and in JSON
        var text = Snap(new FakeCameraSource([Desk, Window]), "snap", "--camera", "all", "--warmup", "0", "--output", room, "--max-size", "100");
        var json = Snap(new FakeCameraSource([Desk, Window]), "snap", "--json", "--camera", "all", "--warmup", "0", "--output", room);

        // Assert: one line that names both cameras, and a composite in JSON without a region
        Assert.Equal(0, text.ExitCode);
        Assert.Contains("from 2 cameras (0: Desk Camera, 1: Window Camera)", text.Output);
        Assert.Equal(0, json.ExitCode);
        using var document = ParseOneObject(json);
        Assert.Equal(2, document.RootElement.GetProperty("cameras").GetArrayLength());
        var output = document.RootElement.GetProperty("outputs")[0];
        Assert.True(output.GetProperty("composite").GetBoolean());
        Assert.Equal(JsonValueKind.Null, output.GetProperty("region").ValueKind);
    }

    /// <summary>
    ///     Test that the cameras are listed as JSON with their index, name, backends, and formats.
    /// </summary>
    [Fact]
    public void CamerasCommand_Run_Json_ListsCamerasWithIndexNameBackendsAndFormats()
    {
        // Arrange: two cameras
        var enumerator = new CameraEnumerator(new FakeCameraSource([Desk, Window]));

        // Act: list them with --json, and with --all-backends
        var plain = CommandCapture.Run(context => CamerasCommand.Run(context, enumerator), "cameras", "--json");
        var all = CommandCapture.Run(context => CamerasCommand.Run(context, enumerator), "cameras", "--json", "--all-backends");

        // Assert: one object each, with the cameras in index order
        using var document = ParseOneObject(plain);
        var cameras = document.RootElement.GetProperty("cameras").EnumerateArray().ToList();
        Assert.Equal("cameras", document.RootElement.GetProperty("command").GetString());
        Assert.False(document.RootElement.GetProperty("allBackends").GetBoolean());
        Assert.Equal(["Desk Camera", "Window Camera"], cameras.Select(camera => camera.GetProperty("name").GetString()));
        Assert.Equal(0, cameras[0].GetProperty("index").GetInt32());
        Assert.Equal(1, cameras[0].GetProperty("formats").GetArrayLength());
        Assert.Equal("Fake", Assert.Single(cameras[0].GetProperty("backends").EnumerateArray()).GetProperty("backend").GetString());
        using var allDocument = ParseOneObject(all);
        Assert.True(allDocument.RootElement.GetProperty("allBackends").GetBoolean());
    }

    /// <summary>
    ///     Test that <c>status</c>, <c>close</c>, and <c>stop</c> with no daemon are JSON objects with their members.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Run_JsonWithoutDaemon_ReportsNotRunning()
    {
        // Arrange: an endpoint that no daemon holds
        using var folder = new TempFolder();
        var endpoint = folder.NewEndpoint();

        // Act: ask for the status, close all, and stop, with --json
        var status = CommandCapture.Run(context => DaemonControlCommands.Status(context, endpoint), "status", "--json");
        var close = CommandCapture.Run(context => DaemonControlCommands.Close(context, endpoint), "close", "--all", "--json");
        var stop = CommandCapture.Run(context => DaemonControlCommands.Stop(context, endpoint), "stop", "--json");

        // Assert: each is one object with its own members, and all of them succeeded
        using var statusDocument = ParseOneObject(status);
        Assert.False(statusDocument.RootElement.GetProperty("running").GetBoolean());
        Assert.Equal(0, statusDocument.RootElement.GetProperty("cameras").GetArrayLength());
        using var closeDocument = ParseOneObject(close);
        Assert.False(closeDocument.RootElement.GetProperty("daemonRunning").GetBoolean());
        using var stopDocument = ParseOneObject(stop);
        Assert.False(stopDocument.RootElement.GetProperty("wasRunning").GetBoolean());
        Assert.Equal(0, status.ExitCode + close.ExitCode + stop.ExitCode);
    }

    /// <summary>
    ///     Test that opening a camera through a daemon is reported as JSON, and that closing it is too.
    /// </summary>
    [Fact]
    public void DaemonControlCommands_Run_JsonOpenAndClose_ReportTheCamera()
    {
        // Arrange: a daemon over a fake camera
        using var folder = new TempFolder();
        using var daemon = TestDaemon.Start(new FakeCameraSource([Desk]), folder);

        // Act: open the camera, look at the status, and close it, with --json
        var open = CommandCapture.Run(
            context => DaemonControlCommands.Open(context, daemon.Endpoint), "open", "--camera", "0", "--warmup", "0", "--json");
        var status = CommandCapture.Run(context => DaemonControlCommands.Status(context, daemon.Endpoint), "status", "--json");
        var close = CommandCapture.Run(context => DaemonControlCommands.Close(context, daemon.Endpoint), "close", "--camera", "0", "--json");

        // Assert: the camera is named in each answer
        using var openDocument = ParseOneObject(open);
        Assert.Equal("Desk Camera", openDocument.RootElement.GetProperty("camera").GetProperty("name").GetString());
        Assert.False(openDocument.RootElement.GetProperty("alreadyOpen").GetBoolean());
        using var statusDocument = ParseOneObject(status);
        Assert.True(statusDocument.RootElement.GetProperty("running").GetBoolean());
        Assert.Equal("Desk Camera", Assert.Single(statusDocument.RootElement.GetProperty("cameras").EnumerateArray()).GetProperty("name").GetString());
        using var closeDocument = ParseOneObject(close);
        Assert.Equal("Desk Camera", Assert.Single(closeDocument.RootElement.GetProperty("closed").EnumerateArray()).GetProperty("name").GetString());
    }

    /// <summary>
    ///     Test that a snap through the daemon reports the same outputs and the same frame as the one-shot snap.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_JsonThroughDaemon_ReportsTheSameOutputsAsInProcess()
    {
        // Arrange: a daemon over a fake camera with its camera open
        using var folder = new TempFolder();
        using var daemon = TestDaemon.Start(new FakeCameraSource([Desk]), folder);
        var arguments = new[] { "snap", "--json", "--camera", "0", "--warmup", "0", "--output", "x", "--max-size", "32", "--output", "y", "--cell", "A1" };
        var inProcess = arguments.ToArray();
        inProcess[7] = folder.File("a1.png");
        inProcess[11] = folder.File("a2.png");
        var routed = arguments.ToArray();
        routed[7] = folder.File("b1.png");
        routed[11] = folder.File("b2.png");

        // Act: snap in process and through the daemon
        var cold = Snap(new FakeCameraSource([Desk]), inProcess);
        var hot = CommandCapture.Run(context => SnapCommand.Run(context, new CameraSnapper(new FakeCameraSource([Desk])), daemon.Endpoint), routed);

        // Assert: both report two outputs with the same sizes and regions, and the daemon opened the camera
        using var coldDocument = ParseOneObject(cold);
        using var hotDocument = ParseOneObject(hot);
        var coldOutputs = coldDocument.RootElement.GetProperty("outputs").EnumerateArray().ToList();
        var hotOutputs = hotDocument.RootElement.GetProperty("outputs").EnumerateArray().ToList();
        Assert.Equal(coldOutputs.Count, hotOutputs.Count);
        for (var index = 0; index < coldOutputs.Count; index++)
        {
            Assert.Equal(coldOutputs[index].GetProperty("width").GetInt32(), hotOutputs[index].GetProperty("width").GetInt32());
            Assert.Equal(coldOutputs[index].GetProperty("region").GetRawText(), hotOutputs[index].GetProperty("region").GetRawText());
        }

        Assert.Equal(1, hotDocument.RootElement.GetProperty("cameras").GetArrayLength());
    }

    /// <summary>
    ///     Test that <c>--camera all</c> through a daemon with no camera open is an error with the hint.
    /// </summary>
    [Fact]
    public void SnapCommand_Run_AllCamerasThroughDaemonWithNoneOpen_ReportsNoCameraOpenWithHint()
    {
        // Arrange: a daemon with no camera open
        using var folder = new TempFolder();
        using var daemon = TestDaemon.Start(new FakeCameraSource([Desk]), folder);

        // Act: snap all cameras with --json
        var result = CommandCapture.Run(
            context => SnapCommand.Run(context, new CameraSnapper(new FakeCameraSource([Desk])), daemon.Endpoint),
            "snap", "--json", "--camera", "all", "--output", folder.File("room.png"));

        // Assert: the error kind is stable and the message says how to open cameras
        Assert.Equal(1, result.ExitCode);
        using var document = ParseOneObject(result);
        Assert.Equal("noCameraOpen", document.RootElement.GetProperty("error").GetProperty("kind").GetString());
        Assert.Contains("agentvision open --camera", document.RootElement.GetProperty("error").GetProperty("message").GetString());
    }
}
