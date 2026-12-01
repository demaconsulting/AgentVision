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

namespace DemaConsulting.AgentVision.Core.Capture;

/// <summary>
///     Opens cameras, keeps them streaming ("hot"), and hands out their latest frames with almost no delay. This is
///     the natural entry point of the library.
/// </summary>
/// <remarks>
///     <para>
///         <b>When to use it.</b> Use <see cref="CameraOpener"/> when one process wants many pictures: opening a camera
///         is the slow step (the device starts and its exposure settles, a second or more), so it is done once, and the
///         <see cref="CameraSession"/> that it returns then serves every <see cref="CameraSession.Snapshot"/> as a
///         read of the latest frame. Use <see cref="CameraSnapper"/> when one process wants a single picture: it opens
///         the camera, saves one frame, and closes the camera again, and pays the start-up time on every call. To share
///         hot cameras between processes, use the <c>Daemon</c> namespace instead.
///     </para>
///     <para>
///         <b>The flow.</b> Choose a camera (see the <c>Cameras</c> namespace), open it with
///         <see cref="CameraOpener.Open(string, CameraOpenOptions?)"/>, call <see cref="CameraSession.Snapshot"/>
///         as often as needed, write the <see cref="CameraFrame"/> to a file with <see cref="CameraFrame.Save"/> (the
///         extension chooses the format; options select a region, a scale, and the grid), save several pictures of
///         the same frame with <c>CameraFrame.SaveAll</c> (the frame is decoded only once), or turn it into pixels with
///         <see cref="CameraFrame.ToImage"/> when pixels are needed (see the <c>Imaging</c> namespace), and
///         dispose the session. The capture settings of <see cref="CameraOpenOptions"/> (the size and frame rate) and
///         its warm-up are used when the camera is opened and cannot change on an open session: to capture in another
///         format, dispose the session and open the camera again. A high capture resolution (the default is the highest
///         that offers 15 frames per second, for example 4K) keeps full detail for a later zoom, but makes every decode
///         of a frame slower; a smaller <see cref="CameraOpenOptions.Width"/> and
///         <see cref="CameraOpenOptions.Height"/> make overviews faster at the cost of zoom detail.
///     </para>
///     <para>
///         <b>Failures to catch.</b> Opening reports <see cref="CameraNotFoundException"/> (no camera matches the
///         selector; the message
///         lists the cameras that exist) and <see cref="CameraOpenException"/> (the camera cannot be opened or started,
///         for example because another application holds it). <see cref="CameraSession.Snapshot"/> reports
///         <see cref="CameraTimeoutException"/>
///         (the first frame did not arrive in time) and <see cref="CameraDisconnectedException"/> (the camera stopped
///         delivering, for example because it was unplugged; the session cannot recover and must be replaced).
///         A session that was disposed throws
///         <see cref="ObjectDisposedException"/>. All camera failures derive from <see cref="CameraException"/>.
///     </para>
///     <para>
///         <b>Choosing the camera.</b> A selector is an index in the list that <c>CameraEnumerator.Enumerate</c>
///         returns, a name, or the identifier of a backend entry. The list has one camera for each physical camera:
///         Windows reports one device through several backends (for example <c>MediaFoundation</c> and
///         <c>DirectShow</c>), and those entries are merged into one camera that opens through the preferred backend
///         (Media Foundation, then DirectShow). The index and the name select the camera; when its preferred backend
///         cannot be opened or delivers no frame, the next backend of the same camera is tried, and the session reports
///         the backend that opened. The identifier of one backend
///         entry selects exactly that backend and never falls back, which is how to ask for it explicitly. A name that
///         two different cameras
///         share is rejected, and the message lists their indexes; the legacy <c>VideoForWindows</c> entry is not listed
///         because it cannot be opened. The daemon keeps one session for each physical camera, so every selector of a
///         camera reaches the same session.
///     </para>
///     <para>
///         <b>Troubleshooting pictures.</b> A camera can deliver valid pictures that show nothing useful. Check the
///         mean brightness of the result (<c>SavedImageInfo.MeanBrightness</c>, or <c>RenderedImage.MeanBrightness</c> of
///         the Imaging namespace) with <c>CameraImage.IsDark</c> (or <c>SavedImageInfo.IsDark</c>): a picture below 8% of full scale usually means a dark
///         room, a closed privacy shutter, or a covered lens. Some integrated webcams send real frames for about the
///         first second and then a "camera off" placeholder picture when a privacy shutter or the camera privacy setting
///         of the operating system has turned the camera off; the placeholder is not dark and the library does not try
///         to recognize it.
///     </para>
///     <para>
///         <b>Thread safety and disposal.</b> A <see cref="CameraSession"/> is thread-safe: any number of threads may
///         take snapshots, and <see cref="CameraSession.Dispose"/> may be called from any thread. Disposing is what
///         stops the camera and releases it for other applications, so always dispose a session that is no longer
///         needed; it is idempotent. A <see cref="CameraFrame"/> is immutable and stays valid after the session is
///         disposed. A <see cref="CameraOpener"/> keeps no state besides its source, so one opener can open any number
///         of cameras, one session each, and the sessions are independent.
///     </para>
/// </remarks>
/// <example>
///     Open a camera once, keep it hot, take a snapshot, save it, and release the camera:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
///
/// try
/// {
///     // Opening is the slow step: do it once and keep the session for as long as pictures may be wanted.
///     using var session = new CameraOpener().Open("0", new CameraOpenOptions { Width = 1920, Height = 1080 });
///
///     // Every snapshot after the first one is almost free: it returns the latest frame.
///     var frame = session.Snapshot();
///     Console.WriteLine($"Frame {frame.Sequence}: {frame.EncodedData.Length} bytes");
///
///     // Save decodes the frame and writes it; the extension chooses the format (png, jpg, jpeg, or bmp).
///     var saved = frame.Save("frame.png");
///     Console.WriteLine($"Saved {saved.Width}x{saved.Height} to {saved.Path}");
/// }
/// catch (CameraNotFoundException ex)
/// {
///     Console.WriteLine($"No such camera: {ex.Message}");
/// }
/// catch (CameraOpenException ex)
/// {
///     Console.WriteLine($"The camera cannot be opened (is another application using it?): {ex.Message}");
/// }
/// catch (CameraTimeoutException ex)
/// {
///     Console.WriteLine($"The camera delivered no frame: {ex.Message}");
/// }
/// catch (CameraDisconnectedException ex)
/// {
///     Console.WriteLine($"The camera stopped delivering: {ex.Message}");
/// }
/// ]]></code>
///     Take one picture without keeping the camera, and make several views of that one frame:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
/// using DemaConsulting.AgentVision.Core.Imaging;
///
/// var result = new CameraSnapper().Snap(new SnapRequest("0", "once.png"));
/// Console.WriteLine($"Saved {result.Outputs[0].Width}x{result.Outputs[0].Height} from {result.Frames[0].Camera.Name}");
///
/// // Several files from one frame, each with its own options; "all" would compose every camera into one picture.
/// var views = new CameraSnapper().Snap(new SnapRequest("0",
/// [
///     new SnapOutput("overview.png", new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
///     new SnapOutput("detail.png", new ImageOutputOptions { Region = ImageRegion.FromCells("A3:C5") })
/// ]));
/// Console.WriteLine($"{views.Outputs.Count} files from one frame");
/// ]]></code>
///     Save several views of one frame with the options of the Imaging namespace (a small overview with the grid and a
///     detail), decoding the frame only once:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
/// using DemaConsulting.AgentVision.Core.Imaging;
///
/// using var session = new CameraOpener().Open("0");
/// var saved = session.Snapshot().SaveAll(
/// [
///     ("overview.png", new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
///     ("detail.png", new ImageOutputOptions { Region = ImageRegion.FromCells("A3:C5") })
/// ]);
/// Console.WriteLine(saved[0].IsDark ? "Very dark picture." : $"Saved {saved[0].Width}x{saved[0].Height}.");
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
