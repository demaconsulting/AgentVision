---
title: JSON output
summary: One JSON object per command with --json; the fields, errors, and warnings.
aliases:
  - json
  - schema
tags:
  - reference
order: 5
see-also:
  - snap
  - cameras
  - status
  - command-line
examples:
  - name: cameras-json
    kind: snippet
    language: shell
    save-as: cameras-json.sh
    description: List the cameras as one JSON object. Needs a camera to list one.
    content: '{{tool}} cameras --json'
  - name: snap-json
    kind: snippet
    language: shell
    save-as: snap-json.sh
    description: Two views of one frame, reported as one JSON object. Needs a camera.
    content: '{{tool}} snap --camera 1 --json --output overview.png --max-size 640 --grid --output detail.png --cell C3:D4'
  - name: status-json
    kind: command
    language: shell
    description: Ask the daemon for its state as JSON. Exits 0, also when no daemon runs.
    content: '{{tool}} status --json'
    expect: '"ok":true'
  - name: error-json
    kind: command
    language: shell
    description: A mistake in the arguments is a JSON error on stdout, and the exit code stays 1.
    content: '{{tool}} snap --json --camera 0'
    exit: 1
    expect: '"kind":"invalidArguments"'
---
`--json` makes `cameras`, `snap`, `start`, `stop`, `status`, `open`, and `close` write exactly **one JSON object on one
line of stdout** instead of text: camel-case names, no banner, nothing on stderr. The exit code is the same as in
text mode (0 for success, 1 for an error), so a program can read the object and still test the exit code.

**Every object** has `ok` (true or false), `command` (the command word, or null), and `warnings` (an array of
`{kind, message, output?}`: `darkPicture` for a very dark picture, `captureFormatConflict` for capture options that
a camera that was already open ignored). A **failure** is `{"ok":false,"command":...,"error":{"kind":...,
"message":...},"warnings":[...]}` on **stdout**. Its `kind` is stable: `invalidArguments`, `cameraNotFound`,
`cameraOpen`, `cameraDisconnected`, `cameraTimeout`, `noCameraOpen`, `daemonNotRunning`, `protocolVersion`,
`daemon`, `io`, `image`, or `internal`. Errors in the arguments are reported the same way when `--json` is among
them ([[#error-json]]).

Shared objects: a **format** is `{width, height, pixelFormat, framesPerSecond}`; a **camera** is
`{index, name, id, backend, format}`.

Members besides `ok`, `command`, and `warnings`:

- `cameras`: `allBackends`; `cameras[]` of `{index, name, description, id, backend, formats[], backends[]}`, each
  backend `{backend, id, description, preferred, formatCount}` (plus `formats[]` with `--all-backends`); `unusable[]`
  of `{backend, id, name, description, formatCount, formats[], reason}`, filled only with `--all-backends`. The
  listing always carries every format, so `--formats` (which only widens the text listing) changes nothing here.
- `snap`: `cameras[]` of `{index, name, id, backend, format, openedNow, frame:{width, height, sequence,
  capturedAt}}` (every camera for `--camera all`); `outputs[]` in `--output` order of `{path, fullPath, width, height,
  region, composite, meanBrightness, dark}`, where `region` is `{x, y, width, height}` in full-frame pixels (null for a
  composite) and `meanBrightness` is 0 to 1.
- `status`: `running`, `instance`, `processId`, `protocol`, `startedAt` (null when no daemon runs), and `cameras[]`
  of a camera plus `openedAt`, `framesReceived`, `lastFrameAgeSeconds`, `state`.
- `open`: `camera`, `alreadyOpen`. `close`: `daemonRunning`, `closed[]` of cameras.
- `start`: `started` (false: a daemon already ran), `instance`, `processId`, `protocol`, `startedAt`.
  `stop`: `wasRunning`, `instance`.

All files of one `snap` come from one frame: `cameras[0].frame.sequence` names it once for every output. A camera's
`index` is null when it is not in the list. `--silent` hides the object too; `--log` records it.
