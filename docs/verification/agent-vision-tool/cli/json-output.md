### JsonOutput

#### Verification Approach

`JsonOutput` is verified with unit tests defined in `JsonOutputTests.cs`, and through the commands that use it: the
tests of `SnapCommand`, `CamerasCommand`, `DaemonControlCommands`, `StartCommand`, and `Program` parse the one JSON line
that each writes, and the Cli subsystem and system tests do the same through `Program` and the built tool. Everything is
deterministic: the cameras are fakes and the objects are parsed, never compared as text.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Every failure family maps to its documented stable kind.
- An object is one line of compact JSON with camel-case names, and a path keeps its readable characters.
- Each command writes exactly one object on stdout, and nothing on stderr, in `--json` mode (see the command units).

#### Test Scenarios

**JsonOutput_ErrorKind_EveryFailure_HasItsStableKind**: One failure of each family is mapped. This scenario is tested by
`JsonOutput_ErrorKind_EveryFailure_HasItsStableKind`.

**JsonOutput_Serialize_Format_IsCompactCamelCaseAndKeepsPathsReadable**: A format and a path with spaces and angle
brackets are written. This scenario is tested by `JsonOutput_Serialize_Format_IsCompactCamelCaseAndKeepsPathsReadable`.

**JsonOutput_Cameras_UnusableBackendEntry_ReportsItsFormatsAndCount**: A hidden legacy entry is described with its
identifier, `formatCount`, its `formats`, and the reason. This scenario is tested by
`JsonOutput_Cameras_UnusableBackendEntry_ReportsItsFormatsAndCount`.
