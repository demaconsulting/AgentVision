### CameraSession

![Capture Structure](CaptureView.svg)

#### Purpose

`CameraSession` is an open ("hot") camera. Its single responsibility is to turn the stream of frames of a device into
a value that any thread can read at any time: it discards the frames of the warm-up, keeps only the newest frame,
serves it to snapshots without waiting, and releases the device when it is disposed. It also owns the value types of
the subsystem that describe its state and failures: `CameraFrame`, `CameraOpenOptions`, `CameraException` and its four
derived exceptions.

#### Data Model

- **latest** (`CameraFrame?`): the newest frame that arrived after the warm-up. Written with an interlocked exchange by
  the device thread and read with a volatile read by snapshots; null before the first frame and after disposal.
- **fault** (`Exception?`): the first failure that the device reported; written once with a compare-exchange.
- **device** (`IDisposable?`): the handle that stops the device, set when streaming starts.
- **streamStartTimestamp** (long) and **streaming** (volatile bool): the monotonic timestamp at which streaming
  started, valid once the flag is set. Frames before the flag are warm-up.
- **time** (`TimeProvider`): the clock for the warm-up, the age of the frames, and the first-frame deadline. It is the
  system clock unless the opener was given another one; only tests do that, to advance time without waiting.
- **disposed** (int): zero while open, one after disposal began; changed only under the publish gate.
- **publishGate** (private object): makes the check of the disposed flag, the count, and the publication of a frame one
  step with respect to the start of disposal, so no frame is counted or published after disposal began.
- **disposeGate** and **disposeDone**: one disposer at a time; a concurrent caller waits until the first has finished.
- **framesReceived** (long): the number of frames the device delivered while the session was open, warm-up frames
  included; incremented with an interlocked operation by the device thread and read with an interlocked read.
- **OpenedAt** (`DateTimeOffset`): the wall-clock time at which the camera was known to be streaming (set when the
  session starts, and at construction until then).
- **wakeUp** (manual-reset event): signaled by a frame, a failure, or disposal; never reset and never disposed.
- **options**, **Camera**, **Format**: the validated options, the camera, and the chosen format.

`CameraFrame` (immutable): `Sequence` (the frame number of the camera), `CapturedAt` (wall-clock time at which the frame
handler of this process received the frame; fixed), `Age` (monotonic time since that moment, computed on every read from
the clock of the session, so it grows while the caller holds the frame), `EncodedData` (the bytes of a complete image
file, JPEG or PNG as the camera delivers it and every other pixel format converted to a 24-bit BMP, shared and
read-only), `ToImage()`, which decodes on demand through the Imaging subsystem, and `Save(path, options)`, which turns
the frame into a picture file in one call (see below).

**Frame age semantics.** Both `CapturedAt` and the arrival timestamp behind `Age` are taken in `OnFrameArrived`, that
is, when the callback of the capture library runs, with the clock that the session was given. They exclude the latency
before that moment (exposure, USB transfer, and driver), which the process cannot observe. Frames are not queued: a new
frame replaces the held one, so the newest frame served right after a snapshot is at most about one camera frame period
old (the frame rate of the format is the nominal rate; a camera in dim light delivers less). The age that a caller reads
after decoding (roughly 0.1 to 0.4 seconds at 1080p, depending on the machine) or saving is that time plus the work of
the caller, which is the explanation of ages of 230 to 380 ms that were reported on real hardware; the measured age
right after a snapshot was at most 48 ms at p90 on two cameras, without any growth of the lag of the callback behind the
camera clock.

`CameraOpenOptions` (immutable record, with an explicit documented constructor): the requested `Width`, `Height`, and
`FramesPerSecond` (all optional), `WarmUp` (default 1000 ms), `FirstFrameTimeout` (default 5 s), and
`StaleFrameTimeout` (default 5 s), and the internal `MaxDuration` (one hour, stated in the documentation of the
options). The options are read once when the camera is opened: the capture settings choose the format that the camera
streams in and the warm-up is spent at open, so none of them can change on an open session.
Its internal `Validate` method rejects a size or rate that is not positive, a rate that is not finite, a negative
warm-up, a wait that is not positive, and any duration above one hour.

Exceptions: `CameraException` (abstract base); `CameraNotFoundException` (selector and the list of available cameras);
`CameraOpenException`; `CameraDisconnectedException`; `CameraTimeoutException`. Each message is written for a person
and names the camera or the selector.

#### Key Methods

**Snapshot**: Returns the newest frame.

- *Postconditions*: the returned frame is the latest frame at the moment of the read; its age does not exceed the
  stale-frame timeout.
- *Algorithm*: throw `ObjectDisposedException` when closed and `CameraDisconnectedException` when the device failed;
  read the latest frame; if there is none, wait (see below); throw `CameraDisconnectedException` when the frame is
  older than the stale-frame timeout; return the frame.
- *Waiting*: loop until the deadline (warm-up plus first-frame timeout after the start of streaming): wait on the event
  for the time that remains, so that no processor time is spent polling; after every wake-up check closed, failed, and
  a published frame in that order; when the deadline has passed without a frame throw `CameraTimeoutException`. Only a
  snapshot that is taken before the first frame after the warm-up has arrived waits; every later snapshot is a read.
