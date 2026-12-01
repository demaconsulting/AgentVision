# AgentVisionCore

## Verification Approach

System-level verification combines two kinds of evidence:

- **Package inspection**: after packing the library, the build pipeline runs FileAssert
  (`.fileassert.yaml`, tag `packages`) against the real `DemaConsulting.AgentVision.Core.<version>.nupkg`
  and its `.snupkg`. The checks assert the package id, the `lib/net10.0` and `lib/net11.0` assemblies and XML
  documentation, and the publisher, license, README, and icon metadata. This is the evidence for the NuGet package
  requirement, because it inspects the artifact that is actually published.
- **Assembly inspection**: tests in `AgentVisionCoreTests.cs` load the compiled `DemaConsulting.AgentVision.Core`
  assembly by name and inspect its identity, metadata, target framework, referenced assemblies, public surface, and the
  XML documentation file that the build writes next to it, through reflection and an XML reader.
- **Example execution**: `NamespaceExampleTests.cs` holds a line-for-line copy of every getting-started example of the
  namespace documentation and runs it against fake cameras and an in-process daemon, so that an example that no longer
  compiles or no longer does what it says fails the build.

The library has four subsystems, **Cameras**, **Capture**, **Imaging**, and **Daemon**, verified in their own documents
(see *Cameras Verification*, *Capture Verification*, *Imaging Verification*, and *Daemon Verification*), and the system
tests in `AgentVisionCoreTests.cs` exercise the public API end to end: they enumerate cameras from a custom source,
group the backend entries of one physical camera into one camera that an index, a name, and a backend identifier select,
confirm that no camera gives an empty list, enumerate with the default source (the real FlashCap) on the machine that
runs the test, open cameras of a hand-written source and take snapshots (by index, identifier, and name, with a
requested and a default format, with a warm-up, from several threads, with two cameras open, and with every documented
failure), crop and save a captured frame, take a one-shot snapshot, run an in-process daemon over a hand-written source
(a hot snap after an open, the wire protocol as another program would speak it, the per-user pipe options, many clients
and a bad request, and one daemon per endpoint with stale leftovers), and inspect the public signatures. When a
capability is added, its subsystem and unit verification documents and its end-to-end tests in `AgentVisionCoreTests.cs`
extend this approach.

Hardware is never needed by these tests. The opt-in hardware smoke tests (capture and daemon) and the manual checklists
(see *Capture Verification* and *Daemon Verification*) cover what a camera-less run cannot, and they are not requirement
evidence. The daemon tests run a real server and client over real pipes in the test process, each on a unique endpoint
with a temporary state folder, so they never touch the daemon of a real user.

## Test Environment

Tests run on .NET 10.0 and .NET 11.0 on Windows and Linux. The package inspection runs in the build job on each
operating system, after the library is packed into the `packages` folder. No camera or network access is needed: the
camera tests use a hand-written source, and the tests that use the real FlashCap pass with and without a camera on the
machine. The tests that save pictures create and delete temporary folders. The hardware smoke tests run only when
`AGENTVISION_HARDWARE_TESTS` is `1` (`build.ps1 -All -Hardware`); the hardware tests of the two frameworks run one
after another.

## Acceptance Criteria

- Every assembly-inspection test passes on every supported runtime and platform.
- The package inspection finds exactly one library package and one symbols package, with exactly the four expected
  files under `lib/`, and the package declares FlashCap as a dependency.
- The assembly identity and publisher metadata match the package metadata.
- The library assembly does not reference the tool assembly.
- A custom source is listed through the public API, an empty list is reported when no camera exists, and enumeration
  with the default source completes with or without a camera.
- The entries that several backends report for one physical camera are listed once, and the index, the name, and the
  identifier of a backend entry find it and open it through the intended backend; a preferred backend that does not open
  is replaced by the next one, except when the identifier of that backend was named.
- No FlashCap and no CanvasNet type appears in a public signature of the library.
- The wire plumbing (`DaemonProtocol`, `DaemonRequest`, `DaemonResponse`, `DaemonError`, `DaemonFractionRegion`) and the
  implementation helpers (`CameraImage.TryGetFormat`, `CameraOpenOptions.MaxDuration`, `ImageGrid.ColumnEdge` and
  `RowEdge`) are not public, and `Capture` declares more public types than any other namespace.
