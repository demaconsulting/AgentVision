### CameraGrouper

![Cameras Structure](CamerasView.svg)

#### Purpose

Windows reports one physical camera once for each capture backend (Media Foundation, DirectShow, and Video for
Windows), so the raw list of the capture library shows a webcam two or three times. People and AI agents choose
cameras, not backends, so `CameraGrouper` turns the backend entries into one `CameraInfo` for each physical camera.
It is an internal, stateless, pure function of the entries it is given: it reads nothing from the machine, which is
why every rule can be tested exactly with plain descriptions.

#### Data Model

`CameraGrouper` has no state. It reads and builds `CameraInfo` values (see *CameraEnumerator*):

- **Device key** of an entry: the part of the identifier after the first colon, when it starts with `\\?\` and contains
  `#{`, followed later by `}`; the key is the text before the last `#{`, in lower case. Example for the integrated
  webcam of a real machine: `\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000`. DirectShow and Media Foundation report
  the same path for one device and differ only in the interface class that follows (`{65e8773d-...}` for DirectShow,
  `{e5323777-...}` for Media Foundation). Two cameras of one model differ in the per-device instance
  (`6&1559a4f4&0&0000`). An identifier that is not such a path (a V4L2 node, a Video for Windows number, a virtual
  device) has no device key.
- **Backend rank**: Media Foundation 0, DirectShow 1, AVFoundation 2, V4L2 3, any other backend 4. This one list is the
  single place to change the preference if a backend proves unreliable for a class of devices.
- **Group key** of a camera: its device key; for a camera without one, `name:` followed by the smallest lower-case name
  and the smallest lower-case identity (the identifier after the backend prefix) of its entries, so the key does not
  depend on which backend is preferred. A counter is appended when two groups would share a key (two entries that
  report the very same identifier), so two entries are never one session.

#### Key Methods

**Group**: Groups backend entries into physical cameras.

- *Parameters*: `IReadOnlyList<CameraInfo> entries` - the entries as the source reports them, with their formats in the
  final order. Must not be null.
- *Returns*: one `CameraInfo` for each physical camera: the preferred entry with the other entries as `Alternatives`,
  all carrying the group key; ordered by name (ordinal, ignoring letter case) and then by group key (ordinal).

Algorithm: (1) drop the entries of the Video for Windows backend, and sort the rest by backend rank, backend name, and
identifier, so that nothing below depends on the order of the source; (2) in that order, entries with a device key join
the group of that key, or start it; (3) in the same order, an entry without a device key joins the first group that has
an entry of the same name (ignoring letter case) and no entry of the same backend, or starts a group of its own, so two
cameras of one backend that share a name always stay two cameras; (4) for each group, order its entries by backend rank,
backend name, and identifier, make the first the listed camera and the rest its alternatives (each without alternatives
of its own), and give all of them the group key; (5) order the cameras by name and key.

**DeviceKeyOf**, **IsHidden**, and **BackendRank**: the three rules that `Group` uses, exposed to the tests of the unit.

#### Error Handling

A null list of entries (or a null entry given to one of the three rules) throws `ArgumentNullException`. No other
failure is possible: an entry that cannot be grouped is a camera of its own. An empty list gives an empty list.

#### Dependencies

- **CameraInfo**: the entry and the result type. No other unit is used.

#### Callers

`CameraEnumerator` calls `Group` on every `Enumerate`.
