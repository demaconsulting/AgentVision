package AgentVisionTool_SnapCommand {
    private import SoftwareItemMetadata::*;

    part def SnapCommand {
        doc /* The snap command: maps the options of the context (including the region, scale, and grid options) to a request of the AgentVisionCore library's camera snapper, saves one picture of a camera to a file, and reports the result line with the size of the frame and the region, a warning when the picture is very dark or when the capture options conflict with the format of a camera that the daemon holds open, or the error through the context output channels. A thin front-end with no camera logic and no image logic. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/SnapCommand.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/SnapCommandTests.cs");
            designFiles = ("docs/design/agent-vision-tool/snap-command.md");
            verificationFiles = ("docs/verification/agent-vision-tool/snap-command.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/snap-command.yaml");
        }
    }

    // The command asks the library's camera snapper for one picture, or the daemon's client when a daemon runs, and
    // writes the result through the context. The items are named with their qualified packages, so the unit imports
    // nothing.
    dependency SnapCommandUsesCameraSnapper from SnapCommand to AgentVisionCore_CameraSnapper::CameraSnapper;
    dependency SnapCommandUsesDaemonClient from SnapCommand to AgentVisionCore_DaemonClient::DaemonClient;
    dependency SnapCommandUsesDaemonEndpoint from SnapCommand to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;
    dependency SnapCommandUsesCameraImage from SnapCommand to AgentVisionCore_CameraImage::CameraImage;
    dependency SnapCommandUsesContext from SnapCommand to AgentVisionTool_Context::Context;
    dependency SnapCommandUsesJsonOutput from SnapCommand to AgentVisionTool_JsonOutput::JsonOutput;
}
