## TestResults Verification

This document provides the verification evidence for the TestResults OTS software item. Requirements for this OTS item
are defined in the TestResults OTS Software Requirements document.

### Required Functionality

TestResults (`AgentVision-OTS-TestResults-Trx` and `AgentVision-OTS-TestResults-JUnit`) shall serialize the results of
the self-validation of the tool as a TRX document and as a JUnit XML document.

### Verification Approach

TestResults is a runtime library with no self-validation mode, so it is verified by integration test evidence from the
tests of the tool, which use the real package: the self-validation writes a results file, and the tests read it back.

### Test Scenarios

**TRX output**: The self-validation is run with a `.trx` results file; the file exists and holds a `TestRun` element.
This scenario is tested by `Validation_Run_WithTrxResultsFile_WritesTrxFile` and
`AgentVisionTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**JUnit output**: The self-validation is run with a `.xml` results file; the file exists and holds a `testsuites`
element. This scenario is tested by `Validation_Run_WithXmlResultsFile_WritesXmlFile` and
`AgentVisionTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.
