# AgentVisionTool

## Verification Approach

System-level verification uses integration tests in `IntegrationTests.cs` of two kinds, which this document names for
each scenario:

- **Process scenarios** invoke the built tool as a real child process (`dotnet <dll>`) through the `Runner` helper. They
  exercise argument parsing, dispatch, execution, and output through the executable, and validate the exit code and the
  output. `Runner.RunSeparate` captures standard output and standard error separately, so the scenarios whose
  requirements name a channel (errors on standard error, nothing on either channel under `--silent`) assert each
  channel on its own; `Runner.Run` merges the two and is used only where the channel does not matter.
- **In-process scenarios** (the capture-format conflict, the dark picture, glance-then-focus, and the one entry for each
  physical camera, which runs `Program.Run` over fake backend entries) call
  `SnapCommand.Run` in the test process, against a real `DaemonServer` of the library over a fake camera source, through
  the real client and pipe, with the console of the test captured separately for standard output and standard error.
  They are not black-box tests of the executable: they exist because the build machines have no camera, and they
  exercise the tool command, the library client, and the daemon together.

No scenario takes a real picture with the built executable: that needs a camera, which the build machines do not have.
What the system tests cover of the camera commands is therefore the argument checking, the error paths (an unknown
camera, a refused request, no daemon), and the in-process scenarios above. The success paths of `snap`, `open`, and
`close` and the per-camera fields of `status` are evidenced by the unit and subsystem tests with fake cameras, by the
library tests, by the opt-in hardware smoke test, and by the manual hardware checklist below. A process-level test of
the executable against a virtual camera is planned and is not part of this verification yet.

The help examples are verified with the example runner of HelpCards. It saves the source examples of each help card to a
fresh scratch folder and calls a delegate for each command example; the delegate runs the built tool in that folder with
`Runner.RunWithEnvironment`, with an `AGENTVISION_INSTANCE` of its own so that no example reaches a real daemon, and the
runner compares the exit code and the output with the `exit` and `expect` values of the example.

The daemon scenarios start real daemon processes with the built tool, through `dotnet <dll>`, in the scope that is
described in *Daemon Tests Isolation* below. They need no camera: the cameras of the machine are never opened, because
the tests only ask for a camera that no machine has (index 99). The paths that need a camera are evidenced by the unit
and subsystem tests with fake cameras and by the opt-in hardware smoke test.

## Test Environment

Integration tests run on .NET 10.0 and .NET 11.0 on Windows and Linux.
All scenarios are expected to produce identical results on all supported runtime and platform
combinations. Temporary files and directories are created and cleaned up within each test.

## Acceptance Criteria

- All integration tests pass with zero failures across all supported runtimes and platforms.
- Exit code 0 is returned for each scenario that is documented to succeed (version, help, validation, the `cameras`
  command, a `start`, `stop`, `status`, or `close --all` that reaches its wanted state, and a `snap` that saves its
  picture in the in-process scenarios).
- Exit code non-zero is returned for all invalid argument combinations.
- Results files are created at the specified paths when `--results` is used with `--validate`.
- Silent mode (`--silent`) produces empty standard output and empty standard error.
- The `cameras` command lists one camera for each physical device that several backends report, and `--all-backends` is
  accepted and lists the backend entries.
- Errors are written to standard error and not to standard output.
- The `help` command lists the topics with exit code 0, and exits with code 2 for an unknown
  topic.
- The `cameras` command exits with code 0 and reports the cameras or that none were found.
- The `snap` command exits with a non-zero code and a clear message for an unknown camera, a missing option, and an
  invalid value, on a machine with or without cameras, and refuses the former `--width` and `--height` options.
- A `snap` that names another capture format than the one a hot camera streams in saves the picture, writes a warning to
  the error channel only, and exits 0.
- Every command example in the help cards gives the exit code and output that its card states.
- `start` returns when a daemon answers, also when its caller reads the output to the end; a second `start` and two at
  once leave one daemon; `stop` ends the daemon and returns when it is gone; a killed daemon is replaced by the next
  `start`.
