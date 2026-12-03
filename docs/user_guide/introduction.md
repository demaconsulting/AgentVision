# Introduction

The workflow below shows how an AI agent uses AgentVision: the agent runs `agentvision` commands, the commands talk
through a per-user pipe to a daemon that keeps the cameras open, the daemon writes the pictures as image files, and the
agent opens the files and looks at them.

![Workflow: an AI agent runs agentvision commands, the commands talk through a per-user pipe to a daemon that keeps
the cameras open, the daemon writes PNG, JPEG, or BMP image files, and the agent opens the files and looks at the
pictures](workflow.svg)

## Purpose

AgentVision gives AI agents fast access to webcams. Its goal is low-latency webcam capture: keeping
multiple cameras open ("hot") so that frames can be captured, cropped, scaled, and saved with almost no delay. It is
delivered as two packages:

- **`DemaConsulting.AgentVision.Core`**: a .NET library that owns all camera logic and can be used by any
  .NET application.
- **`DemaConsulting.AgentVision.Tool`**: a .NET tool, command `agentvision`, that exposes AgentVision from the
  command line. It is a thin front-end for the library.

AgentVision is under active development. Listing the cameras of a machine and the video formats they support, and
saving one picture of a camera (whole, or a region of it, scaled down and with a labeled grid) as PNG, JPEG, or BMP,
are available in both packages. The library
can also keep cameras open and hand out their frames, and it contains the background daemon (server, protocol, and
client) that keeps cameras open for other processes. The tool starts and controls the daemon with the `start`, `stop`,
`status`, `open`, and `close` commands, and `agentvision snap` takes its pictures from the daemon when one runs; without
a daemon, each `agentvision snap` opens the camera, waits for the warm-up, and closes it again. This guide documents
only what exists in the current release.

## Scope

This user guide covers:

- Installation instructions for the tool and the library
- Listing cameras with the tool and with the library
- Saving a picture with the tool
- Running the daemon: starting and stopping it, opening and closing cameras, the instance name, the security model,
  the camera quirks, and troubleshooting
- Capturing frames with the library: opening cameras, snapshots, cropping, scaling, grids, saving, options, and errors
- Usage examples for common tasks
- The built-in `agentvision help` command
- Command-line options reference
- Practical examples for various scenarios

# Continuous Compliance

AgentVision follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and yamllint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build

# Installation

AgentVision runs on Windows and Linux with .NET 10 or .NET 11.

Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.AgentVision.Tool
```

Add the library to a .NET project with:

```bash
dotnet add package DemaConsulting.AgentVision.Core
```

# Usage

## Display Version

Display the tool version. The output is the version string alone, with no banner, so a script can read it:

```bash
agentvision --version
```

## Banner

The tool prints its banner (the tool name, version, and copyright line) only where a person looks for orientation:
for `--help`, for `--validate`, and for a run without arguments. The version query and every command (`cameras`,
`snap`, `start`, `stop`, `status`, `open`, and `close`) print no banner, so their output is only what you asked for.

## Default Behavior

When invoked with no arguments, the tool displays the banner and copyright notice, followed by one line of
guidance that points to the usage text and the help topics. This is not an error, and the exit code is 0:

```bash
agentvision
```

## Listing Cameras

List the video capture devices that the machine reports, and the video formats each one supports:

```bash
agentvision cameras
```

The command only looks at the devices; it does not start capturing from any of them, so it does not switch a camera on
or disturb a program that is using it. The first line reports how many cameras were found, and each camera is then
listed under its index, which is its position in the list, with a compact summary:

```text
Cameras found: 1

Camera 0: Integrated Webcam
  Backends:    MediaFoundation (preferred), DirectShow
  Best:        1920x1080 JPEG 30 fps (2 formats)

Add --formats to list every format of each camera.
```

`agentvision cameras --formats` adds the details of each camera:

```text
Camera 0: Integrated Webcam
  Id:          MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#...
  Backend:     MediaFoundation
  Backends:    MediaFoundation (preferred), DirectShow
  Description: Integrated Webcam
  Formats (2):
    1920x1080  JPEG  30 fps
    640x480    YUYV  30 fps
