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
`{{tool}} snap` saves one picture of a camera to a file. Without the daemon it
opens the camera, waits for it to warm up, saves the picture, and closes the
camera again:

```shell
{{tool}} cameras
{{tool}} snap --camera 0 --output frame.png
```

On success it prints one line for each output file and exits 0:

```text
Saved frame.png (1280x720) from Integrated Webcam; frame 1280x720, region 0,0,1280,720; camera opened for this snap
```

That is the picture size, the frame size, the part of the frame shown, and, only
when this snap had to open the camera (which is slow), "camera opened for this
snap". Warnings follow the result lines.

## Options

- --camera CAMERA: Required. The index that cameras lists, the `Id`, or the
  name of the camera.
- --output FILE: Required and repeatable. The file to write; picture options
  after it apply to it.
- --crop X,Y,W,H: Keep only this region, in pixels: left edge, top edge,
  width, and height.
- --capture-width PX: Capture at this width; default: the highest resolution.
- --capture-height PX: Capture at this height.
- --fps N: Prefer this capture frame rate, in frames per second.
- --warmup MS: Discard the frames of the first milliseconds, 0 to 60000. The
  default is 1000.

(regions as fractions, grid cells, scaling, a grid, several pictures, and all
cameras: [[snap-output]])

## Picture size

`--output` is always required. With no region, scale, or grid option, the
picture is the whole capture frame; --crop, --region, and --cell without
--max-size or --scale return full-resolution pixels (sizes: [[snap-output]]).

## Camera

A number is the position in the list that cameras prints; it can change when
cameras are attached or removed, so a script should use the name or an entry's
`Id`. A camera is listed once, so a name picks that camera and opens it through
its preferred backend; a name that two cameras share is an error. The `Id` of
one backend entry selects exactly that backend (more in [[cameras]]).

## Output file and crop

The extension chooses the format: .png, .jpg or .jpeg, and .bmp. Any other
extension is an error, found before the camera is touched ([[#bad-extension]]).

--crop takes four whole numbers separated by commas. Put the value in quotes,
because PowerShell splits an unquoted comma list into separate arguments. The
region must lie inside the picture. This keeps a 400 by 300 pixel region
([[#crop]]):

```shell
{{tool}} snap --camera 0 --output region.jpg --crop "100,50,400,300"
```

## With the daemon

When the background daemon runs (more in [[daemon]]), snap asks it for the
picture instead of opening the camera, so the picture is nearly instant once
the camera is open. The first snap of a camera opens it, and it stays open. The
daemon writes the file, to your current folder when the path is relative. The
capture options and --warmup apply only when the daemon opens the camera; a
camera that is already open keeps its format, and the snap prints a warning
(exit code 0). To change the format, close the camera, then open it with the
capture options (more in [[close]] and [[open]]). A daemon that does not answer
is an error, not a reason to open the camera yourself.

## Capture format and warm-up

--capture-width, --capture-height, and --fps are preferences: the tool opens the
closest format of the camera ([[#format]]). Without them the camera opens at its
highest resolution that offers 15 frames per second or more. Cameras on one USB
hub may not open together; a smaller format such as
`--capture-width 1280 --capture-height 720` fixes it.

Most cameras deliver dark frames while exposure and white balance settle, so
the first second (the default) is discarded. Raise --warmup for a slow camera
([[#warmup]]), or use 0 to take the first frame.

## Errors

A problem prints `Error: ...` on the error channel, exits 1, and the camera is
closed. This covers a missing or unknown camera ([[#missing-camera]] and
[[#unknown-camera]]), a camera that is in use or cannot be opened, a camera that
delivers no frame within 5 seconds after the warm-up, a folder that cannot be
created, and a region outside the picture. --silent hides the message and --log
also writes it to a file (other options: [[command-line]]; what to check when no
camera is listed and for dark pictures: [[cameras]]).
