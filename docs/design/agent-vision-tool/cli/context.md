### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its
single responsibility is to parse the argument list, expose the parsed flags as read-only
properties, own the two output channels (console and log file), and derive the exit code from
whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return
to `false` within the same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**Cameras**: `bool` — `true` when the `cameras` command was present in the argument list.

**Snap**: `bool` — `true` when the `snap` command was present in the argument list.

**Start**, **Stop**, **Status**, **Open**, **Close**: `bool` — `true` when the command of that name was present in the
argument list. Together with `Cameras` and `Snap` at most one is true.

**All**: `bool` — `true` when `--all` was present, which makes the `close` command close every camera.

**AllBackends**: `bool` — `true` when `--all-backends` was present, which makes the `cameras` command list every backend
entry instead of one entry for each physical camera.

**Formats**: `bool` — `true` when `--formats` was present, which makes the text listing of the `cameras` command show
every format of each camera instead of the compact summary.

**DaemonHost**: `bool` — `true` when the hidden `--daemon` argument was present: the process is the daemon host. The
argument is not listed in the usage text.

**Camera**: `string?` — The camera (index, identifier, or name) supplied after `--camera` for the `snap`, `open`, and
`close` commands, or `null`.

**Outputs**: `IReadOnlyList<SnapOutput>` — The picture files supplied after `--output`, each with what to do with the
frame before it is saved, assembled from the options that **follow** that `--output`: `--crop`, `--region`, or `--cell`
(the region), `--max-size` or `--scale` (the scale), and `--grid` and `--grid-size` (the grid); the options of the
library's `ImageOutputOptions.None` (the whole frame, unscaled, without a grid) when none was given for that file. The
Context only parses the text: the values are made with the factories of the library (`ImageRegion.FromPixels`,
`FromFractions`, and `FromCells`, `ImageScale.FromMaxSize` and `FromFactor`, and `ImageGrid.TryParse`), so the library
decides which values are valid, and the daemon and the tool agree. Fractions and the scale factor are read with the
invariant culture. Empty when `--output` was not given.

**Json**: `bool` — `true` when `--json` was present: the command writes one JSON object (see JsonOutput).

**CommandName**: `string?` — The word of the command that was given, or `null`.

**Warnings**: `IReadOnlyList<JsonWarning>` — The warnings that `AddWarning` collected in `--json` mode.

**CaptureWidth**, **CaptureHeight**: `int?` — The capture sizes supplied after `--capture-width` and
`--capture-height`, from 1; `null` when not given. They are the capture format that a camera is opened with, and they
replace the former `--width` and `--height`, which are no longer arguments.

**Fps**: `double?` — The frame rate supplied after `--fps`, a finite number above 0 read with the invariant culture;
`null` when not given.

**WarmupMilliseconds**: `int?` — The warm-up supplied after `--warmup`, from 0 to 60000; `null` when not given, so
the library default applies.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if
neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1;
supplied via `--depth`.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all flags set.
- *Preconditions*: `args` is not null.
- *Postconditions*: All flag properties reflect the parsed argument state; the log file is open
  if `--log` was supplied.

Delegates to the private `ArgumentParser` helper to parse flags and the commands `cameras`, `snap`, `start`, `stop`,
`status`, `open`, and `close` (positional words, recognized by an ordinal comparison, that may stand among the options
and may be given only once), the options `--camera`, `--output`, `--crop`, `--region`, `--cell`, `--max-size`,
`--scale`, `--grid-size`, `--capture-width`, `--capture-height`, `--fps`, and `--warmup`, the flags `--grid`, `--all`,
and `--all-backends`, the flags `--formats` and `--json` (each only once), and the hidden flag `--daemon`. After the
last argument the parser checks that the commands and options belong together with one table: each option has the
commands that accept it (`--camera` the `snap`, `open`, and `close` commands; `--output`, `--crop`, `--region`,
`--cell`, `--max-size`, `--scale`, `--grid`, and `--grid-size` `snap`; `--capture-width`, `--capture-height`, `--fps`,
and `--warmup` `snap` and `open`; `--all` `close`; `--all-backends` and `--formats` `cameras`; `--json` every command),
at most one command is given, an option is not given without a command that accepts it, and a command has what it
requires: `snap` the camera and at least one output file, `open` the camera, and `close` exactly one of `--camera` and
`--all` (the requirements are skipped when help or the version was asked for, so that `snap --help` works). **Several
outputs** follow one rule: `--output` starts an output, and `--crop`, `--region`, `--cell`, `--max-size`, `--scale`,
`--grid`, and `--grid-size` belong to the **latest** `--output` before them, so one before the first `--output` is an
error (`--cell must come after the --output it applies to`, found once the command is known, so that an option of the
wrong command is named as such first). `--camera`, `--capture-width`, `--capture-height`, `--fps`, and `--warmup` belong
to the whole command: they may stand anywhere and be given once. Per output, at most one of `--crop`, `--region`, and
`--cell` and at most one of `--max-size` and `--scale` is given, and `--grid-size` comes with `--grid` or `--cell` (the
message names the output, as in `output 2 (b.png): --crop and --cell cannot be used together`). At most 16 outputs may
be given, with different files, and with `--camera all` no output may have a region or a grid. The hidden `--daemon`
argument stands alone: with a command or a command option it is rejected. Then it opens the log file by calling
`OpenLogFile` if `--log` was present, which first creates the folder of the log file with
`PathHelpers.CreateParentDirectory` when it does not exist. Throws `ArgumentException` for unknown or malformed
arguments; throws `InvalidOperationException` if the folder cannot be created or the log file cannot be opened.

