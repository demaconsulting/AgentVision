### ImageOutput

![Imaging Structure](ImagingView.svg)

#### Purpose

`ImageOutput` is the description of what happens to a decoded frame before it is saved, and the one place that applies
it: select a region, scale the region down, and draw the labeled grid over the result. Every part is optional. The unit
keeps the choice of region and scale out of the code that opens cameras and saves files, so that the one-shot snapshot
and the background daemon, which both call it, always produce the same picture. The unit is made of five small public
types in `Imaging/`: `ImageRegion`, `ImageScale`, `ImageOutputOptions`, `RenderedImage`, and `SavedImageInfo`. The
region and scale mathematics need no imaging library; only the pipeline calls `CameraImage`.

#### Data Model

- **ImageRegion** (immutable class): exactly one of three kinds, so asking for a region in pixels and in cells at once
  cannot be expressed. Created with `FromPixels(CropRectangle)` (position not negative, size positive),
  `FromFractions(x, y, width, height)` (finite; `0 <= x < 1`, `0 <= y < 1`, `0 < width <= 1`, `0 < height <= 1`, and
  `x + width` and `y + height` at most 1 within a tolerance of one billionth, which absorbs binary rounding such as
  0.7 + 0.3), or `FromCells(text)` (one cell or two corners; the text is checked now and the cells against a grid
  later).
- **ImageScale** (immutable class): exactly one of two kinds, `FromMaxSize(pixels)` (1 to 8192, the largest picture that
  the imaging library supports) and `FromFactor(factor)` (above 0 and at most 1; NaN and infinities are refused).
- **ImageOutputOptions** (immutable record): `Region` and `Scale` (both optional), `Grid` (default 8x6), and `ShowGrid`.
  `ImageOutputOptions.None` is the identity.
- **RenderedImage** (disposable): `Image` (the picture, owned by the result), `SourceWidth` and `SourceHeight` (the full
  frame), `Region` (the region of the full frame that the picture shows, in full-frame pixels), and `MeanBrightness` (0
  to 1, the brightness of the picture before the grid was drawn).
- **SavedImageInfo** (immutable record): what `CameraFrame.Save` returns after it applied the options and wrote the
  file: `Path` (as requested), `Width`, `Height`, `MeanBrightness`, and the nullable `Region`, `SourceWidth`, and
  `SourceHeight`. It is a plain copy of the numbers of a `RenderedImage` plus the path, with no image to dispose, so it
  can be printed, compared, and sent on. The three nullable members are null only for a picture that is not one region
  of one frame (a later composite picture); `Save` always sets them.

Options are values and can be shared between threads; a `RenderedImage` is not thread-safe.

#### Key Methods

**ImageRegion.Resolve(frameWidth, frameHeight, grid)**: Turns the region into a rectangle of full-frame pixels on the
real size of the decoded frame (a camera may deliver another size than it announced).

- *Pixels*: returned unchanged when it fits the frame, otherwise refused with a message that names the rectangle and the
  frame.
- *Fractions*: each edge is rounded on its own, `left = round(x * width)` and `right = round((x + w) * width)` with
  halves rounding away from zero, so that a region that ends at 1 ends exactly at the frame edge. The result is at least
  one pixel wide and high and is clamped to the frame.
- *Cells*: the union of the cells with the edges of `ImageGrid`; cells that are not in the grid are refused.

**ImageRegion.Validate(grid)**: Checks the part that needs no frame (cells exist in the grid), so that a request can
fail before a camera is opened.

**ImageRegion.TryGetPixels, TryGetFractions, TryGetCells** and **ImageScale.TryGetMaxSize, TryGetFactor** (internal):
Report the representation that a value was made from, and only that one. They exist for the daemon client, which sends a
region and a scale as the protocol member that belongs to the way they were named, and for the early pixel-crop check of
`CameraSnapper`; they add nothing to the public surface.

**ImageScale.Resolve(width, height)**: The size of the picture after scaling. A maximum size returns the size unchanged
when the longer side is already within the maximum (a picture is **never enlarged**), and otherwise gives the longer
side exactly the maximum and the other side in proportion, rounded to the nearest pixel
(`(side * max + longest / 2) / longest`, in integers). A factor rounds each side to the nearest pixel, halves rounding
away from zero. Each side has at least one pixel.

**ImageOutputOptions.Validate()**: Checks everything that needs no frame: the grid is not the invalid default, and cells
exist in the grid.

**ImageOutputOptions.Apply(source)**: Runs the pipeline in a fixed order and returns a `RenderedImage`.

1. Validate the options and resolve the region on the real frame size (the whole frame when there is no region); when
   the grid is shown, check that the frame has a pixel for every cell.
2. Copy the region with `CameraImage.Crop`. A copy is made even for the whole frame, so that the result is always
   independent of the source.
3. Scale the copy with `CameraImage.Scale` to the size that `ImageScale.Resolve` gives; nothing happens when the size is
   unchanged.
4. Measure the brightness of the picture that is kept with `CameraImage.MeasureBrightness`, before the grid is drawn, so
   that the bright lines and names of the grid cannot hide that a picture is dark. The measure is taken after the scale,
   so it is cheap, and it describes what the caller receives (a cell on a dark part of the scene is dark although the
   frame as a whole is not).
5. Draw the grid with `CameraImage.DrawGrid`, passing the grid, the region, and the frame size, so that lines and labels
   are those of the full frame mapped to the scaled picture. Drawing last keeps them sharp at the final size.

- *Postconditions*: the source is not changed and not disposed; the result owns its picture; intermediate pictures are
  released also when a step fails.

#### Error Handling

An invalid value (a rectangle, fractions, a factor, a maximum size, a cell text) is refused by the factory that creates
it, with a message that names the value. Whether a rectangle or a cell fits is checked against the frame or the grid
when the region is resolved. `Apply` throws `ArgumentNullException` for a missing frame and `ObjectDisposedException`
for a disposed one. Nothing is caught: a failure leaves no result, and the intermediate picture is disposed before the
exception continues.

#### Dependencies

`ImageGrid` (cell names and bounds) and `CameraImage` (`Crop`, `Scale`, and `DrawGrid`, which reach CanvasNet and
`GridOverlay`). The unit itself references no imaging library.

#### Callers

Applications that reference the library, `CameraFrame.Save` of the Capture subsystem (which applies the options to a
frame and saves it), the `CameraSnapper` of the Capture subsystem, and, through the same method, the
`DaemonRequestHandler` of the Daemon subsystem,
which makes the one-shot and daemon routes identical by construction. The `DaemonClient` reads the representation of a
region and a scale (`ImageRegion.TryGetPixels`, `TryGetFractions`, and `TryGetCells`, and `ImageScale.TryGetMaxSize` and
`TryGetFactor`, internal members) to send it the way it was named; the `DaemonRequestHandler` builds the options with
the public factories. The tool builds the options from its text arguments with the factories of these types and
`ImageGrid`, and never calls the pipeline itself.
