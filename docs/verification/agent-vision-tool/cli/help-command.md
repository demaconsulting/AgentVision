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
- The help verb prints the topic index.
- The shipped catalog passes validation with warnings treated as errors.
- Every card prints in lines of at most 120 characters.
- The `getting-started`, `snap-output`, and `daemon` topics hold the workflow, the size rules (and that `--output` is
  required), and the instance sharing for bash and PowerShell; the `cameras` topic recommends the DirectShow entry on
  Windows and says why.

#### Test Scenarios

**HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero**: `TryRun` is called with
`["help"]`; it answers with exit code 0 and the output lists the command of every root topic.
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

**HelpCommand_TryRun_GettingStarted_ContainsWholeWorkflow**: The `getting-started` topic is printed; it contains, in
order, the `cameras`, `start`, overview `snap` (`--max-size 640 --grid`), detail `snap` (`--cell C3:D4`), and `stop`
commands, and also the `snap` without a daemon, the statement of full-resolution pixels, `AGENTVISION_INSTANCE`, and the
quoted `--crop "100,50,400,300"`, so that nothing else must be read. This scenario is tested by
`HelpCommand_TryRun_GettingStarted_ContainsWholeWorkflow`.

**HelpCommand_TryRun_SnapOutput_StatesSizeSemantics**: The `snap-output` topic is printed; it states the whole capture
frame (3840x2160), full-resolution pixels, and the cell sizes (480x360 per cell and 1440x1080 for 3x3 cells), and it
does so before the option table. This scenario is tested by `HelpCommand_TryRun_SnapOutput_StatesSizeSemantics`.

**HelpCommand_TryRun_SizeTopics_StateThatOutputIsRequired**: The `getting-started`, `snap`, and `snap-output` topics are
printed with their line wrapping removed; each says that `--output` is always required and ties the whole-frame size to
having no region, scale, or grid option, and none says `no output option`. This scenario is tested by
`HelpCommand_TryRun_SizeTopics_StateThatOutputIsRequired`, once for each topic.

**HelpCommand_TryRun_Cameras_RecommendsDirectShowOnWindowsAndWhy**: The `cameras` topic is printed with its line
wrapping removed; it recommends the `DirectShow` entry on Windows, says that a plain name already picks it so that the
same name means the same entry in every command and every process, says that the daemon does not merge the entries of
one physical camera and that mixing a name and the index of another entry opens both and the second open usually fails,
and says to name a camera the same way in `open`, `snap`, and `close`. This scenario is tested by
`HelpCommand_TryRun_Cameras_RecommendsDirectShowOnWindowsAndWhy`.

**HelpCommand_TryRun_Topics_StateCostTradeOffNameRuleAndTroubleshooting**: The `getting-started`, `snap-output`, `snap`,
`cameras`, and `open` topics are printed with their line wrapping removed; they state that the first `snap` of a camera
opens it in several seconds and that `open --camera <n>` pre-warms it, that a high capture resolution gives zoom detail
but makes every snap decode the full frame while a lower one is faster at the cost of detail, that a name shared by
backends picks the first (`DirectShow`) and opens only it, and that a very
dark picture is saved with the warning that names the lighting, a privacy shutter, and the lens cover, and that a
"camera off" placeholder comes from a privacy shutter or the privacy setting of the operating system. This scenario is
tested by `HelpCommand_TryRun_Topics_StateCostTradeOffNameRuleAndTroubleshooting`.

**HelpCommand_TryRun_Daemon_ShowsInstanceSharingForBothShells**: The `daemon` topic is printed; it says that there is
one daemon per user, shows the PowerShell form (`$env:AGENTVISION_INSTANCE = 'agent1'`) and the bash form
(`export AGENTVISION_INSTANCE=agent1`), and says that `status` prints the instance name in use. This scenario is tested
by `HelpCommand_TryRun_Daemon_ShowsInstanceSharingForBothShells`.
