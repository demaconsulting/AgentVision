### DaemonClient

![Daemon Structure](DaemonView.svg)

#### Purpose

`DaemonClient` turns the protocol into method calls, so that every consumer, such as a program or an agent host, gets
the same behavior: a missing daemon is reported at once, every wait is bounded, the protocol version is checked, and
every failure is a documented exception with a message for a person. It is the library's way to reach a daemon from
another process.

#### Data Model

- **ProtocolVersion** (public const, `DaemonProtocol.ProtocolVersion`): the version that the client speaks, published
  so that a consumer can compare it with the version of a daemon without access to the internal wire types.
- **endpoint** (`DaemonEndpoint`) and **options** (`DaemonClientOptions`): the daemon to ask and the limits.
- **DaemonClientOptions** (record, with an explicit documented constructor): `ConnectTimeout` (5 s), `ResponseTimeout`
  (10 s, for `ping` and `status`), and
  `LongResponseTimeout` (120 s, for `open`, `close`, `snap`, and `shutdown`, because a cold open takes about seven
  seconds and can take longer). `Probe` is a static option set with a 1 s connect and a 2 s answer limit, for asking
  "does a daemon answer" where a stale endpoint must not be waited for. The constructor of the client validates the
  limits (internal `Validate`): each must be greater than zero and at most `int.MaxValue` milliseconds, so an infinite,
  zero, or negative limit gives `ArgumentOutOfRangeException` and a client can never wait without a bound.
- **ClientPipeOptions** (internal const): asynchronous I/O and current-user-only.

#### Key Methods

**Ping**, **GetStatus**, **Open**, **Close**, **CloseAll**, **Snap**, **Shutdown**: Build the request (the options of an
open or a snap contribute the capture width, the capture height, the frame rate, and the warm-up; the output options of
a snap contribute the region as `crop`, `region`, or `cells` depending on how it was named, the scale as `maxSize` or
`scale`, and the grid as `grid` and, when it is not the default and a grid is drawn or cells are named, `gridSize`),
send it, and return the payload of the answer. The warm-up travels as whole milliseconds, rounded **up**, so that a
positive warm-up of less than a millisecond is never silently sent as zero (the precision of the protocol is one
millisecond). The payload of a snap carries the size of the frame and the region of the
frame, and `RequestedFormat` when the capture options of the snap select another format than the open one; the client
returns it as it is and leaves the warning to the caller. `Snap` refuses an output path that is not absolute before
anything is sent, because the daemon runs in another directory.

**Send** (private): Runs the exchange. Step 1: when no process holds the lock of the endpoint, throw
`DaemonNotRunningException` at once (a connection to a stale socket would wait for the whole timeout). Step 2: connect
within the connect timeout (a blocking connect on the calling thread, because the asynchronous connect of the pipe class
runs the same blocking wait on a thread-pool thread, which many concurrent clients would exhaust); a connect that the
operating system refuses because the pipe belongs to another user (`UnauthorizedAccessException`) is a `DaemonException`
that says so. Step 3: write the
request line and read the response line within the response timeout.
Step 4: interpret the answer.

**Interpret** (private): The envelope of the answer (`v` and `ok`, which never change between versions) is read first,
before the payload. When the version is not the client's: for any command but `ping` and `shutdown` the answer gives
`DaemonProtocolException` whose message names the daemon's version and the client's and tells the user to run
`agentvision stop` and then `agentvision start`, whatever its payload looks like (an older daemon with an incompatible
payload is therefore reported as a version mismatch and not as an unreadable answer); for `ping` and `shutdown` a
successful answer of another version is accepted from its envelope alone (the payload is read when it can be and
ignored when it cannot). Otherwise the answer is parsed completely (a missing envelope member, or a failure without an
error, is a `DaemonProtocolException`), an error of kind `protocolVersion` gives the same version message, a success
returns the response, and any other error gives `DaemonRequestException` with the kind and message of the daemon.

#### Error Handling

`DaemonNotRunningException` (no lock holder), `DaemonException` (no connection in time, a connection that the pipe's
access control refuses, no answer in time, broken
connection, or a connection closed without an answer), `DaemonProtocolException` (version mismatch, an answer that
cannot be read, or a missing payload), `DaemonRequestException` (the daemon refused or failed the request, with its
kind), and the standard argument exceptions for null values, a relative output path, and a time limit that is not
bounded (`ArgumentOutOfRangeException` from the constructor). A failed request never changes the daemon.

#### Dependencies

- **DaemonEndpoint** (lock probe and pipe name), **DaemonProtocol** (records, lines, and exceptions).
- **SnapRequest** of **CameraSnapper** and **CameraOpenOptions** of the Capture subsystem (the arguments of `Snap` and
  `Open`); **ImageOutputOptions**, **ImageRegion**, **ImageScale**, and **ImageGrid** of the Imaging subsystem (the
  output options of a snap); `System.IO.Pipes` of the base class library.
- **DaemonServer** (only in the unit tests): the tests run a real server over a unique endpoint with a hand-written
  camera source, in the same process, as the counterpart of the client; the library code of the client never uses it.

#### Callers

The command-line tool (`start`, `stop`, `status`, `open`, `close`, and the routing of `snap`), any application that
wants a daemon's cameras, and the tests.
