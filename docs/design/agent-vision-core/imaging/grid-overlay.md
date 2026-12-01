### GridOverlay

![Imaging Structure](ImagingView.svg)

#### Purpose

`GridOverlay` draws the labeled grid of an `ImageGrid` over a picture, so that an agent can read the names of cells off
a first look at a frame and ask for them in the next request. The unit is internal; it is reached through
`CameraImage.DrawGrid` and the output options. It is the only unit, besides `CameraImage`, that draws with CanvasNet,
which keeps the use of the drawing functions in one place.

#### Data Model

The unit is an internal static class without state. It draws on the pixels of a picture that is already scaled, in
place; `CameraImage.DrawGrid` hands it a copy. All of its tuning is in named constants: the text size is the shorter
side of the picture divided by 30, within 10 to 48 pixels; the thin line is one pixel at 400 pixels of the shorter side
and grows in proportion; the wide line is three times as wide; a label outline is a fifth of the text size. Colors: a
white thin line, a black wide line with an alpha of 170 under it, and white labels with a black outline.

#### Key Methods

**Draw(surface, grid, region, frameWidth, frameHeight)**: Draws lines, then labels. `region` is the part of the full
frame that the picture shows, in full-frame pixels.

*Lines.* A line is drawn at every cell boundary of the full frame that lies **strictly inside** the region, so none is
drawn on the border of the picture. The boundary at full-frame position `g` is drawn at
`(g - region.X) * pictureWidth / region.Width` (the same for y), in floating point, so that a scaled picture keeps every
line on the boundary that it belongs to. All lines are one path that is stroked twice: the wide dark line first, then
the thin white line on top, so that the lines are visible on light and on dark scenes while the scene stays visible
through the dark line. The strokes are wider than a pixel, so a boundary that lies only one pixel inside the picture
would paint the border; the outermost ring of pixels is therefore saved before the strokes and put back afterwards, and
the line next to the border is still drawn.

*Labels.* Each cell that is at least partly visible gets its full-frame name (such as `C3`) at the top-left of its
visible part, inset by a padding of a quarter of the text size. The outline of the glyph path is stroked first (black,
round joins), then the glyph path is filled (white), so that the letters are readable on any background. The font is the
bundled bold sans-serif font of CanvasNet, which does not depend on the fonts of the operating system. A label whose
width or height (plus the padding) does not fit the visible part of its cell is **left out**, and the lines remain, so a
tiny cell never has its picture hidden by a label.

- *Preconditions*: the region lies inside the frame, the frame has a pixel for every cell, and the grid is valid
  (checked by `CameraImage.DrawGrid`).
- *Postconditions*: only pixels on the lines and the labels change; the size of the picture does not.

#### Error Handling

None of its own: the arguments are validated by `CameraImage.DrawGrid` before the unit is called. A failure of CanvasNet
propagates, and `CameraImage.DrawGrid` disposes the copy it was drawing on before the exception continues.

#### Dependencies

`ImageGrid` (cell edges and names) and **CanvasNet** (OTS): the surface, the path builder, the stroker and filler, and
the text outlines of the bundled font. See *CanvasNet Integration Design*.

#### Callers

`CameraImage.DrawGrid`.