- Every namespace has a documented summary, remarks, and example, every constructible public type documents its
  constructor, no documentation refers to the command line, and every example is compiled and, except the example that
  hosts the daemon (which would start a daemon of the user and is only compiled), run.
- A hot camera serves its newest frame to repeated snapshots, opens by index, identifier, and name, opens the requested
  or the default format, discards the warm-up frames, keeps two cameras independent, serves concurrent snapshots, and
  stops its device when it is closed.
- Each failure (unknown camera, open failure, camera that stops, camera without frames) gives its documented exception.
- A captured frame can be cropped (in pixels, in fractions, or as cells), scaled, given a grid, and saved as PNG, JPEG,
  and BMP (another extension is refused), and one call takes a picture with
  the requested region, scale, and grid, reports the frame and the region, and closes the camera; the same options give
  the same picture through the daemon.
- A daemon keeps a camera open so that snaps do not open it again, opens, lists, snaps, and closes cameras for its
  clients, speaks the versioned JSON-line protocol (a daemon of another version is recognized by ping and stopped by
  shutdown, which closes its cameras and frees the endpoint), creates a per-user pipe whose server and client ends both
  ask for the current-user-only restriction, serves many clients, survives bad requests, and allows one daemon per
  endpoint despite stale leftovers.
- Not covered by an automated test, and verified by hand (see the manual checklist of *Daemon Verification*): that a
  second operating-system user is really refused by the pipe. It needs a second account on the machine, so the tests
  show the endpoints and the pipe options and the operating system enforces the restriction.

## Test Scenarios

**AgentVisionCore_Package_Packed_ContainsLibraryAssemblies**: The packed library package holds the `net10.0` and
`net11.0` assemblies with their XML documentation and nothing else under `lib/`, and the symbols package is present.
This scenario is checked by the FileAssert test of the same name.

**AgentVisionCore_Package_Packed_HasPackageMetadata**: The packed library package is named
`DemaConsulting.AgentVision.Core` and carries the publisher, MIT license expression, README, and icon. This scenario
is checked by the FileAssert test of the same name.

**AgentVisionCore_Assembly_Loaded_HasPackageName**: The library assembly is loaded by its package name and carries
that name. This scenario is tested by `AgentVisionCore_Assembly_Loaded_HasPackageName`, and the Windows and Linux
runs of it are the platform evidence.

**AgentVisionCore_Assembly_Loaded_HasPackageMetadata**: The loaded assembly reports the package product and the
publisher company. This scenario is tested by `AgentVisionCore_Assembly_Loaded_HasPackageMetadata`.

**AgentVisionCore_Assembly_Loaded_TargetsRunningRuntime**: The loaded assembly targets the major .NET version the test
is running on, so each target framework run proves the library build for that runtime. This scenario is tested by
`AgentVisionCore_Assembly_Loaded_TargetsRunningRuntime`.

**AgentVisionCore_Assembly_Loaded_DoesNotReferenceTool**: None of the assemblies the library references is the tool
assembly. This scenario is tested by `AgentVisionCore_Assembly_Loaded_DoesNotReferenceTool`.

**AgentVisionCore_Cameras_CustomSource_Enumerated_ReportsCameras**: An application supplies its own camera source
with one camera of two formats; the enumerator reports the camera with its identifier, name, and both formats in
order, using only the public API and no camera hardware. This scenario is tested by
`AgentVisionCore_Cameras_CustomSource_Enumerated_ReportsCameras`.

**AgentVisionCore_Cameras_FakeBackendEntries_ReadableText_DescribesCameraAndFormats**: A source reports one webcam
through Media Foundation and DirectShow with two formats; the listed camera reads
`Desk Webcam (MediaFoundation + DirectShow, 2 formats)` and its formats read `1920x1080 JPEG 30 fps` and
`640x480 YUYV 15 fps`. This scenario is tested by
`AgentVisionCore_Cameras_FakeBackendEntries_ReadableText_DescribesCameraAndFormats`.

