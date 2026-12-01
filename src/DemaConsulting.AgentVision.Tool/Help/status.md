---
title: Daemon status
summary: Show whether the daemon runs and which cameras it holds open.
aliases:
  - running
  - ping
tags:
  - reference
order: 8
see-also:
  - daemon
  - start
  - open
examples:
  - name: status
    kind: command
    language: shell
    description: Show the daemon. Exits 0, also when none runs.
    content: '{{tool}} status'
    expect: 'daemon'
---
`{{tool}} status` shows the daemon of your account and every camera that
it holds open, as the command that [[#status]] prints does. It only looks:
it opens and changes nothing. With no daemon it prints
`The AgentVision daemon is not running.` and exits 0, so a script can ask
before it decides to [[start]] one. Both answers name the instance in use,
which is `default` unless the environment variable `AGENTVISION_INSTANCE`
selects another one; see [[daemon]].

```text
AgentVision daemon is running.
  Instance:  default
  Process:   1234
  Protocol:  1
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

**Reading it.** `Instance` is the name that `AGENTVISION_INSTANCE` selects, or `default`; with no daemon the answer is
`The AgentVision daemon is not running.` followed by the same `Instance:` line. `Frames` counts every frame the camera
delivered since it
was opened, and `Last frame` is the age of the newest. A `Last frame` that
keeps growing means that the camera has stopped delivering; close it with
[[close]] and open it again. The number after `Camera` is the index
that `cameras` lists, which you can use with `--camera`.
