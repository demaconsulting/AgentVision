### CameraSnapper

#### Verification Approach

`CameraSnapper` is verified with unit tests defined in `CameraSnapperTests.cs`. The tests use a hand-written camera
source that streams synthetic JPEG pictures by itself (or delivers nothing, or frames that are no picture), and a
temporary folder for the output files. The opener, the session, the selector, and the Imaging units are used as they
are. No camera hardware is involved. The tests check files with CanvasNet's own codecs, and check that the fake device
was disposed on every path.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A snap writes a file of the frame's size, or of the size that the region and scale give, and reports it with the size
  of the frame, the region in full-frame pixels, the camera, and the format.
- A camera whose preferred backend does not open, or opens and stays silent, is snapped through the next backend, the
  result names the backend that was used, and every device is released.
- A request that can be seen to fail without the camera fails before the source is asked to open anything.
- The camera is closed when the save fails, when no frame arrives, when the frame cannot be decoded, and when a crop
  does not fit the frame that was really delivered; fractions and cells are resolved against that real frame.
- The shared steps validate and check the pixel crop as the snapshot does, and the snapshot saves with the frame-save
  step, which reports the size of the saved picture, the frame, the region, and the brightness.
- The result reports the mean brightness of the saved picture: a very dark frame is below 8% of full scale, a lit frame
  is not, a region has the brightness of the part it shows, and the dark picture is saved.

#### Test Scenarios

**CameraSnapper_Snap_NullArguments_ThrowsArgumentNullException** and
**CameraSnapper_Constructor_Default_CreatesSnapper**: A null source and a null request are rejected; the default snapper
can be created without a camera. Each scenario is tested by the test of the same name.

**CameraSnapper_Snap_Valid_WritesImageAndReturnsResult**: A PNG of 64x48 is written, the result reports the path, the
size, the camera, and the format, and the device was disposed. This scenario is tested by
`CameraSnapper_Snap_Valid_WritesImageAndReturnsResult`.

**CameraSnapper_Snap_DarkOrBrightFrames_ReportsMeanBrightness**: Cameras that stream gray levels 0, 10, 200, and 255 are
snapped; the reported brightness is about the level over 255 (a JPEG frame is not exact), the levels 0 and 10 are very
dark, the others are not, and the file exists in every case. This scenario is tested by
`CameraSnapper_Snap_DarkOrBrightFrames_ReportsMeanBrightness`.

**CameraSnapper_Snap_RegionOfHalfDarkFrame_ReportsBrightnessOfTheRegion**: A camera whose frames are black on the left
and white on the right is snapped twice, keeping the left and the right half; the first result is very dark and the
second is not. This scenario is tested by `CameraSnapper_Snap_RegionOfHalfDarkFrame_ReportsBrightnessOfTheRegion`.

**CameraSnapper_Snap_WithCrop_SavesCroppedSize**: A crop of 16x12 gives a JPEG and a result of that size. This scenario
is tested by `CameraSnapper_Snap_WithCrop_SavesCroppedSize`.

**CameraSnapper_Snap_OutputOptions_ReportsSizeSourceAndRegion**: On a camera that delivers 320x240, each scenario of the
test table (no options, a pixel crop, fractions, one cell, a block of cells, a maximum size, a factor, the grid, a grid
of another size, and cells with a maximum size and the grid) saves a file of the expected size, and the result names the
frame (320x240) and the region of the frame in full-frame pixels. This scenario is tested by
`CameraSnapper_Snap_OutputOptions_ReportsSizeSourceAndRegion`.

**CameraSnapper_Snap_MaxSizeAboveFrameAndFactorOne_NeverEnlarges**: A maximum size above the frame and a factor of one
leave the 320x240 picture as it is. This scenario is tested by
`CameraSnapper_Snap_MaxSizeAboveFrameAndFactorOne_NeverEnlarges`.

**CameraSnapper_Snap_Grid_ChangesPixelsButNotSize**: The picture with the grid has the size of the picture without it
and differs from it in some pixels. This scenario is tested by `CameraSnapper_Snap_Grid_ChangesPixelsButNotSize`.

