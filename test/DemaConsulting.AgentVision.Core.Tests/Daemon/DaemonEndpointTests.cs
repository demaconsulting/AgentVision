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

using DemaConsulting.AgentVision.Core.Daemon;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Daemon;

/// <summary>
///     Unit tests for <see cref="DaemonEndpoint"/>: per-user and per-instance names, the paths of the lock and log
///     files, and the lock that makes one daemon per endpoint. They touch only temporary folders and never the
///     daemon of a real user.
/// </summary>
[Collection("Sequential")]
public class DaemonEndpointTests
{
    /// <summary>
    ///     Test that two users get two different pipes.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_DifferentUsers_DifferentPipeNames()
    {
        // Arrange / Act: two endpoints for two users
        var alice = new DaemonEndpoint(userName: "alice");
        var bob = new DaemonEndpoint(userName: "bob");

        // Assert: the pipe names differ and each carries its user
        Assert.NotEqual(alice.PipeName, bob.PipeName);
        Assert.Equal("agentvision-alice", alice.PipeName);
        Assert.Equal("agentvision-bob", bob.PipeName);
    }

    /// <summary>
    ///     Test that one user always gets the same pipe.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_SameUser_SamePipeName()
    {
        // Arrange / Act: two endpoints for the same user
        var first = new DaemonEndpoint(userName: "alice");
        var second = new DaemonEndpoint(userName: "alice");

        // Assert: the same name, so the client finds the daemon
        Assert.Equal(first.PipeName, second.PipeName);
    }

    /// <summary>
    ///     Test that a user name with characters that a pipe name does not allow is sanitized, and that the sanitized
    ///     names of different users stay different.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_UnsafeUserName_SanitizedAndStillUnique()
    {
        // Arrange / Act: users whose names differ only in the characters that are replaced
        var spaced = new DaemonEndpoint(userName: "a b");
        var underscored = new DaemonEndpoint(userName: "a_b");
        var slashed = new DaemonEndpoint(userName: "DOM\\user");

        // Assert: only safe characters remain, and no two of the names are the same
        Assert.All(
            new[] { spaced.PipeName, underscored.PipeName, slashed.PipeName },
            name => Assert.All(name, character => Assert.True(char.IsAsciiLetterOrDigit(character) || character is '-' or '_')));
        Assert.Equal(3, new[] { spaced.PipeName, underscored.PipeName, slashed.PipeName }.Distinct().Count());
    }

    /// <summary>
    ///     Test that a very long user name and the longest instance name still give a pipe name that fits a Unix
    ///     socket path.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_LongUserAndInstance_NameStaysShort()
    {
        // Arrange / Act: a 200 character user name and a 32 character instance name
        var endpoint = new DaemonEndpoint(new string('i', DaemonEndpoint.MaxInstanceLength), userName: new string('u', 200));

        // Assert: the name is capped well below the socket path limit of 108 characters
        Assert.True(endpoint.PipeName.Length <= 80, $"The pipe name has {endpoint.PipeName.Length} characters.");
    }

