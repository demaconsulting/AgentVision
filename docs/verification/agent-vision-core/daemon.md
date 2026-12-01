## Daemon

### Verification Approach

The `Daemon` subsystem is verified by integration tests defined in `DaemonSubsystemTests.cs`. Each test runs a real
`DaemonServer` and a real `DaemonClient` in one process, over real pipes (a named pipe on Windows and a Unix domain
socket on Linux), with a hand-written camera source that replaces the capture library: it lists configured cameras and
opens fake devices that stream synthetic JPEG pictures by themselves. The pictures are real files written with
CanvasNet, so the tests that save pictures run the real Imaging subsystem. No camera hardware is involved.

**Isolation.** Every test builds its own endpoint with a unique instance name (`t` and eight hexadecimal characters of a
GUID) and its own temporary state folder for the lock and log files, and stops its server in a `finally` path. Tests
therefore never touch the daemon of a developer, never collide with each other (the test hosts of the two target
frameworks and the two operating systems run in parallel), and leave nothing behind. The instance names are short, so
the socket path stays far below the Unix limit. Two kinds of helper exist besides the real server: a scripted daemon,
which holds the lock of an endpoint and answers lines by script (another protocol version, silence, garbage) so that the
client can be tested against answers that no real daemon gives; and a raw pipe exchange, which sends a hand-written line
so that tests can speak the protocol the way another program would.

The tests do not assert timing budgets. Where a timeout is the behavior (a daemon that never answers), the test sets a
short limit and asserts the exception and its message; where two operations must overlap (two cameras opening in
parallel), the test proves it with a gate that can only be passed when both run.

Two kinds of evidence complement the camera-less tests, and neither is linked to a requirement, because a test that is
skipped on machines without a camera cannot be evidence:

- **Hardware smoke test** (`Hardware/DaemonHardwareSmokeTests.cs`), which is opt-in. It runs only when the environment
  variable `AGENTVISION_HARDWARE_TESTS` is `1`, which `build.ps1 -All -Hardware` sets. It runs an in-process daemon with
  the real FlashCap source, snaps the first camera that can be opened twice, and checks that the first snap opened the
  camera, the second did not, and the second was faster. It shares the hardware lock file with the capture hardware
  tests (`agentvision-hardware-tests.lock` in the temporary folder), because a camera can be open in one process only.
- **Manual verification** on the developer machine, which covers what a test run cannot: that a second user of the
  machine cannot connect (the cross-user denial of the current-user-only pipe, which a single-user build agent cannot
  test; the tests assert that both ends ask for the option), and the real start-up and snap times of a real camera.

### Test Environment

N/A - standard test environment for the camera-less tests; no camera is required. The tests create and delete temporary
folders, and open pipes (or sockets) with unique names in the per-user pipe namespace of the machine. The hardware smoke
test and the manual checks need a machine with a camera that no other program holds.

### Acceptance Criteria

- All integration tests pass with zero failures, on Windows and on Linux.
- A camera is opened once and then serves every snap from memory; a snap of a closed camera opens it and keeps it hot;
  closing one camera leaves the other hot.
- A camera that two backends report is one hot camera: the index and the name reach the open session, and the identifier
  of the other backend entry is refused without a second open.
- When the preferred backend does not open, the other backend of the camera is the hot one, once, and the status names
  it.
- The pictures are cropped and saved in the format of the extension, with the size of the crop.
- A picture that is taken through the daemon, with any region, scale, and grid, is the picture of the one-shot snapshot,
  byte for byte, with the same frame size and region.
- A request and its answer are single JSON lines with the version and the success flag, and a line that is malformed or
  too long is answered with an invalid-request error.
- A second server of a live endpoint steps aside and the first daemon keeps its cameras.
- Users and instances are separate daemons with separate pipes. That a second operating-system user is refused is not
  tested automatically (see the manual checklist).
- Many clients are served at the same time, the opens of different cameras overlap, and each camera is opened once.
- Every kind of bad request is answered with an error of its kind, and the daemon keeps running and keeps its cameras.
- A shutdown request is answered, closes every camera, stops the server, and frees the endpoint.
- Leftover lock and socket files do not stop a new daemon, and a client reports that no daemon runs.
- A client gives up on a daemon that does not answer or accept, with the documented message.
- A daemon refuses the commands of another protocol version but answers ping and shutdown.
- A snap whose capture options select another format than the one a camera is open in succeeds, reports the requested
  format, and does not open the camera again.

