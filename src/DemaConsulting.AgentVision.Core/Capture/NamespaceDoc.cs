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
///         as often as needed, turn the <see cref="CameraFrame"/> into pixels with
///         <see cref="CameraFrame.ToImage"/> only when pixels are needed (see the <c>Imaging</c> namespace), and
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
///         returns, an identifier, or a name. Windows reports one physical camera through several backends under one
///         name (for example <c>DirectShow</c> and <c>MediaFoundation</c>), and a name that matches entries of
///         different backends selects the first one in the order of the list (<c>DirectShow</c>,
///         <c>MediaFoundation</c>, <c>V4L2</c>, <c>VideoForWindows</c>); it neither fails nor tries the other entries
///         when that one cannot be opened. Only several entries of one backend with one name are rejected. The index
///         and the identifier select exactly one entry. On Windows prefer the <c>DirectShow</c> entry, which a name
///         selects by itself, so the same name always means the same entry.
///     </para>
///     <para>
///         <b>Troubleshooting pictures.</b> A camera can deliver valid pictures that show nothing useful. Check the
///         mean brightness of the result (<c>SnapResult.MeanBrightness</c>, or <c>RenderedImage.MeanBrightness</c> of
///         the Imaging namespace) with <c>CameraImage.IsDark</c>: a picture below 8% of full scale usually means a dark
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
///     // Decode only when pixels are needed; the image is owned by the caller.
///     using var image = frame.ToImage();
///     image.Save("frame.png");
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
///     Take one picture without keeping the camera:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
///
/// var result = new CameraSnapper().Snap(new SnapRequest("0", "once.png"));
/// Console.WriteLine($"Saved {result.Width}x{result.Height} from {result.Camera.Name}");
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
