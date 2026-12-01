## Cameras

![Cameras Structure](CamerasView.svg)

### Overview

The `Cameras` subsystem lists the video capture devices of the host and the video formats each one supports, and it
starts a camera streaming so that the Capture subsystem can take its frames. It separates two responsibilities so that
each can change and be tested on its own: *discovering and driving* the devices, which depends on the operating system
and on the FlashCap OTS library, and *listing* them, which is policy. The namespace is documented by the internal
`NamespaceDoc` class (`NamespaceDoc.cs`), whose summary, remarks, and getting-started example the API reference shows;
the example is compiled and run by `NamespaceExampleTests`. `ICameraSource` and `EncodedFrame` stay public as the
supported seam for custom cameras and for tests without hardware.

The subsystem contains four units:

- `CameraEnumerator` owns the policy of the camera list (copy, order, de-duplicate, empty is valid), the raw listing
  of backend entries, the lookup of one camera, and the public camera types `CameraInfo`, `CameraFormat`, and
  `ICameraSource`.
- `CameraGrouper` (internal) decides which backend entries are one physical camera, which entry is preferred, which
  entries are hidden, and the order of the cameras.
- `FlashCapCameraSource` is the default source: it translates what FlashCap describes into the camera types and opens a
  described camera.
- `FlashCapCameraDevice` (internal) is one streaming FlashCap device: it delivers each frame as an `EncodedFrame`
  (a public value type that it owns) and stops the device deterministically. `FlashCapCameraSource` and
  `FlashCapCameraDevice` are the only units that reference FlashCap.

The subsystem keeps no state between calls except the devices that it was asked to open, each of which belongs to the
caller of `Open`.

### Interfaces

**CameraEnumerator.Enumerate**: Lists the cameras that are present now.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Returns a read-only list of `CameraInfo`, one for each physical camera, ordered by name (ignoring letter
  case) and then by a key of the device, each with its `CameraFormat` list ordered largest and fastest first. A camera
  that several backends report is one entry: the preferred backend (Media Foundation, then DirectShow, then
  AVFoundation, then V4L2), with the other backends in `Alternatives`; the Video for Windows entries are not listed. The
  list is empty, not an error, when there is no camera. A camera's position in the list is its index; its `Id` is the
  stable identifier of the listed entry.
- *Constraints*: Failures of the source propagate unchanged.

**CameraEnumerator.EnumerateBackends**: Lists every backend entry that the source reports.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Returns a read-only list of `CameraInfo` without alternatives, ordered by backend and then identifier,
  including the entries that `Enumerate` hides. It is the diagnostic view behind `agentvision cameras --all-backends`.

**CameraEnumerator.EnumerateAll**: Lists the cameras and the backend entries from one read of the source.

- *Type*: In-process .NET instance method; part of the public API.
- *Role*: Provider.
- *Contract*: Returns a `CameraEnumeration` with `Cameras` (as `Enumerate`) and `Backends` (as `EnumerateBackends`),
  both made from one read, so a camera attached or removed meanwhile cannot make them disagree.

**CameraEnumerator.Find**: Finds one camera by index, name, or the identifier of a backend entry.

- *Type*: In-process .NET instance methods (`Find(string)` and `Find(int)`); part of the public API.
- *Role*: Provider.
- *Contract*: Returns the camera as `Enumerate` lists it for an index or a name, and exactly the named backend entry,
  without alternatives, for an identifier. Throws `CameraNotFoundException` when nothing matches and
  `ArgumentException` for a name that two cameras share.

**ICameraSource**: The seam through which cameras are described and opened.

- *Type*: In-process .NET interface; part of the public API.
- *Role*: Consumer (the enumerator and the Capture subsystem call it); applications and tests may provide it.
- *Contract*: `GetCameras` returns the cameras that are available now, in any order, as an empty list when there are
  none. `Open` starts a camera in a given format, delivers every frame of it to a callback as an `EncodedFrame`, and
  returns a handle whose disposal stops the camera and returns when no callback can run any more; it throws
  `CameraOpenException` when the camera cannot be opened.
- *Constraints*: No FlashCap type appears in the interface or in the camera types.

**FlashCap**: The OTS library that discovers and drives the devices.

- *Type*: In-process .NET library calls.
- *Role*: Consumer (only `FlashCapCameraSource` and `FlashCapCameraDevice`).
- *Contract*: See *FlashCap Integration Design*.
- *Constraints*: FlashCap types never leave these two units.

### Design

`CameraEnumerator` holds an `ICameraSource`. Its default constructor creates a `FlashCapCameraSource`, which is the
only place where the default capture library is named; a second constructor accepts any other source, which is how
applications and tests supply cameras without hardware. `Enumerate` asks the source on every call, because cameras can
be attached and removed while an application runs, then copies what the source returned, orders the formats, and gives
the entries to `CameraGrouper`, which merges the entries of one physical camera and orders the cameras.

`FlashCapCameraSource` asks FlashCap for its device descriptors and maps each one to a `CameraInfo`: the identifier
is the backend name, a colon, and the backend's own identity (an identity is only unique within its backend); the
characteristics FlashCap marks as unknown are dropped, and the rest become `CameraFormat` values. A device with no
usable format is still reported, with an empty format list, so that the user can see that it exists.

To open a camera, `FlashCapCameraSource` asks FlashCap for the descriptors again, finds the one with the identifier of
the camera and the characteristics that match the chosen format exactly, and gives them to `FlashCapCameraDevice`, which
opens and starts the device and delivers its frames. FlashCap is asked to keep at most one frame waiting and to drop
frames while the callback is busy: the library only ever wants the newest frame, so a slow consumer never builds a
backlog.

**One entry per camera.** FlashCap reports one entry for each backend. On Windows one physical camera usually appears
three times (DirectShow, Media Foundation, and Video for Windows), and the Video for Windows entry named `Default` is
not a real device. `FlashCapCameraSource` still reports every entry with its backend and merges nothing; the merge
belongs to `CameraGrouper`, which uses the device path that DirectShow and Media Foundation both put in their
identifiers (see *CameraGrouper*), so two cameras of one model stay two cameras. The Video for Windows backend is a
legacy backend that needs a window message pump, so FlashCap usually cannot open it from a console application (the open
times out); the grouper hides its entries, and `EnumerateBackends` still shows them. A physical camera cannot be opened
through two backends at the same time, which is why the daemon keeps one session for each physical camera.

**Collaboration.** The caller creates a `CameraEnumerator` and calls `Enumerate`; the enumerator calls
`ICameraSource.GetCameras`; the default source calls FlashCap; the enumerator orders the formats and the grouper merges
and orders the cameras. To capture, the `CameraOpener` of the Capture subsystem calls `ICameraSource.Open`; the default
source finds the device and the `FlashCapCameraDevice` streams it. `Find` selects with the `CameraSelector` of the
Capture subsystem, so the Cameras subsystem depends on that one unit (the sources already throw the exceptions of the
Capture subsystem). The enumerator and the source are stateless, so the subsystem is as thread-safe as the source it
uses; every `Open` call produces an independent device.
