### DaemonRequestHandler

#### Verification Approach

`DaemonRequestHandler` is verified with unit tests defined in `DaemonRequestHandlerTests.cs`. The handler is called
directly with request records, over a `CameraRegistry` of hand-written fake cameras, so no pipe is involved. Pictures
are real files, written to temporary folders with the real Imaging subsystem; for the identity test, the same synthetic
picture goes through the one-shot `CameraSnapper` of one source and through the handler of another, and the two files
are compared byte by byte for every file format, with and without a crop. The error mapping test makes the camera list
of a source fail with each exception type and checks the kind of the answer.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Ping, status, open, close, and snap give the documented answers.
- A camera that is opened by open is ready when the answer arrives; opening again reports the existing format.
- A snap of an open camera opens nothing; a snap of a closed camera opens it and keeps it; a lost camera is replaced
  once.
- A snapped file has exactly the bytes of the one-shot snapshot.
- Output options that are wrong are invalid requests with the message of the library, before any camera is opened; the
  answer of a snap names the frame and the region of the frame in full-frame pixels.
- A snap with capture options that select another format than the open one succeeds and reports the requested format;
  a snap that opens the camera, has no capture options, or selects the open format reports none.
- The answer of a snap carries the mean brightness of the saved picture, equal to the value of the one-shot snapshot for
  the same frames.
- Every documented failure has its kind, an invalid snap request opens no camera and writes no file, and an unexpected
  failure is an internal error that is logged; the handler answers the next request in every case.
- Another protocol version is refused except for ping and shutdown; shutdown closes the cameras and refuses later work.

#### Test Scenarios

**DaemonRequestHandler_Handle_Ping_ReportsVersionProcessAndStart** and
**DaemonRequestHandler_Handle_Status_NoneAndTwoOpenCameras_ListsThem**: Ping answers with the identity of the process;
status lists no camera, then two in listing order with format, index, and state. Each scenario is tested by the test of
the same name.

**DaemonRequestHandler_Handle_Open_NewCamera_OpensAndWaitsForFirstFrame**,
**DaemonRequestHandler_Handle_Open_AlreadyOpen_ReportsExistingFormatAndIgnoresOptions**, and
**DaemonRequestHandler_Handle_Open_DeviceFaultsBeforeFirstFrame_ClosesAndReportsDisconnected**: A new camera is open and
streaming when the answer arrives; asking again for another size reports the first format with no second device; a
device that fails before its first frame (the fake source reports the failure while the device opens) is closed and
reported as disconnected. Each scenario is tested by the test of
the same name.

**DaemonRequestHandler_Handle_Close_OneCamera_ClosesItAndRejectsNotOpen**,
**DaemonRequestHandler_Handle_Close_All_ClosesEverythingAndIsIdempotent**, and
**DaemonRequestHandler_Handle_Close_NoTargetOrBoth_IsInvalidRequest**: Closing one camera, closing it again (an error
that names it), closing all twice, and ambiguous close requests. Each scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_HotCamera_DoesNotOpenAgainAndWritesFile**,
**DaemonRequestHandler_Handle_Snap_ColdCamera_OpensKeepsHotThenSecondSnapDoesNotReopen**, and
**DaemonRequestHandler_Handle_Snap_HotCameraDisconnected_ReopensOnceAndSucceeds**: Snaps of an open camera, of a closed
camera and then again, and of a camera whose device failed (a second device is opened and the first is stopped). Each
scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_SameFrame_IdenticalFileToOneShotSnapshot**: Seven cases (PNG, JPEG, `.jpeg`, and BMP,
with and without a crop) give files whose bytes equal those of the one-shot snapshot. This scenario is tested by the
test of the same name.

