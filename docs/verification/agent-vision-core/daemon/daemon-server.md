### DaemonServer

#### Verification Approach

`DaemonServer` is verified with unit tests defined in `DaemonServerTests.cs`. Each test runs a real server over a real
pipe in the test process, with a hand-written camera source, on a unique endpoint with its own temporary state folder.
Clients are real `DaemonClient` objects, or raw pipe connections for the clients that misbehave (one that sends nothing,
one that sends text that is no request, one that sends 100 KiB in a line, one that leaves in the middle of a request).
The concurrent clients run on threads of their own, so that blocking client calls cannot starve the thread pool that the
server needs. No test asserts a timing budget; the silent-client test uses a short request timeout and asserts that the
server dropped the connection and still answers.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders and open pipes (or sockets) with unique
names; on Linux they also create and remove a file in the temporary folder with the socket name.

#### Acceptance Criteria

- All unit tests pass with zero failures, on Windows and on Linux.
- A started server answers; a second server of a live endpoint returns `AlreadyRunning` and the first still answers.
- A server starts over a lock file that nobody holds and (on Linux) a socket file.
- Thirty-two pings and eight snaps of two cameras at the same time all succeed, the opens of the two cameras overlap,
  and each camera is opened exactly once.
- A silent client is dropped, a garbage line and an oversize line get an invalid-request error, a client that leaves
  does no harm, and the server answers afterwards in every case. A failure to create the next pipe or to accept a client
  (including a denial of access) is retried and the server answers afterwards; a failure that never goes away ends the
  run with an `IOException` after 20 attempts.
- A timing option that would make the server wait without a bound is refused when the server is created.
- A shutdown request is answered, then the server stops, its cameras are closed, and the endpoint is free for a new
  server; canceling the token does the same.
- A server runs once, and both ends of the pipe ask for the current-user-only option.
- A server created by the factory for device cameras answers clients, so a host needs no knowledge of the capture
  library.

#### Test Scenarios

**DaemonServer_RunAsync_Started_AnswersPing** and
**DaemonServer_RunAsync_SecondServerOnLiveEndpoint_ReturnsAlreadyRunningAndFirstStillAnswers**: A started server answers
and holds the lock; the second server on its endpoint steps aside and the first is not displaced. Each scenario is
tested by the test of the same name.

**DaemonServer_RunAsync_LeftoverLockAndSocketFiles_StartsAndAnswers**: With a stale lock file (and socket file on Linux)
a new server starts and answers. This scenario is tested by the test of the same name.

**DaemonServer_RunAsync_NoSourceGiven_ServesDeviceCamerasAndAnswersStatus**: A server created by the factory for device
cameras runs on a unique endpoint and answers a status request with no open camera; no device is touched, so the test
needs no camera. This scenario is tested by the test of the same name.

**DaemonServer_RunAsync_ManyConcurrentClients_AllSucceedWithOverlappingOpens**: Thirty-two pings and eight snaps start
together; the opens of the two cameras each wait (with a limit) for the other's open, so they finish only when the
server runs them at the same time; all calls succeed, the two waits succeeded, and each camera was opened exactly once
(counted by the source, not inferred from the device list). This scenario is tested by the test of the same name.

**DaemonServer_RunAsync_SilentClient_DroppedAfterTimeoutAndServerKeepsRunning**,
**DaemonServer_RunAsync_GarbageClient_GetsInvalidRequestAndServerKeepsRunning**,
**DaemonServer_RunAsync_OversizeRequest_RejectedAndServerKeepsRunning**, and
**DaemonServer_RunAsync_ClientLeavesMidRequest_ServerKeepsRunning**: The four misbehaving clients, each followed by a
ping that is answered. Each scenario is tested by the test of the same name.

**DaemonServer_RunAsync_PipeCreationFailsThenRecovers_KeepsServing**: A pipe factory fails with an `IOException` and an
`UnauthorizedAccessException` for the first creations and then creates the real pipe; the server logs each failure,
backs off, and then answers a ping. **DaemonServer_RunAsync_PipeCreationAlwaysFails_BacksOffThenEndsWithIOException**:
the factory always fails; the server gives up after 20 creations (not an unbounded number), `RunAsync` throws an
`IOException`, and the lock is free. Each scenario is tested by the test of the same name.

**DaemonServer_RunAsync_AcceptDeniedThenRecovers_KeepsServing**: The wait for a client is denied access twice (the
operating system can do this) and then waits for real; the server logs the denial, retries, and answers a ping.
**DaemonServer_RunAsync_AcceptAlwaysDenied_BacksOffThenEndsWithIOException**: the wait is always denied; the server
gives up after 20 attempts, `RunAsync` throws an `IOException` whose cause is the denial, and the lock is free. Each
scenario is tested by the test of the same name.

**DaemonServer_Constructor_UnboundedOrNonPositiveTimeout_ThrowsArgumentOutOfRangeException**,
**DaemonServer_Constructor_InfiniteAndHugeTimeouts_ThrowArgumentOutOfRangeException**, and
**DaemonServer_Constructor_ZeroLockPatience_IsAccepted**: A request or drain timeout of zero or less, the infinite
timeout, a timeout of sixty days, and a negative lock patience are refused when the server is created; a lock patience
of zero (try once) is accepted. Each scenario is tested by the test of the same name.

**DaemonServer_RunAsync_ShutdownRequest_AnswersThenStopsAndFreesEndpoint**: A shutdown request reports the closed
camera, the server stops with the stopped outcome, the device is disposed, the lock is free, and a client reports that
no daemon runs. **DaemonServer_RunAsync_AfterShutdown_NewServerCanStartOnSameEndpoint**: a new server starts on the same
endpoint and stops normally. **DaemonServer_RunAsync_Canceled_StopsAndClosesCameras**: canceling closes the camera and
frees the lock. Each scenario is tested by the test of the same name.

**DaemonServer_RunAsync_CalledTwice_ThrowsInvalidOperationException**,
**DaemonServer_PipeOptions_ServerAndClient_AreCurrentUserOnly**, and
**DaemonServer_Constructor_NullSource_ThrowsArgumentNullException**: A second run is refused, both ends ask for the
current-user-only option, and a null source is rejected. Each scenario is tested by the test of the same name.
