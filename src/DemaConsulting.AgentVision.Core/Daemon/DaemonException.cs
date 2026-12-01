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

using DemaConsulting.AgentVision.Core.Daemon.Protocol;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     The base of every failure that talking to the background daemon can report.
/// </summary>
/// <remarks>
///     Applications that want one handler for "the daemon did not work" catch this type; the derived types say
///     what went wrong. The message of every exception is written for a person and says what to do next. Mistakes
///     in the arguments of a call (a null value, a relative output path) are reported with the standard argument
///     exceptions, not with this type.
/// </remarks>
public class DaemonException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonException"/> class.
    /// </summary>
    /// <param name="message">The message that describes the failure and how to respond.</param>
    /// <param name="innerException">The failure that caused this one, or <see langword="null"/>.</param>
    public DaemonException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>
///     The exception thrown when no daemon runs for the endpoint, so that nothing could be asked.
/// </summary>
/// <remarks>
///     The condition is detected from the lock file of the daemon without waiting for a connection, so the failure
///     is immediate. A stale pipe or socket left behind by a crashed daemon does not count as a daemon.
/// </remarks>
public sealed class DaemonNotRunningException : DaemonException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonNotRunningException"/> class.
    /// </summary>
    /// <param name="message">The message that says that no daemon runs and how to start one.</param>
    public DaemonNotRunningException(string message)
        : base(message)
    {
    }
}

/// <summary>
///     The exception thrown when the daemon and the client do not speak the same protocol, or when a line cannot
///     be understood as a protocol message.
/// </summary>
/// <remarks>
///     The usual cause is a daemon that was started by an older or newer version of the library than the client.
///     The message names both versions and tells the caller to stop and start the daemon; the <c>ping</c> and
///     <c>shutdown</c> commands work across versions so that a mismatched daemon can always be stopped.
/// </remarks>
public sealed class DaemonProtocolException : DaemonException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonProtocolException"/> class.
    /// </summary>
    /// <param name="message">The message that describes the protocol failure.</param>
    /// <param name="innerException">The failure that caused this one, or <see langword="null"/>.</param>
    public DaemonProtocolException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>
///     The exception thrown when the daemon understood a request but could not carry it out.
/// </summary>
/// <remarks>
///     The daemon keeps running after it reports such a failure. <see cref="Kind"/> says what kind of failure it
///     was, so that a client can react (choose another camera, fix the path) without parsing the message.
/// </remarks>
public sealed class DaemonRequestException : DaemonException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonRequestException"/> class.
    /// </summary>
    /// <param name="kind">The kind of failure that the daemon reported.</param>
    /// <param name="message">The message of the daemon, which names the camera or file and what to do.</param>
    public DaemonRequestException(DaemonErrorKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>
    ///     Gets the kind of failure that the daemon reported.
    /// </summary>
    public DaemonErrorKind Kind { get; }
}