```

The summary shows the **Backends** that report the camera (the preferred one first) and the **Best** format: the
largest picture and, at that size, the highest frame rate, with the number of formats. The detailed form adds:

- **Id**: the stable identifier, made of the backend and the identity the backend gives the device. Use it, not
  the index, to refer to a camera, because the index can change when cameras are attached or removed.
- **Backend**: the part of the operating system that reported the camera (the preferred one): `MediaFoundation` or
  `DirectShow` on Windows, and `V4L2` on Linux.
- **Description**: the description that the backend reports.
- **Formats**: every way to capture video that the camera offers: the frame size, the pixel format, and the frame
  rate in frames per second, the largest and fastest first. Formats that cannot be captured are not listed.

Windows can report one physical camera through several backends (Media Foundation, DirectShow, and Video for Windows),
so the raw list of the capture library shows the same camera more than once. The tool lists each physical camera once:

- **One camera.** Entries that carry the same device identity in their `Id` (the part of the device path before the
  interface class, which both Windows backends report alike) are one camera. Two cameras of one model have different
  identities and stay two cameras. An entry without such an identity (a virtual device, a V4L2 node) joins a camera of
  the same name only when that camera has no entry of the same backend yet, so two cameras of one backend that share a
  name always stay two cameras.
- **Preferred backend.** The camera is listed with the entry of its preferred backend: `MediaFoundation`, then
  `DirectShow`, then `AVFoundation`, then `V4L2`. Its `Id` and `Backend` are those of that entry, and the **Backends**
  line (printed only when other backends report the camera too) names the others.
- **Hidden entries.** The Video for Windows entry named `Default` is not a real device and, being a legacy backend that
  needs a message pump, cannot be opened, so it is never listed.
- **Order.** The cameras are ordered by name (ignoring letter case) and then by a key of the device, so the index does
  not change when the preferred backend or the order of the entries reported by the operating system changes.

**Which camera does `--camera` select?** A number is always the index in this list. A name (letter case does not
matter) selects the camera of that name, whichever backend reports it; two different cameras with one name are an
error that lists their indexes and `Id`s. The `Id` of one backend entry, such as the `DirectShow` entry of a camera
whose preferred entry is `MediaFoundation`, selects exactly that backend, which is how to ask for it. The daemon keeps
one hot camera for each physical camera, so the index, the name, and the `Id` of any entry all reach the same open
camera; asking for the `Id` of another entry while the camera is open through its preferred backend is an error that
says to close the camera first or to use the index or the name.

**Backend fallback.** A camera that an index or a name selects opens through its preferred backend. When that backend
cannot open the device, has no usable format, or opens it but delivers no frame, the next backend of the same camera is
tried, so a driver problem of one backend does not stop a picture. `agentvision open` and `agentvision status` show the
backend that is in use. When every backend fails, the error names each backend with its reason. The `Id` of one backend
entry asks for exactly that backend and never falls back. If a backend opens but stays silent, the fallback adds its
first-frame wait (the warm-up plus five seconds at most) before the next backend is tried.

**All backends.** `agentvision cameras --all-backends` lists every entry that each backend reports, also the hidden
ones, and says which camera each entry belongs to (`0 (preferred entry)`, `0 (alternative to MediaFoundation)`, or
`not listed (this backend cannot be opened)`). Use it to check why a camera is listed as it is. The entries are not
numbered, because a number always means a camera: refer to an entry by its `Id`.

### No Camera Found

When the machine has no camera, the command prints `No cameras found.` and exits with code 0, because finding no
camera is a normal answer on a server or a build agent, and not an error. If you expected a camera, check that:

1. The camera is attached and enabled, and the operating system shows it in its own device settings.
2. No other program holds the camera, such as a video call. Close it and list again.
3. On Linux, the device nodes `/dev/video*` exist, and your account may read and write them. Add your account to
   the `video` group and sign in again.
4. A virtual machine or container has the camera passed through to it.

The listing follows `--silent` and `--log`, so a script can keep it in a file:

```bash
agentvision --silent --log cameras.log cameras
```

## Saving a Picture

Save one picture of a camera to a file:

```bash
agentvision snap --camera 0 --output frame.png
```

The tool opens the camera, discards the frames of the warm-up, saves the next frame, closes the camera, and prints one
line with the file, the size of the saved picture, the camera, the size of the full frame, and the region of the frame
that the picture shows, such as
`Saved frame.png (1280x720) from Integrated Webcam; frame 1280x720, region 0,0,1280,720; camera opened for this snap`
(the last part appears only when this snap had to open the camera, which is slow). Any warning is written after the
result lines. The exit code is 0. Without a
daemon, each call pays the start-up
and warm-up time of the camera, which is a second or more; with a daemon (see *Running the Daemon*), only the first call
for a camera does.

`--camera` takes the index that `agentvision cameras` prints, the name of the camera, or the `Id` of one of its backend
entries. Use the name or the `Id` in scripts, because the index can change when cameras are attached or removed. A name
that two different cameras share is an error that asks for the index or the `Id`; a camera that several backends report
is one camera that opens through its preferred backend, and its `Id` selects exactly that backend, as described under
*Listing Cameras*. `--output` takes the file to write. The extension chooses the format: `.png`,
`.jpg` or `.jpeg`, and `.bmp`. An existing file is overwritten, and the folder must exist.

**What size do I get?** With no region, scale, or grid option (`--output` is always required), the picture is the whole
capture frame, such as 3840x2160 on a 4K camera. `--crop`, `--region`, and `--cell` without `--max-size` or `--scale`
return **full-resolution pixels** of that part of the frame. Cells follow the full-frame grid: on 3840x2160 with the
default 8x6 grid every cell is 480x360 pixels, so `C3:E5` (3x3 cells) is 1440x1080. Add `--max-size` or `--scale` to
shrink the result. A very dark picture is saved too, with a warning; see *Troubleshooting Pictures*.

**Quote the comma lists.** PowerShell splits an unquoted comma list into separate arguments, so write
`--crop "100,50,400,300"` and `--region "0.25,0.25,0.5,0.5"` with quotes; the quoted form is right in every shell. A
value that arrives as a single number gets an error that says to quote it.

### Glance, Then Focus

A large frame costs time and tokens that a first look does not need. Look at the whole frame first, small and with a
labeled grid, and then ask for only the part that matters:

```bash
# Glance: the whole frame, at most 640 pixels on the long side, with grid lines and cell names,
# and focus: only cells C3 to D4, at most 800 pixels on the long side, both from the same frame
agentvision snap --camera 1 --output glance.png --max-size 640 --grid --output focus.png --cell C3:D4 --max-size 800
```

### Several Pictures from One Frame

`--output` can be given up to 16 times (with different files). The options `--crop`, `--region`, `--cell`, `--max-size`,
`--scale`, `--grid`, and `--grid-size` belong to the `--output` **before** them, so the command above is "the glance,
then the focus". An option of this kind before the first `--output` is an error
(`--cell must come after the --output it applies to`), and so are two exclusive options in one output; the message names
the output. `--camera`, the capture options (`--capture-width`, `--capture-height`, `--fps`, `--warmup`), and `--json`
belong to the whole command: give each once, anywhere. All files are made from the **same captured frame**, which is
decoded once, so they show the same moment, and the command prints one result line per file, in the order of the
options; it works the same with and without the daemon. Every output is checked before the camera is touched, so a
mistake in the last one writes no file.

### All Cameras in One Picture

`--camera all` composes the latest frame of every camera into **one labeled picture**:

```bash
agentvision open --camera 0
agentvision open --camera 1
agentvision snap --camera all --output room.png --max-size 1280
```

The tiles are laid out in `ceil(sqrt(n))` columns (two cameras side by side, three or four in a 2x2 grid), each fitted
into a cell with its aspect ratio and centered on a dark background, and each labeled at its top-left corner with the
number that `cameras` shows and the name of the camera (`1: Integrated Webcam`) in white text with a dark outline on a
translucent plate, so that the label reads on light and on dark scenes. `--max-size` and `--scale` apply to the whole
picture (without them the longer side is at most 1920 pixels; a picture is never enlarged and never larger than 8192
pixels), and a region (`--crop`, `--region`, `--cell`) or a grid is refused. The brightness that the result reports is
measured before the labels are drawn. **With the daemon** the picture shows the cameras that are open in it; with none
open the command fails and tells you to `open` the cameras you want. **Without the daemon** `snap` opens every camera
one after the other, which costs the start-up of each (several seconds per camera), and a camera that fails fails the
command.

The grid has 8 columns (letters `A` to `H`, from the left) and 6 rows (numbers `1` to `6`, from the top) unless
`--grid-size` says otherwise, for example `--grid-size 4x3` (up to 26 by 26). It always covers the **full frame**, so a
cell has the same name and the same pixels whatever region and scale a picture is saved with. Cell names are drawn at
the top left of each cell, white with a dark outline, and the lines have a light and a dark part so that they show on
bright and on dark scenes. `--grid-size` has an effect only with `--grid` (which draws the grid) or `--cell` (which
names cells with it); use the same size for the glance and the focus.

The options that choose what is saved:

| Option | Meaning |
| --- | --- |
| `--crop <x,y,w,h>` | The region in pixels of the full frame: left edge, top edge, width, and height |
| `--region <x,y,w,h>` | The region as fractions of the frame from 0 to 1, such as `0.25,0.25,0.5,0.5` |
| `--cell <c>` or `--cell <c>:<c>` | One cell such as `C3`, or the block between two corners such as `C3:D4` |
| `--max-size <px>` | Shrink so that the longer side is at most this many pixels, from 1 to 8192 |
| `--scale <factor>` | Shrink both sides by a factor above 0 and at most 1 |
| `--grid` | Draw the grid lines and cell names over the picture |
| `--grid-size <cols>x<rows>` | The grid, from 1x1 to 26x26; the default is `8x6` |

- The steps always run in the same order: **select the region, scale it, then draw the grid**. The grid is drawn last,
  so lines and labels are sharp at the final size, and they are positioned by the full frame.
- At most one of `--crop`, `--region`, and `--cell` may be given, and at most one of `--max-size` and `--scale`. A grid
  size without `--grid` or `--cell` is an error. All of these are found before the camera is touched.
- A picture is **never enlarged**: a maximum size above the picture, or a factor of 1, leaves it as it is. The aspect
  ratio is kept, and each side has at least one pixel.
- Fractions and the scale factor use a decimal point whatever the language setting of the machine.
- The region is resolved against the frame that the camera really delivers, which can differ from the format that it
  announced. Fractions and cells always fit; a pixel region that does not fit is an error.
- The result line names the region in pixels of the full frame, in the syntax of `--crop`, however the region was named,
  for example `Saved focus.png (480x360) from Webcam; frame 1920x1080, region 480,360,480,360`. Feeding it back as
  `--crop "480,360,480,360"` takes the same part of the frame again, without the grid.
- Cells cover the frame exactly: the edge of cell `i` of `n` on a side of `size` pixels is at `floor(i * size / n)`, so
  neighboring cells share their edges, with no gap and no overlap, even when the size does not divide evenly.
- The options work the same with and without the daemon, and the daemon gives the same picture, byte for byte, as a
  snap that opens the camera.

### Capture Format and Warm-Up

```bash
# Keep the region that starts at x=100, y=50 and is 400 by 300 pixels
agentvision snap --camera 0 --output region.jpg --crop "100,50,400,300"

