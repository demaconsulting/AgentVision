### CameraRegistry

#### Verification Approach

`CameraRegistry` is verified with unit tests defined in `CameraRegistryTests.cs`. The registry is used directly, over a
hand-written camera source whose devices stream synthetic pictures by themselves or are driven by hand; no pipe and no
camera hardware is involved. The concurrency tests start their requests from threads of their own at the same moment
and count the devices that the source was asked to open. The parallel-open test wraps the source in a gate that lets the
open of one camera finish only after the other camera opened, so it can only pass when the opens overlap.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Twenty simultaneous requests for one camera open one device, and exactly one request reports having opened it.
- Two cameras open in parallel.
- A camera that two backends report is one session: the index, the name, and the identifier of the open entry reach it,
  and the identifier of another entry is refused without a second open.
- A camera whose preferred backend does not open, or opens and stays silent, is kept hot through the next backend, and
  the silent device is released.
- A camera that is open is found without listing the devices; a camera that was attached later is found.
- A failed open leaves nothing open and can be retried; invalid options open nothing.
- Closing one camera stops only its device; closing everything is idempotent and stops every device once; after the
  shutdown no camera opens.
- A failed session is replaced by the next request, and a newer session is never removed by a late eviction.
- The status shows the format, the index, the open time, the frame count, the age, and the state.

#### Test Scenarios

**CameraRegistry_GetOrOpen_ConcurrentRequestsForOneCamera_OpensOnce**: Twenty requests start together; one device is
opened and all get the same session. This scenario is tested by the test of the same name.

**CameraRegistry_GetOrOpen_TwoCameras_OpenIndependentlyAndInParallel**: Camera a cannot finish opening until camera b
has opened; both open. This scenario is tested by the test of the same name.

**CameraRegistry_GetOrOpen_IndexAndNameOfOneCamera_UseOneSession**: A camera that Media Foundation and DirectShow both
report is opened by index; the name and the identifier of the open entry return the same session, one device was opened
through the preferred backend, and the status shows the camera with its index.
**CameraRegistry_GetOrOpen_BackendIdOfCameraHotThroughAnotherBackend_ThrowsOpenException**: Asking for the DirectShow
entry of a camera that is open through Media Foundation gives an open exception that names Media Foundation and says
to use the index or the name, and no second device is opened.
**CameraRegistry_GetOrOpen_BackendIdFirst_IndexAndNameReuseThatSession**: A camera opened through the identifier of its
DirectShow entry is found again by index and by name, with its index in the list. Each scenario is tested by the test
of the same name.

**CameraRegistry_GetOrOpen_PreferredBackendFails_KeepsTheAlternativeHot**: Media Foundation, the preferred backend of
the camera, fails to open; the camera is opened through DirectShow, a second request by index and one by name reach that
session, one device exists, and the status shows camera 0 through DirectShow.
**CameraRegistry_GetOrOpen_PreferredBackendSilent_KeepsTheAlternativeHot**: Media Foundation opens but delivers no frame
within the first-frame timeout; its device is disposed once and the DirectShow session, which is ready, is kept. Each
scenario is tested by the test of the same name.

**CameraRegistry_GetOrOpen_AlreadyOpen_ReturnsSameSessionWithoutEnumerating**: Asking again, by index and by name,
returns the open session and the source is not asked for its cameras again.
**CameraRegistry_GetOrOpen_ByName_ReportsIndexOfTheListing**: The index of a camera opened by name is its place in the
list. **CameraRegistry_GetOrOpen_CameraAttachedLater_IsFoundAfterListRefresh**: A camera attached after the list was
cached is found. **CameraRegistry_GetOrOpen_UnknownOrEmptySelector_ThrowsDocumentedExceptions**: An unknown camera, an
empty selector, and a null selector give their exceptions. Each scenario is tested by the test of the same name.

**CameraRegistry_GetOrOpen_AlreadyOpenWithOtherOptions_KeepsFirstFormat**: A camera that is open keeps its format when
asked with another size. **CameraRegistry_GetOrOpen_OpenFails_LeavesNothingOpenAndCanRetry**: A failed open leaves no
session and a later open works. **CameraRegistry_GetOrOpen_InvalidOptions_ThrowsAndOpensNothing**: A negative width
opens nothing. Each scenario is tested by the test of the same name.

**CameraRegistry_Close_OneOfTwoCameras_LeavesOtherStreaming**,
**CameraRegistry_Close_NotOpenOrUnknown_ReturnsNullOrThrows**, **CameraRegistry_Close_ThenGetOrOpen_OpensANewSession**,
and **CameraRegistry_CloseAll_TwiceWithTwoCameras_ClosesOnceAndSecondIsEmpty**: Closing one camera, a camera that is not
open or unknown, reopening, and closing all twice behave as the criteria say. Each scenario is tested by the test of the
same name.

**CameraRegistry_Shutdown_OpenCameras_ClosesThemAndRefusesNewOnes** and
**CameraRegistry_Dispose_OpenCamera_StopsDevice**: The shutdown closes both cameras once, a second shutdown closes
nothing, and a later open gives an object-disposed exception; disposing stops the device. Each scenario is tested by the
test of the same name.

**CameraRegistry_Evict_FaultedSession_NextGetOrOpenOpensAgain**: After a device failure and an eviction the next request
opens a new device and the old one was stopped once. **CameraRegistry_Evict_ReplacedSession_KeepsTheNewSession**:
Evicting an old session again does not remove its replacement. Each scenario is tested by the test of the same name.

**CameraRegistry_GetStatus_StreamingCamera_ReportsOpenedAtFramesAndAge**,
**CameraRegistry_GetStatus_NoFrameYet_StateStartingAndNoAge**, and
**CameraRegistry_GetStatus_FramesStopped_StateStale**: On a manual clock, a camera with delivered frames shows its
details, the exact frame count and age, and the state `streaming`; a camera without a frame is `starting` with no age;
and a camera whose only frame is older than a short stale-frame timeout is `stale`. Each scenario is tested by the test
of the same name.

**CameraRegistry_GetOpenSessions_TwoCamerasOneOpen_ListsOnlyTheOpenOneWithItsIndex**: With no camera open the list is
empty, with the second camera open it holds that camera with index 1, and with both open it lists both in index order.
This scenario is tested by the test of the same name.
