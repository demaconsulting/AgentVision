## Daemon

![Daemon Structure](DaemonView.svg)

### Overview

The `Daemon` subsystem keeps cameras open for other processes. Opening a camera takes seconds, and a command-line tool
or a script is a short-lived process that cannot keep a camera open between two calls. The subsystem therefore runs a
long-lived process (the daemon) that holds the cameras hot, and a client that asks it, over a per-user local pipe, to
open and close cameras, to report what is open, and to save pictures. Every picture after the first of a camera is a
read of the frame that the daemon already holds, so it costs milliseconds instead of seconds. The subsystem is part of
the library, so that any .NET application can host a daemon or talk to one; the command-line tool only starts the
process that hosts a daemon and maps its commands to client calls (see the *AgentVisionTool* design). The namespace is
documented by the internal `NamespaceDoc` class (`NamespaceDoc.cs`), which says when to use a client, a server, or
in-process capture, and its child namespace `Daemon.Protocol` (the answer records and `DaemonErrorKind`) by a second
carrier (`ProtocolNamespaceDoc.cs`).

It separates six responsibilities so that each can be tested without a camera, and most without a pipe:

- `DaemonEndpoint` names the places where one daemon lives for one user and an optional instance: the pipe, the lock
  file, and the log file. The lock file is the single authority for "a daemon runs".
- `DaemonProtocol` defines the versioned protocol: one JSON object per line, the (internal) request and response
  records, the size limit, and the part of the format that every version shares. It also owns the public answer
  records and error kinds (child namespace `Daemon.Protocol`) and the exception types of the daemon (`DaemonException`
  and its three derived types).
- `CameraRegistry` holds the open cameras: one session per physical camera (the index, the name, and the identifier of
  any backend entry of a camera reach the same session), opened once, with the camera list cached.
- `DaemonRequestHandler` turns one request into one response with no input or output of its own, and maps every failure
  to an error response.
- `DaemonServer` is the transport and the lifetime: the lock, the pipe, the concurrent connections, and the stop.
- `DaemonClient` is the typed client with timeouts and the version check.

The subsystem reaches cameras only through `ICameraSource`, takes pictures with the shared steps of `CameraSnapper`,
and reaches pictures through the Imaging subsystem; nothing in it knows a capture library.

### Interfaces

**DaemonServer.RunAsync**: Runs a daemon until it is asked to stop.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider (to the host process, which is the tool in production and the tests in verification).
- *Contract*: Takes the cameras (`ICameraSource`), an endpoint, and optional limits. Returns `Stopped` after a shutdown
  request or a cancellation, or `AlreadyRunning` when another daemon holds the endpoint. Closes every camera and
  releases the endpoint before it returns. Runs once.
- *Constraints*: Throws `IOException` or `UnauthorizedAccessException` when the state folder cannot be used.

**DaemonClient commands**: `Ping`, `GetStatus`, `Open`, `Close`, `CloseAll`, `Snap`, and `Shutdown`.

- *Type*: In-process .NET instance methods; part of the public API.
- *Role*: Provider (to the tool and to any application); Consumer of the pipe of the daemon.
- *Contract*: Each call connects, sends one request, and returns the typed answer. Throws
  `DaemonNotRunningException` when no daemon holds the lock, `DaemonException` when the daemon does not accept the
  connection or answer in time, `DaemonProtocolException` when the daemon speaks another protocol version, and
  `DaemonRequestException` (with the kind and the message of the daemon) when the daemon cannot carry out the request.
- *Constraints*: `Snap` needs an absolute output path. Calls block the calling thread.

**Local pipe**: The channel between a client and a daemon.

- *Type*: Named pipe on Windows, Unix domain socket on Linux (the same .NET type), per user.
- *Role*: Provider (the daemon) and Consumer (the client).
- *Contract*: The pipe is named `agentvision-{user}`, with `-{instance}` appended for a named instance. A connection
  carries one request line and one response line, each one JSON object in UTF-8 ended by a line feed, at most 65536
  bytes. Both ends use the current-user-only pipe option, so only the user who runs the daemon can connect.
- *Constraints*: The user part of the name is sanitized and shortened so that the socket path stays far below the Unix
  limit of 108 characters.

**Wire protocol**: The commands and their members. Every request has the version `v` and the command `cmd`; every
response has `v`, `ok`, and (on failure) `error`. The open options are the optional members `captureWidth`,
`captureHeight`, `fps`, and `warmupMs`. They apply only when the daemon opens the camera. A `snap` also carries its
output options: one of the alternative regions `crop` (pixels), `region` (fractions), or `cells` (such as `C3:D4`), one
of the scales `maxSize` or `scale`, and `grid` with an optional `gridSize` (such as `4x3`; it requires `grid` or
`cells`, as `--grid-size` does). The daemon builds the same output options that an in-process caller would build, with
the same factories of the library.

| Command | Request members | Success payload (member of the response) |
| --- | --- | --- |
| `ping` | none | `ping`: protocol version, process id, start time |
| `status` | none | `status`: ping data and the open cameras |
| `open` | `camera`, open options | `open`: the camera and `alreadyOpen` |
| `close` | `camera`, or `all` | `close`: the cameras that were closed |
| `snap` | `camera`, absolute `output`, output options, options | `snap`: file, size, frame, region, camera, flags |
| `shutdown` | none | `close`: the cameras that were closed |

