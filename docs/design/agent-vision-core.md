# AgentVisionCore

![AgentVisionCore Structure](AgentVisionCoreView.svg)

## Architecture

AgentVisionCore is the `DemaConsulting.AgentVision.Core` .NET class library. It is the reusable core of the
AgentVision product, which gives AI agents low-latency access to webcams: the `agentvision` command-line tool (see
the *AgentVisionTool* design) is a thin front-end for it, and any other .NET application may reference it directly.

The library consists of four subsystems:

- **Cameras** enumerates the video capture devices of the host and starts a camera streaming (see *Cameras Design*).
  **CameraEnumerator** owns the policy of the camera list and the public camera types, **CameraGrouper** merges the
  backend entries of one physical camera into one camera, **FlashCapCameraSource** is
  the default source that finds and opens the devices, and **FlashCapCameraDevice** is one streaming FlashCap device.
  The last two are the only units that talk to the FlashCap OTS library.
- **Capture** keeps cameras open ("hot") so that their newest frame can be read with almost no delay (see *Capture
  Design*). **CameraSelector** decides which camera and format a request means, **CameraOpener** opens a camera,
  **CameraSession** is the open camera that holds the newest frame and serves snapshots from any thread, and
  **CameraSnapper** takes one picture with one call.
- **Imaging** turns a frame into a picture that can be cropped, scaled, given a labeled grid, and saved as PNG, JPEG, or
  BMP (see *Imaging Design*). **FrameDecoder** decodes the frame and repairs the defects of camera frames,
  **CameraImage** is the picture, **ImageGrid** names the cells of a grid over the full frame, **ImageOutput** describes
  the region, scale, and grid of a picture and applies them in order, **GridOverlay** draws the grid, and
  **ImageMontage** composes the pictures of several cameras into one labeled picture. Only *FrameDecoder*,
  *CameraImage*, *GridOverlay*, and *ImageMontage* talk to the CanvasNet OTS library.
- **Daemon** keeps cameras open for other processes (see *Daemon Design*). **DaemonEndpoint** names the pipe, lock, and
  log of one daemon per user, **DaemonProtocol** is the versioned JSON-line protocol, **CameraRegistry** holds the open
  cameras, **DaemonRequestHandler** turns one request into one response, **DaemonServer** is the transport and the
  lifetime, and **DaemonClient** asks a daemon from another process.

The capabilities that follow are added in later changes, each as a subsystem or unit of this system with its own
requirements, design, and verification documents.

**Layering.** The library owns **all camera logic**, which includes the daemon, its protocol, and its client: they are
library features, so that any .NET application can host or ask a daemon. It is self-contained: it never depends on the
tool, so any .NET application can use webcams without it. The command-line tool is only a thin front-end (it may also
start its own process as the host of the daemon, which is process-level glue and not camera logic) and is not permitted
to carry camera logic of its own.

## External Interfaces

**NuGet Package**: The distribution interface for consumers.

- *Type*: NuGet package.
- *Role*: Provider.
- *Contract*: The package is named `DemaConsulting.AgentVision.Core`, carries the README, icon, MIT license
  expression, and source-link metadata, and ships `net10.0` and `net11.0` assemblies with XML documentation and a
  symbols package.
- *Constraints*: The package contains no native assets. FlashCap and CanvasNet are its runtime package
  dependencies, and they flow to consumers as ordinary package dependencies.

**Public API**: The programmatic interface for consuming applications.

