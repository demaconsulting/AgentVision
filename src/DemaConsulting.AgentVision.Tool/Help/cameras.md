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
machine reports. The command that [[#list]] prints is all
there is to it. The command only looks at the devices. It does not
start capturing from any of them, so it does not switch a
camera on or disturb a program that is using it.

**Output.** The first line says `Cameras found: <n>`, or
`No cameras found.` when the machine has none. Finding no camera
is a normal answer, not an error, so the exit code is 0 either
way. Each camera is numbered from 0 in the order of the list and
shows:

- `Id`, the stable identifier: the backend, a colon, and the
  identity the backend gives the device. Use it, not the number,
  to refer to a camera, because the number can change when
  cameras are attached or removed.
- `Backend`, the part of the operating system that reported the
  camera.
- `Description`, as the backend reports it.
- `Formats`, one line for each way to capture video: the frame
  size, the pixel format, and the frame rate in frames per
  second. The largest and fastest formats come first. Formats
  that cannot be captured are not listed.

```text
Cameras found: 1

Camera 0: Integrated Webcam
  Id:          DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#...
  Backend:     DirectShow
  Description: Integrated Webcam (DirectShow)
  Formats (2):
    1920x1080  JPEG  30 fps
    640x480    YUYV  30 fps
```

**Backends.** Windows can report one physical camera through
several backends: DirectShow, Media Foundation, and Video for
Windows. The same camera may then appear more than once, each
time with its own `Backend` and `Id`. The Video for Windows entry
(usually named `Default`) is a legacy backend that FlashCap, the capture
library of the tool, cannot open; use the DirectShow or Media Foundation
entry of the camera. Some integrated webcams send real frames for about the
first second and then a "camera off" placeholder picture when the camera is
turned off by a privacy switch or setting; see [[snap]].
Linux reports cameras
through V4L2, which lists each video device node.

**Which entry does a name pick?** A number is an index and an `Id` names
exactly one entry. A name that entries of *different* backends share, such as
`Example Webcam` on both `DirectShow` and `MediaFoundation`, is not an
error: it selects the first entry in list order (backends are listed
`DirectShow`, `MediaFoundation`, `V4L2`, then `VideoForWindows`), and opens only
that entry, without trying the others if it fails. Only several entries of the
*same* backend with one name are an error, which asks for the index or the
`Id`. **On Windows, prefer the `DirectShow` entry:** a plain name already picks
it, so the same name means the same entry in every command and every process.
The daemon keeps one hot camera per entry and does not merge entries, so name
a physical camera the same way in `open`, `snap`, and `close`; if one command
uses the name and another the index of the other entry, both entries are
opened, and the second open usually fails because the device is busy. The
`MediaFoundation` entry also opens; pick it by index or `Id` only when you need
a format that it alone lists.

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
  raise `--warmup` for a camera that settles slowly. A `--cell` of a dark part
  of a lit scene can warn too.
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
