---
title: The background daemon
summary: Keep cameras open for instant pictures, and share a machine.
aliases:
  - background
  - hot
  - fast
  - instance
  - sharing
tags:
  - tutorial
order: 5
see-also:
  - getting-started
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
      export AGENTVISION_INSTANCE=agent1
      {{tool}} start
  - name: instance-powershell
    kind: snippet
    language: powershell
    save-as: daemon-instance.ps1
    description: Run an independent daemon under its own name (PowerShell).
    content: |
      $env:AGENTVISION_INSTANCE = 'agent1'
      {{tool}} start
  - name: not-running
    kind: command
    language: shell
    description: Ask for the daemon. Exits 0, also when none runs.
    content: '{{tool}} status'
    expect: 'daemon'
---
The daemon is a background process that keeps cameras open ("hot"). Opening a
camera takes several seconds, so snap is slow when it opens the camera each
time; with the daemon, a picture is only a read of the newest frame, which is
almost instant. This is the whole life of a daemon ([[#workflow]]):

```shell
{{tool}} start
{{tool}} snap --camera 1 --output first.png
{{tool}} snap --camera 1 --output second.png
{{tool}} status
{{tool}} stop
```

## Commands

- start: Start the daemon and return when it answers (more in [[start]]).
- stop: End the daemon and close its cameras (more in [[stop]]).
- status: Show the daemon, its instance, and the cameras it holds (more in
  [[status]]).
- open, close: Open or close one camera in it (more in [[open]] and
  [[close]]).

The daemon is optional: without it, snap opens the camera, takes the picture,
and closes it again (more in [[snap]]).

## Sharing a machine

There is one daemon per user. Agents that share a machine, and run as the same
user, would share that daemon and its cameras, so each agent sets the
environment variable AGENTVISION_INSTANCE to its own name of letters, digits,
`-`, and `_` (up to 32 characters) before start. Every command of that agent needs
the same value to find its daemon. In bash ([[#instance]]):

```bash
export AGENTVISION_INSTANCE=agent1
```

In PowerShell ([[#instance-powershell]]):

```powershell
$env:AGENTVISION_INSTANCE = 'agent1'
```

`{{tool}} status` prints the instance name in use, default when the variable is
not set, whether or not a daemon runs, so an agent can check which daemon it
talks to. Instances are independent: each has its own cameras, and each needs
its own stop. The daemon is reached through a pipe that only your own account
can use, and it runs with your rights. It writes the files you name, so treat it
like the tool itself.

## How snap uses it

When a daemon runs, snap asks it for the picture. The first snap of a camera
opens it, and the camera then stays open. The picture file is written by the
daemon, so the tool turns a relative --output into an absolute path first. If
the daemon does not answer, snap fails with a message. It does not fall back to
opening the camera, because that would fight the daemon for it.

## Capture format

The capture options (--capture-width, --capture-height, --fps) and --warmup
apply only when the daemon opens the camera: the capture format is decided when
a camera is opened. A camera that is already open keeps its format, and a snap
that asks for another one still completes but prints a warning that names the
open format. To change it, close the camera and open it again with the capture
options:

```shell
{{tool}} close --camera CAMERA
{{tool}} open --camera CAMERA --capture-width 1280 --capture-height 720
```

A camera opens at its highest resolution that offers 15 frames per second or
more, so several high-resolution cameras on one USB hub may not open together;
open those with a smaller capture format.

## Lifetime

There is no idle time-out: the daemon runs until `{{tool}} stop`, until you sign
out, or until the machine restarts. A running daemon locks the program files of
the tool, so stop it before you update the tool. After a crash, start works
again at once, because the stale endpoint is detected. A daemon of another tool
version is reported with the advice to run stop and then start. The daemon logs
problems to daemon.log in the AgentVision folder of your local application data
folder. `{{tool}} status` is safe at any time: it tells you whether a daemon
runs and exits 0 either way ([[#not-running]]).

## Camera quirks

Some integrated webcams send real frames for about the first second and then a
"camera off" placeholder picture, when the camera is turned off by a privacy
switch or a setting of the operating system. Every picture then shows the
placeholder, with or without the daemon; turn the camera on. A very dark
picture, from a dark room or a covered lens, is saved with a warning (more in
[[cameras]]). On Windows, the VideoForWindows entry of a camera (usually named
Default) cannot be opened and is not listed. The daemon keeps one hot camera for
each physical camera, so a number, a name, and the `Id` of any entry of it reach
the same open camera.
