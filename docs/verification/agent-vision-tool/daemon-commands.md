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
- Start, status, open, close, and stop work together against one daemon and report what happened with exit code 0, and
  start and stop are safe to repeat; the camera is opened once and released at the end.
- A request that fails is an error with exit code 1, and the daemon answers the next command.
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

**DaemonCommands_NoDaemon_Commands_ReportNotRunningConsistently**: With an endpoint that nobody serves, `status`,
`stop`, and `close --all` exit 0, and `open` and `close --camera` exit 1, `open` with the advice to run
`agentvision start`. This scenario is tested by `DaemonCommands_NoDaemon_Commands_ReportNotRunningConsistently`.

**Detached daemon and silent host**: Verified with real processes by
`AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt` and
`AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly`, which are described in the *AgentVisionTool*
verification design and are linked to the requirement `AgentVisionTool-DaemonCommands-Detached`.
