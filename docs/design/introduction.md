# Introduction

This document provides the detailed design for AgentVision, which gives AI agents low-latency access to webcams
and is delivered as the `DemaConsulting.AgentVision.Core` .NET library and the `DemaConsulting.AgentVision.Tool`
.NET command-line tool. It covers local software items (systems, subsystems, and units) and the OTS software
items they consume.

## Purpose

The purpose of this document is to describe the internal design of each software unit that
comprises AgentVision. It captures data models, algorithms, key methods, and
inter-unit interactions at a level of detail sufficient for formal code review, compliance
verification, and future maintenance. A reviewer should be able to understand how each item
satisfies its requirements without reading source code. The document does not restate
requirements; it explains how they are realized.

## Scope

Local items:

- **AgentVisionCore**: system design for the `DemaConsulting.AgentVision.Core` library, which owns all camera
  logic. It holds four subsystems: **Cameras** (camera enumeration and streaming; the **CameraEnumerator**,
  **CameraGrouper**, **FlashCapCameraSource**, and **FlashCapCameraDevice** units), **Capture** (hot cameras and
  one-shot snapshots; the
  **CameraSelector**, **CameraOpener**, **CameraSession**, and **CameraSnapper** units), **Imaging** (decoding,
  cropping, scaling, grid overlay, and saving pictures; the **FrameDecoder**, **CameraImage**, **ImageGrid**,
  **ImageOutput**, **GridOverlay**, and **ImageMontage** units), and **Daemon** (the background daemon
  that keeps cameras open for other processes, with its protocol and client; the **DaemonEndpoint**,
  **DaemonProtocol**, **CameraRegistry**, **DaemonRequestHandler**, **DaemonServer**, and **DaemonClient** units).
  Further subsystems and units are added together with the capabilities they provide.
- **AgentVisionTool**: system, subsystem, and unit design for all local components of the command-line tool
  (command `agentvision`): the **Cli** subsystem (argument parsing and output, and **HelpCommand**, which answers the
  built-in `help` command), the **SelfTest** subsystem, the **Utilities** subsystem, the **Program** unit, and the
  **CamerasCommand** unit (the `cameras` command), the **SnapCommand** unit (the `snap` command, through the daemon when
  one runs), and the **DaemonCommands** subsystem (the `start`, `stop`, `status`, `open`, and `close` commands and the
  hidden daemon host argument; the **StartCommand**, **DaemonHostCommand**, and **DaemonControlCommands** units).

OTS items:

- **BuildMark**: integration and usage design.
- **CanvasNet**: integration and usage design.
- **FileAssert**: integration and usage design.
- **FlashCap**: integration and usage design.
- **HelpCards**: integration and usage design.
- **Pandoc**: integration and usage design.
- **ReqStream**: integration and usage design.
- **ReviewMark**: integration and usage design.
- **SarifMark**: integration and usage design.
- **SonarMark**: integration and usage design.
- **SysML2Tools**: integration and usage design.
- **TestResults**: integration and usage design.
- **VersionMark**: integration and usage design.
- **WeasyPrint**: integration and usage design.
- **xUnit**: integration and usage design.

The following topics are out of scope:

- Design documents are not produced for the test projects or build pipeline CI configuration
- The internal design of OTS software items is excluded; only integration and usage design is documented

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the diagram below by SysML2Tools as
part of the build pipeline. AI agents should query the SysML2 model directly (see the `sysml2tools-query` skill) rather
than parsing this diagram or the prose elsewhere in this document. The model captures the shipped systems' runtime
composition only. HelpCards, FlashCap, CanvasNet, and TestResults, the runtime OTS libraries, are modeled in
`docs/sysml2/model/ots.sysml`, used as parts of the systems that depend on them, and drawn in the OTS view rather than
in the overview below. The other OTS items listed in Scope above are build-time/pipeline tooling, documented separately
(see `docs/design/ots.md`) rather than modeled as SysML2 parts.

![Software Structure](SoftwareStructureView.svg)

The diagram below complements the structure view by showing how data flows at run time. A command of the tool runs as a
short process that either asks the daemon through the per-user pipe (`DaemonClient`) or, when no daemon runs, opens the
camera itself (`CameraSnapper`); `start` spawns the long-lived daemon process, which hosts the `DaemonServer`. Both
processes use the same Core units: a `CameraSession` keeps a camera hot through FlashCap, and `ImageOutputOptions` and
`CameraImage` select the region, scale, grid, and save the pictures through CanvasNet (the `snap` options `--crop`,
`--region`, `--cell`, `--max-size`, `--scale`, `--grid`, and `--grid-size` travel to whichever process takes the
picture, and the picture is the same either way). The SysML2 model remains the authority for the structure, and it wins
when the two disagree.

![Runtime data flow: the agentvision command process (Program, Cli, the snap, start, and daemon control commands,
DaemonClient, and CameraSnapper) talks through a per-user named pipe to the daemon process (DaemonHostCommand,
DaemonServer, DaemonRequestHandler, and CameraRegistry); both processes use CameraSession, which receives frames from
the cameras through FlashCapCameraSource, FlashCapCameraDevice, and FlashCap, and CameraImage, which writes picture
files through CanvasNet](architecture.svg)

### Layering

The AgentVisionCore library and the AgentVisionTool tool form a strict two-layer architecture, and every later
change must preserve it:

- **AgentVisionCore (library)** owns **all camera logic**, including the background daemon that keeps cameras open
  (its server, its protocol, and its client are library features). It is usable by any .NET application and never
  depends on the tool.
- **AgentVisionTool (command-line tool)** is a **thin front-end only**: argument parsing, console and log output,
  exit codes, built-in help, self-validation, starting its own process as the background daemon host, and calling the
  library. Starting and hosting its own process is process-level glue, not camera logic: the tool contains no camera
  logic. The tool may depend on the library; the dependency never runs in the other direction.

New camera capability is therefore added to the library as subsystems and units with their own requirements,
design, and verification, and the tool only gains the command-line options and output needed to invoke it.

## Folder Layout

- **src/** - source files and projects
  - **DemaConsulting.AgentVision.Core/** - library source
    - **Cameras/** - camera enumeration and streaming subsystem
    - **Capture/** - hot camera capture subsystem
    - **Imaging/** - picture decoding, cropping, scaling, grid overlay, and saving subsystem
    - **Daemon/** - background daemon subsystem (endpoint, protocol, registry, request handler, server, and client)
  - **DemaConsulting.AgentVision.Tool/** - command-line tool source
    - **Cli/** - command-line interface subsystem, including `HelpCommand.cs` for the built-in help
    - **DaemonCommands/** - daemon command subsystem (start, daemon host, and the stop, status, open, and close
      commands)
    - **Help/** - built-in help cards (Markdown with front matter), embedded in the assembly
    - **SelfTest/** - self-validation subsystem
    - **Utilities/** - shared utilities subsystem

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Local software items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{System}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{System}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have integration/usage design documentation parallel to system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`

Review-sets: defined in `.reviewmark.yaml`

## References

N/A. This document relies on no external specification; the other project documents are cited by name where they
are meant.
