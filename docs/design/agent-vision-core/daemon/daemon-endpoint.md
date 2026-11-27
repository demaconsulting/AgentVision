### DaemonEndpoint

![Daemon Structure](DaemonView.svg)

#### Purpose

`DaemonEndpoint` names the places where one daemon lives, so that the server, the client, the tool, and the tests agree
on every name without sharing any state: the pipe, the lock file, and the log file, for one user and an optional named
instance. It also owns the lock that makes one daemon per endpoint: it tells whether some process holds the lock and
lets a starting daemon take it. A pipe cannot be the authority for "a daemon runs" (on Linux a second server takes over
a live name, and a crashed server leaves a socket file behind); an exclusive lock file can, because the operating system
releases it when the process ends, however it ends.

#### Data Model

- **Instance** (`string?`): the name of an independent daemon, or null for the user's one daemon. One to 32 letters,
  digits, `-`, and `_`.
- **UserName** (`string`): the user that the endpoint belongs to; the current user unless a test gives another.
- **PipeName** (`string`): `agentvision-{user}`, with `-{instance}` appended. The user part keeps letters, digits, `-`,
  and `_`, replaces everything else by `_`, is cut to 20 characters, and gets a dash and 8 hexadecimal characters of the
  SHA-256 of the real name appended whenever it was changed, so two different users never share a name.
- **StateFolder** (`string`): the folder of the lock and log files; by default the `AgentVision` folder in the
  per-user application data folder (the temporary folder when the user has none).
- **LockFilePath**, **LogFilePath** (`string`): `daemon[-{instance}].lock` and `daemon[-{instance}].log` in the state
  folder.
- **SocketFilePath** (internal, `string?`): on Unix the file that the runtime creates for the pipe in the temporary
  folder (`CoreFxPipe_` and the pipe name); null on Windows.
- **DaemonLock** (internal class): the open lock file; disposing releases the lock.
- **Default** (static property): an endpoint computed on every read from the `AGENTVISION_INSTANCE` environment
  variable (blank means no instance).

#### Key Methods

**Constructor**: Validates the instance (1 to 32 characters, letters, digits, `-`, `_`), the state folder, and the user
name, then computes the names. It touches no file.

**IsDaemonLockHeld**: Opens an existing lock file with no sharing. A sharing violation (Windows error 32 or 33, errno
`EWOULDBLOCK` on Unix, as classified by `IsSharingViolation`) means a daemon holds it (true); a missing file or folder,
or a successful open, means nobody does (false). Any other I/O failure, such as a name that is too long, is not a
sharing violation and propagates as `IOException`, so that it is never reported as a running daemon. It never creates
the file and holds the file for a moment only.

**TryAcquireLock** (internal): Creates the state folder, then opens the lock file with no sharing. While the file is
held it pauses 25 milliseconds and tries again; once the patience has run out and a probe confirms that the file is
still held, it returns null (another process holds it). A pause follows every failed attempt, so a lock that is released
between the attempt and the probe never makes a busy loop. A liveness probe holds the file for an instant, which the
patience covers. Other I/O failures propagate at once.

**RemoveStaleSocket** (internal): On Unix, deletes the socket file when it exists; nothing on Windows. It requires the
lock as an argument, because deleting the socket of a live daemon would make that daemon unreachable.

#### Error Handling

Invalid instance names, empty state folders, and empty user names give `ArgumentException`. A lock file that exists but
may not be opened gives `UnauthorizedAccessException`; other I/O failures of the lock, which are not a sharing
violation, propagate as `IOException`. A socket file that cannot be deleted is ignored, because the runtime replaces it
when the server starts.

#### Dependencies

- The .NET base class library only (`FileStream` with `FileShare.None`, `SHA256`).

#### Callers

`DaemonServer` (lock and stale socket), `DaemonClient` (liveness probe and pipe name), the command-line tool (state and
log folder, and the liveness probe before it routes a command), and the tests.
