### DaemonHostCommand

![DaemonCommands Structure](DaemonCommandsView.svg)

#### Purpose

`DaemonHostCommand` implements the hidden `--daemon` argument: it turns the process into the background daemon and runs
it until it is stopped. It is process-level glue and contains no camera logic: the daemon is the library's
`DaemonServer`. The unit provides what a library cannot know about a process: the cameras of the machine (the server's
constructor without a source), the stop signals of the operating system, a hangup that must not end the daemon, and a
log file, because no one watches the console of a detached process.

#### Data Model

- **MaxLogBytes** (1 MiB): above this size the log file is started afresh when the daemon starts.
- **SignalRegistrations**: the `PosixSignalRegistration`s of the process, released when the host ends.
- No other state: the endpoint, the cameras, and the stop token are arguments.

#### Key Methods

**Run (context)**: The host of the process. Registers the signal handlers (SIGTERM and SIGINT cancel the stop token, and
mark the signal as handled so that the runtime does not end the process before the cameras are closed; on Unix SIGHUP is
marked as handled and ignored; a signal that the platform does not support is skipped), then runs the daemon of the
default endpoint over the real cameras. A failure is written to the `Context` as an error, which gives exit code 1.
Nothing is written when all goes well, and no banner is printed, because `Program` dispatches before the banner.

**Run (endpoint, source, stop, failure)**: The testable host.

- *Algorithm*:
  1. Keep the log small (delete it when larger than `MaxLogBytes`, but only while no daemon holds the lock, because the
     live daemon owns the log) and note that the daemon starts.
  2. Create the `DaemonServer` (over the cameras of the machine when `source` is null) with a log callback that appends
     a time-stamped line to the log file, and run it until it stops: a shutdown request, or the token.
  3. Return 0. When the server reports that another daemon already runs, note it in the log and also return 0: two
     `start` commands at once may start two processes, and the one that loses the lock must end quietly.
- *Failure*: Any exception, such as a lock file that cannot be opened, is written to the log file, returned in
  `failure`, and answered with exit code 1; it is never thrown, because the process is detached and an unhandled
  exception would leave no trace. The generic catch is justified for that reason.

**AppendLog**: Writes one line with the time to the log file, serialized by a lock because the server logs from several
threads. A log that cannot be written is ignored, because the daemon's job is to keep running.

#### Error Handling

See *Run (endpoint, source, stop, failure)*. A null endpoint is an `ArgumentNullException`.

#### Dependencies

- **DaemonServer**, **DaemonEndpoint**, **DaemonRunOutcome**, and **ICameraSource** (AgentVisionCore Daemon and
  Cameras).
- **Context**: receives a failure as an error.

#### Callers

`Program` (the hidden argument) in the process that `StartCommand` started, and the tests.
