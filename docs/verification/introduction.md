# Introduction

This document provides the verification design for AgentVision, which gives AI agents low-latency access to
webcams and is delivered as the `DemaConsulting.AgentVision.Core` .NET library and the
`DemaConsulting.AgentVision.Tool` .NET command-line tool.

## Purpose

The purpose of this document is to describe how each requirement for AgentVision is
verified. For every software item — system, subsystem, and unit — this document names the
verification approach, identifies the test scenarios (including boundary conditions and error
paths), describes what is mocked or stubbed, and maps each requirement to at least one named
test scenario. The document does not restate design; it explains how the design is proven correct.

## Scope

This document covers the verification design for the following software items:

**Local items:**

- **AgentVisionCore** — system verification of the `DemaConsulting.AgentVision.Core` library, with the
  **Cameras**, **Capture**, **Imaging**, and **Daemon** subsystems
  - **Cameras** subsystem
    - **CameraEnumerator** — camera list policy and camera types
    - **CameraGrouper** — one camera for each physical camera
    - **FlashCapCameraSource** — FlashCap adapter
    - **FlashCapCameraDevice** — one streaming FlashCap device
  - **Capture** subsystem
    - **CameraSelector** — which camera and format a request means
    - **CameraOpener** — opens cameras
    - **CameraSession** — the open camera that holds the newest frame
    - **CameraSnapper** — one-shot snapshot
  - **Imaging** subsystem
    - **FrameDecoder** — decodes camera frames and repairs their defects
    - **CameraImage** — the picture: crop, scale, and save
    - **ImageGrid** — the grid of cells and its labels
    - **ImageOutput** — the output options: region, scale, and grid
    - **GridOverlay** — draws the labeled grid on a picture
    - **ImageMontage** — composes the pictures of several cameras into one labeled picture
  - **Daemon** subsystem
    - **DaemonEndpoint** — the pipe, lock, and log of one daemon per user
    - **DaemonProtocol** — the versioned JSON-line protocol
    - **CameraRegistry** — the open cameras of the daemon
    - **DaemonRequestHandler** — one request to one response
    - **DaemonServer** — the transport and lifetime of the daemon
    - **DaemonClient** — the typed client
- **AgentVisionTool** — system, subsystem, and unit verification of the command-line tool:
  - **Program** — entry point and execution orchestrator
  - **CamerasCommand** — the `cameras` command
  - **SnapCommand** — the `snap` command
  - **DaemonCommands** subsystem
    - **StartCommand** — the `start` command, which starts the detached daemon process
    - **DaemonHostCommand** — the hidden `--daemon` argument, which makes the process the daemon
    - **DaemonControlCommands** — the `stop`, `status`, `open`, and `close` commands
  - **Cli** subsystem
    - **Context** — argument parser and I/O owner
    - **HelpCommand** — built-in help command
  - **SelfTest** subsystem
    - **Validation** — self-validation test runner
  - **Utilities** subsystem
    - **PathHelpers** — safe path combination utilities

**Runtime OTS items** (ship with the software):

- **CanvasNet** — image decoding, cropping, and saving library
- **FlashCap** — video capture library: device enumeration and streaming
- **HelpCards** — built-in help library
- **TestResults** — self-validation results collection and TRX and JUnit serialization library

**OTS tools** (build, test, and document the software; never ship):

- **BuildMark** — build-notes documentation tool
- **CanvasNet Tool** — hero image rendering and comparison tool
- **FileAssert** — document assertion tool
- **LintMark** — Markdown lint and auto-fix tool
- **PrintMark** — Markdown-to-PDF document compiler
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SbomMark** — package SBOM generation and checking tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model validation and diagram rendering tool
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

The following topics are out of scope:

- Verification documents are not produced for the test projects themselves — they are the
  means of verification, not subjects of it
- Build pipeline CI configuration is excluded
- The internal implementation of OTS software items is excluded; only integration and usage
  are verified

## Folder Layout

The test folder structure mirrors the source subsystem breakdown:

```text
test/
├── DemaConsulting.AgentVision.Core.Tests/  — library tests
└── DemaConsulting.AgentVision.Tool.Tests/  — tool unit and integration tests
```

## Companion Artifact Structure

In-house items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{System}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{System}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` (runtime OTS items) and `docs/reqstream/ots/tools/{tool}.yaml`
  (OTS tools), kebab-case
- Verification: `docs/verification/ots/{ots-name}.md` and `docs/verification/ots/tools/{tool}.md` (kebab-case)

Review-sets: defined in `.reviewmark.yaml`

## References

N/A. This document relies on no external specification; the design and requirements documents are cited by name where
they are meant.
