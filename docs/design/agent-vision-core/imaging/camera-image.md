### CameraImage

![Imaging Structure](ImagingView.svg)

#### Purpose

`CameraImage` is the library's picture. It hides the imaging library behind a small type that applications can use
without knowing it: it reports its size, crops a region into a new image, scales it into a new image of another size,
draws the labeled grid over a copy, measures how bright it is (so that a very dark picture can be told from a lit one),
and saves as PNG, JPEG, or BMP by the file extension. It owns its pixels, so it is
disposable. The unit also owns two small public types: `CropRectangle` (a region: position and size in pixels) and
`ImageFileFormat` (`Png`, `Jpeg`, `Bmp`). What to crop, scale, and draw is decided by the `ImageOutput` unit, which
calls the operations of this unit; the drawing itself is done by `GridOverlay`.

#### Data Model

- **surface** (private): CanvasNet's pixel surface; null after disposal.
- **Width** and **Height** (read-only): the size, read when the image is created. They are metadata and stay readable
  after the image is disposed.
- **CropRectangle** (readonly record struct): `X`, `Y`, `Width`, `Height`; not validated on construction, because
  validity depends on the picture it is applied to; its text form is `x,y,width,height`.
- **ImageFileFormat** (enum): the three file formats.

An image is not thread-safe.

#### Key Methods

**Decode** (static): Creates an image from the bytes of a JPEG, PNG, or BMP file through `FrameDecoder`. It is public
because it is the only way to load a picture that did not come from a frame, such as the file that a daemon wrote.

**TryGetFormat** (static, internal): Maps a path to a format by its extension (`.png`, `.jpg`, `.jpeg`, `.bmp`; letter
case does not matter); false for anything else, including a null, empty, or extension-less path. `Save(path)` and
`CameraSnapper` use it; consumers get the same check through their failure.

**Crop**: Copies a region into a new image.

- *Preconditions*: the region has a position that is not negative, a size that is positive, and lies inside the picture.
- *Postconditions*: the result owns its own pixels; disposing either image does not affect the other.

**Scale**: Resamples the picture to a size into a new image.

- *Preconditions*: width and height from 1 to 8192 (the largest picture that CanvasNet supports).
- *Postconditions*: the result owns its own pixels; a side that shrinks is averaged over the pixels it covers, a side
  that grows is interpolated smoothly, and the same size gives an exact copy. The aspect ratio is the caller's choice;
  the `ImageScale` type computes sizes that keep it and never enlarge.

**DrawGrid**: Draws the labeled grid of the full frame over a copy of the picture.

- *Preconditions*: the visible region (the part of the full frame that this picture shows, in full-frame pixels) lies
  inside the frame, and the frame has a pixel for every cell of the grid.
- *Postconditions*: the result is a new image of the same size with lines and cell names drawn by `GridOverlay`; this
  picture is not changed.

**MeasureBrightness**: Measures how bright the picture is as the mean luminance of sample pixels, from 0 (black) to 1
(white).

- *Method*: the centers of an even grid of at most 64 by 64 cells are read (every pixel of a smaller picture), so the
  cost is a few thousand reads whatever the picture size, and the result is the same for the same pixels. The luminance
  of a pixel is `0.299 R + 0.587 G + 0.114 B` (Rec. 601, on the stored values without gamma correction), divided by 255.
- *Postconditions*: the picture is not changed. A sample can differ slightly from the mean of every pixel, which is
  enough to tell a dark picture from a lit one.

**IsDark** (static) and **DarkThreshold** (constant): `IsDark(mean)` is true when the mean is below `DarkThreshold`,
which is 0.08 (8% of full scale, a level of about 20 out of 255). The value separates the pictures of a dark room, a
closed privacy shutter, or a covered lens (a few percent, because of the sensor noise floor and the compression of the
frame) from a dimly lit scene. The unit defines the threshold so that every front-end judges a picture the same way; a
value that is not a number is not dark.

**Save (path)**: Writes a file in the format of the extension; the folder must exist and an existing file is
overwritten. The extension is checked before the file is created.

**Save (stream, format)**: Writes the complete file to a stream that is not closed.

Encoding choices: PNG without alpha channel, JPEG at quality 90, BMP with 24 bits per pixel; camera pictures are
opaque, so nothing is lost and the files are smaller.

**Dispose**: Releases the pixels; repeated calls do nothing; any other operation on the pixels then throws
`ObjectDisposedException` (`Width` and `Height` remain readable).

#### Error Handling

An invalid region gives `ArgumentOutOfRangeException` whose message names the region and the size of the picture. A size
for `Scale` outside 1 to 8192, and a visible region or frame that does not fit for `DrawGrid`, give
`ArgumentOutOfRangeException` whose message names the values; the invalid default `ImageGrid` gives
`InvalidOperationException`. An unsupported extension gives `ArgumentException` that lists the supported extensions, and
an undefined format value gives `ArgumentOutOfRangeException`; neither writes anything. A null path or stream gives
`ArgumentNullException`.
File system failures (`DirectoryNotFoundException`, other `IOException`, `UnauthorizedAccessException`) propagate
unchanged. `InvalidDataException` comes from `Decode`. A disposed image gives `ObjectDisposedException` from every
operation on the pixels (everything except `Dispose`, `Width`, and `Height`).

#### Dependencies

- **FrameDecoder** (decoding) and **CanvasNet** (OTS): the surface, its crop, resize, and clone, and the PNG, JPEG, and
  BMP encoders. See *CanvasNet Integration Design*.
- **ImageGrid** (the grid and its edge arithmetic) and **GridOverlay** (the drawing) for `DrawGrid`.

#### Callers

`CameraFrame.ToImage` and `CameraSnapper` of the Capture subsystem, `ImageOutputOptions.Apply` of the `ImageOutput`
unit, and any application that references the library.