    /// <summary>
    ///     Test that an instance name is part of the pipe, the lock, and the log names.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_Instance_AppendedToEveryName()
    {
        // Arrange / Act: an endpoint with and one without an instance
        var plain = new DaemonEndpoint(stateFolder: "state", userName: "alice");
        var named = new DaemonEndpoint("work_1", "state", "alice");

        // Assert: the named instance has its own pipe, lock file, and log file
        Assert.Equal("agentvision-alice-work_1", named.PipeName);
        Assert.Equal("work_1", named.Instance);
        Assert.Null(plain.Instance);
        Assert.NotEqual(plain.LockFilePath, named.LockFilePath);
        Assert.NotEqual(plain.LogFilePath, named.LogFilePath);
        Assert.EndsWith("daemon-work_1.lock", named.LockFilePath, StringComparison.Ordinal);
        Assert.EndsWith("daemon-work_1.log", named.LogFilePath, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that invalid instance names are rejected.
    /// </summary>
    /// <param name="instance">The invalid instance name.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("has space")]
    [InlineData("a/b")]
    [InlineData("a.b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("123456789012345678901234567890123")]
    public void DaemonEndpoint_Constructor_InvalidInstance_ThrowsArgumentException(string instance)
    {
        // Arrange / Act / Assert: empty, too long (33), and names with characters outside letters, digits, - and _
        Assert.Throws<ArgumentException>(() => new DaemonEndpoint(instance));
    }

    /// <summary>
    ///     Test that an instance name of the longest allowed length is accepted.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_LongestInstance_Accepted()
    {
        // Arrange / Act: 32 characters
        var endpoint = new DaemonEndpoint(new string('x', DaemonEndpoint.MaxInstanceLength));

        // Assert: accepted unchanged
        Assert.Equal(DaemonEndpoint.MaxInstanceLength, endpoint.Instance!.Length);
    }

    /// <summary>
    ///     Test that an empty state folder or user name is rejected.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Constructor_EmptyStateFolderOrUser_ThrowsArgumentException()
    {
        // Arrange / Act / Assert: blank values cannot name anything
        Assert.Throws<ArgumentException>(() => new DaemonEndpoint(stateFolder: " "));
        Assert.Throws<ArgumentException>(() => new DaemonEndpoint(userName: ""));
    }

    /// <summary>
    ///     Test that the lock and log files are inside the state folder, and that the default state folder is the
    ///     per-user application data folder.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Paths_StateFolder_ContainLockAndLogFiles()
    {
        // Arrange / Act: an endpoint with an explicit folder and one with the default
        var explicitFolder = new DaemonEndpoint(stateFolder: "state-folder");
        var defaultFolder = new DaemonEndpoint();

        // Assert: files are in the folder, and the default folder is the AgentVision folder of the user
        Assert.Equal(Path.Combine("state-folder", "daemon.lock"), explicitFolder.LockFilePath);
        Assert.Equal(Path.Combine("state-folder", "daemon.log"), explicitFolder.LogFilePath);
        Assert.Equal("AgentVision", Path.GetFileName(defaultFolder.StateFolder));
        Assert.Equal(defaultFolder.StateFolder, Path.GetDirectoryName(defaultFolder.LockFilePath));
    }

    /// <summary>
    ///     Test that the default endpoint reads the instance from the environment variable, and that a blank value
    ///     means no instance.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Default_InstanceVariable_SelectsInstance()
    {
        // Arrange: remember the variable so the test leaves the process as it found it
        var original = Environment.GetEnvironmentVariable(DaemonEndpoint.InstanceVariableName);
        try
        {
            // Act: read the default with a name, with a blank value, and with nothing
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, "ci_7");
            var named = DaemonEndpoint.Default;
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, "  ");
            var blank = DaemonEndpoint.Default;
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, null);
            var unset = DaemonEndpoint.Default;

            // Assert: only a real name selects an instance
            Assert.Equal("ci_7", named.Instance);
            Assert.Null(blank.Instance);
            Assert.Null(unset.Instance);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, original);
        }
    }

