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
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;
using DemaConsulting.AgentVision.Core.Imaging;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     One request of a client to the daemon: a command and the flat set of options that any command may use.
/// </summary>
/// <remarks>
///     The first two members, <see cref="Version"/> and <see cref="Command"/>, are the frozen envelope: every
///     version of the protocol keeps them, which is why <c>ping</c> and <c>shutdown</c> work between versions.
///     Every other member is optional and a command ignores the ones it does not use. Unknown members in the JSON
///     are ignored, so a newer client can add options without breaking an older daemon.
/// </remarks>
internal sealed record DaemonRequest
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
    ///     Gets the files to write for <c>snap</c>, each with its own region, scale, and grid, all made from one frame.
    /// </summary>
    public IReadOnlyList<DaemonOutputRequest>? Outputs { get; init; }

    /// <summary>
    ///     Gets the requested capture width for <c>open</c> and <c>snap</c>, or <see langword="null"/> for no preference.
    /// </summary>
    /// <remarks>
    ///     The capture format is decided when the camera is opened; the request has no effect on a camera that is
    ///     already open (a <c>snap</c> then reports the conflict in <see cref="SnapResult.RequestedFormat"/>).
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
///     One file of a <c>snap</c> request: the absolute path and the options for this file.
/// </summary>
/// <remarks>
///     <see cref="Crop"/>, <see cref="Region"/>, and <see cref="Cells"/> are alternative ways to name the region (at
///     most one); <see cref="MaxSize"/> and <see cref="Scale"/> are alternative ways to scale (at most one).
/// </remarks>
internal sealed record DaemonOutputRequest
{
    /// <summary>Gets the absolute path of the picture file.</summary>
    public string? Path { get; init; }

    /// <summary>Gets the region to keep, in pixels, or <see langword="null"/> for none.</summary>
    public CropRectangle? Crop { get; init; }

    /// <summary>Gets the region to keep, as fractions of the frame, or <see langword="null"/> for none.</summary>
    public DaemonFractionRegion? Region { get; init; }

    /// <summary>Gets the region to keep, as grid cells such as <c>C3</c> or <c>C3:D4</c>, or <see langword="null"/> for none.</summary>
    public string? Cells { get; init; }

    /// <summary>Gets the longest side in pixels that the picture is scaled down to, or <see langword="null"/> for no limit.</summary>
    public int? MaxSize { get; init; }

    /// <summary>Gets the factor, above 0 and at most 1, by which the picture is scaled, or <see langword="null"/> for none.</summary>
    public double? Scale { get; init; }

    /// <summary>Gets a value that says that the grid and the cell names are drawn over the picture.</summary>
    public bool? Grid { get; init; }

    /// <summary>Gets the size of the grid as <c>CxR</c> text such as <c>8x6</c>, or <see langword="null"/> for the default grid.</summary>
    public string? GridSize { get; init; }
}

/// <summary>
///     A region of the picture in fractions of the frame, as it travels in a request.
/// </summary>
/// <param name="X">The left edge as a fraction of the width.</param>
/// <param name="Y">The top edge as a fraction of the height.</param>
/// <param name="Width">The width as a fraction of the width of the frame.</param>
/// <param name="Height">The height as a fraction of the height of the frame.</param>
internal sealed record DaemonFractionRegion(double X, double Y, double Width, double Height);

/// <summary>
///     A failure as it travels in a response: a kind and a message.
/// </summary>
/// <remarks>
///     The kind travels as text so that a client that is older than the daemon can still read an error of a kind
///     it does not know; <see cref="ErrorKind"/> maps the text to the enumeration.
/// </remarks>
/// <param name="Kind">The kind as text: the name of a <see cref="DaemonErrorKind"/> with a lower-case first letter.</param>
/// <param name="Message">The message for a person: it names the camera or file and says what to do.</param>
internal sealed record DaemonError(string Kind, string Message)
{
    /// <summary>
    ///     Gets the kind as the enumeration; <see cref="DaemonErrorKind.Internal"/> when the text is not a known kind.
    /// </summary>
    [JsonIgnore]
    public DaemonErrorKind ErrorKind
    {
        get
        {
            // Only the documented wire names count; Enum.TryParse would also accept numbers such as "0"
            var match = Enum.GetValues<DaemonErrorKind>()
                .Where(candidate => string.Equals(Kind, WireName(candidate), StringComparison.OrdinalIgnoreCase))
                .Select(candidate => (DaemonErrorKind?)candidate)
                .FirstOrDefault();
            return match ?? DaemonErrorKind.Internal;
        }
    }

    /// <summary>
    ///     Creates an error from a kind and a message.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="message">The message for a person.</param>
    /// <returns>The error, with the kind written the way it travels on the wire.</returns>
    public static DaemonError Create(DaemonErrorKind kind, string message) =>
        new(WireName(kind), message);