- `stop`, `status`, and `close --all` succeed when no daemon runs; `open` and `close --camera` exit 1 then.
- A request that the daemon refuses is an error with exit code 1, and the daemon keeps running.
- A wrong combination of daemon commands and options exits 1 with a message, and the hidden daemon argument is not in
  the usage text.

## Test Scenarios

**AgentVisionTool_VersionFlag_Provided_OutputsVersion**: The `--version` flag is passed as
the sole argument; the tool outputs the version string and exits with code 0. This scenario is
tested by `AgentVisionTool_VersionFlag_Provided_OutputsVersion`.

**AgentVisionTool_HelpFlag_Provided_OutputsUsageInformation**: The `--help` flag is passed
as the sole argument; the combined output contains "Usage" and "Options" and the tool exits
with code 0. This scenario is tested by
`AgentVisionTool_HelpFlag_Provided_OutputsUsageInformation`.

**AgentVisionTool_HelpFlag_Provided_ShowsQuickStartFirst**: The `--help` flag is passed as the sole argument; the
output holds `Quick start` before `Commands:`, with the overview command (`--output overview.png --max-size 640 --grid`)
and the detail command (`--output detail.png --cell C3:D4`), and the tool exits with code 0. This scenario is tested by
`AgentVisionTool_HelpFlag_Provided_ShowsQuickStartFirst`.

**AgentVisionTool_ValidateFlag_Provided_RunsValidation**: The `--validate` flag is passed as
the sole argument; the combined output contains "Total Tests:" and the tool exits with code 0,
confirming the self-validation suite runs and completes successfully. This scenario is tested by
`AgentVisionTool_ValidateFlag_Provided_RunsValidation`.

**AgentVisionTool_ValidateWithTrxResults_Requested_GeneratesTrxFile**: The `--validate` flag
is combined with `--results <path>.trx`; a TRX file containing a `<TestRun` XML element is
created at the specified path and the tool exits with code 0. This scenario is tested by
`AgentVisionTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**AgentVisionTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile**: The `--validate` flag
is combined with `--results <path>.xml`; a JUnit XML file containing a `<testsuites` XML element
is created at the specified path and the tool exits with code 0. This scenario is tested by
`AgentVisionTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.

**AgentVisionTool_SilentFlag_Provided_SuppressesOutput**: The `--version` and `--silent`
flags are passed together; standard output and standard error are each empty or whitespace-only while the tool exits
with code 0, confirming silent mode suppresses all console output. This scenario is tested by
`AgentVisionTool_SilentFlag_Provided_SuppressesOutput`.

**AgentVisionTool_LogFlag_Provided_WritesOutputToFile**: The `--log <path>` flag is passed
pointing to a temporary file; the tool exits with code 0 and the log file is created containing
output that also appears in the combined console output. This scenario is tested by
`AgentVisionTool_LogFlag_Provided_WritesOutputToFile`.

**AgentVisionTool_UnknownArgument_Provided_ReturnsError**: An unrecognized argument
(`--unknown`) is passed; the tool exits with a non-zero code and standard error contains
an error message identifying the unknown argument, without a `(Parameter` suffix, while standard output holds no error.
This scenario is tested by
`AgentVisionTool_UnknownArgument_Provided_ReturnsError`.

**AgentVisionTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel**: The `--validate`
flag is combined with `--depth 3`; the combined output contains `###` (heading at depth 3) and
the tool exits with code 0. This scenario is tested by
`AgentVisionTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel`.

**AgentVisionTool_NoArguments_Invoked_DisplaysBanner**: The tool is invoked with no
arguments; the combined output contains the tool name, the copyright notice, and the guidance
that no command was given, and the exit code is 0. This scenario is tested by
`AgentVisionTool_NoArguments_Invoked_DisplaysBanner`.

**AgentVisionTool_Banner_CommandsPrintNoBanner**: The `cameras` command, and the `status` command under a unique
`AGENTVISION_INSTANCE` that nobody serves, are each run as a process; the tool exits with code 0, prints an answer, and
neither standard output nor standard error contains `AgentVision Tool version` or `Copyright`. The scenario gives the
same result on machines with and without cameras. This scenario is tested by
`AgentVisionTool_Banner_CommandsPrintNoBanner`.

