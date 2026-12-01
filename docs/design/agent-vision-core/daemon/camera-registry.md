### CameraRegistry

![Daemon Structure](DaemonView.svg)

#### Purpose

`CameraRegistry` holds the open ("hot") cameras of the daemon. It exists so that the request handling is free of
concurrency details: it guarantees that many simultaneous requests for one camera open it exactly once, that different
cameras open independently and in parallel, that closing a camera never disturbs another, and that a session that
failed is removed so that the next request opens the camera afresh. It also keeps the camera list, so that a hot snap
does not enumerate devices.

#### Data Model

- **entries** (dictionary, group key of the camera to entry): one entry per physical camera that was ever opened, so
  every backend entry of a camera shares one entry (`CameraInfo.GroupKeyOrId` is the key). An entry holds a
  **gate** (a lock object that serializes opening and closing that camera), the open **session** (or null), and the
  **options** it was opened with. Entries are never removed; there are as many as cameras.
- **cameras** (`IReadOnlyList<CameraInfo>?`): the list of the latest enumeration, or null when it must be read again.
- **closed** (bool): set by `Shutdown`; no camera opens afterwards.
- One lock object protects the dictionary, the list, and the flag. It is never held while a camera is opened or closed.
- **Records**: `OpenedCamera` (session, index, already open), `ClosedCamera` (camera, format, index), and
  `CameraStatusEntry` (camera, format, index, opened at, frames received, last frame age, state).

#### Key Methods

**GetOrOpen**: Returns the session of a camera, opening the camera when it is not open.

- *Algorithm*:
  1. Resolve the selector against the cached list (reading the list when there is none, and again when nothing
     matches). If the camera has an open session, return it as already open: no device was enumerated.
  2. Otherwise read the list again (unless the lookup just did), because the camera may be new or the order may have
     changed, and resolve again.
  3. Take the gate of that camera. If another request opened the camera while this one waited, return its session.
     Otherwise validate the options, open the camera with `CameraOpener.OpenWithFirstFrame`, and store the session. A
     camera that several backends report is opened through its preferred backend and, when that fails to open or
     delivers no frame, through the next one; the session that works is the one kept hot (a camera without another
     backend is opened without waiting for a frame, so `open` stays fast for it).
  4. An open session is returned for an index or a name whichever backend it runs on. A request that names the
     identifier of a backend entry (the selector then returns that entry without alternatives) must meet the entry that
     is open: when the open session runs through another backend entry the call throws `CameraOpenException` that names
     the backend that is open and says to close the camera first or to select it by index or name, so the device is
     never opened a second time. This check applies on the fast path and under the gate.
- *Postconditions*: at most one session per physical camera; a failed open leaves no session.

**Close**: Takes the gate of the named camera (so it waits for an open that is running), removes the session, stops it
outside the gate, and returns the camera; returns null when the camera is not open.

**CloseAll** and **Shutdown**: Close every session, ordered by index. `Shutdown` first sets the closed flag, so a
request that races with it cannot open a camera behind it. Both are idempotent. `Dispose` is `Shutdown`.

**Evict**: Removes the given session from its entry (only when it is still the entry's session), forgets the camera
list, and disposes the session.

**GetStatus**: Describes every open session: camera, format, index in the latest list (found by group key, so a session
opened through an alternative backend has its camera's index), open time, frames received, age
of the latest frame, and the state. The state is `starting` before a frame was served, `stale` when the age exceeds the
stale-frame timeout of the options, and `streaming` otherwise. It takes no gate and never enumerates devices.

#### Error Handling

Selector failures (`ArgumentException`, `CameraNotFoundException`), option failures (`ArgumentOutOfRangeException`), and
open failures (`CameraOpenException`) propagate to the handler, which maps them. After shutdown `GetOrOpen` gives
`ObjectDisposedException`. A failed open releases the gate and leaves the entry without a session.

#### Dependencies

- **CameraOpener**, **CameraSelector**, **CameraSession**, and **CameraOpenOptions** of the Capture subsystem, and
  **CameraEnumerator**, **ICameraSource**, **CameraInfo**, and **CameraFormat** of the Cameras subsystem.

#### Callers

`DaemonRequestHandler` (every camera operation) and `DaemonServer` (which shuts the registry down when it stops).
