## Program

### Verification Approach

`Program` is verified with unit tests defined in `ProgramTests.cs`. `Program` directly instantiates `Context` from real
arguments, so no mocking of the context is required. The cameras of the machine are never used: the tests that reach the
`cameras` or `snap` command or the self-validation call the overload of `Program.Run` that takes a camera source and
give it a fake source, and the tests that reach the daemon commands set the environment variable `AGENTVISION_INSTANCE`
to a unique value so that no daemon of the machine is reached. Tests pass controlled argument arrays and assert on
captured console output (standard output and standard error separately) and exit codes. The real cameras are covered
only by the opt-in hardware tests.

### Test Environment

N/A - standard test environment; no camera hardware.

### Acceptance Criteria

- All unit tests pass with zero failures, with or without a camera on the machine.
- Exit code 0 is returned for the version, help, validation, cameras, and no-command runs, and for the daemon commands
  that reach their wanted state (`status`, `stop`, and `close --all` without a daemon); exit code 1 is returned for
  `snap` of an unknown camera and for `open` without a daemon.
- Exit code 1 is returned when invalid arguments are supplied to `Program.Main`.
- `Program.Version` returns a non-empty, non-null string.
- The `help` command is answered before the options are parsed, and the usage information ends
  with the pointer to the help command.
- The `cameras` command is dispatched to the cameras command, the `snap` command to the snap command, and a run
  without a command prints the guidance.
- The usage text lists the `snap` command and each of its options, and states that `--output` is required without
  contradicting itself about it.

### Test Scenarios

**Program_Run_WithVersionFlag_DisplaysVersionOnly**: `Program.Run` is called with a context
created from `["--version"]`; the output contains the version string, "Copyright" does not
appear, the banner prefix does not appear, and exit code is 0, confirming version-only output
with no banner. This scenario is tested by `Program_Run_WithVersionFlag_DisplaysVersionOnly`.

**Program_Run_WithHelpFlag_DisplaysUsageInformation**: `Program.Run` is called with a context from `["--help"]`; the
output contains "Usage:", "Commands:", the `cameras` command, "Options:", "--version", "--help", and the `help [topic]`
usage line, ends with the pointer to the help command, and exit code is 0. This scenario is tested by
`Program_Run_WithHelpFlag_DisplaysUsageInformation`.

**Program_Run_WithValidateFlag_RunsValidation**: `Program.Run` is called with a context from
`["--validate"]` and a fake camera source without cameras; the output contains "Total Tests:" and exit code is 0,
confirming the self-validation suite is invoked and completes successfully. This scenario is tested by
`Program_Run_WithValidateFlag_RunsValidation`.

**Program_Run_NoArguments_DisplaysDefaultBehavior**: `Program.Run` is called with an empty
argument array; the output contains the tool name, the copyright notice, and the guidance that no
command was given, and exit code is 0. This scenario is tested by
`Program_Run_NoArguments_DisplaysDefaultBehavior`.

**Program_Run_CamerasAllBackends_ListsBackendEntries**: `Program.Run` is called with a context from `["cameras"]` and
from `["cameras", "--all-backends"]` over a fake source with the DirectShow, Media Foundation, and Video for Windows
entries of one device; the first output has `Cameras found: 1`, the second `Backend entries found: 3` with the legacy
entry, and both exit with code 0. This scenario is tested by `Program_Run_CamerasAllBackends_ListsBackendEntries`.

**Program_Run_CamerasCommand_ListsCamerasOfSource** and **Program_Run_CamerasCommandWithoutCameras_ReportsNone**:
`Program.Run` is called with a context from `["cameras"]` and a fake camera source with one camera, and with a fake
source without cameras; the output contains either `Cameras found: 1` with `Camera 0: Desk Camera` or
`No cameras found.`, and exit code is 0. Each scenario is tested by the test of the same name.

**Program_Run_CamerasCommand_PrintsNoBanner**: `Program.Run` is called with `["cameras"]` and a fake source with one
camera, and with a fake source without cameras; neither output contains the banner or "Copyright", and each starts with
the answer (`Cameras found: 1` or `No cameras found.`). This scenario is tested by
`Program_Run_CamerasCommand_PrintsNoBanner`.

**Program_Run_SnapCommand_PrintsNoBanner**: `Program.Run` is called with a fake source with one camera and
`["snap", "--camera", "99", "--output", "<tmp>.png"]`, under a unique daemon instance; neither channel contains the
banner or "Copyright", the standard error starts with `Error:`, exit code is 1, and no file exists. This scenario is
tested by `Program_Run_SnapCommand_PrintsNoBanner`.