**AgentVisionTool_Banner_HelpValidateAndNoArguments_PrintBanner**: The tool is run as a process with `--help`, with
`--validate`, and with no arguments; each run exits with code 0, starts its output with
`AgentVision Tool version`, and contains the copyright line. This scenario is tested by
`AgentVisionTool_Banner_HelpValidateAndNoArguments_PrintBanner`.

**AgentVisionTool_Cameras_CamerasCommand_ExitsSuccessfully**: The `cameras` command is passed
as the sole argument; the combined output contains either `No cameras found.` or
`Cameras found:`, and the tool exits with code 0. The scenario passes on a machine with cameras
and on a machine without any, because the result depends on the machine and finding no camera
is not an error. This scenario is tested by
`AgentVisionTool_Cameras_CamerasCommand_ExitsSuccessfully`.

**AgentVisionTool_Cameras_FakeBackendEntries_ListsOneCameraPerPhysicalDevice**: `Program.Run` is called in process with
the `cameras` command over fake entries of two physical cameras of one model, each reported by DirectShow and Media
Foundation, and a Video for Windows entry; the output has `Cameras found: 2`, `Camera 0` and `Camera 1`, the line
`MediaFoundation (preferred), DirectShow` for each, and no legacy entry, and the exit code is 0. This scenario is tested
by `AgentVisionTool_Cameras_FakeBackendEntries_ListsOneCameraPerPhysicalDevice`.

**AgentVisionTool_Cameras_AllBackendsFlag_ExitsSuccessfully**: The built tool is run with `cameras --all-backends`; the
combined output contains either `No backend entries found.` or `Backend entries found:`, and the tool exits with code 0
on a machine with or without cameras. This scenario is tested by
`AgentVisionTool_Cameras_AllBackendsFlag_ExitsSuccessfully`.

**AgentVisionTool_Snap_UnknownCamera_ReportsErrorAndExitsNonZero**: The `snap` command is passed with `--camera 99`
and an output file in the temporary folder; no machine has 99 cameras, so no camera is opened. Standard error
contains `Error: Camera '99' was not found`, standard output holds no error, the tool exits with a non-zero code, and
no file is written. The
scenario gives the same result on machines with and without cameras. This scenario is tested by
`AgentVisionTool_Snap_UnknownCamera_ReportsErrorAndExitsNonZero`.

**AgentVisionTool_Snap_InvalidCrop_ReportsErrorAndExitsNonZero**: The `snap` command is passed with `--crop 10,20`;
the tool exits with a non-zero code and the output says that `--crop` requires four integers. This scenario is tested
by `AgentVisionTool_Snap_InvalidCrop_ReportsErrorAndExitsNonZero`.

**AgentVisionTool_Snap_CropSingleNumber_HintsToQuoteTheValue**: The `snap` command is passed with `--crop 100`, which is
what an unquoted PowerShell comma list delivers; the tool exits with a non-zero code and the output says that `--crop`
requires four integers and starts the hint with `Quote the value`. This scenario is tested by
`AgentVisionTool_Snap_CropSingleNumber_HintsToQuoteTheValue`.

**AgentVisionTool_Snap_InvalidOutputOptions_ReportErrorAndExitNonZero**: The `snap` command is passed with camera 99 and
each of eleven invalid output options (`--crop` with `--region`, `--crop` with `--cell`, `--region` with `--cell`,
`--max-size` with `--scale`, a `--grid-size` without a grid or a cell, a region of 0,0,2,1, a cell `3C`, a maximum size
of 0, a factor of 1.5, a grid size of 0x6, and cell `I9`); each time the tool exits with a non-zero code, the output
names the options or the value, and the error is not the unknown camera (nothing was looked up). This scenario is tested
by `AgentVisionTool_Snap_InvalidOutputOptions_ReportErrorAndExitNonZero`.

**AgentVisionTool_Snap_MissingOutput_ReportsErrorAndExitsNonZero**: The `snap` command is passed with `--camera 0`
and no `--output`; the tool exits with a non-zero code and standard error says that `--output` is required. This
scenario is tested by `AgentVisionTool_Snap_MissingOutput_ReportsErrorAndExitsNonZero`.

