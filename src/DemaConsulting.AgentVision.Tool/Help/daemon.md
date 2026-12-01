---
title: The background daemon
summary: Keep cameras open in a background process so that every picture is instant.
aliases:
  - background
  - hot
  - fast
  - instance
tags:
  - tutorial
order: 5
see-also:
  - start
  - stop
  - status
  - open
  - close
  - snap
examples:
  - name: workflow
    kind: snippet
    language: shell
    save-as: daemon-workflow.sh
    description: Start the daemon, take pictures quickly, and stop it. Needs a camera.
    content: |
      {{tool}} start
      {{tool}} snap --camera 1 --output first.png
      {{tool}} snap --camera 1 --output second.png
      {{tool}} status
      {{tool}} stop
  - name: instance
    kind: snippet
    language: shell
    save-as: daemon-instance.sh
    description: Run an independent daemon under its own name (bash).
    content: |
      export AGENTVISION_INSTANCE=lab
      {{tool}} start
  - name: not-running
    kind: command
    language: shell
    description: Ask for the daemon. Exits 0, also when none runs.
    content: '{{tool}} status'
    expect: 'daemon'
---
Opening a camera takes several seconds, so `{{tool}} snap` is slow when
it opens the camera each time. The daemon is a background process that
keeps cameras open ("hot"). A picture then is only a read of the newest
frame, which is almost instant. The commands that [[#workflow]] prints
are the whole life of a daemon.

**Commands.** [[start]] starts the daemon and returns when it
answers. [[stop]] ends it and closes its cameras. [[status]] shows it and
the cameras it holds. [[open]] and [[close]] open and close one camera in
it. The daemon is optional: without it, [[snap]] opens the camera,
takes the picture, and closes it again, as before.

**How snap uses it.** When a daemon runs, `{{tool}} snap` asks it for the
picture. The first snap of a camera opens it, and the camera then stays
open. The picture file is written by the daemon, so the tool turns a
relative `--output` into an absolute path first. The capture options
(`--capture-width`, `--capture-height`, `--fps`) and `--warmup` apply only
when the daemon opens the camera: the capture format is decided when a camera
is opened. A camera that is already open keeps its format, and a `snap` that
asks for another one still completes but prints a warning that names the open
format. Run `{{tool}} close --camera <camera>` and then `{{tool}} open` with
the capture options to change it. A camera opens at its highest resolution
that offers 15 frames per second or more, so several high-resolution cameras
on one USB hub may not open together; open those with a smaller capture
format. If the daemon does not answer, `snap` fails with a message.
It does not fall back to opening the camera, because that would fight
the daemon for it.

**One daemon per user.** The daemon is reached through a pipe that only
your own account can use, and it runs with your rights. It writes the
files you name, so treat it like the tool itself. Set the environment
variable `AGENTVISION_INSTANCE` to a name of letters, digits, `-`, and
`_` to run a separate daemon, as the snippet from [[#instance]] shows.
All commands need the same value to find it.

**Lifetime.** There is no idle time-out: the daemon runs until
`{{tool}} stop`, until you sign out, or until the machine restarts. A
running daemon locks the program files of the tool, so stop it before
you update the tool. After a crash, `start` works again at once, because
the stale endpoint is detected. A daemon of another tool version is
reported with the advice to run `stop` and then `start`. The daemon logs
problems to `daemon.log` in the `AgentVision` folder of your local
application data folder.

**Camera quirks.** Some integrated webcams send real frames for about
the first second and then a "camera off" placeholder picture, when the
camera is turned off by a privacy switch or a setting of the operating
system. Every picture then shows the placeholder, with or without the
daemon; turn the camera on. On Windows, the `VideoForWindows` entry of a
camera (usually named `Default`) cannot be opened; use the `DirectShow`
or `MediaFoundation` entry. See [[cameras]].

The command that [[#not-running]] prints is safe at any time. It tells
you whether a daemon runs and exits 0 either way.
