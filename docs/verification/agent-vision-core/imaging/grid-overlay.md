### GridOverlay

#### Verification Approach

`GridOverlay` is internal and is verified through the operations that reach it, `CameraImage.DrawGrid` and
`ImageOutputOptions.Apply`, with unit tests defined in `GridOverlayTests.cs`. The unit draws with the real CanvasNet, so
the tests use synthetic one-color pictures and observe the result: they read the pixels back (through a lossless PNG
copy) and compare them with the source, which shows exactly which pixels were drawn on. They assert structure and never
exact antialiased values: pixels on a known grid line differ from the source, pixels between the lines are identical, no
pixel on the border of the picture changes, and a label region contains both a light fill and a dark outline. Because
the lines and labels are located by arithmetic on cell boundaries, the tests choose positions that are far from the
labels or the lines that they do not examine. Tests whose names contain `RealCanvasNet` in `CameraImageTests.cs` are the
evidence for the draw function of the CanvasNet OTS item (see *CanvasNet Verification*). No camera hardware is involved.

#### Test Environment

N/A - standard test environment. The tests need no files, no camera, and no network. The font is bundled with CanvasNet,
so the tests do not depend on the fonts of the machine.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Drawing the grid keeps the size of the picture.
- On dark, medium, and light pictures, pixels on vertical and horizontal grid lines differ from the source, and pixels
  inside the cells (away from the labels) are identical.
- No line is drawn on the border of the picture.
- With a region, only the boundaries strictly inside it are drawn, at the position that the boundary has in the picture;
  the same holds when the region is scaled.
- Labels are drawn at the top-left of each cell with a light fill and a dark outline, carry the names of the full frame
  (the pictures of cells `C3` and `D4` differ), are left out when the cell is too small, and then the lines remain.
- A grid of one cell has no line, and the overlay never covers most of the picture.

#### Test Scenarios

**GridOverlay_Draw_WholeFrame_KeepsDimensions**: A 640x480 picture has the same size after the grid is drawn. This
scenario is tested by `GridOverlay_Draw_WholeFrame_KeepsDimensions`.

**GridOverlay_Draw_GridLines_ChangePixelsOnTheLinesOnly**: On black, gray, and white pictures, pixels at several
vertical and horizontal grid lines (at 80, 240, and 560, and at 80, 240, and 400) differ from the source on both sides
of the line, and a pixel inside each of the 48 cells, away from the lines and the label, is unchanged. This scenario is
tested by `GridOverlay_Draw_GridLines_ChangePixelsOnTheLinesOnly`.

**GridOverlay_Draw_PictureBorder_HasNoLine**: Pixels along the four borders and at the corners are unchanged. This
scenario is tested by `GridOverlay_Draw_PictureBorder_HasNoLine`.

**GridOverlay_Draw_CellLabel_IsOutlinedText**: At the top-left of cell `C3` of a gray picture some pixels changed, some
are nearly white (the fill), and some are nearly black (the outline). This scenario is tested by
`GridOverlay_Draw_CellLabel_IsOutlinedText`.

**GridOverlay_Draw_Region_DrawsOnlyInnerLinesAtMappedPositions**: For the cells `B2:C3`, a row and a column of the
picture that avoid the labels show changed pixels only within a few pixels of the one inner boundary at 80, and none at
the picture border. This scenario is tested by `GridOverlay_Draw_Region_DrawsOnlyInnerLinesAtMappedPositions`.

**GridOverlay_Draw_ScaledRegion_MapsLinesToTheScaledPicture**: The same region scaled to 80 pixels has its inner line
at 40. This scenario is tested by `GridOverlay_Draw_ScaledRegion_MapsLinesToTheScaledPicture`.

**GridOverlay_Draw_RegionOfOneCell_LabelsWithTheFullFrameName**: The pictures of cells `C3` and `D4` each carry a label
(the region has no inner line) and the labels differ, so the label is the name in the full frame and not the name in the
region. This scenario is tested by `GridOverlay_Draw_RegionOfOneCell_LabelsWithTheFullFrameName`.

**GridOverlay_Draw_TinyCells_OmitLabelsButKeepLines**: On a 20x20 picture with a 2x2 grid the cells are too small for a
label; every changed pixel lies within two pixels of the lines at 10. This scenario is tested by
`GridOverlay_Draw_TinyCells_OmitLabelsButKeepLines`.

**GridOverlay_Draw_SingleCellGrid_HasNoLines**: A grid of one cell draws only its label; the center and the left border
are unchanged. This scenario is tested by `GridOverlay_Draw_SingleCellGrid_HasNoLines`.

**GridOverlay_Draw_SmallFrame_DoesNotCoverThePicture**: On a 320x240 picture with cells of 40 pixels fewer than half of
the pixels change. This scenario is tested by `GridOverlay_Draw_SmallFrame_DoesNotCoverThePicture`.

**GridOverlay_Draw_BoundaryOnePixelFromEdge_LeavesTheBorderUntouched**: A strip of the frame that starts one pixel
before a cell boundary (vertical and horizontal) is drawn on; the pixel next to the border has the line, and no pixel of
the outermost ring changed. This scenario is tested by
`GridOverlay_Draw_BoundaryOnePixelFromEdge_LeavesTheBorderUntouched`.

**GridOverlay_Draw_WholeFrame_ChangesOnlyPixelsNearTheBoundariesAndLabels**: On a 640x480 picture every pixel along the
whole length of every boundary changed (the lines are complete), and every changed pixel lies within two pixels of a
boundary or in the label corner of a cell. This scenario is tested by
`GridOverlay_Draw_WholeFrame_ChangesOnlyPixelsNearTheBoundariesAndLabels`.

**GridOverlay_Draw_LargeFrame_RealCanvasNet_ChangesOnlyWideLineAndLabelPixels**: The same check on a 1280x960 picture,
where the strokes are 2.4 times as wide. This scenario is tested by
`GridOverlay_Draw_LargeFrame_RealCanvasNet_ChangesOnlyWideLineAndLabelPixels`.

**GridOverlay_Draw_RegionOfOneCell_LabelIsIdenticalToTheFullFrameLabel**: The close-up of the cells C3, D4, and H6 of a
320x240 frame has, in the corner of the cell where the label sits, exactly the pixels that the whole picture has for
that cell, so the text is the full-frame name and not the name in the region. This scenario is tested by
`GridOverlay_Draw_RegionOfOneCell_LabelIsIdenticalToTheFullFrameLabel`.
