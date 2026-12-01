### DaemonClient

#### Verification Approach

`DaemonClient` is verified with unit tests defined in `DaemonClientTests.cs`. Two kinds of daemon are used. A real
`DaemonServer` (a dependency of the test only, run in the same process as the counterpart of the client) over a
hand-written camera source (on a unique endpoint with a temporary state folder) answers the typed
commands and the failures that a real daemon reports. A scripted daemon (a test helper that holds the lock of an
endpoint, listens on its pipe, and answers each line by script) gives the answers that no real daemon gives: another
protocol version, answers whose payload has another shape, garbage, an empty line, and silence. A lock holder that does
not listen at all gives the connect timeout. The timeout tests use limits of a few hundred milliseconds and assert the
exception and its message, never how long the call took.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders and open pipes (or sockets) with unique
names.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- No lock holder (also with a stale lock file or socket file) is `DaemonNotRunningException`, with the advice to start
  the daemon.
- A lock holder that does not accept the connection and a daemon that does not answer each end in a `DaemonException`
  with its own message; the commands that can open cameras use the long limit. A time limit that would make the client
  wait without a bound (zero, negative, infinite, or too long) is refused when the client is created.
- A daemon of another version is a `DaemonProtocolException` that names both versions and the remedy, also when its
  payload cannot be read; ping and shutdown still work with it.
- A failed request is a `DaemonRequestException` with the kind and message of the daemon, and the daemon answers
  afterwards; an unreadable answer, and an answer without the members of the envelope, are protocol failures.
- Every command returns its typed result; the options, including the output options of a snap, reach the daemon as the
  members of the protocol; a relative output path and null values are refused.
- The public `ProtocolVersion` of the client equals the version of the protocol and of a running daemon.

#### Test Scenarios

**DaemonClient_ProtocolVersion_MatchesProtocolAndRunningDaemon**: The public constant `DaemonClient.ProtocolVersion` is
3, equals the version of the internal wire protocol, and equals the version that a running in-process daemon reports to
a ping. This scenario is tested by the test of the same name.

**DaemonClient_Ping_NoDaemon_ThrowsNotRunning** and **DaemonClient_Ping_StaleLeftovers_ThrowsNotRunning**: An endpoint
that nobody serves, and one with a stale lock file and socket file, are reported as not running, with the advice to run
`agentvision start`. Each scenario is tested by the test of the same name.

**DaemonClient_Ping_LockHeldButNobodyAccepts_ThrowsDaemonExceptionAfterConnectTimeout**: A lock holder that listens on
nothing gives a `DaemonException` (not the not-running exception) about the connection. This scenario is tested by the
test of the same name.

**DaemonClient_Ping_DaemonNeverAnswers_ThrowsDaemonExceptionAfterResponseTimeout** and
**DaemonClient_Open_DaemonNeverAnswers_UsesLongResponseTimeout**: A daemon that reads and never answers gives a
`DaemonException` that says it did not answer and how to restart; an open waits for the long limit, which the message
names. Each scenario is tested by the test of the same name.

**DaemonClient_GetStatus_OtherProtocolVersion_ThrowsProtocolExceptionWithRemedy** and
**DaemonClient_GetStatus_DaemonOfVersion1_MessageNamesBothVersionsAndRemedy**: A daemon that answers with an error of
kind `protocolVersion`, and one that answers success with version 1 (the protocol of the previous release), both give a
`DaemonProtocolException` that names version 1, version 3, and the commands to stop and start. Each scenario is tested
by the test of the same name.

**DaemonClient_Snap_DaemonOfVersion1_ThrowsProtocolExceptionWithRemedy**: A snap with capture options, sent to a
daemon of version 1 that refuses it, gives a `DaemonProtocolException` that names the commands to stop and start.
This scenario is tested by the test of the same name.

**DaemonClient_PingAndShutdown_DaemonOfOtherVersion_StillWork**: Against a daemon of version 1 whose payloads cannot be
read, ping reports version 1 and shutdown counts as done. This scenario is tested by the test of the same name.

**DaemonClient_Ping_GarbageOrNoAnswer_ThrowsProtocolOrDaemonException**: Garbage and an empty line as the answer are
protocol failures. This scenario is tested by the test of the same name.

**DaemonClient_Snap_UnknownCamera_ThrowsRequestExceptionWithKindAndDaemonSurvives**: A snap of a camera that does not
exist is a `DaemonRequestException` of kind camera-not-found whose message names the camera, and a ping afterwards is
answered. This scenario is tested by the test of the same name.

**DaemonClient_Commands_AgainstDaemon_ReturnTypedResults**: Ping, status, open (twice), snap with a crop, status, close,
close all (twice), and shutdown each return their typed result.
**DaemonClient_Snap_OutputOptions_AreSentAsProtocolMembers**: A scripted daemon records the request lines of four snaps
(no options, a pixel crop, fractions with a factor, and a cell block with a maximum size and a grid of 4x3); each line
has exactly the members that belong to the options, the defaults are not sent, and the answer carries the frame size and
the region. This scenario is tested by the test of the same name.
**DaemonClient_Open_WithSizeOptions_DaemonOpensThatFormat**: the size in the options reaches the daemon, which opens
that format. **DaemonClient_Snap_RelativeOutputPath_ThrowsArgumentException** and
**DaemonClient_Commands_NullArguments_ThrowsArgumentNullException**: a relative or empty path and null values are
refused before anything is sent. Each scenario is tested by the test of the same name.

**DaemonClient_GetStatus_OtherVersionWithUnreadablePayload_ReportsVersionMismatch**: A scripted daemon of version 1
whose status payload is a string, whose open payload is a number, or whose error is a string is still reported as a
version mismatch that names both versions and the remedy, because the version is read from the envelope first. This
scenario is tested by the test of the same name.

**DaemonClient_Ping_AnswerWithoutEnvelope_ThrowsProtocolException**: Answers `{}`, `{"ok":true}`, `{"v":3}`, and
`{"v":3,"ok":false}` (a failure without an error) are refused as protocol failures and never taken for a success. This
scenario is tested by the test of the same name.

**DaemonClient_Open_WarmUpPrecision_SentAsWholeMillisecondsRoundedUp**: A scripted daemon records the request of an
open with warm-ups of 0, 0.4, 1, 1.2, and 250 ms; the request carries 0, 1, 1, 2, and 250 whole milliseconds, so a
positive warm-up is never sent as zero. This scenario is tested by the test of the same name.

**DaemonClient_Ping_PipeRefusesThisUser_ThrowsDaemonExceptionWithExplanation**: On Windows a pipe whose access control
denies the current user stands in for the daemon of another user; the ping fails with a `DaemonException` whose inner
exception is the access failure and whose message names the other user (skipped on other systems, where the same
refusal comes from the socket file mode, which only a second operating system user can show; see the manual checks of
the Daemon verification). This scenario is tested by the test of the same name.

**DaemonClient_Constructor_UnboundedOrNonPositiveTimeout_ThrowsArgumentOutOfRangeException** and
**DaemonClient_Constructor_HugeTimeout_ThrowsArgumentOutOfRangeException**: A connect, response, or long response limit
of zero, a negative number (including the infinite value), or sixty days is refused when the client is created. Each
scenario is tested by the test of the same name.

**DaemonClient_Snap_OutputOptions_AreSentAsProtocolMembers**: One request with five outputs (none, a pixel crop,
fractions with a factor, cells with a maximum size and a grid, and a grid size that nothing uses) reaches a scripted
daemon as one line whose outputs carry exactly their own members; the answer is returned as the `SnapResult` of the
one-shot snapshot. This scenario is tested by the test of the same name.
