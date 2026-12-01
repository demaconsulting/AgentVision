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
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Documentation;

/// <summary>
///     Runs the getting-started examples of the namespace documentation against fake cameras, so that an example
///     that no longer compiles or no longer does what it says fails the build.
/// </summary>
/// <remarks>
///     <para>
///         Every <c>...Example</c> method is the code of the example in the <c>NamespaceDoc.cs</c> of the namespace,
///         line for line. Keep them in sync: when an example changes, change its mirror, and the other way round. The
///         only differences are the ones that make the example testable: <c>Console.WriteLine</c> writes to a given
///         writer, a relative file name is a path in a temporary folder, the options of an <c>Open</c> call skip the
///         warm-up, and the objects that the example creates
///         for the real machine (the opener, the snapper, the client, and the frame) are given by the test.
///     </para>
///     <para>
///         The example that hosts a daemon is compiled but not run, because it would serve the daemon of the user who
///         runs the tests.
///     </para>
/// </remarks>
public class NamespaceExampleTests
{
    /// <summary>
    ///     Test that the Cameras example lists every camera in its readable form and names the largest format of the
    ///     first one.
    /// </summary>
    [Fact]
    public void NamespaceExample_Cameras_OneCamera_ListsItAndChoosesIt()
    {
        // Arrange: a source with one camera
        using var output = new StringWriter();

        // Act: run the example
        CamerasExample(TestCameras.Source(), output);

        // Assert: the camera is listed with the readable text and its largest format is named
        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["0: Fake Camera (Fake, 1 format)", "Camera 0 streams 64x48 JPEG 30 fps."], lines);
    }

    /// <summary>
    ///     Test that the Cameras example prints nothing when no camera exists.
    /// </summary>
    [Fact]
    public void NamespaceExample_Cameras_NoCamera_SaysSo()
    {
        // Arrange: a source without cameras
        using var output = new StringWriter();

        // Act: run the example
        CamerasExample(new FakeCameraSource([]), output);

        // Assert: nothing is listed and no camera is chosen
        Assert.Equal(string.Empty, output.ToString());
    }

    /// <summary>
    ///     Test that the Capture example opens a camera, takes a snapshot, saves it, and releases the camera.
    /// </summary>
    [Fact]
    public void NamespaceExample_Capture_StreamingCamera_SavesTheFrameAndReleasesTheCamera()
    {
        // Arrange: a streaming camera and a folder for the picture
        using var folder = new TempDirectory();
        var source = TestCameras.StreamingSource();
        using var output = new StringWriter();

        // Act: run the example
        CaptureExample(new CameraOpener(source), folder.File("frame.png"), output);

        // Assert: the picture exists, the frame and the saved size were reported, and the camera was stopped
        Assert.True(File.Exists(folder.File("frame.png")));
        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Frame ", lines[0], StringComparison.Ordinal);
        Assert.Equal($"Saved 64x48 to {folder.File("frame.png")}", lines[1]);
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the Capture example that saves a frame with options writes the scaled picture with its grid and
    ///     reports its size.
    /// </summary>
    [Fact]
    public void NamespaceExample_Capture_FrameSave_WritesTheFrameWithOptions()
    {
        // Arrange: a camera whose 320x240 frames are lit, and a folder for the picture
        using var folder = new TempDirectory();
        var source = TestCameras.GradientStreamingSource();
        using var output = new StringWriter();

        // Act: run the example, which asks for a longest side of 640 pixels (never enlarged) and the grid
        FrameSaveExample(new CameraOpener(source), folder.File("overview.png"), output);

        // Assert: both pictures exist (the overview at the frame's size), the first is reported as lit, and the camera was stopped
        Assert.True(File.Exists(folder.File("overview.png")));
        Assert.True(File.Exists(folder.File("overview.detail.png")));
        Assert.Equal("Saved 320x240.", output.ToString().Trim());
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the Capture example for a dark frame reports the dark picture.
    /// </summary>
    [Fact]
    public void NamespaceExample_Capture_FrameSaveOfDarkFrame_ReportsDarkPicture()
    {
        // Arrange: a camera that sees nothing
        using var folder = new TempDirectory();
        using var output = new StringWriter();

        // Act: run the example
        FrameSaveExample(new CameraOpener(TestCameras.StreamingSource(0)), folder.File("overview.png"), output);

        // Assert: the picture is saved and called dark
        Assert.True(File.Exists(folder.File("overview.png")));
        Assert.Equal("Very dark picture.", output.ToString().Trim());
    }

    /// <summary>
    ///     Test that the Capture example reports a camera that does not exist, and one that cannot be opened.
    /// </summary>
    [Fact]
    public void NamespaceExample_Capture_MissingOrBusyCamera_ReportsTheFailure()
    {
        // Arrange: a source without cameras, and a camera that cannot be opened
        using var folder = new TempDirectory();
        using var missing = new StringWriter();
        using var busy = new StringWriter();
        var busySource = TestCameras.Source();
        busySource.OpenFailure = new CameraOpenException("The camera is in use.");

        // Act: run the example against both
        CaptureExample(new CameraOpener(new FakeCameraSource([])), folder.File("frame.png"), missing);
        CaptureExample(new CameraOpener(busySource), folder.File("frame.png"), busy);

        // Assert: each failure is reported with its own message, and no picture is written
        Assert.StartsWith("No such camera: ", missing.ToString(), StringComparison.Ordinal);
        Assert.Contains("is another application using it?): The camera is in use.", busy.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(folder.File("frame.png")));
    }

    /// <summary>
    ///     Test that the Capture example for a single picture saves it and reports its size and camera.
    /// </summary>
    [Fact]
    public void NamespaceExample_CaptureSnapper_StreamingCamera_SavesOnePicture()
    {
        // Arrange: a streaming camera and a folder for the picture
        using var folder = new TempDirectory();
        using var output = new StringWriter();

        // Act: run the example
        SnapperExample(new CameraSnapper(TestCameras.StreamingSource()), folder.File("once.png"), output);

        // Assert: the picture exists and its size and camera are reported
        Assert.True(File.Exists(folder.File("once.png")));
        Assert.Equal(
            "Saved 64x48 from Fake Camera" + Environment.NewLine + "2 files from one frame",
            output.ToString().Trim());
    }

    /// <summary>
    ///     Test that the Imaging example opens a camera, saves a scaled overview with the grid and the full-resolution
    ///     detail of the cells, and reports the size of the detail.
    /// </summary>
    [Fact]
    public void NamespaceExample_Imaging_Camera_SavesOverviewAndFullResolutionDetail()
    {
        // Arrange: a camera of 320x240, where every cell of the 8x6 grid is 40x40 pixels
        using var folder = new TempDirectory();
        var source = TestCameras.GradientStreamingSource();
        using var output = new StringWriter();

        // Act: run the example
        ImagingExample(new CameraOpener(source), folder.Path, output);

        // Assert: both pictures exist, the block of 2x2 cells keeps its full-resolution pixels, the camera was
        // released, and a lit picture raises no dark warning
        Assert.True(File.Exists(folder.File("overview.png")));
        Assert.True(File.Exists(folder.File("detail.png")));
        Assert.Equal("80x80 of 320x240", output.ToString().Trim());
        Assert.True(source.LastDevice.IsDisposed);
    }

    /// <summary>
    ///     Test that the Imaging example warns about a very dark picture.
    /// </summary>
    [Fact]
    public void NamespaceExample_Imaging_DarkCamera_WarnsAboutDarkPicture()
    {
        // Arrange: a camera that sees nothing
        using var folder = new TempDirectory();
        using var output = new StringWriter();

        // Act: run the example
        ImagingExample(new CameraOpener(TestCameras.StreamingSource(0)), folder.Path, output);

        // Assert: the first line is the warning
        Assert.StartsWith("The picture is very dark: ", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the Daemon example uses a running daemon: it opens the camera, saves a picture, and closes the
    ///     camera.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task NamespaceExample_Daemon_RunningDaemon_OpensSnapsAndCloses()
    {
        // Arrange: a running daemon with one streaming camera
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        using var output = new StringWriter();

        // Act: run the example
        DaemonExample(daemon.Client, folder.File("frame.png"), output);

        // Assert: the camera was opened and closed again, and the picture was written by the daemon
        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Fake Camera streams 64x48", lines[0]);
        Assert.Equal($"Saved 64x48 to {folder.File("frame.png")}", lines[1]);
        Assert.True(File.Exists(folder.File("frame.png")));
        Assert.Empty(daemon.Client.GetStatus().Cameras);
    }

    /// <summary>
    ///     Test that the Daemon example says so when no daemon runs, and when the daemon cannot open the camera.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task NamespaceExample_Daemon_NoDaemonOrBrokenCamera_ReportsTheFailure()
    {
        // Arrange: an endpoint that nobody serves, and a daemon whose camera cannot be opened
        using var folder = new TempDirectory();
        var broken = TestCameras.Source();
        broken.OpenFailure = new CameraOpenException("The camera is in use.");
        await using var daemon = TestDaemon.Start(broken);
        using var none = new StringWriter();
        using var failed = new StringWriter();

        // Act: run the example against both
        DaemonExample(new DaemonClient(TestDaemon.NewEndpoint(folder)), folder.File("frame.png"), none);
        DaemonExample(daemon.Client, folder.File("frame.png"), failed);

        // Assert: the first says that no daemon runs, and the second names the failure of the camera
        Assert.StartsWith("No daemon runs", none.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("The daemon could not open the camera: ", failed.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the Daemon.Protocol example reads the answer of a snapshot and reacts to the kind of a failure.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task NamespaceExample_DaemonProtocol_SnapAndUnknownCamera_ReadsAnswerAndReactsToKind()
    {
        // Arrange: a running daemon with one streaming camera
        await using var daemon = TestDaemon.Start(TestCameras.StreamingSource());
        using var folder = new TempDirectory();
        using var answered = new StringWriter();
        using var refused = new StringWriter();

        // Act: run the example for a camera that exists and for one that does not
        ProtocolExample(daemon.Client, "0", folder.File("frame.png"), answered);
        ProtocolExample(daemon.Client, "99", folder.File("frame.png"), refused);

        // Assert: the answer is read, and the kind of the failure picks the message
        Assert.Equal("64x48 of 64x48; opened now: True", answered.ToString().Trim());
        Assert.StartsWith("No such camera: ", refused.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the example that hosts a daemon compiles and has the shape that the documentation shows.
    /// </summary>
    [Fact]
    public void NamespaceExample_DaemonHosting_Compiled_TakesTheCancellationToken()
    {
        // Arrange / Act: look the method up; it is not run, because it would serve the daemon of the current user
        var method = typeof(NamespaceExampleTests).GetMethod(
            nameof(HostingExample), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        // Assert: it exists, returns a task, and takes the token that stops the daemon
        Assert.NotNull(method);
        Assert.Equal(typeof(Task), method.ReturnType);
        Assert.Equal([typeof(CancellationToken)], method.GetParameters().Select(parameter => parameter.ParameterType));
    }

    /// <summary>
    ///     The second example of the Daemon namespace; it is compiled but not run.
    /// </summary>
    /// <param name="cancellationToken">Stops the daemon.</param>
    /// <returns>A task that completes when the daemon has stopped.</returns>
    internal static async Task HostingExample(CancellationToken cancellationToken)
    {
        var server = DaemonServer.CreateForDeviceCameras();
        var outcome = await server.RunAsync(cancellationToken);
        Console.WriteLine(outcome == DaemonRunOutcome.AlreadyRunning ? "Another daemon runs." : "The daemon stopped.");
    }

    /// <summary>
    ///     The example of the Cameras namespace.
    /// </summary>
    /// <param name="source">The cameras of the machine.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void CamerasExample(ICameraSource source, TextWriter output)
    {
        var enumerator = new CameraEnumerator(source);
        var cameras = enumerator.Enumerate();
        for (var index = 0; index < cameras.Count; index++)
        {
            // ToString shows the name, the backends that report the camera, and the number of formats.
            output.WriteLine($"{index}: {cameras[index]}");
        }

        if (cameras.Count > 0)
        {
            // Find accepts what the Capture namespace accepts: an index, a name, or the Id of a backend entry.
            var camera = enumerator.Find("0");

            // The formats of a camera are ordered from the largest frame size down, so the first one is the largest.
            output.WriteLine(camera.Formats.Count > 0 ? $"Camera 0 streams {camera.Formats[0]}." : "Camera 0 offers no format.");
        }
    }

    /// <summary>
    ///     The first example of the Capture namespace.
    /// </summary>
    /// <param name="opener">The opener of the machine's cameras.</param>
    /// <param name="imagePath">The file that the example saves.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void CaptureExample(CameraOpener opener, string imagePath, TextWriter output)
    {
        try
        {
            // Opening is the slow step: do it once and keep the session for as long as pictures may be wanted.
            using var session = opener.Open("0", new CameraOpenOptions { Width = 1920, Height = 1080 });

            // Every snapshot after the first one is almost free: it returns the latest frame.
            var frame = session.Snapshot();
            output.WriteLine($"Frame {frame.Sequence}: {frame.EncodedData.Length} bytes");

            // Save decodes the frame and writes it; the extension chooses the format (png, jpg, jpeg, or bmp).
            var saved = frame.Save(imagePath);
            output.WriteLine($"Saved {saved.Width}x{saved.Height} to {saved.Path}");
        }
        catch (CameraNotFoundException ex)
        {
            output.WriteLine($"No such camera: {ex.Message}");
        }
        catch (CameraOpenException ex)
        {
            output.WriteLine($"The camera cannot be opened (is another application using it?): {ex.Message}");
        }
        catch (CameraTimeoutException ex)
        {
            output.WriteLine($"The camera delivered no frame: {ex.Message}");
        }
        catch (CameraDisconnectedException ex)
        {
            output.WriteLine($"The camera stopped delivering: {ex.Message}");
        }
    }

    /// <summary>
    ///     The second example of the Capture namespace.
    /// </summary>
    /// <param name="snapper">The snapper of the machine's cameras.</param>
    /// <param name="imagePath">The file that the example saves.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void SnapperExample(CameraSnapper snapper, string imagePath, TextWriter output)
    {
        var result = snapper.Snap(new SnapRequest("0", imagePath));
        output.WriteLine($"Saved {result.Outputs[0].Width}x{result.Outputs[0].Height} from {result.Frames[0].Camera.Name}");

        // Several files from one frame, each with its own options; "all" would compose every camera into one picture.
        var views = snapper.Snap(new SnapRequest("0",
        [
            new SnapOutput(Path.ChangeExtension(imagePath, ".overview.png"), new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
            new SnapOutput(Path.ChangeExtension(imagePath, ".detail.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("A3:C5") })
        ]));
        output.WriteLine($"{views.Outputs.Count} files from one frame");
    }

    /// <summary>
    ///     The third example of the Capture namespace.
    /// </summary>
    /// <param name="opener">The opener of the machine's cameras.</param>
    /// <param name="imagePath">The file that the example saves.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void FrameSaveExample(CameraOpener opener, string imagePath, TextWriter output)
    {
        using var session = opener.Open("0", TestCameras.QuickOptions());
        var saved = session.Snapshot().SaveAll(
        [
            (imagePath, new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
            (Path.ChangeExtension(imagePath, ".detail.png"), new ImageOutputOptions { Region = ImageRegion.FromCells("A3:C5") })
        ]);
        output.WriteLine(saved[0].IsDark ? "Very dark picture." : $"Saved {saved[0].Width}x{saved[0].Height}.");
    }

    /// <summary>
    ///     The example of the Imaging namespace.
    /// </summary>
    /// <param name="opener">The opener of the machine's cameras.</param>
    /// <param name="folder">The folder that receives the pictures.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void ImagingExample(CameraOpener opener, string folder, TextWriter output)
    {
        // Capture one frame from the first camera: opening is the slow step, and the session releases the camera on disposal.
        using var session = opener.Open("0", TestCameras.QuickOptions());
        var frame = session.Snapshot();
        using var image = frame.ToImage();

        // Glance: the whole frame, small, with the grid that names the cells.
        var glance = new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true };
        using (var overview = glance.Apply(image))
        {
            overview.Image.Save(Path.Combine(folder, "overview.png"));
            if (CameraImage.IsDark(overview.MeanBrightness))
            {
                output.WriteLine("The picture is very dark: check the lighting, a privacy shutter, or the lens cover.");
            }
        }

        // Focus: a block of cells at the full resolution of its pixels.
        var focus = new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4") };
        using var detail = focus.Apply(image);
        detail.Image.Save(Path.Combine(folder, "detail.png"));
        output.WriteLine($"{detail.Image.Width}x{detail.Image.Height} of {detail.SourceWidth}x{detail.SourceHeight}");
    }

    /// <summary>
    ///     The first example of the Daemon namespace.
    /// </summary>
    /// <param name="client">The client of the daemon of the current user.</param>
    /// <param name="imagePath">The absolute path of the file that the daemon saves.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void DaemonExample(DaemonClient client, string imagePath, TextWriter output)
    {
        try
        {
            var open = client.Open("0");
            output.WriteLine($"{open.Camera.Name} streams {open.Camera.Format.Width}x{open.Camera.Format.Height}");

            // The daemon writes the file, so the path must be absolute.
            var snap = client.Snap(new SnapRequest("0", imagePath));
            output.WriteLine($"Saved {snap.Outputs[0].Width}x{snap.Outputs[0].Height} to {snap.Outputs[0].Path}");

            client.CloseAll();
        }
        catch (DaemonNotRunningException)
        {
            output.WriteLine("No daemon runs: host one with DaemonServer, or capture in process.");
        }
        catch (DaemonRequestException ex) when (ex.Kind == DaemonErrorKind.CameraOpen)
        {
            output.WriteLine($"The daemon could not open the camera: {ex.Message}");
        }
    }

    /// <summary>
    ///     The example of the Daemon.Protocol namespace.
    /// </summary>
    /// <param name="client">The client of the daemon of the current user.</param>
    /// <param name="camera">The camera to snap; the example uses <c>"0"</c>.</param>
    /// <param name="imagePath">The absolute path of the file that the daemon saves.</param>
    /// <param name="output">Receives what the example prints.</param>
    private static void ProtocolExample(DaemonClient client, string camera, string imagePath, TextWriter output)
    {
        try
        {
            SnapResult snap = client.Snap(new SnapRequest(camera, imagePath));
            SavedImageInfo saved = snap.Outputs[0];
            output.WriteLine($"{saved.Width}x{saved.Height} of {saved.SourceWidth}x{saved.SourceHeight}; opened now: {snap.Frames[0].OpenedNow}");
        }
        catch (DaemonRequestException ex)
        {
            output.WriteLine(ex.Kind switch
            {
                DaemonErrorKind.CameraNotFound => $"No such camera: {ex.Message}",
                DaemonErrorKind.CameraOpen => $"The camera cannot be opened: {ex.Message}",
                _ => ex.Message
            });
        }
    }
}