    /// <summary>
    ///     Test that an invalid instance in the environment is reported, not ignored.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_Default_InvalidInstanceVariable_ThrowsArgumentException()
    {
        // Arrange: an invalid value in the variable
        var original = Environment.GetEnvironmentVariable(DaemonEndpoint.InstanceVariableName);
        try
        {
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, "bad name!");

            // Act / Assert: the user is told, because ignoring it would start the wrong daemon
            Assert.Throws<ArgumentException>(() => DaemonEndpoint.Default);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DaemonEndpoint.InstanceVariableName, original);
        }
    }

    /// <summary>
    ///     Test that the probe says "not held" when the lock file does not exist, and does not create it.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_IsDaemonLockHeld_NoFile_FalseAndCreatesNothing()
    {
        // Arrange: an endpoint in an empty folder
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);

        // Act: probe
        var held = endpoint.IsDaemonLockHeld();

        // Assert: nobody holds it, and asking left no trace
        Assert.False(held);
        Assert.False(File.Exists(endpoint.LockFilePath));
    }

    /// <summary>
    ///     Test that the probe sees a lock that is held, and sees it released again.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_IsDaemonLockHeld_HeldThenReleased_TrueThenFalse()
    {
        // Arrange: an endpoint whose lock the test takes
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);

        // Act: probe while holding, and after releasing
        bool whileHeld;
        using (var held = endpoint.TryAcquireLock(TimeSpan.Zero))
        {
            Assert.NotNull(held);
            whileHeld = endpoint.IsDaemonLockHeld();
        }

        var afterRelease = endpoint.IsDaemonLockHeld();

        // Assert: held while the lock lives, free afterwards although the file remains
        Assert.True(whileHeld);
        Assert.False(afterRelease);
        Assert.True(File.Exists(endpoint.LockFilePath));
    }

    /// <summary>
    ///     Test that the classification of an I/O failure recognizes the sharing violation of the platform and nothing
    ///     else.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_IsSharingViolation_PlatformCodes_OnlySharingIsRecognized()
    {
        // Arrange: the codes that mean "held by another process" on this platform, and codes that do not
        var sharing = OperatingSystem.IsWindows()
            ? new[] { unchecked((int)0x80070020), unchecked((int)0x80070021), 32 }
            : [11, 35];
        var other = OperatingSystem.IsWindows()
            ? new[] { unchecked((int)0x800700CE), unchecked((int)0x80070003), unchecked((int)0x80131620) }
            : [36, 2, 13];

        // Act / Assert: only the sharing codes are recognized
        Assert.All(sharing, code => Assert.True(DaemonEndpoint.IsSharingViolation(new IOException("held", code))));
        Assert.All(other, code => Assert.False(DaemonEndpoint.IsSharingViolation(new IOException("other", code))));
    }

    /// <summary>
    ///     Test that a second attempt to take the lock fails while the first holder lives, and that the state folder
    ///     is created when it is missing.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_TryAcquireLock_AlreadyHeld_ReturnsNullAndFolderIsCreated()
    {
        // Arrange: an endpoint whose state folder does not exist yet
        using var folder = new TempDirectory();
        var endpoint = new DaemonEndpoint("t" + Guid.NewGuid().ToString("N")[..8], Path.Combine(folder.Path, "missing", "state"));

        // Act: take the lock, then try again
        using var first = endpoint.TryAcquireLock(TimeSpan.Zero);
        var second = endpoint.TryAcquireLock(TimeSpan.Zero);

        // Assert: the first holder owns it, the second is refused, and the folder was created
        Assert.NotNull(first);
        Assert.Null(second);
        Assert.True(Directory.Exists(endpoint.StateFolder));
    }

    /// <summary>
    ///     Test that a socket file left behind is removed on Unix once the lock is owned, and that nothing happens on
    ///     Windows, where a pipe leaves no file.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_RemoveStaleSocket_OwnedLock_RemovesLeftoverFileOnUnix()
    {
        // Arrange: an endpoint, the lock, and (on Unix) a leftover socket file
        using var folder = new TempDirectory();
        var endpoint = TestDaemon.NewEndpoint(folder);
        using var owned = endpoint.TryAcquireLock(TimeSpan.Zero);
        Assert.NotNull(owned);
        var socket = endpoint.SocketFilePath;
        if (socket != null)
        {
            File.WriteAllText(socket, "stale");
        }

        try
        {
            // Act: remove the stale socket
            endpoint.RemoveStaleSocket(owned);

            // Assert: Unix has no leftover file any more, and Windows never had a path
            Assert.Equal(OperatingSystem.IsWindows(), socket == null);
            if (socket != null)
            {
                Assert.False(File.Exists(socket));
            }
        }
        finally
        {
            if (socket != null && File.Exists(socket))
            {
                File.Delete(socket);
            }
        }
    }

    /// <summary>
    ///     Test that removing the stale socket requires the proof of the lock.
    /// </summary>
    [Fact]
    public void DaemonEndpoint_RemoveStaleSocket_NullLock_ThrowsArgumentNullException()
    {
        // Arrange: an endpoint
        var endpoint = new DaemonEndpoint();

        // Act / Assert: a caller without the lock cannot remove a socket that a live daemon might own
        Assert.Throws<ArgumentNullException>(() => endpoint.RemoveStaleSocket(null!));
    }
}
