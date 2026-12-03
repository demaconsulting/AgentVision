## SnapCommand

### Verification Approach

`SnapCommand` is verified with unit tests defined in `SnapCommandTests.cs`. The tests call the overload that takes a
`CameraSnapper`, built over a hand-written camera source from the test support folder, so no camera hardware is needed.
The fake source reports one camera with two formats and opens fake devices that stream synthetic frames (uncompressed
bitmaps) until they are disposed; it counts the devices that were opened and disposed, and it can fail to open or
report a failure of its device. The tests use a real `Context` and capture the console output, the error output, and
the log file. The AgentVisionCore library is a documented dependency of the unit (see the design), so the real
`CameraSnapper` is used, and the saved files are read back through the library to check their size.

The overload `SnapCommand.Run(Context)` is one line: it calls the three-argument overload with a `CameraSnapper` over
the cameras of the host and the default endpoint, so it cannot be given a fake camera. Its behavior is therefore
verified through the other overloads, and the dispatch of the command through `Program` is verified by the `Program` and
`Cli` tests, which give `Program.Run` a fake camera source, and by the integration tests of the built tool, which ask
for a camera that no machine has (index 99), so that their results do not depend on the machine. No test takes a picture
through `Run(Context)` with a real camera outside the opt-in hardware tests.

### Test Environment

N/A - standard test environment. No camera is required for the automated tests. The manual checklist needs a machine
with a camera.

### Acceptance Criteria

- All unit tests pass with zero failures.
- A picture of the fake camera is saved with the size of the chosen format, and the command reports the file, size,
  camera name, the size of the frame, and the region of the frame with exit code 0.
- The region, scale, and grid options reach the library: the file holds only the selected region at the requested size,
  and the line names the region in full-frame pixels. The capture size and frame rate reach the library: the small
  format is opened. The warm-up reaches the options of opening a camera in milliseconds, and is the library default when
  it is not given; the effect of the warm-up on the pixels belongs to the library and is not observed here.
- When the daemon holds the camera open in another format than the capture options select, the picture is saved, the
  result line is unchanged, a warning on the error channel names the open format and the way to change it, and the exit
  code is 0; `--silent` hides the warning and `--log` keeps it. No other case warns.
- A camera that cannot be opened without a capture option gives an error with the hint about a smaller capture format,
  on both routes.
- A picture that is very dark (below 8% of full scale) is saved and reported with the usual line, a warning on the error
  channel names the brightness and suggests to check the lighting, a privacy shutter, or the lens cover, and the exit
  code is 0; the words are the same through the daemon and in this process, a picture just above the threshold and a lit
  picture give no warning, and `--silent` hides the warning while `--log` keeps it.
- An unknown camera, a camera that cannot be opened, a camera that fails, a folder that cannot be created, an
  unsupported extension, and a crop outside the picture each give a message that starts with `Error:` on the error
  channel and exit code 1; the message does not show parameter names of the library. A cell outside the grid does the
  same before any camera is touched.
- No camera stays open after a failure, and no camera is opened when the request is wrong before the camera is needed.
- The silent option keeps the result and the errors off the console, and an error still gives exit code 1; the log
  option keeps both in the log file.
- Null arguments are rejected, and a context without the camera or the output file is rejected.
- With a daemon running, the picture is taken by the daemon, which opens the camera once for several pictures, the
  output path sent is absolute, the result line and the picture bytes are the same as without the daemon, for every
  region, scale, and grid, and a failure of the daemon is an
  error and not a reason to take the picture in this process.

### Test Scenarios

**SnapCommand_Run_FakeCamera_SavesFileAndReportsIt**: The fake camera is snapped by index with no warm-up; the PNG
file has the size of the larger format, the output is `Saved <file> (64x48) from Desk Camera; frame 64x48, region
0,0,64,48; camera opened for this snap`, the error output is empty, and the exit code is 0. This scenario is tested by
`SnapCommand_Run_FakeCamera_SavesFileAndReportsIt`.

**SnapCommand_Run_DarkPictureSeveralOutputs_ResultLinesComeBeforeWarnings**: A dark camera is snapped with two outputs
while both console channels write to one buffer; the two result lines come first and the two warnings after them. This
scenario is tested by `SnapCommand_Run_DarkPictureSeveralOutputs_ResultLinesComeBeforeWarnings`.

