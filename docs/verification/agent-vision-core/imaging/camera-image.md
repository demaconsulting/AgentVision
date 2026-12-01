### CameraImage

#### Verification Approach

`CameraImage` is verified with unit tests defined in `CameraImageTests.cs`. The unit wraps CanvasNet, which is the thing
it uses, so the tests run the real CanvasNet on synthetic pictures, save to streams and to a temporary folder, and read
the result back with CanvasNet's own codecs. Tests whose names contain `RealCanvasNet` are also the evidence for the
crop, encode, resize, and draw functions of the CanvasNet OTS item (see *CanvasNet Verification*). No camera hardware is
involved.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A crop has the size and the pixels of the region, and the whole picture is a valid region.
- A region that is outside the picture, has no area, or has a negative position is rejected, and the message names the
  region and the size.
- A crop is independent of its source.
- A picture scaled to a size has that size, with each pixel the average of the pixels it covers when it shrinks, and an
  unchanged size gives an exact copy; a size below 1 or above 8192 is rejected with a message that names it.
- The grid is drawn on a copy: the source is unchanged, lines are drawn on the cell boundaries, a label has a light fill
  and a dark outline, and a visible region outside the frame or a frame smaller than the grid is rejected.
- Each supported extension (in any letter case) writes a file that loads again with the same size; PNG keeps exact
  pixels; each stream format writes its signature.
- The mean brightness of a picture of one gray level is that level over 255, the luminance weights are those of Rec.
  601, the measure repeats exactly, and a mean below 8% of full scale is very dark.
- An unsupported extension is rejected with a message that lists the supported ones, and nothing is written.

#### Test Scenarios

**CameraImage_Decode_Frame_ReportsSize**: A JPEG frame of 64x48 decodes to an image of that size. This scenario is
tested by `CameraImage_Decode_Frame_ReportsSize`.

**CameraImage_Crop_RealCanvasNet_CopiesRegion**: A region away from the origin is cropped from a gradient; the size and
the pixels at two positions are those of the source at the region's position. This scenario is tested by
`CameraImage_Crop_RealCanvasNet_CopiesRegion`.

**CameraImage_Crop_ExactlyTheImage_ReturnsWholeImage**: A region equal to the picture is accepted. This scenario is
tested by `CameraImage_Crop_ExactlyTheImage_ReturnsWholeImage`.

**CameraImage_Crop_OutsideImage_ThrowsWithMessage**: Regions past the right edge, past the bottom edge, and starting at
the right edge are rejected; the message contains the region as `x,y,width,height` and the size of the picture. This
scenario is tested by `CameraImage_Crop_OutsideImage_ThrowsWithMessage`.

**CameraImage_Crop_ZeroSizeOrNegative_ThrowsArgumentOutOfRange**: Regions with a zero or negative width or height and
regions with a negative origin are rejected. This scenario is tested by
`CameraImage_Crop_ZeroSizeOrNegative_ThrowsArgumentOutOfRange`.

**CameraImage_Crop_Result_IsIndependentOfSource**: After the source is disposed, the crop is still complete, and the
source can no longer be used. This scenario is tested by `CameraImage_Crop_Result_IsIndependentOfSource`.

**CameraImage_Crop_RealCanvasNet_RejectsOutside**: CanvasNet itself rejects a region past the edge and a region without
area. This scenario is tested by `CameraImage_Crop_RealCanvasNet_RejectsOutside`.

**CameraImage_Scale_RealCanvasNet_DownscalesToRequestedSize**: A picture of alternating black and white columns is
scaled to 4x2; the size is the requested one and a pixel is the average of the columns it covers. This scenario is
tested by `CameraImage_Scale_RealCanvasNet_DownscalesToRequestedSize`.

**CameraImage_Scale_RealCanvasNet_KeepsSizeWhenUnchanged**: A picture scaled to its own size has every pixel unchanged.
This scenario is tested by `CameraImage_Scale_RealCanvasNet_KeepsSizeWhenUnchanged`.

**CameraImage_Scale_Result_IsIndependentOfSource** and **CameraImage_Scale_InvalidSize_ThrowsWithMessage**: After the
source is disposed the scaled picture is complete and the source can no longer be scaled; sizes of zero, a negative
size, and 8193 are rejected with the size in the message. Each scenario is tested by the test of the same name.