- *Concurrency*: the newest frame is handed from the device thread to the snapshots with one interlocked exchange and
  volatile reads, without a lock, so a snapshot never blocks the device thread (which would make the camera drop
  frames) and the snapshots never block each other.

**States**: a session is *Created* (the constructor; frames are ignored), *Streaming* (after `Start`; frames inside the
warm-up are dropped and later ones are published), *Faulted* (the device reported a failure; snapshots throw
`CameraDisconnectedException`, and a further failure is ignored), or *Disposed* (after `Dispose`; snapshots throw
`ObjectDisposedException`). Disposal ends every state, and a failed or stale session stays failed until it is disposed.

**Dispose**: Idempotent; one disposer at a time (a concurrent caller waits for the first and returns only after the
device has stopped). Under the publish gate it sets the disposed flag and clears the held frame (a frame in the middle
of its publication finishes first, none is published afterwards); then, outside that gate because the device waits for
its running callback, it signals the event and disposes the device handle.

**Start** (internal): records the device handle and the start timestamp and sets the streaming flag.

**OnFrameArrived** (internal): the device callback; under the publish gate it ignores frames when closed (they are not
counted), counts every other frame, ignores frames when not yet streaming and frames inside the warm-up; otherwise
publishes a new `CameraFrame`; it then signals the event. The gate is held for a clock read and an allocation only, and
snapshots never take it.

**Statistics** (properties): `OpenedAt`, `FramesReceived` (an atomic read of the counter), and `LastFrameAge` (the
`Age` of the latest published frame, or null before the first one and after disposal). They never wait and take no lock,
so a host that keeps cameras open for hours can show that a camera is alive without taking a snapshot.

**OnFaulted** (internal): records the first failure and signals the event.

**CameraFrame.Save** (`Save(string path, ImageOutputOptions? options = null)`, returns `SavedImageInfo`): the one-call
way from a frame to a picture file, and the only place in the library that decodes a frame, applies the output options,
and saves the result. The one-shot snapshot (`CameraSnapper`) and the daemon call it, so a picture is identical whoever
takes it.

- *Algorithm*: (1) reject a null path (`ArgumentNullException`), an empty or white-space path and an extension that is
  not `.png`, `.jpg`, `.jpeg`, or `.bmp` in any letter case (`ArgumentException` that lists the supported extensions),
  and invalid output options (`options` defaults to `ImageOutputOptions.None`; `Validate`), all before any pixel is
  decoded, so a mistake fails at once and is never reported as a damaged frame; (2) decode with `ToImage`; (3) apply the
  options with `ImageOutputOptions.Apply` (region, scale, grid, in that order, against the real decoded size); (4) save
  the rendered image with `CameraImage.Save`, which chooses the format by the extension and closes its file stream on
  every path; (5) return a `SavedImageInfo` with the path as given, the saved size, the mean brightness (measured before
  the grid), the region of the full frame that the picture shows, and the full-frame size.
- *Disposal*: the decoded image and the rendered image are `using` variables, so both are released when the method
  returns and when it throws; the file stream is closed by `CameraImage.Save` on every path, so no file stays open after
  a failure, and a failure before the file is written (invalid options, a region outside the frame, a damaged frame)
  creates no file.
- *Errors*: besides the argument errors, `ArgumentOutOfRangeException` when the region does not fit the decoded frame,
  `InvalidDataException` for a damaged frame, and `IOException` or `UnauthorizedAccessException` when the file cannot be
  written.
- *Data*: `SavedImageInfo` (public immutable record of the Imaging namespace: `Path`, `Width`, `Height`,
  `MeanBrightness`, nullable `Region`, `SourceWidth`, `SourceHeight`, and the derived `IsDark`, which is true below the
  dark threshold and is not part of the daemon protocol) has nullable region and source size because a
  later composite picture is not made from one region of one frame; `Save` always sets them.

**CameraFrame.SaveAll** (`SaveAll(IEnumerable<(string Path, ImageOutputOptions? Options)>)`, returns one
`SavedImageInfo` per file in order): the several-pictures form of `Save`, used by the one-shot snapshot and the daemon
for several outputs. Every path and option is checked first (as for `Save`), then the frame is decoded **once** and each
output is rendered and saved from that decode; a file that fails to save leaves the earlier files in place and throws.

#### Error Handling

See *Snapshot*. `Dispose` throws nothing of its own; the device handle's `Dispose` is required not to throw.
`OnFrameArrived` and `OnFaulted` reject null arguments. A frame that arrives after disposal is ignored.

#### Dependencies

- **EncodedFrame** and **CameraInfo** and **CameraFormat** of the Cameras subsystem, and **CameraImage**,
  **ImageOutputOptions**, **RenderedImage**, and **SavedImageInfo** of the Imaging subsystem (through
  `CameraFrame.ToImage` and `CameraFrame.Save`).

#### Callers

`CameraOpener` (creation and callbacks), `CameraSnapper` and the `DaemonRequestHandler` (both through
`CameraFrame.Save`), the `CameraRegistry` of the Daemon subsystem (which reads the statistics), and every application
that holds a session.
