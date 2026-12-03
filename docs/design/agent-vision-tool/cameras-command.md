## CamerasCommand

![AgentVisionTool Structure](AgentVisionToolView.svg)

### Purpose

`CamerasCommand` implements the `cameras` command of the tool. Its single responsibility is to print the cameras that
the AgentVisionCore library lists (one for each physical camera, with the backends that report it), and the video
formats each supports, through the `Context` output channels; with `--all-backends` it prints every backend entry
instead. It is a thin front-end: discovering the cameras, grouping and ordering them, and choosing the formats belong to
the library, so the unit contains no camera logic.

### Data Model

`CamerasCommand` holds no state. The class is `internal static`; all data is local to `Run` and its private helpers.

### Key Methods

**Run (context)**: Lists the cameras of the host.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: The listing, or the message that no camera was found, has been written to `context`; no error
  has been reported.

Creates a `CameraEnumerator` with the default source and calls the overload below.

**Run (context, enumerator)**: Lists the cameras that the given enumerator reports. The overload exists so that
tests can list cameras from a source that needs no hardware.

- *Parameters*: `Context context` — output target; `CameraEnumerator enumerator` — the enumerator to list.
- *Returns*: `void`.
- *Preconditions*: neither argument is null.
- *Postconditions*: As above.

Output, for no camera:

```text
No cameras found.
```

and for one or more cameras (the index is the position in the library's list), by default a compact summary:

```text
Cameras found: 1

Camera 0: Integrated Webcam
  Backends:    MediaFoundation (preferred), DirectShow
  Best:        1920x1080 JPEG 30 fps (2 formats)

Add --formats to list every format of each camera.
```

`Backends:` names the backend of the camera, and lists the others, preferred first, when they report the camera too.
`Best:` is the largest picture of the camera and, at that size, its highest frame rate, with the number of formats (a
camera without a format that can be captured says so). It describes what the camera can deliver; the format that a snap
opens is the library's decision. With `Context.Formats` (`--formats`) the command prints the detailed form instead:

```text
Cameras found: 1

Camera 0: Integrated Webcam
  Id:          MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#...
  Backend:     MediaFoundation
  Backends:    MediaFoundation (preferred), DirectShow
  Description: Integrated Webcam
  Formats (2):
    1920x1080  JPEG  30 fps
    640x480    YUYV  30 fps
```

In this form the `Backends:` line is printed only when other backends report the camera too, with the preferred
backend first. The
`Id` and `Backend` lines show the entry that the tool opens. The size and pixel-format columns are padded to the longest
entry of the camera so that the formats line up. The frame rate is written with the invariant culture, with at most
three decimals and no trailing zeros (30, 29.97). A camera without a format that can be captured prints
`Formats:     none that can be captured`. The command writes through `Context.WriteLine`, so `--silent` and `--log`
apply. With `--json` the command writes the object of `JsonOutput.Cameras`, which always carries every format, so
`--formats` changes only the text.

With `Context.AllBackends` the command prints the raw backend entries instead (from `CameraEnumerator.EnumerateAll`,
which reads the source once, so the entries and the camera indexes always agree), one block for each entry, in the
library's order, with the camera list of the same snapshot to say which camera each entry belongs to:

```text
Backend entries found: 3

Backend entry: Integrated Webcam (DirectShow)
  Id:          DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#...
  Description: Integrated Webcam (DirectShow)
  Camera:      0 (alternative to MediaFoundation)
  Formats (2):
    ...

Backend entry: Default (VideoForWindows)
  Id:          VideoForWindows:0
  Description: Default
  Camera:      not listed (this backend cannot be opened)
  Formats (1):
    ...
```

The `Camera:` line is `<index> (preferred entry)`, `<index> (alternative to <backend>)`, or the not-listed note for an
entry that the list hides. Entries are not numbered, because a number always means a camera; an entry is referred to by
its `Id`. No entry gives the message `No backend entries found.`, with exit code 0.

### Error Handling

A null argument is rejected with `ArgumentNullException`. Finding no camera is a normal result: the message is written
and no error is reported, so the exit code stays 0. Failures of the library are not caught: they propagate to
`Program.Main`, which reports an expected failure (see `Program.IsExpectedError`) as `Error: ...` with exit code 1, and
writes any other exception to stderr as an unexpected error and re-throws it.

### Dependencies

- **CameraEnumerator** (`EnumerateAll`), **CameraEnumeration**, **CameraInfo**, and **CameraFormat** of the
  AgentVisionCore library (see *Cameras Design*): the list that is printed.
- **Context** — the output channels `WriteLine`, which honor `--silent` and `--log`, and the `AllBackends`, `Formats`,
  and `Json` flags.

### Callers

- **Program** — calls `Run(context)` when the `cameras` command is given.
