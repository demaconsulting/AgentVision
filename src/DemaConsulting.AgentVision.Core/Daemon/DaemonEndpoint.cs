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

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     Names the places where one daemon lives: its pipe, its lock file, and its log file, for one user and
///     optionally one named instance.
/// </summary>
/// <remarks>
///     <para>
///         The endpoint exists so that the server, the client, and the tests agree on every name without sharing
///         any state. The pipe name contains the user name, so two users of one machine never reach each other's
///         daemon, and an optional instance name (the <c>AGENTVISION_INSTANCE</c> environment variable) lets one
///         user run several independent daemons, which is also how the tests stay out of the way of a real one.
///     </para>
///     <para>
///         A pipe alone cannot say "one daemon per user": on Linux a second server on a name that a live server
///         uses silently takes the name over, and a crashed server leaves a socket file that looks like a daemon.
///         The endpoint therefore owns an exclusive lock file as the single authority. The daemon holds the lock
///         for as long as it lives, the operating system releases it when the process ends, however it ends, and
///         <see cref="IsDaemonLockHeld"/> is the liveness probe.
///     </para>
///     <para>
///         An endpoint is immutable and thread-safe. It touches the file system only in the members that say so.
///     </para>
/// </remarks>
public sealed class DaemonEndpoint
{
    /// <summary>
    ///     The name of the environment variable that selects a named daemon instance for <see cref="Default"/>.
    /// </summary>
    public const string InstanceVariableName = "AGENTVISION_INSTANCE";

    /// <summary>
    ///     The longest instance name that is accepted, in characters.
    /// </summary>
    public const int MaxInstanceLength = 32;

    /// <summary>
    ///     The longest part of a pipe name that comes from the user name, in characters. Together with the
    ///     other parts it keeps the unix socket path (the temporary folder plus the pipe name) far below the
    ///     108 characters that a socket path may have.
    /// </summary>
    private const int MaxUserPartLength = 20;

    /// <summary>
    ///     The number of hexadecimal characters of the user-name hash that makes a shortened or sanitized user
    ///     name unique again.
    /// </summary>
    private const int UserHashLength = 8;

    /// <summary>
    ///     The prefix that .NET puts in front of the pipe name to build the socket file name on Unix.
    /// </summary>
    private const string UnixSocketPrefix = "CoreFxPipe_";

    /// <summary>
    ///     The Windows error "the process cannot access the file because it is being used by another process".
    /// </summary>
    private const int ErrorSharingViolation = 32;

    /// <summary>
    ///     The Windows error "the process cannot access the file because another process has locked a portion of it".
    /// </summary>
    private const int ErrorLockViolation = 33;

    /// <summary>
    ///     The Linux errno <c>EWOULDBLOCK</c> (<c>EAGAIN</c>), which a held file lock produces.
    /// </summary>
    private const int UnixWouldBlockLinux = 11;

    /// <summary>
    ///     The errno <c>EWOULDBLOCK</c> (<c>EAGAIN</c>) of macOS and the BSDs.
    /// </summary>
    private const int UnixWouldBlockBsd = 35;

    /// <summary>
    ///     The time between two attempts to take or probe the lock file.
    /// </summary>
    private static readonly TimeSpan LockRetryDelay = TimeSpan.FromMilliseconds(25);

    /// <summary>
    ///     Initializes a new instance of the <see cref="DaemonEndpoint"/> class.
    /// </summary>
    /// <param name="instance">
    ///     The name of an independent daemon instance, or <see langword="null"/> for the user's one daemon. Letters,
    ///     digits, <c>-</c>, and <c>_</c> only, at most <see cref="MaxInstanceLength"/> characters.
    /// </param>
    /// <param name="stateFolder">
    ///     The folder for the lock and log files, or <see langword="null"/> for the per-user application data
    ///     folder (<c>AgentVision</c> inside it). Tests pass a temporary folder.
    /// </param>
    /// <param name="userName">
    ///     The user name that makes the endpoint per-user, or <see langword="null"/> for the current user. Tests pass
    ///     a name to prove that two users get different endpoints.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="instance"/> is empty, too long, or contains a character that is not allowed,
    ///     or when <paramref name="stateFolder"/> or <paramref name="userName"/> is empty.
    /// </exception>
    /// <remarks>
    ///     The constructor computes names only; it creates no file and no folder.
    /// </remarks>
    public DaemonEndpoint(string? instance = null, string? stateFolder = null, string? userName = null)
    {
        // Check the instance first: it ends up in file names and in the pipe name
        if (instance != null)
        {
            ValidateInstance(instance);
        }

        if (stateFolder != null && string.IsNullOrWhiteSpace(stateFolder))
        {
            throw new ArgumentException("The state folder must not be empty.", nameof(stateFolder));
        }

        if (userName != null && string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("The user name must not be empty.", nameof(userName));
        }

        Instance = instance;
        UserName = userName ?? Environment.UserName;
        StateFolder = stateFolder ?? GetDefaultStateFolder();

        // The pipe name is per user and per instance; the lock and log files differ per instance only, because
        // the state folder is already the user's own
        var suffix = instance == null ? string.Empty : "-" + instance;
        PipeName = "agentvision-" + MakeUserPart(UserName) + suffix;
        LockFilePath = Path.Combine(StateFolder, "daemon" + suffix + ".lock");
        LogFilePath = Path.Combine(StateFolder, "daemon" + suffix + ".log");
    }

