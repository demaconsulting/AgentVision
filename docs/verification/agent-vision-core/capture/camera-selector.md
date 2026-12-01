### CameraSelector

#### Verification Approach

`CameraSelector` is verified with unit tests defined in `CameraSelectorTests.cs`. The unit is a set of pure functions,
so the tests give it plain camera descriptions (a list of three cameras that looks like a Windows machine: one camera
that two backends report, with its alternative, a second camera, and a camera whose name is a number) and plain format
lists, and nothing is mocked. No camera, source, or capture library is involved.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A number selects by position, an identifier selects exactly, and a name selects without regard to letter case.
- A number that is out of range is never read as a name.
- A name gives the listed camera with its alternatives; the identifier of a backend entry gives exactly that entry; a
  name that two cameras share is rejected with advice.
- A selector without a match gives a message that lists every available camera, or says that none is available.
- The default format, the nearest format for a request, and the rate rules are as designed, and a format that cannot be
  converted is never chosen.

#### Test Scenarios

**CameraSelector_SelectCamera_Index_ReturnsCameraAtIndex**: The selector `1` returns the second camera. This scenario
is tested by `CameraSelector_SelectCamera_Index_ReturnsCameraAtIndex`.

**CameraSelector_SelectCamera_IndexOutOfRange_ThrowsNotFoundAndIgnoresName**: The selector `7` is out of range of three
cameras, one of which is named "7"; a not-found exception is thrown. This scenario is tested by
`CameraSelector_SelectCamera_IndexOutOfRange_ThrowsNotFoundAndIgnoresName`.

**CameraSelector_SelectCamera_Id_ReturnsCamera**: An exact identifier returns its camera. This
scenario is tested by `CameraSelector_SelectCamera_Id_ReturnsCamera`.

**CameraSelector_SelectCamera_BackendEntryId_ReturnsThatEntryWithoutAlternatives**: The identifiers of the preferred
entry and of the alternative of the desk camera each return that entry alone, with no alternatives and with the key of
the desk camera. This scenario is tested by
`CameraSelector_SelectCamera_BackendEntryId_ReturnsThatEntryWithoutAlternatives`.

**CameraSelector_SelectCamera_Name_IsCaseInsensitive**: A name in other letter case with surrounding blanks returns its
camera. This scenario is tested by `CameraSelector_SelectCamera_Name_IsCaseInsensitive`.

**CameraSelector_SelectCamera_NameOfGroupedCamera_ReturnsPreferredEntry**: The name of a camera that Media Foundation
and DirectShow both report returns the listed camera, the Media Foundation entry with the DirectShow entry as its
alternative. This scenario is tested by `CameraSelector_SelectCamera_NameOfGroupedCamera_ReturnsPreferredEntry`.

**CameraSelector_SelectCamera_NameSharedByTwoCameras_ThrowsWithGuidance**: Two different cameras share a name; an
argument exception whose message gives the index and identifier of each is thrown. This scenario is tested by
`CameraSelector_SelectCamera_NameSharedByTwoCameras_ThrowsWithGuidance`.

**CameraSelector_SelectCamera_Unknown_MessageListsAvailable**: An unknown selector gives a not-found exception whose
message lists the three cameras with index, name, and backend. This scenario is tested by
`CameraSelector_SelectCamera_Unknown_MessageListsAvailable`.

**CameraSelector_SelectCamera_NoCameras_MessageSaysNone**: With no camera the message says that none is available. This
scenario is tested by `CameraSelector_SelectCamera_NoCameras_MessageSaysNone`.

**CameraSelector_SelectCamera_EmptyOrNull_ThrowsArgumentException**: An empty selector, a null selector, and a null list
are rejected. This scenario is tested by `CameraSelector_SelectCamera_EmptyOrNull_ThrowsArgumentException`.

