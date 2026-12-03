## Utilities

![Utilities Structure](UtilitiesView.svg)

### Overview

The `Utilities` subsystem provides shared utility functions for the AgentVision Tool. It
supplies reusable, independently testable helpers consumed by other subsystems. Its primary
responsibility is safe file-path manipulation, protecting callers from path-traversal
vulnerabilities when constructing paths from caller-supplied inputs, and creating the missing folder of an output file
before it is written. The `Utilities` subsystem
contains one unit: `PathHelpers`.

### Interfaces

**PathHelpers.SafePathCombine**: Combines a base path and a relative path, rejecting any result
that escapes the base directory.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string basePath` and `string relativePath`. Returns the combined path
  produced by `Path.Combine(basePath, relativePath)` after verifying that the resolved result
  remains within `basePath`. Preserves the caller's relative/absolute style in the return value.
- *Constraints*: Throws `ArgumentNullException` for null inputs; throws `ArgumentException`
  when the combined path escapes the base directory; may propagate `NotSupportedException` or
  `PathTooLongException` from underlying BCL path operations.

**PathHelpers.CreateParentDirectory**: Creates the missing folders of an output file path.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string filePath` (absolute or relative to the working directory) and creates every missing
  folder of its parent; an existing folder is left unchanged, and a bare file name needs no folder.
- *Constraints*: Throws `ArgumentNullException` for null, `ArgumentException` for an empty, blank, or invalid path,
  `NotSupportedException` for an unsupported path form, `IOException` when a folder cannot be created (for example
  because a file has its name), and `UnauthorizedAccessException` when the caller may not create it.

### Design

The `Utilities` subsystem contains only the `PathHelpers` unit. It has no dependencies on other
tool units or subsystems; it uses only .NET BCL types (`Path`, `ArgumentNullException`).

`PathHelpers.CreateParentDirectory` is called before every output file the tool writes: the log file (`Context`),
the results file (`Validation`), and the pictures of `snap` (`SnapCommand`). Each caller reports a failure as an
expected error with exit code 1.

`PathHelpers.SafePathCombine` is a pure utility method: it performs no file-system I/O, holds
no state, and throws immediately on invalid input. All calls to `SafePathCombine` in the
codebase originate from the `SelfTest` subsystem (`Validation`), which uses it to construct
log and result file paths inside temporary directories created during self-validation test
execution.
