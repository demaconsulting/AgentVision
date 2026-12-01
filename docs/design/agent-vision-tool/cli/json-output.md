### JsonOutput

#### Purpose

`JsonOutput` holds the schema of the result that the commands write with `--json`, in one place, so that the documented
member names and error kinds have one definition: the error kinds, the shared objects (format, camera, output), and the
writer. The `--json` topic of the built-in help documents the schema for users.

#### Data Model

An internal static class without state. The results are `System.Text.Json.Nodes` objects. The writer is compact (one
line) with a relaxed encoder, so that paths stay readable.

#### Key Methods

**ErrorKind(exception)**: Maps a failure to a stable kind: `invalidArguments` (argument and invalid-operation
exceptions, and a daemon request that was invalid), `cameraNotFound`, `cameraOpen`, `cameraDisconnected`,
`cameraTimeout`, `noCameraOpen`, `daemonNotRunning`, `protocolVersion` (a daemon of another version or an unreadable
answer), `daemon`, `io`, `image`, and `internal`. A request error of the daemon keeps its own kind.

**Serialize(node)**: One compact line. **Format**, **Formats**, **Cameras**, **SnapCamera**, **SnapOutput**, and
**DaemonCamera** build the shared objects: a format is `{width, height, pixelFormat, framesPerSecond}`, an output is
`{path, fullPath, width, height, region, composite, meanBrightness, dark}` with the brightness rounded to four decimals,
and a camera of a snap carries the format, whether the snap opened it, and its frame (`width`, `height`, `sequence`,
`capturedAt`). **Cameras** gives every listed camera its formats and backends, and with the backend entries
(`--all-backends`) also each entry's formats and the entries that cannot be opened, each with `formatCount`, `formats`,
and the reason.

The result of a command, its `ok`, `command`, and `warnings` members, and the error object are assembled by `Context`
(`WriteJsonResult` and `ReportError`), which owns the warnings of a run.

#### Error Handling

None: the unit builds values. A failure that `ErrorKind` does not know is an `internal` error.

#### Dependencies

The types of the library that it describes (`CameraInfo`, `CameraFormat`, `SnapFrame`, `SavedImageInfo`, and the daemon
results and error kinds).

#### Callers

`Context`, `CamerasCommand`, `SnapCommand`, `DaemonControlCommands`, and `Program`.
