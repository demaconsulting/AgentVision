### FlashCapCameraDevice

![Cameras Structure](CamerasView.svg)

#### Purpose

`FlashCapCameraDevice` is one FlashCap capture device that is streaming. It contains the part of capturing that
cannot be written without FlashCap: opening the device with a "latest frame only" strategy, copying each image out of
FlashCap's reusable buffer into an `EncodedFrame`, and stopping and releasing the device in a bounded time. Everything
that is policy (which camera, which format, warm-up, what a stale camera means) is in the Capture subsystem. The unit is
internal, so no FlashCap type crosses the library's boundary, and it is the owner of the public `EncodedFrame` value:
the bytes of a complete JPEG, PNG, or BMP file, the time the camera reports for the frame, and its frame number.

#### Data Model

- **gate** (private object): serializes the frame callback with disposal.
- **frameArrived**, **faulted** (private read-only delegates): the receivers of the frames and of the failures.
- **device** (`CaptureDevice?`): the FlashCap device, set once before the object is handed out.
- **disposeGate** (private object): serializes disposers; the first does the cleanup and the others wait on it.
- **disposed** (bool, under the gate): whether disposal has started.
- **cleanedUp** (bool, under the dispose gate): whether the cleanup has finished.
- **OpenTimeout** (15 seconds) and **StopTimeout** (5 seconds): the bounds on opening and starting, and on each of the
  two steps of stopping.
- **EncodedFrame** (sealed record): `Data` (bytes), `Timestamp`, and `FrameIndex`. The constructor and the `Data`
  initializer (so also a copy made with `with`) reject null data (`ArgumentNullException`) and empty data
  (`ArgumentException`), because a frame is a complete image file.

#### Key Methods

**Open** (static): Opens a descriptor and starts the device.

- *Parameters*: the FlashCap descriptor, the video characteristics, the camera name (for messages), and the two
  callbacks.
- *Returns*: the streaming device; the caller disposes it.
- *Algorithm*: open the descriptor with automatic transcoding, no scattering, and a queue of one frame, which makes
  FlashCap drop frames while the callback is busy, so that only the newest frame is ever waiting; wait for the open
  for at most the open timeout; start the device and wait for that for at most the open timeout. A device that opened
  too late is disposed in the background. A device that opened but did not start is disposed before the failure is
  reported.

**OnPixelBufferArrived** (private): The FlashCap callback. Under the gate: return if disposed; copy the image of the
pixel buffer (FlashCap returns JPEG and PNG as they are, raw 24-bit and 32-bit frames as a bitmap file with a file
header, and YUV frames converted to a 24-bit bitmap file) and pass an `EncodedFrame` to the receiver. A failure of the
copy or of the receiver is passed to the fault receiver, and a failure of the fault receiver itself is swallowed (there
is nothing left to report it to); neither is ever thrown into FlashCap, because an exception that reaches FlashCap's
processing thread would end the stream of frames. The queue of one frame means that frames that arrive while the
callback is busy are dropped (the newest frame waits and the older ones are lost), so the unit delivers the newest
frames and not every frame.

**Dispose**: Idempotent and never throws. Under the dispose gate (one disposer at a time: a concurrent caller waits
until the first has finished, so every caller returns only when the device is stopped), and under the gate, set the
disposed flag (this waits for a callback that is running and shuts off later ones), then stop the device and dispose
it, each step with a bounded wait whose failure is ignored; a device whose stop never finishes is left to FlashCap
after the bound. It must not be called from inside a callback.

**States**: a device is *Streaming* from the moment `Open` returns until `Dispose` sets the disposed flag; after that
it is *Disposed*, and a frame that FlashCap still delivers is ignored by the flag.

#### Error Handling

Failures to open or start (an exception from FlashCap or a timeout) become `CameraOpenException` with the camera name in
the message and the FlashCap exception as the inner exception. A timeout, or a task that FlashCap cancels because the
backend never answers (whose own message, "A task was canceled.", says nothing), is reported as a backend that did not
open (or start) the device within the open timeout. For the legacy VideoForWindows backend, which needs a window
message pump that a console application does not have, the message adds that this backend is often unsupported and is
not listed, and that the camera should be selected by its index or name, which opens it through the Media Foundation or
DirectShow backend. A camera that another application holds is not given its own exception type: FlashCap reports it
through backend-specific failures (a Media Foundation or DirectShow error code on Windows, an errno text on Linux) that
cannot be told apart from other open failures without real cameras to verify against, so the failure stays a
`CameraOpenException` whose message names the camera and carries the FlashCap exception; callers that want to retry
retry any `CameraOpenException`. Cleanup failures are ignored on purpose: a
cleanup that
throws would hide the failure that led to it, and the device is being abandoned. FlashCap gives no unplug event on every
backend, so a camera that disappears is detected by the session as a silence of frames, not here.

#### Dependencies

- **FlashCap** (OTS): `CaptureDeviceDescriptor`, its open extension, `CaptureDevice` with its start and stop,
  `PixelBufferScope`, `PixelBuffer` and its image copy, `TranscodeFormats`, and `VideoCharacteristics`. See *FlashCap
  Integration Design*.
- **CameraOpenException** of the Capture subsystem.

#### Callers

`FlashCapCameraSource.Open`.