# Capture at 1280 by 720 and 30 frames per second instead of the highest resolution
agentvision snap --camera "Integrated Webcam" --output hd.png --capture-width 1280 --capture-height 720 --fps 30

# Let the camera settle for 2 seconds
agentvision snap --camera 0 --output steady.png --warmup 2000
```

- `--crop <x,y,w,h>` takes four whole numbers: the left edge, the top edge, the width, and the height, in pixels. The
  position must not be negative, the size must be positive, and the region must lie inside the picture.
- `--capture-width`, `--capture-height`, and `--fps` choose the capture format. They are preferences: the tool opens the
  format of the camera that comes closest. The line that the tool prints shows the size of the saved picture, after
  the region and the scale.
- `--warmup <ms>` sets how long frames are discarded after the camera starts, from 0 to 60000. The default is 1000.
  Most cameras deliver dark or badly exposed frames at first. Raise the value for a camera that needs longer, or use 0
  to take the first frame.

All values are checked before the camera is touched, so a wrong command fails at once.

### The Capture Format Is an Open-Time Decision

A camera streams in one format (size, pixel format, and frame rate) from the moment it is opened until it is closed.
That format is chosen when the camera is opened, from the capture options if you give them, and otherwise by this
default: the highest resolution that the camera offers at 15 frames per second or more; at the same resolution the
higher frame rate, and then the compressed JPEG format, because it needs the least USB bandwidth. A camera that cannot
reach 15 frames per second opens in its fastest format. There is no upper limit, so a 4K camera opens at 4K.

- **Speed or detail.** A high-resolution capture (the default, for example 4K) gives full detail for `--cell`,
  `--region`, and `--crop` zooms, but every snap then decodes the whole frame, which takes noticeably longer for a 4K
  frame than for a 1080p one (roughly up to a second at 4K, depending on the machine), so each overview is slower too.
  Opening the camera at a lower capture size, for example `--capture-width 1920 --capture-height 1080`, makes every
  snap, overviews included, faster, at the cost of the detail that a zoom can show. Choose the size when you open the
  camera: `agentvision open --camera <n> --capture-width 1920 --capture-height 1080`.
- **USB bandwidth.** The default is as sharp as the camera can be, and that is a lot of data. Several high-resolution
  cameras on one USB hub may not open together, because the hub cannot carry the data of all of them; the second or
  third camera then fails to open. When a camera cannot be opened and you gave no capture option, the error message ends
  with that hint. Ask for a smaller capture format, for example `--capture-width 1280 --capture-height 720`; with a
  daemon, give the options to `open`.
- **A camera that is already open.** With a daemon, a hot camera keeps its format, so the capture options of a later
  `snap` cannot apply. The `snap` still takes the picture, in the open format, and prints a warning on standard error
  (the exit code stays 0) that starts with `Warning: Camera 1 is already open in 1920x1080 JPEG 30 fps` and says which
  format the options would have selected. The warning names the way to change the format: run
  `agentvision close --camera <camera>`, then `agentvision open --camera <camera>` with the capture options. Options
  that select the format that is already open (or no options) never cause a warning. `--silent` hides the warning, and
  `--log <file>` keeps it.
- **Without a daemon.** `snap` opens the camera itself, so the capture options always apply and there is nothing to warn
  about.

### Snap Command Errors

A problem prints `Error: ...` with the reason on standard error, writes no file, closes the camera, and exits with
code 1. Typical messages:

- The camera was not found. The message lists the cameras that are available.
- The camera cannot be opened, for example because another program holds it, or because several high-resolution
  cameras share one USB hub. Close that program, or capture at a smaller format with `--capture-width` and
  `--capture-height`.
- The `VideoForWindows` entry of a camera (usually named `Default`) cannot be opened by the capture library. The camera
  list does not contain it, so a selector that names it is reported as not found; select the camera by index or name.
- Every picture is a placeholder image (for example a dark blue screen with a crossed camera icon). See
  *Troubleshooting Pictures*.
- The camera delivers no frame within 5 seconds after the warm-up, or stops while it is used.
- The output file has an extension that is not supported, or its folder cannot be created (for example because a file
  has its name). A folder that does not exist is created.
- The crop does not fit inside the picture that the camera delivers, or a cell is outside the grid (for example `I9`
  in the default 8x6 grid).
- Two ways to name the region (`--crop`, `--region`, `--cell`), both `--max-size` and `--scale`, or a `--grid-size`
  without `--grid` or `--cell` were given; these are reported before anything else, like any wrong option value.

`--silent` hides the message but the exit code stays 1, and `--log <file>` also writes the message to a file. Run
`agentvision help snap` for these examples in the built-in help.

### Troubleshooting Pictures

A snap that succeeds saved what the camera delivered, and the camera can deliver a picture that shows nothing useful.

- **The picture is very dark.** When the mean brightness of the saved picture is below 8% of full scale, `snap` still
  saves it and exits 0, and prints one warning on standard error, for example
  `Warning: The saved picture is very dark (mean brightness 2% of full scale). Check the lighting, a privacy shutter, or the lens cover, then snap again.`
  The result line on standard output is unchanged, and the warning is the same with and without the daemon. Check, in
  this order: the room is lit, a privacy shutter or the lens cover is not closed, and the camera has had time to
  adjust (raise `--warmup`; for a camera that the daemon keeps open, the first frames after opening are the darkest).
  The brightness is that of the saved picture before the grid is drawn, so a `--cell` on a dark part of a lit scene can
  warn although the whole frame does not. `--silent` hides the warning and `--log <file>` keeps it.
- **The picture is a "camera off" placeholder.** Some cameras (integrated webcams in particular) deliver real frames for
  about the first second and then a placeholder picture, such as a dark blue screen with a crossed camera icon, when a
  privacy shutter or switch, or the camera privacy setting of the operating system (on Windows: Settings, Privacy,
  Camera), has turned the camera off. The placeholder is not dark, so no warning appears; the tool does not try to
  recognize it. Every picture is then the placeholder, with or without the daemon, because this is the behavior of the
  device or driver. Open the shutter, turn the camera on, allow desktop apps to use the camera, or use another camera.

## Running the Daemon

Opening a camera takes several seconds, so `agentvision snap` is slow when it opens the camera for every picture. The
daemon is a background process of your account that keeps cameras open ("hot"). When it runs, `agentvision snap` asks it
for the newest frame, which is already in memory, so the picture is nearly instant once the camera is open. The daemon
is optional: without one, `snap` works as described under *Saving a Picture*.

### Starting, Using, and Stopping the Daemon

A typical session of an agent or a script:

```bash
# Start the daemon; it returns when the daemon answers, usually within a second or two
agentvision start

# The first snap of a camera opens it; the camera then stays open and every later snap is fast
agentvision snap --camera 1 --output first.png
agentvision snap --camera 1 --output second.png
agentvision snap --camera 1 --output detail.jpg --crop "100,50,400,300"

# Show the daemon and the cameras it holds open
agentvision status

