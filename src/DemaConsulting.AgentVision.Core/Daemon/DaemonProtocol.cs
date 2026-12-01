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

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Daemon;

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
///     One request of a client to the daemon: a command and the flat set of options that any command may use.
/// </summary>
/// <remarks>
///     The first two members, <see cref="Version"/> and <see cref="Command"/>, are the frozen envelope: every
///     version of the protocol keeps them, which is why <c>ping</c> and <c>shutdown</c> work between versions.
///     Every other member is optional and a command ignores the ones it does not use. Unknown members in the JSON
///     are ignored, so a newer client can add options without breaking an older daemon.
/// </remarks>
public sealed record DaemonRequest
{
    /// <summary>
    ///     Gets the protocol version of the sender; <see cref="DaemonProtocol.ProtocolVersion"/> by default.
    /// </summary>
    [JsonPropertyName("v")]
    public int Version { get; init; } = DaemonProtocol.ProtocolVersion;

    /// <summary>
    ///     Gets the command: one of the <c>DaemonProtocol</c> command names.
    /// </summary>
    [JsonPropertyName("cmd")]
    public string Command { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the camera selector (index, identifier, or name) for <c>open</c>, <c>close</c>, and <c>snap</c>.
    /// </summary>
    public string? Camera { get; init; }

    /// <summary>
    ///     Gets the absolute path of the picture file for <c>snap</c>.
    /// </summary>
    public string? Output { get; init; }

    /// <summary>
    ///     Gets the region of the picture to keep, in pixels, for <c>snap</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    ///     <see cref="Crop"/>, <see cref="Region"/>, and <see cref="Cells"/> are alternative ways to name the region:
    ///     at most one may be given.
    /// </remarks>
    public CropRectangle? Crop { get; init; }

    /// <summary>
    ///     Gets the region of the picture to keep, as fractions of the frame, for <c>snap</c>, or
    ///     <see langword="null"/> for none.
    /// </summary>
    public DaemonFractionRegion? Region { get; init; }

    /// <summary>
    ///     Gets the region of the picture to keep, as grid cells such as <c>C3</c> or <c>C3:D4</c>, for <c>snap</c>,
    ///     or <see langword="null"/> for none.
    /// </summary>
    public string? Cells { get; init; }

    /// <summary>
    ///     Gets the longest side in pixels that the picture is scaled down to for <c>snap</c>, or
    ///     <see langword="null"/> for no limit. Exclusive with <see cref="Scale"/>.
    /// </summary>
    public int? MaxSize { get; init; }

    /// <summary>
    ///     Gets the factor, above 0 and at most 1, by which the picture is scaled for <c>snap</c>, or
    ///     <see langword="null"/> for none. Exclusive with <see cref="MaxSize"/>.
    /// </summary>
    public double? Scale { get; init; }

    /// <summary>
    ///     Gets a value that says that <c>snap</c> draws the grid and the cell names over the picture.
    /// </summary>
    public bool? Grid { get; init; }

    /// <summary>
    ///     Gets the size of the grid as <c>CxR</c> text such as <c>8x6</c> for <c>snap</c>, or
    ///     <see langword="null"/> for the default grid.
    /// </summary>
    public string? GridSize { get; init; }

    /// <summary>
    ///     Gets the requested capture width for <c>open</c> and <c>snap</c>, or <see langword="null"/> for no preference.
    /// </summary>
    /// <remarks>
    ///     The capture format is decided when the camera is opened; the request has no effect on a camera that is
    ///     already open (a <c>snap</c> then reports the conflict in <see cref="DaemonSnapResult.RequestedFormat"/>).
    /// </remarks>
    public int? CaptureWidth { get; init; }

    /// <summary>
    ///     Gets the requested capture height for <c>open</c> and <c>snap</c>, or <see langword="null"/> for no preference.
    /// </summary>
    public int? CaptureHeight { get; init; }

    /// <summary>
    ///     Gets the requested frame rate for <c>open</c> and <c>snap</c>, or <see langword="null"/> for no preference.
    /// </summary>
    [JsonPropertyName("fps")]
    public double? FramesPerSecond { get; init; }

    /// <summary>
    ///     Gets the warm-up in milliseconds for <c>open</c> and <c>snap</c>, or <see langword="null"/> for the default.
    /// </summary>
    [JsonPropertyName("warmupMs")]
    public int? WarmUpMilliseconds { get; init; }

    /// <summary>
    ///     Gets a value that says that <c>close</c> applies to every open camera.
    /// </summary>
    public bool? All { get; init; }
}

/// <summary>
///     A region of the picture in fractions of the frame, as it travels in a request.
/// </summary>
/// <param name="X">The left edge as a fraction of the width.</param>
/// <param name="Y">The top edge as a fraction of the height.</param>
/// <param name="Width">The width as a fraction of the width of the frame.</param>
/// <param name="Height">The height as a fraction of the height of the frame.</param>
public sealed record DaemonFractionRegion(double X, double Y, double Width, double Height);

/// <summary>
///     A failure as it travels in a response: a kind and a message.
/// </summary>
/// <remarks>
///     The kind travels as text so that a client that is older than the daemon can still read an error of a kind
///     it does not know; <see cref="ErrorKind"/> maps the text to the enumeration.
/// </remarks>
/// <param name="Kind">The kind as text: the name of a <see cref="DaemonErrorKind"/> with a lower-case first letter.</param>
/// <param name="Message">The message for a person: it names the camera or file and says what to do.</param>
public sealed record DaemonError(string Kind, string Message)
{
    /// <summary>
    ///     Gets the kind as the enumeration; <see cref="DaemonErrorKind.Internal"/> when the text is not a known kind.
    /// </summary>
    [JsonIgnore]
    public DaemonErrorKind ErrorKind =>
        Enum.TryParse<DaemonErrorKind>(Kind, ignoreCase: true, out var kind) && Enum.IsDefined(kind)
            ? kind
            : DaemonErrorKind.Internal;

