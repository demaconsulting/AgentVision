## Program

![AgentVisionTool Structure](AgentVisionToolView.svg)

### Purpose

`Program` is the entry point and execution orchestrator for the AgentVisionTool system. Its single
responsibility is to hand the `help` command to `HelpCommand`, otherwise create a `Context`
from the command-line arguments, dispatch to the appropriate handler based on the parsed flags and command,
and return the exit code.

### Data Model

**Version**: `string` (static property) — The tool version read from
`AssemblyInformationalVersionAttribute` on every access, falling back to `AssemblyVersion`, then
`"0.0.0"`. No caching is applied; callers that need the value more than once should store it
locally.

### Key Methods

**Main**: Entry point for the tool process.

- *Parameters*: `string[] args` — command-line arguments from the host environment.
- *Returns*: `int` — exit code; 0 for success, 1 for expected errors; for the `help` command,
  the exit code of `HelpCommand` (see *Help Command* in the system design).
- *Preconditions*: None.
- *Postconditions*: Exit code reflects whether any errors were reported during execution.

First calls `HelpCommand.Default.TryRun(args, out exitCode)`. The `help` command is not an option, so `Context.Create`
would reject it; when the help command answers, `Main` returns its exit code. Otherwise creates a `Context` using
`Context.Create(args)`, calls `Run(context)`, and returns `context.ExitCode`. Catches every expected failure (see
`IsExpectedError`) — writes `"Error: {message}"` to stderr and returns 1; when `--json` is among the arguments it
writes the JSON error object on stdout instead, with the kind of `JsonOutput.ErrorKind` (`invalidArguments` for an
argument or operation error) and the first command word given (`ReportFailure`), and returns 1. Catches any other
`Exception` — writes
`"Unexpected error: {message}"` to stderr and re-throws so the runtime can record it.

**IsExpectedError**: Decides whether an exception that reached `Main` is an expected failure.

- *Parameters*: `Exception ex` — the exception; not null.
- *Returns*: `bool` — true for `ArgumentException`, `InvalidOperationException`, `IOException` (and its subclasses),
  `UnauthorizedAccessException`, `FormatException`, `InvalidDataException`, and the library's `CameraException` and
  `DaemonException` families (the daemon family also covers a reply that cannot be parsed); false otherwise.

The list lives in this one predicate, so a new parser or network exception is added in one place. The tool uses no
network.

**Run**: Dispatches execution based on parsed flags.

- *Parameters*: `Context context` — the parsed context.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: Exactly one handler has been called.

Inspects flags in priority order: (0) if `context.DaemonHost` is true (the hidden `--daemon` argument), calls
`DaemonHostCommand.Run(context)` and returns, before the banner and before the version query, because the daemon process
prints nothing; (1) if `context.Version` is true, calls
`context.WriteLine(Version)` and returns, with no banner; (2) if `context.Help` is
true, calls `PrintBanner` and `PrintHelp` and returns; (3) if `context.Validate` is true, calls `PrintBanner` and then
`Validation.Run(context)`; (4) if `context.Cameras` is true, calls `CamerasCommand.Run(context)`;
(5) if `context.Snap` is true, calls `SnapCommand.Run(context)`; (6) if the context asks for `start`, `stop`, `status`,
`open`, or `close`, calls `StartCommand.Run` or the matching method of `DaemonControlCommands`; (7) otherwise calls
`RunToolLogic(context)`, which prints the banner and then one line of guidance. The banner is printed only for
`--help`, `--validate`, and the default behavior: the commands and the version query print none, so that their output is
only the answer that was asked for, and a script or an AI agent that reads it has no banner to skip. A second overload takes the source of the cameras (`ICameraSource`) and passes it to the
`cameras` command (`CamerasCommand.Run` with a `CameraEnumerator` over the source), to the `snap` command (`SnapCommand.Run`
with a `CameraSnapper` over the source and the endpoint of the current instance), and to `Validation.Run`; it exists
so that tests can run the whole dispatch over fake cameras. `Run(context)` uses the cameras of the host.

**PrintBanner**: Writes the tool name, version, and copyright line to `context`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**PrintHelp**: Writes the usage text in the order of how often each part is needed, "Huffman" style, in at most 50 lines
after the banner and at most 80 columns per line: the usage synopsis (`agentvision [options] <command>` and
`agentvision help [topic]`); the quick start of the common workflow, one command per line with any description
indented under it (`cameras`, `start`, an overview `snap` with `--max-size 640 --grid`, a detail `snap` with
`--cell C3:D4` that notes that several `--output` in one snap share one frame, the all-cameras `snap`, `stop`, and the
`snap` that needs no daemon, which takes several seconds); the commands table (`cameras`, `snap`, `start`, `stop`,
`status`, `open`, and `close`, where `open` pre-warms a camera that its first snap would otherwise open); the snap
options, led by the statement that `--output` is required and repeated once per picture, with the quoting of `--crop`
and `--region`; the capture options, with the trade-off of the capture height; the general options; and three one-line
pointers to the topics `getting-started`, `snap-output`, and `daemon`. Placeholders are uppercase as in the help cards
(`N`, `FILE`, `CAMERA`, `X,Y,W,H`, `CELL`, `PX`). It ends with `HelpCommand.Default.Footer`, the pointer to the help
command. The hidden `--daemon` argument is not listed. The detail (cameras that several backends report, regions at
full resolution, the all-cameras picture) lives in the help cards, so this text stays about one screen.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**RunToolLogic**: Default behavior when neither an action flag nor a command is given. It prints the banner and then
writes one line of
guidance that points to the usage text (`agentvision --help`) and the help topics (`agentvision help`) to
`context`. It is not an error, so the exit code stays 0.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

### Error Handling

`Main` handles errors at two levels. Expected errors (see `IsExpectedError`) are written to stderr as
`"Error: {message}"` and cause exit code 1 without a stack trace. Unexpected errors (`Exception`) are written to
stderr as
`"Unexpected error: {message}"` and re-thrown so the runtime can record them in event logs.
`Run`, `PrintBanner`, `PrintHelp`, and `RunToolLogic` do not catch exceptions; all errors
propagate to `Main`.

### Dependencies

- **HelpCommand** — `Program.Main` offers the arguments to `HelpCommand.Default.TryRun` before
  the options are parsed, and `PrintHelp` writes `HelpCommand.Default.Footer`.
- **Context** — `Program` reads parsed flags from `Context` and calls `Context.WriteLine` and
  `Context.WriteError` for all output.
- **Validation** — `Program.Run` calls `Validation.Run(context)` when the `--validate` flag is
  set.
- **CamerasCommand** — `Program.Run` calls `CamerasCommand.Run(context)` when the `cameras` command
  is given.
- **SnapCommand** — `Program.Run` calls `SnapCommand.Run(context)` when the `snap` command is given.
- **StartCommand**, **DaemonControlCommands**, and **DaemonHostCommand** (the *DaemonCommands* subsystem) —
  `Program.Run` calls them for the daemon commands and for the hidden `--daemon` argument.

### Callers

N/A - entry point, called by the host environment.
