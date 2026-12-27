# OTS Software Verification

This section provides verification evidence for all Off-The-Shelf (OTS) software items
used by AgentVision.

## Scope

Each OTS item is verified according to its category:

- **Runtime OTS items** ship with the library or the tool and are verified by the tests of the library and the
  tool that call the real item
- **OTS tools** never ship and are verified by the evidence they produce in CI: their own self-validation results
  (where the tool supports `--validate`), FileAssert assertions on the documents and files they produce, or, for a
  test framework such as xUnit, the test run itself

Internal OTS design is out of scope; only integration and usage evidence is documented.

## Runtime OTS Items

- CanvasNet (*canvasnet.md*) — image decoding, cropping, and saving library
- FlashCap (*flashcap.md*) — video capture library: device enumeration and streaming
- HelpCards (*help-cards.md*) — built-in help library
- TestResults (*test-results.md*) — self-validation results library

## OTS Tools

The verification evidence of the OTS tools is in `ots/tools/`:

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
