## Imaging

![Imaging Structure](ImagingView.svg)

### Overview

The `Imaging` subsystem turns the bytes of a camera frame into a picture that can be cropped, scaled, given a labeled
grid, and saved. It separates three responsibilities: *decoding*, which deals with what cameras really send (and which
depends on the CanvasNet OTS library), *the picture*, the library's own image type with the operations that applications
use, and *the output description*, which says which part of the frame to keep, how small to make it, and whether to draw
the grid (the part that an agent uses to take a quick look first and a closer look afterwards). The namespace is
documented by the internal `NamespaceDoc` class (`NamespaceDoc.cs`), which also states the size rule (full resolution
unless scaled, grid over the full frame). The subsystem contains
five units:

- `FrameDecoder` (internal) decodes JPEG, PNG, and BMP frames to pixels, and repairs the defects of camera frames.
- `CameraImage` is the public picture: it reports its size, crops a region into a new image, scales it down, draws the
  grid over a copy, and saves as PNG, JPEG, or BMP by the file extension. It also owns the small public types
  `CropRectangle` and `ImageFileFormat`.
- `ImageGrid` is the grid of named cells (`A1` to `H6` by default) over the full frame: its size, the cell names, the
  reading of sizes and cell ranges from text, and the pixels of a cell. It owns `GridCell` and `GridCellRange`.
- `ImageOutput` is the description of what happens to a frame: `ImageRegion` (pixels, fractions, or cells), `ImageScale`
  (a longest side or a factor, never enlarging), and `ImageOutputOptions`, whose `Apply` runs **region, then scale, then
  grid** and returns a `RenderedImage`.
- `GridOverlay` (internal) draws the lines and the outlined cell labels.
- `ImageMontage` composes the pictures of several cameras into one labeled picture (`MontageTile`): a grid of tiles,
  one scale for the whole picture, and a label on each tile.

The subsystem keeps no state between calls and starts no thread. No CanvasNet type appears in a public signature, so a
CanvasNet upgrade cannot break consumers.

### Interfaces

**CameraImage.Decode**: Decodes the bytes of an image file.

- *Type*: In-process .NET static method; part of the public API.
- *Role*: Provider.
- *Contract*: Takes the bytes of a JPEG, PNG, or BMP file and returns an image that the caller disposes; throws
  `InvalidDataException` for data that is empty, unrecognized, or damaged.

**CameraImage.Crop**, **CameraImage.Scale**, **CameraImage.DrawGrid**, and **CameraImage.Save**: The operations on a
picture.

- *Type*: In-process .NET instance methods; part of the public API.
- *Role*: Provider.
- *Contract*: `Crop` returns a new independent image or throws `ArgumentOutOfRangeException` for a region that does not
  fit; `Scale` returns a new independent image of a size from 1 to 8192 on each side; `DrawGrid` returns an independent
  copy with the grid of the full frame drawn over the part of it that the picture shows; `Save` writes a file by its
  extension (`.png`, `.jpg`, `.jpeg`, `.bmp`) or a stream in a given format and throws `ArgumentException` for any other
  extension.
- *Constraints*: An image is not thread-safe; separate images may be used on separate threads.

**ImageOutputOptions.Apply**: The pipeline that applications use for a picture with a region, a scale, and a grid.

- *Type*: In-process .NET instance method on an immutable options value; part of the public API.
- *Role*: Provider.
- *Contract*: Takes the decoded frame and returns a `RenderedImage` (the picture, the size of the frame, and the region
  of the full frame that the picture shows) that the caller disposes; the frame is not changed. `Validate` checks the
  options without a frame, so that a request can fail before a camera is opened. Invalid values are refused by the
  factories of `ImageRegion`, `ImageScale`, and `ImageGrid`.
- *Constraints*: Options may be shared between threads.

**ImageGrid.Parse** and **ImageGrid.ParseCellRange**: The reading of a grid size (`8x6`) and of cells (`C3`, `C3:D4`).

- *Type*: In-process .NET static methods, each with a `Try` variant; part of the public API.
- *Role*: Provider.
- *Contract*: Plain decimal numbers only; cell letters in either case; ranges are normalized to the top-left and
  bottom-right corner. The `Parse` methods throw an `ArgumentException` that states the accepted form.

**CanvasNet**: The OTS library that decodes, resizes, draws, and encodes.

- *Type*: In-process .NET library calls.
- *Role*: Consumer (only `FrameDecoder`, `CameraImage`, and `GridOverlay`).
- *Contract*: See *CanvasNet Integration Design*.

### Design

`CameraImage.Decode` calls `FrameDecoder.Decode`, which prepares the bytes and hands them to CanvasNet's decoder that
chooses the codec from the signature of the data. The preparation fixes the three defects that cameras are known for:
a JPEG without Huffman tables gets the standard tables inserted before its start of scan; a bitmap with a negative
height (top-down rows) is turned into a bottom-up bitmap; and a 32-bit bitmap whose unused fourth byte is zero (read
as transparency) gets an opaque fourth byte. Everything else is passed on as it is.

`CameraImage` holds the decoded pixels and its size. `Crop` checks the region itself, so that its message names the
region and the size of the picture, and then lets CanvasNet copy the region into a new, independent surface. `Scale`
checks the size and lets CanvasNet resample into a new surface, averaging the source pixels when a side shrinks.
`DrawGrid` checks the region against the frame, clones the pixels, and hands the clone to `GridOverlay`. `Save` selects
the codec from the extension; pictures from cameras are opaque, so PNG is written without an alpha channel, BMP with 24
bits per pixel, and JPEG at quality 90.

The output description keeps the policy out of the picture. `ImageRegion` and `ImageScale` are values with factories
that refuse what cannot be valid, so a region is always exactly one of pixels, fractions, and cells, and a scale is
always exactly one of a longest side and a factor. They resolve against the real decoded frame, which may differ from
the format that the camera announced. `ImageOutputOptions.Apply` runs three steps in a fixed order: it **selects the
region** (a copy of the part of the frame), **scales** that copy (never enlarging), and **draws the grid** last, so that
lines and labels are sharp at the final size. The grid is always defined over the **full frame**, so the cell names and
the cell pixels are the same whatever region and scale were chosen. The pipeline reports the size of the frame and the
region of the full frame that the picture shows, in pixels, so that any picture can be reproduced as a crop.

`GridOverlay` draws on the scaled picture. It maps the cell boundaries of the full frame to the picture through the
visible region, draws only the boundaries strictly inside the picture, draws each line twice (a wide dark line under a
thin white line) so that it is visible on any scene, and writes the full-frame name of each cell in white with a black
outline at the top-left of the visible part of the cell, leaving out a label that does not fit.

**Known limitation.** CanvasNet limits a picture to 8192 pixels on each side, which is far above any webcam. A frame
that exceeds it is reported as invalid data.