**DaemonRequestHandler_Handle_Snap_DarkOrBrightFrames_ReportsTheBrightnessOfTheOneShotSnapshot**: A hot camera that
streams gray level 10 and one that streams level 200 are snapped through the handler, and the same frames through the
snapper; the answer carries exactly the brightness that the snapper reports, which is very dark for 10 and not for 200.
This scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_InvalidOutputOptions_InvalidRequestWithLibraryMessage**: Two ways to name the region,
two scales, a grid size without a grid or cells, a cell text that is no cell, a cell outside the grid, a grid size of
0x6, fractions that reach past the
frame, a maximum size of 0, and a factor of 2 are each an invalid request whose message is the message that the library
gives to an in-process caller (the exception of the same factory, without its parameter suffix); no device is opened and
no file is written. This scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_CellsAndMaxSize_ReportsSourceSizeAndRegion**: Cells written as `d4:c3` and a maximum
size of 40 on a 320x240 camera give a 40x40 file, and the answer names the frame 320x240 and the region 80,80,80,80.
This scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_HotCameraOtherCaptureFormat_SucceedsAndReportsRequestedFormat**,
**DaemonRequestHandler_Handle_Snap_HotCameraSameFormatSelected_ReportsNoConflict**,
**DaemonRequestHandler_Handle_Snap_ColdCameraWithCaptureOptions_OpensRequestedFormatWithoutConflict**, and
**DaemonRequestHandler_Handle_Snap_CaptureOptions_SameFormatAndFileAsOneShotSnapshot**: A camera with a 64x48 and a
32x24 format is open in the large one; a snap that asks for 32x24 succeeds, reports the small format as requested, and
leaves the camera in the large one with a single device. Five requests that select the open format (none, the exact
size, the width alone, the frame rate alone, and a size far above both) report no format. A cold snap with the small
size opens the small format and reports nothing, and its file has exactly the bytes of the one-shot snapshot with the
same options on the same camera. Each scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_Snap_InvalidRequest_IsRejectedBeforeAnyCameraOpens**: A relative path, a missing output, a
missing camera, an unsupported extension, a negative width, and an empty crop are invalid requests that open no device
and write no file. **DaemonRequestHandler_Handle_Snap_CropOutsidePicture_InvalidRequestAndCameraStaysHot**,
**DaemonRequestHandler_Handle_Snap_MissingFolder_IsIoError**, and
**DaemonRequestHandler_Handle_Snap_DamagedFrame_IsImageErrorAndCameraStaysHot**: a crop past the picture, a folder that
does not exist, and a frame that is no picture.
**DaemonRequestHandler_Handle_Snap_OpenFailsOrUnknownCamera_MappedAndHandlerKeepsWorking**: a busy camera and an unknown
camera, then the camera after it was freed. Each scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_SourceFailure_MappedToKindAndHandlerKeepsWorking**: Thirteen exception types thrown by the
source (each documented failure and two undocumented ones) give their kind; internal failures are logged; a ping after
each still works. This scenario is tested by the test of the same name.
**DaemonRequestHandler_Handle_UnknownCommand_IsInvalidRequest**: an unknown command names itself and the known ones.
This scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_OtherVersion_RefusedExceptPingAndShutdown**: Status at version 99 is refused with the
version in the message; ping and shutdown at version 99 are answered, and the shutdown is noted. This scenario is tested
by the test of the same name.

**DaemonRequestHandler_Handle_Shutdown_ClosesCamerasAndRefusesNewWork**: Shutdown closes and stops both cameras, notes
the request, and a later snap fails with a disconnected error. This scenario is tested by the test of the same name.

**DaemonRequestHandler_Handle_UnexpectedFailureAndLogThrows_ReturnsInternalErrorAndKeepsWorking**: The camera source
fails with an exception that is not documented and the diagnostic log throws as well; the answer is still the internal
error that names the original failure, and the next request is handled. This scenario is tested by the test of the same
name.

**DaemonRequestHandler_Handle_Snap_SeveralOutputsAndAllCameras_OneFrameAndComposite**: A snap of all with no camera
open is the error kind `noCameraOpen`; a snap with two outputs saves both from one frame; a snap of all with one camera
open composes it into a picture without a region. This scenario is tested by the test of the same name.