**Program_Run_DaemonControlCommands_PrintNoBanner**: `Program.Run` is called with `["status"]`, `["stop"]`,
`["open", "--camera", "0"]`, and `["close", "--all"]`, each under a unique daemon instance that nobody serves; no
output of either channel contains the banner or "Copyright". The `start` command is not run here, because it would
start a daemon process; its output carries no banner for the same reason (the dispatch has no banner call), and the
process scenarios of the *AgentVisionTool* verification design cover the built tool. This scenario is tested by
`Program_Run_DaemonControlCommands_PrintNoBanner`.

**Program_Run_HelpValidateNoArguments_PrintBanner**: `Program.Run` is called with `["--help"]`, with `["--validate"]`
over a fake source without cameras, and with no arguments; each output starts with the line
`AgentVision Tool version <version>` followed by the copyright line, contains the banner exactly once, and exit code is
0. This scenario is tested by `Program_Run_HelpValidateNoArguments_PrintBanner`.

**Program_Run_SnapCommand_RunsSnap**: `Program.Run` is called with a fake camera source with one camera and a context
from `["snap", "--camera", "99", "--output", "<tmp>.png"]`, under a unique daemon instance; the standard output
contains no banner, the standard error contains `Error: Camera '99' was not found`, exit code is 1, no file exists, and
the fake source opened no device. This scenario is tested by `Program_Run_SnapCommand_RunsSnap`.

**Program_Run_Help_StatesThatOutputIsRequired**: `Program.Run` is called with `["--help"]`; the snap options heading
says `--output is required`, the usage text names `--output FILE`, and the text contains neither `(required)` nor
`no output option`. This scenario is tested by `Program_Run_Help_StatesThatOutputIsRequired`.

**Program_Run_Help_ListsSnapAndOptions**: `Program.Run` is called with a context from `["--help"]`; the usage text
contains the `snap` command and the options `--camera`, `--output`, `--crop`, `--region`, `--cell`, `--max-size`,
`--scale`, `--grid`, `--grid-size`, `--capture-width`, `--capture-height`,
`--fps`, and
`--warmup` (and not the former `--width` and `--height`), and exit code is 0. This scenario is tested by
`Program_Run_Help_ListsSnapAndOptions`.

**Program_Run_Help_QuickStartComesFirstAndFitsOneScreen**: `Program.Run` is called with `["--help"]`; the word
`Quick start` appears before `Commands:` and `Options:`; the commands `cameras`, `start`, the overview `snap` with
`--max-size 640 --grid`, the detail `snap` with `--cell C3:D4`, the `snap --camera all`, `stop`, and the `snap` without
a daemon follow in that order; the text states that a snap without the daemon takes several seconds, that `open`
pre-warms a camera, that several `--output` in one snap share one frame, that `--camera all` makes one labeled picture,
that `--output FILE` takes the options after it, the `--json` option, the capture height trade-off, and `quote it`,
names the topics `getting-started`, `snap-output`, `json-output`, and `daemon` after the options, ends with the help
footer, and has at most 50 lines after the three banner lines. This scenario is tested by
`Program_Run_Help_QuickStartComesFirstAndFitsOneScreen`.

**Program_Run_Help_LinesFitEightyColumns**: `Program.Run` is called with `["--help"]`; exit code is 0 and no line of the
output, banner included, is wider than 80 columns. This scenario is tested by `Program_Run_Help_LinesFitEightyColumns`.

**Program_Run_NoCommand_DisplaysGuidance**: `Program.Run` is called with an empty argument array;
the output names the usage text (`agentvision --help`) and the help topics (`agentvision help`),
contains no camera listing, and exit code is 0. This scenario is tested by
`Program_Run_NoCommand_DisplaysGuidance`.

**Program_Version_ReturnsNonEmptyString**: The `Program.Version` static property is read; the
returned string is non-empty and non-null, confirming the version is resolvable from the
assembly attributes. This scenario is tested by `Program_Version_ReturnsNonEmptyString`.

**Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode**: `Program.Main` is invoked with
`["--invalid-argument"]`; the exit code is 1, confirming that invalid arguments are caught and
handled without re-throwing. This scenario is tested by
`Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode`.

