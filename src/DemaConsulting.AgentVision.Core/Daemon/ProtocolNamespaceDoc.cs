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

namespace DemaConsulting.AgentVision.Core.Daemon.Protocol;

/// <summary>
///     The answers that a daemon gives to a client, and the kinds of failure that it reports.
/// </summary>
/// <remarks>
///     <para>
///         <b>When to use it.</b> These are the results of the <see cref="DaemonClient"/> calls: a
///         <see cref="DaemonPingResult"/> from <c>Ping</c>, a <see cref="DaemonStatusResult"/> from <c>GetStatus</c>, a
///         <see cref="DaemonOpenResult"/> from <c>Open</c>, a <see cref="DaemonCloseResult"/> from <c>Close</c>,
///         <c>CloseAll</c>, and <c>Shutdown</c>, and a <see cref="Capture.SnapResult"/> from <c>Snap</c>. A program
///         reads them and reacts to <see cref="DaemonErrorKind"/>, which <see cref="DaemonRequestException"/> carries
///         when the daemon refuses a request. The wire format that carries them (the JSON lines, the request and
///         response envelopes) is an implementation detail of the library and is not part of its public API.
///     </para>
///     <para>
///         <b>Thread safety.</b> Every type here is an immutable record or an enumeration, so a result may be shared
///         between threads and kept for as long as needed. Nothing here needs disposal.
///     </para>
/// </remarks>
/// <example>
///     React to the kind of a failed request and read the answer of a snapshot:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
/// using DemaConsulting.AgentVision.Core.Daemon;
/// using DemaConsulting.AgentVision.Core.Daemon.Protocol;
/// using DemaConsulting.AgentVision.Core.Imaging;
///
/// try
/// {
///     SnapResult snap = new DaemonClient().Snap(new SnapRequest("0", Path.GetFullPath("frame.png")));
///     SavedImageInfo saved = snap.Outputs[0];
///     Console.WriteLine($"{saved.Width}x{saved.Height} of {saved.SourceWidth}x{saved.SourceHeight}; opened now: {snap.Frames[0].OpenedNow}");
/// }
/// catch (DaemonRequestException ex)
/// {
///     Console.WriteLine(ex.Kind switch
///     {
///         DaemonErrorKind.CameraNotFound => $"No such camera: {ex.Message}",
///         DaemonErrorKind.CameraOpen => $"The camera cannot be opened: {ex.Message}",
///         _ => ex.Message
///     });
/// }
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
