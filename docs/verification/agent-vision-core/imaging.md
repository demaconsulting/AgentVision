## Imaging

### Verification Approach

The `Imaging` subsystem is verified by integration tests defined in `ImagingSubsystemTests.cs`. Each test exercises the
frame decoder together with the camera image and, for the output options, the grid, region, scale, and overlay units,
and the real CanvasNet, with synthetic frames: JPEG and PNG files written by CanvasNet, and BMP files built by hand in
the layouts that FlashCap produces. Files that the tests save are written to a temporary folder and loaded again with
CanvasNet's own codecs. No camera hardware is involved.

### Test Environment

N/A - standard test environment. The tests create and delete a temporary folder.

### Acceptance Criteria

- All integration tests pass with zero failures.
- JPEG, PNG, 24-bit BMP, and 32-bit BMP frames become images of the right size.
- A JPEG frame without Huffman tables becomes an image.
- A crop has the size of the region.
- A maximum size and a factor shrink a frame with the aspect ratio kept, and a frame that is small enough is not
  enlarged.
- A region given in pixels, in fractions, and as cells selects the same area and reports it as a rectangle of full-frame
  pixels, with the size of the frame.
- Region, scale, and grid applied together give a picture of the scaled region whose file can be loaded again, with
  grid pixels drawn.
- A saved PNG and a saved JPEG can be loaded again with the size of the saved picture.

### Test Scenarios

**ImagingSubsystem_Decode_JpegBmpPngFrames_ProduceImages**: A JPEG, a PNG, a bottom-up 24-bit BMP, and a top-down 32-bit
BMP of the same 32x24 picture all decode to images of that size. This scenario is tested by
`ImagingSubsystem_Decode_JpegBmpPngFrames_ProduceImages`.

**ImagingSubsystem_Decode_JpegWithoutHuffmanTables_ProducesImage**: A JPEG from which every Huffman table segment was
removed decodes to an image of its size. This scenario is tested by
`ImagingSubsystem_Decode_JpegWithoutHuffmanTables_ProducesImage`.

**ImagingSubsystem_Crop_Region_ProducesCroppedImage**: A decoded frame is cropped to a region, and the crop has the size
of the region. This scenario is tested by `ImagingSubsystem_Crop_Region_ProducesCroppedImage`.

**ImagingSubsystem_Save_PngAndJpeg_CanBeReloaded**: A decoded and cropped frame is saved as `.png` and as `.jpg`, and
both files load again with the size of the crop. This scenario is tested by
`ImagingSubsystem_Save_PngAndJpeg_CanBeReloaded`.

**ImagingSubsystem_Scale_MaxSizeAndFactor_ShrinkButNeverEnlarge**: A decoded 640x480 frame is scaled to a maximum of 320
(320x240), by a factor of 0.25 (160x120), and to a maximum of 1000, which leaves it at 640x480. This scenario is tested
by `ImagingSubsystem_Scale_MaxSizeAndFactor_ShrinkButNeverEnlarge`.

**ImagingSubsystem_Region_PixelsFractionsAndCells_SelectTheSameArea**: The same area of a 640x480 frame is named by
pixels, by fractions, and by the cells `C3:D4`; each picture is 160x160 and reports the same full-frame rectangle and
frame size. This scenario is tested by `ImagingSubsystem_Region_PixelsFractionsAndCells_SelectTheSameArea`.

**ImagingSubsystem_Grid_RegionScaleAndOverlay_ProducesSavedPicture**: The cells `C3:D4` at a maximum of 100 with the
grid are saved as a PNG; the file is 100x100, the region reported is the full-frame rectangle of the cells, and the grid
changed pixels that the same region and scale without a grid leave alone. This scenario is tested by
`ImagingSubsystem_Grid_RegionScaleAndOverlay_ProducesSavedPicture`.

**ImagingSubsystem_Brightness_DarkAndLitFrames_AreToldApartWithAndWithoutGrid**: A nearly black and a lit 640x480 frame
are rendered scaled to 320 pixels, with and without the grid; the black frame is very dark both ways, the lit frame is
not, and the brightness of the rendered picture matches the measure of the frame. This scenario is tested by
`ImagingSubsystem_Brightness_DarkAndLitFrames_AreToldApartWithAndWithoutGrid`.