# Close the cameras and end the daemon
agentvision stop
```

`start` prints `AgentVision daemon started (process 1234).` and exits 0. Starting the daemon opens no camera: **the
first `snap` of each camera opens it, which takes several seconds** (the camera starts, and its exposure settles), and
only the later snaps are nearly instant. To pay that cost at a moment of your choice, right after `start` run
`agentvision open --camera <n>` (see *Opening and Closing Cameras*), which also waits for the first frame. The daemon
has no window, prints nothing, and does not keep your console busy: `start` returns also when a program reads its output
until the end, and the daemon goes on after you close the terminal. `start` is safe to repeat: when a daemon already
runs, it only says so and exits 0, and two `start` commands at the same time are safe too. It exits 1 with `Error: ...`
when the daemon cannot be started, ends early, or does not answer within 30 seconds; the message ends with the last
lines of the daemon log.

On the development machine used for this documentation, the first `snap` of a camera took about 4 to 5 seconds because
it opens the camera, and each later `snap` about half a second, of which most is the start-up of the .NET process of
the command; your numbers depend on the camera and the machine.

`stop` closes all cameras of the daemon and ends it. With no daemon it says
`The AgentVision daemon is not running.` and exits 0, so it is safe at the end of every script. `status` only looks: it
opens and changes nothing, and it also exits 0 when no daemon runs; it then adds the line `  Instance:  default` (or the
name that `AGENTVISION_INSTANCE` selects). For each camera that the daemon holds it shows the
index that `cameras` lists, the format in use, how long the camera has been open, the number of frames received, and the
age of the newest frame:

```text
AgentVision daemon is running.
  Instance:  default
  Process:   1234
  Protocol:  3
  Started:   2026-01-15 09:30:00 (up 00:12:34)
Open cameras: 1

Camera 1: USB Webcam
  Id:          DirectShow:\\?\usb#vid_291a&pid_3369&mi_00#...
  Backend:     DirectShow
  Format:      1280x720 JPEG 30 fps
  Open for:    00:01:02
  Frames:      1856
  Last frame:  0.03 s ago
  State:       streaming
```

A `Last frame` age that keeps growing means that the camera has stopped delivering frames: close it and open it again.

### Opening and Closing Cameras

You do not have to open a camera: the first `snap` of a camera opens it. Use `open` to pay the start-up time at a moment
that you choose, for example while you set up the scene, and `close` to free a camera for other programs while the
daemon keeps running:

```bash
agentvision open --camera 1
agentvision open --camera 1 --capture-width 1280 --capture-height 720 --fps 30
agentvision close --camera 1
agentvision close --all
```

`open` waits for the first frame and prints `Opened camera 1: <name> (1280x720 JPEG 30 fps)`. It needs a running daemon
and does not start one; without a daemon it exits 1 and tells you to run `start`. Opening a camera that is already open
is not an error: the command prints `Already open: ...`, shows the format in use, and, when you gave capture options,
says that they apply only when a camera is opened. `close` needs exactly one of
`--camera <camera>` and `--all`. Closing a camera that is not open exits 1 with `Error: Camera '...' is not open.`;
`close --all` is safe to repeat and exits 0 also when nothing is open or no daemon runs.

### How snap Uses the Daemon

- When a daemon runs, `snap` asks it for the picture, and the printed line is the same as without a daemon.
- The daemon writes the picture file, so the tool turns a relative `--output` into an absolute path, relative to your
  current folder, before it sends the request. The daemon can write every path that your account can write.
- `--capture-width`, `--capture-height`, `--fps`, and `--warmup` apply only when the daemon opens the camera. A camera
  that is already open keeps its format: the `snap` still completes and prints a warning (see *The Capture Format Is an
  Open-Time Decision*); close the camera and open it again to change the format.
- `--crop`, `--region`, `--cell`, `--max-size`, `--scale`, `--grid`, and `--grid-size` travel to the daemon, which
  applies them to the frame it holds with the very steps of a snap that opens the camera, so the picture and its result
  line (the size of the picture, of the frame, and the region) are the same. A pixel `--crop` is checked against the
  picture that the camera really delivers, as without a daemon.
- If the daemon does not answer, `snap` fails with a message. It does not fall back to opening the camera itself,
  because that would fight the daemon for the camera.
- A camera that stops or is unplugged while it is open is closed by the daemon and opened again once by the next `snap`;
  when that fails, `snap` reports the problem as usual and the daemon keeps running.

### Lifetime

There is no idle time-out. The daemon runs until `agentvision stop`, until you sign out, or until the machine restarts.
A running daemon locks the program files of the tool, so run `agentvision stop` before you update or rebuild the tool.
After a crash, `start` works again at once, because the stale endpoint is recognized (see *Troubleshooting the Daemon*).

### Running Several Daemons (AGENTVISION_INSTANCE)

There is one daemon per user. Agents that share a machine, and run as the same user, would share that daemon and its
cameras, so **each agent sets `AGENTVISION_INSTANCE` to its own name**. The same variable runs a separate, independent
daemon for any other reason too (for example one per project, or one for each of
several test runs): set it to a name of 1 to 32 letters, digits, `-`, and
`_`. All commands that use a daemon read it, so give them all the same value. `agentvision status` prints the instance
in use (`default` when the variable is not set), whether or not a daemon runs:

```bash
# bash
export AGENTVISION_INSTANCE=lab
agentvision start
agentvision snap --camera 1 --output lab.png
agentvision stop
```

```powershell
# PowerShell
$env:AGENTVISION_INSTANCE = 'lab'
agentvision start
```

Each instance has its own pipe, its own lock file, and its own log file. A command with an invalid instance name fails
with an error that says what is wrong. Two daemons cannot open the same camera at the same time.

### Security Model

The daemon is a local service of your account and is built to refuse everybody else:

- **Per-user pipe.** The daemon listens on a named pipe (on Linux, a Unix domain socket), not on a network port. The
  pipe name contains the user name, for example `agentvision-<user>`, so two users of one machine never reach each
  other's daemon.
- **Current user only.** The daemon creates the pipe with `PipeOptions.CurrentUserOnly`, and the client uses the same
  option, so the operating system refuses connections of other accounts, and the client refuses a server that another
  account created.
- **Your rights.** The daemon runs with your rights and writes the files that you name in `--output`. Treat it like the
  tool itself: anything that can run commands as you can use it, and nothing else can.
- **Versioned protocol.** The tool and the daemon exchange single JSON lines that carry a protocol version (currently
  3). A request with another version is refused with a message that names both versions.
- **One daemon per user and instance.** A lock file that the operating system releases when the process ends makes sure
  that only one daemon serves an endpoint, so a second `start` never takes over a running daemon.
- **State folder.** The lock file `daemon.lock` and the log file `daemon.log` (with the instance name added, such as
  `daemon-lab.log`) are in the `AgentVision` folder of your local application data folder: `%LOCALAPPDATA%\AgentVision`
  on Windows and `~/.local/share/AgentVision` on Linux.

### Camera Quirks

- **Integrated webcams can show a "camera off" placeholder.** See *Troubleshooting Pictures*: some integrated webcams
  (for example one named "Integrated Webcam") deliver real frames for about the first second of streaming and then a
  placeholder picture, such as a dark blue screen with a crossed camera icon, when a privacy shutter or switch, or a
  setting of the operating system, has turned the camera off. Every picture is then the placeholder, with or without the
  daemon, because this is the behavior of the device or driver. Turn the camera on, or use another camera.
- **The `Default` camera (VideoForWindows) cannot be opened.** On Windows the same physical camera can be reported
  through several backends. The `VideoForWindows` entry (usually named `Default`) is a legacy backend that FlashCap
  cannot open without a message pump, so it is not listed; `agentvision cameras --all-backends` still shows it. The
  daemon keeps one open camera for each physical camera, so its index, its name, and the `Id` of any of its entries
  reach the same camera.
- **One program per camera.** A camera can be open in one program at a time. While the daemon holds a camera, other
  programs cannot use it. Run `agentvision close` or `agentvision stop` to free it.
- **The index can change.** The index that `cameras` prints changes when cameras are attached or removed. A script
  should use the `Id` or the name.

### Troubleshooting the Daemon

- **`The AgentVision daemon is not running. Start it with 'agentvision start'.`** The command needs a daemon and none
  answers. Run `agentvision start`. Check with `agentvision status`, which exits 0 either way.
- **A stale endpoint after a crash or a kill.** If the daemon process ended without stopping (it was killed, or the
  machine lost power), the pipe or socket file of the old daemon can be left behind, but the lock file is released by
  the operating system when the process ends. `agentvision start` recognizes that no daemon holds the lock, removes the
  stale Unix socket file if there is one, and starts a new daemon, so no manual cleanup is needed. `agentvision status`
  and `agentvision stop` report that the daemon is not running in this state, and exit 0.
- **A mismatched protocol version.** After you update the tool while a daemon of the old version still runs (a daemon
  of an earlier release speaks protocol version 1), commands
  report that the daemon speaks another protocol version than the client. Run `agentvision stop` and then
  `agentvision start`. `stop` ends a daemon of another version too, so it is the way out of the mismatch.
- **The daemon does not answer.** A command that waits for the daemon fails with
  `The AgentVision daemon did not answer within ... seconds.` when the daemon is busy or hangs. Run
  `agentvision status`; if that also fails, end the process of the daemon in your task manager (it is the `agentvision`
  or `dotnet` process that was started with `--daemon`) and run `agentvision start` again.
- **The daemon log.** The daemon has no console, so it writes its problems (for example an error while it starts, or a
  camera that fails) to `daemon.log` in the state folder named under *Security Model*, and `start` shows the last lines
  of it when the daemon does not come up. Read the file to find out why a start failed.
- **A camera that cannot be opened.** The message says why: another program holds the camera, the account may not use
  it, or the camera is open through another backend (name it by its index or name, or close it first). Close the other
  program. The daemon keeps running after such an error.
- **`snap` is slow even though the daemon runs.** The first `snap` of each camera opens it and takes several seconds.
  When every `snap` is slow, `agentvision status` shows whether the camera is listed as open; a camera that was closed
  with `close`, or that stopped and was closed by the daemon, opens again with the next `snap`.
- **The build or update fails because a file is locked.** A running daemon locks the program files of the tool. Run
  `agentvision stop` first.

## Using the Library

The `DemaConsulting.AgentVision.Core` library gives any .NET application what the tool gives a command line. Its public
API is in five namespaces, and `DemaConsulting.AgentVision.Core.Capture` is the natural entry point:

| Namespace | Use it to |
| --- | --- |
| `Cameras` | List the cameras and their formats (`CameraEnumerator`); `ICameraSource` is the seam for your cameras |
| `Capture` | Open a camera, keep it hot, take snapshots (`CameraOpener`, `CameraSession`); `CameraSnapper` takes one |
| `Imaging` | Turn a frame into a picture: region, scale, grid, and save (`CameraImage`, `ImageOutputOptions`) |
| `Daemon` | Use a running daemon from another process (`DaemonClient`), host one (`DaemonServer`), name one |
| `Daemon.Protocol` | Read the answers of the daemon client and react to the kind of a failure (`DaemonErrorKind`) |

Every namespace is documented with when to use it, how it is used from several threads, what to dispose, and a
getting-started example, which the generated API reference shows on the page of the namespace. The wire format of the
daemon (the JSON lines and their request and response records) is not public; `DaemonClient.ProtocolVersion` is the
version number that a program can compare with the version of a running daemon.

`CameraEnumerator` returns plain values, `CameraInfo` for each camera and `CameraFormat` for each format, and no type of
the capture library appears in the public API:

```csharp
using DemaConsulting.AgentVision.Core.Cameras;