**WriteLine**: Writes a message to standard output and to the log file.

- *Parameters*: `string message` — the message to write.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stdout (unless `Silent`) and in the log file (if open).

**AddWarning**, **ReportError**, and **WriteJsonResult**: The channels of the commands for what they found. In text
mode a warning is a `Warning:` line on stderr and an error an `Error:` line (see below). With `--json`, `AddWarning`
keeps the warning (kind, message, and the file) for the object, `ReportError(kind, message)` sets the error state and
writes one object `{"ok":false,"command":...,"error":{"kind","message"},"warnings":[...]}` on stdout, and
`WriteJsonResult(members)` writes `{"ok":true,"command":...,<members>,"warnings":[...]}`; nothing goes to stderr.

**WriteError**: Writes an error message, sets the error state, and records to the log file.

- *Parameters*: `string message` — the error message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is true; message is on stderr in red (unless `Silent`) and in
  the log file (if open).

**WriteWarning**: Writes a warning that does not make the run fail.

- *Parameters*: `string message` — the warning, without the `Warning:` prefix.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is unchanged, so `ExitCode` is unchanged; the line `Warning: {message}` is on stderr
  in yellow (unless `Silent`) and in the log file (if open).

**Dispose**: Disposes the log file writer.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_logWriter` is disposed and set to null; any buffered log content is
  flushed.

#### Error Handling

`Create` throws `ArgumentException` ("Unsupported argument '{arg}'") for any unrecognized flag or command, or missing
required value, and ("The '{command}' command can be given only once") when a command is repeated. A value is missing
when the arguments end or when the next token is itself an option (it starts with `--`, or is `-?`, `-h`, or `-v`), so
`--camera --output f.png` reports that `--camera` requires a value instead of taking `--output` as the camera. It also
throws `ArgumentException` for an invalid option value (a `--crop` that is not four integers `x,y,width,height` with `x`
and `y` not negative and `width` and `height` positive; a `--region` that is not four finite fractions inside the frame
(both messages end with the hint "Quote the value, because PowerShell splits an unquoted comma list into separate
arguments, as in --crop "x,y,w,h"" when the value is a single number, which is what an unquoted PowerShell list
delivers; other wrong values get no hint); a `--cell` that is not one cell or two corner cells; a `--max-size` outside 1
to 8192; a `--scale` that is not above 0 and at most 1; a `--grid-size` that is not columns and rows from 1 to 26; a
`--capture-width`, `--capture-height` below 1; a `--fps` that is not a number above 0; a `--warmup` outside 0 to 60000),
for two options that exclude each other ("--crop and --region cannot be used together: give only one of them", and the
same for `--crop` and `--cell`, `--region` and `--cell`, and `--max-size` and `--scale`, always naming the pair in the
same order), for a `--grid-size` without `--grid` or `--cell`, for two different commands ("Only one command can be
given: use either 'snap' or 'cameras'", the two named in a fixed order), for an option without a command that accepts it
("{option} can be used only with the 'snap' command", or "... the 'snap' or 'open' command", or "... the 'snap', 'open',
or 'close' command"), for a command without its options ("The 'snap' command requires --camera <index|id|name>", "...
requires `--output <file>`", "The 'open' command requires --camera <index|id|name>", "The 'close' command requires
--camera <index|id|name> or --all", or "... takes either --camera <index|id|name> or --all, not both"), and for the
hidden `--daemon` argument with a command or a command option. Every `ArgumentException` is thrown without a parameter
name, so the printed message does not end in `(Parameter 'args')`. It throws `InvalidOperationException`
("Failed to open log file '{path}': {detail}") when the folder of the `--log` file cannot be created or the file cannot
be opened. Both exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not catch output failures: they write to the console unless `Silent`
and to the log file when one is open, and an `IOException` of either channel (a closed pipe, a full disk)
propagates to `Program.Main`, which reports it as an expected error (`Error: ...` on stderr, exit code 1; see
`Program.IsExpectedError`). The same holds for
`Dispose`, which disposes the log writer, flushes it, and does not suppress an `IOException`.

#### Dependencies

- **.NET BCL** — `Console`, `StreamWriter`, and `Path` are used for the output channels.
- **ImageOutputOptions**, **ImageRegion**, **ImageScale**, **ImageGrid**, and **CropRectangle** of the AgentVisionCore
  library — the value types that hold the parsed region, scale, and grid options.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the log file before it is opened.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`.
- **SnapCommand** — reads the `snap` options and calls `WriteLine` and `WriteError`.
- **StartCommand**, **DaemonControlCommands**, and **DaemonHostCommand** — read the daemon commands and options and
  call `WriteLine` and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine` and `WriteError`.
