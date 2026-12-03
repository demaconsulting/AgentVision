### Context

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs`. Because `Context` depends
only on .NET BCL types (`Console`, `StreamWriter`), no mocking or test doubles are required.
Tests call `Context.Create` with controlled argument arrays, inspect the resulting properties
and exit codes, and verify output written to captured streams. The design states that an `IOException` of the console or
the log file is not caught by the output methods; that is the absence of handling, so it has no scenario of its own.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- All flag properties are correctly set for each recognized argument.
- `ArgumentException` is thrown for all unknown or malformed arguments, including an option whose value is missing
  because the arguments end or the next token is another option.
- The `snap` command and its options are parsed into typed properties, and every missing required option, option
  without the command, command conflict, and invalid value is rejected with a message that names the option. The
  region, scale, and grid options become one set of output options of the library; two regions, two scales, and a grid
  size without a grid or a cell are rejected.
- `ExitCode` is 1 after `WriteError` is called and 0 otherwise.
- Silent mode suppresses console output but does not affect the log file.

#### Test Scenarios

**Context_Create_NoArguments_ReturnsDefaultContext**: `Context.Create` is called with an empty
argument array; all boolean flags are false, `ResultsFile` is null, `HeadingDepth` is 1, and
exit code is 0. This scenario is tested by `Context_Create_NoArguments_ReturnsDefaultContext`.

**Context_Create_VersionFlag_SetsVersionTrue**: `Context.Create` is called with `["--version"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_VersionFlag_SetsVersionTrue`.

**Context_Create_ShortVersionFlag_SetsVersionTrue**: `Context.Create` is called with `["-v"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_ShortVersionFlag_SetsVersionTrue`.

**Context_Create_HelpFlag_SetsHelpTrue**: `Context.Create` is called with `["--help"]`; the
`Help` property is true. This scenario is tested by `Context_Create_HelpFlag_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_H_SetsHelpTrue**: `Context.Create` is called with `["-h"]`; the
`Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_H_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_Question_SetsHelpTrue**: `Context.Create` is called with `["-?"]`;
the `Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_Question_SetsHelpTrue`.

**Context_Create_SilentFlag_SetsSilentTrue**: `Context.Create` is called with `["--silent"]`;
the `Silent` property is true. This scenario is tested by
`Context_Create_SilentFlag_SetsSilentTrue`.

**Context_Create_ValidateFlag_SetsValidateTrue**: `Context.Create` is called with
`["--validate"]`; the `Validate` property is true. This scenario is tested by
`Context_Create_ValidateFlag_SetsValidateTrue`.

**Context_Create_ResultsFlag_SetsResultsFile**: `Context.Create` is called with
`["--results", "output.trx"]`; `ResultsFile` equals `"output.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_SetsResultsFile`.

**Context_Create_LogFlag_OpensLogFile**: `Context.Create` is called with
`["--log", "<tmp>.log"]` and then `WriteLine` is called with a test message; the log file is
created and contains the test message. This scenario is tested by
`Context_Create_LogFlag_OpensLogFile`.

**Context_Create_UnknownArgument_ThrowsArgumentException**: `Context.Create` is called with
`["--unknown"]`; an `ArgumentException` containing "Unsupported argument" is thrown. This
scenario is tested by `Context_Create_UnknownArgument_ThrowsArgumentException`.

**Context_Create_CamerasCommand_SetsCamerasTrue**: `Context.Create` is called with `["cameras"]`;
the `Cameras` property is true, no action flag is set, and the exit code is 0. This scenario is
tested by `Context_Create_CamerasCommand_SetsCamerasTrue`.

**Context_Create_CamerasCommandAmongOptions_SetsCamerasAndOptions**: `Context.Create` is called
with `["--silent", "cameras", "--depth", "2"]`; the command and both options are recorded. This
scenario is tested by `Context_Create_CamerasCommandAmongOptions_SetsCamerasAndOptions`.

**Context_Create_AllBackendsWithoutCamerasCommand_ThrowsArgumentException**: `--all-backends` alone, with `status`, and
with `snap` throws an `ArgumentException` that says the option can be used only with the `cameras` command; with
`cameras` the option is recorded and it is off by default. This scenario is tested by
`Context_Create_AllBackendsWithoutCamerasCommand_ThrowsArgumentException`.

**Context_Create_FormatsOption_AcceptedForCamerasOnly**: `["cameras", "--formats"]` records the option, and
`["status", "--formats"]` throws an `ArgumentException` that names `--formats` and the `cameras` command. This scenario
is tested by `Context_Create_FormatsOption_AcceptedForCamerasOnly`.

**Context_Create_RepeatedCamerasCommand_ThrowsArgumentException**: `Context.Create` is called with
`["cameras", "cameras"]`; an `ArgumentException` that says the command can be given only once is
thrown. This scenario is tested by `Context_Create_RepeatedCamerasCommand_ThrowsArgumentException`.

**Context_Create_UnknownCommand_ThrowsArgumentException**: `Context.Create` is called with
`["list"]`; an `ArgumentException` for the unsupported argument `list` is thrown. This scenario is
tested by `Context_Create_UnknownCommand_ThrowsArgumentException`.

**Context_Create_SnapCommand_SetsSnapAndOptions**: `Context.Create` is called with the `snap` command and every
option; the command and each option value are recorded, and the exit code is 0. This scenario is tested by
`Context_Create_SnapCommand_SetsSnapAndOptions`.

**Context_Create_SnapRequiredOptionsOnly_LeavesOptionalOptionsUnset**: Only `--camera` and `--output` are given; the
output options are the identity (no region, no scale, no grid, the default grid), and the sizes, frame rate, and warm-up
are unset. This scenario is tested by
`Context_Create_SnapRequiredOptionsOnly_LeavesOptionalOptionsUnset`.

**Context_Create_SnapOutputOptions_RecordsRegionScaleAndGrid**: A cell block (`c3:b2`, either corner order), a maximum
size, the grid, and a grid size of 4x3 give a region that resolves to the right pixels of a 4x3 frame, a scale that
resolves 1920x1080 to 640x360, and the grid with its size; fractions and a factor resolve to the expected pixels. This
scenario is tested by `Context_Create_SnapOutputOptions_RecordsRegionScaleAndGrid`.

**Context_Create_SnapGridSizeWithCell_IsAcceptedAndGridNotShown**: A grid size with a cell but without `--grid` is
accepted, names the cell with that grid, and does not draw it. This scenario is tested by
`Context_Create_SnapGridSizeWithCell_IsAcceptedAndGridNotShown`.

**Context_Create_SnapOptionsAmongOtherOptions_SetsSnapAndOptions**: The command stands last, among `--silent` and the
options, with a warm-up of 0; everything is recorded. This scenario is tested by
`Context_Create_SnapOptionsAmongOtherOptions_SetsSnapAndOptions`.

**Context_Create_SnapFpsWithDecimalPoint_UsesInvariantCulture**: With a culture whose decimal separator is a comma,
`--fps 7.5` is read as 7.5. This scenario is tested by `Context_Create_SnapFpsWithDecimalPoint_UsesInvariantCulture`.

**Context_Create_SnapWithHelp_DoesNotRequireOptions**: `["snap", "--help"]` is accepted although the required options
are missing. This scenario is tested by `Context_Create_SnapWithHelp_DoesNotRequireOptions`.

**Context_Create_SnapWithoutCamera_ThrowsArgumentException**: The `snap` command without `--camera` throws an
`ArgumentException` that says `requires --camera`. This scenario is tested by
`Context_Create_SnapWithoutCamera_ThrowsArgumentException`.

**Context_Create_SnapWithoutOutput_ThrowsArgumentException**: The `snap` command without `--output` throws an
`ArgumentException` that says `requires --output`. This scenario is tested by
`Context_Create_SnapWithoutOutput_ThrowsArgumentException`.

**Context_Create_SnapOptionWithoutSnap_ThrowsArgumentException**: Each of the twelve `snap` options (including the
region, scale, and grid options with a value) without the command throws an `ArgumentException` that names the option
and the command. **Context_Create_GridWithoutSnap_ThrowsArgumentException**: the flag `--grid` with the `open` command
does the same. These scenarios are tested by the tests of the same names.

**Context_Create_SnapAndCameras_ThrowsArgumentException**: The `cameras` and `snap` commands together throw an
`ArgumentException` that says only one command can be given. This scenario is tested by
`Context_Create_SnapAndCameras_ThrowsArgumentException`.

**Context_Create_RepeatedSnapCommand_ThrowsArgumentException**: `["snap", "snap"]` throws an `ArgumentException` that
says the command can be given only once. This scenario is tested by
`Context_Create_RepeatedSnapCommand_ThrowsArgumentException`.

**Context_Create_SnapExclusiveOptions_ThrowsArgumentException**: `--crop` with `--region`, `--crop` with `--cell`,
`--region` with `--cell`, and `--max-size` with `--scale`, each in both orders, throw an `ArgumentException` that names
the pair in a fixed order and says that they cannot be used together. This scenario is tested by the test of the same
name.

**Context_Create_SnapGridSizeWithoutGridOrCell_ThrowsArgumentException**: A `--grid-size` without `--grid` or `--cell`
throws an `ArgumentException` that says what it requires. This scenario is tested by the test of the same name.

**Context_Create_SnapRegionInvalid_ThrowsArgumentException**,
**Context_Create_SnapCellInvalid_ThrowsArgumentException**,
**Context_Create_SnapMaxSizeInvalid_ThrowsArgumentException**,
**Context_Create_SnapScaleInvalid_ThrowsArgumentException**, and
**Context_Create_SnapGridSizeInvalid_ThrowsArgumentException**: Fractions that are too few, too many, not numbers, not
finite, outside 0 to 1, or reaching past the frame; cells such as `3C`, `A0`, `AA1`, `A27`, `C3:`, `C3:D4:E5`, and
`C03`; a maximum size of 0, a negative number, 8193, or not an integer; a factor of 0, a negative number, above 1, not a
number, or not finite; and a grid size of `8`, `0x6`, `8x0`, `27x6`, `8x27`, `axb`, `8x6x2`, or `-8x6` each throw an
`ArgumentException` that names the option and the expected form. Each scenario is tested by the test of the same name.

**Context_Create_SnapRegionAndScaleWithDecimalPoint_UsesInvariantCulture**: With a culture whose decimal separator is a
comma, `--region 0.25,0.5,0.5,0.5` and `--scale 0.5` mean a quarter, a half, and a half. This scenario is tested by the
test of the same name.

**Context_Create_SnapCropInvalid_ThrowsArgumentException**: A crop with too few or too many values, a value that is not
an integer, a negative position, or a size that is not positive, or an empty crop, throws an `ArgumentException` that
names `--crop` and the expected form. This scenario is tested by
`Context_Create_SnapCropInvalid_ThrowsArgumentException`.

**Context_Create_CropAndRegionWithSingleNumber_HintsToQuoteTheValue** and
**Context_Create_CropAndRegionWithOtherError_GivesNoQuoteHint**: A `--crop 100` or `--region 0.25`, which is what an
unquoted PowerShell comma list delivers, throws an `ArgumentException` with the usual message and the hint that starts
`Quote the value` and shows `--crop "x,y,w,h"` or `--region "x,y,w,h"`; a wrong value that is not a single number
(`1,2,3`, `a,b,c,d`, `0,0,2,2`) gets no hint. Each scenario is tested by the test of the same name.

**Context_Create_SnapIntegerOptionInvalid_ThrowsArgumentException**: A `--capture-width` or `--capture-height` that is
zero, negative, or not an integer, and a `--warmup` that is negative, above 60000, or not an integer, throws an
`ArgumentException` that names the option. This scenario is tested by
`Context_Create_SnapIntegerOptionInvalid_ThrowsArgumentException`.

**Context_Create_RemovedWidthAndHeightOptions_AreUnsupportedArguments**: The former `--width` and `--height` options
with a valid `snap` command line throw an `ArgumentException` that says `Unsupported argument` and names the option.
This scenario is tested by `Context_Create_RemovedWidthAndHeightOptions_AreUnsupportedArguments`.

**Context_Create_SnapFpsInvalid_ThrowsArgumentException**: A `--fps` that is zero, negative, not a number, not finite,
or empty throws an `ArgumentException` that names the option. This scenario is tested by
`Context_Create_SnapFpsInvalid_ThrowsArgumentException`.

**Context_Create_SnapOptionWithoutValue_ThrowsArgumentException**: Each of the twelve `snap` options that takes a value,
as the last argument, without its value, throws an `ArgumentException`. This scenario is tested by
`Context_Create_SnapOptionWithoutValue_ThrowsArgumentException`.

**Context_Create_OptionFollowedByOption_ThrowsArgumentExceptionNamingTheOption**: Each option that takes a value
(`--camera`, `--output`, `--crop`, `--region`, `--cell`, `--max-size`, `--scale`, `--grid-size`, `--capture-width`,
`--capture-height`, `--fps`, `--warmup`, `--log`, `--results`, `--result`, and `--depth`) is followed by another option
(such as `--grid`, `--fps`, or `-h`) instead of its value; `Context.Create` throws an `ArgumentException` that names the
first option, so that `--camera --output f.png` is a missing camera and not a camera named `--output`. This scenario
is tested by `Context_Create_OptionFollowedByOption_ThrowsArgumentExceptionNamingTheOption`.

**Context_Create_ValueWithSingleDash_IsAccepted**: A camera `-Cam` and an output file `-f.png`, which start with a
single dash, are taken as values, because only `--` options and `-?`, `-h`, and `-v` are options. This scenario is
tested by `Context_Create_ValueWithSingleDash_IsAccepted`.

**Context_Create_LogFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--log"]` (value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_LogFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--results"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultAliasFlag_SetsResultsFile**: `Context.Create` is called with
`["--result", "output.trx"]` (legacy alias); `ResultsFile` equals `"output.trx"`, identical to
the `--results` flag behavior. This scenario is tested by
`Context_Create_ResultAliasFlag_SetsResultsFile`.

**Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is
called with `["--result"]` (value missing); an `ArgumentException` is thrown. This scenario is
tested by `Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_SetsHeadingDepth**: `Context.Create` is called with
`["--depth", "3"]`; `HeadingDepth` equals 3. This scenario is tested by
`Context_Create_DepthFlag_SetsHeadingDepth`.

**Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth**: `Context.Create` is called with an
empty argument array; `HeadingDepth` equals 1 (the default; valid range is 1–6). This scenario
is tested by `Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth`.

**Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--depth"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "abc"]`; an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException**: `Context.Create` is called with
`["--depth", "0"]` (below the minimum of 1); an `ArgumentException` is thrown. This scenario
is tested by `Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "7"]` (above the maximum of 6); an `ArgumentException` is thrown.
This scenario is tested by `Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException`.

**Context_WriteLine_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteLine` with
a test message; the message appears on standard output. This scenario is tested by
`Context_WriteLine_NotSilent_WritesToConsole`.

**Context_WriteLine_Silent_DoesNotWriteToConsole**: A silent `Context` (created with
`["--silent"]`) calls `WriteLine`; standard output receives nothing, confirming `--silent`
suppresses normal output. This scenario is tested by
`Context_WriteLine_Silent_DoesNotWriteToConsole`.

**Context_WriteError_Silent_DoesNotWriteToConsole**: A silent `Context` calls `WriteError`;
standard error receives nothing, confirming `--silent` also suppresses error output. This
scenario is tested by `Context_WriteError_Silent_DoesNotWriteToConsole`.

**Context_WriteError_SetsErrorExitCode**: A `Context` calls `WriteError`; `ExitCode` is 1
after the call. This scenario is tested by `Context_WriteError_SetsErrorExitCode`.

**Context_WriteError_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteError`
with a test message; the message appears on standard error. This scenario is tested by
`Context_WriteError_NotSilent_WritesToConsole`.

**Context_WriteError_WritesToLogFile**: A `Context` created with
`["--silent", "--log", "<tmp>.log"]` calls `WriteError` with a test message; the message appears
in the log file, confirming errors are always written to the log regardless of `--silent`. This
scenario is tested by `Context_WriteError_WritesToLogFile`.

**Context_WriteWarning_NotSilent_WritesWarningLineToStderrAndKeepsExitCode**: A non-silent `Context` calls
`WriteWarning`; standard error receives exactly the line `Warning: <message>`, standard output receives nothing, and
`ExitCode` stays 0. This scenario is tested by
`Context_WriteWarning_NotSilent_WritesWarningLineToStderrAndKeepsExitCode`.

**Context_WriteWarning_SilentWithLog_SuppressesConsoleButLogsWarning**: A `Context` created with
`["--silent", "--log", "<tmp>.log"]` calls `WriteWarning`; standard error receives nothing, the log file holds the
`Warning:` line, and `ExitCode` stays 0. This scenario is tested by
`Context_WriteWarning_SilentWithLog_SuppressesConsoleButLogsWarning`.

**Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException**:
`Context.Create` is called with `["--log", "/invalid/\x00path.log"]`; an
`InvalidOperationException` is thrown because the log file cannot be opened. This
scenario is tested by `Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException`.

**Context_Create_DaemonCommand_SetsOnlyThatCommand**: Each of `start`, `stop`, `status`, `open --camera 0`, and
`close --all` is passed to `Context.Create`; exactly that command property is true, no other command and not the daemon
host is set, and there is no error. This scenario is tested by `Context_Create_DaemonCommand_SetsOnlyThatCommand`.

**Context_Create_OpenCommand_SetsCameraAndFormatOptions** and **Context_Create_CloseCommand_AcceptsCameraOrAll**: The
`open` command with the camera, capture width, capture height, frame rate, and warm-up, and the `close` command with
`--camera` and with
`--all` (before the command), record every value. Each scenario is tested by the test of the same name.

**Context_Create_CommandWithHelp_DoesNotRequireOptions**: `open --help` and `close --help` are accepted although their
required options are missing. This scenario is tested by `Context_Create_CommandWithHelp_DoesNotRequireOptions`.

**Context_Create_DaemonCommandWithoutRequiredOption_ThrowsArgumentException**: `open`, `open --capture-width 640`,
`close`, and
`close --camera 0 --all` each throw an `ArgumentException` that says what is required or that the two options exclude
each other. This scenario is tested by `Context_Create_DaemonCommandWithoutRequiredOption_ThrowsArgumentException`.

**Context_Create_OptionWithWrongCommand_ThrowsArgumentExceptionNamingAcceptingCommands**: An option with a command that
does not accept it, or without a command (`start --output`, `status --camera`, `stop --capture-width`, `close
--capture-height`, `open --crop`,
`close --warmup`, `cameras --all`, `snap ... --all`, and `--all` alone) throws an `ArgumentException` that names the
option and one, two, or three commands that accept it. This scenario is tested by
`Context_Create_OptionWithWrongCommand_ThrowsArgumentExceptionNamingAcceptingCommands`.

**Context_Create_TwoDifferentCommands_ThrowsArgumentException** and
**Context_Create_RepeatedDaemonCommand_ThrowsArgumentException**: Two different commands throw an `ArgumentException`
that names both, whichever order they were typed in; each daemon command given twice throws an `ArgumentException` that
says it can be given only once. Each scenario is tested by the test of the same name.

**Context_Create_HiddenDaemonArgument_SetsDaemonHost** and
**Context_Create_DaemonArgumentWithCommand_ThrowsArgumentException**: `--daemon` with a general option sets the daemon
host and no command; `--daemon` with a command or a command option throws an `ArgumentException`. Each scenario is
tested by the test of the same name.

**Context_Create_SeveralOutputs_OptionsBelongToTheOutputBeforeThem**: Three outputs, the first with a scale and a grid,
the second with a cell range, the third plain, keep only their own options.
**Context_Create_OptionBeforeFirstOutput_ThrowsAndGlobalOptionsMayStandAnywhere**: A cell before the first `--output`
is refused with the place it belongs; the camera, warm-up, and frame rate stand between and after the outputs.
**Context_Create_RepeatedGlobalOption_ThrowsOnlyOnce**: A repeated `--camera`, capture size, frame rate, or warm-up is
refused with the reason. **Context_Create_BadOutputs_AreRejectedWithTheOutputNamed**: The same file twice, 17 outputs,
and a crop with a cell in the second output are refused, naming the output.
**Context_Create_AllCamerasWithRegionOrGrid_ThrowsAndScaleIsAllowed**: A crop, region, cell, or grid with `--camera all`
is refused; scales are accepted. **Context_Create_Json_AcceptedWithCommandsAndRejectedWithout**: `--json` is accepted
with each command and refused alone, with the commands named. **Context_Create_RepeatedJson_ThrowsOnlyOnce**: `--json`
given twice, for `cameras`, `snap`, and `status`, is refused with `--json can be given only once`. Each scenario is
tested by the test of the same name.

**Context_Create_LogFlag_MissingFolder_CreatesFolderAndWritesLog**: `Create` is called with `--log` in a folder that
does not exist; the folder is created and the log holds the written line. This scenario is tested by the test of the
same name.

**Context_Create_LogFlag_FolderIsFile_ThrowsInvalidOperationException**: `Create` is called with `--log` below an
existing file; an `InvalidOperationException` whose message starts with `Failed to open log file` is thrown. This
scenario is tested by the test of the same name.

**Context_Create_InvalidArguments_MessageHasNoParameterSuffix**: `Create` is called with an unknown argument, an option
without its value, a value out of range, and an invalid picture option; each `ArgumentException` has no parameter name
and its message no `(Parameter` suffix. This scenario is tested by the test of the same name.