**CameraSnapper_Snap_RegionScaleGrid_CellNamesStableAcrossWaysToNameTheRegion**: The block of cells C3 to D4 (typed as
`d4:c3`), the same block as pixels, and the same block as fractions give a picture of the same size, region, and bytes
with a maximum size and the grid, because the grid belongs to the full frame; another block gives other bytes and its
own region. This scenario is tested by
`CameraSnapper_Snap_RegionScaleGrid_CellNamesStableAcrossWaysToNameTheRegion`.

**CameraSnapper_Snap_FrameLargerThanAnnounced_RegionResolvedAgainstRealFrame**: A camera announces 64x48 but delivers
128x96; the fractions apply to 128x96 and the result names that frame. This scenario is tested by
`CameraSnapper_Snap_FrameLargerThanAnnounced_RegionResolvedAgainstRealFrame`.

**CameraSnapper_Snap_UnknownCamera_ThrowsNotFoundAndWritesNothing**: An unknown camera is reported and no file is
written. This scenario is tested by `CameraSnapper_Snap_UnknownCamera_ThrowsNotFoundAndWritesNothing`.

**CameraSnapper_Snap_UnsupportedExtension_ThrowsBeforeOpen**, **CameraSnapper_Snap_EmptyOutputPath_ThrowsBeforeOpen**,
**CameraSnapper_Snap_MissingFolder_ThrowsBeforeOpen**, **CameraSnapper_Snap_CropOutsideFormat_ThrowsBeforeOpen**,
**CameraSnapper_Snap_CellOutsideGrid_ThrowsBeforeOpen**, and **CameraSnapper_Snap_InvalidOptions_ThrowsBeforeOpen**: A
`.gif` file, an empty path, a folder that does not exist, a crop that reaches past the 64x48 format, cell `I9` of the
8x6 grid, and a negative warm-up are each rejected with the documented exception, and the source was asked for nothing
(no camera list and no device) or, for the crop outside the format, was not asked to open a device. Each scenario is
tested by the test of the same name.

**CameraSnapper_Snap_CropOutsideDecodedFrame_ThrowsAndDisposesDevice**: A camera announces 640x480 but delivers 64x48; a
crop that fits the announcement is rejected against the real size, the device is disposed, and nothing is written. This
scenario is tested by `CameraSnapper_Snap_CropOutsideDecodedFrame_ThrowsAndDisposesDevice`.

**CameraSnapper_Snap_SaveFails_StillDisposesDevice**: The output path names an existing folder; the save fails and the
device is disposed. This scenario is tested by `CameraSnapper_Snap_SaveFails_StillDisposesDevice`.

**CameraSnapper_Snap_Timeout_StillDisposesDevice**: A camera that delivers no frame times out and the device is
disposed. This scenario is tested by `CameraSnapper_Snap_Timeout_StillDisposesDevice`.

**CameraSnapper_Snap_DamagedFrame_ThrowsInvalidDataAndDisposesDevice**: A camera that delivers bytes that are no picture
gives an invalid-data exception and the device is disposed. This scenario is tested by
`CameraSnapper_Snap_DamagedFrame_ThrowsInvalidDataAndDisposesDevice`.

**CameraSnapper_ValidateRequest_GoodAndBadRequests_AcceptedAndRejected**: The shared validation step accepts a good
request and gives the documented exceptions for an empty path, an unsupported extension, a cell outside the grid, and a
null request, without any camera. This scenario is tested by
`CameraSnapper_ValidateRequest_GoodAndBadRequests_AcceptedAndRejected`.

**CameraSnapper_CheckCropFitsFormat_CropInsideAndOutside_AcceptedAndRejected**: No crop and a crop that ends exactly at
the edge of the 64x48 format fit; a crop one pixel too far is rejected with a message that names the size. This
scenario is tested by `CameraSnapper_CheckCropFitsFormat_CropInsideAndOutside_AcceptedAndRejected`.

**Saving a frame**: The decode, apply-options, and save step is `CameraFrame.Save`; its scenarios are described in the
verification of CameraSession, and the requirement `AgentVisionCore-CameraSnapper-SharedSteps` is linked to
`CameraFrame_Save_WithOptions_AppliesRegionScaleAndGrid`. The scenarios of `Snap` below show that the snapshot saves
what the frame saves, including the rejection of a crop that does not fit the decoded frame.

