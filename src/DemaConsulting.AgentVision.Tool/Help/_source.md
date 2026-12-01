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
{{tool}} snap --camera <n> --output overview.png --max-size 640 --grid
{{tool}} snap --camera <n> --output detail.png --cell C3:D4
{{tool}} stop
```

Without the daemon, `{{tool}} snap --camera <n> --output frame.png` opens the camera itself, which takes a few
seconds. Start with `{{tool}} help getting-started`, which holds the whole workflow. Other topics:
`snap-output` (regions, cells, scale, grid, and the size you get), `daemon` (sharing a machine with
`AGENTVISION_INSTANCE`), `command-line` (every option), and `snap`, `cameras`, `start`, `stop`, `status`, `open`,
`close`, and `self-validation`. The `help` command must be the first argument.
