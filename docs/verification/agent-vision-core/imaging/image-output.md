### ImageOutput

#### Verification Approach

`ImageOutput` is verified with unit tests defined in `ImageOutputTests.cs`. The region and scale mathematics
(`ImageRegion` and `ImageScale`) are pure and are tested with numbers and no picture, including the boundaries (exact
fit, one pixel, one pixel past the edge, the edge fractions 0 and 1) and the invalid input of each factory. The pipeline
(`ImageOutputOptions.Apply`) is tested with synthetic one-color pictures of known size and the real imaging library, and
the tests check the size of the result, the region and the frame size that it reports, that the source is not changed,
and that the options are checked before and during processing. Where the grid is drawn is the subject of the
*GridOverlay* verification, so these tests only check that drawing it does not change the size.

#### Test Environment

N/A - standard test environment. The tests need no files, no camera, and no network.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A pixel rectangle that fits is returned unchanged; one that reaches past the frame, has a negative position, or has no
  area is rejected with a message that names it.
- Fractions resolve on the real frame with both edges rounded (halves away from zero), a fraction of one ends exactly at
  the frame edge, a region has at least one pixel, and fractions that are not finite or lie outside the frame are
  rejected.
- Cells resolve to the pixels of the full frame, also at the frame edge, against the grid that is given; a cell that is
  not in the grid and text that is not a cell are rejected.
- A maximum size brings the longer side to the maximum, keeps the aspect ratio, never gives a side below one pixel, and
  never enlarges; a factor scales both sides with a floor of one pixel; values outside the ranges are rejected.
- The pipeline selects the region, then scales it, then draws the grid; it returns an independent picture, the frame
  size, and the full-frame region; the source frame is not changed; invalid options are rejected.
- The brightness of a rendered picture is that of the part it shows (a black half and a white half of one frame give 0
  and 1), and it is the same with and without the grid.

#### Test Scenarios

**ImageRegion_Resolve_PixelsThatFit_AreUnchanged**, **ImageRegion_Resolve_PixelsPastTheEdge_ThrowsWithMessage**, and
**ImageRegion_FromPixels_InvalidRectangle_ThrowsWithMessage**: Rectangles that exactly fit, touch the last pixel, or lie
in the middle are returned unchanged; rectangles that reach one pixel past the edge are rejected when resolved, and
rectangles with a negative position or no area are rejected when created, with the rectangle (and the frame) in the
message. Each scenario is tested by the test of the same name.

**ImageRegion_Resolve_Fractions_RoundBothEdges** and **ImageRegion_FromFractions_InvalidValues_ThrowsOutOfRange**:
`0,0,1,1` is the whole frame, quarters and halves give exact pixels, the odd sizes 101x75 round at both edges
(`51,38,50,37`), `0.7` plus `0.3` is accepted despite binary rounding, tiny and edge fractions give at least one pixel
inside the frame, and fractions that overflow, are zero, negative, NaN, or infinite are rejected. Each scenario is
tested by the test of the same name.

**ImageRegion_Resolve_Cells_AreFullFramePixels**, **ImageRegion_Resolve_Cells_UseTheGivenGrid**,
**ImageRegion_Validate_CellOutsideGrid_ThrowsWithMessage**, and
**ImageRegion_FromCells_InvalidText_ThrowsArgumentException**: `A1`, `H6`, `c3`, `C3:D4`, the reversed `D4:C3`, and the
whole grid resolve to the expected pixels of a 640x480 frame, another grid gives its own cells, a cell outside the grid
is found by `Validate` without a frame and by `Resolve`, and text that is not a cell is rejected. Each scenario is
tested by the test of the same name.

**ImageRegion_Resolve_EmptyFrame_Throws** and **ImageRegion_ToString_EachKind_UsesCommandLineForm**: A frame without
area is rejected, and each kind of region is written the way the command line takes it. Each scenario is tested by the
test of the same name.

**ImageScale_Resolve_MaxSize_FitsLongerSideAndKeepsAspect**, **ImageScale_Resolve_MaxSize_NeverEnlarges**, and
**ImageScale_Resolve_Factor_ScalesBothSides**: Landscape, portrait, square, and extreme aspect pictures (8000x10) are
fitted to the maximum with at least one pixel on each side; a picture that is equal to or smaller than the maximum keeps
its size; factors give half, a quarter, one, and the floor of one pixel. Each scenario is tested by the test of the same
name.