**SnapCommand_Run_OutputOptions_SavesPictureAndReportsSizeFrameAndRegion**: Eight command lines (a pixel crop,
fractions, a cell, a block of cells with a grid size of 4x3, a maximum size, a factor, the grid, and cells with a
maximum size and the grid) are run against the 64x48 fake camera; each saves a file of the expected size and prints the
size of the picture, the frame 64x48, and the region in full-frame pixels. This scenario is tested by
`SnapCommand_Run_OutputOptions_SavesPictureAndReportsSizeFrameAndRegion`.

**SnapCommand_Run_CellOutsideGrid_WritesErrorBeforeCameraIsTouched**: Cell `I9` of the default 8x6 grid gives an error
that names the cell and the grid, without a parameter name; the source was never opened and no file exists. This
scenario is tested by `SnapCommand_Run_CellOutsideGrid_WritesErrorBeforeCameraIsTouched`.

**SnapCommand_Run_CameraByName_SavesFileAndClosesCamera**: The camera is chosen by its name; the file exists and the
one device that was opened was disposed. This scenario is tested by
`SnapCommand_Run_CameraByName_SavesFileAndClosesCamera`.

**SnapCommand_Run_WithCropAndFormat_PassesOptions**: A capture width, capture height, and frame rate of the small format
and a crop are given, with a warm-up of 20 milliseconds; the source opened the small format, the BMP file holds only the
8x6 region, and the output says so. The warm-up is given so that the line is accepted, but its effect is not observed
here; see the next scenario. This scenario is tested by `SnapCommand_Run_WithCropAndFormat_PassesOptions`.

**SnapCommand_BuildOpenOptions_Warmup_IsForwardedOrLeftToTheLibraryDefault**: The options of opening a camera are built
from a context with `--warmup 20` and from one without; the first has a warm-up of 20 milliseconds, and the second the
default of the library. This scenario is tested by
`SnapCommand_BuildOpenOptions_Warmup_IsForwardedOrLeftToTheLibraryDefault`.

**SnapCommand_QuoteArgument_Value_QuotesOnlyWhenNeeded** and
**SnapCommand_Run_DaemonConflictWithSpaceInCameraName_SuggestsQuotedCommands**: The argument of a suggested command is
quoted when it is empty or has white space or a quote (`Desk Camera` becomes `"Desk Camera"`, an embedded quote is
escaped) and is left alone otherwise; the warning about a capture format conflict, for a camera that was named
`Desk Camera`, suggests `agentvision close --camera "Desk Camera"` and `agentvision open --camera "Desk Camera"
--capture-width 32`. Each scenario is tested by the test of the same name.

**SnapCommand_Run_CameraNotFound_WritesErrorAndExitCodeOne**: Camera 99 is requested; the error output names the
camera and lists the available one, the exit code is 1, no device was opened, and no file exists. This scenario is
tested by `SnapCommand_Run_CameraNotFound_WritesErrorAndExitCodeOne`.

**SnapCommand_Run_OpenFailure_WritesErrorAndExitCodeOne**: The source fails to open the camera; the error output
names the camera, the exit code is 1, and no file exists. This scenario is tested by
`SnapCommand_Run_OpenFailure_WritesErrorAndExitCodeOne`.

**SnapCommand_Run_CameraFails_WritesErrorAndReleasesCamera**: The device reports a failure as soon as it is opened and
delivers no frame; the error is reported, no file exists, and the device was disposed. This scenario is tested by
`SnapCommand_Run_CameraFails_WritesErrorAndReleasesCamera`.

**SnapCommand_Run_OutputDirectoryMissing_CreatesFolderAndSaves**: The folder of the output file does not exist; it is
created, the picture is saved into it, and the exit code is 0. This scenario is tested by
`SnapCommand_Run_OutputDirectoryMissing_CreatesFolderAndSaves`.

**SnapCommand_Run_DaemonRunning_OutputDirectoryMissing_CreatesFolderAndDaemonSaves**: A daemon over a fake camera runs,
and the folder of the output file does not exist; the folder is created before the request goes to the daemon, the
daemon saves the picture into it, the exit code is 0, and this process opens no camera. This scenario is tested by
`SnapCommand_Run_DaemonRunning_OutputDirectoryMissing_CreatesFolderAndDaemonSaves`.

