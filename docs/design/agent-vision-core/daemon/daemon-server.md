### DaemonServer

![Daemon Structure](DaemonView.svg)

#### Purpose

`DaemonServer` is the transport and the lifetime of the daemon. It makes the process the one daemon of its endpoint,
listens on a pipe that only the current user may use, serves every client on its own task, survives clients that
misbehave, and stops in order, closing every camera and releasing the endpoint. It is constructed with an
`ICameraSource` (a fake in tests, the real capture library in production), so the same code runs with and without
hardware. A static factory without a source (`CreateForDeviceCameras`) serves the cameras of the machine (the capture
library is chosen by the library itself), which is how the command-line tool hosts the daemon without containing any
camera logic.

#### Data Model

- **source**, **endpoint**, **options** (`DaemonServerOptions`), **log**: the cameras, the names, the limits, and the
  diagnostics sink.
- **DaemonServerOptions** (record): `RequestTimeout` (10 s: how long a client may take to send its line), `DrainTimeout`
  (5 s: how long the stop waits for running requests), and `LockPatience` (250 ms: how long to keep trying for a lock
  that a liveness probe holds for an instant). The constructor of the server validates them (internal `Validate`): the
  request and drain timeouts must be greater than zero and the lock patience not negative, and none may be infinite or
  longer than `int.MaxValue` milliseconds, which is the longest wait that the operating system takes; otherwise it
  throws `ArgumentOutOfRangeException`, because an unbounded wait would remove the protection that the timeouts give.
  Two internal members, the pipe factory and the connection waiter (the wait of a pipe instance for its client), let a
  test provoke failures of the operating system.
- **DaemonRunOutcome** (enum): `Stopped` and `AlreadyRunning`.
- **ServerPipeOptions** (internal const): asynchronous I/O and current-user-only. The tests check that the client's
  matching constant also has the current-user-only flag.
- **started** (int): makes `RunAsync` run once.
- Per run: the lock, a **CameraRegistry**, a **DaemonRequestHandler**, a linked cancellation source (the stop signal),
  and the set of running connection tasks.

#### Key Methods

**RunAsync**: Runs the daemon until it is asked to stop.

- *Algorithm*:
  1. Take the lock of the endpoint (with the lock patience). When another process holds it, log it and return
     `AlreadyRunning` without creating a pipe, so the live daemon is undisturbed.
  2. Remove a stale socket file (Unix), which is safe because the lock is owned.
  3. Create the registry and the handler and run the accept loop until the stop signal is set.
  4. In every case, wait up to the drain timeout for running connections, then shut the registry down (closing every
     camera), and release the lock.

**Accept loop**: Creates a new pipe instance for every client (so clients never queue behind each other), waits for a
connection, and serves it on a task of its own that removes itself from the set of running connections when it ends. A
failure to create the next pipe or to accept a client (`IOException`, which includes a client that vanishes while
connecting, or `UnauthorizedAccessException`) is logged, the pipe instance is disposed, and the attempt is retried after
a pause that starts at 50 ms and doubles up to 2 s; the count
of failures in a row restarts with every client that connects. After 20 failures in a row the failure is not transient:
the loop gives up, the registry is shut down as in every case, and `RunAsync` throws an `IOException`, so the process
ends with the reason in its log instead of holding cameras for nobody.

**Serve a connection**: Reads one line within the request timeout (a client that sends nothing is dropped), parses it (a
malformed or too long line is answered with `invalidRequest`), handles it on a dedicated long-running thread (a request
can wait for a camera, and waiting requests must not take the thread-pool threads that the accept loop and the other
connections need), writes the answer within the request timeout, and closes the pipe. When the handler reports that a
shutdown was requested, the stop signal is set after the answer was written, whatever happened to the connection.
Exceptions of a connection are logged and end that connection only.

#### Error Handling

A state folder or lock file that cannot be used propagates as `IOException` or `UnauthorizedAccessException` before any
pipe exists. A timing option that is infinite, not positive, or too long gives `ArgumentOutOfRangeException` from the
constructor. A second call of `RunAsync` gives `InvalidOperationException`. Failures of the accept loop that repeat 20
times in a row end the run with an `IOException`. Every other failure belongs to one connection and is logged, never
propagated.

#### Dependencies

- **DaemonEndpoint** (lock, stale socket, pipe name), **DaemonProtocol** (lines and records), **DaemonRequestHandler**,
  and **CameraRegistry**.
- **ICameraSource** of the Cameras subsystem; `System.IO.Pipes` of the base class library.

#### Callers

The process that hosts a daemon (the command-line tool in production), and the tests.