**CameraSelector_SelectFormat_NoRequest_PrefersHighestResolutionJpeg**: Of 4K in two pixel formats, full HD, and VGA,
the 4K JPEG is chosen: the highest resolution, in the compressed format, with no upper limit. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_PrefersHighestResolutionJpeg`.

**CameraSelector_SelectFormat_NoRequest_SkipsFormatsBelowMinimumRate**: 4K at 5 frames per second loses to full HD at
30. This scenario is tested by `CameraSelector_SelectFormat_NoRequest_SkipsFormatsBelowMinimumRate`.

**CameraSelector_SelectFormat_NoRequest_ResolutionBeatsHigherRate**: Full HD at 60 frames per second loses to 4K at 30,
because the resolution counts before the rate once the rate is high enough. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_ResolutionBeatsHigherRate`.

**CameraSelector_SelectFormat_NoRequest_FifteenFpsIsEnoughAndJustBelowIsNot**: 4K at exactly 15 frames per second is
chosen over VGA at 30, and 4K at 14.9 is not. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_FifteenFpsIsEnoughAndJustBelowIsNot`.

**CameraSelector_SelectFormat_NoRequest_SameResolutionPrefersHigherRateThenJpeg**: At one resolution the highest frame
rate wins, and at the same rate JPEG wins over YUYV. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_SameResolutionPrefersHigherRateThenJpeg`.

**CameraSelector_SelectFormat_NoRequest_OnlySlowFormats_HighestRateWins**: When no format reaches 15 frames per second
the highest rate wins, and the larger size among equal rates. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_OnlySlowFormats_HighestRateWins`.

**CameraSelector_SelectFormat_NoRequest_UnknownRate_CountsAsFastEnough**: A format whose rate is not reported counts as
fast enough, so that its larger size is chosen. This scenario is tested by
`CameraSelector_SelectFormat_NoRequest_UnknownRate_CountsAsFastEnough`.

**CameraSelector_SelectFormat_Only4kFormats_ChoosesHighestAtLeast15Fps**: A camera with only large sizes gets its
largest size that is fast enough, because there is no longer a size limit. This scenario is tested by
`CameraSelector_SelectFormat_Only4kFormats_ChoosesHighestAtLeast15Fps`.

**CameraSelector_SelectFormat_ExactRequest_ReturnsExact**, **CameraSelector_SelectFormat_AbsentSize_ReturnsNearest**,
**CameraSelector_SelectFormat_OnlyWidth_IgnoresHeight**, **CameraSelector_SelectFormat_Fps_PrefersNotBelowThenClosest**,
and **CameraSelector_SelectFormat_OnlyFps_KeepsDefaultSizePolicy**: The exact size is chosen when offered; the nearest
size when not; an unspecified height does not count; a requested rate prefers the closest rate that is not below it; a
rate request alone leaves the size to the default policy (the largest size that reaches the rate). Each scenario is
tested by the test of the same name.

**CameraSelector_SelectFormat_UnusableFormatsPresent_AreSkipped**: A larger 16-bit format is skipped for a usable one.
This scenario is tested by `CameraSelector_SelectFormat_UnusableFormatsPresent_AreSkipped`.

**CameraSelector_SelectFormat_NoUsableFormat_ThrowsOpenException**: A camera with only an unusable format, or with no
format, gives an open exception that names the camera. This scenario is tested by
`CameraSelector_SelectFormat_NoUsableFormat_ThrowsOpenException`.

**CameraSelector_SelectFormat_NullArguments_ThrowsArgumentNullException**: Null arguments are rejected. This scenario is
tested by `CameraSelector_SelectFormat_NullArguments_ThrowsArgumentNullException`.

**CameraSelector_SelectCamera_IndexBeyondIntegerRange_ThrowsNotFoundAndIgnoresName**: A selector of digits that does not
fit a 32-bit integer is an index that is out of range, also when a camera has exactly that name. This scenario is tested
by `CameraSelector_SelectCamera_IndexBeyondIntegerRange_ThrowsNotFoundAndIgnoresName`.

**CameraSelector_SelectFormat_AllRatesBelowRequest_ChoosesClosestBelow**: A request for 60 frames per second on a camera
whose fastest format is 30 gives that format, with and without a requested size, and does not fail. This scenario is
tested by `CameraSelector_SelectFormat_AllRatesBelowRequest_ChoosesClosestBelow`.
