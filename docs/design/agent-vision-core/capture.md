## Capture

![Capture Structure](CaptureView.svg)

### Overview

The `Capture` subsystem keeps cameras open ("hot") and hands out their newest frame with almost no delay. It is the
capability that the product exists for: opening a camera takes a second or more, so a long-running application opens
each camera once and then reads frames from memory, from any thread, as often as it wishes. It is the natural entry
point of the public API: its namespace declares the most public types and is documented by the internal `NamespaceDoc`
class (`NamespaceDoc.cs`) with the open, keep hot, snapshot, and dispose flow and the exceptions to catch. It separates
four responsibilities so that each can be tested without a camera:

- `CameraSelector` decides *which* camera and *which* format a request means (pure functions).
- `CameraOpener` opens a camera: it checks the options, asks the selector, starts the device through an
  `ICameraSource`, and returns a session.
- `CameraSession` is the open camera: it receives the frames of the device, discards the warm-up, publishes the newest
  frame, serves snapshots, and stops the device when it is disposed. It also owns the value types of the subsystem:
  `CameraFrame`, `CameraOpenOptions`, and the exceptions (`CameraException` and its four derived types).
- `CameraSnapper` is the cold path: one call that opens a camera, takes one frame, applies the output options (region,
  scale, grid), saves it, and closes the camera again. The command-line tool calls it so that the tool stays a thin
  front-end.

The subsystem knows no capture library: it reaches cameras only through `ICameraSource`, which belongs to the
Cameras subsystem, and it reaches pictures only through the Imaging subsystem.

### Interfaces

**CameraOpener.Open**: Opens a camera and returns a session.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Takes a selector (index, identifier, or name) or a camera description, and optional
  `CameraOpenOptions`; returns a streaming `CameraSession`. Throws `CameraNotFoundException`, `CameraOpenException`,
  `ArgumentException`, or `ArgumentOutOfRangeException` as documented, and leaves no camera open when it throws. A
  camera that several backends report is opened through its preferred backend and, when that cannot be opened, through
  the next one (`session.Camera` is the entry that opened); selecting one backend by its identifier never falls back.
- *Constraints*: The caller owns the session and must dispose it.

**CameraSession.Snapshot**: Returns the newest frame.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Returns a `CameraFrame` without waiting, except that the first call waits for the first frame after
  the warm-up. Safe from any number of threads. Throws `CameraTimeoutException`, `CameraDisconnectedException`, or
  `ObjectDisposedException` as documented.
- *Constraints*: The frame is immutable; it stays valid after the session is disposed.

**CameraFrame.Save**: Saves a frame as a picture file in one call.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Takes a path and optional `ImageOutputOptions`; checks the path, the extension (`.png`, `.jpg`, `.jpeg`,
  `.bmp`, in any letter case, which chooses the format), and the options before the frame is decoded; decodes, applies
  the options, saves, and returns a `SavedImageInfo` (path, size, mean brightness, region of the frame, size of the
  frame). The one-shot snapshot and the daemon save through this method.
- *Constraints*: Overwrites an existing file; releases the decoded and rendered images and the file on every path.

**CameraSnapper.Snap**: Takes one picture and saves it.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Takes a `SnapRequest` (camera, output path, output options, capture options) and returns a `SnapResult`
  (the saved size, the size of the frame, the region of the frame in full-frame pixels, the camera, and the format). The
  camera is closed before the method returns or throws.
- *Constraints*: Overwrites an existing output file. Writes nothing when it throws before the save.

**ICameraSource.Open**: The seam to the capture library (see *Cameras Design*).

- *Type*: In-process .NET interface method.
- *Role*: Consumer (the opener and the snapper call it).
- *Contract*: Starts a camera in a format and delivers its frames to a callback; the returned handle stops it.

### Design

**Frame path.** The device thread calls `CameraSession.OnFrameArrived` for every frame. The method does the whole of
the work done on that thread: it checks that the session is open and streaming, compares the time since streaming
started with the warm-up (a monotonic stopwatch timestamp), allocates one `CameraFrame` around the bytes, publishes it
with one interlocked write, and signals an event. Nothing is queued and no lock is taken, so the device never waits for
a consumer, and a slow consumer never makes the device fall behind.

