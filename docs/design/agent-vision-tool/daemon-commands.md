## DaemonCommands

![DaemonCommands Structure](DaemonCommandsView.svg)

### Overview

The `DaemonCommands` subsystem is the command-line front-end of the background daemon that the AgentVisionCore library
provides (see the *Daemon* design of that library). Opening a camera takes seconds, so an agent that takes many pictures
wants a daemon that keeps the cameras open between two commands. The library owns the daemon, its protocol, and its
client; this subsystem only does the two things that belong to the process of the tool, and maps the commands to calls
of the client:

- `StartCommand` implements `start`. It starts a copy of the tool itself, detached from the caller, and waits until a
  daemon answers.
- `DaemonHostCommand` implements the hidden `--daemon` argument that the copy runs with. It makes the process the
  daemon: the library's `DaemonServer` over the cameras of the machine, with the stop signals connected and a log file.
- `DaemonControlCommands` implements `stop`, `status`, `open`, and `close`. Each maps the options of the `Context` to
  one call of the library's `DaemonClient` and prints the answer.

The subsystem contains no camera logic: it never opens a camera, reads a frame, or writes a picture. The `snap` command
also uses the daemon, but it stays a unit of its own (see the *SnapCommand* design) because it works with and without
one.

```mermaid
flowchart TD
    Program --> StartCommand
    Program --> DaemonHostCommand
    Program --> DaemonControlCommands
    StartCommand -->|runs a copy of the tool| DaemonHostCommand
    StartCommand --> DaemonClient
    DaemonHostCommand --> DaemonServer
    DaemonControlCommands --> DaemonClient
    DaemonControlCommands --> SnapCommand
    DaemonClient -->|pipe| DaemonServer
```

### Interfaces

**Commands**: `start`, `stop`, `status`, `open`, and `close`, and the hidden `--daemon` argument.

- *Type*: CLI (through `Program` and the `Context`).
- *Role*: Provider.
- *Contract*: `start` returns when a daemon answers and prints `AgentVision daemon started (process N).` or, when one
  already ran, `AgentVision daemon is already running (process N).`. `stop` returns when the daemon has ended and prints
  `AgentVision daemon stopped.`, or says that none runs. `status` prints the daemon and its open cameras. `open` opens a
  camera and prints its format. `close` closes one camera (`--camera`) or all (`--all`). Exit code 0 for success, 1 for
  an error. `stop`, `status`, and `close --all` succeed when no daemon runs; `open` and `close --camera` fail then.
- *Constraints*: The daemon is found through the library's endpoint, which the `AGENTVISION_INSTANCE` environment
  variable selects. `open` never starts the daemon.

**Detached process**: The process that `start` creates.

- *Type*: Operating system process.
- *Role*: Provider (of the daemon) to the user, Consumer of the operating system.
- *Contract*: The process is the tool with the argument `--daemon`, with the state folder of the endpoint as working
  directory, no window, and none of the caller's handles. It prints nothing, writes the log file of the endpoint, and
  ends with exit code 0 after a stop.
- *Constraints*: Windows starts it through the shell with a hidden window (the only way that hands it no handle of a
  caller's redirected output); Linux and macOS give it pipes of its own and, on Linux, a session of its own through the
  session-leader program of the system.

### Design

`Program` dispatches to the three units; they do not call each other, except that `StartCommand` runs the tool again,
which reaches `DaemonHostCommand` through `Program` in the new process. All three use the library's `DaemonEndpoint`
(default endpoint of the user and the `AGENTVISION_INSTANCE` variable) and `DaemonClient`. Every unit has an overload
that takes the endpoint, and `StartCommand` one that takes the spawner of the process, so that tests run against a
daemon in the test process over fake cameras and never touch the daemon of a developer.

Failures that a user can cause or repair are expected: they are written as `Error: <message>` through the `Context`,
which sets exit code 1. They are the library's daemon exceptions (no daemon, no answer, another protocol version, a
refused request) and problems with the lock or state files. Anything else is a defect and propagates to `Program.Main`.

The one process-level concern of the subsystem is that the daemon must not inherit the handles of the caller: an agent
harness that reads the output of `start` until every handle is closed would otherwise wait as long as the daemon lives.
`StartCommand` therefore uses the start mode of each operating system that hands over nothing, and an integration test
runs the built tool with an output reader that waits for the end of the output.

### Dependencies

- **AgentVisionCore Daemon subsystem**: `DaemonEndpoint`, `DaemonClient`, `DaemonServer`, the result records, and the
  exception types.
- **Cli**: `Context` for the options and the output channels; `HelpCommand.ToolName` for the names in messages.
- **SnapCommand**: `DaemonControlCommands.Open` maps the capture options of the context with the same function as the
  `snap` command, so both open a camera the same way.