**AgentVisionCore_PhysicalCameras_FakeBackendEntries_OneCameraSelectableByIndexNameAndId**: A source reports one webcam
through Media Foundation and DirectShow and a legacy Video for Windows entry; one camera is listed, the index, the name,
and the identifier of the Media Foundation entry find it, the identifier of the DirectShow entry finds that entry
alone, and opening by index and by name uses the Media Foundation backend. This scenario is tested by
`AgentVisionCore_PhysicalCameras_FakeBackendEntries_OneCameraSelectableByIndexNameAndId`.

**AgentVisionCore_PhysicalCameras_FakeBackendEntries_FirstBackendFails_SnapsThroughTheOther**: A source reports one
webcam through Media Foundation and DirectShow, and Media Foundation fails to open; a one-shot snapshot by index writes
the picture through DirectShow, and a snapshot by the identifier of the Media Foundation entry fails with that backend's
own reason and writes nothing. This scenario is tested by
`AgentVisionCore_PhysicalCameras_FakeBackendEntries_FirstBackendFails_SnapsThroughTheOther`.

**AgentVisionCore_Cameras_NoneAttached_ReturnsEmptyList**: The supplied source reports no camera; the enumerator
returns an empty list and does not throw. This scenario is tested by
`AgentVisionCore_Cameras_NoneAttached_ReturnsEmptyList`.

**AgentVisionCore_Cameras_DefaultSource_Enumerated_DoesNotThrow**: The default enumerator, which asks the real
FlashCap of the machine, completes without an exception whether or not the machine has a camera, and the Windows and
Linux runs of it are the platform evidence. This scenario is tested by
`AgentVisionCore_Cameras_DefaultSource_Enumerated_DoesNotThrow`.

**AgentVisionCore_Assembly_Loaded_PublicApiExposesNoFlashCapTypes**: Every type in a public signature of the library,
including the type arguments of generic types, is checked, and none belongs to FlashCap. This is a guard against a
change that would let a FlashCap upgrade break consumers; it is not linked to a requirement. This scenario is tested
by `AgentVisionCore_Assembly_Loaded_PublicApiExposesNoFlashCapTypes`.

**AgentVisionCore_Assembly_Loaded_PublicApiExposesNoCanvasNetTypes**: Every type in a public signature of the library is
checked, and none belongs to CanvasNet; a guard like the one for FlashCap, not linked to a requirement. This scenario is
tested by `AgentVisionCore_Assembly_Loaded_PublicApiExposesNoCanvasNetTypes`.

**AgentVisionCore_Assembly_Loaded_PublicApiExposesNoWirePlumbing**: The five wire types exist in the assembly but are
not exported, the helper members `TryGetFormat`, `MaxDuration`, `ColumnEdge`, and `RowEdge` are not public, and
`DaemonClient.ProtocolVersion` is. This scenario is tested by
`AgentVisionCore_Assembly_Loaded_PublicApiExposesNoWirePlumbing`.

**AgentVisionCore_Assembly_Loaded_PublicApiCaptureHasTheMostTypes**: The exported types are in exactly the five
documented namespaces, and `Capture` has strictly more types than each of the others, which is the rule by which the API
reference picks its start page. This is a check of the design (see *Public API* in the design), not of a requirement.
This scenario is tested by `AgentVisionCore_Assembly_Loaded_PublicApiCaptureHasTheMostTypes`.

**AgentVisionCore_XmlDocs_EveryNamespaceHasSummaryRemarksAndExample**: The XML documentation file next to the assembly
holds a `NamespaceDoc` entry for each of the five namespaces, and each has a summary, remarks, and example code with
text. This scenario is tested by `AgentVisionCore_XmlDocs_EveryNamespaceHasSummaryRemarksAndExample`.

**AgentVisionCore_XmlDocs_EveryConstructibleTypeDocumentsItsConstructor**: Every exported type with a public or
protected constructor has a constructor entry with a summary in the XML documentation, which includes the records whose
constructor would otherwise be implicit. This scenario is tested by
`AgentVisionCore_XmlDocs_EveryConstructibleTypeDocumentsItsConstructor`.

**AgentVisionCore_XmlDocs_DoNotReferenceTheCommandLine**: The text of the XML documentation file contains neither the
command of the tool (`agentvision` followed by a space), nor the words command line and command-line, nor CLI. This
scenario is tested by `AgentVisionCore_XmlDocs_DoNotReferenceTheCommandLine`.