**SnapCommand_Run_OutputFolderIsFile_WritesErrorAndExitCodeOne**: The folder of the output file is an existing file, so
it cannot be created; one `Error:` line (no doubled prefix) is written, the exit code is 1, and the camera was never
opened. This scenario is tested by `SnapCommand_Run_OutputFolderIsFile_WritesErrorAndExitCodeOne`.

**SnapCommand_Run_UnsupportedExtension_WritesErrorWithoutParameterSuffix**: The output file is a GIF; the error says
the extension is not supported and lists `.png`, does not contain `(Parameter`, and no camera was opened. This
scenario is tested by `SnapCommand_Run_UnsupportedExtension_WritesErrorWithoutParameterSuffix`.

**SnapCommand_Run_CropOutsidePicture_WritesErrorAndExitCodeOne**: The crop reaches beyond the picture; the error says
the area does not fit, without parameter names, and no camera was opened. This scenario is tested by
`SnapCommand_Run_CropOutsidePicture_WritesErrorAndExitCodeOne`.

**SnapCommand_Run_SilentContext_WritesNothingToConsole**: The context is silent; nothing is written to the console or
the error channel, the exit code is 0, and the file exists. This scenario is tested by
`SnapCommand_Run_SilentContext_WritesNothingToConsole`.

**SnapCommand_Run_SilentContextWithError_StillExitsNonZero**: The context is silent and the camera is unknown; the
error channel is empty and the exit code is 1. This scenario is tested by
`SnapCommand_Run_SilentContextWithError_StillExitsNonZero`.

**SnapCommand_Run_LogFile_ReceivesOutput**: The context is silent and logs; the log file of a successful run holds
the `Saved` line and the log file of a failed run holds the error. This scenario is tested by
`SnapCommand_Run_LogFile_ReceivesOutput`.

**SnapCommand_Run_ContextWithoutCamera_ThrowsInvalidOperationException**: A context that asked for help has no camera;
the command refuses to run. This scenario is tested by
`SnapCommand_Run_ContextWithoutCamera_ThrowsInvalidOperationException`.

**SnapCommand_Run_ContextWithoutOutput_ThrowsInvalidOperationException**: A context that has a camera and asked for
help has no output file; the command refuses to run. This scenario is tested by
`SnapCommand_Run_ContextWithoutOutput_ThrowsInvalidOperationException`.

**SnapCommand_Run_NullContext_ThrowsArgumentNullException**: A null context is passed; an `ArgumentNullException` is
thrown. This scenario is tested by `SnapCommand_Run_NullContext_ThrowsArgumentNullException`.

**SnapCommand_Run_NullSnapper_ThrowsArgumentNullException**: A null snapper is passed; an `ArgumentNullException` is
thrown. This scenario is tested by `SnapCommand_Run_NullSnapper_ThrowsArgumentNullException`.

**SnapCommand_Run_DaemonRunning_RoutesToDaemonAndOpensCameraOnce**: A daemon of the library runs in the test process
over a fake camera, and the command is run twice with its endpoint and a local snapper over another fake source; both
pictures exist with the size of the best format, the daemon's source opened the camera once, and the local source opened
none. This scenario is tested by `SnapCommand_Run_DaemonRunning_RoutesToDaemonAndOpensCameraOnce`.

**SnapCommand_Run_DaemonOrInProcess_PrintsTheSameLine**: The same command line is run through a daemon and with an
endpoint that nobody serves; the two result lines are equal. This scenario is tested by
`SnapCommand_Run_DaemonOrInProcess_PrintsTheSameLine`.

**SnapCommand_Run_OutputOptionsDaemonOrInProcess_PrintsTheSameLineAndSavesTheSameBytes**: Five command lines with output
options (a pixel crop, fractions with a factor, cells, a maximum size with the grid, and cells with a grid size, a
maximum size, and the grid) are run through a daemon and in this process on the same synthetic camera; the lines are
equal and the picture files have the same bytes. This scenario is tested by the test of the same name.

