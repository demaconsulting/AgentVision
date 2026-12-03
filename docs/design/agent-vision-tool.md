# AgentVisionTool

![AgentVisionTool Structure](AgentVisionToolView.svg)

## Architecture

The AgentVisionTool system is the `agentvision` command-line application built on .NET. It is the thin
front-end of the AgentVision product: it handles arguments, output, exit codes, help, and self-validation, and
calls the *AgentVisionCore* library for everything to do with cameras, which never depends on the tool. It is
structured as one system containing three top-level units (`Program`, `CamerasCommand`, and `SnapCommand`) and
four subsystems (`Cli`, `DaemonCommands`, `SelfTest`, `Utilities`):

```mermaid
flowchart TD
    Program
    CamerasCommand
    SnapCommand
    subgraph Cli
        Context
        HelpCommand
    end
    subgraph DaemonCommands
        StartCommand
        DaemonHostCommand
        DaemonControlCommands
    end
    subgraph SelfTest
        Validation
    end
    subgraph Utilities
        PathHelpers
    end
    subgraph AgentVisionCore
        CameraEnumerator
        CameraSnapper
        DaemonClient
        DaemonServer
    end
    Program --> HelpCommand
    Program --> Context
    Program --> Validation
    Program --> CamerasCommand
    CamerasCommand --> CameraEnumerator
    CamerasCommand --> Context
    Program --> SnapCommand
    SnapCommand --> CameraSnapper
    SnapCommand --> DaemonClient
    SnapCommand --> Context
    Program --> StartCommand
    Program --> DaemonHostCommand
    Program --> DaemonControlCommands
    StartCommand --> DaemonClient
    DaemonHostCommand --> DaemonServer
    DaemonControlCommands --> DaemonClient
    Validation --> Program
    Validation --> PathHelpers
    Context --> PathHelpers
    SnapCommand --> PathHelpers
```