**NamespaceExample_Cameras_OneCamera_ListsItAndChoosesIt** and **NamespaceExample_Cameras_NoCamera_SaysSo**: The
example of the `Cameras` namespace lists a one-camera source with its index and largest format and names the camera to
open, and says that nothing can be captured for an empty source. Each scenario is tested by the test of the same name.

**NamespaceExample_Capture_StreamingCamera_SavesTheFrameAndReleasesTheCamera**,
**NamespaceExample_Capture_MissingOrBusyCamera_ReportsTheFailure**, and
**NamespaceExample_CaptureSnapper_StreamingCamera_SavesOnePicture**: The examples of the `Capture` namespace save a
frame and stop the device, report a missing camera and a camera that cannot be opened, and take one picture. Each
scenario is tested by the test of the same name.

**NamespaceExample_Imaging_Camera_SavesOverviewAndFullResolutionDetail**: The example of the `Imaging` namespace opens a
camera, saves the glance (the whole 320x240 frame with the grid) and the focus (cells `C3:D4`, 80x80 pixels at full
resolution), and releases the camera. This scenario is tested by
`NamespaceExample_Imaging_Camera_SavesOverviewAndFullResolutionDetail`.

**NamespaceExample_Imaging_DarkCamera_WarnsAboutDarkPicture**: The same example run against a camera that sees nothing
starts its output with the warning that the picture is very dark. This scenario is tested by
`NamespaceExample_Imaging_DarkCamera_WarnsAboutDarkPicture`.

**NamespaceExample_Daemon_RunningDaemon_OpensSnapsAndCloses**,
**NamespaceExample_Daemon_NoDaemonOrBrokenCamera_ReportsTheFailure**,
**NamespaceExample_DaemonProtocol_SnapAndUnknownCamera_ReadsAnswerAndReactsToKind**, and
**NamespaceExample_DaemonHosting_Compiled_TakesTheCancellationToken**: The examples of the `Daemon` and
`Daemon.Protocol` namespaces open, snap, and close through a running in-process daemon, report that no daemon runs and
that a camera cannot be opened, read the answer of a snap and react to the kind of a failure, and the hosting example
compiles with the shape that the documentation shows (it is not run, because it would serve the daemon of the user who
runs the tests). Each scenario is tested by the test of the same name.

**AgentVisionCore_Capture_FakeCamera_Snapshot_ReturnsLatestFrameImmediately**: An open camera delivers a dark and then a
bright frame; two snapshots are the newest frame, and it decodes to the delivered size. This scenario is tested by
`AgentVisionCore_Capture_FakeCamera_Snapshot_ReturnsLatestFrameImmediately`.

**AgentVisionCore_Capture_FakeCamera_OpenByIndexIdAndName_OpensSameCamera**: A camera is opened by index, identifier,
and a name in other letter case, and all three sessions belong to it. This scenario is tested by
`AgentVisionCore_Capture_FakeCamera_OpenByIndexIdAndName_OpensSameCamera`.

**AgentVisionCore_Capture_FakeCamera_RequestedFormat_IsOpened** and
**AgentVisionCore_Capture_FakeCamera_NoRequest_OpensDefaultFormat**: A request for 1280x720 at 60 frames per second
opens that format; without a request the highest resolution that offers at least 15 frames per second (4K here) is
opened. Each scenario is tested by the test of the same name.

**AgentVisionCore_Capture_FakeCamera_WarmUp_DarkFramesAreNotServed**: A frame delivered during the warm-up is not
served; the frame delivered after it is. This scenario is tested by
`AgentVisionCore_Capture_FakeCamera_WarmUp_DarkFramesAreNotServed`.

**AgentVisionCore_Capture_TwoFakeCameras_CloseOne_OtherKeepsStreaming**: Two cameras are open; closing the first leaves
the second serving its newest frame. This scenario is tested by
`AgentVisionCore_Capture_TwoFakeCameras_CloseOne_OtherKeepsStreaming`.

**AgentVisionCore_Capture_FakeCamera_ConcurrentSnapshots_AllReturnFrames**: Eight threads take 200 snapshots each of a
streaming camera; all return frames. This scenario is tested by
`AgentVisionCore_Capture_FakeCamera_ConcurrentSnapshots_AllReturnFrames`.