**Snapshot path.** `Snapshot` checks for disposal and failure, reads the published frame with one volatile read, and
returns it. Only when no frame has been published yet (the first snapshot, during or right after the warm-up) it waits
on the event, without polling, until a frame, a failure, or the disposal arrives, or until the deadline (warm-up plus
first-frame timeout, counted from the start of streaming) passes. A frame whose age exceeds the stale-frame timeout is
refused with `CameraDisconnectedException`, because a camera that was unplugged leaves its last frame in memory.

**Warm-up.** A frame counts only when it arrives at or after the warm-up, measured from the moment `CameraOpener`
told the session that streaming had started. Frames that arrive while the device is still being opened are warm-up by
definition. The default is one second; zero disables it.

**Statistics.** The frame path also increments one atomic counter for every frame of an open session, warm-up frames
included, so that `FramesReceived`, `OpenedAt`, and `LastFrameAge` of a session can be read at any time without a
snapshot and without waiting. A host such as the background daemon uses them to show that a camera is alive.

**Shared snapshot steps.** `CameraSnapper` exposes its request validation, its pixel-crop-against-format check, and its
decode, apply-output-options, and save step as internal members, and its own `Snap` uses them. The Daemon subsystem
calls the same members for cameras that are already open, so a picture taken through the daemon passes the same checks
and has the same bytes as a one-shot snapshot.

**Format policy.** `CameraSelector` ranks the formats that can be converted to a picture. The capture format is an
open-time decision: a camera keeps the format it was opened with, and a crop or scale afterwards can only discard
detail. Without a request the default is the highest resolution that offers at least 15 frames per second (a camera that
reports no rate counts as fast enough), then the highest rate, then JPEG, YUYV, NV12, UYVY, RGB24, RGB32, ARGB32, PNG in
that order; there is no upper limit on the size, and when no format reaches 15 frames per second the highest rate wins,
then the highest resolution. With a request the nearest size wins, then the frame rate that is not below the request,
then the same pixel-format order. A requested size that the camera lacks never fails. The default can be too much for
the USB bandwidth of a hub that serves several cameras; the tool hints at a smaller capture format when a camera cannot
be opened.

**Backend fallback.** A camera that several backends report arrives as the entry of its preferred backend with the
other backends as alternatives (the Cameras subsystem decides the order: Media Foundation, then DirectShow). The opener
tries these entries in order and keeps the first that works; for the one-shot snapshot and the daemon a backend only
works when it also delivers a first frame (`OpenWithFirstFrame`), because a driver can open a device and never stream.
A failed attempt is disposed before the next one starts, so a camera is never open twice; every failure is kept and,
when none works, one `CameraOpenException` names every backend with its reason. The identifier of one backend entry
selects a camera without alternatives and therefore never falls back. A camera without alternatives is opened without
waiting for a frame, which keeps `open` of such a camera as fast as before. If a backend proves unreliable for a class
of devices, the single preference list in `CameraGrouper` is changed; there is no per-device table.

**Disposal.** `CameraSession.Dispose` is idempotent. It marks the session closed, wakes waiting snapshots (which then
throw `ObjectDisposedException`), disposes the device handle (which stops the camera and returns when no callback can
run any more), and drops the held frame.

**Cross-hierarchy dependencies.** The subsystem depends on `ICameraSource`, `CameraInfo`, `CameraFormat`,
`CameraEnumerator`, and `EncodedFrame` of the Cameras subsystem, and on `CameraImage`, `CropRectangle`, and
`ImageOutputOptions` of the Imaging
subsystem (`CameraFrame.ToImage` and the snapper). The Cameras subsystem in turn throws `CameraOpenException` of this
subsystem, so the two namespaces refer to each other by design: the exception is the one failure vocabulary of the
library. The subsystem tests use a fake `ICameraSource` and the real Imaging subsystem.

**Thread safety.** `CameraOpener` and `CameraSnapper` hold no state besides their source. `CameraSession` is fully
thread-safe. `CameraFrame` and `CameraOpenOptions` are immutable.
