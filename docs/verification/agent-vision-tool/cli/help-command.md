### HelpCommand

#### Verification Approach

`HelpCommand` is verified with unit tests defined in `HelpCommandTests.cs`. Each test creates a
help command with `HelpCommand.Create`, which writes to in-memory writers instead of the console.
No mocking is applied: the tests use the real help cards embedded in the tool assembly and the
real HelpCards library, a documented dependency of the unit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The help verb prints the topic index: the "Help topics" header and one row per root topic.
- The shipped catalog passes validation with warnings treated as errors.
- Every card prints in lines of at most 120 characters, and its prose fits 80 columns at `--width 80`.
- The `getting-started`, `snap-output`, and `daemon` topics hold the workflow, the size rules (and that `--output` is
  required), and the instance sharing for bash and PowerShell; the `cameras` topic explains the one entry per
  physical camera, the preferred backend, the hidden legacy entry, and `--all-backends`.

#### Test Scenarios

**HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero**: `TryRun` is called with
`["help"]`; it answers with exit code 0 and the output has the `Help topics (agentvision help <topic>):` header and,
below it, a row (the topic id, at least two spaces, and a description) for every root topic.
This scenario is tested by `HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero`.

**HelpCommand_CreateOptions_ShippedCatalog_PassesValidation**: The catalog configuration from
`CreateOptions` is validated with warnings treated as errors; no defect is reported, which proves
that the root cards are exactly `RootCardIds`, that every card carries one purpose tag, and that
every command example parses as a command line of the tool. This scenario is tested by
`HelpCommand_CreateOptions_ShippedCatalog_PassesValidation`.

**HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth**: Every card of the shipped catalog is
printed with its links and tokens expanded and a fixed, long prerelease version in place of the
build's version; each exits with code 0 and has no line longer than 120 characters. This scenario
is tested by `HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth`.

**HelpCommand_TryRun_EveryCardAtTerminalWidth_ProseFitsTerminalWidth**: Every card of the shipped catalog is printed in
text format with `--width 80` and the same fixed version; each exits with code 0 and has no line outside a fenced code
block longer than 80 characters. This scenario is tested by
`HelpCommand_TryRun_EveryCardAtTerminalWidth_ProseFitsTerminalWidth`.

**HelpCommand_TryRun_GettingStarted_ContainsWholeWorkflow**: The `getting-started` topic is printed with its line
wrapping removed; it contains, in
order, the `cameras`, `start`, overview `snap` (`--max-size 640 --grid`), detail `snap` (`--cell C3:D4`), and `stop`
commands, and also the `snap` without a daemon, the statement of full-resolution pixels, `AGENTVISION_INSTANCE`, and the
quoted `--crop "100,50,400,300"`, so that nothing else must be read. This scenario is tested by
`HelpCommand_TryRun_GettingStarted_ContainsWholeWorkflow`.

**HelpCommand_TryRun_SnapOutput_StatesSizeSemantics**: The `snap-output` topic is printed with its line wrapping
removed; it states the whole capture frame (3840x2160), full-resolution pixels, and the cell sizes (480x360 per cell
and 1440x1080 for 3x3 cells), and it does so before the grid size option. This scenario is tested by
`HelpCommand_TryRun_SnapOutput_StatesSizeSemantics`.

**HelpCommand_TryRun_SizeTopics_StateThatOutputIsRequired**: The `getting-started`, `snap`, and `snap-output` topics are
printed with their line wrapping removed; each says that `--output` is always required and ties the whole-frame size to
having no region, scale, or grid option, and none says `no output option`. This scenario is tested by
`HelpCommand_TryRun_SizeTopics_StateThatOutputIsRequired`, once for each topic.

**HelpCommand_TryRun_Cameras_ExplainsOneEntryPerCameraAndAllBackends**: The `cameras` topic is printed with its line
wrapping removed; it says that a camera is listed once with its preferred backend (`MediaFoundation`, then `DirectShow`,
then `AVFoundation`, then `V4L2`) and shows the `Backends:` line, that two cameras of one model stay two cameras, that
an entry without a device identity joins a camera of its name only when that camera has no entry of its backend yet,
that the legacy entry is never listed, that the command that lists every entry shows the raw entries, that the `Id` of
an entry selects exactly that backend, and that the `Id` of another entry than the open one is an error that says to
close the camera first or to use the number or the name. This scenario is tested by
`HelpCommand_TryRun_Cameras_ExplainsOneEntryPerCameraAndAllBackends`.

**HelpCommand_TryRun_Topics_StateCostTradeOffNameRuleAndTroubleshooting**: The `getting-started`, `snap-output`, `snap`,
`cameras`, and `open` topics are printed with their line wrapping removed; they state that the first `snap` of a camera
opens it in several seconds and that `open --camera N` pre-warms it, that a high capture resolution gives zoom detail
but makes every snap decode the full frame while a lower one is faster at the cost of detail, that a camera is listed
once whichever backends report it and that a name two cameras share is an error, and that a very
dark picture is saved with the warning that names the lighting, a privacy shutter, and the lens cover, and that a
"camera off" placeholder comes from a privacy shutter or the privacy setting of the operating system. This scenario is
tested by `HelpCommand_TryRun_Topics_StateCostTradeOffNameRuleAndTroubleshooting`.

**HelpCommand_TryRun_Daemon_ShowsInstanceSharingForBothShells**: The `daemon` topic is printed; it says that there is
one daemon per user, shows the PowerShell form (`$env:AGENTVISION_INSTANCE = 'agent1'`) and the bash form
(`export AGENTVISION_INSTANCE=agent1`), and says that `status` prints the instance name in use. This scenario is tested
by `HelpCommand_TryRun_Daemon_ShowsInstanceSharingForBothShells`.