    /// <summary>
    ///     Creates an error from a kind and a message.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="message">The message for a person.</param>
    /// <returns>The error, with the kind written the way it travels on the wire.</returns>
    public static DaemonError Create(DaemonErrorKind kind, string message) =>
        new(JsonNamingPolicy.CamelCase.ConvertName(kind.ToString()), message);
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
    DaemonCameraSummary Camera,
    bool OpenedNow,
    CameraFormat? RequestedFormat = null);

/// <summary>
///     One response of the daemon: success with at most one payload, or a failure.
/// </summary>
/// <remarks>
///     <see cref="Version"/>, <see cref="Ok"/>, and <see cref="Error"/> are the frozen envelope. Exactly the payload
///     that belongs to the command is set on success; the others are absent from the JSON.
/// </remarks>
public sealed record DaemonResponse
{
    /// <summary>
    ///     Gets the protocol version of the sender; <see cref="DaemonProtocol.ProtocolVersion"/> by default.
    /// </summary>
    [JsonPropertyName("v")]
    public int Version { get; init; } = DaemonProtocol.ProtocolVersion;

    /// <summary>
    ///     Gets a value that says that the request succeeded.
    /// </summary>
    public bool Ok { get; init; }

    /// <summary>
    ///     Gets the failure, or <see langword="null"/> on success.
    /// </summary>
    public DaemonError? Error { get; init; }

    /// <summary>Gets the answer to <c>ping</c>.</summary>
    public DaemonPingResult? Ping { get; init; }

    /// <summary>Gets the answer to <c>status</c>.</summary>
    public DaemonStatusResult? Status { get; init; }

    /// <summary>Gets the answer to <c>open</c>.</summary>
    public DaemonOpenResult? Open { get; init; }

    /// <summary>Gets the answer to <c>close</c> and <c>shutdown</c>.</summary>
    public DaemonCloseResult? Close { get; init; }

    /// <summary>Gets the answer to <c>snap</c>.</summary>
    public DaemonSnapResult? Snap { get; init; }

    /// <summary>
    ///     Creates a failure response.
    /// </summary>
    /// <param name="kind">The kind of failure.</param>
    /// <param name="message">The message for a person.</param>
    /// <returns>The response with <see cref="Ok"/> false and the error set.</returns>
    public static DaemonResponse Failure(DaemonErrorKind kind, string message) =>
        new() { Ok = false, Error = DaemonError.Create(kind, message) };
}

/// <summary>
///     The wire protocol between a client and the daemon: command names, the version, and how requests and
///     responses become JSON lines on a stream.
/// </summary>
/// <remarks>
///     <para>
///         One connection carries one request and one response, each one JSON object on one line (UTF-8, ended by
///         a line feed). The format is easy to produce and read from any language and can be tested without a
///         pipe. A line may not be longer than <see cref="MaxLineBytes"/>, so a broken or hostile peer cannot make
///         the daemon allocate without bound.
///     </para>
///     <para>
///         The version is a single integer. The envelope (<c>v</c> and <c>cmd</c> in a request, <c>v</c>,
///         <c>ok</c>, and <c>error</c> in a response) never changes, and <c>ping</c> and <c>shutdown</c> are accepted
///         at any version, so that a daemon of another version can always be recognized and stopped.
///     </para>
///     <para>
///         The type is stateless and thread-safe.
///     </para>
/// </remarks>
public static class DaemonProtocol
{
    /// <summary>
    ///     The version of the protocol that this library speaks.
    /// </summary>
    /// <remarks>
    ///     Version 2 renamed the request members <c>width</c> and <c>height</c> to <c>captureWidth</c> and
    ///     <c>captureHeight</c> (the capture format is an open-time decision), added the output members <c>region</c>,
    ///     <c>cells</c>, <c>maxSize</c>, <c>scale</c>, <c>grid</c>, and <c>gridSize</c> next to <c>crop</c> to the
    ///     request of <c>snap</c>, and added <c>sourceWidth</c>, <c>sourceHeight</c>, <c>region</c>, and
    ///     <c>requestedFormat</c> to its answer. A daemon and a client of different versions refuse each other with a
    ///     message that says to stop and start the daemon.
    /// </remarks>
    public const int ProtocolVersion = 2;

