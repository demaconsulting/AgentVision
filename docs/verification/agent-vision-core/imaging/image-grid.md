### ImageGrid

#### Verification Approach

`ImageGrid` is verified with unit tests defined in `ImageGridTests.cs`. The unit is arithmetic and text handling with no
dependency, so nothing is mocked and no picture or imaging library is needed: the tests call the unit with plain numbers
and strings. Cell bounds are checked on frames that divide evenly (640x480) and on frames that do not (100x75, 641x479,
1921x1081), where the exact pixels of cells are asserted and the tiling of the whole grid is checked cell by cell.

#### Test Environment

N/A - standard test environment. The tests need no files, no camera, and no network.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Grids of 1 to 26 columns and rows are accepted and anything outside is rejected; the default grid is 8x6.
- Grid sizes are read in either letter case, and every malformed text (signs, spaces, extra parts, overflow, numbers
  outside the range) is refused, with a message that states the accepted form.
- Cells are named from `A1` to `Z26`; cell texts are read in either letter case, and malformed cells (reversed order,
  `A0`, `AA1`, `A27`, leading zeros, signs) are refused.
- A range is normalized to its top-left and bottom-right corner whichever corners were written.
- On every tested frame size the cells tile the frame exactly: the first cell starts at 0, each cell starts where the
  previous one ends, and the last ends at the width and the height, with at least one pixel in every cell.
- A cell outside the grid and a frame smaller than the grid are rejected with a message that names them.

#### Test Scenarios

**ImageGrid_Default_IsEightBySix**: The default grid has 8 columns and 6 rows and is written `8x6`. This scenario is
tested by `ImageGrid_Default_IsEightBySix`.

**ImageGrid_Constructor_Limits_AcceptsOneToTwentySix**: Grids of 1x1 and 26x26 are accepted; 0 and 27 columns or rows,
and a negative number, are rejected. This scenario is tested by `ImageGrid_Constructor_Limits_AcceptsOneToTwentySix`.

**ImageGrid_CellName_ColumnAndRow_ReturnsLetterAndNumber** and **ImageGrid_CellName_OutsideNamingRange_Throws**: The
names `A1`, `C3`, `H6`, `Z26`, and `A10` are produced from zero-based indexes, and indexes that cannot be named are
rejected. Each scenario is tested by the test of the same name.

**ImageGrid_TryParse_ValidText_ReturnsGrid** and **ImageGrid_TryParse_InvalidText_ReturnsFalse**: `8x6`, `8X6`, `1x1`,
`26x26`, and `08x6` are read; empty and missing text, a missing number, zero, 27, a second `x`, letters, signs, spaces,
a decimal point, and an overflowing number are refused, and `Parse` names the form `CxR` with an example. Each scenario
is tested by the test of the same name.

**ImageGrid_TryParseCell_ValidText_ReturnsCell** and **ImageGrid_TryParseCell_InvalidText_ReturnsFalse**: Cells are read
in either letter case with their canonical name; reversed order, row 0, a leading zero, two letters, row 27, a missing
row, and signs are refused. Each scenario is tested by the test of the same name.

**ImageGrid_TryParseCellRange_ValidText_ReturnsNormalizedRange** and
**ImageGrid_TryParseCellRange_InvalidText_ReturnsFalse**: One cell, two corners in either order (also the other
diagonal), and a block of one cell are read and normalized; a missing corner, three corners, another separator, and a
doubled colon are refused, and `ParseCellRange` gives an example of each accepted form. Each scenario is tested by the
test of the same name.

**ImageGrid_Contains_Cell_IsTrueOnlyInsideTheGrid**: The corner cells of the 8x6 grid exist and the cells next to them
do not. This scenario is tested by `ImageGrid_Contains_Cell_IsTrueOnlyInsideTheGrid`.

**ImageGrid_GetCellBounds_EvenFrame_ReturnsEqualCells**: On 640x480 the first, an inner, and the last cell are 80x80
pixels at the expected positions. This scenario is tested by `ImageGrid_GetCellBounds_EvenFrame_ReturnsEqualCells`.

**ImageGrid_GetCellBounds_UnevenFrame_TilesTheFrameExactly** and
**ImageGrid_GetCellBounds_UnevenFrame_UsesFloorOfTheEdges**: On frames that do not divide evenly the cells tile the
frame with no gap and no overlap, and on 100x75 the cells are 12 or 13 pixels with the edges at the floor of the exact
edges. Each scenario is tested by the test of the same name.

**ImageGrid_GetRange_Block_IsTheUnionOfItsCells** and **ImageGrid_GetCellBounds_CustomGrid_UsesItsOwnCells**: A block
runs from the first cell's top-left to the last cell's bottom-right, and another grid size gives that grid's own cells.
Each scenario is tested by the test of the same name.

**ImageGrid_GetRange_CellOutsideGrid_ThrowsWithMessage**: `H7`, `I1`, and `A1:H7` are rejected in the 8x6 grid, and the
message names the cell and the grid. This scenario is tested by `ImageGrid_GetRange_CellOutsideGrid_ThrowsWithMessage`.

**ImageGrid_GetCellBounds_FrameSmallerThanGrid_Throws**: A frame with fewer pixels than cells is rejected in either
direction, and a frame of exactly 8x6 gives one pixel per cell. This scenario is tested by
`ImageGrid_GetCellBounds_FrameSmallerThanGrid_Throws`.

**ImageGrid_GetCellBounds_DefaultStruct_ThrowsInvalidOperation**: The default value of the struct is refused instead of
dividing by zero. This scenario is tested by `ImageGrid_GetCellBounds_DefaultStruct_ThrowsInvalidOperation`.

**ImageGrid_GetRange_ReversedCorners_IsTheSameBlockAsNormalized**: The block `C3:D4` built with each combination of
swapped corners gives the rectangle of the parsed text, with a positive size. This scenario is tested by
`ImageGrid_GetRange_ReversedCorners_IsTheSameBlockAsNormalized`.
