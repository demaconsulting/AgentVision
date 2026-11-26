package AgentVisionTool_StartCommand {
    private import SoftwareItemMetadata::*;

    part def StartCommand {
        doc /* The start command: starts a copy of the tool as the background daemon, detached from the caller and with none of its handles, and waits until the daemon answers, reporting a daemon that already runs. Process-level glue with no camera logic. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/DaemonCommands/StartCommand.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/DaemonCommands/StartCommandTests.cs");
            designFiles = ("docs/design/agent-vision-tool/daemon-commands/start-command.md");
            verificationFiles = ("docs/verification/agent-vision-tool/daemon-commands/start-command.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/daemon-commands/start-command.yaml");
        }
    }

    // The command finds out whether a daemon runs, and waits for it, through the library's client and endpoint.
    // The items are named with their qualified packages, so the unit imports nothing.
    dependency StartCommandUsesDaemonClient from StartCommand to AgentVisionCore_DaemonClient::DaemonClient;
    dependency StartCommandUsesDaemonEndpoint from StartCommand to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;
    dependency StartCommandUsesContext from StartCommand to AgentVisionTool_Context::Context;
}