var enumerator = new CameraEnumerator();
var cameras = enumerator.Enumerate();
if (cameras.Count == 0)
{
    Console.WriteLine("No cameras found.");
}

foreach (var camera in cameras)
{
    // ToString shows the name, the backends that report the camera, and the number of formats
    Console.WriteLine(camera);
    foreach (var format in camera.Formats)
    {
        // ToString shows the size, the pixel format, and the frame rate, for example 1920x1080 JPEG 30 fps
        Console.WriteLine($"  {format}");
    }
}
```

`Enumerate` returns an empty list, not an exception, when there is no camera. The list has one camera for each physical
camera, ordered by name and then by a key of the device, and the formats are ordered largest and fastest first, so the
same cameras give the same list every time. A camera that several backends report is one entry that carries the
preferred backend (`Backend`, `Id`, and `Formats`) and the others in `Alternatives`; `EnumerateBackends()` lists every
raw entry, and `Find` resolves an index, a name, or the `Id` of a backend entry to a camera (`enumerator.Find("0")`).
The text of a camera and of a format does not depend on the culture of the program, and a format whose camera reports no
frame rate is written without one. The list is a snapshot: call `Enumerate` again to see cameras that were attached or
removed.

An application, or a test, can supply its own source of camera descriptions, so that code that depends on the list
runs without camera hardware:

```csharp
public sealed class FixedCameraSource : ICameraSource
{
    public IReadOnlyList<CameraInfo> GetCameras() =>
        [new CameraInfo("Custom:1", "Test Camera", "Test Camera", "Custom", [new CameraFormat(640, 480, "YUYV", 30)])];

    // Only needed to capture; a source that is only listed can refuse it
    public IDisposable Open(CameraInfo camera, CameraFormat format, Action<EncodedFrame> frameArrived, Action<Exception> faulted) =>
        throw new NotSupportedException();
}

var cameras = new CameraEnumerator(new FixedCameraSource()).Enumerate();
```

A source can also stand in for a camera: its `Open` method starts delivering frames (each frame is the bytes of a JPEG,
PNG, or BMP file) to the callback it is given, and returns a handle whose disposal stops them. Pass it to
`new CameraOpener(source)` to run capture code without camera hardware.

## Capturing Frames with the Library

The library keeps a camera open ("hot"): opening a camera takes a second or more, but once it is open, taking a picture
is a read of the newest frame that is already in memory. An application that needs many pictures opens each camera once,
takes snapshots as often as it likes from any thread, and disposes the session when it is done. The camera is released
as soon as the session is disposed.

### Opening a Camera and Taking a Snapshot

```csharp
using DemaConsulting.AgentVision.Core.Capture;

var opener = new CameraOpener();

// "0" is the index in the list that CameraEnumerator.Enumerate returns; a name or the Id of a backend entry works too
using var session = opener.Open("0");

// The first snapshot waits for the warm-up (one second by default); later snapshots return at once
CameraFrame frame = session.Snapshot();

