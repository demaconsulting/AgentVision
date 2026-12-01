---
title: Opening a camera in the daemon
summary: Open a camera in the daemon ahead of time so that the first snap is instant.
aliases:
  - warm
  - preload
tags:
  - tutorial
order: 9
see-also:
  - daemon
  - close
  - snap
examples:
  - name: open
    kind: snippet
    language: shell
    save-as: open.sh
    description: Open camera 1 in the running daemon. Needs a camera.
    content: '{{tool}} open --camera 1'
  - name: open-format
    kind: snippet
    language: shell
    save-as: open-format.sh
    description: Open it at 1280 by 720 and 30 frames per second instead of the highest resolution. Needs a camera.
    content: '{{tool}} open --camera 1 --capture-width 1280 --capture-height 720 --fps 30'
  - name: no-daemon
    kind: command
    language: shell
    description: Opening needs a running daemon. Exits 1.
    content: '{{tool}} open --camera 0'
    exit: 1
    expect: 'not running'
  - name: missing-camera
    kind: command
    language: shell
    description: The command needs the camera to open. Exits 1.
    content: '{{tool}} open'
    exit: 1
    expect: 'requires --camera'
---
`{{tool}} open` opens a camera in the running daemon and waits for its
first frame, so the next `snap` of that camera is instant. The command that
[[#open]] prints opens camera 1. On success it prints
`Opened camera 1: <name> (1280x720 JPEG 30 fps)` and exits 0.

You do not have to open a camera: the first `snap` of a camera opens it (several
seconds), and the camera stays open. Use `open` right after `start` to pay the
start-up time at a moment you choose, for example while you set up the scene.

| Option | Meaning |
| --- | --- |
| `--camera <camera>` | Required. The camera: its index, `Id`, or name. |
| `--capture-width <px>`, `--capture-height <px>` | Capture at this size; default: the highest. |
| `--fps <n>` | Prefer this capture frame rate. |
| `--warmup <ms>` | Discard the frames of the first milliseconds. |

**Capture format.** Opening a camera decides its capture format for as long as
it stays open. Without capture options the camera opens at its highest
resolution that offers 15 frames per second or more. That can be a lot of data:
several high-resolution cameras on one USB hub may not open together. If a
camera fails to open, the error says so; open it with a smaller format, as
the command that [[#open-format]] prints, for example
`--capture-width 1280 --capture-height 720`. A smaller format also makes every
snap faster, at the cost of the detail that a `--cell` or `--region` zoom can
show; see [[snap-output]].

**Already open.** Opening a camera that is open again is not an error. The
command says `Already open: ...` and shows the format in use. The capture
options and `--warmup` apply only when a camera is opened, so close it with
[[close]] and open it again to change them. A `snap` that names other capture
options than the open format only warns about this.

**Errors.** The daemon must run; the command does not start it. Without
a daemon the command exits 1, as [[#no-daemon]] shows, and the message
tells you to run [[start]]. An unknown camera, a camera that cannot be
opened, or one that delivers no frame is an error with exit 1, and the
daemon keeps running; the command that [[#missing-camera]] prints shows
the error for a missing `--camera`. See [[daemon]] for the camera
quirks.
