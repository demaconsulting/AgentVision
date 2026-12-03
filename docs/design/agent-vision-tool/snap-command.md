## SnapCommand

![AgentVisionTool Structure](AgentVisionToolView.svg)

### Purpose

`SnapCommand` implements the `snap` command of the tool. Its single responsibility is to turn the options of the
`Context` into one request for one picture, take it, and report the saved picture or the error through the `Context`
output channels, so that the exit code says whether the picture was saved. The picture is taken through the background
daemon (the library's `DaemonClient`) when one runs, so that the camera stays open between pictures, and by the
AgentVisionCore library's `CameraSnapper`, which opens the camera, takes the picture, and closes it, otherwise. It is a
thin front-end: choosing the camera and the format, the warm-up, decoding, selecting the region, scaling, drawing the
grid, saving, and closing the camera
belong to the library, so the unit contains no camera logic and no image logic. It keeps no state about the run and does
not depend on how it was called, so another host of the command (a background service that keeps its own
`CameraSnapper`) can call the same `Run` overload.

### Data Model

`SnapCommand` holds no state. The class is `internal static`; all data is local to `Run` and its private helpers.

### Key Methods

**Run (context)**: Takes one picture, through the daemon when one runs and with the cameras of the host otherwise.

- *Parameters*: `Context context` — the options and the output target.
- *Returns*: `void`.
- *Preconditions*: `context` is not null and has the `--camera` and `--output` values.
- *Postconditions*: Either the line `Saved <file> (<width>x<height>) from <camera name>; frame <width>x<height>, region
  <x>,<y>,<width>,<height>` has been written, or an error has been reported and the exit code of `context` is 1.

Creates a `CameraSnapper` that uses the cameras of the host and calls the overload below with the default endpoint of
the user (which the `AGENTVISION_INSTANCE` environment variable can select).

**Run (context, snapper)**: Takes one picture with the given snapper, never through a daemon. The overload exists so
that tests can take a picture from a source that needs no hardware without depending on a daemon of the machine.

**Run (context, snapper, endpoint)**: Takes one picture through the daemon of the endpoint when one runs, and with the
given snapper otherwise.

- *Parameters*: `Context context` — the options and the output target; `CameraSnapper snapper` — the snapper to use when
  no daemon runs; `DaemonEndpoint? endpoint` — the daemon to prefer, or null to never look for one.
- *Returns*: `void`.
- *Preconditions*: `context` and `snapper` are not null; `context` has the camera and the output file.
- *Postconditions*: As above. With the snapper, the camera is closed before the method returns.

The method maps the options to a `SnapRequest`: the camera and the output files, each with its own options
(`Context.Outputs`, the library's `SnapOutput` values, passed on unchanged); a `CameraOpenOptions` with the capture
width, capture height, and frame rate, and, only when `--warmup` was given, the warm-up in milliseconds (options that
were not given keep the library defaults; `BuildOpenOptions` does the mapping and is shared with the `open` command). It
then creates the folder of every output file that does not exist with `PathHelpers.CreateParentDirectory` (a blank path
is left to the library, which rejects it), so that both routes find the folder, and chooses the route. When a process
holds the lock of the endpoint, the daemon is used: the output paths are resolved against the working directory of the
command (the daemon runs in another directory and writes the files itself), and `DaemonClient.Snap` takes the picture.
Otherwise `CameraSnapper.Snap` takes it in this process. A daemon that is unreachable, speaks another protocol version,
or refuses the request is an error and not a reason to fall back, because a second process that opened the camera would
fail or fight the daemon for it. Both routes return a `SnapResult`, and `Report` writes one result line per file from
the path as the user typed it with `DescribeSaved`, so the output is the same. A picture of all cameras (`--camera all`,
region `null`) names its cameras instead of a frame and region:
`Saved room.png (1280x720) from 2 cameras (0: Desk, 1: Window)`. With `--json` `Report` writes the object that
`JsonOutput` describes (the cameras and frames used, with their sequence numbers, and an entry for each file) and every
failure and warning goes into the object, never to the error channel.

The capture format is decided when a camera is opened. The route through this process opens the camera itself, so the
capture options always apply and nothing can conflict. The daemon applies them only to a camera that it opens; when the
answer carries a `RequestedFormat` (the camera was already open in another format than the options select), the picture
was taken anyway and the command writes the usual lines first and then a warning (kind `captureFormatConflict`) through
`Context.AddWarning`. The warning names the camera as the user typed it, the open format, the format the options would
have selected, and the two commands that change the format: `agentvision close --camera <camera>`, then
`agentvision open --camera <camera>` followed by the capture options the user gave (`DescribeConflict`,
`DescribeCaptureOptions`). The camera in those commands is quoted by `QuoteArgument` when it is empty or contains white
space or a double quote, so that a name such as `Desk Camera` is written `"Desk Camera"` and the command can be copied
and run. The exit code stays 0.

After the result lines (and a conflict warning), both routes call `WarnWhenDark` for each saved file with its mean
brightness, which the library measured. The library decides what is very dark (`SavedImageInfo.IsDark`, which is
`CameraImage.IsDark`: below 8% of full scale); this unit words the warning (kind `darkPicture`, naming the file when
there are several), through `Context.AddWarning`, so that the text is identical on both routes, the exit code stays 0
(the picture was saved), and `--silent` and `--log` apply as for every warning. The result line is unchanged: the
brightness is reported only when it needs attention, which keeps the common line short for an agent that reads it.

**WithOpenHint**: Appends the hint about the capture format to the message of a failure to open a camera, when the
exception is a `CameraOpenException` or a `DaemonRequestException` of kind `cameraOpen` and no capture option was given.
Without a capture option a camera opens at its highest resolution that offers at least 15 frames per second, which
several cameras on one USB hub may not afford together; the hint names that cause and `--capture-width` and
`--capture-height` as the remedy. The `open` command shares the method.

**DescribeSaved**: Builds the result line of one file from the path as typed, the size of the saved picture, the camera
name, the size of the full frame, and the region of the frame in full-frame pixels. The region is written the way
`--crop` takes it (`x,y,width,height`), so that the same part of the frame can be asked for again; both routes give it
the numbers of their `SnapResult`. When any frame of the result has `OpenedNow` (the snap had to open the camera, so it
was slow), the line ends with `; camera opened for this snap`; a camera that the daemon already held gives no suffix.

**Report**: In text mode it writes the result lines first and the warnings (`AddWarnings`: the format conflict and every
dark picture) after them, so that a reader sees what was saved before what to check. With `--json` the warnings are
added first because they travel inside the object, which is written last.

**Format text**: The text of a capture format (`1280x720 JPEG 30 fps`) in the warning about ignored capture options, and
in the `open` and `status` commands, is `CameraFormat.ToString()` of the library; the commands keep no formatting of
their own.

Output, on success:

```text
Saved frame.png (640x360) from Integrated Webcam; frame 1920x1080, region 0,0,1920,1080; camera opened for this snap
```

On a conflict the error channel additionally receives, for example:

```text
Warning: Camera 1 is already open in 1920x1080 JPEG 30 fps, so the capture options of this snap were ignored (they select 640x480 YUYV 30 fps); the picture was taken in the open format. The capture format is decided when a camera is opened: run 'agentvision close --camera 1', then 'agentvision open --camera 1 --capture-width 640 --capture-height 480'.
```

A very dark picture additionally receives, on the error channel and with exit code 0:

```text
Warning: The saved picture is very dark (mean brightness 2% of full scale). Check the lighting, a privacy shutter, or the lens cover, then snap again.
```

### Error Handling

A null argument is rejected with `ArgumentNullException`. A context without the camera or the output file is rejected
with `InvalidOperationException`; a context created from a command line that asks for the command always has them.

The problems that a user can cause or meet are expected: the library's `CameraException` family (camera not found,
cannot be opened, delivers no frame in time, fails while it is used), the library's `DaemonException` family (no answer,
another protocol version, a request that the daemon refused, whose message the daemon has already cleaned of parameter
names), `ArgumentException` (unsupported extension, a name that several cameras share, a pixel crop outside the picture,
a cell outside the grid, an invalid option), `IOException` (also an output folder that cannot be created),
`UnauthorizedAccessException`, `NotSupportedException` (an output path of an unsupported form), and
`InvalidDataException` (a damaged frame). Each is written as `Error: <message>` through `Context.ReportError`, which
sets the exit code to 1 and writes to the error channel, the log file, and, unless `--silent` is given, the console
(with `--json`, as an error object on stdout with the stable kind of `JsonOutput.ErrorKind`); a failure to open a
camera, when no capture option was given, has the hint of `WithOpenHint` appended. The runtime appends
` (Parameter '<name>')` to the message of an `ArgumentException`; the name is a parameter of the library and means
nothing on the command line, so it is removed. Any other exception is a defect: it propagates to `Program.Main`, which
writes it to stderr as an unexpected error and re-throws it, as for the other commands.

### Dependencies

- **CameraSnapper**, **SnapRequest**, **SnapResult**, **CameraOpenOptions**, and the **CameraException** types of the
  AgentVisionCore library (see *Capture Design*): the camera work and its errors.
- **DaemonEndpoint**, **DaemonClient**, and the **DaemonException** types of the AgentVisionCore library (see *Daemon
  Design*): the lock probe that says whether a daemon runs, and the picture through it.
- **Context** — the options (`Camera`, `Outputs`, `Json`, `CaptureWidth`, `CaptureHeight`, `Fps`,
  `WarmupMilliseconds`) and the output channels `WriteLine`, `AddWarning`, `ReportError`, and `WriteJsonResult`, which
  honor `--silent` and `--log`.
- **JsonOutput** — the schema of the `--json` result.
- **PathHelpers** — `CreateParentDirectory` creates the folder of each output file before the picture is taken.
- **CropRectangle** and **CameraImage** (`IsDark`) of the AgentVisionCore library — the region in the result line and
  the verdict on the brightness.

### Callers

- **Program** — calls `Run(context)` when the `snap` command is given.
- **DaemonControlCommands** — calls `BuildOpenOptions` to map the capture options of the `open` command, and
  `WithOpenHint`.
