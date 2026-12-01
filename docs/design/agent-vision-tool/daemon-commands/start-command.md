### StartCommand

![DaemonCommands Structure](DaemonCommandsView.svg)

#### Purpose

`StartCommand` implements the `start` command: it makes sure that a daemon runs, starting a new process when none does,
and returns when the daemon answers. It is process-level glue, not camera logic: the daemon is a copy of the tool itself
(see *DaemonHostCommand*), and the library's `DaemonClient` tells when it answers. The command is idempotent, so that
scripts can call it before every use, and it never waits for a daemon that is not coming.

#### Data Model

- **DaemonLaunch** (record): the program to run and its arguments.
- **SpawnedDaemon**: the process that was started, as far as the command needs it: its id, its exit code once it has
  ended, and the handle to release. A delegate (`DaemonSpawner`) creates it, which is how tests start an in-process
  daemon instead of a process.
- **StartCommandOptions** (record): `ReadyTimeout` (30 s), `PollInterval` (100 ms), and `ExitGrace` (3 s: how long to
  keep waiting after the new process ended, because a second daemon that loses the lock ends normally while the first
  answers).

#### Key Methods

**Run (context)** and **Run (context, endpoint, spawner, options)**: The command.

- *Algorithm*:
  1. When no process holds the lock of the endpoint (`IsDaemonLockHeld`), create a daemon process with the spawner. A
     lock file that nobody holds, or a stale pipe or socket, does not count as a daemon.
  2. Wait until a `Ping` with the probe limits of the client (1 s connect, 2 s answer) succeeds. Stop waiting when the
     time limit is over, or when the new process has ended and the grace period has passed. When no process was created
     in step 1 and a later probe finds the lock free (the first probe had seen a passing liveness probe of another
     client, not a daemon), create the process then.
  3. When the answering daemon speaks another protocol version, report an error that names both versions and the
     commands `stop` and `start`.
  4. Print `AgentVision daemon started (process N).` when this command started a process, and
     `AgentVision daemon is already running (process N).` otherwise; N is the process that answered.
- *Failures*: A process that ended early, a timeout, a spawner that failed, and a daemon of another version are written
  as `Error: ...` with exit code 1. The first two add the last five lines of the log file of the endpoint.

**ResolveLaunch**: Works out what to run, as a pure function of the path of the running program and of the tool
assembly. When the program is the installed tool (its own apphost), the copy is the same program with `--daemon`. When
it is the `dotnet` host (`dotnet <dll>` or `dotnet run`), the copy is `dotnet <dll> --daemon`. An unknown program, or
`dotnet` without the assembly, is an `InvalidOperationException`, reported as an error of the command.

**JoinArguments**: Builds the one command line that the Windows shell start needs, quoting an argument that is empty or
has a space, tab, or quote and doubling the backslashes before a quote, as the Windows runtime parses it back.

**SpawnDetached**: The real spawner. On Windows it starts the program through the shell (`UseShellExecute`) with a
hidden window, because that is the start mode that hands the new process none of the handles of a caller that redirects
its output; a start with redirected streams leaves the daemon holding the caller's pipe, and a caller that reads to the
end waits for as long as the daemon lives. On Linux and macOS it redirects all three standard streams to pipes of its
own (the runtime replaces the three streams of the child and closes every other handle), closes the input, and on Linux
runs the program through the session-leader program of the system so that a hangup of the caller's terminal does not
reach it. The working directory is the state folder of the endpoint, so the daemon never keeps the directory of the
caller in use. The environment is inherited, which passes `AGENTVISION_INSTANCE` on.

#### Error Handling

`ArgumentNullException` for null arguments. `Win32Exception`, `InvalidOperationException`, `IOException`, and
`UnauthorizedAccessException` while starting and probing are reported as
`Error: The AgentVision daemon could not be started: ...` with exit code 1. A daemon exception while waiting means "not
yet" and is retried until a limit is reached.

#### Dependencies

- **DaemonEndpoint** and **DaemonClient** (AgentVisionCore): the lock probe and the ping.
- **Context** and **HelpCommand.ToolName**: the output and the command names in messages.
- **DaemonHostCommand** (through the new process): the copy runs the hidden argument.

The unit tests additionally use the library's `DaemonServer`, through the test helper `TestDaemon` over a fake camera
source, as the daemon that the spawner starts; this is a test dependency only (see the verification design).

#### Callers

`Program` (the `start` command) and the tests.
