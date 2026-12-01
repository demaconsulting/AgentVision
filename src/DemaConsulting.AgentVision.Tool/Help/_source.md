---
name: agentvision
schema: 2
title: AgentVision Tool
summary: Built-in help of the AgentVision tool for low-latency webcam capture.
---
{{tool}} is the command-line tool of AgentVision, which gives AI agents fast access to webcams.

Quick start, glance then focus (`<n>` is the camera number that `cameras` shows):

```text
{{tool}} cameras
{{tool}} start
{{tool}} snap --camera <n> --output overview.png --max-size 640 --grid --output detail.png --cell C3:D4
{{tool}} snap --camera all --output room.png --max-size 1280
{{tool}} stop
```

Without the daemon, `{{tool}} snap --camera <n> --output frame.png` opens the camera itself, which takes a few seconds.
With it, the first snap of a camera opens that camera (also several seconds) and later snaps are instant;
`{{tool}} open --camera <n>` after `start` pre-warms it. `--output` can be repeated (the picture options after each one
apply to it, all from one frame), and `--json` makes a command write one JSON object. Start with
`{{tool}} help getting-started`, which holds the
whole workflow. Other topics: `snap-output` (several pictures, regions, cells, scale, grid, all cameras, and the size
you get), `json-output` (the `--json` schema), `daemon` (sharing a
machine with `AGENTVISION_INSTANCE`), `command-line` (every option), and `cameras` (one entry per camera and its
backends, dark pictures), `snap`, `start`, `stop`, `status`, `open`, `close`, and `self-validation`. The `help` command
must be the first argument.
