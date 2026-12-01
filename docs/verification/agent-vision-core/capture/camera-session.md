### CameraSession

#### Verification Approach

`CameraSession` is verified with unit tests defined in `CameraSessionTests.cs`. The tests open a session through the
opener with a hand-written camera source whose device the test drives by hand: the test delivers frames (small byte
arrays that are never decoded, except in the `CameraFrame` tests, which use real pictures), reports failures, and
checks how often the device was disposed. The tests of the warm-up, of the age of a frame, and of stale frames open the
session on a manual clock (the opener's internal time seam) and move it by hand, so they never wait for time to pass;
only the first-frame timeout test uses a short real duration (100 milliseconds, for a camera that never delivers). Waits
for events have a generous bound, so that a failure is a failed test and not a hung run; no test depends on how fast the
machine is for its result.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The newest frame is served, again and again, until a newer one arrives.
- The first snapshot waits for the first frame after the warm-up and times out with a message that names the camera.
- Frames inside the warm-up are never served; with no warm-up the first frame is.
- Eight threads taking snapshots while frames arrive all succeed.
- Disposal stops the device once, wakes waiting snapshots, and makes later frames harmless.
- A device failure, also while a snapshot waits, and a silence longer than the stale-frame limit give the disconnected
  exception.
- The statistics count every frame while the session is open, report no frame age before the first served frame, and do
  not move after disposal.
- The age of a frame counts from its arrival with the clock of the session, grows while the caller holds the frame, and
  never includes older frames, because the newest frame is served and nothing is queued.
- A frame is saved in one call in the format of the extension, with the options applied to the decoded size and the
  result describing the picture; mistakes of the caller fail before the decode; no file stays open after any outcome.

#### Test Scenarios

**CameraSession_Snapshot_AfterFrames_ReturnsLatest**: Three frames are delivered; the snapshot is the third, with its
data, a non-negative age, and an arrival time that is not in the future. This scenario is tested by
`CameraSession_Snapshot_AfterFrames_ReturnsLatest`.

**CameraSession_Snapshot_Repeated_ReturnsSameFrameUntilNewArrives**: Two snapshots are the same object; after a new
frame the third snapshot is the new one. This scenario is tested by
`CameraSession_Snapshot_Repeated_ReturnsSameFrameUntilNewArrives`.

**CameraSession_Properties_AfterOpen_ReportCameraAndFormat**: A new session reports its camera and format, is open, and
is not ready. This scenario is tested by `CameraSession_Properties_AfterOpen_ReportCameraAndFormat`.

**CameraSession_Snapshot_FirstFrameArrivesLate_Waits**: A snapshot is started before any frame exists, a frame is
delivered, and the snapshot returns that frame. This scenario is tested by
`CameraSession_Snapshot_FirstFrameArrivesLate_Waits`.

**CameraSession_Snapshot_NoFrame_ThrowsTimeout**: With a first-frame timeout of 100 milliseconds and no frame, the
snapshot throws a timeout exception whose message names the camera. This scenario is tested by
`CameraSession_Snapshot_NoFrame_ThrowsTimeout`.

**CameraSession_Snapshot_WaitsThroughWarmUp_ThenReturnsFirstFrameAfterIt**: A snapshot is waiting on a session with a
300 millisecond warm-up on a manual clock; a frame delivered inside the warm-up is not served, and the first frame after
the clock passed the warm-up is. This scenario is tested by
`CameraSession_Snapshot_WaitsThroughWarmUp_ThenReturnsFirstFrameAfterIt`.

**CameraSession_Snapshot_DarkFramesBeforeWarmUp_ServesLaterFrame**: A frame delivered at once is inside the warm-up and
is dropped; a frame delivered after the warm-up is served. This scenario is tested by
`CameraSession_Snapshot_DarkFramesBeforeWarmUp_ServesLaterFrame`.

**CameraSession_Snapshot_ZeroWarmUp_ServesFirstFrame**: With no warm-up the first frame is served. This scenario is
tested by `CameraSession_Snapshot_ZeroWarmUp_ServesFirstFrame`.

**CameraSession_Snapshot_ManyThreads_NoExceptionsAndValidFrames**: Eight threads take 500 snapshots each while another
thread keeps delivering frames; every snapshot returns a frame. This scenario is tested by
`CameraSession_Snapshot_ManyThreads_NoExceptionsAndValidFrames`.

**CameraSession_Dispose_Twice_DisposesDeviceOnce**: Two disposals stop the device exactly once. This scenario is tested
by `CameraSession_Dispose_Twice_DisposesDeviceOnce`.

**CameraSession_Dispose_Concurrent_EveryCallerWaitsForTheDeviceToStop**: The device holds its disposal until the test
lets go; a second disposer started meanwhile has not returned, and both return after the release, with the device
stopped once. This scenario is tested by `CameraSession_Dispose_Concurrent_EveryCallerWaitsForTheDeviceToStop`.

**CameraSession_Dispose_FramePublishInFlight_NoFrameIsServedAfterwards**: A frame is held in the middle of its
publication (the test clock holds the call that reads the time), disposal starts, and the frame is then let go; the
session is closed, holds no frame, and refuses snapshots. This scenario is tested by
`CameraSession_Dispose_FramePublishInFlight_NoFrameIsServedAfterwards`.

**CameraSession_Dispose_WhileWaiting_ThrowsObjectDisposed**: A waiting snapshot ends with an object-disposed exception
when the session is disposed. This scenario is tested by `CameraSession_Dispose_WhileWaiting_ThrowsObjectDisposed`.

**CameraSession_Dispose_AfterDispose_FramesIgnoredAndSnapshotFails**: A frame after disposal does no harm, the session
is not ready, snapshots fail, and a frame obtained earlier is still valid. This scenario is tested by
`CameraSession_Dispose_AfterDispose_FramesIgnoredAndSnapshotFails`.

**CameraSession_Snapshot_DeviceFaulted_ThrowsDisconnected**: After a device failure the snapshot throws the disconnected
exception with the failure as inner exception and in the message. This scenario is tested by
`CameraSession_Snapshot_DeviceFaulted_ThrowsDisconnected`.

**CameraSession_Snapshot_FaultWhileWaiting_ThrowsDisconnected**: A failure ends the wait of a snapshot. This scenario is
tested by `CameraSession_Snapshot_FaultWhileWaiting_ThrowsDisconnected`.

**CameraSession_Snapshot_FramesStop_ThrowsDisconnectedAfterStaleTimeout**: With a stale-frame limit of 100 milliseconds
a frame becomes stale; the snapshot reports a disconnected camera. This scenario is tested by
`CameraSession_Snapshot_FramesStop_ThrowsDisconnectedAfterStaleTimeout`.

**CameraSession_Statistics_FramesDuringAndAfterWarmUp_CountedAndAgeUnknownBeforeFirst**: A session with a one-hour
warm-up receives three frames that the warm-up discards; the frames are counted, no frame age is known, the session is
not ready, and the open time is the start time of the manual clock. This scenario is tested by
`CameraSession_Statistics_FramesDuringAndAfterWarmUp_CountedAndAgeUnknownBeforeFirst`.

**CameraSession_Statistics_ServedFrameThenDispose_AgeReportedThenFrozen**: Two frames are served and the manual clock
moves two seconds; the age is exactly two seconds and the count is two; after disposal a late frame is not counted and
the age is unknown. This scenario is tested by
`CameraSession_Statistics_ServedFrameThenDispose_AgeReportedThenFrozen`.

**CameraSession_Snapshot_FrameArrivedBeforeSnapshot_AgeCountsFromArrivalNotFromSnapshot**: A frame arrives at the start
of the manual clock and 230 ms pass before the snapshot; the age of the snapshot is exactly 230 ms and the capture time
is the start time, which shows that the age counts from the arrival and comes from the injected clock. This scenario is
tested by `CameraSession_Snapshot_FrameArrivedBeforeSnapshot_AgeCountsFromArrivalNotFromSnapshot`.

**CameraSession_Snapshot_CallerWorkAfterwards_AgeGrowsWithClockButCapturedAtIsFixed**: A real picture is snapshotted
(age zero), decoded, and 350 ms and then 270 ms pass on the manual clock; the age reads 350 ms and then 620 ms while
the capture time never moves, so the age grows with the work of the caller and with nothing else. This scenario is
tested by `CameraSession_Snapshot_CallerWorkAfterwards_AgeGrowsWithClockButCapturedAtIsFixed`.

**CameraSession_Snapshot_BurstThenNewFrame_ServesNewestWithAgeFromItsOwnArrival**: Three frames arrive 10 ms apart and
the snapshot is taken 5 ms after the last; it is the third frame, 5 ms old, captured 20 ms after the start (no backlog).
A fourth frame that arrives while the clock stands still is served with age zero. This scenario is tested by
`CameraSession_Snapshot_BurstThenNewFrame_ServesNewestWithAgeFromItsOwnArrival`.

**CameraFrame_ToImage_JpegFrame_ReturnsImageOfFrameSize** and **CameraFrame_ToImage_DamagedFrame_ThrowsInvalidData**: A
frame that holds a real JPEG decodes to independent images of its size; a frame of arbitrary bytes gives an invalid-data
exception. Each scenario is tested by the test of the same name.

**CameraFrame_Save_PngPath_WritesTheFrameAndReturnsItsSize**: A mid-gray 64x48 frame is saved to a PNG path; the result
carries the path, 64x48, the whole frame as region and source size, and a brightness near one half, and the file reads
back as 64x48. This scenario is tested by `CameraFrame_Save_PngPath_WritesTheFrameAndReturnsItsSize`.

**CameraFrame_Save_Extension_ChoosesTheFileFormat**: The same frame is saved as `.png`, `.PNG`, `.jpg`, `.jpeg`, and
`.bmp`; each file starts with the signature bytes of its format. This scenario is tested by
`CameraFrame_Save_Extension_ChoosesTheFileFormat`.

**CameraFrame_Save_WithOptions_AppliesRegionScaleAndGrid**: A 320x240 gradient frame is saved with the cells C3:D4, then
with a maximum size of 40, then with the grid; the results report the region in full-frame pixels, the scaled size, and
the full-frame size, the grid changes pixels but not the brightness. This scenario is tested by
`CameraFrame_Save_WithOptions_AppliesRegionScaleAndGrid`.

**CameraFrame_Save_UnsupportedExtension_ThrowsBeforeDecoding**: A frame of arbitrary bytes is saved to `.gif`, to a
blank path, to a null path, and with the invalid default grid; each is an argument error (never the invalid-data error
that a decode would give) and no file exists afterwards. This scenario is tested by
`CameraFrame_Save_UnsupportedExtension_ThrowsBeforeDecoding`.

**CameraFrame_SaveAll_SeveralOutputs_SavesEachWithItsOptionsAndChecksFirst**: One frame is saved as an overview, a
detail, and a whole-frame JPEG in one call; the descriptions come in order with each size and the frame size, no
picture is dark, and a bad extension in a later output means that no earlier file is written. This scenario is tested
by `CameraFrame_SaveAll_SeveralOutputs_SavesEachWithItsOptionsAndChecksFirst`.

**SavedImageInfo_IsDark_FollowsMeanBrightness**: Frames of gray level 0 and 200 are saved; the first is reported dark
and the second is not, in agreement with `CameraImage.IsDark`. This scenario is tested by
`SavedImageInfo_IsDark_FollowsMeanBrightness`.

**CameraFrame_Save_AnyOutcome_ReleasesTheFile**: A frame is saved twice to one name, a save with a region outside the
frame and a save of a damaged frame fail; afterwards the file opens exclusively, can be deleted, and no other file was
created. This scenario is tested by `CameraFrame_Save_AnyOutcome_ReleasesTheFile`.