    /// <summary>
    ///     Gets the endpoint of the daemon that the current user and the environment select.
    /// </summary>
    /// <remarks>
    ///     A new object is returned on every call, so a change of the <c>AGENTVISION_INSTANCE</c> environment
    ///     variable is seen. An unset or blank variable selects the user's one daemon.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when the environment variable holds an invalid instance name.</exception>
    public static DaemonEndpoint Default
    {
        get
        {
            var instance = Environment.GetEnvironmentVariable(InstanceVariableName);
            return new DaemonEndpoint(string.IsNullOrWhiteSpace(instance) ? null : instance.Trim());
        }
    }

    /// <summary>
    ///     Gets the instance name, or <see langword="null"/> for the user's one daemon.
    /// </summary>
    public string? Instance { get; }

    /// <summary>
    ///     Gets the user name that the endpoint belongs to.
    /// </summary>
    public string UserName { get; }

    /// <summary>
    ///     Gets the name of the pipe, which is a unix socket on Linux: <c>agentvision-{user}</c>, with
    ///     <c>-{instance}</c> appended for a named instance. The user part is sanitized and shortened.
    /// </summary>
    public string PipeName { get; }

    /// <summary>
    ///     Gets the folder that holds the lock and log files.
    /// </summary>
    public string StateFolder { get; }

    /// <summary>
    ///     Gets the path of the lock file that the running daemon holds exclusively.
    /// </summary>
    public string LockFilePath { get; }

    /// <summary>
    ///     Gets the path of the log file that the daemon host writes diagnostics to.
    /// </summary>
    public string LogFilePath { get; }

    /// <summary>
    ///     Gets the path of the socket file that the runtime creates for the pipe on Unix, or
    ///     <see langword="null"/> on Windows, where a pipe is not a file.
    /// </summary>
    internal string? SocketFilePath =>
        OperatingSystem.IsWindows() ? null : Path.Combine(Path.GetTempPath(), UnixSocketPrefix + PipeName);

