### CameraSnapper

![Capture Structure](CaptureView.svg)

#### Purpose

`CameraSnapper` takes one picture with one call: it opens a camera, lets it warm up, takes one frame, applies the output
options (select a region, scale it, draw a labeled grid) for every file that was asked for, saves them, and closes the
camera. With the camera `all` it opens every camera in turn and composes the frames into one picture. It exists so that
the command-line tool stays a thin front-end and so that the cleanup is written once: whatever goes wrong, the camera is
closed. It is the cold path; applications that need many pictures keep a `CameraSession` instead. It also owns the
request and result values, `SnapRequest` and `SnapResult`.

#### Data Model

- **source** (private read-only field): the `ICameraSource` that lists and opens the cameras.
- **SnapOutput** (record): `Path` and optional `ImageOutputOptions` of one file.
- **SnapRequest** (record): `Camera` (selector text, or `all`), `Outputs` (one to 16 `SnapOutput` with different
  paths; the constructor with a path and options makes one), and `Options` (`CameraOpenOptions`, default options when
  not set). The size and frame rate of the options are the capture format: the one-shot snapshot opens the camera
  itself, so they always apply; the daemon applies them only to a camera that it opens.
- **SnapResult** (record): `Outputs` (one `SavedImageInfo` per file: path, size, the `Region` of the frame in
  full-frame pixels, which is `null` for a composed picture, the frame size, and the `MeanBrightness` before the grid),
  `Frames` (one `SnapFrame` per camera that was used: the `SnapCameraInfo` of the entry that streamed, the frame size,
  `Sequence`, `CapturedAt`, and `OpenedNow`), and `RequestedFormat` (set only by the daemon).

#### Key Methods

**Snap**: Takes one picture and saves it as every file.

- *Preconditions*: the request and its texts are not null.
- *Postconditions*: the camera is closed; every file exists when the method returns normally.
- *Algorithm*:
  1. Check what does not need the camera: the options; one to 16 outputs; each output path (not empty, supported
     extension, existing folder, not given twice) and its output options (`ImageOutputOptions.Validate`: a valid grid,
     and cells that exist in it); with `all`, no region and no grid.
  2. List the cameras. For `all`, continue with step 5. Otherwise select the camera, and check that every pixel crop
     fits the size of the format (chosen with `CameraSelector`) of the backend entries that can open: an entry without
     a usable format stays (the opener skips it and names its failure), an entry whose format is too small for a crop
     is left out, so the fallback can still reach a backend with a larger picture, and the camera is narrowed to the
     entries that stay. A crop that fits no entry with a usable format fails here, before the camera is touched.
     Fractions and cells are relative to the frame and cannot reach past it, so they are resolved only in step 4.
  3. Open the camera with `CameraOpener.OpenWithFirstFrame` (the session is declared with a `using`, so it is disposed
     on every path), and take **one** snapshot; the first snapshot waits for the warm-up. A camera that several backends
     report is opened through its preferred backend and, when that backend fails to open or delivers no frame, through
     the next one; the result reports the backend that was used.
  4. Save the frame with `CameraFrame.SaveAll`: it checks every path and option again, decodes the frame **once**,
     applies the options of each output against the real decoded size (a camera can deliver a size other than the one
     it announced), and saves each by the extension of its path. Return the files and the one frame.
  5. For `all`: for each camera in index order open it, take a frame, decode it, and close it; compose a picture with
     `ImageMontage` for every output (its scale shapes the whole picture, the label of a tile is `<index>: <name>`),
     save it, and report every frame. A camera that fails fails the whole snapshot.

**ValidateRequest** and **CheckCropFitsFormat** (internal static): the steps that do not belong to the cold path alone.
`ValidateRequest` is step 1 and `CheckCropFitsFormat` is the pixel-crop check of step 2 for every output against a given
camera and format. Step 4 is the public `CameraFrame.SaveAll` (see the CameraSession design). `SaveMontages`,
`DescribeFrame`, and `IsAllCameras` are shared in the same way. `Snap` itself calls these members, and the
`DaemonRequestHandler` of the Daemon subsystem calls the same ones for a camera that is already open, so a picture taken
through the daemon passes the same checks and produces the same files as a one-shot snapshot, by construction.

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