// The frame is the bytes of a JPEG, PNG, or BMP file: forward them as they are (frame.EncodedData), or save the picture
// (the extension chooses the format; Save decodes the frame and writes the file)
frame.Save("desk.png");
```

`Open` accepts the index of the camera in the list that `CameraEnumerator.Enumerate` returns (the number that the
`agentvision cameras` command prints for the same list), the name of the camera (letter case does not matter), or the
`Id` of one of its backend entries. A number is always an index. When Windows reports one camera through several
backends, the list shows it once, and an index or a name opens its preferred backend (`MediaFoundation`, then
`DirectShow`, then `AVFoundation`, then `V4L2`); the `Id` of one backend entry opens exactly that backend, which is how
to ask for it. Two different cameras that share a name are ambiguous and must be told apart by index or `Id`, and the
message lists them (see *Listing Cameras* for the grouping rule).

A `CameraFrame` is immutable and stays valid after the session is disposed. `Sequence` is the frame number, so two
snapshots with the same number are the same frame, and `ToImage()` decodes it on the thread that calls it, so a service
can forward the `EncodedData` bytes without decoding them at all. A camera that streams JPEG or PNG delivers its frames
as the device encoded them, and every other pixel format (such as `YUYV` or `NV12`) arrives converted to an
uncompressed 24-bit BMP, which is much larger; `session.Format.PixelFormat` names the camera format.

Decoding costs time that grows with the pixel count: roughly 0.1 to 0.4 seconds for a 1080p JPEG and up to about a
second for 4K, depending on the machine and its load. The decode happens after the snapshot, so it adds to the `Age` of
the frame, which keeps growing for as long as your code holds the frame: read `Age` right after `Snapshot()` to judge
how fresh the frame is, and do not read it after decoding or saving. `Age` is the time since the library received the
frame, and `CapturedAt` is that moment as a wall-clock time. Neither includes the delay before the frame reached the
library (exposure, USB transfer, and driver), which a process cannot observe; right after a snapshot a frame is
typically at most about one camera frame period old, 33 to 50 ms at 20 to 30 frames per second. The frame rate of a
format is the nominal rate that the camera advertises, and a camera in dim light can deliver fewer frames per second.

The capture settings of `CameraOpenOptions` (`Width`, `Height`, and `FramesPerSecond`) and the warm-up are read when the
camera is opened. They cannot change on an open session: to capture in another format, dispose the session and open the
camera again.

### Saving a Frame in One Call

`CameraFrame.Save(path, options)` is the shortest way from a frame to a picture file. It decodes the frame, applies the
optional `ImageOutputOptions`, saves the result in the format that the extension names (`.png`, `.jpg`, `.jpeg`, or
`.bmp`, in any letter case), releases everything it created, and returns a `SavedImageInfo`:

```csharp
var saved = frame.Save("overview.png", new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true });
Console.WriteLine($"{saved.Width}x{saved.Height} of {saved.SourceWidth}x{saved.SourceHeight}, region {saved.Region}");
if (saved.IsDark)
{
    Console.WriteLine("The picture is very dark.");
}
```

A path or option mistake (an empty path, an unsupported extension, a grid with no columns) is refused before the frame
is decoded, a region that does not fit the frame is refused with a message that names it, and an existing file is
overwritten. `Save` decodes the frame each time: to make several pictures of one frame with one decode, pass the paths
and options together to `SaveAll`, which returns one `SavedImageInfo` for each:

```csharp
var views = frame.SaveAll(
[
    ("overview.png", new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
    ("detail.png", new ImageOutputOptions { Region = ImageRegion.FromCells("C3:D4") })
]);
```

Every path and option is checked before the frame is decoded. Decode once with
`ToImage()` and apply each set of options with `ImageOutputOptions.Apply` when the intermediate images are wanted, as in
the next section.

### Cropping, Scaling, and Saving

```csharp
using DemaConsulting.AgentVision.Core.Imaging;

using var image = session.Snapshot().ToImage();

// Keep a region: x, y, width, height in pixels from the top-left corner
using var detail = image.Crop(new CropRectangle(100, 50, 320, 240));

detail.Save("detail.png");   // lossless
detail.Save("detail.jpg");   // small (quality 90); .jpeg works too
detail.Save("detail.bmp");   // uncompressed
```

The extension chooses the format (`.png`, `.jpg`, `.jpeg`, and `.bmp`, in any letter case), and any other extension is
refused with a message that lists the supported ones. A crop returns a new image with its own pixels, so the original
can be cropped again, and a region that does not fit inside the picture is refused with a message that names the region
and the size of the picture. `Save(Stream, ImageFileFormat)` writes to a stream instead of a file.

To do what the `snap` options do (select a region, scale it down, and draw the labeled grid, always in that order), use
`ImageOutputOptions`. A region is made with `ImageRegion.FromPixels`, `FromFractions`, or `FromCells`, a scale with
`ImageScale.FromMaxSize` or `FromFactor` (a picture is never enlarged), and the grid is an `ImageGrid` (8 columns by 6
rows by default, up to 26 by 26):

```csharp
var options = new ImageOutputOptions
{
    Region = ImageRegion.FromCells("C3:D4"),    // cells of the grid over the full frame
    Scale = ImageScale.FromMaxSize(800),
    ShowGrid = true                              // draw the grid and the cell names
};

using var rendered = options.Apply(image);       // the picture, the size of the frame, and the region
rendered.Image.Save("focus.png");
Console.WriteLine($"{rendered.SourceWidth}x{rendered.SourceHeight} frame, region {rendered.Region}");
```

`Apply` never changes the frame, and the picture is always its own copy. The region is a `CropRectangle` in pixels of
the full frame, whichever way it was named, so passing it to `ImageRegion.FromPixels` reproduces the same picture.
`ImageGrid` also offers the geometry directly: `CellName`, `TryParseCellRange`, and `GetRange` (the exact pixels of a
block of cells on a frame of any size, with neighboring cells sharing their edges).

### One Picture with One Call

When one picture is all that is needed, `CameraSnapper` opens the camera, waits for the warm-up, saves the picture, and
closes the camera, also when something fails:

```csharp
var snapper = new CameraSnapper();
var result = snapper.Snap(new SnapRequest("0", "desk.jpg",
    // optional: select the region, scale it, and draw the grid (the whole frame as it is when not set)
    new ImageOutputOptions
    {
        Region = ImageRegion.FromPixels(new CropRectangle(100, 50, 320, 240)),
        Scale = ImageScale.FromMaxSize(160)
    }));

var saved = result.Outputs[0];
Console.WriteLine($"Saved {saved.Path} ({saved.Width}x{saved.Height}) from {result.Frames[0].Camera.Name}");
Console.WriteLine($"frame {saved.SourceWidth}x{saved.SourceHeight}, region {saved.Region}");
```

Everything that can be checked without the camera (the file names and extensions, the folders, the options, a cell
against the grid, and a pixel crop against the size of the format that will be used) is checked before the camera is
started. Fractions and cells are resolved against the frame that the camera really delivers. A request can list several
`SnapOutput` values (up to 16, each with its own path and options) that are all made from one frame, and the camera
`"all"` composes every camera into one labeled picture (`ImageMontage`). The result names, for each file, the size of
the picture, the size of the full frame, and the region of the frame that the picture shows (`null` for a composed
picture), and in `Frames` the frame or frames used (the camera, its `Sequence`, and when it arrived).
`DaemonClient.Snap` takes the same request and the daemon gives the same result. `CameraFrame.Save(path, options)` saves
a frame of an open camera the same way, and `CameraEnumerator.Find` selects a camera with the rules of `cameras`.

### Several Cameras at Once

Open each camera with the same opener; the sessions are independent, and closing one leaves the others streaming:

```csharp
var opener = new CameraOpener();
using var desk = opener.Open("Desk Camera");
using var door = opener.Open("1");

var deskFrame = desk.Snapshot();
var doorFrame = door.Snapshot();
```

A physical camera that Windows reports through several backends can only be opened once at a time. The list shows it
once, so opening it by index or name never opens it through two backends.

### Choosing the Format, the Warm-Up, and the Timeouts

Every option is optional. The size and the frame rate are preferences: the camera is opened with the format that comes
closest, and `session.Format` tells which format was chosen.

```csharp
var options = new CameraOpenOptions
{
    Width = 1280,                                   // requested frame size (nearest size wins)
    Height = 720,
    FramesPerSecond = 30,                           // requested frame rate (not below, then closest)
    WarmUp = TimeSpan.FromMilliseconds(1500),       // default 1000 ms; zero disables it
    FirstFrameTimeout = TimeSpan.FromSeconds(10),   // default 5 s: wait for the first frame after the warm-up
    StaleFrameTimeout = TimeSpan.FromSeconds(5)     // default 5 s: a frame this old means the camera stopped
};

using var session = new CameraOpener().Open("0", options);
```

| Option | Default | Meaning |
| --- | --- | --- |
| `Width`, `Height` | none | Requested frame size in pixels. An unspecified dimension counts as a match |
| `FramesPerSecond` | none | Requested frame rate |
| `WarmUp` | 1000 ms | Frames that arrive during this time after streaming starts are discarded |
| `FirstFrameTimeout` | 5 s | How long the first snapshot waits for a frame after the warm-up |
| `StaleFrameTimeout` | 5 s | Age of the newest frame at which the camera counts as disconnected |

Without a request, the library chooses the highest resolution that offers at least 15 frames per second (a camera that
reports no rate counts as fast enough), then the highest frame rate, and JPEG when the camera offers it (it needs the
least USB bandwidth). There is no upper limit on the size, so a 4K camera opens at 4K; when no format reaches 15 frames
per second, the fastest format wins. The format is decided when the camera is opened, so open several high-resolution
cameras on one USB hub with a smaller `Width` and `Height` if they fail to open together. A high-resolution capture also
makes every snapshot decode more pixels (see *Cost* in the Imaging namespace), so a smaller `Width` and `Height` make
overviews faster at the cost of the detail that a later zoom can show. The warm-up
exists because most webcams deliver dark or unfocused frames for a moment after they start while exposure and white
balance settle; frames inside the warm-up are never served. Durations must not be negative or longer than one hour.

### Using the Library from Many Threads

`CameraOpener`, `CameraSession`, and `CameraFrame` are safe to use from many threads: any number of threads may call
`Snapshot` at the same time, even while frames arrive, and `Dispose` may be called from any thread. A `CameraImage` is
not thread-safe, so give each thread its own image. A background service typically opens its cameras at start,
checks `session.IsReady` to know when the first frame can be read without waiting, and disposes the sessions at stop.

### Errors

Failures are reported with exceptions of one family, `CameraException`, and the standard argument exceptions for
mistakes of the caller. Every message names the camera or the selector and says what to do next.

- `CameraNotFoundException`: no camera matches the index, identifier, or name. Read the message: it lists the
  available cameras (`Selector` and `Available` carry the same information).
- `CameraOpenException`: the camera cannot be opened or started, or offers no usable format. Check that no other
  application holds the camera and that you may use it; the inner exception has the details.
- `CameraTimeoutException`: the camera delivered no frame in time. Try a smaller format or a longer
  `FirstFrameTimeout`, and check that the camera is not covered.
- `CameraDisconnectedException`: the camera reported a failure, or stopped delivering frames. Dispose the session and
  open the camera again.
- `ObjectDisposedException`: the session was disposed. Open the camera again.
- `ArgumentException` and `ArgumentOutOfRangeException`: an option, an index, a region, a cell, a scale, a grid, or a
  file name is invalid.
  Correct the argument.
- `InvalidDataException`: a frame is damaged and cannot be decoded. Take another snapshot.

### Notes and Troubleshooting

- **The first snapshot is slow.** It waits for the warm-up. Open the session early, or set `WarmUp` shorter if the
  camera settles quickly.
- **The picture is dark.** Lengthen the warm-up; some cameras need two seconds.
- **A camera cannot be opened.** Another application (a video call, the camera app) may hold it. Close that
  application and try again. On Linux the account must be allowed to use `/dev/video*`, normally through the
  `video` group.
- **The `VideoForWindows` entry (usually named `Default`) cannot be opened.** Opening it fails after about 15 seconds
  with an open exception that says the backend did not open the device. This legacy backend needs a message pump that
  a console tool does not have and is often unsupported, so the camera list does not contain it; only
  `EnumerateBackends()` and `agentvision cameras --all-backends` show it.
- **Every snapshot shows a placeholder image.** If every snapshot shows a placeholder image (for example a dark blue
  screen with a crossed camera icon), check the camera's privacy shutter/switch and the OS camera privacy settings.
  Some laptop cameras deliver real frames only during the first moments and then stream a "camera off" picture; that is
  the behavior of the device or driver, not of AgentVision. The picture is not dark, so `MeanBrightness` does not
  flag it.
- **The picture is very dark.** `SavedImageInfo.MeanBrightness` (also `RenderedImage.MeanBrightness`) is the mean
  brightness from 0 to 1; `CameraImage.IsDark(value)` is true below 8% of
  full scale. A dark room, a closed privacy shutter, or a covered lens is the usual cause. The picture is saved as
  usual; the tool prints a warning (in the `warnings` of the JSON object with `--json`) and keeps exit code 0, and a
  library caller decides for itself.
- **Frames from a camera do not decode.** Many motion JPEG cameras omit the Huffman tables from their frames; the
  library inserts the standard tables, so those frames decode normally. A frame that is truly damaged raises an
  `InvalidDataException`.
- **Dispose every session.** An undisposed session keeps its camera, and its light, on until the process ends.
- **Hardware tests.** `pwsh ./build.ps1 -All -Hardware` also runs smoke tests against the cameras of the machine. A
  camera can be open in one program at a time, so the tests of the two target frameworks queue on a lock file in the
  temporary folder and run one after another, and nothing else (an `agentvision` process or another application) may
  use the cameras meanwhile.

## Display Help

Display usage information. It starts with a quick start of the common workflow, so that one run of the command is enough
to take the first pictures: list the cameras, start the daemon, take a small overview picture with the grid, take a
detail picture of some cells, and stop the daemon (plus the one-line `snap` that needs no daemon). It notes that the
first `snap` of a camera opens it, which takes several seconds, and that `agentvision open --camera <n>` after `start`
pre-warms it. The commands, the
options, and one-line pointers to the help topics follow, in about one screen:

```bash
agentvision --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. The `getting-started` topic is self-contained: it holds the whole basic
workflow, the sizes that `snap` returns, how agents share a machine, and the quoting of comma lists. List the topics,
then print one with its examples:

```bash
agentvision help
agentvision help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument.

## Self-Validation

Self-validation produces a report demonstrating that AgentVision is functioning
correctly. This is useful in regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
agentvision --validate
```

To save validation results to a file:

```bash
agentvision --validate --results results.trx
```

The `--result` option is an accepted alias for `--results`.

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format,
or `.xml` for JUnit format. The folder of the results file is created when it does not exist.

### Heading Depth

Use `--depth <#>` to control the heading level of the validation output (default: `1`).
This is useful when embedding the validation report into a larger markdown document:

```bash
# Embed validation at heading level 2
agentvision --validate --depth 2
```

### Validation Report

The validation report contains the tool version, machine name, operating system version,
.NET runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting AgentVision Tool

| Information         | Value                                              |
| :------------------ | :------------------------------------------------- |
| Tool Version        | 1.0.0                                              |
| Machine Name        | BUILD-SERVER                                       |
| OS Version          | Ubuntu 22.04.3 LTS                                 |
| DotNet Runtime      | .NET 10.0.0                                        |
| Time Stamp          | 2024-01-15 10:30:00 UTC                            |

✓ AgentVisionTool_VersionDisplay - Passed
✓ AgentVisionTool_HelpDisplay - Passed
✓ AgentVisionTool_CamerasList - Passed

Total Tests: 3
Passed: 3
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`AgentVisionTool_VersionDisplay`** - `--version` outputs a valid version string.
- **`AgentVisionTool_HelpDisplay`** - `--help` outputs usage and options information.
- **`AgentVisionTool_CamerasList`** - `cameras` exits with code 0 and reports the cameras or that none were
  found. The test passes on a machine without a camera: it proves that the command works, not that a camera is
  present.

## Silent Mode

Suppress console output:

```bash
agentvision --silent
```

## Logging

Write output to a log file:

```bash
agentvision --log output.log
```

The folder of the log file is created when it does not exist, for example with
`--log artifacts/logs/agentvision.log`.

## JSON Output

`--json` makes `cameras`, `snap`, `start`, `stop`, `status`, `open`, and `close` write exactly **one JSON object on one
line of standard output**, with camel-case names, no banner, and nothing on standard error. The exit code is the same as
in text mode: 0 for success and 1 for an error. A program reads one stream and tests one exit code.

Every object has `ok`, `command`, and `warnings` (an array of `{kind, message, output?}`; kinds are `darkPicture` and
`captureFormatConflict`). **Errors are objects on standard output too**: `{"ok":false,"command":"snap","error":{"kind":
"cameraNotFound","message":"..."},"warnings":[]}`, and so is a mistake in the arguments when `--json` is among them. The
`kind` is stable: `invalidArguments`, `cameraNotFound`, `cameraOpen`, `cameraDisconnected`, `cameraTimeout`,
`noCameraOpen`, `daemonNotRunning`, `protocolVersion`, `daemon`, `io`, `image`, or `internal`.

Members besides `ok`, `command`, and `warnings`:

- `cameras`: `allBackends`; `cameras[]` of `{index, name, description, id, backend, formats[], backends[]}`, each
  backend `{backend, id, description, preferred, formatCount}` (plus `formats[]` under `--all-backends`); `unusable[]`
  (the entries that cannot be opened, listed only under `--all-backends`, each with `formatCount` and `formats[]`).
- `snap`: `cameras[]` of `{index, name, id, backend, format, openedNow, frame:{width, height, sequence, capturedAt}}`
  (one per camera used); `outputs[]` in `--output` order of `{path, fullPath, width, height, region, composite,
  meanBrightness, dark}`.
- `status`: `running`, `instance`, `processId`, `protocol`, `startedAt`, and `cameras[]` (a camera plus `openedAt`,
  `framesReceived`, `lastFrameAgeSeconds`, `state`).
- `open`: `camera`, `alreadyOpen`. `close`: `daemonRunning`, `closed[]`.
- `start`: `started`, `instance`, `processId`, `protocol`, `startedAt`. `stop`: `wasRunning`, `instance`.

The `region` of an output is `{x, y, width, height}` in pixels of the full frame (`null` for a picture of all cameras,
which has `composite` true), and `meanBrightness` is 0 to 1, with `dark` true below 8%. Because all outputs of one
camera come from one frame, `cameras[0].frame.sequence` names that frame once for all of them.
`agentvision help json-output` shows the same schema. `--silent` hides the object too, and `--log` records it.

## Error Handling

Unrecognized arguments, a command that is given twice, two different commands together, an option without a command
that accepts it, a `snap` command without `--camera` or `--output`, a picture option before the first `--output`, a
camera or capture option that is given twice, a region or grid with `--camera all`, an `open` command without
`--camera`, a `close` command without exactly one of `--camera` and `--all`, and a missing or invalid option value cause
the tool to print an error message to standard error and exit with a non-zero exit code (with `--json` the message is
an error object on standard output). For example:

```text
Error: Unsupported argument '--unknown'
```

This behavior enables automated scripts and CI/CD pipelines to detect and surface
misconfiguration failures automatically. Argument errors are found before `--silent` and `--log`
take effect, so they are always printed and never logged. Errors found later, such as a results
file that cannot be written or a camera that is not found, follow `--silent` and `--log`: they are hidden from the
console by `--silent`, written to the log file by `--log`, and still give exit code 1.

# Command-Line Options

The following commands and command-line options are supported:

| Command | Description |
| --- | --- |
| `start` | Start the background daemon that keeps cameras open |
| `stop` | Stop the daemon and close its cameras |
| `status` | Show the daemon and the cameras it holds open |
| `open` | Open a camera in the daemon ahead of time |
| `close` | Close one camera or every camera in the daemon |
| `snap` | Save one picture of a camera to a file, through the daemon when one runs |
| `cameras` | List the available cameras and the formats they support |
| `help [topic]` | Display the built-in help topics |

| Option | Description |
| --- | --- |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |
| `--log <file>` | Write output to log file |

The options of the `snap`, `open`, and `close` commands are an error without a command that accepts them:

| Option | Commands | Description |
| --- | --- | --- |
| `--camera <camera>` | `snap`, `open`, `close` | Required by `snap`, `open`. Index, name, or `Id`; `snap`: `all` |
| `--all-backends` | `cameras` | List every backend entry, not one entry for each physical camera |
| `--formats` | `cameras` | List every format of each camera, not the compact summary |
| `--all` | `close` | Close every open camera, instead of `--camera` |
| `--json` | every command | Write one JSON object instead of text; see *JSON Output* |
| `--output <file>` | `snap` | Required, repeatable. A picture file (`.png`, `.jpg`, `.jpeg`, `.bmp`) |
| `--crop <x,y,w,h>` | `snap` | Keep only this region, in pixels of the full frame |
| `--region <x,y,w,h>` | `snap` | Keep only this region, as fractions of the frame from 0 to 1 |
| `--cell <c>`, `--cell <c>:<c>` | `snap` | Keep one grid cell such as `C3`, or a block of cells such as `C3:D4` |
| `--max-size <px>` | `snap` | Shrink so that the longer side is at most this many pixels (1 to 8192) |
| `--scale <factor>` | `snap` | Shrink both sides by this factor, above 0 and at most 1 |
| `--grid` | `snap` | Draw the labeled grid over the picture |
| `--grid-size <cols>x<rows>` | `snap` | The grid size (default `8x6`, up to 26 by 26); needs `--grid` or `--cell` |
| `--capture-width <px>`, `--capture-height <px>` | `snap`, `open` | Capture at this size (default: the highest) |
| `--fps <n>` | `snap`, `open` | Prefer this capture frame rate |
| `--warmup <ms>` | `snap`, `open` | Discard the frames of the first milliseconds, 0 to 60000 (default: 1000) |

The environment variable `AGENTVISION_INSTANCE` selects a separate daemon for every command that uses one; see
*Running Several Daemons (AGENTVISION_INSTANCE)*.

# Examples

## Example 1: Basic Usage

```bash
agentvision
```

## Example 2: List the Cameras

```bash
agentvision cameras
```

## Example 3: Self-Validation with Results

```bash
agentvision --validate --results validation-results.trx
```

## Example 4: Silent Mode with Logging

```bash
agentvision --silent --log tool-output.log
```

## Example 5: Save a Picture

```bash
agentvision snap --camera 0 --output frame.png
```

## Example 6: Glance, Then Focus

```bash
agentvision snap --camera 1 --output glance.png --max-size 640 --grid
agentvision snap --camera 1 --output focus.png --cell C3:D4 --max-size 800
```

## Example 7: Take Many Pictures Quickly with the Daemon

```bash
agentvision start
agentvision snap --camera 1 --output first.png
agentvision snap --camera 1 --output second.png
agentvision stop
```

## References

N/A
