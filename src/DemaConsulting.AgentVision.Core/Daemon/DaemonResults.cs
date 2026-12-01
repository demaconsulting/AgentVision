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

using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Daemon.Protocol;

/// <summary>
///     The kinds of failure that the daemon reports to a client.
/// </summary>
/// <remarks>
///     The kind is what a program reacts to; the message that travels with it is for a person. On the wire the kind
///     is its name with a lower-case first letter (for example <c>cameraNotFound</c>), and a client that does not
///     know a kind treats it as <see cref="Internal"/>.
/// </remarks>
public enum DaemonErrorKind
{
    /// <summary>No camera matches the selector, or the camera is not open.</summary>
    CameraNotFound,

    /// <summary>The camera could not be opened or started.</summary>
    CameraOpen,

    /// <summary>The camera stopped delivering frames, or was closed while the request ran.</summary>
    CameraDisconnected,

    /// <summary>The camera delivered no frame in time.</summary>
    CameraTimeout,

    /// <summary>The request is malformed, incomplete, or has invalid values.</summary>
    InvalidRequest,

    /// <summary>A file could not be written, or its folder does not exist.</summary>
    Io,

    /// <summary>The frame could not be decoded into a picture.</summary>
    Image,

    /// <summary>The request uses a protocol version that the daemon does not speak.</summary>
    ProtocolVersion,

    /// <summary>The daemon failed in an unexpected way. The daemon keeps running.</summary>
    Internal
}

/// <summary>
///     A camera as the daemon reports it.
/// </summary>
/// <param name="Index">The index of the camera in the daemon's latest camera list, or <see langword="null"/> when it is not in it.</param>
/// <param name="Id">The identifier of the camera.</param>
/// <param name="Name">The name of the camera.</param>
/// <param name="Backend">The capture backend that reports the camera.</param>
/// <param name="Format">The format that the camera streams in.</param>
public sealed record DaemonCameraSummary(int? Index, string Id, string Name, string Backend, CameraFormat Format);

/// <summary>
///     The answer to <c>ping</c>: who runs the daemon and since when.
/// </summary>
/// <param name="ProtocolVersion">The protocol version that the daemon speaks.</param>
/// <param name="ProcessId">The operating system process id of the daemon.</param>
/// <param name="StartedAt">The time at which the daemon started.</param>
public sealed record DaemonPingResult(int ProtocolVersion, int ProcessId, DateTimeOffset StartedAt);

/// <summary>
///     One open camera in the answer to <c>status</c>.
/// </summary>
/// <param name="Camera">The camera and the format that it streams in.</param>
/// <param name="OpenedAt">The time at which the camera started streaming.</param>
/// <param name="FramesReceived">The number of frames that the camera has delivered since it was opened.</param>
/// <param name="LastFrameAgeSeconds">The age of the latest served frame in seconds, or <see langword="null"/> before the first one.</param>
/// <param name="State"><c>starting</c> before the first frame, <c>streaming</c>, or <c>stale</c> when the camera stopped delivering.</param>
public sealed record DaemonCameraStatus(
    DaemonCameraSummary Camera,
    DateTimeOffset OpenedAt,
    long FramesReceived,
    double? LastFrameAgeSeconds,
    string State);

/// <summary>
///     The answer to <c>status</c>: the daemon and every camera that it holds open.
/// </summary>
/// <param name="ProtocolVersion">The protocol version that the daemon speaks.</param>
/// <param name="ProcessId">The operating system process id of the daemon.</param>
/// <param name="StartedAt">The time at which the daemon started.</param>
/// <param name="Cameras">The open cameras, ordered by index; empty when none is open.</param>
public sealed record DaemonStatusResult(
    int ProtocolVersion,
    int ProcessId,
    DateTimeOffset StartedAt,
    IReadOnlyList<DaemonCameraStatus> Cameras);

/// <summary>
///     The answer to <c>open</c>: the camera that is now open.
/// </summary>
/// <param name="Camera">The camera and the format that it streams in.</param>
/// <param name="AlreadyOpen"><see langword="true"/> when the camera was open before, so that the options of the request were ignored.</param>
public sealed record DaemonOpenResult(DaemonCameraSummary Camera, bool AlreadyOpen);

/// <summary>
///     The answer to <c>close</c> and <c>shutdown</c>: the cameras that were closed.
/// </summary>
/// <param name="Closed">The cameras that were closed; empty when none was open.</param>
public sealed record DaemonCloseResult(IReadOnlyList<DaemonCameraSummary> Closed);

/// <summary>
///     The answer to <c>snap</c>: the file that was written.
/// </summary>
/// <param name="OutputPath">The file that was written, as it was requested.</param>
/// <param name="Width">The width of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="Height">The height of the saved picture in pixels, after region, scale, and grid.</param>
/// <param name="SourceWidth">The width in pixels of the full frame that the picture was made from.</param>
/// <param name="SourceHeight">The height in pixels of the full frame that the picture was made from.</param>
/// <param name="Region">The region of the full frame that the picture shows, in full-frame pixels.</param>
/// <param name="MeanBrightness">
///     The mean brightness of the saved picture from 0 (black) to 1 (white), measured before the grid was drawn, as in
///     <see cref="Capture.SnapResult.MeanBrightness"/>; test it with <see cref="CameraImage.IsDark(double)"/>.
/// </param>
/// <param name="Camera">The camera that was used and the format that it streams in.</param>
/// <param name="OpenedNow"><see langword="true"/> when the snap had to open the camera first, so it was slow.</param>
/// <param name="RequestedFormat">
///     The format that the request would have opened the camera with, set only when the camera was already open in
///     another format (so the request's capture options were ignored and <paramref name="Camera"/> shows the open
///     format); <see langword="null"/> otherwise.
/// </param>
public sealed record DaemonSnapResult(
    string OutputPath,
    int Width,
    int Height,
    int SourceWidth,
    int SourceHeight,
    CropRectangle Region,
    double MeanBrightness,
    DaemonCameraSummary Camera,
    bool OpenedNow,
    CameraFormat? RequestedFormat = null);