**CameraImage_DrawGrid_ReturnsIndependentCopy**, **CameraImage_DrawGrid_RegionOutsideFrame_ThrowsWithMessage**, and
**CameraImage_DrawGrid_InvalidInput_Throws**: The source is not changed by drawing and the result outlives it; regions
that are negative, empty, or past the frame are rejected with the region and the frame in the message; a frame smaller
than the grid, a disposed image, and the invalid default grid are rejected. Each scenario is tested by the test of the
same name.

**CameraImage_DrawGrid_RealCanvasNet_ChangesOnlyLinePixels** and
**CameraImage_DrawGrid_RealCanvasNet_DrawsOutlinedLabel**: On a gray 100x100 picture with a 2x2 grid, pixels on the two
lines change and pixels inside the cells (away from the labels) do not, and the label of the first cell has a nearly
white fill and a nearly black outline. Each scenario is tested by the test of the same name.

**CameraImage_MeasureBrightness_SolidGray_IsLevelOverFullScale** and
**CameraImage_MeasureBrightness_PrimaryColors_UseLuminanceWeights**: Pictures of one gray level, from a single pixel to
321x77, measure that level over 255 (a small picture is read pixel by pixel, a large one is sampled), and pure red,
green, and blue measure 0.299, 0.587, and 0.114. Each scenario is tested by the test of the same name.

**CameraImage_MeasureBrightness_HalfBlackHalfWhite_IsHalfAndRepeatable**: A picture whose left half is black and whose
right half is white measures 0.5 at 10x4 and at 640x360, and a second measurement gives the same value. This scenario
is tested by `CameraImage_MeasureBrightness_HalfBlackHalfWhite_IsHalfAndRepeatable`.

**CameraImage_MeasureBrightness_DisposedImage_ThrowsObjectDisposed**: Measuring a disposed image fails with an
object-disposed exception. This scenario is tested by the test of the same name.

**CameraImage_IsDark_Brightness_IsBelowEightPercent**: 0, 0.02, and 0.0799 are very dark, 0.08, 0.2, 1, and a value that
is not a number are not, and the threshold is 0.08. This scenario is tested by the test of the same name.

**CameraImage_Save_Path_RealCanvasNet_RoundTrips**: Files named `.png`, `.jpg`, `.jpeg`, `.bmp`, `.PNG`, and `.JpG` are
written and load again with the same size. This scenario is tested by `CameraImage_Save_Path_RealCanvasNet_RoundTrips`.

**CameraImage_Save_Png_RealCanvasNet_KeepsExactPixels**: A saved PNG holds the exact pixels. This scenario is tested by
`CameraImage_Save_Png_RealCanvasNet_KeepsExactPixels`.

**CameraImage_Save_Stream_RealCanvasNet_WritesFormatSignature**: Each stream format starts with the signature of its
file type. This scenario is tested by `CameraImage_Save_Stream_RealCanvasNet_WritesFormatSignature`.

**CameraImage_Save_UnknownExtension_ThrowsListingSupported**: Files named `.gif`, `.tiff`, without an extension, and
with a dot only are rejected, the message lists `.png`, `.jpg`, and `.bmp`, and no file is created. This scenario is
tested by `CameraImage_Save_UnknownExtension_ThrowsListingSupported`.

**CameraImage_Save_MissingFolder_ThrowsDirectoryNotFound**,
**CameraImage_Save_NullArguments_ThrowsArgumentNullException**, and
**CameraImage_Save_UndefinedFormat_ThrowsArgumentOutOfRange**: A path in a folder that does not exist, null arguments,
and an undefined format value are rejected with the documented exceptions. Each scenario is tested by the test of the
same name.

**CameraImage_TryGetFormat_Path_ReportsSupport**: Supported extensions in any letter case have a format; other
extensions, a name without extension, an empty path, and null do not. This scenario is tested by
`CameraImage_TryGetFormat_Path_ReportsSupport`.

**CameraImage_Dispose_Twice_IsHarmlessAndImageIsUnusable**: A second disposal does nothing, and use after disposal gives
an object-disposed exception. This scenario is tested by `CameraImage_Dispose_Twice_IsHarmlessAndImageIsUnusable`.

**CameraImage_Dispose_SizeProperties_StayAvailableAfterDisposal**: After disposal `Width` and `Height` still report the
size, while a crop gives an object-disposed exception. This scenario is tested by
`CameraImage_Dispose_SizeProperties_StayAvailableAfterDisposal`.
