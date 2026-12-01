package AgentVisionTool_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation. It parses the region, scale, and grid options of the snap command into the output options of the AgentVisionCore library. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/agent-vision-tool/cli/context.md");
            verificationFiles = ("docs/verification/agent-vision-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/cli/context.yaml");
        }
    }

    // The region, scale, and grid options are parsed with the factories of the library, so the library decides what a
    // valid value is.
    dependency ContextUsesImageOutput from Context to AgentVisionCore_ImageOutput::ImageOutput;
    dependency ContextUsesImageGrid from Context to AgentVisionCore_ImageGrid::ImageGrid;
}
