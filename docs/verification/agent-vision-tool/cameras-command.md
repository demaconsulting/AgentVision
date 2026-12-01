## CamerasCommand

### Verification Approach

`CamerasCommand` is verified with unit tests defined in `CamerasCommandTests.cs`. The tests call the overload that takes
a `CameraEnumerator`, built over a hand-written camera source from the test support folder, so no camera hardware is
needed. They use a real `Context` and capture the console output and the log file. The AgentVisionCore library is a
documented dependency of the unit (see the design), so the real `CameraEnumerator` is used.

### Test Environment

N/A - standard test environment. No camera is required.

### Acceptance Criteria

- All unit tests pass with zero failures.
- A source without cameras gives the message `No cameras found.` and exit code 0.
- Each camera is printed with its index, name, backends, and best resolution and frame rate; with `--formats` also its
  identifier, backend, description, and aligned formats.
- A camera that several backends report is printed once, with its backends, and the hidden entry is not printed.
- With `--all-backends` every backend entry is printed with the camera it belongs to, also the entry that is not listed.
- Frame rates are printed with the invariant culture, at most three decimals, and no trailing zeros.
- The silent option keeps the listing off the console, and the log option keeps it in the log file.
- Null arguments are rejected.

### Test Scenarios

**CamerasCommand_Run_NoCameras_WritesNoCamerasFoundAndExitCodeZero**: The source has no camera; the output is
`No cameras found.` and the exit code of the context is 0. This scenario is tested by
`CamerasCommand_Run_NoCameras_WritesNoCamerasFoundAndExitCodeZero`.

**CamerasCommand_Run_WithCameras_ListsCamerasAndFormats**: With `--formats`, the source has two cameras, the first with
two formats and the second with none; the summary line, each camera under its index, the identifier, backend, and
description, the aligned formats, and the statement that the second camera has no format that can be captured are
printed, and the pointer to `--formats` is not. This scenario is tested by
`CamerasCommand_Run_WithCameras_ListsCamerasAndFormats`.

**CamerasCommand_Run_WithoutFormatsOption_ListsCompactSummary**: Without options, a camera with three formats prints
its index, name, backends, and `Best:        1920x1080 JPEG 30 fps (3 formats)`, the camera without a format says so, no
format table, identifier, or small format appears, and the line that points to `--formats` ends the listing. This
scenario is tested by `CamerasCommand_Run_WithoutFormatsOption_ListsCompactSummary`.

**CamerasCommand_Run_BackendEntriesOfOneDevice_ListsOneCameraWithItsBackends**: The source reports the DirectShow and
Media Foundation entries of one webcam and a Video for Windows entry; one camera is printed with the line
`Backends:    MediaFoundation (preferred), DirectShow` and its best format (and, with `--formats`, the preferred
backend and its two formats), and neither a second camera nor the legacy entry
appears. This scenario is tested by `CamerasCommand_Run_BackendEntriesOfOneDevice_ListsOneCameraWithItsBackends`.

**CamerasCommand_Run_AllBackends_ListsEveryEntryAndTheUnusableOne**: With `--all-backends` the three entries are
printed, the usable ones with `0 (preferred entry)` and `0 (alternative to MediaFoundation)`, and the legacy one as not
listed. This scenario is tested by `CamerasCommand_Run_AllBackends_ListsEveryEntryAndTheUnusableOne`.

**CamerasCommand_Run_AllBackendsWithoutEntries_SaysNoneAndSucceeds**: With `--all-backends` and an empty source the
output is `No backend entries found.` with exit code 0. This scenario is tested by
`CamerasCommand_Run_AllBackendsWithoutEntries_SaysNoneAndSucceeds`.

**CamerasCommand_Run_AllBackendsSourceChangesBetweenReads_UsesOneSnapshot**: A source that reports the entries once and
nothing afterwards is listed with `--all-backends`, as text and as JSON; the camera index of every entry and the JSON
cameras and unusable entries come from that one read. This scenario is tested by
`CamerasCommand_Run_AllBackendsSourceChangesBetweenReads_UsesOneSnapshot`.

**CamerasCommand_Run_FractionalFrameRate_FormatsWithoutTrailingZeros**: Formats with the frame rates 29.97, 30, and
29.97002997 are printed as `29.97 fps`, `30 fps`, and `29.97 fps`. This scenario is tested by
`CamerasCommand_Run_FractionalFrameRate_FormatsWithoutTrailingZeros`.

**CamerasCommand_Run_SilentContext_WritesNothingToConsole**: The context is silent; nothing is written to the console
and the exit code is 0. This scenario is tested by `CamerasCommand_Run_SilentContext_WritesNothingToConsole`.

**CamerasCommand_Run_LogFile_ReceivesOutput**: The context is silent and has a log file; the log file holds the
listing. This scenario is tested by `CamerasCommand_Run_LogFile_ReceivesOutput`.

**CamerasCommand_Run_NullContext_ThrowsArgumentNullException**: A null context is passed; an `ArgumentNullException`
is thrown. This scenario is tested by `CamerasCommand_Run_NullContext_ThrowsArgumentNullException`.

**CamerasCommand_Run_NullEnumerator_ThrowsArgumentNullException**: A null enumerator is passed; an
`ArgumentNullException` is thrown. This scenario is tested by
`CamerasCommand_Run_NullEnumerator_ThrowsArgumentNullException`.

**CamerasCommand_Run_Json_ListsCamerasWithIndexNameBackendsAndFormats**: Two cameras are listed with `--json` and with
`--json --all-backends`; the object has the cameras in index order, each with its formats and backends. This scenario is
tested by `CamerasCommand_Run_Json_ListsCamerasWithIndexNameBackendsAndFormats`.
