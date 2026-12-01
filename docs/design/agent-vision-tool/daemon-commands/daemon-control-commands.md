### DaemonControlCommands

![DaemonCommands Structure](DaemonCommandsView.svg)

#### Purpose

`DaemonControlCommands` implements the commands that control a running daemon: `stop`, `status`, `open`, and `close`.
Each is a thin front-end for the library's `DaemonClient`: it maps the options of the `Context` to one call, prints the
answer through the `Context`, and so decides the exit code. It contains no camera logic. Its main design decision is
which commands are idempotent: those that ask for a state (`stop`, `status`, `close --all`) succeed when the state is
reached or the daemon is not there, and those that name something that must exist (`open`, `close --camera`) fail when
it does not.

#### Data Model

- **StopPatience** (10 s) and **StopPoll** (50 ms): how long `stop` waits for the daemon to end after it has answered.
- No other state: the endpoint is an argument of every command, and the commands without it use the default endpoint.

#### Key Methods

**Stop**: When no process holds the lock, print `The AgentVision daemon is not running.` (exit 0). Otherwise send
`shutdown` and then wait until the lock is free, which is when the process has ended; print
`AgentVision daemon stopped.`. A daemon that answered but still runs after the patience is an error. A daemon that ended
between the check and the request counts as not running. Stopping works with a daemon of another protocol version,
because the library accepts `shutdown` at any version.

**Status**: Names the instance in use on every answer (`endpoint.Instance`, or `default` when it is `null`): the line
`  Instance:  <name>` follows `AgentVision daemon is running.`, and follows `The AgentVision daemon is not running.`
when no daemon runs (exit 0). Otherwise print the daemon (instance, process, protocol,
start time and uptime) and `Open cameras: none` or the count, and for each camera, in the style of the `cameras`
command: the number (its index, or its identifier when it has none) and name, `Id`, `Backend`, `Format` (size, pixel
format, frame rate), `Open for` (hours, minutes, seconds), `Frames`, `Last frame` (seconds ago, or none yet), and
`State`.

**Open**: Requires the camera (a context without it is an `InvalidOperationException`). Calls `DaemonClient.Open` with
the options that `SnapCommand.BuildOpenOptions` builds from the context, so that `open` and `snap` open a camera the
same way. Prints `Opened camera N: <name> (<format>)`, or `Already open: ...` when the daemon reports it, with a note
that the capture options and the warm-up apply only when a camera is opened, and the commands that change them
(`close --camera`, then `open`), when any were given. The camera in that suggested command is the text the user typed,
quoted by `SnapCommand.QuoteArgument` when it is empty or contains white space or a double quote, so that the command
can be copied and run. A failure to open a camera when no capture option was given has
the hint of `SnapCommand.WithOpenHint` appended (a smaller capture format, because the default is the highest
resolution). The daemon is never started by this
command; the error of a missing daemon says how to start it.

**Close**: With `--camera`, calls `DaemonClient.Close` and prints `Closed camera N: <name>`; a camera that is not open,
or no daemon, is an error. With `--all`, no daemon or no open camera is not an error: it prints that nothing was open;
otherwise it prints the count and the cameras that were closed. A context with neither is an
`InvalidOperationException`.

**Guard**: Runs a command body and turns the expected failures (the library's `DaemonException` family, `IOException`,
and `UnauthorizedAccessException`) into `Error: <message>` through `Context.WriteError`, so that the exit code is 1. The
messages come from the library: they name the camera or the command to run. A camera that cannot be opened gets the
capture format hint.

#### Error Handling

Null arguments are `ArgumentNullException`; a context that lacks the camera (`open`) or both options (`close`) is an
`InvalidOperationException`, because a context created from a command line that asks for the command always has them. A
refused request never changes the daemon, so the daemon answers the next command.

#### Dependencies

- **DaemonClient**, **DaemonEndpoint**, and the result records (AgentVisionCore Daemon).
- **Context**: options and output channels (`WriteLine`, `WriteError`), which honor `--silent` and `--log`.
- **SnapCommand.BuildOpenOptions** and **SnapCommand.WithOpenHint**: the mapping of the capture options and the
  open-failure hint. The text of a format is `CameraFormat.ToString()` of the library.

#### Callers

`Program` (the four commands) and the tests.
