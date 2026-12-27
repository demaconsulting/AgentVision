# OTS Software Integration Design

This document provides the integration and usage design for all Off-The-Shelf (OTS) software
items used by AgentVision.

## Scope

OTS items are third-party tools and libraries consumed by the project. This document covers the
integration pattern and usage design for each item. The internal design of OTS items is out of
scope; only how this project integrates and uses each item is documented.

## Runtime OTS Items

Runtime OTS items are package dependencies of the shipped software. They are parts of the systems in
`docs/sysml2/model/ots.sysml`, and each unit that uses one declares a dependency on it:

- CanvasNet (*canvasnet.md*) — image decoding, cropping, resizing, drawing, and saving library, used by the
  Imaging units of AgentVisionCore
- FlashCap (*flashcap.md*) — video capture library: device enumeration and streaming, used by the FlashCap units of
  the Cameras subsystem
- HelpCards (*help-cards.md*) — built-in help library, used by `HelpCommand` of AgentVisionTool
- TestResults (*test-results.md*) — self-validation results library, used by `Validation` of AgentVisionTool

Each runtime item is wrapped by the few units that need it (see the *Dependencies* of the software items), so that
no type of the item appears in a public API and a change of the item touches only those units. Each has
requirements that are children of the requirements of the units that use it, and they are verified by the tests of
the library and the tool that call the real item.

## OTS Tools

OTS tools build, test, and document the software but never ship. They are parts of the `Toolchain` in
`docs/sysml2/model/tools.sysml`, and their design documents are in `ots/tools/`:

![OTS Tools](ToolchainView.svg)

- BuildMark (*buildmark.md*) — build-notes documentation tool
- CanvasNet Tool (*canvasnet.md*) — hero image rendering and comparison tool
- FileAssert (*fileassert.md*) — document assertion tool
- LintMark (*lintmark.md*) — Markdown lint and auto-fix tool
- PrintMark (*printmark.md*) — Markdown-to-PDF document compiler
- ReqStream (*reqstream.md*) — requirements traceability tool
- ReviewMark (*reviewmark.md*) — file review enforcement tool
- SarifMark (*sarifmark.md*) — SARIF report conversion tool
- SbomMark (*sbommark.md*) — package SBOM generation and checking tool
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool
- SonarScanner (*sonarscanner.md*) — SonarCloud analysis submission tool
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint (*textlint.md*) — spell-checking tool
- VersionMark (*versionmark.md*) — tool-version documentation tool
- xUnit (*xunit.md*) — unit-testing framework
- YamlLint (*yamllint.md*) — YAML lint and auto-fix tool

The tools are local .NET tools pinned in the tool manifest, except xUnit, which exists only in the test projects.
They produce documents, reports, and lint results and never reach the shipped software. Each has requirements
under the repository quality requirements and is verified by its own self-validation, by assertions on its output,
or, for xUnit, by the test run itself.

## Build Infrastructure Packages

SourceLink (source-linked debugging symbols), the SBOM targets package (the software bill of materials of the
package), Polyfill, and the .NET and Sonar code analyzers are not OTS items with integration records. They are
private build-time package references; they contribute no behavior, no type, and no requirement, and they do not
flow to consumers of the packages. Their effect is checked by the build itself (the analyzers fail the build on a
finding), by the package assertions of the build (the symbols package is published with the library), and by the
generation of the bill of materials during packing.

## References

N/A