    /// <summary>
    ///     The longest line, in bytes without the line feed, that is read or written.
    /// </summary>
    public const int MaxLineBytes = 64 * 1024;

    /// <summary>The command that asks whether a daemon answers.</summary>
    public const string PingCommand = "ping";

    /// <summary>The command that asks for the daemon and its open cameras.</summary>
    public const string StatusCommand = "status";

    /// <summary>The command that opens a camera and keeps it hot.</summary>
    public const string OpenCommand = "open";

    /// <summary>The command that closes one camera, or all of them.</summary>
    public const string CloseCommand = "close";

    /// <summary>The command that saves one picture of a camera, opening it first when it is not open.</summary>
    public const string SnapCommand = "snap";

    /// <summary>The command that closes every camera and stops the daemon.</summary>
    public const string ShutdownCommand = "shutdown";

    /// <summary>
    ///     The number of bytes that are read from a stream at a time.
    /// </summary>
    private const int ReadChunkBytes = 4096;

    /// <summary>
    ///     The JSON options of the protocol: camel-case names, case-insensitive reading, no null members, no
    ///     indentation (a line must not contain a line feed), and a relaxed encoder so that paths stay readable.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    /// <summary>
    ///     Says whether a command is accepted at any protocol version.
    /// </summary>
    /// <param name="command">The command name.</param>
    /// <returns><see langword="true"/> for <c>ping</c> and <c>shutdown</c>.</returns>
    public static bool IsVersionExempt(string command) =>
        command == PingCommand || command == ShutdownCommand;

    /// <summary>
    ///     Writes a request as one line of JSON.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The JSON text, without a line feed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is null.</exception>
    public static string Serialize(DaemonRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return JsonSerializer.Serialize(request, JsonOptions);
    }

    /// <summary>
    ///     Writes a response as one line of JSON.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <returns>The JSON text, without a line feed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="response"/> is null.</exception>
    public static string Serialize(DaemonResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return JsonSerializer.Serialize(response, JsonOptions);
    }

    /// <summary>
    ///     Reads a request from a line of JSON.
    /// </summary>
    /// <param name="line">The line, without a line feed.</param>
    /// <returns>
    ///     The request. When its version is not <see cref="ProtocolVersion"/> and the command is not exempt, only the
    ///     envelope is filled, because the other members may mean something else in that version.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="line"/> is null.</exception>
    /// <exception cref="DaemonProtocolException">
    ///     Thrown when the line is empty, is not a JSON object, lacks the numeric <c>v</c> or the text <c>cmd</c>, or
    ///     has members of the wrong type.
    /// </exception>
    /// <remarks>
    ///     Whether the command exists and whether its options are complete is the business of the request handler,
    ///     which can answer with a precise error; the protocol only guarantees a well-formed envelope.
    /// </remarks>
    public static DaemonRequest ParseRequest(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (string.IsNullOrWhiteSpace(line))
        {
            throw new DaemonProtocolException("The request is empty. Send one JSON object per line.");
        }

        try
        {
            // Read the envelope first: only a matching version (or an exempt command) may be read in full
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new DaemonProtocolException("The request must be a JSON object.");
            }

            if (!root.TryGetProperty("v", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version))
            {
                throw new DaemonProtocolException("The request has no numeric protocol version 'v'.");
            }

            if (!root.TryGetProperty("cmd", out var commandElement)
                || commandElement.ValueKind != JsonValueKind.String
                || string.IsNullOrEmpty(commandElement.GetString()))
            {
                throw new DaemonProtocolException("The request has no command 'cmd'.");
            }

            var command = commandElement.GetString()!;
            if (version != ProtocolVersion && !IsVersionExempt(command))
            {
                return new DaemonRequest { Version = version, Command = command };
            }

            return root.Deserialize<DaemonRequest>(JsonOptions)
                   ?? throw new DaemonProtocolException("The request is empty.");
        }
        catch (JsonException exception)
        {
            throw new DaemonProtocolException($"The request is not valid: {exception.Message}", exception);
        }
    }