`Program` is the entry point. It first offers the arguments to `HelpCommand`, which answers the `help` command from the
built-in help cards; otherwise it creates a `Context` from the `Cli` subsystem, hands the process to `DaemonHostCommand`
when the hidden `--daemon` argument is given, dispatches to `Validation` when `--validate` is passed, to
`CamerasCommand` when the `cameras` command is given, to `SnapCommand` when the `snap` command is given, or to the
`DaemonCommands` subsystem when `start`, `stop`, `status`, `open`, or `close` is given, and returns the exit code from
`Context`. `CamerasCommand` prints the cameras that the library's `CameraEnumerator` lists, one for each physical camera
(or every backend entry with `--all-backends`). `SnapCommand` maps the options to a request for one picture and takes it
through the library's `DaemonClient` when the background daemon runs, and otherwise with the library's `CameraSnapper`,
which opens the camera, saves one picture, and closes the camera, and reports the result or the error. The
`DaemonCommands` subsystem starts the daemon as a detached copy of the tool (`StartCommand`), makes a process the daemon
(`DaemonHostCommand`, over the library's `DaemonServer`), and controls it through the library's client
(`DaemonControlCommands`); the daemon keeps cameras open between commands. `Validation` calls `Program.Run` recursively
to exercise the tool during self-testing, and uses `PathHelpers` to construct safe temporary file paths. `Context`,
`Validation`, and `SnapCommand` use `PathHelpers` to create the folder of an output file before it is written.

## External Interfaces

**Command-Line Interface**: The primary input interface for tool invocation.

- *Type*: CLI.
- *Role*: Consumer (the host environment invokes the system with command-line arguments).
- *Contract*: Accepts the `help` command as the first argument (see Help Command below), or one of the `cameras`,
  `snap`, `start`, `stop`, `status`, `open`, and `close` commands, which may stand among the options, and the arguments
  `-v`/`--version`, `-?`/`-h`/`--help`, `--silent`, `--validate`, `--results <file>`, `--result <file>` (legacy alias
  for `--results`), `--depth <n>`, `--log <file>`, and `--json` (every command: one JSON object instead of text); the
  `snap`, `open`, and `close` commands also take
  `--camera <index|id|name>` (`snap` also `all`, which composes every camera into one picture and takes no region or
  grid), `close` takes `--all` instead, the `cameras` command takes `--all-backends` (every backend entry) and
  `--formats` (every format in the text listing), the `snap` command takes `--output <file>`, which can be repeated
  (at most 16, with different files; each one is followed by its own picture options, and all pictures come from one
  frame), the region
  options `--crop <x,y,w,h>`, `--region <x,y,w,h>`, and `--cell <c>[:<c>]` (at most one per output), the scale options
  `--max-size <px>` and `--scale <f>` (at most one per output), and `--grid` and `--grid-size <cols>x<rows>`, and the
  `snap` and
  `open` commands take `--capture-width <px>`, `--capture-height <px>`,
  `--fps <n>`, and
  `--warmup <ms>`. The hidden argument `--daemon` makes the process the background daemon and is not part of the public
  contract. Returns exit code 0 for success and 1 for failures. The `cameras` command returns 0 also when no camera is
  found; the `snap` command returns 0 only when the picture was saved; `stop`, `status`, and `close --all` return 0 also
  when no daemon runs, while `open` and `close --camera` return 1 then.
- *Constraints*: Unknown arguments, a command given twice, two different commands, an option without a command that
  accepts it, a command without an option that it requires, and invalid option values cause exit code 1 and an error
  message on stderr. An option that takes a value treats a following option (`--...`, `-?`, `-h`, or `-v`) as a missing
  value, and argument errors name no parameter. *Error reporting and `--silent`/`--log`*: argument errors, and a log
  file that cannot be opened, are found while the `Context` is being created, before `--silent` and `--log` take effect,
  so they are always printed to stderr and never logged. Every error found after that is reported through the `Context`:
  `--silent` hides it from the console, `--log` records it, and the exit code is 1 either way. An expected failure that
  escapes to `Program.Main` is printed to stderr like an argument error. The environment variable `AGENTVISION_INSTANCE`
  (letters, digits, `-`, and `_`, at most 32 characters) selects a separate daemon for the commands that use one; the
  daemon is per user, so agents that share a machine each set it to their own name, and `status` names the instance in
  use (`default` when it is not set). The usage text (`--help`) starts with a quick start of the common workflow, and
  the `getting-started` topic holds that workflow, the sizes that `snap` returns, the sharing of a machine, and the
  quoting of comma lists (PowerShell splits an unquoted comma list, so `--crop` and `--region` values are quoted).

**Background Daemon**: The long-lived process that keeps cameras open.

- *Type*: Operating system process, reached through the per-user pipe of the AgentVisionCore library.
- *Role*: Provider (the process that `start` creates) and Consumer (the commands that ask it).
- *Contract*: `start` creates it as a detached copy of the tool, `stop` ends it, and `status`, `open`, `close`, and
  `snap` talk to it. It writes a log file in the `AgentVision` folder of the per-user application data folder.
- *Constraints*: One daemon per user and instance. It holds the program files of the tool open, so it must be stopped
  before the tool is replaced.

**Help Command**: Built-in help, answered from help cards embedded in the tool assembly.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: `agentvision help` prints the topic index and `agentvision help <topic>` prints a
  topic card with its examples; HelpCards adds `--example`, `--search`, and `--json`. Returns exit
  code 0 for success, 2 for a wrong help argument or an unknown topic, and 70 for a defective card
  catalog.
- *Constraints*: `help` must be the first argument. It is answered before the options are parsed,
  so `--silent` and `--log` do not apply and no banner is printed.

**Standard Output**: Normal program output written to `Console.Out`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes version, help text with its banner, the camera list, the saved-picture lines (one for each output),
  validation summary
  with its banner, or the default guidance message with its banner depending on the flags and command provided; the
  banner is printed only for `--help`, `--validate`, and the default guidance. Suppressed when `--silent` is active;
  the log file still receives all output.
- *Constraints*: Human-readable text in text mode, for which no machine-parseable format is promised; with `--json`
  the output is one JSON object per run whose schema is the contract (see the JsonOutput design).

**Standard Error**: Error message output written to `Console.Error`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes error messages in red when a failure occurs, including the camera, file, and region errors of
  the `snap` command. Errors reported through the context are suppressed when `--silent` is active, but the exit code is
  still set to 1; argument errors are always written (see *Error reporting* under Command-Line Interface).
- *Constraints*: Color output requires a terminal that supports `ConsoleColor`.

**Picture File**: The file that the `snap` command writes.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When the `snap` command succeeds, `--output <file>` holds one picture of the camera in the
  format that the extension (`.png`, `.jpg`, `.jpeg`, `.bmp`) chooses, with the region, scale, and grid that the options
  ask for (select the region, scale it, then draw the grid).
  An existing file is overwritten.
- *Constraints*: The folder of each output file is created when it does not exist; a folder that cannot be created is
  reported as an error with exit code 1. When the command fails, no new file is written.

**Log File**: Optional persistent output file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--log <file>` is supplied, all `Context.WriteLine` and `Context.WriteError`
  output is written to the file regardless of `--silent`. The file is truncated at open, and its folder is created when
  it does not exist.
- *Constraints*: The path must be writable; failure to create the folder or open the file raises an
  `InvalidOperationException` and causes exit code 1.

**Results File**: Optional self-validation results file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--results <file>` is supplied alongside `--validate`, self-validation results
  are serialized to the file. Extension `.trx` selects MSTest TRX format; `.xml` selects JUnit
  XML format. The folder of the file is created when it does not exist.
- *Constraints*: Any other extension causes an error message and exit code 1; no file is written. A folder that
  cannot be created, or a file that cannot be written, is reported through the `Context` and causes exit code 1.

## Dependencies

- **AgentVisionCore** (the `DemaConsulting.AgentVision.Core` library, produced in this repository): the
  `CamerasCommand` unit uses its `CameraEnumerator` to list the cameras, the `SnapCommand` unit uses its
  `CameraSnapper` to take a picture and its `DaemonClient` to take one through the daemon, and the `DaemonCommands`
  subsystem uses its `DaemonServer`, `DaemonClient`, and `DaemonEndpoint` to host, reach, and find the daemon. The tool
  package bundles the library, and through it FlashCap (see
  *FlashCap Integration Design*) and CanvasNet (see *CanvasNet Integration Design*), which only the library uses.
- **DemaConsulting.TestResults**: provides `TestResults`, `TestResult`, `TestOutcome`, `TrxSerializer`, and
  `JUnitSerializer` for accumulating the self-validation results and writing the results files (see *TestResults*, the
  OTS integration design).
- **DemaConsulting.HelpCards**: loads, validates, and serves the built-in help cards for the
  `help` command (see *HelpCards*, the OTS integration design).

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. The host environment starts the tool process and passes command-line arguments to
   `Program.Main`.
2. `Program.Main` offers the arguments to `HelpCommand.TryRun`. When the first argument is
   `help`, the help command builds the card catalog, writes its answer to the console, and
   `Program.Main` returns its exit code. Any other first argument returns at once without
   building the catalog.
3. `Program.Main` calls `Context.Create(args)`, which parses the arguments and opens the log
   file if `--log` was specified. An `ArgumentException` or `InvalidOperationException` at
   this point is caught, written to stderr, and causes exit code 1.
4. `Program.Run(context)` inspects the parsed flags and dispatches to one handler:
   - hidden `--daemon` argument → `DaemonHostCommand.Run(context)`, which runs until the daemon is stopped; no banner.
   - `--version` flag → `context.WriteLine(Version)`, then return; no banner.
   - `--help` flag → `PrintBanner(context)`, then `PrintHelp(context)`, which ends with the pointer to the help
     command, then return.
   - `--validate` flag → `PrintBanner(context)`, then `Validation.Run(context)`.
   - `cameras` command → `CamerasCommand.Run(context)`; no banner.
   - `snap` command → `SnapCommand.Run(context)`; no banner.
   - `start` command → `StartCommand.Run(context)`; `stop`, `status`, `open`, or `close` command → the matching
     method of `DaemonControlCommands`; no banner.
   - None → `RunToolLogic(context)`, which prints the banner and writes one line of guidance.
5. `Program.Main` returns `context.ExitCode` (0 if no errors were reported, 1 otherwise). An expected failure that
   escapes to `Program.Main` (an argument, operation, file-system, bad-data, camera, or daemon exception; see
   `Program.IsExpectedError`) is written to stderr as `Error: {message}` and causes exit code 1; any other exception
   is written as `Unexpected error: {message}` and re-thrown.

## Design Constraints

- Platform: multi-targets net10.0 and net11.0 framework compatibility specifications on Windows and Linux.
- Threading: single-threaded console application; no shared mutable state between invocations. The daemon process is
  the library's server, which serves clients on tasks of its own.
- Immutability: `Context` properties are set once at construction via `init` accessors and are
  read-only thereafter.
- Resource lifecycle: `Context` implements `IDisposable`; callers must dispose it to flush and
  close any open log file handle.
- Path safety: the temporary file paths that `Validation` builds are combined with `PathHelpers.SafePathCombine`. The
  paths that the user supplies (`--output`, `--log`, and `--results`) are not validated by the tool: they are used as
  given and resolved against the working directory, and a path that cannot be written is reported as an error (the
  log file as an `InvalidOperationException`, the picture file and the results file as an `Error: ...` message). The
  AgentVisionCore library checks the output extension and folder of a picture.
- Output folders: every output file path (`--log`, `--results`, and each `--output`) is passed to
  `PathHelpers.CreateParentDirectory` before the file is written, so a missing folder is created the same way for every
  output.
