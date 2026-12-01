### CameraEnumerator

![Cameras Structure](CamerasView.svg)

#### Purpose

`CameraEnumerator` turns what an `ICameraSource` reports into the list that applications see, and owns the policy of
that list: it takes a private copy, orders the formats, removes duplicate formats, hands the backend entries to
`CameraGrouper` so that one physical camera is one camera, lists every raw backend entry on request, resolves a selector
to one camera, and treats an empty answer as valid. It also owns the public camera types, which are plain values, so
that applications can list, compare, and choose cameras without referencing the capture library that found them.

#### Data Model

- **CameraFormat** (record): `Width` and `Height` (pixels, positive), `PixelFormat` (name such as `JPEG`, `YUYV`, or
  `NV12`, never empty), and `FramesPerSecond` (`double`, zero when the camera reports no rate, never negative, infinite,
  or not a number). Two formats are equal when all four values are equal. The invariants are enforced by the constructor
  and by `with` expressions: a value that no camera could offer throws (`ArgumentOutOfRangeException` for a size or a
  rate, `ArgumentException` for an empty name). The FlashCap source never produces such a value: it leaves out the
  formats that have no size, and maps a rate that is not a finite positive number to zero.
- **CameraInfo** (record): `Id` (stable identifier, the backend name and the backend's identity joined by a colon,
  never empty), `Name` and `Description` (never null), `Backend` (`DirectShow`, `MediaFoundation`, `VideoForWindows`,
  or `V4L2`; never empty), `Formats` (read-only list of `CameraFormat`, never null, empty when none can be
  captured), and `Alternatives` (read-only list of `CameraInfo`, never null, empty by default): the other backend
  entries of the same physical camera in the order they are tried, never nested (an alternative has no alternatives).
  An internal `GroupKey` is the key of the physical camera, shared by the entry and its alternatives; `GroupKeyOrId`
  returns it, or the `Id` for a value that was not built by the list, so a hand-built description is its own camera.
  Record equality compares `Formats` and `Alternatives` by reference. The invariants are enforced like those of the
  format.
- **Readable text** (`ToString` of both records): a `CameraFormat` reads `1920x1080 JPEG 30 fps`, with the rate written
  with up to three decimals (`29.97 fps`) and left out when it is zero (`1920x1080 JPEG`); a `CameraInfo` reads
  `Integrated Webcam (MediaFoundation + DirectShow, 17 formats)`: the name, the backend of the entry followed by the
  backends of its alternatives joined by `+`, and the number of formats of the entry (`1 format` in the singular). Both
  are formatted with the invariant culture, so the text does not change with the culture of the thread. The tool and the
  examples use these texts instead of building their own, so every front-end shows a camera in the same words.
- **ICameraSource** (interface): two methods: `GetCameras`, which returns the cameras available now, and `Open`, which
  starts a camera streaming in a format and delivers its frames to a callback (see *FlashCapCameraSource*; the
  enumerator itself only uses `GetCameras`).
- **CameraEnumerator** (class): one read-only field, the source. No other state.

Invariants: the list returned by `Enumerate` is never null, has one camera for each physical camera, and its cameras and
formats are in the documented order without duplicate formats.

#### Key Methods

**Constructor (default)**: Creates the enumerator with the default source, a `FlashCapCameraSource`.

**Constructor (source)**: Creates the enumerator with the given source.

- *Parameters*: `ICameraSource source` - must not be null.
- *Preconditions*: `source` is not null.
- *Postconditions*: Later `Enumerate` calls use `source`.

**Enumerate**: Lists the cameras that are available now, one for each physical camera.

- *Returns*: `IReadOnlyList<CameraInfo>`, never null.
- *Postconditions*: The result does not share any list with the source.

Algorithm: ask the source for its entries; for each entry, order its formats by pixel count (width times height)
descending, then frames per second descending, then pixel format name in ordinal order, then width descending, after
removing duplicates (two different formats with the same pixel count, rate, and pixel format name differ in their
width and height, so the width decides and no pair of different formats is left tied); give the entries to
`CameraGrouper.Group`, which merges the entries of one device, hides the entries that cannot be opened, and orders the
cameras by name and then by device key (see *CameraGrouper*); return the result as a read-only list. The ordering is
performed on the private copy, never on the source's list, and the formats of each entry are copied into a new list.

**EnumerateBackends**: Lists every backend entry that the source reports, without grouping or hiding.

- *Returns*: `IReadOnlyList<CameraInfo>`, never null; no entry has alternatives.

Algorithm: the same private copy and format ordering as `Enumerate`, then the entries ordered by backend and then
identifier, both ordinal. This is the raw view that `cameras --all-backends` prints; it includes the hidden entries,
which `Find` cannot select, because they are not in the camera list.

**EnumerateAll**: Lists the cameras and the backend entries from one read of the source.

- *Returns*: a `CameraEnumeration` with `Cameras` (as `Enumerate` returns them) and `Backends` (as `EnumerateBackends`
  returns them), never null.

Algorithm: read the entries once, then give the same private copy to `CameraGrouper.Group` and to the backend ordering
of `EnumerateBackends`, so that a camera that is attached or removed during the call cannot make the two lists
disagree. The tool uses it for `cameras --all-backends` and `cameras --json`.

**Find (string)**: Finds the camera that a selector names.

- *Returns*: the `CameraInfo` that `CameraSelector.SelectCamera` selects from the result of `Enumerate`.
- *Errors*: `CameraNotFoundException` when nothing matches, `ArgumentException` for an empty selector or a name that two
  cameras share, `ArgumentNullException` for a null selector.

**Find (int)**: Finds the camera at an index; a negative index throws `ArgumentOutOfRangeException`, and otherwise the
index is resolved as the text of the number, so both overloads follow one set of rules.

#### Error Handling

A null source is rejected by the constructor with `ArgumentNullException`. A source that returns null breaks its
contract; `Enumerate` and `EnumerateBackends` throw `InvalidOperationException`. Any other exception of the source (for
example a failure inside the capture library) is not caught or translated and reaches the caller unchanged. An empty
list is not an error and is returned as is.

#### Dependencies

- **ICameraSource**: the source of the camera descriptions.
- **FlashCapCameraSource**: created by the default constructor only; the enumerator never uses a FlashCap type.
- **CameraGrouper**: groups the entries of the source into physical cameras.
- **CameraSelector** (Capture subsystem): resolves the selector of `Find`. The Cameras subsystem therefore depends on
  one unit of the Capture subsystem, as the sources of the Cameras subsystem already use the Capture exceptions.

#### Callers

The `CamerasCommand` unit of the AgentVisionTool system, the opener, the snapper, and the camera registry (which each
read the same list), and any application that references the library.