    /// <summary>
    ///     Reads a response from a line of JSON.
    /// </summary>
    /// <param name="line">The line, without a line feed.</param>
    /// <returns>The response.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="line"/> is null.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the line is empty or is not a valid response.</exception>
    public static DaemonResponse ParseResponse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (string.IsNullOrWhiteSpace(line))
        {
            throw new DaemonProtocolException("The daemon sent an empty response.");
        }

        try
        {
            return JsonSerializer.Deserialize<DaemonResponse>(line, JsonOptions)
                   ?? throw new DaemonProtocolException("The daemon sent an empty response.");
        }
        catch (JsonException exception)
        {
            throw new DaemonProtocolException($"The daemon sent a response that cannot be read: {exception.Message}", exception);
        }
    }

    /// <summary>
    ///     Reads only the frozen envelope of a response, which every protocol version shares.
    /// </summary>
    /// <param name="line">The line, without a line feed.</param>
    /// <param name="version">The protocol version of the sender, when the line is a valid envelope.</param>
    /// <param name="ok">Whether the response reports success, when the line is a valid envelope.</param>
    /// <returns><see langword="true"/> when the line has a numeric <c>v</c> and a boolean <c>ok</c>.</returns>
    /// <remarks>
    ///     A client uses it to stop a daemon of another version: the payload of that version may not be readable,
    ///     but the envelope always is.
    /// </remarks>
    public static bool TryReadEnvelope(string line, out int version, out bool ok)
    {
        version = 0;
        ok = false;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("v", out var versionElement)
                || !versionElement.TryGetInt32(out version)
                || !root.TryGetProperty("ok", out var okElement)
                || okElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return false;
            }

            ok = okElement.GetBoolean();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Writes one line to a stream and flushes it.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="line">The text of the line, without a line feed.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="line"/> is null.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the line is longer than <see cref="MaxLineBytes"/> or contains a line feed.</exception>
    /// <exception cref="IOException">Thrown when the peer is gone.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    public static async Task WriteLineAsync(Stream stream, string line, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(line);
        if (line.Contains('\n'))
        {
            throw new DaemonProtocolException("A protocol line must not contain a line feed.");
        }

        var bytes = Encoding.UTF8.GetBytes(line + "\n");
        if (bytes.Length - 1 > MaxLineBytes)
        {
            throw new DaemonProtocolException($"The line is longer than the limit of {MaxLineBytes} bytes.");
        }

        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     Reads one line from a stream.
    /// </summary>
    /// <param name="stream">The stream to read from.</param>
    /// <param name="cancellationToken">Cancels the read; a timeout is a token that cancels itself.</param>
    /// <returns>The text of the line without its line feed, or <see langword="null"/> when the stream ended before any byte.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="DaemonProtocolException">Thrown when the line is longer than <see cref="MaxLineBytes"/>.</exception>
    /// <exception cref="IOException">Thrown when the peer is gone.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    /// <remarks>
    ///     Bytes after the line feed are dropped: a connection carries one request. A line that is too long is read
    ///     to its end and thrown away without being kept, so the peer can finish writing and read the error; the
    ///     read is bounded by the token, not by memory.
    /// </remarks>
    public static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var chunk = new byte[ReadChunkBytes];
        using var line = new MemoryStream();
        var overflow = false;

        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
            var newline = read == 0 ? -1 : Array.IndexOf(chunk, (byte)'\n', 0, read);
            var take = newline >= 0 ? newline : read;

            // Keep the bytes of the line until the limit is passed; after that only look for the end of the line
            if (!overflow)
            {
                if (line.Length + take > MaxLineBytes)
                {
                    overflow = true;
                }
                else
                {
                    await line.WriteAsync(chunk.AsMemory(0, take), cancellationToken).ConfigureAwait(false);
                }
            }

            // The line ends at a line feed, or at the end of the stream
            if (newline >= 0 || read == 0)
            {
                if (overflow)
                {
                    throw new DaemonProtocolException($"The line is longer than the limit of {MaxLineBytes} bytes.");
                }

                if (read == 0 && line.Length == 0)
                {
                    return null;
                }

                return Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length).TrimEnd('\r');
            }
        }
    }
}
