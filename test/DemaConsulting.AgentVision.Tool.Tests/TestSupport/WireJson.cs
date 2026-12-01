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
using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Daemon.Protocol;

namespace DemaConsulting.AgentVision.Tool.Tests.TestSupport;

/// <summary>
///     Raw JSON lines of the daemon protocol, for tests that play the daemon or inspect what a command sent.
/// </summary>
/// <remarks>
///     The protocol types of the library are internal, and the tool must work against any daemon that speaks the
///     documented wire format, so these tests speak the wire format directly: one JSON object per line, UTF-8,
///     camel-case member names, absent members for null. The public answer records serialize the way the library
///     writes them, so a scripted answer is the same text that a real daemon would send.
/// </remarks>
internal static class WireJson
{
    /// <summary>
    ///     The serializer options of the wire format.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    /// <summary>
    ///     Creates the line of a successful response with one payload.
    /// </summary>
    /// <param name="payloadName">The name of the payload member: <c>ping</c>, <c>status</c>, <c>open</c>, <c>close</c>, or <c>snap</c>.</param>
    /// <param name="payload">The answer record.</param>
    /// <param name="version">The protocol version of the sender; the version of this library by default.</param>
    /// <returns>The JSON text of the response, without a line feed.</returns>
    public static string Success(string payloadName, object payload, int version = DaemonClient.ProtocolVersion) =>
        JsonSerializer.Serialize(
            new Dictionary<string, object> { ["v"] = version, ["ok"] = true, [payloadName] = payload },
            Options);

    /// <summary>
    ///     Creates the line of a failed response.
    /// </summary>
    /// <param name="kind">The kind of failure.</param>
    /// <param name="message">The message for a person.</param>
    /// <param name="version">The protocol version of the sender; the version of this library by default.</param>
    /// <returns>The JSON text of the response, without a line feed.</returns>
    public static string Failure(DaemonErrorKind kind, string message, int version = DaemonClient.ProtocolVersion) =>
        JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["v"] = version,
                ["ok"] = false,
                ["error"] = new Dictionary<string, string>
                {
                    ["kind"] = JsonNamingPolicy.CamelCase.ConvertName(kind.ToString()),
                    ["message"] = message
                }
            },
            Options);

    /// <summary>
    ///     Reads the path of the first output of a snap request line.
    /// </summary>
    /// <param name="requestLine">The JSON text of a request.</param>
    /// <returns>The output path, or <see langword="null"/> when the request has none.</returns>
    public static string? Output(string requestLine)
    {
        using var document = JsonDocument.Parse(requestLine);
        return document.RootElement.TryGetProperty("outputs", out var outputs)
               && outputs.ValueKind == JsonValueKind.Array
               && outputs.GetArrayLength() > 0
               && outputs[0].TryGetProperty("path", out var path)
            ? path.GetString()
            : null;
    }

    /// <summary>
    ///     Reads one line from a stream.
    /// </summary>
    /// <param name="stream">The stream to read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The line as UTF-8 text without its line feed, or <see langword="null"/> when the stream ended first.</returns>
    public static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        // A test line is short and one request travels per connection, so reading a byte at a time is simple and exact
        var line = new List<byte>();
        var one = new byte[1];
        while (await stream.ReadAsync(one, cancellationToken) == 1)
        {
            if (one[0] == (byte)'\n')
            {
                return Encoding.UTF8.GetString(line.ToArray()).TrimEnd('\r');
            }

            line.Add(one[0]);
        }

        return line.Count == 0 ? null : Encoding.UTF8.GetString(line.ToArray());
    }

    /// <summary>
    ///     Writes one line to a stream.
    /// </summary>
    /// <param name="stream">The stream to write.</param>
    /// <param name="line">The text of the line, without a line feed.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the line is written and flushed.</returns>
    public static async Task WriteLineAsync(Stream stream, string line, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }
}