- *Type*: .NET assembly.
- *Role*: Provider.
- *Contract*: The assembly is named `DemaConsulting.AgentVision.Core`. Its public types are in five namespaces (Cameras,
  Capture, Imaging, Daemon, and Daemon.Protocol), and `Capture` declares the most of them, so that the generated API
  reference, which starts at the namespace with the most types, starts at the natural entry point (a structural decision
  of this design, guarded by the test `AgentVisionCore_Assembly_Loaded_PublicApiCaptureHasTheMostTypes` and not a
  requirement of a consumer; the numbers of types are deliberately not stated here, because they change with every added
  type). Each namespace is documented by an internal `NamespaceDoc` carrier class with a summary, remarks (when to use
  it, thread safety, disposal), and a getting-started example that the test suite compiles (and runs, except the example
  that hosts the daemon, which would start a daemon of the user). `DemaConsulting.AgentVision.Core.Cameras`:
  `CameraEnumerator` lists the cameras, `CameraInfo` and `CameraFormat` are the plain values it returns, `ICameraSource`
  is the seam through which an application supplies its own cameras (and through which tests, including those of the
  tool, run without hardware, which is why it stays public), and `EncodedFrame` is one frame as the bytes of an image
  file. `DemaConsulting.AgentVision.Core.Capture`: `CameraOpener` opens a camera, `CameraSession` is the open camera
  (`Snapshot` returns a `CameraFrame`, `Dispose` stops the camera, and `OpenedAt`, `FramesReceived`, and `LastFrameAge`
  report its statistics), `CameraOpenOptions` carries the requested format, the warm-up, and the timeouts (read when the
  camera is opened), `CameraSnapper` takes one picture or several pictures of one frame, or one picture of all cameras
  (`SnapRequest`, `SnapOutput`, and `SnapResult`), and `CameraException` with its four derived types reports failures.
  `DemaConsulting.AgentVision.Core.Imaging`: `CameraImage` (decode, crop, scale, grid, and save), `CropRectangle`, and
  `ImageFileFormat`, and the output description `ImageOutputOptions` with `ImageRegion`, `ImageScale`, `ImageGrid`,
  `GridCell`, `GridCellRange`, the result `RenderedImage`, `SavedImageInfo`, and `ImageMontage` with `MontageTile`.
  `CameraImage.Decode` stays public because it is the only way to load a picture that a daemon wrote, and
  `ImageRegion.Resolve` and `ImageScale.Resolve` stay public because they are the only way to ask what an opaque region
  or scale selects for a frame size. `DemaConsulting.AgentVision.Core.Daemon`: `DaemonServer` runs a daemon over an
  `ICameraSource`, `DaemonClient` asks one (and publishes `ProtocolVersion`), `DaemonEndpoint` names where a daemon
  lives, and `DaemonException` with its three derived types reports failures.
  `DemaConsulting.AgentVision.Core.Daemon.Protocol`: `DaemonErrorKind` and the answer records of the client
  (`DaemonPingResult`, `DaemonStatusResult`, `DaemonCameraStatus`, `DaemonCameraSummary`, `DaemonOpenResult`, and
  `DaemonCloseResult`; the answer to a snap is the `SnapResult` of the Capture namespace). The wire format
  (`DaemonProtocol`, `DaemonRequest`, `DaemonResponse`, `DaemonError`, `DaemonOutputRequest`, and
  `DaemonFractionRegion`) and implementation helpers (`CameraImage.TryGetFormat`, `CameraOpenOptions.MaxDuration`, and
  `ImageGrid.ColumnEdge` and `RowEdge`) are internal.
- *Constraints*: The assembly never references the tool assembly, and no FlashCap or CanvasNet type appears in any
  public signature.

**Local pipe and files**: The channel and the files of the daemon.

- *Type*: Named pipe (Windows) or Unix domain socket (Linux), plus a lock file and a log file in the per-user
  application data folder.
- *Role*: Provider (the daemon, hosted by the tool or by an application) and Consumer (the client).
- *Contract*: The pipe is named per user (and optionally per instance), is restricted to the current user, and carries
  one JSON line per request and per response (see *Daemon Design*). The lock file is held exclusively by the running
  daemon.
- *Constraints*: Nothing is reachable from the network or by another user.

## Dependencies