**SnapCommand_Run_NoDaemon_TakesPictureInProcess** and **SnapCommand_Run_SnapperOverload_IgnoresRunningDaemon**: With no
daemon the local source opens the camera and closes it; with the overload that takes only a snapper, a running daemon is
ignored and its camera is never opened. Each scenario is tested by the test of the same name.

**SnapCommand_Run_RelativeOutputWithDaemon_SendsAbsolutePathAndPrintsTypedPath**: A scripted daemon (a test helper that
holds the lock of an endpoint and records the request line) answers a snap; the recorded request carries the absolute
path of a relative output argument, and the printed line shows the relative path as it was typed. This scenario is
tested by `SnapCommand_Run_RelativeOutputWithDaemon_SendsAbsolutePathAndPrintsTypedPath`.

**SnapCommand_Run_DaemonReportsErrors_WritesErrorAndDaemonSurvives**: Through a running daemon, an unknown camera and an
unsupported file type each give an error on the error channel, without a parameter name, and the daemon answers a ping
afterwards. This scenario is tested by `SnapCommand_Run_DaemonReportsErrors_WritesErrorAndDaemonSurvives`.

**SnapCommand_Run_DaemonCameraOpenInOtherFormat_SavesPictureAndWarnsOnStderr**: A first snap through a daemon opens the
camera in the large format; a second snap with `--capture-width 32 --capture-height 24` writes the usual `Saved` line
(the picture is 64x48), exits 0, and writes a warning to the error channel that starts with `Warning: `, names the open
format `64x48 JPEG 30 fps` and the requested `32x24 JPEG 15 fps`, and names `agentvision close --camera 0` and
`agentvision open --camera 0 --capture-width 32 --capture-height 24`; the daemon's source opened one device. This
scenario is tested by `SnapCommand_Run_DaemonCameraOpenInOtherFormat_SavesPictureAndWarnsOnStderr`.

**SnapCommand_Run_DaemonNoConflict_WritesNoWarning**: Four snaps through a daemon (the first opens the camera in the
small format with the capture options; then the same options again, no capture option, and the width alone) write no
warning. This scenario is tested by `SnapCommand_Run_DaemonNoConflict_WritesNoWarning`.

**SnapCommand_Run_ConflictWarning_SilentSuppressesAndLogKeeps**: A conflicting snap with `--silent` and `--log` writes
nothing to the console or the error channel, exits 0, and the log file holds the warning. This scenario is tested by
`SnapCommand_Run_ConflictWarning_SilentSuppressesAndLogKeeps`.

**SnapCommand_Run_CaptureOptionsOnColdCamera_SameLineAndNoWarningOnBothRoutes**: The same snap with capture options of
the small format is run through a daemon that has not opened the camera and in this process; both sources opened the
small format, the two result lines are equal, and neither route warns. This scenario is tested by
`SnapCommand_Run_CaptureOptionsOnColdCamera_SameLineAndNoWarningOnBothRoutes`.

**SnapCommand_Run_DarkPicture_WarnsOnStderrOnBothRoutesAndKeepsExitCodeZero**: A fake camera whose frames are gray level
5 (2% of full scale) is snapped through a daemon and in this process; both exit 0, print the usual `Saved` line on
standard output, write exactly `Warning: The saved picture is very dark (mean brightness 2% of full scale). Check the
lighting, a privacy shutter, or the lens cover, then snap again.` on the error channel, and save the picture. This
scenario is tested by `SnapCommand_Run_DarkPicture_WarnsOnStderrOnBothRoutesAndKeepsExitCodeZero`.

**SnapCommand_Run_BrightnessAroundThreshold_WarnsOnlyBelowEightPercentOnBothRoutes**: Gray levels 0 and 20 (7.8%) warn,
and levels 21 (8.2%) and 200 do not, through a daemon and in this process, with equal error output on both routes. This
scenario is tested by the test of the same name.

**SnapCommand_Run_DarkPictureWarning_SilentSuppressesAndLogKeeps**: A dark picture with `--silent` and `--log` writes
nothing to the console or the error channel, exits 0, and the log file holds the warning. This scenario is tested by the
test of the same name.

**SnapCommand_Run_OpenFailure_HintNamesCaptureOptionsOnlyWithoutThem**: A source whose camera cannot be opened is
snapped in this process and through a daemon without a capture option, and in this process with one; the first two
errors end with the hint that names `--capture-width 1280 --capture-height 720` and the USB hub, and the third does not.
This scenario is tested by `SnapCommand_Run_OpenFailure_HintNamesCaptureOptionsOnlyWithoutThem`.

