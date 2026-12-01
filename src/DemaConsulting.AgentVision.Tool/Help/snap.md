---
title: Saving a picture
summary: Save one picture of a camera to a file, whole or in part.
aliases:
  - capture
  - picture
  - photo
  - screenshot
tags:
  - tutorial
order: 4
see-also:
  - snap-output
  - cameras
  - command-line
  - daemon
examples:
  - name: list-then-snap
    kind: snippet
    language: shell
    save-as: list-then-snap.sh
    description: Find the camera, then save one picture of it. Needs a camera.
    content: |
      {{tool}} cameras
      {{tool}} snap --camera 0 --output frame.png
  - name: crop
    kind: snippet
    language: shell
    save-as: crop.sh
    description: Keep only the region that starts at x=100, y=50 and is 400 by 300 pixels. Needs a camera.
    content: '{{tool}} snap --camera 0 --output region.jpg --crop "100,50,400,300"'
  - name: format
    kind: snippet
    language: shell
    save-as: format.sh
    description: Capture at 1280 by 720 and 30 frames per second instead of the highest resolution. Needs a camera.
    content: '{{tool}} snap --camera "Integrated Webcam" --output hd.png --capture-width 1280 --capture-height 720 --fps 30'
  - name: warmup
    kind: snippet
    language: shell
    save-as: warmup.sh
    description: Let the camera settle for 2 seconds before the picture is taken. Needs a camera.
    content: '{{tool}} snap --camera 0 --output steady.png --warmup 2000'
  - name: missing-camera
    kind: command
    language: shell
    description: The command needs the camera to use. Exits 1.
    content: '{{tool}} snap --output frame.png'
    exit: 1
    expect: 'requires --camera'
  - name: unknown-camera
    kind: command
    language: shell
    description: A camera that does not exist is an error. Exits 1, and no file is written.
    content: '{{tool}} snap --camera 99 --output frame.png'
    exit: 1
    expect: 'not found'
  - name: bad-extension
    kind: command
    language: shell
    description: The extension of the output file chooses the format, and only some are supported. Exits 1.
    content: '{{tool}} snap --camera 0 --output frame.gif'
    exit: 1
    expect: 'not supported'
---
`{{tool}} snap` opens a camera, waits for it to warm up, saves one picture to
a file, and closes the camera again. The commands that [[#list-then-snap]]
prints find a camera with `cameras` and save one picture of it. On success
the tool prints one line, such as
`Saved frame.png (1280x720) from Integrated Webcam; frame 1280x720, region 0,0,1280,720; camera opened for this snap`
(picture size, frame size, the part of the frame shown, and the last part only when this snap had to open the camera,
which is slow), and exits 0. Warnings follow the result lines.

| Option | Meaning |
| --- | --- |
| `--camera <camera>` | Required. The camera: its index as `cameras` lists it, its `Id`, or its name. |
| `--output <file>` | Required, repeatable. The file to write; picture options after it apply to it. |
| `--crop <x,y,w,h>` | Keep only this region: left edge, top edge, width, and height, in pixels. Quote it. |
| `--capture-width <px>` | Capture at this width; default: the highest resolution. |
| `--capture-height <px>` | Capture at this height. |
| `--fps <n>` | Prefer this capture frame rate, in frames per second. |
| `--warmup <ms>` | Discard the frames of the first milliseconds, 0 to 60000. The default is 1000. |

**Camera.** A number is the position in the list that `cameras` prints; it can
change when cameras are attached or removed, so a script should use the name or an
entry's `Id`. A camera is listed once, whichever backends report it, so
a name picks that camera and opens it through its preferred backend. A name that two
cameras share is an error; use the index or the `Id`. The `Id` of one backend
entry selects exactly that backend; see [[cameras]].

**Output file.** The extension chooses the format: `.png`, `.jpg` or `.jpeg`,
and `.bmp`. Any other extension is an error that the command that
[[#bad-extension]] prints shows; it is found before the camera is touched.

**Crop.** `--crop` takes four whole numbers separated by commas. Put the value in quotes, as in
`--crop "100,50,400,300"`, because PowerShell splits an unquoted comma list into separate arguments. The region
must lie inside the picture; the command that [[#crop]] prints keeps a 400 by
300 pixel region. For parts given as fractions or grid cells, scaled pictures,
and a labeled grid (`--region`, `--cell`, `--max-size`, `--scale`, `--grid`),
see [[snap-output]].

**Picture size.** `--output` is always required. With no region, scale, or
grid option, the picture is the whole capture frame, such as 3840x2160 on a
4K camera; `--crop`, `--region`, and `--cell`
without `--max-size` or `--scale` return full-resolution pixels. See
[[snap-output]] for the cell sizes.

**With the daemon.** When the background daemon runs (see [[daemon]]), `snap`
asks it for the picture instead of opening the camera, so the picture is
nearly instant once the camera is open. The first `snap` of a camera opens it,
and it stays open. The daemon writes the file, to your current folder when the
path is relative, and the printed line is the same. The capture options and
`--warmup` apply only when the daemon opens the camera; a camera that is
already open keeps its format and the snap prints a warning (exit code 0):
[[close]] the camera, then [[open]] it with the capture options. A daemon that
does not answer is an error, not a reason to open the camera yourself.

**Capture format.** The capture format is decided when a camera is opened.
`--capture-width`, `--capture-height`, and `--fps` are preferences: the tool
opens the closest format of the camera, as the command that
[[#format]] prints. Without them the camera opens at its highest resolution
that offers 15 frames per second or more. Several high-resolution cameras on
one USB hub may not open together; a smaller format such as
`--capture-width 1280 --capture-height 720` fixes it.

**Warm-up.** Most cameras deliver dark frames while exposure and white balance
settle, so the first second (the default) is discarded.
Raise it as [[#warmup]] shows, or use 0 to take the first frame.

**Errors.** A problem prints `Error: ...` on the error channel and exits 1, and
the camera is closed. This covers a missing or unknown camera
([[#missing-camera]] and
[[#unknown-camera]]), a camera that is in use or
cannot be opened, a camera that delivers no frame within 5 seconds after the
warm-up, a missing folder, and a region outside the picture. `--silent` hides the
message and keeps the exit code, and `--log`
also writes it to a file. See [[command-line]] for the other options, and
[[cameras]] for what to check when no camera is listed and for dark pictures.
