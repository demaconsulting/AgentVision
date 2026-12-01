### DaemonControlCommands

#### Verification Approach

`DaemonControlCommands` is verified with unit tests defined in `DaemonControlCommandsTests.cs`. The commands talk
through the real `DaemonClient` and a real pipe (or socket) to a `DaemonServer` of the library that runs in the test
process over a hand-written camera source with two cameras, on a unique endpoint with a temporary state folder. The
source counts the devices that were opened and disposed and records the format that was opened, so the tests can show
what the daemon did. A scripted daemon (a test helper that holds the lock of an endpoint and answers every request by
script) gives a daemon of another protocol version. The console is captured with a real `Context`, so the tests assert
the printed text, the error channel, and the exit code, and the silent and log options.

#### Test Environment

N/A - standard test environment; no camera and no child process. The tests create and delete temporary folders and open
pipes (or sockets) with unique names. The console is captured, so the tests are in the `Sequential` collection.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `stop` ends the daemon, returns only when its lock is free, and releases the cameras; without a daemon it says so with
  exit code 0.
- `status` shows the daemon and each open camera with its format and statistics, or that none is open, or that no daemon
  runs (exit code 0).
- `open` opens a camera in the requested format and sends the requested warm-up, reports a camera that is already open
  without opening it again (and suggests a `close` command that can be copied and run), and fails with the hint to
  start the daemon when none runs.
- `close --camera` closes only that camera and fails when it is not open or no daemon runs; `close --all` closes every
  camera and succeeds when nothing is open or no daemon runs.
- A refused request is an `Error:` with exit code 1 and the daemon answers afterwards; a daemon of another protocol
  version is an error that names the commands to replace it.
- The silent option keeps the output off the console and the log option keeps it in the file.

#### Test Scenarios

**DaemonControlCommands_Stop_RunningDaemon_ClosesCamerasAndWaitsUntilGone** and
**DaemonControlCommands_Stop_NoDaemon_SaysNotRunningAndExitsZero**: With a daemon that holds an open camera, `stop`
prints `AgentVision daemon stopped.`, the lock is free when it returns, the server ended as stopped, and the device was
disposed; without a daemon it prints that the daemon is not running and exits 0. Each scenario is tested by the test of
the same name.

**DaemonControlCommands_Status_NoDaemon_SaysNotRunningAndExitsZero**,
**DaemonControlCommands_Status_NoDaemonNoInstance_ShowsDefaultInstance**,
**DaemonControlCommands_Status_Running_ShowsInstanceName**,
**DaemonControlCommands_Status_NoCamerasOpen_ShowsDaemonAndNoCameras**, and
**DaemonControlCommands_Status_TwoCamerasOpen_ShowsEachCamera**: The status without a daemon (two lines: the fact and
`  Instance:  <name>`), without a daemon and without an instance (the instance is `default`), with a running daemon (the
instance line follows the first line), with a daemon without
cameras (process, protocol, and start are shown), and with two open cameras (index, name, identifier, backend, format,
time open, frames, last frame, and state of each). Each scenario is tested by the test of the same name.

**DaemonControlCommands_Status_SilentWithLog_WritesNothingToConsoleAndLogsOutput**: With `--silent` and `--log`, the
console is empty and the log file holds the status. This scenario is tested by the test of the same name.

**DaemonControlCommands_Open_Camera_OpensItInDaemonAndReportsFormat**,
**DaemonControlCommands_Open_WithFormatOptions_DaemonOpensThatFormat**,
**DaemonControlCommands_Open_WarmupOption_IsForwardedInTheOpenRequest**, and
**DaemonControlCommands_Open_TwiceWithOtherFormat_ReportsAlreadyOpenAndKeepsFormat**: Opening camera 0 reports
`Opened camera 0: Desk Camera (64x48 JPEG 30 fps)` and opens one device; the capture size and rate reach the daemon,
which opens the small format; the warm-up reaches the daemon in the open request (a scripted daemon records the request
line, which carries `"warmupMs":250` for `--warmup 250` and the library default of 1000 without it), so the effect of
the warm-up is not observed here, only that it is sent; opening a camera again with another size reports that it is
already open, in the old format, with the note that the capture options apply only when a camera is opened and the
`close` command that lets the user open it again, and opens no second device. Each scenario is tested by the test of the
same name. **DaemonControlCommands_Open_TwiceByNameWithSpace_SuggestsQuotedCloseCommand** opens the camera by the name
`Desk Camera` and again with a capture option; the suggested command is `agentvision close --camera "Desk Camera"`, with
the name quoted. **DaemonControlCommands_Open_ContextWithoutCamera_ThrowsInvalidOperationException** checks the context
without the camera.

**DaemonControlCommands_Open_OpenFailure_HintNamesCaptureOptionsOnlyWithoutThem**: A daemon whose cameras cannot be
opened answers `open --camera 0` with an error that ends with the hint about `--capture-width 1280 --capture-height 720`
and the USB hub, and `open --camera 0 --capture-width 32` with an error without it; both exit 1. This scenario is tested
by the test of the same name.

**DaemonControlCommands_Open_NoDaemon_ReportsErrorWithStartHintAndExitsOne**,
**DaemonControlCommands_Open_UnknownCamera_ReportsErrorAndDaemonSurvives**, and
**DaemonControlCommands_Status_DaemonOfOtherVersion_ReportsErrorWithRemedy**: Opening without a daemon names
`agentvision start`; opening a camera that does not exist names the camera, opens nothing, and `status` still shows the
daemon; a daemon of another version gives an error that names `agentvision stop`, and its lock is still held after the
command, so the command did not disturb it. A daemon that does not answer is reported by the client of the library as
the same kind of error and is covered by the library's tests of the client, because its time limits are the client's.
Each scenario is tested by the test of
the same name. **DaemonControlCommands_Commands_NullArguments_ThrowsArgumentNullException** checks the null arguments of
the four commands.

**DaemonControlCommands_Close_OneCamera_ClosesOnlyThatCamera**,
**DaemonControlCommands_Close_CameraNotOpen_ReportsErrorAndExitsOne**,
**DaemonControlCommands_Close_CameraNoDaemon_ReportsErrorAndExitsOne**, and
**DaemonControlCommands_Close_ContextWithoutCameraOrAll_ThrowsInvalidOperationException**: Closing camera 1 by its name
leaves camera 0 open; closing a camera that is not open, or with no daemon, is an error with exit code 1; a context with
neither option is refused. Each scenario is tested by the test of the same name.

**DaemonControlCommands_Close_All_ClosesEveryCameraAndRepeatSucceeds** and
**DaemonControlCommands_Close_AllNoDaemon_SaysSoAndExitsZero**: `close --all` closes both cameras, a second run says
that no camera was open, and without a daemon it says that no camera is open; all exit 0. Each scenario is tested by the
test of the same name.

**DaemonControlCommands_Run_JsonWithoutDaemon_ReportsNotRunning** and
**DaemonControlCommands_Run_JsonOpenAndClose_ReportTheCamera**: With `--json`, `status`, `close --all`, and `stop`
without a daemon are objects that say it is not running, and `open`, `status`, and `close` over a daemon name the
camera. Each scenario is tested by the test of the same name.
