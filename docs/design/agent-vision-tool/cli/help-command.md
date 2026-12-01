### HelpCommand

![Cli Structure](CliView.svg)

#### Purpose

`HelpCommand` answers the `agentvision help` command from the help cards that are embedded in the
tool assembly. It is the only unit that references the HelpCards library.

#### Data Model

**ToolName**: `string` constant — `agentvision`, the name of the tool as the user types it. The
usage lines, the index preamble, and the `{{tool}}` token of the cards are derived from it.

**RootCardIds**: `string[]` — the ids of the root cards, which are the topics that
`agentvision help` lists. It is the one list of topics; a missing or extra root card fails the
catalog.

**PurposeTags**: `string[]` (private) — `tutorial`, `reference`, and `troubleshooting`; the closed
tag vocabulary. Every card carries one of these tags and no other tag.

**Cards**: `HelpSource` (private, static) — the cards embedded in the tool assembly. Creating the
source reads nothing.

**Default**: `HelpCommand` (static) — the instance used by the tool; it writes to the console.

**_cli**: `HelpCli` — the command-line helper of HelpCards, created from `CreateOptions`. It is
immutable and keeps no state between calls.

**Help cards**: the Markdown files under `src/DemaConsulting.AgentVision.Tool/Help/`, embedded by
the HelpCards build targets. The rules for writing them are in the *Help Cards* section of
`CONTRIBUTING.md`. Each topic puts the most common usage first and the rare or edge cases last. The
`getting-started` card is self-contained: it holds the basic workflow (list the cameras, start the daemon, glance with
`--max-size 640 --grid`, focus with `--cell C3:D4`, stop), the one-line snap without a daemon, the sizes that `snap`
returns, how agents that share a machine set `AGENTVISION_INSTANCE` (bash and PowerShell), the cost of the first snap of
a camera (several seconds, pre-warmed by `open`), and the quoting of comma lists, and ends with the installation. The
`snap-output` card opens with the size rules: `--output` is always required, no region, scale, or grid option gives the
whole capture frame, a region without a scale gives full-resolution pixels, and cells follow the full-frame grid
(8x6 on 3840x2160 is 480x360 per cell, so `C3:E5` is 1440x1080), and it states the trade-off of the high default capture
resolution (full zoom detail, slower overviews). The `cameras` card also holds the rule for a camera name that several
backends share (the first, DirectShow, is picked and is the recommended entry on Windows) and the troubleshooting of
very dark and "camera off" pictures. A card renders to at most 6000 characters, so the
cards stay short and refer to each other for detail. The tests print these topics and check the statements.

#### Key Methods

**TryRun**: Runs the help command when the arguments start with the `help` verb.

- *Parameters*: `string[] args` — the command-line arguments of the tool; `out int exitCode` —
  receives the exit code when the command was answered.
- *Returns*: `bool` — `true` when the command was answered; `false` when the tool should continue
  with its own option parser.
- *Preconditions*: None.
- *Postconditions*: When `false` is returned, nothing was written.

Delegates to `HelpCli.TryRun`, which builds the catalog only after the verb was recognized.

**Footer**: Gets the one-line pointer to the help command that ends the usage text, without
building the catalog.

**CreateOptions**: Creates the options of the command-line helper.

- *Parameters*: optional `TextWriter` output and error writers (`null` for the console).
- *Returns*: `HelpCliOptions` — the tool name, the version from `Program.Version`, the catalog
  configuration (the embedded cards, `PurposeTags`, and `RootCardIds`), the usage lines, the
  index preamble, and the writers.
- *Preconditions*: None.
- *Postconditions*: `GetCatalogConfiguration` of the options gives the tests the composition that
  the tool ships.

**Create**: Creates a help command that writes to the given writers; used by tests.

#### Error Handling

`TryRun` does not throw for user input; the library writes errors to the error writer and sets the
exit code (see *Help Command* in the system design). The validation test reports every card defect
at build time, so a defective catalog is not shipped.

The command is answered before the options are parsed, so no `Context` exists and the output and
error providers of HelpCards are not used: routing the answers through a `Context` would mean
parsing the options a second time just for help.

#### Dependencies

- **HelpCards** (OTS) — `HelpCli`, `HelpCliOptions`, `HelpSource`, and `HelpCatalogBuilder`; see
  *HelpCards*, the OTS integration design.
- **Program** — `Program.Version` supplies the version shown in the index and the `{{version}}`
  token.

#### Callers

- **Program** — `Program.Main` calls `HelpCommand.Default.TryRun` before `Context.Create`, and
  `Program.PrintHelp` ends the usage text with `HelpCommand.Default.Footer`.