**AgentVisionCore_Capture_FakeCamera_Dispose_StopsDeviceAndRejectsSnapshot**: Closing a session stops its device and
later snapshots fail. This scenario is tested by
`AgentVisionCore_Capture_FakeCamera_Dispose_StopsDeviceAndRejectsSnapshot`.

**AgentVisionCore_Capture_UnknownCamera_ThrowsCameraNotFound**, **AgentVisionCore_Capture_OpenFails_ThrowsCameraOpen**,
**AgentVisionCore_Capture_DeviceFaults_ThrowsCameraDisconnected**, and
**AgentVisionCore_Capture_NoFrame_ThrowsCameraTimeout**: An unknown camera, a camera that cannot be opened, a camera
that fails while open, and a camera that delivers no frame each give their documented exception. Each scenario is tested
by the test of the same name.

**AgentVisionCore_Imaging_CapturedFrame_CropAndSave_WritesPngAndJpeg**: A captured frame is decoded, cropped, and saved
as a PNG and a JPEG file. This scenario is tested by
`AgentVisionCore_Imaging_CapturedFrame_CropAndSave_WritesPngAndJpeg`.

**AgentVisionCore_Imaging_CapturedFrame_RegionScaleAndGrid_WritesPicture**: A captured 640x480 frame is cut to the cells
`C3:D4`, scaled to a maximum of 100 pixels, given the grid, and saved as a PNG; the picture is 100x100, and the reported
region and frame size are the full-frame rectangle `160,160,160,160` and 640x480. This scenario is tested by
`AgentVisionCore_Imaging_CapturedFrame_RegionScaleAndGrid_WritesPicture`.

**AgentVisionCore_Imaging_CapturedFrame_FractionRegionAndBmp_WritesPictureAndRefusesOtherExtension**: A captured 64x48
frame is cut to a region given in fractions (the full-frame rectangle `16,24,32,24`) and saved as a BMP, which decodes
with the size of the region; saving under `.tiff` is refused with a message that names the extension, and no file is
written. This scenario is tested by
`AgentVisionCore_Imaging_CapturedFrame_FractionRegionAndBmp_WritesPictureAndRefusesOtherExtension`.

**AgentVisionCore_Imaging_CapturedFrame_FrameSave_WritesPictureByExtensionWithOptions**: A captured 640x480 frame is
saved with `CameraFrame.Save` as a PNG and a BMP without options and as a JPEG with a maximum size of 160 and the grid;
the results and the files read back with 640x480 and 160x120, the result of the overview reports the whole frame as its
region, and saving under `.tiff` is refused with a message that names the extension and writes nothing. This scenario is
tested by `AgentVisionCore_Imaging_CapturedFrame_FrameSave_WritesPictureByExtensionWithOptions`.

**AgentVisionCore_Snap_FakeCamera_SavesCroppedPng**: One call saves a cropped PNG from a streaming camera and closes the
camera; the Windows and Linux runs of it are the platform evidence that CanvasNet works on both. This scenario is tested
by `AgentVisionCore_Snap_FakeCamera_SavesCroppedPng`.

**AgentVisionCore_Snap_FakeCamera_GlanceThenFocus_IdenticalInProcessAndThroughDaemon**: A small picture of the whole
320x240 frame with the grid (a maximum size of 160) and a picture of the cells C3 to D4 with the grid are taken in one
call and through a daemon whose camera is already open; the glance is 160x120 and shows the whole frame, the focus is
80x80 and shows the region 80,80,80,80, the daemon reports the same frame and region, does not open the camera for the
snaps, and writes the same bytes. This scenario is tested by
`AgentVisionCore_Snap_FakeCamera_GlanceThenFocus_IdenticalInProcessAndThroughDaemon`.

**AgentVisionCore_Snap_DarkAndLitCamera_BrightnessTellsThemApartInProcessAndThroughDaemon**: A camera that sees almost
nothing (gray level 4) and a lit one (gray level 180) are snapped in one call and through a daemon whose camera is open;
only the dark pictures are very dark by `CameraImage.IsDark`, and the daemon reports the very brightness that the
one-shot snapshot reports. This scenario is tested by
`AgentVisionCore_Snap_DarkAndLitCamera_BrightnessTellsThemApartInProcessAndThroughDaemon`.

