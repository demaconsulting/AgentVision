## Program

### Verification Approach

`Program` is verified with unit tests defined in `ProgramTests.cs`. Because `Program` directly
instantiates `Context` from real arguments and calls `Validation.Run` when needed, no mocking
is required. Tests pass controlled argument arrays and assert on captured console output and
exit codes.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures.
- Exit code 0 is returned for all valid flag combinations.
- Exit code 1 is returned when invalid arguments are supplied to `Program.Main`.
- `Program.Version` returns a non-empty, non-null string.
- The `help` command is answered before the options are parsed, and the usage information ends
  with the pointer to the help command.
- The `cameras` command is dispatched to the cameras command, the `snap` command to the snap command, and a run
  without a command prints the guidance.
- The usage text lists the `snap` command and each of its options.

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
`["--validate"]`; the output contains "Total Tests:" and exit code is 0, confirming the
self-validation suite is invoked and completes successfully. This scenario is tested by
`Program_Run_WithValidateFlag_RunsValidation`.

**Program_Run_NoArguments_DisplaysDefaultBehavior**: `Program.Run` is called with an empty
argument array; the output contains the tool name, the copyright notice, and the guidance that no
command was given, and exit code is 0. This scenario is tested by
`Program_Run_NoArguments_DisplaysDefaultBehavior`.

**Program_Run_CamerasCommand_ListsOrReportsNone**: `Program.Run` is called with a context from
`["cameras"]`, using the real camera source; the output contains the banner and either
`No cameras found.` or `Cameras found:` depending on the machine, and exit code is 0. This
scenario is tested by `Program_Run_CamerasCommand_ListsOrReportsNone`.

**Program_Run_SnapCommand_RunsSnap**: `Program.Run` is called with a context from
`["snap", "--camera", "99", "--output", "<tmp>.png"]`, using the real camera source, which is asked for its cameras
but never opens one; the output contains the banner, the error output contains `Error: Camera '99' was not found`,
exit code is 1, and no file exists. The result does not depend on the machine. This scenario is tested by
`Program_Run_SnapCommand_RunsSnap`.

**Program_Run_Help_ListsSnapAndOptions**: `Program.Run` is called with a context from `["--help"]`; the usage text
contains the `snap` command and the options `--camera`, `--output`, `--crop`, `--region`, `--cell`, `--max-size`,
`--scale`, `--grid`, `--grid-size`, `--capture-width`, `--capture-height`,
`--fps`, and
`--warmup` (and not the former `--width` and `--height`), and exit code is 0. This scenario is tested by
`Program_Run_Help_ListsSnapAndOptions`.

**Program_Run_Help_QuickStartComesFirstAndFitsOneScreen**: `Program.Run` is called with `["--help"]`; the word
`Quick start` appears before `Commands:` and `Options:`; the commands `cameras`, `start`, `open --camera <n>`, the
overview `snap` with `--max-size 640 --grid`, the detail `snap` with `--cell C3:D4`, `stop`, and the `snap` without a
daemon follow in that order; the text states that the first snap opens a camera in several seconds and that `open`
pre-warms it, that a name on several backends picks the first (DirectShow), that the default resolution gives full zoom
detail but slower overviews, `full resolution`, and `quote it`, names the topics `getting-started`, `snap-output`,
`daemon`, and `cameras` after the options, ends with the help footer, and has at most 50 lines after the three banner
lines. This scenario is tested by `Program_Run_Help_QuickStartComesFirstAndFitsOneScreen`.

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
is not an option; the captured console output contains the help topic index and no banner, and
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
