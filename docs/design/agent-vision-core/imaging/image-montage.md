### ImageMontage

![Imaging Structure](ImagingView.svg)

#### Purpose

`ImageMontage` composes the pictures of several cameras into one labeled picture, so that an agent sees a whole room
with one look. The snapshot of all cameras (`CameraSnapper`) and the daemon (`DaemonRequestHandler`) use it for the
camera `all`. The unit is the only one besides `GridOverlay` that draws text, and it draws with CanvasNet.

#### Data Model

`MontageTile(Label, Image)` is a picture with the text of its label; the montage reads the picture and does not dispose
it. `MontageLayout(Columns, Rows, Width, Height, Tiles)` (internal) is the size of the composed picture and the
rectangle of every tile in it, so that the geometry can be tested without pixels. `DefaultMaxSize` is 1920, the longest
side of a picture when no scale is given. The gap between cells is 8 pixels at the natural size, the background is
`rgb(32,32,32)`, and a label has a plate of `rgba(0,0,0,150)`.

#### Key Methods

**ComputeLayout(sizes, scale)** (internal): `n` tiles are arranged in `ceil(sqrt(n))` columns and as many rows as
needed, filled in order (2 tiles: 2x1; 3 or 4: 2x2; 5 or 6: 3x2). Every cell is as large as the largest tile. A tile
is fitted into its cell with its aspect ratio kept (a smaller tile is enlarged to the cell in the natural layout, which
makes tiles of one camera class look alike) and centered. The natural picture is `columns * cell + (columns + 1) * gap`
wide, and likewise high. One factor `f` takes the natural picture to its final size: the scale (`ImageScale`) is
resolved against the natural size, so it is a longest side or a factor and never enlarges, and with no scale the longest
side is limited to `DefaultMaxSize`; `f` is then limited so that the longer side stays within 8192 pixels, the limit of
the imaging library (three 4K cameras at a factor of one would exceed it). The longest side is exactly the requested
maximum.

**Compose(tiles, scale, out meanBrightness)**: Computes the layout, creates the surface, clears it to the background,
resamples each tile **once** to its final size and copies it into place (no large intermediate picture), measures the
mean brightness of the picture **before** any label is drawn, and then draws the labels. A label reads `<index>: <name>`
(the number that `cameras` shows), is drawn at the top-left corner of its tile in the bundled bold font with a size
of a 18th of the shorter side of the tile within 12 to 40 pixels, as white text with a black outline on the translucent
dark plate, so that it reads on light and on dark scenes; a label wider than its tile is shortened with `...`.

- *Preconditions*: at least one tile.
- *Postconditions*: the result is a new picture that the caller disposes; the tiles are untouched.

#### Error Handling

An empty list of tiles is an `ArgumentException`; a null list, a null tile, and a tile without a picture or label are an
`ArgumentNullException`, all checked before anything is measured or drawn. A failure of CanvasNet
propagates, after the surface that was being drawn on is released.

#### Dependencies

`CameraImage` (scaling, brightness, and access to the pixels), `ImageScale`, and **CanvasNet** (OTS): the surface, the
path builder, and the text outlines of the bundled font. See *CanvasNet Integration Design*.

#### Callers

`CameraSnapper` (the camera `all`, in process) and `DaemonRequestHandler` (the camera `all`, through the daemon).
