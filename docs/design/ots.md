# OTS Software Integration Design

![OTS Items](OtsView.svg)

This document provides the integration and usage design for all Off-The-Shelf (OTS) software
items used by AgentVision.

## Scope

OTS items are third-party tools and libraries consumed by the project. This document covers the
integration pattern and usage design for each item. The internal design of OTS items is out of
scope; only how this project integrates and uses each item is documented.

## OTS Items

The following OTS items have integration design documentation:

- BuildMark (*buildmark.md*) — build-notes documentation tool (build time)
- CanvasNet (*canvasnet.md*) — image decoding, cropping, resizing, drawing, and saving library (runtime)
- FileAssert (*fileassert.md*) — document assertion tool (build time)
- FlashCap (*flashcap.md*) — video capture library: device enumeration and streaming (runtime)
- HelpCards (*help-cards.md*) — built-in help library (runtime)
- Pandoc (*pandoc.md*) — Markdown-to-HTML conversion tool (build time)
- ReqStream (*reqstream.md*) — requirements traceability tool (build time)
- ReviewMark (*reviewmark.md*) — file review enforcement tool (build time)
- SarifMark (*sarifmark.md*) — SARIF report conversion tool (build time)
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool (build time)
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool (build time)
- VersionMark (*versionmark.md*) — tool-version documentation tool (build time)
- WeasyPrint (*weasyprint.md*) — HTML-to-PDF conversion tool (build time)
- xUnit (*xunit.md*) — unit-testing framework (test time)

## Integration Strategy

Every OTS item is classified by the moment at which it is used, and the classification decides how it is integrated,
how it is traced, and how it is verified:

- **Runtime items** (FlashCap, CanvasNet, HelpCards) are package dependencies of the shipped software. Each is wrapped
  by the few units that need it (see the *Dependencies* of the software items), so that no type of the item appears in
  a public API and a change of the item touches only those units. Each has requirements that are children of the
  requirements of the units that use it, and they are verified by the tests of the library and the tool that call the
  real item.
- **Build-time items** (the documentation, traceability, review, quality, and report tools) are local .NET tools that
  the repository pins in its tool manifest, or tools that the build pipeline installs. They produce documents and
  reports and never reach the shipped software. Each has requirements under the repository quality requirements and is
  verified by its own self-validation or by assertions on its output.
- **Test-time items** (xUnit) exist only in the test projects and are verified by the tests passing.
- **Build infrastructure packages** are not OTS items with integration records: SourceLink (source-linked debugging
  symbols), the SBOM targets package (the software bill of materials of the package), and the .NET and Sonar code
  analyzers. They are private build-time package references of the library project; they contribute no behavior, no
  type, and no requirement, and they do not flow to consumers of the package. Their effect is checked by the build
  itself (the analyzers fail the build on a finding), by the package assertions of the build (the symbols package is
  published with the library), and by the generation of the bill of materials during packing.

Each OTS item with an integration design document follows the same sections: what it is used for, how it is integrated,
the interfaces that are used, and the constraints that the project relies on.

## References

N/A