    /// <summary>
    ///     Gets the name of a kind as it travels on the wire: the enumeration name with a lower-case first letter.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The wire name.</returns>
    private static string WireName(DaemonErrorKind kind) =>
        JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());
}

/// <summary>
///     One response of the daemon: success with at most one payload, or a failure.
/// </summary>
/// <remarks>
///     <see cref="Version"/>, <see cref="Ok"/>, and <see cref="Error"/> are the frozen envelope. Exactly the payload
///     that belongs to the command is set on success; the others are absent from the JSON.
/// </remarks>
internal sealed record DaemonResponse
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
    public SnapResult? Snap { get; init; }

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
internal static class DaemonProtocol
{
    /// <summary>
    ///     The version of the protocol that this library speaks.
    /// </summary>
    /// <remarks>
    ///     Version 3 replaced the single output of <c>snap</c> (the request members <c>output</c>, <c>crop</c>,
    ///     <c>region</c>, <c>cells</c>, <c>maxSize</c>, <c>scale</c>, <c>grid</c>, and <c>gridSize</c>) by a list
    ///     <c>outputs</c> of files that carry those members each, all made from one frame, allowed the camera
    ///     <c>all</c> (one composed picture of every open camera), and changed the answer to <c>outputs</c>
    ///     (<c>path</c>, <c>width</c>, <c>height</c>, <c>meanBrightness</c>, and for one frame <c>region</c>,
    ///     <c>sourceWidth</c>, and <c>sourceHeight</c>), <c>frames</c> (camera, size, <c>sequence</c>,
    ///     <c>capturedAt</c>, <c>openedNow</c>), and <c>requestedFormat</c>. Version 2 renamed the request members
    ///     <c>width</c> and <c>height</c> to <c>captureWidth</c> and
    ///     <c>captureHeight</c> (the capture format is an open-time decision). A daemon and a client of different
    ///     versions refuse each other with a message that says to stop and start the daemon.
    /// </remarks>
    public const int ProtocolVersion = 3;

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

            if (!TryGetMember(root, "v", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version))
            {
                throw new DaemonProtocolException("The request has no numeric protocol version 'v'.");
            }

            if (!TryGetMember(root, "cmd", out var commandElement)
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
    /// <exception cref="DaemonProtocolException">
    ///     Thrown when the line is empty, is not a JSON object, lacks the numeric <c>v</c> or the boolean <c>ok</c>,
    ///     has members of the wrong type, or reports a failure (<c>ok</c> false) without an <c>error</c>.
    /// </exception>
    public static DaemonResponse ParseResponse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (string.IsNullOrWhiteSpace(line))
        {
            throw new DaemonProtocolException("The daemon sent an empty response.");
        }

        try
        {
            // The envelope is required: a response without it is not a response, however well it deserializes
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new DaemonProtocolException("The daemon sent a response that is not a JSON object.");
            }

            if (!TryGetMember(root, "v", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out _))
            {
                throw new DaemonProtocolException("The daemon sent a response without a numeric protocol version 'v'.");
            }

            if (!TryGetMember(root, "ok", out var okElement)
                || okElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new DaemonProtocolException("The daemon sent a response without the boolean 'ok'.");
            }

            var response = root.Deserialize<DaemonResponse>(JsonOptions)
                           ?? throw new DaemonProtocolException("The daemon sent an empty response.");
            if (!response.Ok && response.Error == null)
            {
                throw new DaemonProtocolException("The daemon reported a failure without an 'error'.");
            }

            return response;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            // An argument exception comes from a camera format or camera description that the daemon described with
            // values that no camera can have (for example a size of zero)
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
                || !TryGetMember(root, "v", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out version)
                || !TryGetMember(root, "ok", out var okElement)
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
    ///     Finds a member of an envelope object by name, ignoring letter case like the serializer does.
    /// </summary>
    /// <param name="root">The JSON object.</param>
    /// <param name="name">The wire name of the member (lower case).</param>
    /// <param name="value">The value of the member, when found.</param>
    /// <returns><see langword="true"/> when the object has the member in any letter case.</returns>
    /// <remarks>
    ///     The envelope is inspected by hand (it must be readable for any version), while the payload is read by the
    ///     serializer, whose options ignore the case of names. Both use the same rule, so a line is never accepted by
    ///     one and refused by the other. An exact match wins over a match in another case.
    /// </remarks>
    private static bool TryGetMember(JsonElement root, string name, out JsonElement value)
    {
        if (root.TryGetProperty(name, out value))
        {
            return true;
        }

        var match = root.EnumerateObject()
            .Where(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(property => (JsonElement?)property.Value)
            .FirstOrDefault();
        value = match ?? default;
        return match != null;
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
