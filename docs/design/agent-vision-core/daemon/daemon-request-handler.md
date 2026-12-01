### DaemonRequestHandler

![Daemon Structure](DaemonView.svg)

#### Purpose

`DaemonRequestHandler` is the whole behavior of the daemon with the transport taken away: it turns one `DaemonRequest`
into one `DaemonResponse`. It performs no input or output of its own (besides the picture file of a snap), so every
command can be tested with fake cameras and without a pipe. It never throws for a failed request: every expected failure
becomes an error response with a precise kind, and a catch-all at the request boundary turns anything else into an
`internal` error, so that one bad request can never stop the daemon. It is also what guarantees that a picture taken
through the daemon is identical to a one-shot snapshot, because it uses the same validation, pixel-crop check, and
decode, apply-output-options, and save steps as `CameraSnapper`.

#### Data Model

- **registry** (`CameraRegistry`): the open cameras.
- **log** (`Action<string>?`): receives one line for every unexpected failure.
- **startedAt** (`DateTimeOffset`): the time the handler (and so the daemon) started.
- **shutdownRequested** (int, read through `ShutdownRequested`): set once by a shutdown request; the transport stops
  after it has delivered the answer.

#### Key Methods

**Handle**: Handles one request.

- *Preconditions*: the request is not null.
- *Postconditions*: returns a response; never throws except for a null argument or an out-of-memory condition.
- *Algorithm*: refuse a request of another protocol version (a `protocolVersion` error) unless the command is `ping` or
  `shutdown`; dispatch by command; map any exception to an error response (see *Error Handling*).

**Ping** and **Status**: Answer with the version, process id, and start time, and (for status) the open cameras from the
registry, each with its format, index, open time, frames received, last frame age in seconds, and state.

**Open**: Requires `camera`. Builds the options (the defaults, with the capture width, capture height, frame rate, and
warm-up of the request), gets or opens the camera, and for a camera that was just opened waits for its first frame, so
that the answer means "ready". A camera that fails before its first frame is evicted. A camera that was already open is
reported as it is (`alreadyOpen`), and the new options are ignored: the capture format is decided when a camera is
opened.

**Close**: With `all`, closes every camera and always succeeds; with `camera`, closes that camera and reports a camera
that is not open as a `cameraNotFound` error ("Camera 'x' is not open."). Both, or neither, is an invalid request.

**Snap**: Requires `camera` and one to 16 `outputs`, each with an absolute `path`.

- *Algorithm*:
  1. Build the output options of every output from the request (`BuildOutput`), with the same Core factories that an
     in-process caller uses (`ImageRegion.FromPixels`, `FromFractions`, and `FromCells`, `ImageScale.FromMaxSize` and
     `FromFactor`, and `ImageGrid.Parse`); more than one of `crop`, `region`, and `cells`, or both `maxSize` and
     `scale`, or a `gridSize` without `grid` or `cells` (it would only set a grid that nothing draws or names cells
     with, which the tool also refuses), is an invalid request, and so is a value that a factory refuses, with the
     message of the library.
  2. Validate everything that needs no camera with `CameraSnapper.ValidateRequest` (options, every output path and
     extension and folder, output options such as cells against the grid, no region or grid for `all`), and the absolute
     paths, before anything is opened.
  3. For `all`: take the sessions of every open, ready camera from the registry (`GetOpenSessions`); with none, answer
     the error `noCameraOpen` with the way to open cameras. Take the newest frame of each, compose a picture for every
     output with `CameraSnapper.SaveMontages`, and answer with the files and one frame per camera. Nothing is opened.
  4. Otherwise get or open the camera, and check every pixel crop against the format that the session really streams in.
  5. Take the newest frame. When the session of an already open camera reports `CameraDisconnectedException`, evict it
     and open the camera again once; when a session cannot deliver a frame (timeout or disconnect), evict it, as the
     one-shot snapshot would close its camera.
  6. Decode **once**, apply the output options of each output, and save each with `CameraFrame.SaveAll`.
  7. Find a capture-format conflict (`FindFormatConflict`): when the camera was already open and the request names a
     capture width, capture height, or frame rate, select the format that `CameraSelector.SelectFormat` would choose
     for the request on that camera; when it differs from the format the session streams in, it is the requested
     format. The selection is compared, not the raw numbers, so a request that the open format already satisfies is no
     conflict. A camera that this snap opened, a request without capture options, and a camera that was replaced after
     a disconnect never conflict.
  8. Answer with a `SnapResult`, the type of the one-shot snapshot: the files as requested (size, region, frame size,
     and mean brightness each), the one frame (camera, size, sequence, time, and whether the snap had to open the
     camera), and the requested format of a conflict (absent otherwise). The snap succeeds in every case; the client
     decides about the warning.

**Shutdown**: Marks the shutdown as requested, shuts the registry down (closing every camera and refusing new ones), and
answers with the cameras that were closed.

#### Error Handling

The mapping is by exception type, most specific first: `CameraNotFoundException` to `cameraNotFound`,
`CameraOpenException` to `cameraOpen`, `CameraTimeoutException` to `cameraTimeout`, `CameraDisconnectedException` and
`ObjectDisposedException` to `cameraDisconnected`, `ArgumentException` (including `ArgumentOutOfRangeException`) to
`invalidRequest` with the parameter-name suffix removed from the message, `InvalidDataException` to `image`,
`IOException` (including `DirectoryNotFoundException`) and `UnauthorizedAccessException` to `io`, and anything else to
`internal`, which is also logged with its full text. An unknown command is an `invalidRequest` that lists the commands.

#### Dependencies

- **CameraRegistry**, **DaemonProtocol** (the records and error kinds).
- **CameraSnapper** (the shared steps and `SnapRequest`), **CameraSelector** (the format of a request, for the conflict
  check), **CameraSession**, **CameraFrame**, **CameraOpenOptions**, and
  the exceptions of the Capture subsystem; **CameraInfo** and **CameraFormat** of the Cameras subsystem;
  **ImageOutputOptions**, **ImageRegion**, **ImageScale**, and **ImageGrid** of the Imaging subsystem.

#### Callers

`DaemonServer` (one call per client request) and the tests.