**CameraSnapper_Snap_PixelCrop_TakesThePixelsOfItsPosition**: A 320x240 camera whose red grows from left to right and
green from top to bottom (the colors never repeat) is cropped at (200,100); the four corners of the picture have the
colors of their full-frame positions within what the JPEG of the frame loses. This scenario is tested by
`CameraSnapper_Snap_PixelCrop_TakesThePixelsOfItsPosition`.

**CameraSnapper_Snap_RegionScaleGrid_DrawsGridOverTheScaledRegion**: The cells `C3:D4` scaled to 60 pixels are snapped
with and without the grid; the changed pixels along a row and a column away from the labels are only around the one cell
boundary at 30, and the border is unchanged. This scenario is tested by
`CameraSnapper_Snap_RegionScaleGrid_DrawsGridOverTheScaledRegion`.

**CameraSnapper_Snap_PreferredBackendFails_UsesAlternativeAndReportsIt**: A camera that Media Foundation and DirectShow
report is snapped by name while Media Foundation fails to open; the picture is written, the result names the DirectShow
entry, and the one device was disposed. This scenario is tested by
`CameraSnapper_Snap_PreferredBackendFails_UsesAlternativeAndReportsIt`.

**CameraSnapper_Snap_PreferredBackendSilent_UsesAlternativeAndReleasesBoth**: Media Foundation opens but delivers no
frame within the first-frame timeout; the snap uses DirectShow, and both devices were disposed. This scenario is tested
by `CameraSnapper_Snap_PreferredBackendSilent_UsesAlternativeAndReleasesBoth`.

**CameraSnapper_Snap_PreferredBackendHasNoUsableFormat_UsesAlternativeWithoutOpeningPreferred**: Media Foundation
offers only a pixel format that cannot become a picture and DirectShow offers JPEG; a snap by name with a crop that fits
the DirectShow picture writes the picture, the result names DirectShow, and only the DirectShow device was opened. This
scenario is tested by
`CameraSnapper_Snap_PreferredBackendHasNoUsableFormat_UsesAlternativeWithoutOpeningPreferred`.

**CameraSnapper_Snap_CropFitsOnlyAlternativeBackend_UsesAlternative**: Media Foundation offers 64x48 and DirectShow
128x96; a crop that fits only the DirectShow picture is not rejected, the picture is written, and only the DirectShow
device was opened. This scenario is tested by `CameraSnapper_Snap_CropFitsOnlyAlternativeBackend_UsesAlternative`.

**CameraSnapper_Snap_CropFitsNoBackend_ThrowsBeforeOpen**: A crop wider than both pictures is rejected with the size of
the first backend, and no device was opened. This scenario is tested by
`CameraSnapper_Snap_CropFitsNoBackend_ThrowsBeforeOpen`.

**CameraSnapper_Snap_SeveralOutputs_AreMadeFromTheSameFrame**: A camera whose every frame has another level is snapped
with three outputs; one frame is reported, two outputs without options are the same bytes, and the scaled one is
smaller. This scenario is tested by `CameraSnapper_Snap_SeveralOutputs_AreMadeFromTheSameFrame`.

**CameraSnapper_Snap_BadOutputLists_AreRefusedBeforeOpen** and **CameraSnapper_Snap_OneBadOutput_WritesNoFile**: No
output, 17 outputs, the same file twice, and one crop that does not fit are refused before the camera is opened and
before a file is written. Each scenario is tested by the test of the same name.

**CameraSnapper_Snap_AllCameras_ComposesEveryCameraIntoOnePicture**: Two cameras are composed into one picture with a
scale, both are reported with their index, and both devices are disposed. This scenario is tested by
`CameraSnapper_Snap_AllCameras_ComposesEveryCameraIntoOnePicture`.

**CameraSnapper_Snap_AllCamerasWithRegionOrWithoutCameras_IsRefused**: A cell or a grid with `all` is refused before a
camera is touched, and a source without cameras is a not-found error. This scenario is tested by
`CameraSnapper_Snap_AllCamerasWithRegionOrWithoutCameras_IsRefused`.