**Program_Run_WithShortVersionFlag_DisplaysVersion**: `Program.Run` is called with a context
from `["-v"]`; the output contains the version string and exit code is 0. This scenario is
tested by `Program_Run_WithShortVersionFlag_DisplaysVersion`.

**Program_Run_WithShortHelpFlag_DisplaysUsage**: `Program.Run` is called with a context from
`["-h"]`; the output contains "Usage:" and "Options:" and exit code is 0. This scenario is
tested by `Program_Run_WithShortHelpFlag_DisplaysUsage`.

**Program_Run_WithQuestionMarkFlag_DisplaysUsage**: `Program.Run` is called with a context from
`["-?"]`; the output contains "Usage:" and "Options:" and exit code is 0. This scenario is
tested by `Program_Run_WithQuestionMarkFlag_DisplaysUsage`.

**Program_Main_WithHelpVerb_PrintsHelpIndex**: `Program.Main` is invoked with `["help"]`, which
is not an option; the captured console output contains the `Help topics (agentvision help <topic>):` header, a row
(topic id, at least two spaces, description) for every root topic, and no banner, and
the exit code is 0, confirming the help command is answered before the options are parsed. This
scenario is tested by `Program_Main_WithHelpVerb_PrintsHelpIndex`.

**Program_Run_Help_ListsDaemonCommandsAndHidesDaemonArgument**: `Program.Run` is called with a context from
`["--help"]`; the usage text lists the `start`, `stop`, `status`, `open`, and `close` commands and `--all`, and does not
contain `--daemon`. This scenario is tested by `Program_Run_Help_ListsDaemonCommandsAndHidesDaemonArgument`.

**Program_Run_StatusCommand_WithoutDaemon_SaysNotRunning**,
**Program_Run_StopCommand_WithoutDaemon_SucceedsAndSaysNotRunning**,
**Program_Run_OpenCommand_WithoutDaemon_ReportsErrorWithStartHint**, and
**Program_Run_CloseCommand_AllWithoutDaemon_SucceedsAndSaysNoCameraIsOpen**: `Program.Run` is called with a context from
the command, with the environment variable `AGENTVISION_INSTANCE` set to a unique value so that no daemon of the machine
is reached; the answer of the command is printed (the status and stop say that no daemon runs and exit 0, `open` exits 1
with the hint to run `agentvision start`, and `close --all` exits 0), which shows that `Program` dispatched the command.
Each scenario is tested by the test of the same name.

**Hidden daemon argument**: The dispatch of `--daemon` would block the test process until the daemon stops, so it is
verified through a real process by `AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly`, described
in the *AgentVisionTool* verification design.

**Program_Main_JsonWithInvalidArguments_WritesErrorObjectOnStdout**: `Main` with `snap --json --camera 0` (no output)
writes one error object with the kind `invalidArguments` and the command `snap` on stdout, nothing on stderr, and
returns 1. This scenario is tested by the test of the same name.

**Program_IsExpectedError_ExpectedFailure_ReturnsTrue** and **Program_IsExpectedError_ProgrammingError_ReturnsFalse**:
`IsExpectedError` is called with an argument, operation, I/O (also a missing folder), access, format, invalid-data,
camera-not-found, and daemon exception, each of which is classified as expected, and with a null-reference and an
index exception, which are not. These scenarios are tested by the tests of the same names; they verify the
classification, while the scenarios below verify the report end to end.

**Program_Main_UnsupportedArgument_PrintsErrorWithoutParameterSuffix**: `Main` with `["--unknown"]` writes exactly
`Error: Unsupported argument '--unknown'` to stderr, with no `(Parameter 'args')` suffix, and returns 1. This scenario
is tested by the test of the same name.

**Program_Main_LogFolderIsFile_PrintsErrorAndReturnsOne** and
**Program_Main_LogInMissingFolder_CreatesFolderAndWritesLog**: `Main` with `--log` below an existing file writes one
`Error: Failed to open log file ...` line (no doubled prefix) and returns 1; `Main` with `--log` in a folder that does
not exist creates the folder, writes the log, and returns 0. These scenarios are tested by the tests of the same names.

**Program_Run_ValidateResultsFolderIsFile_ReportsErrorAndExitCodeOne** and
**Program_Run_SnapOutputFolderIsFile_ReportsErrorAndExitCodeOne**: `Run` with `--validate --results` below an existing
file, and with `snap` whose `--output` is below an existing file, reports one `Error:` line (no doubled prefix) and exit
code 1; the snap opens no camera. These scenarios are tested by the tests of the same names.