**AgentVisionTool_Snap_RemovedWidthAndHeightOptions_ReportUnsupportedArgumentAndExitNonZero**: The `snap` command is
passed with `--width 640` and with `--height 640` (the capture options of the previous release); each time the tool
exits with a non-zero code and the output says `Unsupported argument` and names the option. This scenario is tested by
`AgentVisionTool_Snap_RemovedWidthAndHeightOptions_ReportUnsupportedArgumentAndExitNonZero`.

**AgentVisionTool_Snap_CaptureOptions_AreAcceptedBeforeCameraLookup**: The `snap` command is passed with `--camera 99`
and `--capture-width 640 --capture-height 480 --fps 30`; the options are accepted, and the only error is the unknown
camera. This scenario is tested by `AgentVisionTool_Snap_CaptureOptions_AreAcceptedBeforeCameraLookup`.

**AgentVisionTool_Snap_CaptureFormatConflict_WarnsOnStderrAndExitsZero** (in-process scenario): A daemon of the library
runs in the test process over a fake camera with a large and a small format, because the build machines have no camera.
A first snap opens the camera in the large format; a second snap of the same camera with `--capture-width 32` exits 0,
writes the `Saved` line to standard output and the picture to the file, and writes a warning that starts with
`Warning: ` and names `agentvision close --camera 0` to the error channel only; the daemon's source opened one device.
This scenario is tested by `AgentVisionTool_Snap_CaptureFormatConflict_WarnsOnStderrAndExitsZero`.

**AgentVisionTool_Snap_DarkPicture_WarnsOnStderrAndExitsZero** (in-process scenario): A daemon of the library runs in
the test process over a fake camera that sees almost nothing. A snap through the daemon and a snap in this process each
exit 0, write the `Saved` line to standard output only, write a warning that starts with
`Warning: The saved picture is very dark` and mentions the lighting to the error channel only, and save the picture.
This scenario is tested by `AgentVisionTool_Snap_DarkPicture_WarnsOnStderrAndExitsZero`.

**AgentVisionTool_Snap_GlanceThenFocus_PrintsFrameAndRegionAndCropReproducesFocus** (in-process scenario): A daemon of
the library runs in the test process over a fake camera that delivers 64x48 pictures. A snap with `--max-size 32 --grid`
prints `(32x24)`, `frame 64x48`, and `region 0,0,64,48`; a snap with `--cell C3:D4 --max-size 800` prints `(16x16)` and
`region 16,16,16,16`; a snap with `--crop 16,16,16,16` prints the same region and writes the same bytes as the cells;
the daemon's source opened one device. This scenario is tested by
`AgentVisionTool_Snap_GlanceThenFocus_PrintsFrameAndRegionAndCropReproducesFocus`.

**Success path of the `snap` command (limit of camera-less tests)**: Saving a picture needs a camera, which the build
machines do not have, so no process-level test takes a real picture; the in-process scenarios above take pictures from
a fake camera. The success path with a real camera is evidenced by the unit tests
of `SnapCommand` and `Context` with a fake camera source, by the capture pipeline scenario of the library
(`AgentVisionCore_Snap_FakeCamera_SavesCroppedPng`), and by the manual hardware checklist in the *SnapCommand*
verification design.

**AgentVisionTool_ResultAlias_LegacyFlag_WritesResultsFile**: The `--validate` flag is
combined with `--result <path>.trx` (the legacy alias); a TRX file is created at the specified
path and the tool exits with code 0. This scenario is tested by
`AgentVisionTool_ResultAlias_LegacyFlag_WritesResultsFile`.

**AgentVisionTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero**: The `--validate`
flag is combined with `--results <path>.bad` (unsupported extension); the tool exits with a
non-zero code and no file is created at the specified path. This scenario is tested by
`AgentVisionTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero`.

**AgentVisionTool_ValidateWithUnwritableResultsPath_WriteFails_ReturnsNonZero**: The `--validate` flag is combined with
`--results <path>.trx` below an existing file, so that its folder cannot be created; the tool exits with a non-zero
code, says once that the results file could not be written, and leaves the file as it is. This scenario is tested by
`AgentVisionTool_ValidateWithUnwritableResultsPath_WriteFails_ReturnsNonZero`.

