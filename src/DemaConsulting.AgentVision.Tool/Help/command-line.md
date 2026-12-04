---
title: Command-line options
summary: Every option of the tool, and the order in which a run handles them.
aliases:
  - options
  - flags
tags:
  - reference
order: 2
see-also:
  - cameras
  - snap
  - daemon
  - self-validation
examples:
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: cameras
    kind: command
    language: shell
    description: List the cameras. Exits 0, also when there is no camera.
    content: '{{tool}} cameras'
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
---
{{tool}} takes options and at most one command. Options start with -- (or a
single letter after -) and may be given in any order, with the command among
them.
Common runs:

```shell
{{tool}} cameras
{{tool}} snap --camera N --output frame.png
{{tool}} start
{{tool}} --validate
```

## Commands

- cameras: List the cameras ([[cameras]]).
- snap: Save one picture of a camera to a file ([[snap]]).
- start: Start the background daemon ([[start]], [[daemon]]).
- stop: Stop the daemon and close its cameras ([[stop]]).
- status: Show the daemon and its open cameras ([[status]]).
- open: Open a camera in the daemon ([[open]]).
- close: Close one camera or all cameras in the daemon ([[close]]).
- help TOPIC: Print a help topic. It must be the first argument, and an unknown
  topic exits 2.

Give only one command.

## Options

- -v, --version: Print only the version.
- -?, -h, --help: Print the short usage text.
- --silent: Hide console output. Errors still set exit code 1.
- --log FILE: Also write the output to a file. A missing folder is created.
- --json: With any command, write one JSON object instead of text (more in
  [[json-output]]).
- --validate: Run the self-tests (more in [[self-validation]]).
- --results FILE: Write the self-test results as .trx or .xml. --result also
  works.
- --depth N: First heading level of the self-test report, 1 to 6; default 1.

## Command options

These options belong to the commands in parentheses and are an error without
one of them (more in [[snap]], [[snap-output]], [[open]], and [[close]]):

- --camera CAMERA (snap, open, close): The index, name, or `Id` of a camera;
  snap also takes all. Required by snap and open.
- --all (close): Close every open camera, instead of --camera.
- --all-backends, --formats (cameras): List every backend entry, or every format
  of each camera.
- --output FILE (snap): Required and repeatable. The file to write: .png, .jpg,
  .jpeg, or .bmp.
- --crop X,Y,W,H (snap): Keep this region of the picture, in pixels. Quote it:
  `--crop "X,Y,W,H"`.
- --region X,Y,W,H (snap): Keep this region, as fractions of the frame from 0
  to 1. Quote it too.
- --cell CELL, --cell CELL:CELL (snap): Keep one grid cell such as C3, or a
  block such as C3:D4.
- --max-size PX, --scale F (snap): Shrink to a longest side, or by a factor;
  never enlarge.
- --grid, --grid-size CxR (snap): Draw the labeled grid; the grid size also sets
  the cells of --cell, default 8x6.
- --capture-width PX, --capture-height PX (snap, open): Capture at this size;
  default: the highest resolution with 15 frames per second or more.
- --fps N (snap, open): Prefer this capture frame rate.
- --warmup MS (snap, open): Discard the frames of the first milliseconds, 0 to
  60000; default 1000.

close needs exactly one of --camera and --all. The picture options --crop,
--region, --cell, --max-size, --scale, --grid, and --grid-size belong to the
--output before them; the camera and capture options are given once. The capture
format is decided when a camera is opened, so the capture options matter for
open and for a snap that opens the camera; for an open camera they only cause a
warning from snap. The environment variable AGENTVISION_INSTANCE selects a
separate daemon (more in [[daemon]]).

## Order

--version, when all arguments are valid, prints only the version and skips
everything else. This run writes the version to the log file only
([[#silent-log]]):

```shell
{{tool}} --silent --log output.log --version
```

Without --version, the tool handles the first of --help, --validate, the
cameras command, the snap command, the daemon commands, or its default
behavior: one line that points to the usage text and the help topics. Only
--help, --validate, and the default behavior print a banner first.

## Errors and warnings

An unknown argument, an option without its value or with an invalid value, a
command given twice, two different commands together, an option without a
command that accepts it, or a command without an option that it requires prints
`Error: ...` and exits 1 ([[#unknown-option]]):

```shell
{{tool}} --silent --unknown
```

These errors are found before --silent and --log take effect, so they are
always printed and never logged. Later problems, such as an unknown camera,
follow --silent and --log. The exit code is 1 in every case.

A warning is a `Warning: ...` line on the error channel, or an entry in the
object with --json. It does not change the exit code. --silent hides it and
--log keeps it.

The tool reads and writes only the files that options name (creating their
folders), apart from a temporary folder that --validate uses and the lock and
log files of the daemon.
