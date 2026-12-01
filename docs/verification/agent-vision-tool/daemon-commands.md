## DaemonCommands

### Verification Approach

The `DaemonCommands` subsystem is verified by integration tests defined in `DaemonCommandsSubsystemTests.cs`. Each test
runs the real `StartCommand` and `DaemonControlCommands` with a real `Context`, against a real `DaemonServer` of the
AgentVisionCore library that runs in the test process over real pipes (a named pipe on Windows and a Unix domain socket
on Linux) with a hand-written camera source that opens fake devices; no camera hardware is involved. The process that
the `start` command would create is replaced by a spawner that starts that server in the test process. Every test builds
its own endpoint with a unique instance name and a temporary state folder, so tests never touch the daemon of a
developer or each other, and each stops its server in a `finally` path.

What a subsystem test in one process cannot show is verified at system level with real processes (see the
*AgentVisionTool* verification design): that the started process is detached and inherits nothing of its caller, that
the hidden argument runs the daemon silently, and that `stop` ends the process. The tests of the subsystem and of its
units do not assert timing budgets.

### Test Environment

N/A - standard test environment; no camera is required. The tests create and delete temporary folders, and open pipes
(or sockets) with unique names. The console is captured, so the tests belong to the `Sequential` collection.

### Acceptance Criteria

- All integration tests pass with zero failures, on Windows and on Linux.
- Start, status, open, close, and stop work together against one daemon and report what happened, each with exit code 0
  when it reaches its wanted state, and start and stop are safe to repeat; the camera is opened once and released at the
  end.
- A `start` that gets no answer within its ready timeout is an error with exit code 1.
- A request that fails is an error with exit code 1, and the daemon answers the next command; with `--silent` and
  `--log` the error is in the log file and not on the console.
- Without a daemon, `status`, `stop`, and `close --all` succeed, and `open` and `close --camera` fail, with the hint to
  start the daemon for `open`.

### Test Scenarios

**DaemonCommands_Lifecycle_StartOpenStatusCloseStop_WorkTogether**: With a spawner that starts the daemon in the test
process, `start` is run twice, then `status`, `open`, `status`, `close --all`, and `stop` twice. Every command exits 0;
the first `start` reports a start and the second an already running daemon, the first `status` shows no camera and the
second one, the camera was opened once and disposed once, and the lock is free at the end. This scenario is tested by
`DaemonCommands_Lifecycle_StartOpenStatusCloseStop_WorkTogether`.

**DaemonCommands_Errors_FailedRequests_ReportErrorsAndKeepDaemonRunning**: With a running daemon, `open` of a camera
that does not exist and `close` of a camera that is not open each give `Error: ...` on the error channel and exit code
1, and `status` still shows the running daemon. This scenario is tested by
`DaemonCommands_Errors_FailedRequests_ReportErrorsAndKeepDaemonRunning`.

**DaemonCommands_Start_NeverReady_ReportsErrorAndExitsOne**: With a spawner that starts a process that never serves the
endpoint and a ready timeout of half a second, `start` gives `Error: ...` that names the timeout on the error channel,
nothing on the output, and exit code 1, and `status` afterwards says that no daemon runs. This scenario is tested by
`DaemonCommands_Start_NeverReady_ReportsErrorAndExitsOne`.

**DaemonCommands_Errors_SilentWithLog_KeepsConsoleEmptyAndLogsErrorWithExitCodeOne**: With a running daemon, `open` of a
camera that does not exist under `--silent` and `--log` writes nothing to the console, writes the error to the log
file, and exits 1. This scenario is tested by
`DaemonCommands_Errors_SilentWithLog_KeepsConsoleEmptyAndLogsErrorWithExitCodeOne`.

**DaemonCommands_NoDaemon_Commands_ReportNotRunningConsistently**: With an endpoint that nobody serves, `status`,
`stop`, and `close --all` exit 0, and `open` and `close --camera` exit 1, `open` with the advice to run
`agentvision start`. This scenario is tested by `DaemonCommands_NoDaemon_Commands_ReportNotRunningConsistently`.

**Detached daemon and silent host**: The requirement `AgentVisionTool-DaemonCommands-Detached` is verified by the unit
requirements of `DaemonHostCommand` that it names as its children. That the started process is detached and inherits
nothing of its caller, and that the hidden argument runs the daemon silently, can only be shown with real processes:
that is verified at the system level by `AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt` and
`AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly`, described in the *AgentVisionTool*
verification design and linked to the requirement `AgentVisionTool-System-DaemonDetached`.