**AgentVisionTool_ValidateWithResultsInMissingFolder_CreatesFolderAndFile**: The `--validate` flag is combined with
`--results <path>.trx` in a folder that does not exist; the tool creates the folder, writes the file, and exits with
code 0. This scenario is tested by the test of the same name.

**AgentVisionTool_LogFlag_MissingFolder_CreatesFolderAndLog** and
**AgentVisionTool_LogFlag_FolderCannotBeCreated_ReportsError**: The `--log` flag names a file in a folder that does not
exist, which is created and receives the log (exit code 0), or a file below an existing file, which gives one
`Error: Failed to open log file` line without a parameter suffix and exit code 1. These scenarios are tested by the
tests of the same names.

**AgentVisionTool_HelpTopics_HelpVerb_ListsTopics**: The `help` command is passed as the
sole argument; the combined output has the `Help topics (agentvision help <topic>):` header and, below it, a row
(the topic id, then at least two spaces and its description) for every root topic; it contains no banner, and
the tool exits with code 0. This scenario is tested by
`AgentVisionTool_HelpTopics_HelpVerb_ListsTopics`.

**AgentVisionTool_HelpTopics_UnknownTopic_ReturnsUsageError**: The arguments
`help no-such-topic` name a topic that does not exist; the tool exits with code 2 and the
combined output names the topic. This scenario is tested by
`AgentVisionTool_HelpTopics_UnknownTopic_ReturnsUsageError`.

**AgentVisionTool_HelpExamples_AllCommandExamples_GiveStatedResults**: The catalog that the
tool ships is built, and every command example of every card is run against the built tool in a
scratch folder; each run gives the exit code and output fragment that its card states, and at
least one command example exists. This scenario is tested by
`AgentVisionTool_HelpExamples_AllCommandExamples_GiveStatedResults`.

**AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt**: In a scope of its own (a unique
`AGENTVISION_INSTANCE`), the tool is run as a child process with `start`; the runner reads the output to its end, so a
daemon that inherited the output handles would make the run wait for it, and the run returns with exit code 0 and
`AgentVision daemon started (process N).`. The process N runs. A second `start` reports the same process as already
running, `status` shows the daemon with the same process, the instance name, and no open camera, `stop` ends it and N
ends, the lock is
free, and a second `stop` says that no daemon runs with exit code 0. This scenario is tested by
`AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt`.

**AgentVisionTool_Daemon_StartTwiceAtOnce_BothSucceedWithOneDaemon**: Two `start` commands run in parallel; both exit 0,
and the process that each names is the one that `status` shows. This scenario is tested by
`AgentVisionTool_Daemon_StartTwiceAtOnce_BothSucceedWithOneDaemon`.

**AgentVisionTool_Daemon_KilledDaemon_StartReplacesIt**: The daemon process is killed; `status` says that no daemon
runs, and `start` starts a new process. This scenario is tested by
`AgentVisionTool_Daemon_KilledDaemon_StartReplacesIt`.

**AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly**: The tool is run directly with `--daemon`,
with its output captured; once `status` shows the daemon, `stop` ends it, the process ends with exit code 0, and nothing
was printed to either output. This scenario is tested by
`AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly`.

**AgentVisionTool_Daemon_StopWithoutDaemon_ExitsZeroAndSaysNotRunning**: `stop` and `status` run with an instance that
nobody serves; both exit 0 and say that the daemon is not running. This scenario is tested by
`AgentVisionTool_Daemon_StopWithoutDaemon_ExitsZeroAndSaysNotRunning`.

**AgentVisionTool_Daemon_OpenAndCloseWithoutDaemon_FailOrSucceedAsDocumented**: Without a daemon, `open` exits 1 and
names `agentvision start`, `close --camera` exits 1, and `close --all` exits 0. This scenario is tested by
`AgentVisionTool_Daemon_OpenAndCloseWithoutDaemon_FailOrSucceedAsDocumented`.

