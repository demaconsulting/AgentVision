### ImageGrid

![Imaging Structure](ImagingView.svg)

#### Purpose

`ImageGrid` is the grid of named cells that is laid over a whole camera frame, such as 8 columns by 6 rows with the
cells `A1` to `H6`. It gives an agent a shared vocabulary for "that part of the picture": a first look at the frame
shows the grid, and the next picture asks for the cells of interest by name. The unit holds everything about the grid
that does not need a picture: its size and limits, the names of cells, the reading of sizes and cell ranges from text,
and the pixels of a cell or a block of cells on a frame of any size. It uses no imaging library, so all of it is tested
with plain numbers.

#### Data Model

- **ImageGrid** (readonly record struct): `Columns` and `Rows`, validated by the constructor: 1 to 26 columns (the
  columns are the letters A to Z) and 1 to 26 rows. `Default` is 8x6. The default value of the struct (zero columns and
  rows) is invalid; every member that needs a size fails with `InvalidOperationException` instead of dividing by zero.
- **GridCell** (readonly record struct, in its own file): the zero-based `Column` and `Row` of one cell; its text form
  is the cell name, such as `C3`. It is not validated on construction, because whether a cell exists depends on the
  grid.
- **GridCellRange** (readonly record struct, in its own file): the `First` (top-left) and `Last` (bottom-right) cell of
  a block of cells; its text form is `C3` for one cell and `C3:D4` for a block.

The grid is always defined over the **full frame**, never over a region of it. The edge with index `i` of `n` on a side
of `size` pixels is at `floor(i * size / n)`, so neighboring cells share their edges exactly: the cells tile the frame
with no gap and no overlap, also when the size does not divide evenly. All members are thread-safe.

#### Key Methods

**ColumnName / CellName** (static): `A` for column 0, and `C3` for column 2 and row 2 (zero-based in, one-based row
out). They throw for a column or row beyond the 26 that can be named.

**TryParse / Parse** (static): Read a size written as `CxR` (the letter `x` in either case). Only plain decimal digits
are accepted, so signs, spaces, a second `x`, and numbers that overflow are refused, as are numbers outside 1 to 26.
`Parse` throws an `ArgumentException` whose message states the accepted form.

**TryParseCell / TryParseCellRange / ParseCellRange** (static): Read `C3` or `c3` (a letter in either case and a row
number from 1 to 26 without a sign or a leading zero), and `C3:D4`, which is two cells around exactly one colon. The two
corners of a range are normalized to top-left and bottom-right, whichever order they were written in.

**Contains**: True when a cell exists in the grid.

**ColumnEdge / RowEdge** (internal): The pixel position of an edge on a frame of a given size,
`floor(index * size / count)`. They are drawing helpers of `GetRange` and the grid overlay and not public.

**GetCellBounds / GetRange**: The rectangle, in full-frame pixels, of one cell or of a block of cells (from the left and
top edge of the first cell to the right and bottom edge of the last).

- *Preconditions*: the cells exist in the grid, and the frame has at least one pixel for every cell (width at least the
  number of columns and height at least the number of rows).
- *Postconditions*: the rectangle lies inside the frame, and its width and height are positive; the bounds of a block
  are the union of the bounds of its cells. A range whose corners are the other way round (a `GridCellRange` can be
  built directly) is read as the same block, like the text `D4:C3` that the parser normalizes, so the result never has a
  negative size.

#### Error Handling

A cell that is not in the grid gives `ArgumentOutOfRangeException` whose message names the cell and the grid (for
example cell `H7` and the 8x6 grid). A frame that is smaller than the grid gives `ArgumentOutOfRangeException` that
names the frame and the grid. A text that cannot be read gives `false` from the `Try` methods and `ArgumentException`
with an example of the accepted form from the `Parse` methods. The invalid default grid gives
`InvalidOperationException`.

#### Dependencies

- **CropRectangle** (a plain value type of the Imaging subsystem, declared next to `CameraImage`): the type of the
  rectangle that `GetCellBounds` and `GetRange` return. The unit uses no imaging library.

#### Callers

`ImageRegion` (cells to pixels, and the early check that a cell exists), `ImageOutputOptions` (the grid it holds),
`GridOverlay` (cell edges and names), and `CameraImage.DrawGrid`. The tool will take its grid size and cell text from
the `Parse` methods.
