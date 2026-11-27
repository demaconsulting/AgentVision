### DaemonHostCommand

#### Verification Approach

`DaemonHostCommand` is verified with unit tests defined in `DaemonHostCommandTests.cs`. The host runs in the test
process, on its own thread, over a fake camera source, on a unique endpoint with a temporary state folder; the tests
start it, wait until it answers a ping (with a limit of thirty seconds and no assertion on how long it took), and stop
it by canceling its token or by a shutdown request. The failure to start is provoked by a directory in the place of the
lock file, so that the lock cannot be opened. The signal handlers, which only cancel the token, cannot be raised in the
process of a test; they are verified by the Linux-only integration test
(`AgentVisionTool_Daemon_SigtermOnLinux_StopsGracefully`, not linked to a requirement because it is skipped on Windows)
and by the manual checklist in the *AgentVisionTool* verification design. The silent running of the whole process is
verified with a real process by `AgentVisionTool_Daemon_HiddenDaemonArgument_RunsSilentlyAndEndsCleanly`.

#### Test Environment

N/A - standard test environment; no camera and no child process. The tests create and delete temporary folders and open
pipes (or sockets) with unique names.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The host answers clients until its token is canceled or a client asks for a shutdown, then returns 0 with the lock
  released.
- The log file records that the daemon starts, and why a second daemon ends.
- A second host of a live endpoint returns 0 and the first daemon still answers.
- A host that cannot start returns 1 with the reason, and writes it to the log instead of throwing.
- A log that has grown beyond a megabyte is started afresh, unless a live daemon owns it.

#### Test Scenarios

**DaemonHostCommand_Run_FakeCameras_ServesUntilCanceled**: The host answers a status request as this process with no
open camera; after cancellation it returns 0 without a failure and the lock is free. This scenario is tested by
`DaemonHostCommand_Run_FakeCameras_ServesUntilCanceled`.

**DaemonHostCommand_Run_ShutdownRequest_EndsWithExitCodeZeroAndLogs**: A shutdown request ends the host with 0, and the
log file says that the daemon started and stopped. This scenario is tested by
`DaemonHostCommand_Run_ShutdownRequest_EndsWithExitCodeZeroAndLogs`.

**DaemonHostCommand_Run_DaemonAlreadyRunning_EndsWithExitCodeZeroAndFirstStillAnswers**: With a running daemon, a second
host returns 0 without a failure, the first daemon answers a ping, and the log says that another daemon already runs.
This scenario is tested by `DaemonHostCommand_Run_DaemonAlreadyRunning_EndsWithExitCodeZeroAndFirstStillAnswers`.

**DaemonHostCommand_Run_LockFileCannotBeOpened_ReturnsOneAndLogsFailure**: A directory occupies the name of the lock
file; the host returns 1 with a failure text, and the log file contains the failure. This scenario is tested by
`DaemonHostCommand_Run_LockFileCannotBeOpened_ReturnsOneAndLogsFailure`.

**DaemonHostCommand_Run_LargeLog_IsStartedAfresh**: A log file of more than a megabyte is replaced when the host starts;
the old text is gone and the new run is logged. This scenario is tested by
`DaemonHostCommand_Run_LargeLog_IsStartedAfresh`.

**DaemonHostCommand_Run_LargeLogAndDaemonAlreadyRunning_LeavesLogAlone**: With a running daemon whose log is larger than
a megabyte, a second host returns 0 and does not delete the log; the old text remains and the log says that another
daemon already runs. This scenario is tested by `DaemonHostCommand_Run_LargeLogAndDaemonAlreadyRunning_LeavesLogAlone`.

**DaemonHostCommand_Run_NullEndpoint_ThrowsArgumentNullException**: A null endpoint is refused. This scenario is tested
by the test of the same name.
