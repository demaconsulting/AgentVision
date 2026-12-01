### CameraSnapper

![Capture Structure](CaptureView.svg)

#### Purpose

`CameraSnapper` takes one picture with one call: it opens a camera, lets it warm up, takes one frame, applies the output
options (select a region, scale it, draw a labeled grid), saves it, and closes the camera. It exists so that the
command-line tool stays a thin front-end and so that the cleanup is written once: whatever goes wrong, the camera is
closed. It is the cold path; applications that need many pictures keep a `CameraSession` instead. It also owns the
request and result values, `SnapRequest` and `SnapResult`.

#### Data Model

- **source** (private read-only field): the `ICameraSource` that lists and opens the cameras.
- **SnapRequest** (record): `Camera` (selector text), `OutputPath`, `Output` (`ImageOutputOptions`, which keeps the
  whole frame as it is when not set), and `Options` (`CameraOpenOptions`, default options when not set). The size and
  frame rate of the options are the capture format: the one-shot snapshot opens the camera itself, so they always
  apply; the daemon applies them only to a camera that it opens.
- **SnapResult** (record): `OutputPath`, `Width` and `Height` of the saved picture, `SourceWidth` and `SourceHeight` of
  the full decoded frame, the `Region` of the frame that the picture shows (full-frame pixels, a `CropRectangle`), the
  `MeanBrightness` of the saved picture (0 to 1, before the grid), the `Camera`, and the `Format` that the camera
  streamed in.

#### Key Methods

**Snap**: Takes one picture and saves it.

- *Preconditions*: the request and its texts are not null.
- *Postconditions*: the camera is closed; the file exists when the method returns normally.
- *Algorithm*:
  1. Check what does not need the camera: the options; the output path (not empty, supported extension, existing
     folder); the output options (`ImageOutputOptions.Validate`: a valid grid, and cells that exist in it).
  2. List the cameras, select the camera and the format with `CameraSelector`, and check that a pixel crop fits the
     size of that format; a crop that does not fit fails here, before the camera is touched. Fractions and cells are
     relative to the frame and cannot reach past it, so they are resolved only in step 4.
  3. Open the camera with `CameraOpener.OpenWithFirstFrame` (the session is declared with a `using`, so it is disposed
     on every path), and take a snapshot; the first snapshot waits for the warm-up. A camera that several backends
     report is opened through its preferred backend and, when that backend fails to open or delivers no frame, through
     the next one; the result reports the backend that was used.
  4. Save the frame with `CameraFrame.Save`: it decodes the frame, applies the output options against the real decoded
     size (a camera can deliver a size other than the one it announced), and saves the result by the extension of the
     output path.
  5. Return the result, with the size of the frame, the region in full-frame pixels, the mean brightness of the
     saved picture (the front-end decides whether a very dark picture deserves a warning; the picture is saved in any
     case), and the camera entry that actually streamed (`session.Camera`, not the entry that was selected).

**ValidateRequest** and **CheckCropFitsFormat** (internal static): the steps that do not belong to the cold path alone.
`ValidateRequest` is step 1 (the null checks, the options, the output path, and the output options) and
`CheckCropFitsFormat` is the pixel-crop check of step 2 against a given camera and format. Step 4 is the public
`CameraFrame.Save` (see the CameraSession design), which reports the size of the saved picture, the size of the frame,
the region, and the mean brightness of the picture, which `Apply` measured, as a `SavedImageInfo`. `Snap` itself calls
these members, and the `DaemonRequestHandler` of the Daemon subsystem calls the same ones for a camera that is already
open, so a picture taken through the daemon passes the same checks and produces the same file as a one-shot snapshot, by
construction.

#### Error Handling

Argument problems give the standard argument exceptions (`ArgumentNullException`, `ArgumentException`,
`ArgumentOutOfRangeException`, `DirectoryNotFoundException`) before the camera is touched. Camera problems give
`CameraNotFoundException`, `CameraOpenException`, `CameraTimeoutException`, or `CameraDisconnectedException`. When a
camera has several backends and none opens and delivers a frame, one `CameraOpenException` names every backend. A frame
that cannot be decoded gives `InvalidDataException`, and a file that cannot be written gives `IOException` or
`UnauthorizedAccessException`. All of them propagate unchanged; the unit never swallows a failure, and the camera is
closed in every case.

#### Dependencies

- **CameraSelector**, **CameraOpener**, **CameraSession**, **CameraOpenOptions**, and the exceptions of this subsystem.
- **CameraEnumerator** and **ICameraSource** of the Cameras subsystem, and **FlashCapCameraSource** (only in the
  default constructor).
- **CameraImage**, **CropRectangle**, **ImageOutputOptions**, **RenderedImage**, and **SavedImageInfo** of the Imaging
  subsystem, and **CameraFrame** (`Save`) of this subsystem.

#### Callers

Any application that wants one picture, the `snap` command of the command-line tool when no daemon runs, and (through
the shared steps) the `DaemonRequestHandler` of the Daemon subsystem.