- **Runtime**: FlashCap, the runtime OTS item that discovers and drives the video capture devices (see *FlashCap
  Integration Design*); only the *FlashCapCameraSource* and *FlashCapCameraDevice* units reference it. CanvasNet, the
  runtime OTS item that decodes, crops, resizes, draws on, and saves pictures (see *CanvasNet Integration Design*); only
  the *FrameDecoder*, *CameraImage*, and *GridOverlay* units reference it.
- **Build time**: SourceLink and the SBOM targets package (both private to the build), and the .NET and Sonar
  analyzers (private to the build). None of these flows to consumers of the package. They are repository build
  infrastructure and not OTS items with their own integration records; *OTS Software Integration Design* explains the
  classification.
- **Test time**: xUnit for the test project (see *OTS Software Integration Design*).

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

*Listing.* A caller creates a `CameraEnumerator`, optionally with its own `ICameraSource`, and calls `Enumerate`. The
enumerator asks the source for the cameras that are present now. The default source asks FlashCap for its device
descriptors and translates each into a `CameraInfo` with its `CameraFormat` values. The enumerator copies and orders the
formats and de-duplicates what the source returned, the grouper merges the entries of one physical camera (Windows
reports one webcam once for each backend) into one camera with the preferred backend first and hides the entries that
cannot be opened, and the enumerator hands the list back; `EnumerateBackends` hands back every raw entry instead, and
`Find` resolves an index, a name, or the identifier of a backend entry to one camera.

*Capturing.* A caller creates a `CameraOpener` and opens a camera by index, identifier, or name. The opener selects the
camera and a format, and asks the source to start the camera; FlashCap delivers every frame to the `CameraSession` on
its own thread as the bytes of a complete image file. The session drops the frames of the warm-up and keeps the newest
one. Any thread calls `Snapshot` and receives that frame, which it may forward as it is or decode with `ToImage` into a
`CameraImage`, crop, and save. Disposing the session stops the camera. `CameraSnapper` performs the whole sequence once.

No data is cached between listing calls; frames are kept in memory only (one per open camera), and the only thing that
is written anywhere is the picture file that a caller asks to be saved. See *Cameras Design*, *Capture Design*, and
*Imaging Design* for the details of each step.

*Daemon.* A host process creates a `DaemonServer` over an `ICameraSource`; the server takes the lock file, listens on
the per-user pipe, and serves each client on its own task. A client sends one JSON line (`open`, `snap`, ...); the
handler asks the registry for the open camera (opening it once), takes its newest frame, decodes it, applies the output
options (region, scale, grid), and saves it
with the steps of `CameraSnapper`, and answers with one JSON line. The daemon holds the frames of its open cameras in
memory, and writes the picture files that clients ask for and (through its host) a log file; a `shutdown` request or a
cancellation closes every camera and releases the lock. See *Daemon Design*.

## Design Constraints

- Platform: multi-targets net10.0 and net11.0 on Windows and Linux. macOS is not supported.
- Layering: the library never depends on the tool, and camera logic, the daemon, its protocol, and its client never move
  into the tool.
- Security: the daemon is reachable only through a per-user pipe that only the current user may open (checked on both
  ends), and it writes picture files with the rights of its user; it never listens on the network.
- Public surface: the library owns its public API; types from third-party packages, FlashCap included, are not
  exposed by public signatures, so a package upgrade can never break consumers.
- Trimming: FlashCap is not trim-safe or AOT-safe, so the library is not marked as trim-safe or AOT compatible.
- Latency: a snapshot of an open camera is a read of one value and never waits except for the first one; decoding and
  saving cost time that depends on the frame size and are done on the thread of the caller, never on the device thread.
- Packaging: CanvasNet is a pre-release package, so the NuGet warning that a stable package must not depend on a
  pre-release one is suppressed in the library project, with the reason documented there, until CanvasNet is stable.
- Documentation: every public member carries XML documentation, which the build treats as an error when missing, and
  every public constructor, including the one of a record, is written out and documented (so that the API reference has
  no gap). The documentation of the library never refers to the command line: the library is used by programs that have
  none.