**SnapCommand_Run_DaemonOfOtherVersion_WritesErrorWithRemedyAndDoesNotFallBack**: A scripted daemon answers every
request (as a version 1 daemon would) with a protocol version error; the error names `agentvision stop`, the exit code
is 1, and the local source opened no camera. This scenario is tested by
`SnapCommand_Run_DaemonOfOtherVersion_WritesErrorWithRemedyAndDoesNotFallBack`.

### Manual Hardware Checklist

The automated tests cannot take a picture of a real camera. On a machine with a camera, before a release that changes
the `snap` command or the capture library, a person checks by hand and records the result:

1. `agentvision cameras` lists the camera, and `agentvision snap --camera 0 --output frame.png` exits 0, prints the
   `Saved` line, and writes a picture that is not dark and shows the scene.
2. The same picture can be taken by the `Id` and by the name of the camera.
3. `--crop` keeps exactly the requested region, and `--capture-width`, `--capture-height`, and `--fps` open the closest
   format; the printed size is the size of the file, and the printed region reproduces the picture when given as
   `--crop`. Without them the camera opens at its highest resolution that offers 15 frames per second or more (check the
   size of the printed line against `agentvision cameras`).
4. Glance, then focus: `--max-size 640 --grid` gives a small picture of the whole frame with legible cell names on
   light and dark areas; `--cell C3:D4` (also with `--max-size`), `--region`, and `--scale` keep the part of the frame
   that the cells and fractions name, and the printed region matches the cells of the glance. `--grid-size 4x3 --grid`
   changes the grid, and `--max-size` together with `--scale` is an error. Through the daemon the printed lines are the
   same and the pictures show the same part of the frame.
5. `--warmup 0` gives a darker or less settled picture than the default on a camera that needs the warm-up.
6. While another program holds the camera, the command exits 1 with a message that names the camera, and no file is
   written.
7. After every run, another program (such as the camera app of the operating system) can open the camera: the camera
   is closed.
8. Opening a `VideoForWindows` camera (usually the entry named `Default`) is a known limitation: the command exits 1
   after the open timeout (about 15 seconds) with a message that names the camera, says the backend did not open the
   device, and recommends the `DirectShow` or `MediaFoundation` entry of the same camera. That entry works.
9. A camera whose privacy shutter or switch is closed, or whose access the operating system denied, can deliver a
   placeholder picture (for example a dark blue screen with a crossed camera icon). This is device behavior and not a
   defect; opening the shutter or the privacy setting gives real pictures.
10. With the lens covered, or with the privacy shutter closed on a camera that delivers black frames, `snap` exits 0,
    saves the picture, and writes the warning about a very dark picture on the error channel, with and without the
    daemon; with the lens uncovered the warning is gone.
11. `snap --camera 1 --output overview.png --max-size 640 --grid --output detail.png --cell A3:C5` saves two pictures
    of one frame and prints two lines; with `--json` the object reports one frame sequence for both outputs.
12. With two cameras, `snap --camera all --output room.png --max-size 1280` saves one picture with a label for each
    camera, readable on a light and on a dark scene; with the daemon and no camera open it fails with the hint.

The automated scenarios are `SnapCommand_Run_SeveralOutputs_WritesEachWithItsOptionsAndOneLineEach`,
`SnapCommand_Run_JsonThroughDaemon_ReportsTheSameOutputsAsInProcess`,
`SnapCommand_Run_AllCameras_ComposesOnePictureOfEveryCamera`,
`SnapCommand_Run_AllCamerasThroughDaemonWithNoneOpen_ReportsNoCameraOpenWithHint`,
`SnapCommand_Run_JsonSeveralOutputs_OneObjectWithOneFrameAndAnOutputEach`,
`SnapCommand_Run_JsonDarkPicture_WarningIsInTheObjectAndNotOnStderr`, and
`SnapCommand_Run_JsonUnknownCamera_ErrorObjectOnStdoutAndExitCodeOne`: each runs the command over fake cameras (and a
daemon over them where it says so) and parses the one JSON line or reads one line per output.