### Test Scenarios

**DaemonSubsystem_HostHotCameras_OpenOnceSnapMany_CameraOpenedOnce**: A daemon with two cameras; one is opened through
the client, snapped five times, and the other is snapped cold. Only two devices were opened, the five snaps did not open
a camera, the cold snap did, and six pictures exist. This scenario is tested by
`DaemonSubsystem_HostHotCameras_OpenOnceSnapMany_CameraOpenedOnce`.

**DaemonSubsystem_HostHotCameras_SnapCropPngAndJpeg_FilesHaveCropSize**: The same crop is saved as a PNG and as a JPEG;
both files have the size of the crop. This scenario is tested by
`DaemonSubsystem_HostHotCameras_SnapCropPngAndJpeg_FilesHaveCropSize`.

**DaemonSubsystem_Snap_OutputOptions_IdenticalToOneShotSnapshot**: A daemon and a one-shot snapper over the same 320x240
picture take it with each way to name a region (pixels, fractions, a cell, a block of cells), each way to scale (a
maximum size, a factor), the grid, a grid of another size, and cells with a maximum size and the grid, saved as PNG, and
the last also as JPEG and BMP; the size, the frame size, the region, and the bytes of the two pictures are equal. This
scenario is tested by `DaemonSubsystem_Snap_OutputOptions_IdenticalToOneShotSnapshot`.

**DaemonSubsystem_HostHotCameras_CloseOne_OtherStaysHotAndClosedOneReopensOnSnap**: Two cameras are open; one is
closed, the other still serves a hot snap, and a snap of the closed one opens it again, so three devices were opened in
all. This scenario is tested by `DaemonSubsystem_HostHotCameras_CloseOne_OtherStaysHotAndClosedOneReopensOnSnap`.

**DaemonSubsystem_PhysicalCamera_BackendEntriesOfOneCamera_ShareOneHotCamera**: A daemon over one camera that Media
Foundation and DirectShow both report opens it by index; opening it by name finds it already open, opening the
DirectShow entry by its identifier is refused with a message that names Media Foundation and says to use the index or
the name, one device was opened, and the status shows one camera. This scenario is tested by
`DaemonSubsystem_PhysicalCamera_BackendEntriesOfOneCamera_ShareOneHotCamera`.

**DaemonSubsystem_BackendFallback_FakeSourceFailingFirstBackend_KeepsTheAlternativeHot**: A daemon over one camera that
two backends report, where Media Foundation fails to open, opens the camera by index and finds it open by name; one
DirectShow device runs and the status shows the DirectShow entry. This scenario is tested by
`DaemonSubsystem_BackendFallback_FakeSourceFailingFirstBackend_KeepsTheAlternativeHot`.

**DaemonSubsystem_Protocol_RawJsonLine_ReturnsJsonLine**: A hand-written status line gets one line of JSON that starts
with the version and the success flag and carries a status payload. This scenario is tested by
`DaemonSubsystem_Protocol_RawJsonLine_ReturnsJsonLine`.

**DaemonSubsystem_Protocol_MalformedAndOversizeLines_AnsweredWithErrorLines**: Text that is not JSON, JSON that is not
an object, an object without a command, and a line one byte over the limit of 65536 bytes are each answered with one
line that has the envelope and an invalid-request error, and the daemon still answers ping. This scenario is tested by
`DaemonSubsystem_Protocol_MalformedAndOversizeLines_AnsweredWithErrorLines`.

**DaemonSubsystem_SingleInstance_SecondServer_StepsAside**: A second server for the endpoint of a running daemon
returns that a daemon already runs, and the first daemon still holds its camera and its lock. This scenario is tested by
`DaemonSubsystem_SingleInstance_SecondServer_StepsAside`.

**DaemonSubsystem_UserIsolation_DifferentUsersAndInstances_RunSeparateDaemons**: Daemons of two users with one instance
name, and of one user with two instance names, run side by side with three different pipes; a camera opened in one is
not visible in the others. This scenario is tested by
`DaemonSubsystem_UserIsolation_DifferentUsersAndInstances_RunSeparateDaemons`.

**DaemonSubsystem_ConcurrentClients_ManySnapsAcrossCameras_AllSucceed**: Twenty-four snaps of two cameras start at the
same moment from threads of their own, and the opens of the two cameras each wait (with a limit) for the other's open,
so they can only finish when the daemon runs them at the same time; every snap produces a picture of the crop size, each
camera was opened once, and both waits succeeded. This scenario is tested by
`DaemonSubsystem_ConcurrentClients_ManySnapsAcrossCameras_AllSucceed`.

