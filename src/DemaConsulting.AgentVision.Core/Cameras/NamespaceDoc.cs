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

namespace DemaConsulting.AgentVision.Core.Cameras;

/// <summary>
///     Finds the cameras of the machine and describes the formats that they offer, and defines the seam through
///     which cameras reach the library.
/// </summary>
/// <remarks>
///     <para>
///         <b>When to use it.</b> Use this namespace to find out which cameras exist and what they can stream, so
///         that a program or an agent can choose one. <see cref="CameraEnumerator"/> returns one
///         <see cref="CameraInfo"/> for each physical camera in a deterministic order, each with its
///         <see cref="CameraFormat"/> list. Windows reports one camera through several backends; they are merged
///         into one camera that carries the preferred backend (Media Foundation, then DirectShow) and lists the others
///         in <see cref="CameraInfo.Alternatives"/>, and the legacy Video for Windows entries, which cannot be opened,
///         are hidden. <see cref="CameraEnumerator.EnumerateBackends"/> shows every raw entry, and
///         <see cref="CameraEnumerator.EnumerateAll"/> returns both views from one read of the source, and
///         <see cref="CameraEnumerator.Find(string)"/> resolves an index, a name, or the identifier of a backend entry
///         to a camera. The position of a camera in the list is its index, and the index, the
///         <see cref="CameraInfo.Name"/>, or the <see cref="CameraInfo.Id"/> of a backend entry is what the
///         <c>Capture</c> namespace accepts to open the camera.
///         Enumerating never opens or holds a camera, so it is cheap and can be repeated whenever cameras may have
///         been attached or removed. Opening is a separate step: <see cref="ICameraSource.Open"/> returns a handle
///         that streams until it is disposed, which the <c>Capture</c> namespace manages for you.
///     </para>
///     <para>
///         <b>The extension seam.</b> <see cref="ICameraSource"/> and <see cref="EncodedFrame"/> are the supported
///         way to bring your own cameras, such as a simulated camera, or to test code that uses the library without
///         camera hardware: pass an implementation to the constructors of <see cref="CameraEnumerator"/>,
///         <c>CameraOpener</c>, <c>CameraSnapper</c>, or <c>DaemonServer</c>. Most applications never implement or
///         call them. They stay public because consumers and the test suites of this repository both need them.
///     </para>
///     <para>
///         <b>Thread safety and disposal.</b> The descriptions (<see cref="CameraInfo"/>, <see cref="CameraFormat"/>,
///         and <see cref="EncodedFrame"/>) are immutable values and may be shared freely. A
///         <see cref="CameraEnumerator"/> keeps no state besides its source, so it is as thread-safe as the source.
///         The only thing to dispose is the handle that <see cref="ICameraSource.Open"/> returns; the descriptions
///         and the enumerator need no disposal.
///     </para>
/// </remarks>
/// <example>
///     List the cameras, then choose one by its index and see what it can stream:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Cameras;
///
/// var enumerator = new CameraEnumerator();
/// var cameras = enumerator.Enumerate();
/// for (var index = 0; index < cameras.Count; index++)
/// {
///     // ToString shows the name, the backends that report the camera, and the number of formats.
///     Console.WriteLine($"{index}: {cameras[index]}");
/// }
///
/// if (cameras.Count > 0)
/// {
///     // Find accepts what the Capture namespace accepts: an index, a name, or the Id of a backend entry.
///     var camera = enumerator.Find("0");
///
///     // The formats of a camera are ordered from the largest frame size down, so the first one is the largest.
///     Console.WriteLine(camera.Formats.Count > 0 ? $"Camera 0 streams {camera.Formats[0]}." : "Camera 0 offers no format.");
/// }
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
