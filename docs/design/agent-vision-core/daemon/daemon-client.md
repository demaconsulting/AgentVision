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
  "does a daemon answer" where a stale endpoint must not be waited for.
- **ClientPipeOptions** (internal const): asynchronous I/O and current-user-only.

#### Key Methods

**Ping**, **GetStatus**, **Open**, **Close**, **CloseAll**, **Snap**, **Shutdown**: Build the request (the options of an
open or a snap contribute the capture width, the capture height, the frame rate, and the warm-up; the output options of
a snap contribute the region as `crop`, `region`, or `cells` depending on how it was named, the scale as `maxSize` or
`scale`, and the grid as `grid` and, when it is not the default, `gridSize`), send it, and return the payload of the
answer. The payload of a snap carries the size of the frame and the region of the frame, and `RequestedFormat` when the
capture options of the snap select another format than the open one; the client returns it as it is and leaves the
warning to the caller. `Snap` refuses an output path that is not absolute before anything is sent, because the daemon
runs in another directory.

**Send** (private): Runs the exchange. Step 1: when no process holds the lock of the endpoint, throw
`DaemonNotRunningException` at once (a connection to a stale socket would wait for the whole timeout). Step 2: connect
within the connect timeout (a blocking connect on the calling thread, because the asynchronous connect of the pipe class
runs the same blocking wait on a thread-pool thread, which many concurrent clients would exhaust). Step 3: write the
request line and read the response line within the response timeout.
Step 4: interpret the answer.

**Interpret** (private): For `ping` and `shutdown` an answer of another version is accepted from its envelope alone (the
payload is read when it can be and ignored when it cannot). Any other answer of another version, and an error of kind
`protocolVersion`, give `DaemonProtocolException` whose message names the daemon's version and the client's and tells
the user to run `agentvision stop` and then `agentvision start`. A success returns the response; any other error gives
`DaemonRequestException` with the kind and message of the daemon.

#### Error Handling

`DaemonNotRunningException` (no lock holder), `DaemonException` (no connection in time, no answer in time, broken
connection, or a connection closed without an answer), `DaemonProtocolException` (version mismatch, an answer that
cannot be read, or a missing payload), `DaemonRequestException` (the daemon refused or failed the request, with its
kind), and the standard argument exceptions for null values and a relative output path. A failed request never changes
the daemon.

#### Dependencies

- **DaemonEndpoint** (lock probe and pipe name), **DaemonProtocol** (records, lines, and exceptions).
- **SnapRequest** of **CameraSnapper** and **CameraOpenOptions** of the Capture subsystem (the arguments of `Snap` and
  `Open`); **ImageOutputOptions**, **ImageRegion**, **ImageScale**, and **ImageGrid** of the Imaging subsystem (the
  output options of a snap); `System.IO.Pipes` of the base class library.

#### Callers

The command-line tool (`start`, `stop`, `status`, `open`, `close`, and the routing of `snap`), any application that
wants a daemon's cameras, and the tests.
