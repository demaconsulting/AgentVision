### CameraSelector

![Capture Structure](CaptureView.svg)

#### Purpose

`CameraSelector` decides which camera and which format a request means. It exists as a separate unit because these
two decisions are the policy that is easiest to get wrong and hardest to test through hardware: how a user's words
map to exactly one camera, and which of the formats a camera offers is the best match for a request. Both are pure
functions of their arguments, so every rule is tested exactly.

#### Data Model

The unit is an internal static class without state. Its constants are the policy values: the preferred order of the
pixel formats (`JPEG`, `YUYV`, `NV12`, `UYVY`, `RGB24`, `RGB32`, `ARGB32`, `PNG`; the formats `RGB8`, `RGB15`, and
`RGB16` and unknown formats are not candidates), and the default minimum frame rate (15 frames per second). There is no
default size limit: the default is the highest resolution.

#### Key Methods

**SelectCamera**: Finds the camera that a selector names.

- *Parameters*: the cameras in enumeration order (`IReadOnlyList<CameraInfo>`, one for each physical camera), and the
  selector text (`string`).
- *Preconditions*: neither is null; the selector is not empty or white space.
- *Returns*: the camera (`CameraInfo`).
- *Algorithm*: trim the selector; a text of digits only, of any length, is an index into the list (an index that is out
  of range, including a number too large for a 32-bit integer, is an error and is not retried as a name); otherwise
  an exact, ordinal identifier match against the preferred entry or any alternative of each camera wins, and returns
  exactly that entry (`entry with { Alternatives = [], GroupKey = ... }`), without alternatives, so that a caller that
  names a backend never falls back to another one, and still known as the entry of its camera (the group key of the
  camera, or its identifier for a hand-built description); otherwise the cameras whose name equals the text ignoring
  letter case are collected: one is the answer, as listed (preferred entry and alternatives), and more than one is an
  error that lists the index and identifier of each candidate, so a name never means "the first one". Because the list
  shows one physical camera once, a name that two backends of one camera share is not ambiguous. An entry that the list
  hides (a Video for Windows entry) is not in the list, so it is not found by its identifier either. No match throws
  `CameraNotFoundException`.

**SelectFormat**: Chooses the format to open.

- *Parameters*: the camera (`CameraInfo`), and the options (`CameraOpenOptions`; only the size and frame rate are used).
- *Returns*: one of the formats of the camera (`CameraFormat`).
- *Algorithm*: keep the formats whose pixel format is in the preference list; if none remain throw
  `CameraOpenException`. Compute for each remaining format a key of numbers (smaller is better) and take the first
  format with the smallest key, comparing the numbers one after the other:
  - *No size requested*: rate gate (a requested rate that the format reaches, or without a request at least 15 frames
    per second or an unknown rate), rate distance, area (larger is better, with no upper limit), frame rate (higher is
    better), pixel-format preference. When no format passes the gate and no rate was requested, the key is the rate
    gate, then the frame rate (higher is better), then the area (larger is better), then the pixel-format preference, so
    that a slow camera opens in its fastest mode. Whether any format passes the gate is decided once for the whole list
    before the keys are built.
  - *Size requested*: the sum of the absolute differences of the requested dimensions (an unspecified dimension counts
    zero), then the rate gate and distance when a rate was requested, then the frame rate, then the pixel-format
    preference. A requested rate that no format reaches is not an error: every format fails the gate equally, so the
    distance decides and the format with the highest rate below the request (the closest one) wins.

#### Error Handling

A null argument gives `ArgumentNullException` and an empty selector gives `ArgumentException`. A selector without a
match gives `CameraNotFoundException`, whose message lists every available camera as index, name, and backend (or says
that none is available) and which carries the selector and the list. An ambiguous name gives `ArgumentException` that
names the index and identifier of each candidate. A camera without a usable format gives `CameraOpenException` that
names the camera and the supported pixel formats.

#### Dependencies

- **CameraInfo** and **CameraFormat** of the Cameras subsystem, and **CameraOpenOptions** of this subsystem (as input).
- **CameraNotFoundException** and **CameraOpenException** (as output).

#### Callers

`CameraOpener`, `CameraSnapper`, the camera registry of the daemon, and `CameraEnumerator.Find`.