    /// <summary>
    ///     Says whether a daemon of this endpoint is running, by probing its lock file.
    /// </summary>
    /// <returns>
    ///     <see langword="true"/> while some process holds the lock file; <see langword="false"/> when the file
    ///     does not exist or nobody holds it.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the lock file exists but may not be opened.</exception>
    /// <exception cref="IOException">
    ///     Thrown when the lock file cannot be probed for a reason other than a sharing violation, such as a path
    ///     that is too long. The failure is reported as it is and is never mistaken for a running daemon.
    /// </exception>
    /// <remarks>
    ///     <para>
    ///         The probe opens the file with no sharing: a sharing violation means that a daemon holds it. This is
    ///         reliable where a pipe probe is not (a crashed daemon leaves a pipe or socket behind but its lock is
    ///         gone), and it never waits for a connection. The probe holds the file for a moment only, which the
    ///         server tolerates by retrying briefly.
    ///     </para>
    ///     <para>
    ///         The probe never creates the file, so asking "is a daemon running" leaves no trace on a machine that
    ///         never ran one.
    ///     </para>
    /// </remarks>
    public bool IsDaemonLockHeld()
    {
        try
        {
            // Opening an existing file with FileShare.None fails with a sharing violation while a daemon holds it
            using var probe = new FileStream(LockFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch (IOException exception) when (IsSharingViolation(exception))
        {
            // Another process has the file open without sharing: that is the daemon
            return true;
        }
    }

    /// <summary>
    ///     Takes the exclusive lock that makes the caller the one daemon of this endpoint.
    /// </summary>
    /// <param name="patience">
    ///     How long to keep trying while the lock is held, which covers a liveness probe that holds it for a moment.
    /// </param>
    /// <returns>The lock, which the caller disposes when the daemon stops; <see langword="null"/> when another daemon holds it.</returns>
    /// <exception cref="IOException">Thrown when the state folder cannot be created or the lock file cannot be opened for another reason.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the state folder or lock file may not be accessed.</exception>
    /// <remarks>
    ///     The state folder is created when it is missing. The lock file is never deleted: deleting it would race
    ///     with a process that is about to open it, and the file is empty anyway.
    /// </remarks>
    internal DaemonLock? TryAcquireLock(TimeSpan patience)
    {
        Directory.CreateDirectory(StateFolder);
        var started = Stopwatch.GetTimestamp();

        while (true)
        {
            try
            {
                var stream = new FileStream(LockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return new DaemonLock(stream);
            }
            catch (IOException exception) when (IsSharingViolation(exception))
            {
                // Held by another daemon, or by a probe that lets go in a moment. Once the patience has run out, a
                // lock that is still held means that another daemon runs; otherwise try again after a pause
                if (Stopwatch.GetElapsedTime(started) >= patience && IsDaemonLockHeld())
                {
                    return null;
                }

                Thread.Sleep(LockRetryDelay);
            }
        }
    }

    /// <summary>
    ///     Says whether an I/O failure of opening the lock file means that another process holds the file.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>
    ///     <see langword="true"/> for a sharing or lock violation (Windows error 32 or 33; <c>EWOULDBLOCK</c> on Unix);
    ///     <see langword="false"/> for any other I/O failure, which a caller must not read as a running daemon.
    /// </returns>
    /// <remarks>
    ///     The runtime reports the system error in the HResult of the exception: the low 16 bits of the Windows
    ///     error, or the raw errno on Unix (11 on Linux, 35 on macOS and the BSDs).
    /// </remarks>
    internal static bool IsSharingViolation(IOException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return OperatingSystem.IsWindows()
            ? (exception.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation
            : exception.HResult is UnixWouldBlockLinux or UnixWouldBlockBsd;
    }

    /// <summary>
    ///     Removes the socket file that a crashed daemon left behind, on Unix.
    /// </summary>
    /// <param name="owned">The lock, which proves that no live daemon owns the socket.</param>
    /// <remarks>
    ///     The runtime replaces a stale socket file by itself, but removing it first keeps the behavior explicit
    ///     and independent of the runtime. It is only safe while the lock is owned, because removing the socket
    ///     of a live daemon would make that daemon unreachable. Nothing happens on Windows, where a pipe leaves no file.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="owned"/> is null.</exception>
    internal void RemoveStaleSocket(DaemonLock owned)
    {
        ArgumentNullException.ThrowIfNull(owned);
        var socket = SocketFilePath;
        if (socket != null && File.Exists(socket))
        {
            try
            {
                File.Delete(socket);
            }
            catch (IOException)
            {
                // The runtime replaces the file when the server starts; failing to remove it early is harmless
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above: it is not ours to remove, and the runtime copes
            }
        }
    }

    /// <summary>
    ///     Checks an instance name.
    /// </summary>
    /// <param name="instance">The name to check.</param>
    /// <exception cref="ArgumentException">Thrown when the name is empty, too long, or has a character that is not allowed.</exception>
    private static void ValidateInstance(string instance)
    {
        if (instance.Length == 0 || instance.Length > MaxInstanceLength)
        {
            throw new ArgumentException(
                $"The instance name must have 1 to {MaxInstanceLength} characters.",
                nameof(instance));
        }

        if (!instance.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            throw new ArgumentException(
                "The instance name may contain only letters, digits, '-', and '_'.",
                nameof(instance));
        }
    }

    /// <summary>
    ///     Builds the user part of the pipe name: the sanitized user name, with a hash of the real name when
    ///     sanitizing or shortening changed it, so that two different users never share a name.
    /// </summary>
    /// <param name="userName">The real user name.</param>
    /// <returns>A short name that uses only letters, digits, <c>-</c>, and <c>_</c>.</returns>
    private static string MakeUserPart(string userName)
    {
        // Keep the safe characters and replace the rest, so that the name is valid in a pipe and in a path
        var sanitized = new string(userName.Select(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? character : '_').ToArray());
        var shortened = sanitized.Length > MaxUserPartLength ? sanitized[..MaxUserPartLength] : sanitized;

        // An unchanged name needs no hash; a changed one gets a hash of the original so that "a b" and "a_b" differ
        if (string.Equals(shortened, userName, StringComparison.Ordinal))
        {
            return shortened;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(userName)))[..UserHashLength];
        return shortened + "-" + hash;
    }

    /// <summary>
    ///     Gets the folder for the lock and log files of the current user.
    /// </summary>
    /// <returns>The <c>AgentVision</c> folder in the per-user application data folder, or in the temporary folder when the user has none.</returns>
    private static string GetDefaultStateFolder()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(string.IsNullOrEmpty(root) ? Path.GetTempPath() : root, "AgentVision");
    }
}

/// <summary>
///     The exclusive lock of a running daemon: an open lock file that nobody else can open.
/// </summary>
/// <remarks>
///     Disposing releases the lock. The operating system releases it too when the process ends, so a crashed
///     daemon never leaves a lock behind.
/// </remarks>
/// <param name="stream">The open lock file. The lock takes ownership.</param>
internal sealed class DaemonLock(FileStream stream) : IDisposable
{
    /// <summary>
    ///     Releases the lock by closing the lock file.
    /// </summary>
    public void Dispose() => stream.Dispose();
}