**DaemonSubsystem_ErrorsKeepDaemonAlive_BadRequests_DaemonKeepsRunning**: An unknown camera, a folder that does not
exist, an unsupported extension, a crop outside the picture, a close of a camera that is not open, and an unknown
command each give an error of the documented kind; afterwards the daemon answers and still holds its camera, and no file
was written. This scenario is tested by `DaemonSubsystem_ErrorsKeepDaemonAlive_BadRequests_DaemonKeepsRunning`.

**DaemonSubsystem_Shutdown_ClosesCamerasAndStops**: Two cameras are open; a shutdown request closes both (their devices
are stopped), the server stops with the stopped outcome, and the endpoint is free. This scenario is tested by
`DaemonSubsystem_Shutdown_ClosesCamerasAndStops`.

**DaemonSubsystem_StaleEndpoint_LeftoverFiles_ServerStartsAndClientDetects**: With a lock file that nobody holds (and on
Linux a socket file), the client reports that no daemon runs; a server then starts on that endpoint and answers. This
scenario is tested by `DaemonSubsystem_StaleEndpoint_LeftoverFiles_ServerStartsAndClientDetects`.

**DaemonSubsystem_ClientTimeouts_UnresponsiveDaemon_ClientGivesUp**: A scripted daemon that never answers and one that
holds the lock without listening each make a client give up, with the message about the answer and the connection
respectively. This scenario is tested by `DaemonSubsystem_ClientTimeouts_UnresponsiveDaemon_ClientGivesUp`.

**DaemonSubsystem_VersionMismatch_OtherVersion_RefusedExceptPingAndShutdown**: A client of version 9 gets a
protocol-version error for status, an answer for ping, and an answer for shutdown, after which the daemon stops. This
scenario is tested by `DaemonSubsystem_VersionMismatch_OtherVersion_RefusedExceptPingAndShutdown`.

**DaemonSubsystem_CaptureFormatConflict_SnapWithOtherFormat_ReportsRequestedFormatOverThePipe**: A daemon over a camera
with a large and a small format has the large one open. A hand-written version 3 snap line with `captureWidth` 32 and
`captureHeight` 24 gets a success answer whose camera is the large format and whose `requestedFormat` is the small one;
a hand-written version 1 snap line with the former `width` and `height` members is refused as another protocol version;
only one device was opened. This scenario is tested by
`DaemonSubsystem_CaptureFormatConflict_SnapWithOtherFormat_ReportsRequestedFormatOverThePipe`.

**DaemonSubsystem_Snap_DarkCamera_ReportsMeanBrightnessOverThePipe**: A hand-written version 3 snap line over the real
pipe to a daemon whose camera sees almost nothing gets a success answer that contains the member `meanBrightness`, whose
value is very dark, and the file exists. This scenario is tested by
`DaemonSubsystem_Snap_DarkCamera_ReportsMeanBrightnessOverThePipe`.

#### Manual Verification Checklist

On a Windows machine and on a Linux machine with a camera, before a release that changes the daemon, a person runs
`pwsh ./build.ps1 -All -Hardware` and records the result, and then checks by hand with the tool once its daemon commands
are available:

1. A daemon started by one user cannot be reached by another user of the machine (the connection is refused), and the
   second user can start a daemon of their own.
2. After the daemon is killed (not stopped), the next start works without any manual cleanup.
3. Unplugging an open camera makes the next snap fail with the disconnected error or, after plugging it in again, work
   again, and the daemon keeps running.
4. The second snap of a camera is much faster than the first, which opened it.
5. With two cameras open, `snap --camera all --output room.png` composes both into one labeled picture; with none open
   it fails with the hint, and `snap` with several `--output` files takes the same files as without the daemon.

**DaemonSubsystem_Snap_SeveralOutputs_IdenticalToOneShotSnapshotWithOneFrame**: A glance and a focus are taken through a
daemon and by the one-shot snapshot; the sizes, the regions, and the bytes are equal, and each route reports one frame.
**DaemonSubsystem_Snap_AllCameras_UsesOpenCamerasAndReportsNoneOpen**: A snap of all with no camera open fails with the
kind `noCameraOpen` and the hint; after both cameras are opened it composes both without opening one. Each scenario is
tested by the test of the same name.
