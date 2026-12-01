### CameraOpener

![Capture Structure](CaptureView.svg)

#### Purpose

`CameraOpener` opens cameras. It turns a request ("camera 1 at about 1280x720") into a streaming `CameraSession`: it
checks the options, selects the camera and the format, starts the device through the camera source, and translates
failures into the library's exceptions. One opener opens any number of cameras, one session each; the sessions are
independent of each other.

#### Data Model

- **source** (private read-only field): the `ICameraSource` that lists and opens the cameras. The default constructor
  sets it to a `FlashCapCameraSource`.
- **timeProvider** (private read-only field): the `TimeProvider` that the sessions it opens use as their clock. The
  public constructors set it to `TimeProvider.System`; an internal constructor takes a clock so that tests can move
  time deterministically.

Both fields are set once by the constructor and never change, so the opener holds no mutable state; it is as
thread-safe as its source.

#### Key Methods

**Constructor (default)** and **Constructor (source)**: Create the opener with the default source or with a given one;
the given source must not be null. Both use the system clock for the sessions.

**Constructor (source, clock)** (internal): Creates the opener with a source and a `TimeProvider` for the sessions; a
test uses it to control the warm-up and the age of frames.

**Open (selector)**: Opens the camera that a selector names.

- *Parameters*: the selector (index, identifier, or name) and optional `CameraOpenOptions` (null means the defaults).
- *Returns*: a streaming `CameraSession`; the caller owns and disposes it.
- *Algorithm*: validate the options; list the cameras through a `CameraEnumerator` over the same source, so that an
  index means what the camera listing shows; select the camera with `CameraSelector.SelectCamera`; continue as in
  *Open (camera)*.

**Open (camera)**: Opens a described camera, falling back to the other backends of the camera when needed.

- *Returns*: a streaming `CameraSession`. `session.Camera` is the backend entry that actually opened.
- *Algorithm*: validate the options; try the entries `[camera, ..camera.Alternatives]` in that order, which is the
  preference order (Media Foundation, DirectShow, ...). For each entry: choose the format with
  `CameraSelector.SelectFormat` (each backend has its own formats); create the session (which is not streaming yet) so
  that the device can be given the session's frame and fault callbacks; call `ICameraSource.Open`; on success tell the
  session that streaming has started, which starts the warm-up clock, and return it. When an entry fails (no usable
  format, the source throws), the session of that attempt is disposed and the next entry is tried. A camera without
  alternatives, which includes the entry that the identifier of one backend selects (the selector removes the
  alternatives), is tried once and never falls back.

**OpenWithFirstFrame (camera)** (internal): Opens a described camera and confirms that the backend delivers frames.

- *Returns*: a streaming `CameraSession`; for a camera with alternatives the first frame has already arrived.
- *Algorithm*: as *Open (camera)*, but after an entry opens, the session is asked for its first snapshot (which waits
  for the warm-up and the first frame). When that fails with a `CameraTimeoutException` or a
  `CameraDisconnectedException`, the session is disposed and the next entry is tried. A camera without alternatives is
  opened and returned without waiting, because there is nowhere to fall back to; its first snapshot reports the
  failure as before. `CameraSnapper` and `CameraRegistry` open cameras this way, so the one-shot snapshot and the
  daemon settle on a working backend when they open the camera.

#### Error Handling

A null camera or selector gives `ArgumentNullException`. An invalid option gives `ArgumentOutOfRangeException` before
the source is asked anything; the parameter name is `options` and the message names the option. A selector without a
match gives `CameraNotFoundException`. A failure of the source is translated: an exception of the library's own
hierarchy passes unchanged, and any other exception (except out-of-memory) becomes a `CameraOpenException` that names
the camera and keeps the original as the inner exception. In every failure the session that was created is disposed,
so no device is left open.

When a camera has alternatives and every entry fails, one `CameraOpenException` is thrown whose message names the
camera and every backend that was tried with its reason (`Camera 'X' could not be opened through MediaFoundation
(reason) or DirectShow (reason).`, with a comma list for three or more) and whose inner exception is an
`AggregateException` of the failures. A camera with a single entry reports its failure as described above, unchanged.

#### Dependencies

- **CameraSelector**, **CameraSession**, and **CameraOpenOptions** of this subsystem.
- **ICameraSource** and **CameraEnumerator** of the Cameras subsystem, and **FlashCapCameraSource** (only in the
  default constructor).

#### Callers

`CameraSnapper`, and any application that references the library.
