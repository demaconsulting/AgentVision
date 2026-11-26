package AgentVisionTool_DaemonHostCommand {
    private import SoftwareItemMetadata::*;

    part def DaemonHostCommand {
        doc /* The hidden daemon argument: makes the process the background daemon by running the library's daemon server over the cameras of the machine, with the stop signals connected, a hangup ignored, and a log file. Process-level glue with no camera logic. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/DaemonCommands/DaemonHostCommand.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/DaemonCommands/DaemonHostCommandTests.cs");
            designFiles = ("docs/design/agent-vision-tool/daemon-commands/daemon-host-command.md");
            verificationFiles = ("docs/verification/agent-vision-tool/daemon-commands/daemon-host-command.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/daemon-commands/daemon-host-command.yaml");
        }
    }

    // The daemon itself is the library's server, which the host runs on the endpoint of the user.
    dependency DaemonHostCommandUsesDaemonServer from DaemonHostCommand to AgentVisionCore_DaemonServer::DaemonServer;
    dependency DaemonHostCommandUsesDaemonEndpoint from DaemonHostCommand to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;
    dependency DaemonHostCommandUsesContext from DaemonHostCommand to AgentVisionTool_Context::Context;
}
