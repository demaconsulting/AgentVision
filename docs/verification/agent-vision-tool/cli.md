## Cli

### Verification Approach

The `Cli` subsystem is verified by integration tests defined in `CliSubsystemTests.cs`. Each
test exercises `Context.Create` and `Program.Run` together, treating the pair as the observable
subsystem interface; `Program` is the host that drives the `Context`, and the command units that it dispatches to
(`Validation`, `CamerasCommand`, `SnapCommand`, and the daemon commands) are not under test here: they run only far
enough to show that the dispatch happened, and their behavior is verified by their own units and subsystems. Every
camera that a test reaches is a fake source (the overload of `Program.Run` that takes a camera source), and the
daemon commands run under a unique `AGENTVISION_INSTANCE`, so the tests need no camera hardware and give the same
result on every machine. The real cameras are covered only by the opt-in hardware tests. The `Cli` subsystem has no
dependency on another subsystem of the tool beyond this host.

Each malformed, duplicate, missing, and invalid-value argument case is verified at the unit level by `ContextTests.cs`
(see the *Context* verification design); this subsystem verifies the representative flows through the entry point.

The help command is verified through `HelpCommand.Create`, which writes to in-memory writers.

### Test Environment

N/A - standard test environment; no camera hardware.

### Acceptance Criteria

- All integration tests pass with zero failures, with or without a camera on the machine.
- The version, help, validate, silent, results, result alias, log, depth, cameras, all-backends, snap, and daemon
  command flows listed in the scenarios below give the stated observable behavior when passed through `Context.Create`
  and `Program.Run`; the other argument cases are verified by the *Context* unit.
- Invalid arguments produce exit code 1 and an error message.
- Log files and results files are created at the specified paths when the corresponding flags
  are used.
- The `help` command prints a requested topic from the built-in help cards.

### Test Scenarios

**CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits**: Arguments `["--version"]`
are passed through `Context.Create` and `Program.Run`; standard output contains the version
string and exit code is 0. This scenario is tested by
`CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits`.

**CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag**: Arguments
`["-v"]` are passed through `Context.Create` and `Program.Run`; standard output contains the
version string and exit code is 0. This scenario is tested by
`CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits**: Arguments `["--help"]` are
passed through `Context.Create` and `Program.Run`; standard output contains help text and exit
code is 0. This scenario is tested by
`CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag**: Arguments
`["-?"]` are passed; standard output contains help text and exit code is 0. This scenario is
tested by
`CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag**: Arguments
`["-h"]` are passed; standard output contains help text and exit code is 0. This scenario is
tested by `CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag`.

**CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits**: Arguments `["--validate"]`
are passed with a fake camera source; standard output contains `"Total Tests:"` and exit code is 0. This scenario is
tested by `CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits`.

**CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput**: Arguments `["--version", "--silent"]`
are passed; standard output and standard error are empty and exit code is 0, confirming `--silent` suppresses all
console output. This scenario is tested by
`CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput`.

**CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile**: Arguments
`["--validate", "--results", "<tmp>.trx"]` are passed; a results file is created at the
specified path and exit code is 0. This scenario is tested by
`CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile`.

**CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile**: Arguments `["--log", "<tmp>.log"]` are
passed; a log file is created at the specified path and exit code is 0. This scenario is tested
by `CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile`.

**CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero**: Arguments
`["--unknown-flag"]` are passed directly to `Program.Main`; exit code is 1 and standard error
contains an error message including the unknown flag. This scenario is tested by
`CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero`.

**CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr**: A `Context` is created with
no arguments and `WriteError` is called with a known message; standard error receives the
message and exit code is non-zero. This scenario is tested by
`CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr`.

**CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile**: Arguments
`["--validate", "--result", "<tmp>.trx"]` (legacy alias) are passed; a results file is created
at the specified path and exit code is 0. This scenario is tested by
`CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile`.

**CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth**: Arguments `["--depth", "2"]`
are passed; the heading depth is set to 2 and exit code is 0, confirming the `--depth` flag is
correctly parsed and propagated through `Context`. This scenario is tested by
`CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth`.

**CliSubsystem_HelpCommand_TopicRequested_PrintsTopic**: Arguments `["help", "command-line"]` are
offered to `HelpCommand.TryRun`, which answers with the command-line topic and exit code 0. This
scenario is tested by `CliSubsystem_HelpCommand_TopicRequested_PrintsTopic`.

**CliSubsystem_CamerasFlow_ContextAndProgram_ListsCameras**: Arguments `["cameras"]` are passed
through `Context.Create` and `Program.Run` with a fake camera source with one camera; the context records the
command, standard output contains `Cameras found: 1` and `Camera 0: Desk Camera`, and exit code is 0. This scenario is
tested by `CliSubsystem_CamerasFlow_ContextAndProgram_ListsCameras`.

**CliSubsystem_AllBackendsFlow_ContextAndProgram_ListsBackendEntries**: Arguments `["cameras", "--all-backends"]` are
passed through `Context.Create` and `Program.Run` with a fake camera source with one camera; the context records the
option, standard output contains `Backend entries found: 1` and `Backend entry: Desk Camera` and not `Cameras found`,
and exit code is 0. This scenario is tested by `CliSubsystem_AllBackendsFlow_ContextAndProgram_ListsBackendEntries`.

**CliSubsystem_Snap_ArgumentsAreParsed**: Arguments of the `snap` command with every option and camera 99 are passed
through `Context.Create` and `Program.Run` with a fake camera source and a unique daemon instance; the context records
the command and each option, the error output contains `not found`, and exit code is 1. This scenario is tested by
`CliSubsystem_Snap_ArgumentsAreParsed`.

**CliSubsystem_Snap_MissingRequiredOption_IsRejected**: Arguments `["snap", "--camera", "0"]` are passed directly to
`Program.Main`; exit code is 1 and standard error says that `--output` is required. This scenario is tested by
`CliSubsystem_Snap_MissingRequiredOption_IsRejected`.

**CliSubsystem_DaemonCommands_ArgumentsAreParsedAndDispatched**: With a unique `AGENTVISION_INSTANCE`, the arguments
`["status"]` are passed through `Context.Create` and `Program.Run`; the context records the command, standard output
says that the daemon is not running, and exit code is 0; the arguments `["close", "--output", "f.png"]` are rejected
with a message that names the `snap` command. This scenario is tested by
`CliSubsystem_DaemonCommands_ArgumentsAreParsedAndDispatched`.

**CliSubsystem_SeveralOutputsAndJson_ContextAndProgram_WritesOneObjectWithOutputs**: `snap --json` with two outputs,
each with its own option, is parsed by the context and run by the program over a fake camera; the outputs carry their
own options, both files exist, and stdout holds one object with two outputs. This scenario is tested by the test of the
same name.

**CliSubsystem_JsonCamerasAndParseError_ContextAndProgram_WriteOneObjectEach**: `cameras --json` over a fake camera
writes one object with the camera, its formats, and no warnings; `Main` with `cameras --json --unknown-option` writes
one `invalidArguments` error object on stdout, nothing on stderr, and exits 1. This scenario is tested by the test of
the same name.
