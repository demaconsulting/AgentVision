### StartCommand

#### Verification Approach

`StartCommand` is verified with unit tests defined in `StartCommandTests.cs`. The process that the command creates is
replaced by a spawner: a function that starts a `DaemonServer` of the library in the test process over a fake camera
source, on a unique endpoint with a temporary state folder, or that returns a handle that has ended or never answers.
The readiness wait runs with short limits, so that the failure tests finish quickly; the tests assert the messages and
exit codes, never how long the command waited. A scripted daemon (a test helper that holds the lock of an endpoint and
answers every request by script) gives a daemon of another protocol version. The working out of what to run and the
quoting of the arguments are pure functions and are tested directly with the paths of an installed tool, of the dotnet
host on Windows and Linux, and with spaces and quotes.

The real detached start, which depends on the operating system, is not testable in the process of the test: it is
verified with real processes by the integration tests of the system, which run the built tool with an output reader that
waits for the end of the output (a daemon that inherited the output handle would hang the reader).

#### Test Environment

N/A - standard test environment; no camera and no child process. The tests create and delete temporary folders and open
pipes (or sockets) with unique names. The console is captured, so the tests are in the `Sequential` collection.

#### Test Dependencies

The tests depend on more than the production dependencies of the unit (see the design): the spawner they pass starts a
real `DaemonServer` of the AgentVisionCore library in the test process (through the test helper `TestDaemon`) over a
`FakeCameraSource`, so that the command's `Ping` is answered by a genuine daemon of the library over a real pipe (or
socket). This is deliberate: the unit's contract is defined by the library's client and server, and a fake of them would
only restate the protocol. The dependency is on the library's public server, client, and endpoint, never on a camera.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A missing daemon is started once and reported with the process that answers; a running daemon is reported and no
  process is started; a lock file that nobody holds does not stop a start.
- A process that ends early, a daemon that never answers, a process that cannot be started, and a daemon of another
  protocol version are each an `Error:` with exit code 1; the first two show the last five lines of the log that are not
  blank.
- The launch of an installed tool is the tool with the daemon argument, the launch under `dotnet` names the assembly,
  and an unknown program is refused; arguments with spaces, quotes, and trailing backslashes are quoted as the runtime
  parses them.
- A real start returns while its caller reads the output to the end, and starting twice at once leaves one daemon;
  this is a system-level property (see below), not an acceptance criterion of this unit.

#### Test Scenarios

**StartCommand_Run_NoDaemon_SpawnsAndReportsStarted**: The spawner starts the in-process daemon; one process was started
and the output is `AgentVision daemon started (process N).` with the id of the process that answers. This scenario is
tested by `StartCommand_Run_NoDaemon_SpawnsAndReportsStarted`.

**StartCommand_Run_DaemonRunning_DoesNotSpawnAndReportsAlreadyRunning**: With a running daemon and a spawner that fails
the test when called, the output says that the daemon is already running. This scenario is tested by
`StartCommand_Run_DaemonRunning_DoesNotSpawnAndReportsAlreadyRunning`.

**StartCommand_Run_StaleLockFile_StartsDaemon**: A lock file that no process holds exists; the daemon is started anyway.
This scenario is tested by `StartCommand_Run_StaleLockFile_StartsDaemon`.

**StartCommand_Run_LockHeldOnlyByPassingProbe_StartsDaemonWhenLockIsFree**: The lock file is held for a moment by
something that is not a daemon, as a liveness probe of another client holds it. The first probe of the command sees the
lock held and starts no process; once the holder lets go and no daemon answers, the command starts the process and
reports it. This scenario is tested by `StartCommand_Run_LockHeldOnlyByPassingProbe_StartsDaemonWhenLockIsFree`.

**StartCommand_Run_ProcessEndsEarly_ReportsExitCodeAndLog**, **StartCommand_Run_NeverReady_ReportsTimeout**,
**StartCommand_Run_NeverReady_ShowsOnlyLastFiveNonBlankLogLines**,
**StartCommand_Run_SpawnerFails_ReportsErrorAndExitCodeOne**, and
**StartCommand_Run_DaemonOfOtherVersion_ReportsErrorWithRemedy**: A process that ended with exit code 3 (the error names
the code, after the exit grace, and shows the log), a process that never serves (the error names the ready timeout), a
log of eight lines with blank lines between them (only the last five lines that are not blank are shown, in order), a
spawner that throws (the error says that the daemon could not be started), and a daemon that answers as version 1, the
protocol of the previous release (the error names both versions
and `agentvision stop` and `agentvision start`); each exits 1. The scenarios run with short limits (a ready timeout of
one second, an exit grace of 150 milliseconds), so the default limits of 30 seconds and 3 seconds are not exercised,
and the tests assert the messages and not how long the command waited. Each scenario is tested by the test of the same
name. **StartCommand_Run_NullArguments_ThrowsArgumentNullException** checks the four null arguments.

**StartCommand_ResolveLaunch_InstalledTool_RunsItselfWithDaemonArgument**,
**StartCommand_ResolveLaunch_DotnetHost_PassesAssemblyAndDaemonArgument**, and
**StartCommand_ResolveLaunch_UnknownProgramOrAssembly_ThrowsInvalidOperationException**: The apphost is run with
`--daemon`; `dotnet`, in three spellings and with a path with a space, is run with the assembly and `--daemon`; an
unknown program, or `dotnet` without the assembly, is refused. Each scenario is tested by the test of the same name.

**StartCommand_JoinArguments_SpecialCharacters_QuotesAsTheRuntimeParses**: Plain arguments stay as they are; a path with
a space, an empty argument, an argument with quotes, and a path that ends in a backslash are quoted as the Windows
runtime parses them. This scenario is tested by `StartCommand_JoinArguments_SpecialCharacters_QuotesAsTheRuntimeParses`.

**Detached start**: Not a requirement of this unit. That the daemon inherits no handle of the caller needs a real
process, so it is verified at the system level by
`AgentVisionTool_Daemon_StartStatusStop_RunsDetachedDaemonAndStopsIt` and
`AgentVisionTool_Daemon_StartTwiceAtOnce_BothSucceedWithOneDaemon`, which are linked to the requirement
`AgentVisionTool-System-DaemonDetached`.

**StartCommand_Run_Json_ReportsTheRunningDaemonAsOneObject**: A scripted daemon that answers ping makes `start --json`
write one object with `started` false and the process id and protocol of that daemon, without calling the spawner. This
scenario is tested by the test of the same name.
