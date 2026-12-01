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

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     A background daemon that keeps cameras open for other processes: the client that talks to it, the server that
///     hosts it, and the endpoint that names it.
/// </summary>
/// <remarks>
///     <para>
///         <b>When to use it.</b> Opening a camera takes a second or more, and a process that lives for one picture
///         pays it every time. A daemon pays it once and keeps the camera hot, so any process of the same user can
///         take a picture in a fraction of that time. Choose by what the program does:
///     </para>
///     <list type="table">
///         <listheader>
///             <term>Situation</term>
///             <description>Use</description>
///         </listheader>
///         <item>
///             <term>One process takes many pictures</term>
///             <description>No daemon: <c>CameraOpener</c> and a kept <c>CameraSession</c> (the <c>Capture</c> namespace).</description>
///         </item>
///         <item>
///             <term>One process takes one picture</term>
///             <description>No daemon: <c>CameraSnapper</c> (the <c>Capture</c> namespace).</description>
///         </item>
///         <item>
///             <term>Several short-lived processes take pictures, or an agent runs many commands</term>
///             <description><see cref="DaemonClient"/>, which talks to a running daemon.</description>
///         </item>
///         <item>
///             <term>A program is to be the daemon</term>
///             <description><see cref="DaemonServer"/>, which holds the cameras and answers the clients.</description>
///         </item>
///     </list>
///     <para>
///         <b>Endpoints and instances.</b> A <see cref="DaemonEndpoint"/> names one daemon: there is one per user and
///         instance. The default endpoint uses the instance that the <c>AGENTVISION_INSTANCE</c> environment variable
///         names, or the unnamed default instance; agents that share one machine and one user account must each use
///         their own instance name, or they share one set of open cameras. Client and server must use the same
///         endpoint.
///     </para>
///     <para>
///         <b>Failures.</b> A <see cref="DaemonNotRunningException"/> means that no daemon runs for the endpoint (start one,
///         or capture in process). <see cref="DaemonRequestException"/> means that the daemon understood the request
///         and could not satisfy it; its <see cref="DaemonRequestException.Kind"/> says why (see the
///         <c>Daemon.Protocol</c> namespace) and the daemon keeps running. <see cref="DaemonProtocolException"/> means
///         that client and daemon speak different protocol versions or the answer is unreadable: stop the old daemon and
///         start a new one. <see cref="DaemonException"/> is the base of all of them and also covers connections that
///         time out. Compare <see cref="DaemonClient.ProtocolVersion"/> with the version in
///         <see cref="Protocol.DaemonPingResult.ProtocolVersion"/> to explain a mismatch.
///     </para>
///     <para>
///         <b>Thread safety and disposal.</b> A <see cref="DaemonClient"/> opens a new connection for every call and
///         holds nothing between calls, so one client can be used from any number of threads and needs no disposal.
///         The calls block until the daemon answers or a limit passes. A <see cref="DaemonServer"/> runs once, with
///         <see cref="DaemonServer.RunAsync"/>; canceling the token stops it gracefully, closes every camera, and
///         releases the endpoint. Pictures that the daemon saves are written by the daemon process, so the paths that a
///         client passes must be absolute.
///     </para>
/// </remarks>
/// <example>
///     Use a running daemon from another process: keep a camera hot in it, take a picture, and close the camera.
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Capture;
/// using DemaConsulting.AgentVision.Core.Daemon;
/// using DemaConsulting.AgentVision.Core.Daemon.Protocol;
///
/// // The default endpoint: this user, and the instance named by AGENTVISION_INSTANCE (if set).
/// var client = new DaemonClient();
/// try
/// {
///     var open = client.Open("0");
///     Console.WriteLine($"{open.Camera.Name} streams {open.Camera.Format.Width}x{open.Camera.Format.Height}");
///
///     // The daemon writes the file, so the path must be absolute.
///     var snap = client.Snap(new SnapRequest("0", Path.GetFullPath("frame.png")));
///     Console.WriteLine($"Saved {snap.Outputs[0].Width}x{snap.Outputs[0].Height} to {snap.Outputs[0].Path}");
///
///     client.CloseAll();
/// }
/// catch (DaemonNotRunningException)
/// {
///     Console.WriteLine("No daemon runs: host one with DaemonServer, or capture in process.");
/// }
/// catch (DaemonRequestException ex) when (ex.Kind == DaemonErrorKind.CameraOpen)
/// {
///     Console.WriteLine($"The daemon could not open the camera: {ex.Message}");
/// }
/// ]]></code>
///     Host a daemon in the current process until the token is canceled or a client asks it to shut down:
///     <code language="csharp"><![CDATA[
/// using DemaConsulting.AgentVision.Core.Daemon;
///
/// var server = DaemonServer.CreateForDeviceCameras();
/// var outcome = await server.RunAsync(cancellationToken);
/// Console.WriteLine(outcome == DaemonRunOutcome.AlreadyRunning ? "Another daemon runs." : "The daemon stopped.");
/// ]]></code>
/// </example>
internal static class NamespaceDoc
{
}
