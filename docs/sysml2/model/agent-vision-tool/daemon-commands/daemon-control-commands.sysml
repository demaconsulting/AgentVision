package AgentVisionTool_DaemonControlCommands {
    private import SoftwareItemMetadata::*;

    part def DaemonControlCommands {
        doc /* The stop, status, open, and close commands: each maps the options of the context to one call of the library's daemon client and reports the answer or the error through the context output channels, with stop, status, and close-all idempotent. A thin front-end with no camera logic. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/DaemonCommands/DaemonControlCommands.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/DaemonCommands/DaemonControlCommandsTests.cs");
            designFiles = ("docs/design/agent-vision-tool/daemon-commands/daemon-control-commands.md");
            verificationFiles = ("docs/verification/agent-vision-tool/daemon-commands/daemon-control-commands.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/daemon-commands/daemon-control-commands.yaml");
        }
    }

    // The commands ask the daemon through the library's client and endpoint, and write through the context.
    dependency DaemonControlCommandsUsesDaemonClient from DaemonControlCommands to AgentVisionCore_DaemonClient::DaemonClient;
    dependency DaemonControlCommandsUsesDaemonEndpoint from DaemonControlCommands to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;
    dependency DaemonControlCommandsUsesContext from DaemonControlCommands to AgentVisionTool_Context::Context;

    // The open command maps the capture options the same way as the snap command, and shares its open-failure hint.
    dependency DaemonControlCommandsUsesSnapCommand from DaemonControlCommands to AgentVisionTool_SnapCommand::SnapCommand;
}