A `snap` answer names the `file`, the size of the saved picture, `sourceWidth` and `sourceHeight` of the full frame, the
`region` of the frame that the picture shows in full-frame pixels, the camera, and `openedNow`. Its `requestedFormat` is
present only when the open options of the request select another format than the one the camera is open in.

An error has a `kind` (`cameraNotFound`, `cameraOpen`, `cameraDisconnected`, `cameraTimeout`, `invalidRequest`, `io`,
`image`, `protocolVersion`, or `internal`) and a `message` for a person. The version is 3 (version 2 renamed the capture
options to `captureWidth` and `captureHeight`; version 3 made the output of a `snap` a list, allowed the camera `all`,
and changed the answer; version 1 named the capture
options `width` and `height` and had neither the output options, the frame size and region, nor `requestedFormat`);
`ping` and `shutdown` are accepted at any version.

**Files**: The lock file `daemon[-{instance}].lock` and the log file `daemon[-{instance}].log` in the `AgentVision`
folder of the per-user application data folder. The daemon holds the lock exclusively for its whole life; the log file
is written by the process that hosts the daemon.

### Design

The following diagram shows a snap of a camera that is already open: the request travels as one line, the registry finds
the session that is already open, the session hands out its newest frame, and the answer travels back as one line.

```mermaid
sequenceDiagram
    participant Client as DaemonClient
    participant Server as DaemonServer
    participant Handler as DaemonRequestHandler
    participant Registry as CameraRegistry
    participant Session as CameraSession
    Client->>Server: one JSON line (snap)
    Server->>Handler: Handle(request)
    Handler->>Registry: GetOrOpen(camera)
    Registry-->>Handler: open session (opened once, then hot)
    Handler->>Session: Snapshot()
    Session-->>Handler: newest frame
    Handler-->>Server: response
    Server-->>Client: one JSON line (result)
```

**One daemon per endpoint.** A pipe alone cannot guarantee one daemon per user: on Linux a second server on a name that
a live server uses silently takes the name over, and a crashed server leaves a socket file that looks like a daemon. The
server therefore takes the exclusive lock file first. The operating system releases the lock when the process ends,
however it ends, so the lock is never stale; a second server finds it held and returns `AlreadyRunning` without touching
the live daemon, and a client decides "no daemon" from the lock alone, without waiting for a connection to a socket that
nobody serves. Only the owner of the lock removes a leftover socket file.

**Per-user isolation.** The pipe name contains the user, the pipe is created and opened with the current-user-only
option, and the lock and log files are in the user's own folder. A named instance (the `AGENTVISION_INSTANCE`
environment variable or an argument) gives one user several independent daemons; the test suite uses one unique instance
per test.

**Concurrency.** The server creates a new pipe instance for every client and serves every connection on its own task;
the handler runs on a thread-pool thread, because a request can wait for a camera. The registry serializes only what
must be serialized: opening and closing one camera take that camera's gate, and different cameras never wait for each
other. The registry's own lock is held for dictionary access only and never during an open.

**Hot path.** A snap of a camera that is open finds the session in the registry without listing devices (the camera
list is cached and read again before a camera is opened, when nothing matches, and after a session failed), validates
the request with the rules of `CameraSnapper`, takes the newest frame with one volatile read, and decodes it, applies
the output options (region, scale, grid), and saves it with the shared steps of `CameraSnapper`. A camera that is not
open is opened by the snap and stays open. A
hot session that lost its camera is replaced once; a session that cannot deliver a frame is closed, as the one-shot
snapshot would.

**Errors.** The handler maps every expected failure to an error kind, and a catch-all at the request boundary turns
anything else into `internal`, so one request can never stop the daemon. The server drops a client that sends nothing
within the request timeout, answers a line that is malformed or too long with `invalidRequest`, and ignores a client
that leaves. The client reports a failed request as `DaemonRequestException`; nothing a client does ends the daemon.

**Shutdown.** A `shutdown` request closes every camera and makes the registry refuse new cameras before the answer is
written, so no request can open a camera behind it. The server then writes the answer, stops accepting, waits (bounded)
for the requests that are still running, closes every camera again (idempotent), and releases the lock. Canceling the
token does the same without a request.

**Versions.** The envelope (`v` and `cmd` of a request, `v`, `ok`, and `error` of a response) never changes. A request
of another version is read as its envelope only and refused with `protocolVersion`, except `ping` and `shutdown`, which
are read in full, so a daemon of another version can always be recognized and stopped. The client reports a mismatch
with both versions and the advice to stop and start the daemon.

**Cross-hierarchy dependencies.** The subsystem depends on `CameraOpener`, `CameraSelector`, `CameraSession`,
`CameraSnapper`, `CameraOpenOptions`, `SnapRequest`, and the exceptions of the Capture subsystem, on `ICameraSource`,
`CameraEnumerator`, `CameraInfo`, and `CameraFormat` of the Cameras subsystem, and on `CropRectangle`,
`ImageOutputOptions`, `ImageRegion`, `ImageScale`, and `ImageGrid` of the Imaging
subsystem (and, through `CameraSnapper`, on `CameraImage`). The subsystem tests use a fake `ICameraSource` and the real
Imaging subsystem, over real pipes in one process.

**Thread safety.** `DaemonEndpoint`, `DaemonProtocol`, and the records are immutable or stateless. `CameraRegistry`,
`DaemonRequestHandler`, `DaemonServer`, and `DaemonClient` are thread-safe; `DaemonServer.RunAsync` may be called once.
