### DaemonProtocol

![Daemon Structure](DaemonView.svg)

#### Purpose

`DaemonProtocol` defines what a client and the daemon say to each other and how it is written on a stream: one JSON
object per line, with a version, a command, and flat options. It exists so that the format is in one place, can be
tested without a pipe, and can be spoken by any program. The wire format is internal to the library: the type and its
request, response, error, and fraction-region records are `internal`, and the version is published to consumers as
`DaemonClient.ProtocolVersion`. It also owns the public answer records and error kinds that the client returns (in
`DaemonResults.cs`, in the child namespace `Daemon.Protocol`, so that they do not bury the entry points of the
`Daemon` namespace), and the exception types of the daemon (`DaemonException`, `DaemonNotRunningException`,
`DaemonProtocolException`, and `DaemonRequestException`), which are the failure vocabulary of the whole subsystem.

#### Data Model

- **ProtocolVersion** (const, 3; the public mirror is `DaemonClient.ProtocolVersion`) and **MaxLineBytes** (const,
  65536).
- **Commands** (consts): `ping`, `status`, `open`, `close`, `snap`, `shutdown`.
- **DaemonRequest** (record): `Version` (`v`), `Command` (`cmd`), and the optional `Camera` (a selector, or `all` for a
  snap), `Outputs` (the files of a snap, see below), `CaptureWidth` (`captureWidth`), `CaptureHeight`
  (`captureHeight`), `FramesPerSecond` (`fps`), `WarmUpMilliseconds` (`warmupMs`), and `All`.
- **DaemonOutputRequest** (record): one file of a snap: `Path`, the region in one of three alternative forms (`Crop` as
  `CropRectangle?` in pixels, `Region` as `DaemonFractionRegion?` in fractions, or `Cells` as text such as `C3:D4`), the
  scale (`MaxSize` in pixels, or `Scale` as a factor), and the grid (`Grid`, and `GridSize` as `CxR` text).
- **DaemonFractionRegion** (record): `X`, `Y`, `Width`, and `Height` as fractions of the frame.
- **DaemonResponse** (record): `Version` (`v`), `Ok`, `Error`, and at most one payload: `Ping`, `Status`, `Open`,
  `Close`, or `Snap`. Null members are not written.
- **DaemonError** (record): `Kind` (text, camel case) and `Message`; `ErrorKind` maps the text to `DaemonErrorKind`
  by comparing it with the camel-case name of each kind (ignoring letter case), so a text that is not a name, such as a
  number, is `Internal` like any other unknown text.
- **DaemonErrorKind** (enum): `CameraNotFound`, `CameraOpen`, `CameraDisconnected`, `CameraTimeout`, `InvalidRequest`,
  `Io`, `Image`, `ProtocolVersion`, `NoCameraOpen`, `Internal`. It lives in `DaemonResults.cs` in the child namespace
  `DemaConsulting.AgentVision.Core.Daemon.Protocol`.
- **Payload records** (in `DaemonResults.cs`, namespace `DemaConsulting.AgentVision.Core.Daemon.Protocol`):
  `DaemonPingResult`, `DaemonStatusResult`, `DaemonCameraStatus`, `DaemonCameraSummary`, `DaemonOpenResult`, and
  `DaemonCloseResult`. The answer to a snap is the `SnapResult` of the Capture subsystem itself (the files, with the
  size, region, frame size, and `meanBrightness` of each, the frames with camera, size, `sequence`, `capturedAt`, and
  `openedNow`, and `requestedFormat` only when it differs from the open format of the camera), so that both routes
  return one type.
- **Exceptions**: `DaemonException` (base), `DaemonNotRunningException`, `DaemonProtocolException`, and
  `DaemonRequestException` (with the `DaemonErrorKind`).
- **JSON options**: camel-case names, case-insensitive reading, null members omitted, no indentation, relaxed escaping
  so paths stay readable. The serializer is culture-invariant, so numbers always use a point.

#### Key Methods

**Serialize** (request and response): Writes the JSON text of a message, which never contains a line feed.

**ParseRequest**: Reads the envelope first with a JSON document: the line must be an object with a numeric `v` and a
text `cmd` (member names are found without regard to letter case, like every other member, so the hand-read envelope and
the serializer never disagree about a line). When the version is not 3 and the command is not `ping` or `shutdown`, it
returns a request with only the
envelope filled, because the other members may mean something else in that version. Otherwise it reads the whole
request; unknown members are ignored.

**ParseResponse**: Reads a response. The line must be a JSON object with a numeric `v` and a boolean `ok` (found in any
letter case, as for requests; `TryReadEnvelope` reads the same two members for a daemon of another version), and a
failure
(`ok` false) must carry an `error`; a line that is empty, is not a valid response, lacks one of these members, has a
member of the wrong type, or describes a camera that no camera can be (a format without a size, for example) gives
`DaemonProtocolException`. A response is therefore never accepted because it happens to deserialize.

**TryReadEnvelope**: Reads only `v` and `ok` of a response (`v` must be a number and `ok` a boolean, otherwise it
returns false), which every version shares, so a client can recognize the version of any daemon and accept its answer to
`ping` or `shutdown`.

**IsVersionExempt**: True for `ping` and `shutdown`.

**WriteLineAsync**: Encodes the text as UTF-8, rejects a line with a line feed or above the limit, appends a line feed,
writes, and flushes.

**ReadLineAsync**: Reads chunks until a line feed or the end of the stream. The bytes of the line are kept up to the
limit; beyond it they are only counted and thrown away until the end of the line, so a peer can finish writing and read
the error, and the memory stays bounded. Bytes after the first line feed are dropped (one request per connection). A
carriage return before the line feed is removed. Returns null when the stream ends before any byte.

#### Error Handling

A malformed, empty, or too long line gives `DaemonProtocolException`; the server turns it into an `invalidRequest`
answer and the client reports it. `ReadLineAsync` and `WriteLineAsync` propagate `IOException` (the peer is gone) and
`OperationCanceledException` (the caller's timeout).

#### Dependencies

- `System.Text.Json` and `System.IO` of the base class library.
- `CameraFormat` of the Cameras subsystem and `CropRectangle` of the Imaging subsystem, which travel in the records.

#### Callers

`DaemonRequestHandler`, `DaemonServer`, `DaemonClient`, and the tests (including those that speak raw lines).