**AgentVisionTool_Daemon_RefusedRequests_ReportErrorsAndDaemonSurvives**: With a running daemon, `snap`, `open`, and
`close` of camera 99 each exit 1 with an error that names the camera (and `snap` writes no file), `close --all` exits 0
and says that no camera was open, and `status` still shows the daemon. This scenario is tested by
`AgentVisionTool_Daemon_RefusedRequests_ReportErrorsAndDaemonSurvives`.

**AgentVisionTool_Daemon_InvalidOptions_ReportErrorAndExitNonZero**: Options that a command does not accept, a command
without a required option, `close` with both options, and two commands each exit 1 with the documented message, and the
usage text lists the daemon commands and not the hidden daemon argument. This scenario is tested by
`AgentVisionTool_Daemon_InvalidOptions_ReportErrorAndExitNonZero`.

**AgentVisionTool_Daemon_SigtermOnLinux_StopsGracefully**: On Linux, SIGTERM is sent to the daemon; it ends and releases
its lock. The test is skipped on Windows, which has no such signal, and is not linked to a requirement, because a
skipped test cannot be evidence; the signal handling is part of the manual checklist below.

### Daemon Tests Isolation

Every test that starts a daemon builds a scope with a unique instance name (`t` and eight hexadecimal characters) and
gives it to the child processes through `AGENTVISION_INSTANCE`, so a test never touches the daemon of a developer and
tests never collide. The scope stops its daemon with `stop` at the end of the test, kills what is left by its process id
(only while the lock of the instance is held, so a recycled process id is never killed), and deletes the lock and log
files of the instance. The help examples run with a unique instance too. A running daemon locks the files in the build
output, so tests must not leave one.

### Manual Hardware Checklist

The automated tests use no camera. On a machine with a camera, before a release that changes the daemon commands, a
person runs `build.ps1 -Project DemaConsulting.AgentVision.Tool.Tests -Hardware` (the daemon hardware smoke test of
`Hardware/DaemonToolHardwareSmokeTests.cs`, which is not linked to any requirement) and checks by hand, with the
installed tool (`dotnet tool install`) and with `dotnet <dll>`:

1. `agentvision start` returns at once even when its output is captured, and prints the process; `snap` twice shows the
   second picture much faster than the first.
2. `agentvision status` shows the camera, the format, a growing frame count, and a small last-frame age;
   `close --camera` and `open --camera` work, and `stop` ends the process, the lock, and the pipe.
3. Killing the daemon with the operating system and then running `start` gives a new daemon.
4. On Linux, SIGTERM and closing the terminal that started the daemon: SIGTERM ends the daemon, closing the terminal
   does not.
5. The Integrated Webcam can show a "camera off" placeholder picture after about a second of streaming, and camera 4
   (the VideoForWindows entry named `Default`) cannot be opened; both are documented in the help cards.
6. The capture format is an open-time decision: `agentvision snap --camera 1 --output a.png` through the daemon opens
   the camera at its highest resolution that offers 15 frames per second or more (see the printed size); a later
   `agentvision snap --camera 1 --output b.png --capture-width 640 --capture-height 480` saves a picture of the open
   size, writes the warning to standard error, and exits 0; after `close --camera 1` and
   `open --camera 1 --capture-width 640 --capture-height 480` the next snap is 640x480. Opening two cameras with the
   default format on one hub may fail for the second one; the error then hints at the smaller capture format, and the
   smaller format opens both.

**AgentVisionTool_Snap_SeveralOutputsAndAllCameras_ThroughTheProgram**: Over two fake cameras, `snap` with two outputs
prints two lines and writes both files, and `snap --camera all` prints one line that names both cameras.
**AgentVisionTool_SeveralOutputs_MisplacedAndCombinedOptions_AreRefused**: Run as a process, a cell before the first
`--output`, and a cell with `--camera all`, exit 1 with the reason on stderr.
**AgentVisionTool_Json_CommandsAndErrors_WriteOneObjectOnStdout**: Run as a process, `cameras --json` and
`status --json` write one object each with `ok` true and the command, and `snap --json` without an output writes an
error object of the kind `invalidArguments` on stdout; stderr is empty and the exit code is 0 or 1 as in text mode.
Each scenario is tested by the test of the same name.