**AgentVisionCore_Daemon_FakeCamera_HotSnapAfterOpen_ReturnsWithoutReopening**: A daemon over a streaming camera opens
the camera for a client; three snaps (PNG, JPEG, and a cropped PNG) take the newest frame, none of them opens the camera
again, and only one device was ever opened. This scenario is tested by
`AgentVisionCore_Daemon_FakeCamera_HotSnapAfterOpen_ReturnsWithoutReopening`.

**AgentVisionCore_Daemon_FakeCamera_SnapWithOtherCaptureFormat_SucceedsAndReportsRequestedFormat**: A daemon over a
camera with a 64x48 and a 32x24 format opens the camera without a request (64x48); a snap that asks for 32x24 is
answered with the picture of the open format and the requested format 32x24, and a snap without capture options reports
no requested format; only one device was ever opened. This scenario is tested by
`AgentVisionCore_Daemon_FakeCamera_SnapWithOtherCaptureFormat_SucceedsAndReportsRequestedFormat`.

**AgentVisionCore_DaemonProtocol_WireLine_AnswersPingAndRefusesOtherVersion**: Hand-written lines are sent to a daemon:
a version 3 ping gets one JSON line that starts with the version and the success flag and names the process; a version 7
status gets a protocol-version error in the same form. This scenario is tested by
`AgentVisionCore_DaemonProtocol_WireLine_AnswersPingAndRefusesOtherVersion`.

**AgentVisionCore_Daemon_FakeCamera_OpenStatusSnapCloseOperations_AllWork**: A daemon over two cameras opens one, lists
it, snaps it (the snap does not open it again), closes it, then opens both and closes all; each answer reports what it
did, the list is empty afterwards, and every device is disposed. This scenario is tested by
`AgentVisionCore_Daemon_FakeCamera_OpenStatusSnapCloseOperations_AllWork`.

**AgentVisionCore_DaemonProtocol_OtherVersionLines_PingRecognizesAndShutdownStopsDaemon**: A daemon with an open camera
is sent lines of version 7: ping is answered as the daemon with its own version 3, status is refused with a
protocol-version error, and shutdown is answered, after which the daemon stops with its camera disposed and the endpoint
free. This scenario is tested by
`AgentVisionCore_DaemonProtocol_OtherVersionLines_PingRecognizesAndShutdownStopsDaemon`.

**AgentVisionCore_DaemonSecurity_EndpointsAndPipeOptions_ArePerUserAndCurrentUserOnly**: Two users and one instance of a
user get three different pipe names, and both ends of the pipe ask for the current-user-only option. The cross-user
denial itself needs a second operating-system account and is not automated: it is checked by the manual checklist of
*Daemon Verification*, so this scenario shows the configuration and not the refusal. This scenario is tested by
`AgentVisionCore_DaemonSecurity_EndpointsAndPipeOptions_ArePerUserAndCurrentUserOnly`.

**AgentVisionCore_DaemonConcurrency_ManyClientsAndBadRequest_AllServedAndDaemonSurvives**: Sixteen snaps of two cameras
start together and are all served; a request for a camera that does not exist then fails with its kind and the daemon
still answers. This scenario is tested by
`AgentVisionCore_DaemonConcurrency_ManyClientsAndBadRequest_AllServedAndDaemonSurvives`.

**AgentVisionCore_DaemonStaleEndpoint_SecondDaemonAndLeftovers_OneDaemonAndNextStarts**: A first daemon starts over a
stale lock file; a second daemon of the same endpoint steps aside and the first answers; after the first stops, a third
daemon starts. This scenario is tested by
`AgentVisionCore_DaemonStaleEndpoint_SecondDaemonAndLeftovers_OneDaemonAndNextStarts`.

**AgentVisionCore_Snap_FakeCameras_SeveralOutputsAndAllCameras_InProcessAndThroughDaemon**: Two views of one camera and
the picture of all cameras are taken by the one-shot snapshot and through a daemon with both cameras open; each route
reports one frame for the views, the detail files are the same bytes, and both cameras are labeled in the picture of
both routes. This scenario is tested by the test of the same name.
