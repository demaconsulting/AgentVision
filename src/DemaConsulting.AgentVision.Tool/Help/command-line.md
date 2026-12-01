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
Options start with `--` (or a single letter after `-`) and may be given in
any order. The commands may stand among them; give only one command.

| Command | Meaning |
| --- | --- |
| `cameras` | List the cameras and their formats; see [[cameras]]. |
| `snap` | Save one picture of a camera to a file; see [[snap]]. |
| `start` | Start the background daemon; see [[start]] and [[daemon]]. |
| `stop` | Stop the daemon and close its cameras; see [[stop]]. |
| `status` | Show the daemon and its open cameras; see [[status]]. |
| `open` | Open a camera in the daemon; see [[open]]. |
| `close` | Close one camera or all cameras in the daemon; see [[close]]. |

| Option | Meaning |
| --- | --- |
| `-v`, `--version` | Print only the version. |
| `-?`, `-h`, `--help` | Print the short usage text. |
| `--silent` | Hide console output. Errors still set exit code 1. |
| `--log <file>` | Also write the output to a file. |
| `--validate` | Run the self-tests; see [[self-validation]]. |
| `--results <file>` | Write the self-test results as `.trx` or `.xml`. `--result` also works. |
| `--depth <n>` | First heading level of the self-test report, 1 to 6; default 1. |

These options belong to the commands named in the second column and are an
error without one of them; see
[[snap]], [[snap-output]], [[open]], and
[[close]] for what
they do.

| Option | Commands | Meaning |
| --- | --- | --- |
| `--camera <camera>` | `snap`, `open`, `close` | Required by `snap`, `open`. Index, name, or an entry's `Id`. |
| `--all-backends` | `cameras` | List every backend entry, not one per camera. |
| `--all` | `close` | Close every open camera, instead of `--camera`. |
| `--output <file>` | `snap` | Required. The picture file: `.png`, `.jpg`, `.jpeg`, or `.bmp`. |
| `--crop <x,y,w,h>` | `snap` | Keep only this region of the picture, in pixels. Quote it: `--crop "x,y,w,h"`. |
| `--region <x,y,w,h>` | `snap` | Keep this region, as fractions of the frame from 0 to 1. Quote it too. |
| `--cell <c>[:<c>]` | `snap` | Keep one grid cell such as `C3`, or a block such as `C3:D4`. |
| `--max-size <px>`, `--scale <f>` | `snap` | Shrink to a longest side, or by a factor; never enlarge. |
| `--grid`, `--grid-size <c>x<r>` | `snap` | Draw the labeled grid, default `8x6`. |
| `--capture-width <px>`, `--capture-height <px>` | `snap`, `open` | Capture at this size; default: the highest. |
| `--fps <n>` | `snap`, `open` | Prefer this capture frame rate. |
| `--warmup <ms>` | `snap`, `open` | Discard the frames of the first milliseconds, 0 to 60000; default 1000. |

`close` needs exactly one of `--camera` and `--all`. The capture format is decided
when a camera is opened, so the capture options matter for `open` and for a
`snap` that opens the camera; for a camera that is already open they only
cause a warning from `snap`. Without `--max-size` and `--scale`, `--crop`, `--region`, and `--cell` return
full-resolution pixels. PowerShell splits an unquoted comma list, so quote them.
The environment variable
`AGENTVISION_INSTANCE` selects a separate daemon for all commands that use it, so that agents that share a machine
do not share a daemon; `status` shows the instance in use. See [[daemon]].

**Files and cameras.** The tool reads and writes only the files that
options name, apart from a temporary folder that `--validate` uses and
the small lock and log files of the daemon. It looks at the video capture
devices of the machine when you run `cameras`, and it switches a camera
on when you run `snap`; the daemon keeps cameras on until you `stop` it.

**Warnings.** A warning is printed as `Warning: ...` on the error channel. It
does not change the exit code. `--silent` hides it and `--log` keeps it.

**Order.** `--version`, when all arguments are valid, prints only the
version and skips everything else. Without it, the tool handles the first
of `--help`, `--validate`, the `cameras` command, the `snap` command, the
daemon commands, or its default behavior (one line that points to the usage
text and the help topics). Only `--help`, `--validate`, and the default
behavior print a banner first; `--version` and the commands print none. The command that
[[#silent-log]] prints writes the version to the log file only.

**Errors.** An unknown argument, an option without its value or with an
invalid value, a command given twice, two different commands together, an
option without a command that accepts it, or a command without an option
that it requires prints `Error: ...` and exits 1
([[#unknown-option]]). These errors are found
before `--silent` and `--log` take effect, so they are always printed and
never logged. Problems that appear while a command runs, such as an
unknown camera or a daemon that does not run, are reported through the same channels as the command's
output, so `--silent` hides the message and `--log` keeps it; the exit
code is 1 in every case.

**Help.** `help` is a command, not an option, and must be the first
argument. `--silent` and `--log` do not apply to it, and an unknown topic
exits 2.
