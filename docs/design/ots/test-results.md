## TestResults

This document describes the integration and usage design for the `TestResults` OTS software item (the
`DemaConsulting.TestResults` NuGet package, which holds the `DemaConsulting.TestResults` and
`DemaConsulting.TestResults.IO` namespaces).

### Purpose

TestResults gives the self-validation of the tool a neutral model for test results and the serializers that write them
as files that continuous integration systems read. Like the other DEMA Consulting packages that this repository uses, it
is produced by another repository and is treated as an OTS item.

### Features Used

- **`TestResults`**, **`TestResult`**, and **`TestOutcome`** — accumulate one result per self-validation test, with its
  name, class name, code base, outcome, error message, and duration.
- **`TrxSerializer.Serialize`** — writes the results as a TRX document (MSTest format) for the `--results` option with
  a `.trx` file name.
- **`JUnitSerializer.Serialize`** — writes the results as a JUnit XML document for the `--results` option with a `.xml`
  file name.

### Integration Pattern

`Validation` is the only unit that uses the package. It creates one `TestResults` object per run, adds a `TestResult`
for each test, and calls a serializer once at the end when `--results` was given; the caller writes the returned text
to the file. The package performs no I/O of its own in this use, and creating its objects needs no disposal. The tool
project references the package directly, and its version is pinned in the project file; upgrading it requires re-running
the self-validation tests and a review of this design.
