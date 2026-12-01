---
title: Listing cameras
summary: List the cameras of this machine and the video formats each one supports.
aliases:
  - webcam
  - webcams
  - devices
tags:
  - tutorial
order: 3
see-also:
  - getting-started
  - command-line
  - snap
  - daemon
examples:
  - name: list
    kind: command
    language: shell
    description: List the cameras and their formats. Exits 0, also when there is no camera.
    content: '{{tool}} cameras'
  - name: all-backends
    kind: command
    language: shell
    description: List every backend entry, also the ones the normal list hides, and the camera each belongs to.
    content: '{{tool}} cameras --all-backends'
  - name: log
    kind: command
    language: shell
    description: Hide the console output and keep the list in a log file.
    content: '{{tool}} --silent --log cameras.log cameras'
  - name: repeated
    kind: command
    language: shell
    description: The command can be given only once. Exits 1.
    content: '{{tool}} cameras cameras'
    exit: 1
    expect: "The 'cameras' command can be given only once"
---
`{{tool}} cameras` lists the video capture devices that this
machine reports; the command that [[#list]] prints is all
there is to it. It only looks at the devices: it does not
start capturing from any of them, so it does not switch a
camera on or disturb a program that is using it.

**Output.** The first line says `Cameras found: <n>`, or
`No cameras found.` when the machine has none. Finding no camera
is a normal answer, not an error, so the exit code is 0 either
way. Each camera is numbered from 0 in the order of the list and
shows:

- `Id`, the stable identifier of the entry used: the backend, a colon,
  and the identity the backend gives the device. Use it, not the number,
  to refer to a camera, because the number can change.
- `Backend`, the part of the operating system that reported the
  camera (the preferred one).
- `Backends`, only when other backends report the camera too: the
  preferred one first.
- `Description`, as the backend reports it.
- `Formats`, one line for each way to capture video: the frame
  size, the pixel format, and the frame rate in frames per
  second. The largest and fastest formats come first. Formats
  that cannot be captured are not listed.

```text
Cameras found: 1

Camera 0: Integrated Webcam
  Id:          MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#...
  Backend:     MediaFoundation
  Backends:    MediaFoundation (preferred), DirectShow
  Description: Integrated Webcam
  Formats (2):
    1920x1080  JPEG  30 fps
    640x480    YUYV  30 fps
```

**One entry per camera.** Windows can report one camera through several backends
(Media Foundation, DirectShow, Video for Windows). The tool lists it once, with its
preferred entry: `MediaFoundation`, then `DirectShow`, then `AVFoundation`, then
`V4L2`. Entries with the same device identity in their `Id` (the device path before
the interface class) are one camera, so two cameras of one model stay two cameras.
An entry without one, such as a V4L2 node, joins a camera of the same name only
when that camera has no entry of the same backend yet. The Video for Windows entry
(usually named `Default`) cannot be opened, so it is never listed.

**All backends.** The command that [[#all-backends]] prints lists every entry that
each backend reports, also the hidden one, and the camera each belongs to. Refer
to an entry by its `Id`, not by a number.

**Which camera?** A number is the index in the list. A name (letter case does not
matter) is the camera of that name, whichever backend reports it; two cameras with
one name are an error that lists their numbers and `Id`s. The `Id` of one entry,
such as the `DirectShow` entry of a camera whose preferred entry is
`MediaFoundation`, selects exactly that backend and never falls back. A number or
name opens the preferred entry and, when that backend fails to open or delivers
no frame, the next one; `open` and `status` show the backend in use. The daemon
keeps one hot camera for each physical camera, so the number, the name, and the
`Id` of any entry all reach the same open camera; the `Id` of another entry than the
open one is an error that says to close it first or to use the number or the name.

**No camera found.** Check these in order:

1. A camera is attached and enabled, and the operating system
   shows it in its own camera or device settings.
2. No other program holds the camera. Close video call and
   recording programs, and list again.
3. On Linux, the device nodes `/dev/video*` exist, and your
   account may read and write them. Add your account to the
   `video` group and sign in again.
4. A virtual machine or container needs the camera passed
   through to it before the tool can see it.

**Troubleshooting pictures.** A camera that is listed can still deliver a
picture that shows nothing useful.

- *Very dark picture.* When the mean brightness of the saved picture is below
  8% of full scale, `snap` saves it, exits 0, and warns on the error channel,
  for example `Warning: The saved picture is very dark (mean brightness 2% of
  full scale). Check the lighting, a privacy shutter, or the lens cover, then
  snap again.` The result line is unchanged, and the warning is the same with
  and without the daemon. Light the room, open the shutter or lens cover, and
  raise `--warmup` for a camera that settles slowly.
- *"Camera off" placeholder.* A privacy shutter or switch, or the camera
  privacy setting of the operating system, can make a camera send a placeholder
  picture (for example a dark blue screen with a crossed camera icon) after the
  first second. It is not dark, so there is no warning, and the tool does not
  try to recognize it. Open the shutter, allow the camera in the privacy
  settings, or use another camera.

The listing follows `--silent` and `--log`; the command that
[[#log]] prints keeps it in a file. Giving the command twice is
an error; the command that [[#repeated]] prints shows the
message. To save a picture of a camera that you found, use the
index or the `Id` with the `snap` command; see [[snap]]. See
[[command-line]] for the other errors.
