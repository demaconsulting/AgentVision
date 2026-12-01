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

using System.Text.Json.Nodes;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Tool.Cli;

namespace DemaConsulting.AgentVision.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the JsonOutput class: the error kinds and the shared objects of the <c>--json</c> result.
/// </summary>
public class JsonOutputTests
{
    /// <summary>
    ///     Test that every kind of failure of a command has the stable error kind that the schema documents.
    /// </summary>
    [Fact]
    public void JsonOutput_ErrorKind_EveryFailure_HasItsStableKind()
    {
        // Arrange: one failure of each family that a command reports
        (Exception Failure, string Kind)[] cases =
        [
            (new ArgumentException("bad"), "invalidArguments"),
            (new CameraNotFoundException("9", ["Desk"]), "cameraNotFound"),
            (new CameraOpenException("busy"), "cameraOpen"),
            (new CameraTimeoutException("slow"), "cameraTimeout"),
            (new CameraDisconnectedException("gone"), "cameraDisconnected"),
            (new DaemonNotRunningException("none"), "daemonNotRunning"),
            (new DaemonProtocolException("other"), "protocolVersion"),
            (new DaemonException("generic"), "daemon"),
            (new DaemonRequestException(DaemonErrorKind.NoCameraOpen, "none open"), "noCameraOpen"),
            (new DaemonRequestException(DaemonErrorKind.Io, "disk"), "io"),
            (new DaemonRequestException(DaemonErrorKind.InvalidRequest, "bad"), "invalidArguments"),
            (new InvalidDataException("damaged"), "image"),
            (new IOException("disk"), "io"),
            (new UnauthorizedAccessException("denied"), "io"),
            (new NotSupportedException("other"), "internal")
        ];

        // Act and Assert: each maps to its kind
        foreach (var (failure, kind) in cases)
        {
            Assert.Equal(kind, JsonOutput.ErrorKind(failure));
        }
    }

    /// <summary>
    ///     Test that the object of a result is one line of compact JSON with readable paths and camel-case names.
    /// </summary>
    [Fact]
    public void JsonOutput_Serialize_Format_IsCompactCamelCaseAndKeepsPathsReadable()
    {
        // Arrange: a format and a path with characters that a strict encoder would escape
        var node = new JsonObject { ["format"] = JsonOutput.Format(new CameraFormat(1280, 720, "JPEG", 29.97)), ["path"] = "C:\\a b\\<x>.png" };

        // Act: write it
        var text = JsonOutput.Serialize(node);

        // Assert: one line, the member names of the schema, and the path with only its backslashes escaped
        Assert.DoesNotContain('\n', text);
        Assert.Contains("\"format\":{\"width\":1280,\"height\":720,\"pixelFormat\":\"JPEG\",\"framesPerSecond\":29.97}", text);
        Assert.Contains("\"path\":\"C:\\\\a b\\\\<x>.png\"", text);
    }

    /// <summary>
    ///     Test that the entry that the list hides is reported with its formats, like every listed backend entry.
    /// </summary>
    [Fact]
    public void JsonOutput_Cameras_UnusableBackendEntry_ReportsItsFormatsAndCount()
    {
        // Arrange: one listed camera and the entries of the capture library, including the legacy one that cannot be opened
        CameraFormat[] legacy = [new CameraFormat(640, 480, "RGB24", 30)];
        var listed = new CameraInfo("MediaFoundation:a", "Webcam", "Webcam", "MediaFoundation", [new CameraFormat(1920, 1080, "JPEG", 30)]);
        var hidden = new CameraInfo("VideoForWindows:0", "Default", "Default", "VideoForWindows", legacy);

        // Act: describe the cameras with every backend entry
        var result = JsonOutput.Cameras([listed], [listed, hidden]);

        // Assert: the unusable entry has its formats and their count next to the reason
        var entry = Assert.Single(result["unusable"]!.AsArray())!.AsObject();
        Assert.Equal("VideoForWindows:0", entry["id"]!.GetValue<string>());
        Assert.Equal(1, entry["formatCount"]!.GetValue<int>());
        var format = Assert.Single(entry["formats"]!.AsArray())!.AsObject();
        Assert.Equal((640, 480, "RGB24"), (format["width"]!.GetValue<int>(), format["height"]!.GetValue<int>(), format["pixelFormat"]!.GetValue<string>()));
        Assert.Equal("This backend cannot be opened.", entry["reason"]!.GetValue<string>());
    }
}