**ImageScale_FromMaxSize_OutsideRange_ThrowsOutOfRange**, **ImageScale_FromMaxSize_Limit_IsAccepted**,
**ImageScale_FromFactor_OutsideRange_ThrowsOutOfRange**, **ImageScale_Resolve_EmptyPicture_Throws**, and
**ImageScale_ToString_EachKind_UsesCommandLineForm**: A maximum of 0, a negative one, and 8193 are rejected, and 8192 is
accepted; factors of 0, negative, above 1, NaN, and infinity are rejected; a picture without area is rejected; each
scale is written the way the command line takes it. Each scenario is tested by the test of the same name.

**ImageOutputOptions_Apply_None_ReturnsIndependentCopyOfTheFrame**: Applying no options gives the whole frame as an
independent copy that is still usable after the source is disposed. This scenario is tested by
`ImageOutputOptions_Apply_None_ReturnsIndependentCopyOfTheFrame`.

**ImageOutputOptions_Apply_CellRangeAndMaxSize_SelectsRegionThenScales** and
**ImageOutputOptions_Apply_FractionsAndFactor_ScalesTheRegion**: The cells `B2:C3` of a 640x480 frame at a maximum of
100 give a 100x100 picture, and the central half at a factor of 0.5 gives 160x120, each with the full-frame region and
the frame size reported; the scale applies to the region and not to the frame. Each scenario is tested by the test of
the same name.

**ImageOutputOptions_Apply_PixelCrop_ReturnsTheRegionSize** and
**ImageOutputOptions_Apply_CropPastTheFrame_ThrowsWithMessage**: A pixel crop gives a picture of its size; one that
reaches past the real frame is rejected and the message names the crop and the frame. Each scenario is tested by the
test of the same name.

**ImageOutputOptions_Apply_GridWithRegionAndScale_KeepsOutputSizeAndSource**: With the grid on, the size is that of the
region and scale, the region is the full-frame cell, and the pixels of the source are the same before and after. This
scenario is tested by `ImageOutputOptions_Apply_GridWithRegionAndScale_KeepsOutputSizeAndSource`.

**ImageOutputOptions_Validate_CellOutsideGrid_ThrowsAndLargerGridAccepts**,
**ImageOutputOptions_Validate_DefaultStructGrid_ThrowsArgumentException**,
**ImageOutputOptions_Apply_GridOnTinyFrame_Throws**, **ImageOutputOptions_Apply_NullOrDisposedSource_Throws**, and
**RenderedImage_Dispose_DisposesThePicture**: Options are checked without a frame; a grid on a frame with fewer pixels
than cells is rejected with the frame and the grid in the message; a missing or disposed frame is rejected; disposing
the result disposes the picture and a second disposal does nothing. Each scenario is tested by the test of the same
name.

**ImageOutputOptions_Apply_CellsOfDarkAndBrightHalf_ReportTheirOwnBrightness**: On a 160x120 frame whose left half is
black and whose right half is white, the cells `A1:D6` give a brightness of 0 and are very dark, the cells `E1:H6` give
1 and are not, and the whole frame gives 0.5. This scenario is tested by the test of the same name.

**ImageOutputOptions_Apply_GridOverDarkFrame_BrightnessIgnoresTheGrid**: A black frame scaled to 320 pixels measures 0
with and without the grid, although the grid makes the saved picture brighter. This scenario is tested by the test of
the same name.

**ImageRegion_TryGet_EachKind_ReportsOnlyItsOwnRepresentation** and
**ImageScale_TryGet_EachKind_ReportsOnlyItsOwnRepresentation**: A region made from pixels, from fractions, and from
cells (typed `d4:c3`) reports exactly that representation, with the values it was made from (cells normalized to
`C3:D4`), and refuses the other two; a maximum-size scale and a factor scale do the same. The daemon client relies on
this to send a region and a scale the way they were named. Each scenario is tested by the test of the same name.

**ImageOutputOptions_Apply_GridWithRegionAndScale_DrawsGridOnTheScaledPicture**: The cells `C3:F5` of a 640x480 frame
whose colors differ by position, scaled to 160x120, with the grid, are pixel for pixel the picture that cropping,
scaling, and then drawing the grid by hand gives, and differ from the scaled picture without a grid; this fixes the
order of the pipeline. This scenario is tested by the test of the same name.
